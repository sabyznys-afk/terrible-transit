using System;
using System.Collections.Generic;

namespace TerribleTransit.Passengers
{
    // D06: what a passenger wants right now, taken from the need lines of their Rule Card (pure C#, no engine references).
    // Every number here and in the cards is PROVISIONAL: nothing was tuned by play.

    /// <summary>What a passenger is asking for. Thanks is the short "much better" state after a need was met. Values go on the wire (3 bits).</summary>
    public enum NeedKind : byte { None = 0, Music = 1, Quiet = 2, SmoothRide = 3, Chat = 4, Thanks = 5 }

    /// <summary>One need line of a Rule Card: the need appears while the condition holds.</summary>
    public struct NeedRule { public NeedKind Kind; public Condition When; }

    /// <summary>
    /// Raises and settles needs for the riders of one bus. How a need is met follows from its kind:
    /// Music - karaoke is on; Quiet - the card's condition stops holding; SmoothRide - it has not held for CalmSec;
    /// Chat - only a crew member can. A crew member can also soothe any open need (Attend).
    /// An open need drains mood (never below MoodFloor on its own) and lapses after GiveUpSec. Ignored to the end it leaves
    /// even a happy rider agitated for several seconds, long enough for the quicker kinds to complain, call the supervisor or
    /// block the door; a grumpy rider also reaches the slower ones, walking out included. Intended and untuned. Deterministic; no allocation after a rider was first seen.
    /// </summary>
    public sealed class NeedSystem
    {
        public const float GraceSec = 4f, GiveUpSec = 30f, CooldownSec = 25f, SoothedSec = 30f, CalmSec = 6f, ThanksSec = 2.5f, SettleSec = 8f;
        public const float DrainPerSec = 0.03f, MoodFloor = 0.25f, MetCheer = 0.25f;
        /// <summary>At most this many needs are open at once, so a full bus does not turn into a wall of requests.</summary>
        public const int MaxOpen = 3;
        public const string Karaoke = "bus.karaoke", Boredom = "rider.boredom";

        sealed class State { public NeedKind Kind; public Condition When; public float Age, Calm, Wait; }

        readonly Dictionary<string, List<NeedRule>> _rules = new Dictionary<string, List<NeedRule>>(StringComparer.Ordinal);
        readonly Dictionary<int, State> _riders = new Dictionary<int, State>();
        readonly Dictionary<string, float> _world = new Dictionary<string, float>(StringComparer.Ordinal);

        public int Raised { get; private set; }
        /// <summary>Needs met, by the crew or by the bus.</summary>
        public int Met { get; private set; }
        /// <summary>Needs that lapsed because nobody did anything.</summary>
        public int Ignored { get; private set; }

        /// <summary>Takes the need lines of the cards, by archetype. Cards without any are skipped.</summary>
        public void Load(IReadOnlyList<RuleCardData> cards)
        {
            _rules.Clear(); _riders.Clear();
            if (cards == null) return;
            foreach (var c in cards) if (c?.ArchetypeId != null && c.Needs.Count > 0) _rules[c.ArchetypeId] = c.Needs;
        }

        public NeedKind Of(int passengerId) => _riders.TryGetValue(passengerId, out var s) ? (s.Kind != NeedKind.Thanks || s.Age < ThanksSec ? s.Kind : NeedKind.None) : NeedKind.None;

        public int Open
        {
            get { int n = 0; foreach (var pair in _riders) if (IsOpen(pair.Value.Kind)) n++; return n; }
        }

        static bool IsOpen(NeedKind k) => k != NeedKind.None && k != NeedKind.Thanks;

        public void Step(float dt, PassengerSimulation sim, IReadOnlyDictionary<string, float> world)
        {
            if (!(dt > 0f) || float.IsInfinity(dt) || sim == null || _rules.Count == 0) return;
            _world.Clear();
            if (world != null)
                if (world is Dictionary<string, float> d) foreach (var p in d) _world[p.Key] = p.Value;      // struct enumerator: no allocation
                else foreach (var p in world) _world[p.Key] = p.Value;
            var agents = sim.Agents;
            int open = 0;
            for (int i = 0; i < agents.Count; i++)
                if (_riders.TryGetValue(agents[i].Id, out var s) && IsOpen(s.Kind) && agents[i].State != PassengerState.Alighted) open++;

            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.State == PassengerState.Alighted) { if (_riders.TryGetValue(a.Id, out var gone)) { gone.Kind = NeedKind.None; a.Unmet = 0f; } continue; }
                if (a.State == PassengerState.Boarding) continue;
                if (!_riders.TryGetValue(a.Id, out var st)) _riders[a.Id] = st = new State { Wait = SettleSec };
                if (st.Kind == NeedKind.Thanks) { st.Age += dt; if (st.Age >= ThanksSec) st.Kind = NeedKind.None; }
                _world[Boredom] = a.Boredom;
                if (IsOpen(st.Kind))
                {
                    st.Age += dt;
                    st.Calm = st.When.Holds(_world) ? 0f : st.Calm + dt;
                    bool met = st.Kind == NeedKind.Music ? _world.TryGetValue(Karaoke, out var k) && k > 0.5f
                        : st.Kind == NeedKind.Quiet ? st.Calm > 0f
                        : st.Kind == NeedKind.SmoothRide && st.Calm >= CalmSec;
                    if (met) { Satisfy(a, st, CooldownSec); open--; }
                    else if (st.Age >= GiveUpSec) { st.Kind = NeedKind.None; st.Wait = CooldownSec; a.Unmet = 0f; Ignored++; open--; }
                    else a.Unmet = st.Age >= GraceSec ? DrainPerSec : 0f;
                    continue;
                }
                a.Unmet = 0f;
                if (st.Wait > 0f) { st.Wait -= dt; continue; }
                if (st.Kind != NeedKind.None || open >= MaxOpen || !_rules.TryGetValue(a.ArchetypeId ?? "", out var rules)) continue;
                for (int r = 0; r < rules.Count; r++)
                {
                    var rule = rules[r];
                    if (!rule.When.Holds(_world)) continue;
                    if (rule.Kind == NeedKind.Music && _world.TryGetValue(Karaoke, out var on) && on > 0.5f) continue;     // already has what they would ask for
                    st.Kind = rule.Kind; st.When = rule.When; st.Age = 0f; st.Calm = 0f; Raised++; open++;
                    break;
                }
            }
        }

        /// <summary>A crew member stops to help. False when this passenger has no open need.</summary>
        public bool Attend(PassengerSimulation sim, int passengerId, out NeedKind kind)
        {
            kind = NeedKind.None;
            if (sim == null || !_riders.TryGetValue(passengerId, out var st) || !IsOpen(st.Kind)) return false;
            var agents = sim.Agents;
            for (int i = 0; i < agents.Count; i++)
                if (agents[i].Id == passengerId && agents[i].State != PassengerState.Alighted) { kind = st.Kind; Satisfy(agents[i], st, SoothedSec); return true; }
            return false;
        }

        void Satisfy(PassengerAgent a, State st, float wait)
        {
            a.Unmet = 0f;
            a.Mood = Math.Min(1f, a.Mood + MetCheer);
            if (st.Kind == NeedKind.Music || st.Kind == NeedKind.Chat) a.Boredom = 0f;
            st.Kind = NeedKind.Thanks; st.Age = 0f; st.Wait = wait; Met++;
        }
    }
}
