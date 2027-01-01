using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Stops and passengers of the demo: who waits where, boarding and alighting when the bus halts at a stop, fares and moods.
    /// Pure C#; the scene only draws it. The door and the conductor run themselves (Clunky Auto) unless a player mans them.
    /// All numbers are PROVISIONAL.
    /// </summary>
    public sealed partial class DemoShift
    {
        public struct Complaint { public int PassengerId; public float SpeedKph, Lurch, Age; public bool Genuine; }
        public const float LuggageChance = 0.35f, AutoStrapSec = StationDefaults.AutoStrapSec, ComplaintSec = StationDefaults.ComplaintSec, UpheldCheer = StationDefaults.UpheldCheer, WrongRulingUpset = StationDefaults.WrongRulingUpset;

        public const float DockDistanceM = 12f, DockSpeedMps = 0.5f, AutoEfficiency = 0.6f, PeeveSpeedMps = 17f, PeeveLurchMps2 = 4f;
        public const float DisputeChance = 0.2f, PassChance = 0.2f, DisputeUpset = 0.6f;
        public const float CoolAmount = 30f, CoolAbove = 70f, ServiceBelow = 50f, AutoRepairSec = StationDefaults.AutoRepairSec;
        public const int Seats = 24, PrioritySeats = 4, Capacity = 26, Fare = 2, MinWaiting = 2, MaxWaiting = 6;   // seats and capacity: the approved layout (DR-0004)

        readonly float[] _stops; readonly bool[] _done;
        readonly int _priority;
        /// <summary>Seats and riders allowed aboard the bus of this shift.</summary>
        public int SeatCount { get; }
        public int MaxAboard { get; }
        readonly List<PassengerAgent>[] _waiting;
        readonly List<PassengerAgent> _pending = new List<PassengerAgent>();   // admitted at the door, not through it yet
        readonly Dictionary<string, float> _world = new Dictionary<string, float> { { "bus.noise", 40f }, { "bus.ramp_deployed", 1f } };
        readonly DeterministicRng _rng;
        float _boardTimer; int _nextId = 1;

        float _fareTimer, _repairTimer, _strapTimer;
        readonly List<Complaint> _complaints = new List<Complaint>();

        public NavigatorLogic Navigator { get; } = new NavigatorLogic();
        /// <summary>C11: the navigator's map, one node per stop, with the bus projected on it (see MapPosition).</summary>
        public NavigatorMap Map { get; }
        public MapPosition ProjectOnMap(float busDistanceM) => Map.Project(busDistanceM);
        /// <summary>The shared world state the Rule Cards are tested against (read only).</summary>
        public IReadOnlyDictionary<string, float> World => _world;
        /// <summary>D06 Needs Board data: every passenger aboard with mood, boredom and the needs from their Rule Card.</summary>
        public List<NeedsBoardRow> NeedsBoard() => PassengerNeeds.Board(Sim.Agents, _world);

        // C17 crew fatigue: who mans which station (set by the game each frame; PlayerId.None = nobody)
        readonly Dictionary<StationId, PlayerId> _crew = new Dictionary<StationId, PlayerId>();
        public void SetCrew(StationId station, PlayerId player) { if (player.IsNone) _crew.Remove(station); else _crew[station] = player; }
        public PlayerId CrewAt(StationId station) => _crew.TryGetValue(station, out var p) ? p : PlayerId.None;
        /// <summary>Fatigue 0..1 of whoever mans the station (0 when nobody does).</summary>
        public float Fatigue(StationId station) { var p = CrewAt(station); return p.IsNone ? 0f : Supervisor.Fatigue(p); }
        /// <summary>Manned stations and their crew's fatigue, most tired first (ties by station order) - the crew half of the Needs Board.</summary>
        public List<KeyValuePair<StationId, float>> CrewFatigue()
        {
            var list = new List<KeyValuePair<StationId, float>>();
            foreach (var kv in _crew) list.Add(new KeyValuePair<StationId, float>(kv.Key, Supervisor.Fatigue(kv.Value)));
            list.Sort((a, b) => { int c = b.Value.CompareTo(a.Value); return c != 0 ? c : ((int)a.Key).CompareTo((int)b.Key); });
            return list;
        }
        /// <summary>The manned supervisor's rest call: sends the most tired crew member on a break (fatigue back to 0, then a cooldown).</summary>
        public Result RestCallAction()
        {
            var tired = CrewFatigue();
            if (tired.Count == 0 || !(tired[0].Value > 0f)) return Result.Fail(ErrorCode.InvalidState, "nobody tired");
            return Supervisor.CallRest(_crew[tired[0].Key]);
        }
        public RoofLogic Roof { get; } = new RoofLogic();
        public SupervisorLogic Supervisor { get; } = new SupervisorLogic();
        public IReadOnlyList<Complaint> Complaints => _complaints;
        public bool NavigatorManned, RoofManned, SupervisorManned;
        public int Unstrapped { get { int n = 0; foreach (var l in Roof.Items) if (!l.Strapped) n++; return n; } }

        public MechanicLogic Mechanic { get; } = new MechanicLogic();
        /// <summary>B06: what is broken on the bus. Its sources live in <see cref="Breakdowns"/>; the Mechanic repairs it.</summary>
        public BusDamage Damage { get; } = new BusDamage();
        /// <summary>Pieces of litter lying in the cabin (DR-0035): each one wears riders' mood down a little.</summary>
        public int Litter;
        public const float LitterMoodPerSec = 0.0006f;       // PROVISIONAL: six pieces come close to a dark cabin
        /// <summary>Unmanned: Clunky Auto repairs one failure after this many seconds standing still (added up). PROVISIONAL.</summary>
        public const float AutoDamageRepairSec = StationDefaults.AutoDamageRepairSec;
        /// <summary>Mood lost per second by everyone aboard while the lights are out. PROVISIONAL.</summary>
        public const float DarkMoodPerSec = 0.004f;
        float _damageTimer; readonly bool _archetypeCards;
        /// <summary>Unmanned: do failed systems mend themselves while the bus stands? On for automated runs and the simulator; off
        /// in a played game, where damage stays until somebody repairs it.</summary>
        public bool AutoRepairsDamage = true;
        public EntertainerLogic Entertainer { get; } = new EntertainerLogic();
        public bool MechanicManned, EntertainerManned;
        /// <summary>Levels: an overheated engine counts as broken down, so Clunky Auto has to cool it like any other fault.</summary>
        public bool AutoCools;
        /// <summary>Unmanned doors open and close themselves. On for automated runs and the simulator; off in a played game, where
        /// somebody presses (DR-0022).</summary>
        public bool AutoDoors = true;
        /// <summary>Is anybody still on the way through the door? Then it does not shut on them.</summary>
        public System.Func<bool> DoorwayOccupied;
        /// <summary>How hard the engine is being pushed, 0..1.</summary>
        public float Throttle01;

        public PassengerSimulation Sim { get; }
        /// <summary>B04: the shift's one body budget, checked after every change. The simulation promotes through it and the crowd's ragdolls count in it.</summary>
        public TerribleTransit.Sim.CheckedBodyBudget Bodies { get; } = new TerribleTransit.Sim.CheckedBodyBudget();
        public DoorLogic Door { get; } = new DoorLogic();
        /// <summary>D02: passengers who block the door jam it (see <see cref="DoorRefusal"/>). On for a played game; automated runs ask for it.</summary>
        public bool RefusingPassengers;
        /// <summary>How often a passenger has stood in the closing door on this shift or leg.</summary>
        public int RefusalJams { get; private set; }
        /// <summary>Trouble on board that nobody dealt with: counted with the mistakes.</summary>
        public int IncidentsIgnored { get; internal set; }

        /// <summary>Who on board could have something go wrong. The game and the balance simulator pick from the same people.</summary>
        public void FillIncidentCandidates(List<IncidentCandidate> into)
        {
            into.Clear();
            var agents = Sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.State != PassengerState.Alighted && a.State != PassengerState.Boarding) into.Add(new IncidentCandidate(a.Id, a.ArchetypeId, a.HoldsSeat));
            }
        }

        /// <summary>What an incident's end does to the passengers and to the shift's record.</summary>
        public void ApplyIncident(in IncidentNews news)
        {
            if (news.Outcome == IncidentOutcome.Left) return;
            var agents = Sim.Agents;
            if (news.Outcome == IncidentOutcome.Settled)
            {
                for (int i = 0; i < agents.Count; i++) Sim.AdjustMood(agents[i].Id, IncidentRules.SettledRelief);
                return;
            }
            IncidentsIgnored++;
            var rule = IncidentRules.For(news.Kind);
            if (rule.SelfOnly) Sim.Upset(news.PassengerId, rule.IgnoredMoodHit);
            else for (int i = 0; i < agents.Count; i++) if (agents[i].Id != news.PassengerId) Sim.Upset(agents[i].Id, rule.IgnoredMoodHit);
        }
        readonly DoorRefusal _refusal = new DoorRefusal();
        public ConductorLogic Conductor { get; } = new ConductorLogic();
        public int StopCount => _stops.Length;
        public float StopDistance(int i) => _stops[i];
        public IReadOnlyList<PassengerAgent> Waiting(int stop) => _waiting[stop];
        public int Delivered { get; private set; }
        /// <summary>The archetypes of the passengers who got where they were going on this shift or leg.</summary>
        public IReadOnlyCollection<string> DeliveredTypes => _deliveredTypes;
        readonly HashSet<string> _deliveredTypes = new HashSet<string>(StringComparer.Ordinal);
        public int LeftAngry { get; private set; }
        /// <summary>The passenger worth a tip (DR-0016), or -1.</summary>
        public int VipId { get; private set; } = -1;
        public int VipsDelivered { get; private set; }
        public event Action VipBoarded, VipArrived;
        /// <summary>Cash for a VIP delivered in a good mood (PROVISIONAL, DR-0016).</summary>
        public const int VipTip = 15;
        const ulong VipDraw = 0x56495053454154UL;      // its own draw: the shift's random sequence stays as it was
        public int Fares => Conductor.Collected + _restoredFares;
        public int Missed { get; private set; }
        public int DockedStop { get; private set; } = -1;
        public bool Boarding => _pending.Count > 0;
        /// <summary>Admitted at the docked stop and not through the door yet. They belong to that stop until they are aboard.</summary>
        public IReadOnlyList<PassengerAgent> Pending => _pending;
        /// <summary>A16: every move of every passenger, so that none is lost or counted twice.</summary>
        public BoardingLog Boardings { get; private set; } = new BoardingLog();
        /// <summary>Passenger id of the first unresolved fare dispute, or -1.</summary>
        public int OpenDispute { get { foreach (var t in Conductor.Queue) if (t.Dispute == DisputeState.Open) return t.PassengerId; return -1; } }
        public bool Served(int stop) => _done[stop];
        /// <summary>Set on a night shift, else null.</summary>
        public NightRules Night { get; private set; }
        /// <summary>Night shift: visits where somebody got on or off.</summary>
        public int Calls { get; private set; }
        /// <summary>Night shift: every stop has been served at least once.</summary>
        public bool EveryStopServed => Array.IndexOf(_everServed, false) < 0;
        /// <summary>Night shift: how many stops have not been served even once.</summary>
        public int NeverServed { get { int n = 0; foreach (bool served in _everServed) if (!served) n++; return n; } }
        /// <summary>Every stop has been served or passed.</summary>
        public bool Finished => Night == null ? NextStop < 0 : _ended;
        public int DisputesLost => Conductor.Escalations + _restoredDisputes;
        /// <summary>First stop that is neither served nor passed, or -1.</summary>
        public int NextStop { get { for (int i = 0; i < _done.Length; i++) if (!_done[i]) return i; return -1; } }
        public int Aboard { get { int n = 0; foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) n++; return n; } }
        public int Angry { get { int n = 0; foreach (var a in Sim.Agents) if (a.State == PassengerState.Agitated) n++; return n; } }

        // ------------------------------------------------------------ night: fewer people, and a served stop fills again
        const ulong NightDraw = 0x4E494748544CUL;      // its own draw: a day shift's random sequence stays as it was
        readonly DeterministicRng _night;
        readonly int _minWaiting, _maxWaiting;
        readonly float[] _reopenIn;
        readonly bool[] _called, _everServed;
        bool _ended;

        int Thinned(int people)
        {
            int kept = 0;
            for (int k = 0; k < people; k++) if (_night.NextFloat() < Night.Density) kept++;
            return kept;
        }

        void StayQuiet(int stop)
        {
            _everServed[stop] = true;
            _reopenIn[stop] = Night.QuietMinSec + _night.NextFloat() * (Night.QuietMaxSec - Night.QuietMinSec);
        }

        // one call per visit, however many get on and off
        void CountCall(int stop)
        {
            if (Night == null || stop < 0 || _called[stop]) return;
            _called[stop] = true; Calls++;
        }

        // the stop the bus stands at waits: a parked bus must not farm it
        void ReopenStops(float dt)
        {
            if (Night == null || _ended) return;
            for (int i = 0; i < _done.Length; i++)
            {
                if (!_done[i] || i == DockedStop) continue;
                _reopenIn[i] -= dt;
                if (_reopenIn[i] > 0f) continue;
                _done[i] = false; _called[i] = false;
                int people = Thinned(_minWaiting + (int)(_night.NextFloat() * (_maxWaiting - _minWaiting + 1)));
                AddCrowdAt(i, Math.Min(people, _maxWaiting - _waiting[i].Count), _night);
            }
        }

        public DemoShift(IReadOnlyList<float> stopDistances, ulong seed = 1, bool archetypeCards = false, int minWaiting = MinWaiting, int maxWaiting = MaxWaiting,
            int seats = Seats, int capacity = Capacity, int prioritySeats = PrioritySeats, NightRules night = null)
        {
            SeatCount = seats; MaxAboard = capacity; _priority = prioritySeats;
            _archetypeCards = archetypeCards;
            Night = night; _minWaiting = minWaiting; _maxWaiting = maxWaiting; _night = new DeterministicRng(seed ^ NightDraw);
            if (stopDistances == null || stopDistances.Count == 0) throw new ArgumentException("a shift needs stops", nameof(stopDistances));
            _stops = new float[stopDistances.Count]; for (int i = 0; i < _stops.Length; i++) _stops[i] = stopDistances[i];
            Array.Sort(_stops);
            _done = new bool[_stops.Length]; _waiting = new List<PassengerAgent>[_stops.Length];
            _reopenIn = new float[_stops.Length]; _called = new bool[_stops.Length]; _everServed = new bool[_stops.Length];
            _rng = new DeterministicRng(seed);
            Sim = new PassengerSimulation(Bodies, seed);
            Sim.SetLayout(seats, prioritySeats, capacity);
            Sim.Alighted += id => Boardings.Move(id, Berth.Alighted, -1);
            Sim.Escalated += (id, act) =>
            {
                if (act == EscalationAction.LeaveEarly) LeftAngry++;
                if (act == EscalationAction.Complain || act == EscalationAction.CallSupervisor) AddComplaint(id);
            };
            var events = new List<CallOut>(); for (int i = 0; i < _stops.Length; i++) events.Add(new CallOut { Key = i.ToString(), DistanceMeters = _stops[i] });
            Navigator.SetEvents(events);
            Map = NavigatorMap.FromDistances(_stops);

            var ids = new List<string>(PassengerBehaviours.ArchetypeIds); ids.Sort(StringComparer.Ordinal);
            int next = 1;
            for (int s = 0; s < _stops.Length; s++)
            {
                _waiting[s] = new List<PassengerAgent>();
                if (s == _stops.Length - 1) continue;            // terminus: nobody boards
                int n = minWaiting + (int)(_rng.NextFloat() * (maxWaiting - minWaiting + 1)); n = Math.Min(n, maxWaiting);
                if (night != null) n = Thinned(n);
                for (int k = 0; k < n; k++)
                {
                    string arch = ids[Math.Min(ids.Count - 1, (int)(_rng.NextFloat() * ids.Count))];
                    _waiting[s].Add(new PassengerAgent(next, arch, Card(arch, next)));
                    Boardings.Move(next, Berth.Waiting, s);
                    next++;
                }
            }
            _nextId = next;
            var waiting = new List<int>(); foreach (var list in _waiting) foreach (var a in list) waiting.Add(a.Id);
            if (waiting.Count > 0) VipId = waiting[Math.Min(waiting.Count - 1, (int)(new DeterministicRng(seed ^ VipDraw).NextFloat() * waiting.Count))];
        }

        // the VIP among those about to get out: they tip only when they are not already fed up
        PassengerAgent ContentVip()
        {
            foreach (var a in Sim.Agents) if (a.Id == VipId) return a.State != PassengerState.Alighted && a.State != PassengerState.Agitated ? a : null;
            return null;
        }

        void CountVip(PassengerAgent vip)
        {
            if (vip == null || vip.State != PassengerState.Alighted) return;
            VipsDelivered++; VipArrived?.Invoke();
        }

        // the archetype's own card (live game) plus the two peeves every demo passenger has
        RuleCardData Card(string arch, int id)
        {
            var card = (_archetypeCards ? ArchetypeRuleCards.Create(arch, "demo" + id) : null) ?? new RuleCardData { CardId = "demo" + id, ArchetypeId = arch };
            card.PeeveAny.Add(new Condition("bus.speed", CompareOp.Gt, PeeveSpeedMps));
            card.PeeveAny.Add(new Condition("bus.lurch", CompareOp.Gt, PeeveLurchMps2));
            return card;
        }

        /// <summary>A crowd turns up at a stop that has not been served yet (a route event). Uses the caller's random numbers so the shift's own sequence is not disturbed. Returns how many were added.</summary>
        public int AddCrowdAt(int stop, int count, DeterministicRng rng)
        {
            if (stop < 0 || stop >= _stops.Length - 1 || _done[stop] || count <= 0 || rng == null) return 0;
            var ids = new List<string>(PassengerBehaviours.ArchetypeIds); ids.Sort(StringComparer.Ordinal);
            for (int k = 0; k < count; k++)
            {
                string arch = ids[Math.Min(ids.Count - 1, (int)(rng.NextFloat() * ids.Count))];
                _waiting[stop].Add(new PassengerAgent(_nextId, arch, Card(arch, _nextId)));
                Boardings.Move(_nextId, Berth.Waiting, stop);
                _nextId++;
            }
            return count;
        }

        /// <summary>The door button: open when closed, close when open. Closing on someone still boarding jams the door; with a figure
        /// still on the way through it is refused.</summary>
        public Result DoorAction(float speedMps)
        {
            if (Door.State != DoorState.Open && Door.State != DoorState.Opening) return Door.Open(speedMps);
            if (DoorwayOccupied != null && DoorwayOccupied()) return Result.Fail(ErrorCode.InvalidState, "doorway");
            return Door.Close();
        }

        /// <summary>The manned conductor's button: settle an open dispute first, otherwise take the next fare.</summary>
        public Result ConductorAction()
        {
            int dispute = OpenDispute;
            if (dispute >= 0) return Conductor.Resolve(dispute, true);
            var r = Conductor.ServeNext();
            return r.IsOk ? Result.Ok : r.AsResult();
        }

        /// <summary>The manned mechanic's button: fixes the most urgent thing that can be fixed right now.</summary>
        public Result MechanicAction(float speedMps)
        {
            if (Mechanic.FuseBlown) return Mechanic.ReplaceFuse();
            if (Damage.AnyFailed && Math.Abs(speedMps) <= BusDamage.RepairMaxSpeedMps) return Mechanic.RepairSystem(Damage, FirstFailed(), speedMps);
            if (Mechanic.Heat > CoolAbove) return Mechanic.Cool(CoolAmount);
            if (Mechanic.TyreHealth < ServiceBelow) return Mechanic.ReplaceTyre(speedMps);
            if (Mechanic.Fuel < ServiceBelow && !Mechanic.MeteredFuel) return Mechanic.Refuel(MechanicLogic.FuelTank, speedMps);      // bought fuel goes in at a pump
            if (Damage.AnyFailed) return Result.Fail(ErrorCode.Denied, "bus moving");
            return Result.Fail(ErrorCode.InvalidState, "nothing to fix");
        }

        BusSystem FirstFailed()
        {
            for (int i = 0; i < BusDamage.SystemCount; i++) if (Damage.IsFailed((BusSystem)i)) return (BusSystem)i;
            return BusSystem.Engine;
        }

        /// <summary>One bit per failed <see cref="BusSystem"/>.</summary>
        public byte BrokenMask
        {
            get { int m = 0; for (int i = 0; i < BusDamage.SystemCount; i++) if (Damage.IsFailed((BusSystem)i)) m |= 1 << i; return (byte)m; }
        }

        /// <summary>The manned entertainer's button: off, radio, karaoke, off...</summary>
        public Result EntertainerAction() => Entertainer.SetMode(
            Entertainer.Mode == EntertainerMode.Off ? EntertainerMode.Radio : Entertainer.Mode == EntertainerMode.Radio ? EntertainerMode.Karaoke : EntertainerMode.Off);

        /// <summary>C16: mood lift every passenger aboard gets from one PA announcement (manned; Clunky Auto scales it by its efficiency).</summary>
        public const float PaMoodBoost = StationDefaults.PaMoodBoost;

        /// <summary>The manned entertainer's PA: an announcement in the current genre that lifts everyone aboard once, then a cooldown.</summary>
        public Result PaAction()
        {
            var r = Entertainer.SetMode(EntertainerMode.PA, Entertainer.Genre);
            if (!r.IsOk) return r;
            float boost = StationTuning.Active.PaMoodBoost * (EntertainerManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency);
            var agents = Sim.Agents; for (int i = 0; i < agents.Count; i++) Sim.AdjustMood(agents[i].Id, boost);
            return r;
        }

        /// <summary>The manned entertainer's genre choice: next of the five genres, keeping the music mode. Not during a PA announcement.</summary>
        public Result GenreAction()
        {
            if (Entertainer.Mode == EntertainerMode.PA) return Result.Fail(ErrorCode.InvalidState, "pa on air");
            return Entertainer.SetMode(Entertainer.Mode, (Entertainer.Genre + 1) % 5);
        }

        void TickMechanic(float dt, float speedMps)
        {
            Mechanic.Update(dt, speedMps, Throttle01, MechanicManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency);
            if (MechanicManned || !AutoRepairsDamage || !Damage.AnyFailed) _damageTimer = 0f;
            else if (speedMps <= BusDamage.RepairMaxSpeedMps && (_damageTimer += dt) >= StationTuning.Active.AutoDamageRepairSec) { _damageTimer = 0f; Damage.Repair(FirstFailed(), speedMps); }
            bool broken = Mechanic.FuseBlown || (Mechanic.OutOfFuel && !Mechanic.MeteredFuel) || Mechanic.TyreFlat || (AutoCools && Mechanic.Overheating);
            if (MechanicManned || !broken) { _repairTimer = 0f; return; }
            _repairTimer += dt;
            if (_repairTimer < StationTuning.Active.AutoRepairSec) return;      // nobody on board to fix it: Clunky Auto gets there eventually
            _repairTimer = 0f;
            if (Mechanic.FuseBlown) Mechanic.ReplaceFuse();
            if (Mechanic.TyreFlat) Mechanic.ReplaceTyre(speedMps);
            if (Mechanic.OutOfFuel && !Mechanic.MeteredFuel) Mechanic.Refuel(MechanicLogic.FuelTank, speedMps);
            if (AutoCools && Mechanic.Overheating) Mechanic.Cool(CoolAmount);
        }

        void TickEntertainer(float dt)
        {
            // unmanned: the radio just plays
            if (!EntertainerManned && Entertainer.Mode != EntertainerMode.Radio) Entertainer.SetMode(EntertainerMode.Radio);
            Entertainer.Update(dt);
            _world["bus.noise"] = Entertainer.NoiseLevel;
            float efficiency = EntertainerManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency;
            var agents = Sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                int id = agents[i].Id;                      // taste in music and noise tolerance follow from the id
                Sim.AdjustMood(id, Entertainer.MoodPerSecond(id % 5, 50f + id % 4 * 10f, efficiency) * dt);
            }
        }

        /// <summary>Stops ahead as (index, metres). A manned navigator looks further than Clunky Auto.</summary>
        public List<KeyValuePair<int, float>> StopsAhead(float busDistanceM)
        {
            var list = new List<KeyValuePair<int, float>>();
            foreach (var c in Navigator.ActiveCallOuts(busDistanceM, NavigatorManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency))
                list.Add(new KeyValuePair<int, float>(int.Parse(c.Key), c.DistanceMeters));
            return list;
        }

        /// <summary>The manned roof operator's button: strap the next loose piece.</summary>
        public Result StrapLuggage()
        {
            foreach (var l in Roof.Items) if (!l.Strapped) return Roof.Strap(l.Id);
            return Result.Fail(ErrorCode.InvalidState, "nothing loose");
        }

        /// <summary>The manned supervisor's stamp on the oldest complaint. Right and upheld cheers the passenger, a wrong ruling upsets them.</summary>
        public Result Rule(bool uphold)
        {
            if (_complaints.Count == 0) return Result.Fail(ErrorCode.InvalidState, "no complaint");
            var c = _complaints[0];
            var r = Supervisor.Rule(new Violation { PassengerId = c.PassengerId, CardId = "demo" + c.PassengerId, Genuine = c.Genuine }, uphold);
            if (!r.IsOk) return r;
            _complaints.RemoveAt(0);
            if (uphold != c.Genuine) Sim.Upset(c.PassengerId, StationTuning.Active.WrongRulingUpset); else if (uphold) Sim.AdjustMood(c.PassengerId, StationTuning.Active.UpheldCheer);
            return r;
        }

        void AddComplaint(int id)
        {
            foreach (var x in _complaints) if (x.PassengerId == id) return;
            foreach (var a in Sim.Agents)
                if (a.Id == id)
                {
                    _world.TryGetValue("bus.speed", out var speed); _world.TryGetValue("bus.lurch", out var lurch);
                    _complaints.Add(new Complaint { PassengerId = id, SpeedKph = speed * 3.6f, Lurch = lurch, Genuine = !a.Card.IsSatisfied(_world) });
                    return;
                }
        }

        void TickRoofAndSupervisor(float dt, float lurch)
        {
            var agents = Sim.Agents;
            for (int i = 0; i < agents.Count; i++) if (agents[i].State == PassengerState.Alighted) Roof.Unload(agents[i].Id);
            if (!RoofManned) { _strapTimer += dt; if (_strapTimer >= StationTuning.Active.AutoStrapSec) { _strapTimer = 0f; StrapLuggage(); } }
            Roof.ApplyAcceleration(lurch, RoofManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency);

            Supervisor.Update(dt);
            foreach (var kv in _crew) Supervisor.TickFatigue(kv.Value, dt);
            for (int i = _complaints.Count - 1; i >= 0; i--)
            {
                var c = _complaints[i]; c.Age += dt;
                if (c.Age >= StationTuning.Active.ComplaintSec) _complaints.RemoveAt(i); else _complaints[i] = c;   // nobody stamped it: it just lapses
            }
        }

        // ---- free driving: stops are places, served from any side and in any order
        /// <summary>A bus standing within this of a stop's place is at the stop.</summary>
        public const float DockRadiusM = 12f;
        /// <summary>The stops' places on the ground, one per stop in route order. Null: stops are distances along the route, passed in order.</summary>
        public IReadOnlyList<Float3> StopSpots { get; set; }
        /// <summary>Free driving only: metres along the route while Clunky Auto drives it, NaN while a player does. The autopilot passing a stop misses it.</summary>
        public float AutoAtM { get; set; } = float.NaN;
        float _autoWasAt = float.NaN;
        /// <summary>Stops served or given up.</summary>
        public int DoneCount { get { int n = 0; foreach (var d in _done) if (d) n++; return n; } }

        /// <summary>The shift is over: every stop still open counts as missed.</summary>
        public void EndShift() { _ended = true; for (int i = 0; i < _done.Length; i++) if (!_done[i]) { _done[i] = true; if (Night == null) Missed++; } }

        float Metres(Float3 at, int stop) { float x = at.X - StopSpots[stop].X, z = at.Z - StopSpots[stop].Z; return (float)Math.Sqrt(x * x + z * z); }

        /// <summary>The stop to head for from here: the nearest one still open, the last stop (it ends the shift) only when nothing else is. -1 when none is.</summary>
        public int TargetStop(Float3 from)
        {
            if (StopSpots == null || InOrder) return NextStop;
            int best = -1; float near = float.MaxValue;
            // at night riders without a stop of their own would pile up, so the terminus counts like any stop while somebody rides
            int choice = Night != null && Aboard > 0 ? _stops.Length : _stops.Length - 1;
            for (int i = 0; i < choice; i++)
            {
                if (_done[i]) continue;
                float d = Metres(from, i); if (d < near) { near = d; best = i; }
            }
            if (best >= 0) return best;
            if (Night == null || _ended || NextStop >= 0) return NextStop;
            // a quiet night with every stop closed: head for the one that opens first
            for (int i = 0; i < _stops.Length; i++) if (best < 0 || _reopenIn[i] < _reopenIn[best]) best = i;
            return best;
        }

        // the stop the bus is standing at: the one it is already docked at, else the nearest open one, else the nearest
        int StopAt(Float3 at)
        {
            if (DockedStop >= 0 && Metres(at, DockedStop) <= DockRadiusM) return DockedStop;
            int best = -1; float near = float.MaxValue;
            for (int i = 0; i < _stops.Length; i++)
            {
                float d = Metres(at, i); if (d > DockRadiusM) continue;
                if (_done[i]) d += 2f * DockRadiusM;
                if (d < near) { near = d; best = i; }
            }
            return best;
        }

        public void Tick(float dt, float busDistanceM, float speedMps, IBusState bus, bool doorManned = false, bool conductorManned = false)
        {
            if (!(dt > 0f)) return;

            bool places = StopSpots != null && bus != null;
            int docked = -1;
            if (speedMps < DockSpeedMps)
            {
                if (places) docked = InOrder ? StopInOrderAt(bus.Position, busDistanceM) : StopAt(bus.Position);
                else for (int i = 0; i < _stops.Length; i++) if (Math.Abs(busDistanceM - _stops[i]) <= DockDistanceM) { docked = i; break; }
            }
            if (DockedStop >= 0 && docked != DockedStop)
            {
                foreach (var a in _pending) Boardings.Move(a.Id, Berth.Waiting, DockedStop);
                _waiting[DockedStop].AddRange(_pending);   // drove off while they were still outside
                _pending.Clear();
            }
            DockedStop = docked;
            ReopenStops(dt);
            if (!places && Night == null)
                for (int i = 0; i < _stops.Length; i++)
                    if (!_done[i] && busDistanceM > _stops[i] + DockDistanceM) { _done[i] = true; Missed++; }
            if (places && Night == null && !float.IsNaN(AutoAtM) && !float.IsNaN(_autoWasAt))
            {
                for (int i = 0; i < _stops.Length; i++)
                {
                    float line = _stops[i] + DockDistanceM;
                    if (_done[i] || !(_autoWasAt <= line && AutoAtM > line)) continue;
                    _done[i] = true; Missed++;
                    if (i == _stops.Length - 1) EndShift();
                }
            }
            _autoWasAt = AutoAtM;
            if (places && InOrder) SkipPassed(busDistanceM);

            float doorEfficiency = doorManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency;
            bool doorway = DoorwayOccupied != null && DoorwayOccupied();
            if (!doorManned && AutoDoors)
            {
                bool wanted = DockedStop >= 0 && (!_done[DockedStop] || _pending.Count > 0);
                if (wanted && Door.State == DoorState.Closed) Door.Open(speedMps);
                else if (!wanted && Door.State == DoorState.Open && !doorway) Door.Close();
            }
            Door.Stuck = Damage.IsFailed(BusSystem.Door);
            bool refused = RefusingPassengers && Door.State == DoorState.Closing && !Door.Stuck && _refusal.Obstructs(Sim.Agents);
            if (refused) RefusalJams++;
            Door.Update(dt, _pending.Count > 0 || refused || doorway, doorEfficiency);

            if (Door.State == DoorState.Open && DockedStop >= 0)
            {
                if (!_done[DockedStop]) Serve(DockedStop, bus);
                if (_pending.Count > 0)
                {
                    _boardTimer += dt;
                    float each;      // a rider segment has its own pace through the door; anyone else takes the usual time
                    while (_pending.Count > 0 && _boardTimer >= (each = DoorFlow.BoardSeconds(_pending[0]) / doorEfficiency))
                    { _boardTimer -= each; var a = _pending[0]; _pending.RemoveAt(0); Board(a); }
                }
            }

            float conductorEfficiency = conductorManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency;
            if (!conductorManned)
            {
                _fareTimer += dt;
                if (_fareTimer >= BoardingFlow.FareSecPerPassenger / conductorEfficiency) { _fareTimer = 0f; Conductor.ServeNext(); }
            }
            Conductor.Update(dt, conductorEfficiency, id => Sim.Upset(id, DisputeUpset));

            TickMechanic(dt, speedMps);
            TickEntertainer(dt);

            _world["bus.speed"] = speedMps;
            var acc = bus != null ? bus.LocalAcceleration : default;
            _world["bus.lurch"] = (float)Math.Sqrt(acc.X * acc.X + acc.Z * acc.Z);
            _world["bus.door_jammed"] = Door.State == DoorState.Jammed || Door.Stuck ? 1f : 0f;
            Sim.Step(dt, _world, bus);
            if (Damage.IsFailed(BusSystem.Lights)) { var dark = Sim.Agents; for (int i = 0; i < dark.Count; i++) Sim.AdjustMood(dark[i].Id, -DarkMoodPerSec * dt); }
            if (Litter > 0) { var dirty = Sim.Agents; for (int i = 0; i < dirty.Count; i++) Sim.AdjustMood(dirty[i].Id, -LitterMoodPerSec * Litter * dt); }
            TickRoofAndSupervisor(dt, _world["bus.lurch"]);
            TickRiders(dt, _world["bus.lurch"]);
        }

        void Board(PassengerAgent a)
        {
            if (!Sim.Add(a).IsOk) return;
            // a rider knows where they are going; anyone else is given a stop
            if (!(_riders != null && a.Destination > DockedStop && RiderBehaviour.TryProfile(a, out _))) a.Destination = DestinationFrom(a, DockedStop);
            CountCall(DockedStop);
            Boardings.Move(a.Id, Berth.Aboard, -1);
            if (a.Id == VipId) VipBoarded?.Invoke();
            if (_rng.NextFloat() < LuggageChance) Roof.Load(new Luggage { Id = a.Id, MassKg = 8f + 12f * _rng.NextFloat(), HeightM = 0.3f + 0.4f * _rng.NextFloat() });
            bool disputes = _rng.NextFloat() < DisputeChance;
            Conductor.Enqueue(new FareTicket { PassengerId = a.Id, Fare = Fare, Disputes = disputes, HasPass = !disputes && _rng.NextFloat() < PassChance });
        }

        // where somebody who got on at this stop is bound, at night: further along the line. By day nobody is given one, the
        // campaign levels are tuned to riders who get off at their archetype's own stop or at the end of the line.
        int DestinationFrom(PassengerAgent a, int stop) =>
            Night == null ? -1 : PassengerBehaviours.DestinationFor(a.Behaviour.PreferredStop, stop, _stops.Length);

        void Serve(int stop, IBusState bus)
        {
            _done[stop] = true; Supervisor.NewStop();
            if (Night != null) StayQuiet(stop);
            if (stop == _stops.Length - 1)
            {
                if (StopSpots != null && Night == null) EndShift();        // free driving: the last stop ends the shift, whatever is left is missed
                var all = new List<int>(); foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) all.Add(a.Id);
                foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) _deliveredTypes.Add(a.ArchetypeId);
                var last = ContentVip();
                foreach (var id in all) Sim.Alight(id);
                CountVip(last);
                if (all.Count > 0) CountCall(stop);
                Delivered += all.Count; return;
            }
            var aboard = new List<PassengerAgent>(); foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) aboard.Add(a);
            var vip = ContentVip();
            int off = Sim.ArriveAtStop(stop, _world, bus);
            if (off > 0) CountCall(stop);
            Delivered += off;
            CountVip(vip);
            foreach (var a in aboard) if (a.State == PassengerState.Alighted) _deliveredTypes.Add(a.ArchetypeId);

            var queue = new List<PassengerAgent>(_waiting[stop]);
            var flow = new BoardingFlow(SeatCount, Fare);
            var run = flow.RunQueue(queue, Math.Max(0, MaxAboard - Aboard), AutoEfficiency, AutoEfficiency, true, _priority, _rng);
            if (!run.IsOk || run.Value.Boarded == 0) return;
            _waiting[stop].Clear();
            foreach (var a in queue)
                if (a.BoardIndex >= 0) { _pending.Add(a); Boardings.Move(a.Id, Berth.Boarding, stop); }
                else _waiting[stop].Add(a);
            _boardTimer = 0f;
        }
    }
}
