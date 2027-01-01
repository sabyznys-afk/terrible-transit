using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Crash damage to the bus's body, part by part. The host reads where the outline met something and how fast
    /// (<see cref="BusImpact"/>), keeps the zones (<see cref="BusBodyDamage"/>), and bends the driving with them.
    /// Like fuel and wear, damage stays with a bus whose shift was started from the depot.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>What has been struck on the bus on the road, zone by zone.</summary>
        public BusBodyDamage BodyDamage { get; } = new BusBodyDamage();

        public const string BodyField = "bodydamage", GlassField = "bodyglass";
        bool _glassUnreadable;
        const float BodySaveAfter = 3f;                 // a hit is written down this long after it, scraping or not

        readonly int[] _bodyHeard = new int[BusBodyDamage.ZoneCount];
        bool _bodyHeardYet, _bodyNetHeard;
        int _netBodyJob = BusBodyDamage.NoZone;
        BusImpact _impact = new BusImpact();
        readonly float[] _bodyBefore = new float[BusBodyDamage.ZoneCount];
        BusBodyBooks _bodyBooks = new BusBodyBooks();
        bool _bodyStays, _bodyFromDepot, _bodyUnreadable;
        string _bodyBus;
        float _bodySaveIn;

        // SpawnBus, before the old bus is thrown away
        void BodyBeforeRespawn()
        {
            _bodyStays = _legChange || Resuming;       // the same bus goes on
            BusArt?.Damage.DropBody();
            if (_bodyBus == null) return;
            if (Replica) { _bodyBus = null; return; }
            _bodyBooks.Store(_bodyBus, BodyDamage);
            _bodyBus = null;
            SaveCompany();
        }

        // SpawnBus, at the end
        void BodyAfterSpawn()
        {
            _impact = new BusImpact();
            _bodySaveIn = 0f;
            _bodyHeardYet = false; _bodyNetHeard = false; _netBodyJob = BusBodyDamage.NoZone;
            BodyDamage.Glazing = BusGlazing.For(BodyPrefab != null ? BodyPrefab.name : null);
            NewBusGlass();
            if (Replica) return;                                      // a client's copy is the host's word
            if (!_bodyStays) BodyDamage.RepairAll();
            if (_bodyFromDepot && !DemoMode) ArmBody(!_bodyStays);
            Bus.Controller.Bus.Handling = BodyDamage.Handling(null);
        }

        // BoardFromDepot: the bus leaves as it was last left
        void BodyFromDepot()
        {
            _bodyFromDepot = true;
            if (!DemoMode) ArmBody(true);
        }

        // a lost host's shift taken up again: the bus comes back as dented as it was, but it is the host's company's bus
        // (only a client holds checkpoints), so its dents stay out of this player's books
        void ResumeBody(byte[] body)
        {
            _bodyFromDepot = false; _bodyBus = null;
            if (body.Length == 0 || !BodyDamage.DecodeWire(body, out _)) return;
            _bodyHeardYet = false;
            Bus.Controller.Bus.Handling = BodyDamage.Handling(null);
        }

        /// <summary>Back in the depot.</summary>
        public void LeaveBodyRun()
        {
            BodyBeforeRespawn();
            _bodyFromDepot = false;
        }

        void ArmBody(bool load)
        {
            if (_bodyBus != null || Replica || Shift == null) return;
            _bodyBus = DepotCatalog.AllBuses[ShiftBus].Id;
            if (load) { _bodyBooks.Load(_bodyBus, BodyDamage); _bodyHeardYet = false; }      // what it left with is not news
        }

        /// <summary>A plainly crashed nose and kerb side, for the capture and performance runs.</summary>
        public void Batter()
        {
            BodyDamage.Add(BusZone.FrontBumper, 80f); BodyDamage.Add(BusZone.FrontPanel, 65f); BodyDamage.Add(BusZone.Windscreen, 45f);
            BodyDamage.Add(BusZone.HeadlampRight, 70f); BodyDamage.Add(BusZone.MirrorRight, 45f); BodyDamage.Add(BusZone.SideRight, 45f);
            BodyDamage.Add(BusZone.WindowsRight, 35f); BodyDamage.Add(BusZone.RearBumper, 65f);
            BodyDamage.SetPane(BusGlazing.Windscreen, 62f); BodyDamage.SetPane(BusGlazing.FirstRight + 2, 40f); BodyDamage.SetPane(BusGlazing.FirstRight + 3, 75f);
        }

        // ------------------------------------------------------------ the wire

        /// <summary>Host: the crash damage message (NetExtras.Body).</summary>
        public byte[] EncodeBody() => BodyDamage.EncodeWire(Shift != null && MechanicBodyJob(out var zone) ? (int)zone : BusBodyDamage.NoZone);

        /// <summary>Client: the host's crash damage.</summary>
        public bool OnNetBody(byte[] body)
        {
            if (!BodyDamage.DecodeWire(body, out _netBodyJob)) return false;
            _bodyBus = null;                        // another company's bus: not for this player's books
            if (!_bodyNetHeard) { _bodyNetHeard = true; _bodyHeardYet = false; }      // what was already broken is not news
            return true;
        }

        // ------------------------------------------------------------ what every screen draws and says

        /// <summary>The localisation key of a part's name: WheelFrontLeft is crash.zone.wheel_front_left.</summary>
        public static string ZoneKey(BusZone zone)
        {
            var name = new System.Text.StringBuilder("crash.zone.");
            string full = zone.ToString();
            for (int i = 0; i < full.Length; i++)
            {
                if (i > 0 && char.IsUpper(full[i])) name.Append('_');
                name.Append(char.ToLowerInvariant(full[i]));
            }
            return name.ToString();
        }

        // LateUpdate, in a shift
        void DrawBody()
        {
            bool news = _bodyHeardYet;                  // what is already broken at first sight is not seen breaking
            HearBody();
            BusArt.Damage.Fit(BusShape);
            BusArt.Damage.ShowBody(BodyDamage, RoadMaterial, news);
            TickBusGlass(news);
        }

        // after the driver's mirrors have been placed: a struck mirror shows the road from where it now hangs
        void KnockMirrors()
        {
            for (int side = 0; side < 2; side++)
            {
                int level = BusArt.Damage.MirrorKnock(side, out var pivot, out var turn);
                Mirrors.Knock(side, level, pivot, turn);
            }
        }

        // said on every screen from the zones themselves, so a client hears what the host hears
        void HearBody()
        {
            List<BusZone> broken = null, scraped = null, mended = null;
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++)
            {
                var zone = (BusZone)i;
                int level = BodyDamage.Level(zone), was = _bodyHeard[i];
                _bodyHeard[i] = level;
                if (level > was) { if (level >= 2) (broken ??= new List<BusZone>()).Add(zone); else (scraped ??= new List<BusZone>()).Add(zone); }
                else if (level == 0 && was > 0) (mended ??= new List<BusZone>()).Add(zone);
            }
            if (!_bodyHeardYet) { _bodyHeardYet = true; return; }
            if (broken != null)
            {
                Say("crash.hit", broken, GameSound.RoadHit);
                Suspension.PitchRate += 0.8f; Suspension.RollRate += 0.5f;
            }
            else if (scraped != null) Say("crash.scrape", scraped, GameSound.Bump);
            else if (mended != null) Say("crash.fixed", mended, GameSound.StopChime);

            void Say(string key, List<BusZone> zones, GameSound sound)
            {
                Notice = string.Format(_loc.T(key), ZoneList(zones));
                _noticeFor = RecoveryNoticeSeconds;
                Audio?.Play(sound);
            }
        }

        string ZoneList(List<BusZone> zones)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < zones.Count && i < 3; i++) text.Append(i > 0 ? ", " : "").Append(_loc.T(ZoneKey(zones[i])));
            if (zones.Count > 3) text.Append(" +").Append(zones.Count - 3);
            return text.ToString();
        }

        // ------------------------------------------------------------ repair

        /// <summary>
        /// The part the mechanic's button would mend next. False while something else comes first: a fuse, a failed system, heat,
        /// a tyre or fuel, as in <see cref="DemoShift.MechanicAction"/>; and false when the body is sound.
        /// </summary>
        public bool MechanicBodyJob(out BusZone zone)
        {
            zone = default;
            var m = Shift.Mechanic;
            if (m.FuseBlown || Shift.Damage.AnyFailed || m.Heat > DemoShift.CoolAbove || m.TyreHealth < DemoShift.ServiceBelow
                || m.Fuel < DemoShift.ServiceBelow && !m.MeteredFuel) return false;
            return BodyDamage.TryWorst(out zone);
        }

        // StationActionFor, the mechanic: faults first (free), then the worst of the bodywork (paid), at a stand
        Result MechanicButton()
        {
            float speed = Bus.Controller.Bus.SpeedKph / 3.6f;
            if (!MechanicBodyJob(out var zone)) return Shift.MechanicAction(speed);
            if (Math.Abs(speed) > BusDamage.RepairMaxSpeedMps) return Result.Fail(ErrorCode.Denied, "bus moving");
            if (!PayForBody(BusBodyDamage.PriceOf(zone, BodyDamage.Points(zone)))) return Result.Fail(ErrorCode.Denied, "no money");
            BodyDamage.Set(zone, 0f);
            SaveCompany();
            return Result.Ok;
        }

        // from the company's money, into the ledger; false when it cannot pay
        bool PayForBody(int cost)
        {
            if (cost <= 0) return true;
            if (!Economy.TrySpend(Currency.Cash, cost, "bus-repair").IsOk) return false;
            Ledger.Add(LedgerKind.Maintenance, -cost);
            return true;
        }

        /// <summary>The body of a bus: the one that is out, or as the books have it.</summary>
        public BusBodyDamage BodyOf(int bus)
        {
            string id = DepotCatalog.AllBuses[bus].Id;
            if (id == _bodyBus) return BodyDamage;
            var body = new BusBodyDamage();
            _bodyBooks.Load(id, body);
            return body;
        }

        /// <summary>The depot's workshop: one part of a bus, or all of it (null). False when the company cannot pay.</summary>
        public bool RepairBody(int bus, BusZone? zone)
        {
            var body = BodyOf(bus);
            if (!PayForBody(zone.HasValue ? BusBodyDamage.PriceOf(zone.Value, body.Points(zone.Value)) : body.Price)) return false;
            if (zone.HasValue) body.Set(zone.Value, 0f); else body.RepairAll();
            _bodyBooks.Store(DepotCatalog.AllBuses[bus].Id, body);
            SaveCompany();
            return true;
        }

        /// <summary>The company's money as a line of text.</summary>
        public string WalletLine() => string.Format(_loc.T("game.garage.wallet"), Math.Round(Economy.Get(Currency.Cash)));

        // the words on the mechanic's button when it would spend money, or null
        string MechanicBodyPrompt()
        {
            if (Station != StationId.Mechanic) return null;
            BusZone zone;
            if (Replica) { if (_netBodyJob >= BusBodyDamage.ZoneCount) return null; zone = (BusZone)_netBodyJob; }
            else if (!MechanicBodyJob(out zone)) return null;
            return string.Format(_loc.T("game.action.body"), _loc.T(ZoneKey(zone)), BusBodyDamage.PriceOf(zone, BodyDamage.Points(zone)));
        }

        // ------------------------------------------------------------ books

        // LoadWallet
        void LoadBodyBooks()
        {
            string saved = Storage.Get(BodyField), glass = Storage.Get(GlassField);
            _bodyBooks = new BusBodyBooks(); _bodyUnreadable = false; _glassUnreadable = false;
            if (saved != null) { if (BusBodyBooks.TryParse(saved, out var books)) _bodyBooks = books; else _bodyUnreadable = true; }
            if (glass != null && !_bodyBooks.ReadGlass(glass)) _glassUnreadable = true;
        }

        // WalletFields: a field this build cannot read is left as it is in the file
        void AddBodyFields(Dictionary<string, string> fields)
        {
            if (_bodyBus != null && !Replica) _bodyBooks.Store(_bodyBus, BodyDamage);
            if (!_bodyUnreadable) fields[BodyField] = _bodyBooks.Write();
            if (!_bodyUnreadable && !_glassUnreadable) fields[GlassField] = _bodyBooks.WriteGlass();
        }

        // host and offline, every physics step
        void TickBody(float dt, BusRouteFollower bus)
        {
            if (BreakdownsOn)
            {
                BodyDamage.CopyPoints(_bodyBefore);
                if (_impact.Step(dt, bus, BodyDamage) > 0f && _impact.HitBusMps > BusImpact.ScuffMps)      // a scuff strains nothing
                    BodyDamage.StrainSystems(Shift.Damage, _bodyBefore);
                for (int i = 0; _bodySaveIn <= 0f && i < BusBodyDamage.ZoneCount; i++)        // scraping marks without a hit
                    if (BodyDamage.Points((BusZone)i) > _bodyBefore[i]) _bodySaveIn = BodySaveAfter;
            }
            if (_bodySaveIn > 0f && (_bodySaveIn -= dt) <= 0f && _bodyBus != null) SaveCompany();
            bus.Handling = BodyDamage.Handling(null);      // the systems' share goes in through power, brakes and steer bias
            // and what the stations feel: a holed radiator heats the engine, a struck door drags
            Shift.Mechanic.LeakHeatPerSec = (BodyDamage.Faults & BusFault.Cooling) != 0 ? BusBodyDamage.CoolingLeakHeatPerSec : 0f;
            Shift.Door.DamageFactor = BodyDamage.DoorSlowFactor;
        }

        // host and offline: a traffic vehicle that hit the bus marks the zones and panes on the face it came at
        void BodyTrafficHit(in TerribleTransit.Traffic.BusContact hit, float u, float w)
        {
            switch (hit.Zone)
            {
                case TerribleTransit.Traffic.BusZone.Front: w = 1f; break;
                case TerribleTransit.Traffic.BusZone.Rear: w = -1f; break;
                case TerribleTransit.Traffic.BusZone.Left: u = -1f; w = Math.Max(-0.9f, Math.Min(0.9f, w)); break;
                default: u = 1f; w = Math.Max(-0.9f, Math.Min(0.9f, w)); break;
            }
            BodyDamage.CopyPoints(_bodyBefore);
            var contacts = new[] { new TerribleTransit.Sim.BusContact(Math.Max(-1f, Math.Min(1f, u)), w, hit.ClosingSpeed) };
            BusImpact.Apply(BodyDamage, contacts, BusBodyDamage.HitPoints(hit.ClosingSpeed), hit.ClosingSpeed);
            if (hit.ClosingSpeed > BusImpact.ScuffMps) BodyDamage.StrainSystems(Shift.Damage, _bodyBefore);
            _bodySaveIn = BodySaveAfter;
        }
    }
}
