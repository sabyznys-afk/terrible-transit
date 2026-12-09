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
        public PassengerAgent(int id, string archetypeId, IRuleCard card) { Id = id; ArchetypeId = archetypeId; Card = card ?? throw new ArgumentNullException(nameof(card)); }
    }

    /// <summary>
    /// Tiered passenger simulation (F-005): up to 12 agents hold an Active dynamic body (via IBodyBudget); everyone else is kinematic.
    /// Deterministic, allocation-free Step. Agitated agents are promoted when the budget grants a slot, calm ones are demoted.
    /// </summary>
    public sealed class PassengerSimulation
    {
        public const float MoodRisePerSec = 0.08f, MoodFallPerSec = 0.15f, BoredomPerSec = 0.02f, AgitatedBelow = 0.35f, CalmAbove = 0.6f, BoardingSeconds = 2f;
        readonly List<PassengerAgent> _agents = new List<PassengerAgent>(); readonly IBodyBudget _budget;
        public IReadOnlyList<PassengerAgent> Agents => _agents;
        public int ActiveCount { get { int n = 0; foreach (var a in _agents) if (a.IsActive) n++; return n; } }
        public event Action<int, SimTier> TierChanged;

        public PassengerSimulation(IBodyBudget budget) { _budget = budget ?? throw new ArgumentNullException(nameof(budget)); _budget.Demoted += OnBudgetDemoted; }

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
        public void Step(float dt, IReadOnlyDictionary<string, float> world)
        {
            if (!(dt > 0f)) return;
            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i]; if (a.State == PassengerState.Alighted) continue;
                a.StateTime += dt;
                bool happy = a.Card.IsSatisfied(world);
                a.Mood = happy ? Math.Min(1f, a.Mood + MoodRisePerSec * dt) : Math.Max(0f, a.Mood - MoodFallPerSec * dt);
                a.Boredom = Math.Min(1f, a.Boredom + BoredomPerSec * dt);
                switch (a.State)
                {
                    case PassengerState.Boarding: if (a.StateTime >= BoardingSeconds) Enter(a, PassengerState.Seated); break;
                    case PassengerState.Seated: case PassengerState.Standing: if (a.Mood < AgitatedBelow) Enter(a, PassengerState.Agitated); break;
                    case PassengerState.Agitated: if (a.Mood > CalmAbove) Enter(a, PassengerState.Seated); break;
                }
                if (a.State == PassengerState.Agitated && a.Tier == SimTier.Kinematic && _budget.TryAcquire(BodyKind.ActivePassenger, a.Id, PriorityOf(a), out int ev)) { a.Tier = SimTier.Active; TierChanged?.Invoke(a.Id, SimTier.Active); }
                else if (a.State != PassengerState.Agitated && a.Tier == SimTier.Active) { _budget.Release(a.Id); a.Tier = SimTier.Kinematic; TierChanged?.Invoke(a.Id, SimTier.Kinematic); }
            }
        }

        static int PriorityOf(PassengerAgent a) => (int)((1f - a.Mood) * 100f);          // angrier = higher priority
        static void Enter(PassengerAgent a, PassengerState s) { a.State = s; a.StateTime = 0f; }

        public void Alight(int id) { foreach (var a in _agents) if (a.Id == id) { a.State = PassengerState.Alighted; if (a.IsActive) { _budget.Release(id); a.Tier = SimTier.Kinematic; } } }
    }
}