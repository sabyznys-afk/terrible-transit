using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum PassengerState { Boarding, Seated, Standing, Agitated, Alighted }
    public enum SimTier { Kinematic, Active }

    /// <summary>One passenger. Cheap update (no allocation): mood/boredom follow the rule card; Agitated passengers ask for an Active (dynamic body) slot.</summary>
    public sealed class PassengerAgent : IPassengerAgent
    {
        public int Id { get; }
        public string ArchetypeId { get; }
        public IRuleCard Card { get; }
        public float Mood { get; internal set; } = 0.7f;
        public float Boredom { get; internal set; }
        public PassengerState State { get; internal set; } = PassengerState.Boarding;
        public SimTier Tier { get; internal set; } = SimTier.Kinematic;
        public bool IsActive => Tier == SimTier.Active;
        internal float StateTime;
        // D04 behavioural state. Behaviour defaults to the registry entry for ArchetypeId (neutral for unknown ids, i.e. the pre-D04 passenger).
        public IPassengerBehaviour Behaviour { get; }
        public SpotChoice Spot { get; internal set; }
        public bool HoldsSeat { get; internal set; }
        public bool HoldsPrioritySeat { get; internal set; }
        public bool SeatDenied { get; internal set; }          // needed a seat and was left standing
        public bool WaitingForRamp { get; internal set; }
        public bool BlockingDoor { get; internal set; }
        public int ComplaintCount { get; internal set; }
        public EscalationAction Escalation { get; internal set; }
        /// <summary>The stop this rider gets off at. -1: nobody said, so the behaviour's own preferred stop counts.</summary>
        public int Destination { get; set; } = -1;
        public int BoardIndex { get; internal set; } = -1;     // position in the last BoardingFlow.RunQueue, -1 = did not board
        internal float QueueKey;
        public PassengerAgent(int id, string archetypeId, IRuleCard card) : this(id, archetypeId, card, null) { }
        public PassengerAgent(int id, string archetypeId, IRuleCard card, IPassengerBehaviour behaviour)
        { Id = id; ArchetypeId = archetypeId; Card = card ?? throw new ArgumentNullException(nameof(card)); Behaviour = behaviour ?? PassengerBehaviours.For(archetypeId); }
    }

    /// <summary>
    /// Tiered passenger simulation (F-005): up to 12 agents hold an Active dynamic body (via IBodyBudget); everyone else is kinematic.
    /// Deterministic, allocation-free Step. Agitated agents are promoted when the budget grants a slot, calm ones are demoted.
    /// </summary>
    public sealed class PassengerSimulation
    {
        public const float MoodRisePerSec = 0.08f, MoodFallPerSec = 0.15f, BoredomPerSec = 0.02f, AgitatedBelow = 0.35f, CalmAbove = 0.6f, BoardingSeconds = 2f;
        public const float RampWaitMoodFallPerSec = 0.05f, SeatDeniedMoodPenalty = 0.25f;     // PROVISIONAL
        public const int DefaultSeats = 10000, DefaultCapacity = 40;                          // default layout = effectively unlimited seats so pre-D04 behaviour is unchanged
        readonly List<PassengerAgent> _agents = new List<PassengerAgent>(); readonly IBodyBudget _budget;
        public IReadOnlyList<PassengerAgent> Agents => _agents;
        public int ActiveCount { get { int n = 0; foreach (var a in _agents) if (a.IsActive) n++; return n; } }
        public event Action<int, SimTier> TierChanged;

        int _seats = DefaultSeats, _prioritySeats, _capacity = DefaultCapacity, _normalTaken, _priorityTaken, _stop = -1;
        readonly DeterministicRng _rng;
        public int SupervisorCalls { get; private set; }
        public int CurrentStop => _stop;
        public int DoorBlockers { get { int n = 0; foreach (var a in _agents) if (a.BlockingDoor && a.State != PassengerState.Alighted) n++; return n; } }
        /// <summary>(passengerId, action) fired when an agitated passenger escalates to a new action.</summary>
        public event Action<int, EscalationAction> Escalated;
        /// <summary>(passengerId) fired once when a passenger leaves the bus, for any reason.</summary>
        public event Action<int> Alighted;

        public PassengerSimulation(IBodyBudget budget) : this(budget, 1UL) { }
        public PassengerSimulation(IBodyBudget budget, ulong seed) { _budget = budget ?? throw new ArgumentNullException(nameof(budget)); _budget.Demoted += OnBudgetDemoted; _rng = new DeterministicRng(seed); }

        /// <summary>Bus layout used for seat/crowd decisions. prioritySeats is a subset of seats. Does not move existing passengers.</summary>
        public Result SetLayout(int seats, int prioritySeats, int capacity)
        {
            if (seats < 0 || prioritySeats < 0 || prioritySeats > seats || capacity <= 0) return Result.Fail(ErrorCode.InvalidArgument, "bad layout");
            _seats = seats; _prioritySeats = prioritySeats; _capacity = capacity; return Result.Ok;
        }

        public Result Add(PassengerAgent a)
        {
            if (a == null) return Result.Fail(ErrorCode.InvalidArgument, "agent");
            foreach (var x in _agents) if (x.Id == a.Id) return Result.Fail(ErrorCode.Duplicate, "passenger " + a.Id);
            _agents.Add(a); return Result.Ok;
        }

        void OnBudgetDemoted(int bodyId, BodyKind kind)
        {
            if (kind != BodyKind.ActivePassenger) return;
            foreach (var a in _agents) if (a.Id == bodyId && a.Tier == SimTier.Active) { a.Tier = SimTier.Kinematic; TierChanged?.Invoke(a.Id, SimTier.Kinematic); }
        }

        /// <summary>Advance all agents by dt seconds against the shared world state (speed, noise, lurch ...).</summary>
        public void Step(float dt, IReadOnlyDictionary<string, float> world) => Step(dt, world, null);

        /// <summary>As Step(dt, world) but archetype behaviours also see the bus (lurch from LocalAcceleration). bus may be null.</summary>
        public void Step(float dt, IReadOnlyDictionary<string, float> world, IBusState bus)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            var env = MakeEnv(world, bus);
            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i]; if (a.State == PassengerState.Alighted) continue;
                var b = a.Behaviour;
                a.StateTime += dt;
                bool happy = a.Card.IsSatisfied(world);
                float mood = happy ? a.Mood + MoodRisePerSec * dt : a.Mood - MoodFallPerSec * dt;
                mood += (b.DisruptionMoodRate(env) + b.CrowdMoodRate(env)) * dt;
                a.Mood = float.IsNaN(mood) ? a.Mood : Math.Max(0f, Math.Min(1f, mood));
                a.Boredom = Math.Min(1f, a.Boredom + BoredomPerSec * dt);
                switch (a.State)
                {
                    case PassengerState.Boarding:
                        if (b.GetBoardingIntent(env).NeedsRamp && !env.RampDeployed) { a.WaitingForRamp = true; a.StateTime = 0f; a.Mood = Math.Max(0f, a.Mood - RampWaitMoodFallPerSec * dt); }
                        else { a.WaitingForRamp = false; if (a.StateTime >= BoardingSeconds * (b is IBoardingPace p ? p.BoardingPace : 1f)) Settle(a, env); }
                        break;
                    case PassengerState.Seated: case PassengerState.Standing: if (a.Mood < AgitatedBelow) Enter(a, PassengerState.Agitated); break;
                    case PassengerState.Agitated: if (a.Mood > CalmAbove) { a.Escalation = EscalationAction.None; a.BlockingDoor = false; Enter(a, a.HoldsSeat ? PassengerState.Seated : PassengerState.Standing); } break;
                }
                if (a.State == PassengerState.Agitated && Escalate(a, b.Escalate(a.Mood, a.StateTime, env))) continue;       // true = left the bus
                if (a.State == PassengerState.Agitated && a.Tier == SimTier.Kinematic && _budget.TryAcquire(BodyKind.ActivePassenger, a.Id, PriorityOf(a), out int ev)) { a.Tier = SimTier.Active; TierChanged?.Invoke(a.Id, SimTier.Active); }
                else if (a.State != PassengerState.Agitated && a.Tier == SimTier.Active) { _budget.Release(a.Id); a.Tier = SimTier.Kinematic; TierChanged?.Invoke(a.Id, SimTier.Kinematic); }
            }
        }

        PassengerEnvironment MakeEnv(IReadOnlyDictionary<string, float> world, IBusState bus)
        {
            int live = 0; for (int i = 0; i < _agents.Count; i++) if (_agents[i].State != PassengerState.Alighted) live++;
            return PassengerEnvironment.Build(world, bus, (float)live / _capacity, Math.Max(0, _seats - _prioritySeats - _normalTaken), Math.Max(0, _prioritySeats - _priorityTaken), _stop);
        }

        void Settle(PassengerAgent a, PassengerEnvironment env)
        {
            int normalFree = Math.Max(0, _seats - _prioritySeats - _normalTaken), prioFree = Math.Max(0, _prioritySeats - _priorityTaken);
            var envNow = env.WithSeats(normalFree, prioFree);
            var want = a.Behaviour.ChooseSpot(envNow, _rng);
            a.Spot = PassengerBehaviours.Resolve(want, ref normalFree, ref prioFree, out bool seat, out bool prio);
            a.HoldsSeat = seat; a.HoldsPrioritySeat = prio;
            if (prio) _priorityTaken++; else if (seat) _normalTaken++;
            var intent = a.Behaviour.GetBoardingIntent(envNow);
            if ((intent.NeedsSeat || intent.NeedsPrioritySeat) && !seat) { a.SeatDenied = true; a.Mood = Math.Max(0f, a.Mood - SeatDeniedMoodPenalty); }
            Enter(a, seat ? PassengerState.Seated : PassengerState.Standing);
        }

        /// <summary>Applies an escalation action; returns true if the passenger left the bus.</summary>
        bool Escalate(PassengerAgent a, EscalationAction act)
        {
            if (act == EscalationAction.None || act == a.Escalation) return false;
            a.Escalation = act;
            switch (act)
            {
                case EscalationAction.Complain: a.ComplaintCount++; break;
                case EscalationAction.BlockDoor: a.BlockingDoor = true; break;
                case EscalationAction.CallSupervisor: SupervisorCalls++; break;
            }
            Escalated?.Invoke(a.Id, act);
            if (act == EscalationAction.LeaveEarly) { Alight(a.Id); return true; }
            return false;
        }

        /// <summary>The bus reaches a stop: every passenger whose behaviour wants this stop gets off. Returns how many alighted. Boarding passengers are skipped.</summary>
        public int ArriveAtStop(int stopIndex, IReadOnlyDictionary<string, float> world = null, IBusState bus = null)
        {
            if (stopIndex < 0) return 0;
            _stop = stopIndex; var env = MakeEnv(world, bus); int n = 0;
            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i]; if (a.State == PassengerState.Alighted || a.State == PassengerState.Boarding) continue;
                // the behaviour judges the stop as if the rider's destination were its preferred stop (Sally still dozes one past it)
                int own = a.Behaviour.PreferredStop;
                int asked = a.Destination >= 0 && own >= 0 ? stopIndex - a.Destination + own : stopIndex;
                if (a.Behaviour.WantsToAlight(asked, env)) { Alight(a.Id); n++; }
            }
            return n;
        }

        static int PriorityOf(PassengerAgent a) => (int)((1f - a.Mood) * 100f);          // angrier = higher priority
        static void Enter(PassengerAgent a, PassengerState s) { a.State = s; a.StateTime = 0f; }

        /// <summary>One-off mood hit from outside the rule card (e.g. a fare dispute nobody handled). Unknown or alighted ids are ignored.</summary>
        public void Upset(int id, float amount) { if (!(amount > 0f)) return; foreach (var a in _agents) if (a.Id == id && a.State != PassengerState.Alighted) a.Mood = Math.Max(0f, a.Mood - amount); }

        /// <summary>Continuous mood change from outside the rule card (music, announcements). Unknown or alighted ids and NaN are ignored.</summary>
        public void AdjustMood(int id, float delta) { if (float.IsNaN(delta) || float.IsInfinity(delta)) return; foreach (var a in _agents) if (a.Id == id && a.State != PassengerState.Alighted) a.Mood = Math.Max(0f, Math.Min(1f, a.Mood + delta)); }

        public void Alight(int id) { foreach (var a in _agents) if (a.Id == id) { if (a.State == PassengerState.Alighted) return; if (a.State != PassengerState.Boarding) { if (a.HoldsPrioritySeat) _priorityTaken--; else if (a.HoldsSeat) _normalTaken--; } /* a boarder's spot (e.g. from BoardingFlow.RunQueue) was never counted */ a.HoldsSeat = a.HoldsPrioritySeat = a.BlockingDoor = false; a.State = PassengerState.Alighted; if (a.IsActive) { _budget.Release(id); a.Tier = SimTier.Kinematic; } Alighted?.Invoke(id); } }
    }
}