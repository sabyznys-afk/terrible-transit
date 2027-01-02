using System;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Events;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The parts of a played shift that automated runs leave off unless they ask for them: breakdowns (B06), the Event Director
    /// and its 36 events (E03/E04), the archetype Rule Cards, and the company's wallet and garage (E02/E05).
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>B06 damage sources (host and offline). Repairs and effects work either way.</summary>
        public bool BreakdownsOn { get; set; }
        /// <summary>
        /// The Event Director runs the road instead of <see cref="ShiftEvents"/>, offline and on a network host alike (DR-0034):
        /// clients are told in their own message. Needs <see cref="RoadEvents"/>.
        /// </summary>
        public bool DirectorEvents { get; set; }
        /// <summary>Passengers carry their archetype's Rule Card and say its peeve when they have had enough (host and offline).</summary>
        public bool ArchetypeCards { get; set; }
        /// <summary>Buses have to be bought and the results show the wallet. Off: every bus is free to choose.</summary>
        public bool ShopOpen { get; set; }

        /// <summary>PROVISIONAL: the Chaos Dial (all 36 events are reachable at 0.6). The crew's own numbers are in CrewScaling.</summary>
        public const float ChaosDial = 0.6f;
        /// <summary>PROVISIONAL: share of the shift's fare the Chaos Bonus gets for one event sorted out (capped by the economy).</summary>
        public const double BonusPerEvent = 0.1;
        /// <summary>PROVISIONAL: seconds between two spoken peeves.</summary>
        public const float PeeveGapSeconds = 5f;

        public TransitEventDirector Director { get; private set; }
        public EventRunner Runner { get; private set; }
        public Breakdowns Wear { get; private set; }
        public CompanyEconomy Economy { get; private set; } = new CompanyEconomy();
        public Garage Shop { get; private set; } = new Garage();

        const string EconomyField = "economy", GarageField = "garage";
        const char SavedBreak = '\u001f';          // save values are single lines
        bool _economyUnreadable, _garageUnreadable, _directorDone;
        StationShiftWorld _eventWorld;
        readonly ChaosBonus _bonus = new ChaosBonus();
        string _shiftId; float _nextPeeve; byte _seenBroken;

        /// <summary>Called by SpawnBus: a new bus, a new shift.</summary>
        void NewShiftSystems()
        {
            if (!_legChange) { _shiftId = Guid.NewGuid().ToString("N"); _bonus.NewShift(); }        // a further leg is the same shift
            _directorDone = false; _seenBroken = 0; _announcedStop = -1;
            if (!_legChange) { _startPending = true; _crewRoll.NewShift(); _receipt = null; }
            NewAchievementShift();
            Audio?.NewShift();
            NewRecovery();
            ShiftHud.EventLines.Clear(); ShiftHud.Extra = "";
            NewNight();
            float length = 0f; for (int c = 0; c < _route.ChunkCount; c++) length += _route.GetChunk(c).Value.LengthMeters;
            Wear = new Breakdowns(Shift.Damage, ShiftSeed, length, ActiveLevel == 0 && Run == null);     // levels and contracts plan their own
            var specs = EventCatalog.All();
            Director = new TransitEventDirector();
            Director.RegisterDefinitions(EventCatalog.Definitions(specs));
            var shift = Shift;
            _eventWorld = new StationShiftWorld(shift.Roof, shift.Mechanic, shift.Door, shift.Conductor, shift.Entertainer, shift.Sim,
                id => !OperatorOf(id).IsNone, (n, rng) => shift.AddCrowdAt(shift.NextStop, n, rng));
            Runner = new EventRunner(Director, specs, _eventWorld);
            Runner.Told += OnEventTold;
            Runner.Activated += SpawnActive;
            Runner.Activated += e => Audio?.PlayAction(AudioActionIds.EventActive(e.Spec.Id));
            Runner.Ended += OnEventEnded;
            StartCalls();
            _nextPeeve = 0f;
            if (ArchetypeCards) shift.Sim.Escalated += OnEscalated;
            shift.Sim.Escalated += OnEscalatedSound;
        }

        /// <summary>Host and offline, every physics step: events, breakdowns and what they do to the driving.</summary>
        void TickShiftSystems(float dt, float speed, BusRouteFollower b)
        {
            if (RoadEvents)
            {
                if (DirectorEvents) TickDirector(dt, speed, b);
                else Events.Tick(BusDistance, speed, Shift, NavigatorStation.IsManned);
            }
            if (BreakdownsOn)
            {
                // free driving, a contact is judged by where and how fast (TickBody); only the road corridor still wears by scraping,
                // and not at walking pace
                bool scraping = b.EdgeContact && !b.FreeRoaming && Mathf.Abs(speed) > BusImpact.ScuffMps;
                Wear.Tick(dt, BusDistance, b.LocalAcceleration.Z, scraping, b.LateralOffsetM < 0f ? -1 : 1, Shift.Door.State);
                Shift.Mechanic.FeedDamage(Shift.Damage, dt, Bus.Controller.Drive);
            }
            TickBody(dt, b);
            var mods = Shift.Damage.Modifiers;
            Bus.Controller.Power = Shift.Mechanic.CombinedPowerFactor(Shift.Damage);
            b.MaxBrakeMps2 = Bus.Controller.Profile.MaxBrakeMps2 * mods.BrakeFactor;
            Bus.Controller.SteerBias = mods.SteeringBias;
            AnnounceBreakdowns();
        }

        void AnnounceBreakdowns()
        {
            byte now = Shift.BrokenMask;
            if (now == _seenBroken) return;
            for (int i = 0; i < ShiftHud.SystemKeys.Length; i++)
                if ((now & (1 << i)) != 0 && (_seenBroken & (1 << i)) == 0) Tell("game.break." + ShiftHud.SystemKeys[i], GameSound.RoadHit, AudioActionIds.BusFail(((BusSystem)i).ToString()));
            if ((_seenBroken & ~now) != 0) Tell("game.break.fixed", GameSound.StopChime);
            _seenBroken = now;
        }

        // a notice, a sound and a caption
        void Tell(string key, GameSound sound, string actionId = null)
        {
            Announce(key);
            Audio.Play(sound, actionId);
            Captions?.Captions.Push(key, Time.unscaledTimeAsDouble, null);
        }

        void TickDirector(float dt, float speed, BusRouteFollower b)
        {
            if (Shift.Finished) { StopDirector(); return; }
            if (_directorDone) return;
            int crew = CrewSize();
            if (Director.ShiftActive) Director.SetCrew(CrewScaling.Players(crew), CrewScaling.FriendlyForce(crew));      // somebody joined or left
            if (!Director.ShiftActive)
            {
                if (Run != null && Run.Rules.Spec.HazardIntensity <= 0f) { _directorDone = true; return; }      // a level without hazards
                var begun = Director.BeginShift(new ShiftParams
                {
                    ShiftSeed = unchecked((int)ShiftSeed), ChaosDial = Run != null ? Run.Rules.Spec.HazardIntensity : TransitHazard(ChaosDial), FriendlyForce = CrewScaling.FriendlyForce(crew),
                    PlayerCount = CrewScaling.Players(crew), Stage = EffectiveStage + 1, PassengerCount = Shift.Aboard,
                    ShiftSeconds = _stopDistances[_stopDistances.Count - 1] / 8f
                });
                if (!begun.IsOk) { _directorDone = true; Debug.LogError("Event director did not start: " + begun.Detail); return; }
            }
            var acc = b.LocalAcceleration;
            _eventWorld.SpeedMps = speed; _eventWorld.BusDistanceM = DrivenMetres;
            _eventWorld.LurchMps2 = Mathf.Sqrt(acc.X * acc.X + acc.Z * acc.Z);
            Runner.Tick(dt);
            TickCalls(dt);
        }

        /// <summary>End of the shift, or a network session took over: whatever is running is undone.</summary>
        void StopDirector()
        {
            if (_directorDone || Runner == null) return;
            _directorDone = true;
            Runner.AbortAll(); Director.EndShift();
            Happenings?.End();
            ShiftHud.EventLines.Clear();
        }

        void OnEventTold(RunningEvent e) { TrackEventTold(e.Spec.Id); Tell(e.Spec.TellKey, GameSound.RoadWarn, AudioActionIds.EventTell(e.Spec.Id)); SpawnTell(e); }

        void OnEventEnded(RunningEvent e)
        {
            NoteEventDone(e);
            EndTell(e); EndPhaseEffects(e); TrackEventEnded(e.Result);
            if (e.Result != EventResult.Resolved && e.Result != EventResult.Failed) return;
            bool won = e.Result == EventResult.Resolved;
            Notice = string.Format(_loc.T(won ? EventSpec.ResolvedKey : EventSpec.FailedKey), _loc.T(e.Spec.NameKey)); _noticeFor = NoticeSeconds;
            Audio.Play(won ? GameSound.StopChime : GameSound.Bump, AudioActionIds.EventResult(won));
            if (won) _bonus.Add(e.Spec.Id, BonusPerEvent);
            else if (e.Spec.FailJoltMps2 > 0f)
            {
                Suspension.PitchRate += 8f; Suspension.RollRate += 5f;
                if (BreakdownsOn) Shift.Damage.Pothole(1f, e.InstanceId % 2 == 0 ? -1 : 1);
            }
        }

        /// <summary>The running events as HUD lines (rewritten with the rest of the HUD text).</summary>
        void WriteEventLines()
        {
            ShiftHud.EventLines.Clear();
            if (Replica) { WriteNetEventLines(); return; }
            if (Runner == null) return;
            foreach (var e in Runner.Running)
                ShiftHud.EventLines.Add(string.Format(_loc.T("evt.hud.running"), _loc.T(e.Spec.NameKey), Mathf.CeilToInt(e.SecondsLeft), _loc.T(e.Spec.TellKey)));
        }

        void OnEscalated(int id, TerribleTransit.Passengers.EscalationAction action)
        {
            if (Time.time < _nextPeeve) return;
            foreach (var a in Shift.Sim.Agents)
                if (a.Id == id)
                {
                    _nextPeeve = Time.time + PeeveGapSeconds;
                    string key = "card." + a.ArchetypeId + ".peeve";
                    Notice = _loc.T(key); _noticeFor = NoticeSeconds;
                    Captions?.Captions.Push(key, Time.unscaledTimeAsDouble, null);
                    View.NotePeeve(a.ArchetypeId);
                    return;
                }
        }

        // ------------------------------------------------------------ E02 / E05 wallet and garage
        /// <summary>Book a finished shift into the wallet: cash plus Chaos Bonus, reputation, stars and rank.</summary>
        void BookEconomy(bool counts = true)
        {
            double before = Economy.Get(Currency.Cash);
            Economy.AwardFare("shift:" + _shiftId, ShiftCash, _bonus.For(ShiftCash));
            if (counts)
            {
                Economy.Award("rep:" + _shiftId, Currency.Reputation, Ranks.ReputationForShift(ShiftStars));
                Economy.RecordStars(_shiftId, ShiftStars);
            }
            Economy.Rank = Ranks.For(Economy.Get(Currency.Reputation));
            NoteCash(TerribleTransit.Economy.LedgerKind.Fare, before);
            if (!ShopOpen) return;
            double bonus = Economy.Get(Currency.Cash) - before - ShiftCash;
            ShiftHud.Extra = string.Format(_loc.T("game.result.wallet"), Math.Round(Economy.Get(Currency.Cash)), Math.Round(bonus), Economy.StarsRolling.ToString("0.0")) + "\n" + RankLine();
        }

        string RankLine() => string.Format(_loc.T("game.result.rank"), Economy.Rank, _loc.T(Ranks.NameKey(Economy.Rank)), Math.Round(Economy.Get(Currency.Reputation)));

        static ShopItem ShopItemFor(int bus)
        {
            return Garage.BusById(DepotCatalog.AllBuses[Mathf.Clamp(bus, 0, DepotCatalog.AllBuses.Count - 1)].ItemId);
        }

        /// <summary>What to add to a bus's name in the garage and the bus bay: its price or what unlocks it; empty when owned.</summary>
        public string BusTag(int bus)
        {
            var item = ShopItemFor(bus);
            if (!ShopOpen || _garageUnreadable || _economyUnreadable || item == null || Shop.Owns(item.Id)) return "";
            if (EffectiveStage < item.MinStage || Economy.Rank < item.MinRank)
                return !LevelsOn ? string.Format(_loc.T("garage.locked"), item.MinStage + 1, item.MinRank)
                    : item.MinStage > 0 ? string.Format(_loc.T("garage.locked_level"), item.MinStage * LevelsPerStage, item.MinRank) : string.Format(_loc.T("garage.locked_rank"), item.MinRank);
            return string.Format(_loc.T("garage.buy"), Math.Round(item.Price));
        }

        /// <summary>Wallet, rank and the best contract tier open, for the garage pages; empty while the shop is shut.</summary>
        public string GarageSummary()
        {
            if (!ShopOpen) return "";
            var tier = ContractTier.Tier1;
            foreach (var t in new[] { ContractTier.Tier2, ContractTier.Endgame }) if (ContractTiers.IsOpen(t, EffectiveStage, Economy.Rank)) tier = t;
            string contracts = DemoAllows(DemoFeature.ContractBoard) ? "\n" + _loc.T(ContractTiers.NameKey(tier)) : "";
            return string.Format(_loc.T("game.garage.wallet"), Math.Round(Economy.Get(Currency.Cash))) + "\n" + RankLine() + contracts;
        }

        /// <summary>Choosing a bus: buys it first when the shop is open and it is not owned. Null when it may be used, else why not.</summary>
        public string TryTakeBus(int bus)
        {
            if (!BusAllowed(bus)) return "";      // K08: not in this edition; nothing is bought or chosen
            var item = ShopItemFor(bus);
            // a garage or wallet this build cannot read is never written, so nothing is bought: it would be paid for and lost, or kept unpaid
            // except a later bus: it is never had without being bought
            if (ShopOpen && (_garageUnreadable || _economyUnreadable) && DepotCatalog.AllBuses[bus].Fleet != null && !Shop.Owns(item.Id)) return _loc.T("garage.insufficient");
            if (!ShopOpen || _garageUnreadable || _economyUnreadable || item == null) return null;
            if (!Shop.Owns(item.Id))
            {
                double cash = Economy.Get(Currency.Cash);
                var bought = CareerOpen ? Career.Buy(item.Id, Economy, Shop, EffectiveStage, Economy.Rank) : Shop.Buy(item.Id, Economy, EffectiveStage, Economy.Rank);
                if (!bought.IsOk) return bought.Detail == "locked" ? BusTag(bus) : CareerRefusal(bought.Detail);
                NoteCash(TerribleTransit.Economy.LedgerKind.Shop, cash);
            }
            if (CareerOpen && !Career.CanDrive(Shop, item.Id)) return _loc.T("career.parked");
            Shop.Select(item.Id);
            SaveCompany();
            return null;
        }

        // ------------------------------------------------------------ DR-0017 bus upgrades
        /// <summary>What stands after an upgrade's name: its level, then the price of the next one or the rank it waits for.</summary>
        public string UpgradeTag(UpgradeKind kind)
        {
            string have = BusUpgrades.Level(Shop, kind) + "/" + BusUpgrades.MaxLevel;
            var next = BusUpgrades.Next(Shop, kind);
            if (next == null || !ShopOpen || _garageUnreadable || _economyUnreadable) return have;
            return have + "  ·  " + (Economy.Rank < next.MinRank ? string.Format(_loc.T("garage.locked_rank"), next.MinRank) : string.Format(_loc.T("garage.buy"), Math.Round(next.Price)));
        }

        /// <summary>Buys the next level and fits it. Null when bought or nothing is on sale, else why not.</summary>
        public string TryBuyUpgrade(UpgradeKind kind)
        {
            if (!DemoAllows(DemoFeature.Upgrades)) return null;      // K08: nothing is on sale
            var next = BusUpgrades.Next(Shop, kind);
            if (!ShopOpen || _garageUnreadable || _economyUnreadable || next == null) return null;
            double cash = Economy.Get(Currency.Cash);
            var bought = CareerOpen ? Career.Buy(next.Id, Economy, Shop, EffectiveStage, Economy.Rank) : Shop.Buy(next.Id, Economy, EffectiveStage, Economy.Rank);
            if (!bought.IsOk) return bought.Detail == "locked" ? string.Format(_loc.T("garage.locked_rank"), next.MinRank) : CareerRefusal(bought.Detail);
            NoteCash(TerribleTransit.Economy.LedgerKind.Shop, cash);
            ReportPurchaseFacts();
            SaveCompany();
            Shift?.Equip(Shop);
            return null;
        }

        /// <summary>The bus chosen in the garage, which the company keeps; the starter bus when it may not be driven now.</summary>
        int CompanyBus()
        {
            for (int i = 0; i < DepotCatalog.AllBuses.Count; i++)
                if (DepotCatalog.AllBuses[i].ItemId == Shop.SelectedId && BusAllowed(i) && BusTag(i).Length == 0) return i;
            return DepotCatalog.BusIndexOf(Garage.StarterBus);
        }

        /// <summary>Back to one's own company: its chosen bus, not the one another host's shift was driven with.</summary>
        public void UseCompanyBus()
        {
            if (!ShopOpen || _garageUnreadable) return;
            AbandonLevel();
            ApplySelection(CompanyBus(), IsScenarioLine(ShiftRoute) ? 0 : ShiftRoute);
        }

        void LoadWallet()
        {
            string money = Storage.Get(EconomyField), garage = Storage.Get(GarageField);
            _economyUnreadable = _garageUnreadable = false;
            Economy = new CompanyEconomy(); Shop = new Garage();
            if (money != null) { if (CompanyEconomy.TryParse(money.Replace(SavedBreak, '\n'), out var e)) Economy = e; else _economyUnreadable = true; }
            if (garage != null) { if (Garage.TryParse(garage.Replace(SavedBreak, '\n'), out var g)) Shop = g; else _garageUnreadable = true; }
            if (DemoAllows(DemoFeature.Upgrades)) Shift?.Equip(Shop);
            LoadFuelBooks();
            LoadConditionBooks();
            LoadBodyBooks();
            LoadLevels();
            LoadAchievements();
            LoadProfile();
            LoadJobBooks();
            LoadCareer();
        }

        // a field this build cannot read is left as it is in the file
        Dictionary<string, string> WalletFields()
        {
            var more = new Dictionary<string, string>();
            if (!_economyUnreadable) more[EconomyField] = Economy.Write().Replace('\n', SavedBreak);
            if (!_garageUnreadable) more[GarageField] = Shop.Write().Replace('\n', SavedBreak);
            if (!_levelsUnreadable) more[LevelsField] = Progress.Write();
            if (!_levelsUnreadable && !_bestUnreadable) more[LevelBestField] = Progress.WriteBest();
            AddFuelFields(more);
            AddJobFields(more);
            AddConditionFields(more);
            AddBodyFields(more);
            AddAchievementFields(more);
            AddProfileFields(more);
            AddCareerFields(more);
            more[ContractsField] = _companySeed.ToString(CultureInfo.InvariantCulture) + " " + _contractIndex.ToString(CultureInfo.InvariantCulture);
            return more;
        }
    }
}
