using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.WN;
using TerribleTransit.Levels;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The 20 levels (DR-0009) in the played game: which one is chosen, the route, crowd, weather and hazards of a level,
    /// its legs, the clock and limits (<see cref="LevelRun"/>), the result and the saved campaign. Host and offline judge;
    /// a client learns which level it is (ShiftStartParams.Stage), is sent the clock, limits and result, and draws them.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>An attempt dropped before this many seconds of play is not counted (PROVISIONAL): a look at the road is not a try.</summary>
        public const float FreeLookSeconds = 3f;
        /// <summary>For the garage, rank gates and director events: this many passed levels stand for one of the four old stages (PROVISIONAL).</summary>
        public const int LevelsPerStage = 5;
        /// <summary>A client takes a fall of this much in the host's route distance for the next leg.</summary>
        const float NewLegDropM = 600f;
        const string LevelsField = "levels", LevelBestField = "levelbest";
        bool _bestUnreadable, _allLevelsOpen;

        bool _demo;
        /// <summary>K08: the public demo (<see cref="DemoPlan"/>): five shifts of Stage 1, alone, with a company folder of its own. Off by default.</summary>
        public bool DemoMode
        {
            get => _demo;
            set { _demo = value; if (value) SelectedLevel = Mathf.Clamp(SelectedLevel, 1, LevelCount); Menu?.Reshape(); }
        }
        /// <summary>K08: whether this edition has the feature (a full game has all of them).</summary>
        public bool DemoAllows(DemoFeature feature) => DemoEdition.Allows(DemoMode, feature);
        /// <summary>K08: whether this bus (index into DepotCatalog.AllBuses) may be taken in this edition.</summary>
        public bool BusAllowed(int bus) => DepotCatalog.AllBuses[bus].Fleet == null
            ? DemoEdition.BusAllowed(DemoMode, DepotCatalog.AllBuses[bus].Type) : DemoAllows(DemoFeature.GarageOtherBuses);
        /// <summary>Whether the garage and the bus bay list it: a later bus only where it can be bought.</summary>
        public bool BusListed(int bus) => BusAllowed(bus) && (ShopOpen || DepotCatalog.AllBuses[bus].Fleet == null);
        /// <summary>Levels on offer.</summary>
        public int LevelCount => DemoMode ? DemoPlan.Shifts : LevelTable.Count;
        /// <summary>The routes of this level, in driving order.</summary>
        public IReadOnlyList<LegFacts> LegsOf(int level) => DemoMode ? DemoPlan.Legs : LevelTable.Get(level).Legs;
        /// <summary>The limits of this level for this crew.</summary>
        public LevelRules RulesFor(int level, int crew) => LevelRules.For(level, crew, PlannedLoad, DemoMode ? DemoPlan.Legs : null);

        /// <summary>
        /// What the bus chosen for the next shift holds: the limits of a level or contract are scaled by it (<see cref="BusLoad"/>). A bus
        /// without a body of its own drives in the city bus's body and keeps the city bus's numbers (as <see cref="BusCapacity"/> does).
        /// </summary>
        public BusLoad PlannedLoad
        {
            get
            {
                if (DepotCatalog.AllBuses == null || ShiftBus < 0 || ShiftBus >= DepotCatalog.AllBuses.Count) return BusLoad.City;
                var type = DepotCatalog.AllBuses[ShiftBus].Type;
                return BodyOfBus(ShiftBus) != null ? BusLoad.For(type) : BusLoad.City;
            }
        }

        /// <summary>DR-0014: all 20 levels and free drive are open from the start. On for a played game; automated runs keep the locked campaign.</summary>
        public bool AllLevelsOpen
        {
            get => _allLevelsOpen;
            set { _allLevelsOpen = value; Progress.AllOpen = value; Menu?.Reshape(); }
        }
        /// <summary>Picking a level puts the player straight into the driver's seat; the depot yard is its own menu entry. On for a played game.</summary>
        public bool DirectStart { get; set; }

        bool _levelsOn, _levelsUnreadable, _advanceLeg, _legChange, _levelWeather;
        int _netLevel, _netLeg;
        float _netDistance;
        ShiftStats _earlierLegs; int _earlierFares;
        List<PlannedBreakdown> _plannedFaults = new List<PlannedBreakdown>();
        readonly HashSet<int> _faultsDone = new HashSet<int>();

        /// <summary>Levels are the way to play. Off in automated runs unless they switch them on.</summary>
        public bool LevelsOn
        {
            get => _levelsOn;
            set
            {
                if (_levelsOn == value) return;
                _levelsOn = value;
                if (value) SelectedLevel = Math.Min(LevelCount, Progress.HighestUnlocked);
                Menu?.Reshape();
            }
        }

        /// <summary>The saved campaign.</summary>
        public LevelProgress Progress { get; private set; } = new LevelProgress();
        /// <summary>The level the next shift plays; 0 is free mode.</summary>
        public int SelectedLevel { get; private set; } = 1;
        /// <summary>The attempt on the road; null in free mode, in automated runs and on a client.</summary>
        public LevelRun Run { get; private set; }
        /// <summary>What the last judged attempt paid and opened.</summary>
        public LevelPayout Payout { get; private set; }
        public bool LevelOver => Run != null && Run.Status != LevelStatus.Running;

        bool IsNetClient => Net != null && Net.Session != null && !Net.Session.IsHost;
        /// <summary>The level of the shift on the road (0: none).</summary>
        public int ActiveLevel => IsNetClient ? _netLevel : Run != null ? Run.Rules.Spec.Number : LevelsOn ? SelectedLevel : 0;
        int ActiveLeg => IsNetClient ? _netLeg : Run != null ? Run.Leg : 0;
        ulong LevelSeed => 1UL + (ulong)ActiveLevel * 104729UL + (ulong)Progress.Attempts[ActiveLevel - 1] * 7919UL + (ulong)ActiveLeg * 31UL;
        int EffectiveStage => !LevelsOn ? Company.Stage : StageForLevels(Company.Stage, Progress.PassedCount, Progression.Stages.Length);

        /// <summary>The rank and garage stage: every <see cref="LevelsPerStage"/> passed levels stand for one old stage; a company that is already further keeps its stage (DR-0009).</summary>
        public static int StageForLevels(int companyStage, int highestPassed, int stageCount) =>
            Mathf.Max(companyStage, Mathf.Min(stageCount - 1, highestPassed / LevelsPerStage));

        // ------------------------------------------------------------ K06 contracts of free mode
        /// <summary>Contracts on the board at once (PROVISIONAL).</summary>
        public const int ContractOffers = 3;
        const string ContractsField = "contracts";
        ulong _companySeed, _contractIndex;
        FreeContract _runContract;

        /// <summary>The contract the next shift takes; null is plain free mode (or a level).</summary>
        public FreeContract SelectedContract { get; private set; }
        /// <summary>The contract being driven or just judged.</summary>
        public FreeContract ActiveContract => Run != null ? _runContract : null;
        /// <summary>What the last judged contract paid.</summary>
        public int ContractCash { get; private set; }
        /// <summary>
        /// Contracts belong to free mode, and to one player for now: a client is told only a level number (ShiftStartParams.Stage),
        /// so it could draw neither the later legs nor the weather of a contract.
        /// </summary>
        public bool ContractsOpen => DemoAllows(DemoFeature.ContractBoard) && LevelsOn && Progress.FreeModeUnlocked && (Net == null || Net.Session == null);

        /// <summary>The contracts on offer: the same company gets the same ones until one of them is passed.</summary>
        public List<FreeContract> ContractBoard() =>
            FreeContracts.Offers(_companySeed, _contractIndex, ContractOffers, EffectiveStage, Economy.Rank, 1, PlannedLoad);

        /// <summary>Take the contract in this place of the board. False when contracts are shut.</summary>
        public bool SelectContract(int place)
        {
            if (!ContractsOpen || place < 0 || place >= ContractOffers || !SelectLevel(0)) return false;
            SelectedContract = ContractBoard()[place];
            return true;
        }

        public void ClearContract() => SelectedContract = null;

        // the seed of the attempt on the road: a level's, or the contract's own
        ulong AttemptSeed => ActiveContract != null ? ActiveContract.Seed + (ulong)Run.Leg * 31UL : LevelSeed;

        void LoadContracts()
        {
            _companySeed = 0; _contractIndex = 0; SelectedContract = null;
            var parts = (Storage.Get(ContractsField) ?? "").Split(' ');
            if (parts.Length == 2 && ulong.TryParse(parts[0], out var seed) && ulong.TryParse(parts[1], out var index)) { _companySeed = seed; _contractIndex = index; }
            else _companySeed = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);        // a new company gets its own board
        }

        /// <summary>Lines may be chosen by hand: whenever free driving may be (see <see cref="SelectLevel"/>).</summary>
        public bool LinesOpen => DemoAllows(DemoFeature.RouteSelect) && (!LevelsOn || Progress.FreeModeUnlocked || AllLevelsOpen);

        /// <summary>Choose what the next shift plays: an open level, or 0 for free mode once every level is passed. False when locked.</summary>
        public bool SelectLevel(int level)
        {
            if (DemoMode && (level < 1 || level > LevelCount)) return false;
            if (level == 0 ? !Progress.FreeModeUnlocked && !AllLevelsOpen : !Progress.CanPlay(level)) return false;
            SelectedLevel = level; SelectedContract = null; NightShift = false;
            return true;
        }

        // ------------------------------------------------------------ days: day N is level N (DayPlan)
        /// <summary>The day to play next (1..LevelCount): the levels passed in a row plus one. Derived; nothing extra is saved.</summary>
        public int Day => DayPlan.DayOf(Progress, LevelCount);
        /// <summary>Something to continue: a level passed or tried.</summary>
        public bool HasCampaign => DayPlan.HasCampaign(Progress);
        /// <summary>False when the save cannot be written (damaged or newer): a new game would be lost at once.</summary>
        public bool CanStartOver => !_levelsUnreadable && !_bestUnreadable && (Storage == null || !Storage.ReadOnly);

        /// <summary>Make today's day the level to play. False in an online lobby with the level locked.</summary>
        public bool ContinueDay() => SelectLevel(Day);

        /// <summary>
        /// New game: the campaign (levels passed, best times, attempts) starts again at day 1. Cash, rank, buses and cosmetics are kept.
        /// A save this build cannot read is left alone and false is returned.
        /// </summary>
        public bool NewGame()
        {
            if (!CanStartOver) return false;
            AbandonLevel();
            Progress = DayPlan.Fresh(Progress);
            SelectedContract = null; NightShift = false;
            SelectedLevel = 1;
            SaveCompany();
            Menu?.Reshape();
            return true;
        }

        /// <summary>The line (index into <see cref="Lines"/>) that drives this route folder.</summary>
        public int LineOf(in LegFacts leg)
        {
            if (leg.Folder == LevelRoutes.Downtown.Folder) return 0;
            string id = DepotCatalog.IdOf(leg.Folder);
            for (int i = 0; i < Lines.Count; i++) if (Lines[i].Id == id) return i;
            Debug.LogError("No line for level route " + leg.Folder);
            return 0;
        }

        /// <summary>Host: put the chosen level into the start parameters; the existing stage field carries it, the line is its first leg.</summary>
        public ShiftStartParams WithLevel(ShiftStartParams p)
        {
            if (ResumeShiftParams(ref p)) return p;
            p.Stage = 0;
            if (LevelsOn && SelectedLevel > 0) { p.Stage = SelectedLevel; p.RouteIndex = LineOf(LegsOf(SelectedLevel)[0]); }
            else if (NightChosen) p.Stage = NightStage;
            return p;
        }

        // ------------------------------------------------------------ building the shift

        /// <summary>Called by SpawnBus before the world is made: a new attempt (unless this is its next leg) and the leg's road.</summary>
        void PrepareLevel()
        {
            _advanceLeg = false;
            _dueLeg = -1;
            if (!_legChange) Punctual = new Punctuality();
            if (!_legChange)
            {
                Run = null; Payout = default; _runContract = null; ContractCash = 0; _earlierLegs = default; _earlierFares = 0; _earlierStowed = 0; _earlierVips = 0; _faultsDone.Clear(); _plannedFaults.Clear();
                _netDistance = 0f; if (IsNetClient) { _netLeg = 0; _netLegKnown = false; }
                if (!IsNetClient && LevelsOn && SelectedLevel > 0)
                {
                    Run = new LevelRun(RulesFor(SelectedLevel, Net?.Session?.PlayerCount ?? 1));
                    _plannedFaults = Run.Rules.PlanBreakdowns(LevelSeed);
                }
                else if (SelectedContract != null && SelectedLevel == 0 && ContractsOpen)
                {
                    _runContract = SelectedContract.ForBus(PlannedLoad);        // the bus may have been changed since the board was drawn
                    Run = new LevelRun(_runContract.Rules);
                    _plannedFaults = new List<PlannedBreakdown>(_runContract.Breakdowns);
                }
                ResumeLevel();
            }
            if (ShiftHud != null) ShiftHud.LevelLine = ShiftHud.LevelLimits = ShiftHud.LevelTime = ShiftHud.LevelSchedule = ShiftHud.LevelAlert = ShiftHud.LevelTitle = ShiftHud.LevelResult = "";
            int level = ActiveLevel;
            if (level > 0) ApplySelection(ShiftBus, LineOf(LegsOf(level)[Mathf.Min(ActiveLeg, LegsOf(level).Count - 1)]));
            else if (Run != null) ApplySelection(ShiftBus, LineOf(Run.Rules.Legs[Mathf.Min(Run.Leg, Run.Rules.Legs.Count - 1)]));
        }

        // every shift and leg drives the bus as the company has upgraded it (DR-0017)
        DemoShift NewShift() { var shift = BuildShift(); if (DemoAllows(DemoFeature.Upgrades)) shift.Equip(Shop); StaffRiders(shift); return shift; }

        DemoShift BuildShift()
        {
            if (Run == null) return TransitShiftOrNull() ?? new DemoShift(_stopDistances, archetypeCards: ArchetypeCards, seats: BusSeatCount, capacity: BusCapacity, prioritySeats: BusPrioritySeats, night: NightRulesNow);
            return new DemoShift(_stopDistances, AttemptSeed, ArchetypeCards, Run.Rules.MinWaiting, Run.Rules.MaxWaiting, BusSeatCount, BusCapacity, BusPrioritySeats) { AutoCools = true };
        }

        void ApplyLevelWeather()
        {
            if (Weather == null || Args.Contains("-ttWeather")) return;
            if (ApplyTransitWeather()) return;
            if (Shift != null && Shift.Night != null) { Weather.Apply("night"); _levelWeather = true; return; }
            int level = ActiveLevel;
            if (level > 0 || Run != null) { Weather.Apply(LevelTable.PresetName(level > 0 ? LevelTable.Get(level).Sky : Run.Rules.Spec.Sky)); _levelWeather = true; return; }
            if (!_levelWeather) return;
            _levelWeather = false;
            Weather.Apply(ToyboxWeather.Requested());
            if (!Application.isBatchMode && !UnderTestRunner && DayMinutes > 0f) Weather.StartDay(DayMinutes * 60f, 0.36f);
        }

        // ------------------------------------------------------------ playing

        /// <summary>The bus cannot run properly: a fuse, a flat tyre, an empty tank or a boiling engine.</summary>
        public bool BrokenDown
        {
            get { var m = Shift.Mechanic; return m.FuseBlown || m.TyreFlat || m.OutOfFuel || m.Overheating; }
        }

        float RouteLength
        {
            get { float total = 0f; for (int c = 0; c < _route.ChunkCount; c++) total += _route.GetChunk(c).Value.LengthMeters; return total; }
        }

        // ------------------------------------------------------------ the timetable (DR-0028): it counts, it does not judge

        /// <summary>Stops of this shift reached in time.</summary>
        public Punctuality Punctual { get; private set; } = new Punctuality();
        float[] _due; int _dueLeg = -1;

        bool Timetabled => Run != null && ActiveContract == null;

        void KeepTimetable()
        {
            if (!Timetabled || _advanceLeg) return;       // until the next leg's bus is there, the road is the old one
            if (_dueLeg != Run.Leg)
            {
                _dueLeg = Run.Leg;
                _due = Timetable.ForLeg(Run.Rules, Run.Leg, _stopDistances, Timetable.LegStartSec(Run.Rules, Run.Leg));
                Punctual.StartLeg(Shift.StopCount, Shift.Served, Shift.Missed);
            }
            Punctual.Observe(Shift.Served, Shift.Missed, Run.ElapsedSec, _due);
        }

        int NextDueSec()
        {
            int next = View.NextStop;
            return !Timetabled || _dueLeg != Run.Leg || next < 0 || next >= _due.Length ? -1 : Mathf.FloorToInt(_due[next]);
        }

        /// <summary>The time of day, and by when the next stop is due.</summary>
        void WriteSchedule(ShiftHud hud, int level, float elapsedSec, int dueSec)
        {
            int start = Timetable.StartSecFor(LevelTable.Get(level).Sky);
            hud.LevelTime = Timetable.Clock(start, elapsedSec);
            if (dueSec < 0) return;
            hud.LevelLate = !Timetable.OnTime(dueSec, elapsedSec);
            hud.LevelSchedule = string.Format(_loc.T(hud.LevelLate ? "level.hud.schedule.late" : "level.hud.schedule"), Timetable.Clock(start, dueSec));
        }

        void StepLevel(float dt)
        {
            KeepTimetable();
            float progress = Mathf.Clamp01(BusDistance / RouteLength);
            for (int i = 0; i < _plannedFaults.Count; i++)
            {
                var fault = _plannedFaults[i];
                if (_faultsDone.Contains(i) || fault.Leg != Run.Leg || progress < fault.At01) continue;
                _faultsDone.Add(i);
                Shift.Mechanic.Fault(fault.Kind == BreakdownKind.Fuse ? MechanicFault.Fuse : fault.Kind == BreakdownKind.Tyre ? MechanicFault.Tyre : MechanicFault.Overheat);
                Tell("level.breakdown", GameSound.RoadHit);
            }
            bool done = Shift.Finished;
            int leg = Run.Leg;
            var status = Run.Step(new LevelInput
            {
                Dt = ClockHeld ? 0f : dt, BusHealth01 = BusHealth01, BrokenDown = BrokenDown, LegProgress01 = progress, LegCompleted = done,
                // whoever is still aboard at the end of a route did not get where they were going
                LegAngryLeavers = Shift.LeftAngry + (done ? Shift.Aboard : 0), LegMissedStops = Shift.Missed
            });
            if (status != LevelStatus.Running) FinishLevel();
            else if (Run.Leg != leg)
            {
                _earlierLegs = LevelStats(); _earlierFares += Shift.Fares; _earlierStowed += Bags.StowedCount; _earlierVips += Shift.VipsDelivered;
                _advanceLeg = true;
            }
        }

        /// <summary>What the whole level did so far, the leg on the road included.</summary>
        public ShiftStats LevelStats()
        {
            var now = Stats();
            return new ShiftStats
            {
                Stops = _earlierLegs.Stops + now.Stops, Missed = _earlierLegs.Missed + now.Missed, Delivered = _earlierLegs.Delivered + now.Delivered,
                LeftAngry = _earlierLegs.LeftAngry + now.LeftAngry, Mistakes = _earlierLegs.Mistakes + now.Mistakes
            };
        }

        /// <summary>The next leg of the same shift: another road, a fresh bus, the same crew at the same stations and the same clock.</summary>
        void AdvanceLeg()
        {
            var operators = ShiftHud.Order.Select(OperatorOf).ToArray();
            var crew = View.Crew.Select(c => c.Player).ToArray();
            TrackDelivered();
            _legChange = true; SpawnBus(LocalInput); _legChange = false;
            Net?.Link?.ForgetDrivers();
            _restoringCrew = true;                 // the same crew at the same stations: the planner must not shuffle them
            TakeStationFor(Me, null);
            foreach (var player in crew) { AddCrew(new PlayerId(player)); if (!_planOrder.Contains(new PlayerId(player))) _planOrder.Add(new PlayerId(player)); }
            for (int i = 0; i < operators.Length; i++) if (!operators[i].IsNone) TakeStationFor(operators[i], ShiftHud.Order[i]);
            _restoringCrew = false;
            Parked = false;
            var legs = Run.Rules.Legs;
            Notice = string.Format(_loc.T("level.leg"), Run.Leg + 1, legs.Count, _loc.T(Lines[LineOf(legs[Run.Leg])].NameKey)); _noticeFor = NoticeSeconds * 2f;
        }

        // the host's status names the leg; until one has arrived, a client sees the route distance start again
        void FollowNetLeg()
        {
            if (!IsNetClient || _netLevel == 0) return;
            float distance = View.BusDistance;
            var legs = LegsOf(_netLevel);
            int leg = _netLeg;
            if (View.StatusReceived && View.LevelNumber == _netLevel) { _netLegKnown = true; leg = Mathf.Min(View.Leg, legs.Count - 1); }
            else if (!_netLegKnown && _netDistance - distance > NewLegDropM) leg = Mathf.Min(_netLeg + 1, legs.Count - 1);
            if (leg > _netLeg)
            {
                _netLeg = leg;
                _legChange = true; SpawnBus(LocalInput); _legChange = false;
                distance = 0f;
            }
            _netDistance = distance;
        }

        // ------------------------------------------------------------ the result

        /// <summary>Give up the running attempt (restart, quit, the host ends the shift): it counts as failed.</summary>
        public void AbandonLevel()
        {
            if (Run == null || Run.Status != LevelStatus.Running || Run.ElapsedSec <= FreeLookSeconds) return;
            Run.Abandon();
            FinishLevel();
            SettleCareer();
        }

        // Closing the game is no verdict for the others: they keep the checkpoint and may finish the level, which must still pay them.
        bool _quitting;
        void OnApplicationQuit() { _quitting = true; AbandonLevel(); SaveFuel(); Storage?.Flush(); _platform?.Shutdown(); }

        void FinishLevel()
        {
            bool passed = Run.Status == LevelStatus.Passed;
            var stats = LevelStats();
            if (_runContract == null) { Payout = Progress.Record(Run, Progression.Quality(stats), passed ? Progression.Stars(stats) : 0); ShiftCash = Payout.Cash; }
            else
            {
                Payout = default;
                ShiftCash = ContractCash = _runContract.Pay(Run);
                if (passed) { _contractIndex += ContractOffers; SelectedContract = null; }      // the board moves on; a failed contract stays chosen
            }
            _judgedCases = StowedCases;             // what lies in the bay now is what gets paid and said
            if (passed) ShiftCash += StowTip + VipTip;       // cases in the luggage bay and VIPs: tips on top of a passed shift
            if (passed) TellStowed();
            ShiftStars = passed ? Progression.Stars(stats) : 1;     // never 0: 0 means "still running"
            Progression.Parts(stats, out _partServed, out _partKept, out _partCare, out _partQuality);
            _promoted = false;
            BookLevelWallet(passed);
            CareerRunEnded(passed, stats, TerribleTransit.Economy.LedgerKind.Level);
            if (passed) ReportAchievementFacts(stats, true); else TrackFailedShift();
            SaveCompany();
            IssueReceipt(_runContract == null ? ReceiptKind.Level : ReceiptKind.Contract, passed, stats);
            StopDirector();
            if (passed && _runContract == null && Run.Rules.Spec.Number < LevelCount) SelectedLevel = Run.Rules.Spec.Number + 1;      // the lobby and the day card offer the next one
            Audio.Play(passed ? GameSound.StopChime : GameSound.Bump, passed ? "sfx.level.pass" : TerribleTransit.Audio.AudioActionIds.LevelFail(Run.Reason.ToString()));
            Menu?.Reshape();
        }

        void BookLevelWallet(bool passed)
        {
            double before = Economy.Get(Economy_Cash);
            Economy.AwardFare("level:" + _shiftId, ShiftCash, _bonus.For(ShiftCash));
            if (passed)
            {
                Economy.Award("rep:" + _shiftId, Currency.Reputation, TerribleTransit.Meta.Ranks.ReputationForShift(ShiftStars));
                Economy.RecordStars(_shiftId, ShiftStars);
                Economy.Rank = TerribleTransit.Meta.Ranks.For(Economy.Get(Currency.Reputation));
            }
            NoteCash(TerribleTransit.Economy.LedgerKind.Level, before);
            if (!ShopOpen) return;
            double bonus = Economy.Get(Economy_Cash) - before - ShiftCash;
            ShiftHud.Extra = string.Format(_loc.T("game.result.wallet"), Math.Round(Economy.Get(Economy_Cash)), Math.Round(Math.Max(0d, bonus)), Economy.StarsRolling.ToString("0.0")) + "\n" + RankLine();
        }

        const Currency Economy_Cash = Currency.Cash;

        /// <summary>m:ss, rounded up, for the clock of a level.</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return s / 60 + ":" + (s % 60).ToString("00");
        }

        /// <summary>The level part of the HUD, rewritten with the rest of its text.</summary>
        void WriteLevelHud()
        {
            var hud = ShiftHud;
            int level = ActiveLevel;
            hud.LevelsMode = LevelsOn || level > 0 || Run != null;
            hud.LevelLine = hud.LevelLimits = hud.LevelTime = hud.LevelSchedule = hud.LevelAlert = hud.LevelTitle = hud.LevelResult = "";
            hud.LevelLate = false;
            hud.HideSummary = false;
            hud.LevelSecondsLeft = -1f;
            if (IsNetClient) { WriteClientLevelHud(hud); return; }
            if (Run == null) return;
            var rules = Run.Rules;
            hud.HideSummary = true;           // the end of a route is not the end of the level
            hud.LevelSecondsLeft = Run.RemainingSec;
            var contract = ActiveContract;
            hud.LevelLine = contract != null ? string.Format(_loc.T("contract.hud.line"), Run.Leg + 1, rules.Legs.Count, Clock(Run.RemainingSec))
                : string.Format(_loc.T("level.hud.line"), level, Run.Leg + 1, rules.Legs.Count, Clock(Run.RemainingSec));
            hud.LevelLimits = string.Format(_loc.T("level.hud.limits"), Run.Angry, rules.MaxAngry, Run.MissedStops, rules.MaxMissedStops);
            if (!LevelOver)
            {
                if (Timetabled) WriteSchedule(hud, level, Run.ElapsedSec, NextDueSec());
                if (Run.BrokenDownSec > 0f) hud.LevelAlert = string.Format(_loc.T("level.hud.broken"), Mathf.CeilToInt(rules.BreakdownGraceSec - Run.BrokenDownSec));
                return;
            }
            bool passed = Run.Status == LevelStatus.Passed;
            var stats = LevelStats();
            var lines = new List<string>();
            if (!passed) lines.Add(_loc.T("level.fail." + Run.Reason.ToString().ToLowerInvariant()));
            lines.Add(string.Format(_loc.T("level.result.time"), Clock(Run.ElapsedSec), Clock(rules.TimeLimitSec)));
            if (Timetabled && Punctual.Timed > 0) lines.Add(string.Format(_loc.T("level.result.on_time"), Punctual.InTime, Punctual.Timed));
            lines.Add(hud.LevelLimits);
            lines.Add(string.Format(_loc.T("game.summary.delivered"), stats.Delivered));
            lines.Add(string.Format(_loc.T("game.summary.fares"), _earlierFares + Shift.Fares));
            if (passed)
            {
                lines.Add(string.Format(_loc.T("game.result.stars"), ShiftStars));
                lines.Add(string.Format(_loc.T("game.result.parts"), _partServed, _partKept, _partCare, _partQuality));
            }
            else lines.Add(string.Format(_loc.T("level.result.driven"), Mathf.RoundToInt(Run.Progress01 * 100f)));
            if (contract != null)
                foreach (var goal in contract.Goals)
                    lines.Add(string.Format(_loc.T(goal.Met(Run) ? "contract.goal.met" : "contract.goal.unmet"), GoalText(goal), goal.Bonus));
            if (passed && StowTip > 0) lines.Add(StowLine());
            if (passed && VipTip > 0) lines.Add(VipLine(Vips));
            lines.Add(string.Format(_loc.T("game.result.cash"), ShiftCash));
            if (Payout.Unlocked && rules.Spec.Number < LevelCount) lines.Add(string.Format(_loc.T("level.result.unlocked"), rules.Spec.Number + 1));
            if (Payout.FreeModeJustUnlocked) lines.Add(_loc.T("level.result.free"));
            if (DemoMode && passed && Progress.PassedCount >= LevelCount) lines.Add(_loc.T("level.result.demo_done"));
            if (hud.Extra.Length > 0) lines.Add(hud.Extra);
            if (Link != null) lines.Add(_loc.T("level.result.end_host"));   // alone the results page opens by itself
            hud.LevelTitle = contract != null ? _loc.T(passed ? "contract.result.passed" : "contract.result.failed")
                : string.Format(_loc.T(passed ? "level.result.passed" : "level.result.failed"), level);
            hud.LevelResult = string.Join("\n", lines);
        }

        /// <summary>One optional goal in words.</summary>
        public string GoalText(in ContractGoal goal) =>
            string.Format(_loc.T(goal.Key), goal.Kind == ContractGoalKind.FinishWithin ? Clock(goal.Target) : ((int)goal.Target).ToString());

        void LoadLevels()
        {
            LoadContracts();
            string saved = Storage.Get(LevelsField);
            _levelsUnreadable = false; _bestUnreadable = false; Progress = new LevelProgress();
            // a campaign this build cannot read is left as it is in the file
            if (saved != null) { if (LevelProgress.TryParse(saved, out var p)) Progress = p; else _levelsUnreadable = true; }
            string best = Storage.Get(LevelBestField);
            if (best != null) _bestUnreadable = !Progress.ReadBest(best);
            Progress.AllOpen = AllLevelsOpen;
            SelectedLevel = Math.Min(LevelCount, Progress.HighestUnlocked);
        }
    }
}
