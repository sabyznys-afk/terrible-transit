using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    public class PassengerSimulationTests
    {
        static RuleCardData Card(string want = null, string peeve = null)
        {
            var c = new RuleCardData { CardId = "t", ArchetypeId = "t" };
            if (want != null) c.WantAll.Add(RuleCardParser.ParseCondition(want).Value); if (peeve != null) c.PeeveAny.Add(RuleCardParser.ParseCondition(peeve).Value); return c;
        }
        static Dictionary<string, float> World(float noise) => new Dictionary<string, float> { ["noise"] = noise };

        static PassengerSimulation Make(int n, out BodyBudget budget, string peeve = "noise > 50")
        {
            budget = new BodyBudget(); var sim = new PassengerSimulation(budget);
            for (int i = 0; i < n; i++) Assert.IsTrue(sim.Add(new PassengerAgent(i, "a" + i, Card(peeve: peeve))).IsOk); return sim;
        }

        [Test] public void Boarding_Becomes_Seated_And_Stays_When_Happy()
        {
            var sim = Make(3, out _); var w = World(10); for (int i = 0; i < 60 * 3; i++) sim.Step(1f / 60f, w);
            foreach (var a in sim.Agents) { Assert.AreEqual(PassengerState.Seated, a.State); Assert.AreEqual(SimTier.Kinematic, a.Tier); Assert.Greater(a.Mood, 0.7f); }
        }

        [Test] public void Loud_Bus_Makes_Passengers_Agitated_And_Active_But_Never_More_Than_12()
        {
            var sim = Make(40, out var budget); var w = World(90); int maxActive = 0;
            for (int i = 0; i < 60 * 30; i++) { sim.Step(1f / 60f, w); maxActive = System.Math.Max(maxActive, sim.ActiveCount); Assert.LessOrEqual(budget.Count(BodyKind.ActivePassenger), 12); Assert.AreEqual(sim.ActiveCount, budget.Count(BodyKind.ActivePassenger)); }
            Assert.AreEqual(12, maxActive); int agitated = 0; foreach (var a in sim.Agents) if (a.State == PassengerState.Agitated) agitated++; Assert.AreEqual(40, agitated);
        }

        [Test] public void Calming_Down_Demotes_And_Releases_Budget()
        {
            var sim = Make(5, out var budget); for (int i = 0; i < 60 * 20; i++) sim.Step(1f / 60f, World(90)); Assert.AreEqual(5, sim.ActiveCount);
            for (int i = 0; i < 60 * 40; i++) sim.Step(1f / 60f, World(5));
            Assert.AreEqual(0, sim.ActiveCount); Assert.AreEqual(0, budget.Count(BodyKind.ActivePassenger)); foreach (var a in sim.Agents) Assert.AreEqual(PassengerState.Seated, a.State);
        }

        [Test] public void Budget_Eviction_Demotes_Agent_Via_Event()
        {
            var sim = Make(1, out var budget); int changes = 0; sim.TierChanged += (id, t) => changes++;
            for (int i = 0; i < 60 * 20; i++) sim.Step(1f / 60f, World(90)); Assert.IsTrue(sim.Agents[0].IsActive);
            for (int k = 0; k < 12; k++) budget.TryAcquire(BodyKind.ActivePassenger, 1000 + k, 10000, out _);      // higher priority holders evict agent 0
            Assert.AreEqual(SimTier.Kinematic, sim.Agents[0].Tier); Assert.GreaterOrEqual(changes, 2);
        }

        [Test] public void Alight_Releases_Slot_And_Stops_Updating()
        {
            var sim = Make(1, out var budget); for (int i = 0; i < 60 * 20; i++) sim.Step(1f / 60f, World(90)); sim.Alight(0);
            Assert.AreEqual(0, budget.Count(BodyKind.ActivePassenger)); float m = sim.Agents[0].Mood; sim.Step(1f, World(0)); Assert.AreEqual(m, sim.Agents[0].Mood);
        }

        [Test] public void Alighting_A_Boarder_With_A_Preassigned_Seat_Does_Not_Create_A_Phantom_Seat()
        {
            var sim = new PassengerSimulation(new BodyBudget()); sim.SetLayout(1, 0, 10);
            var queue = new List<PassengerAgent> { new PassengerAgent(0, "x", Card()) };
            Assert.IsTrue(new BoardingFlow(1).RunQueue(queue, 10, 1f, 1f, true, 0, new DeterministicRng(1)).IsOk); Assert.IsTrue(queue[0].HoldsSeat);
            sim.Add(queue[0]); sim.Alight(0);
            sim.Add(new PassengerAgent(1, "x", Card())); sim.Add(new PassengerAgent(2, "x", Card()));
            for (int i = 0; i < 60 * 3; i++) sim.Step(1f / 60f, World(0));
            int seated = 0; foreach (var a in sim.Agents) if (a.State == PassengerState.Seated) seated++;
            Assert.AreEqual(1, seated, "one seat, one sitter");
        }

        [Test] public void Upset_Lowers_Mood_And_Ignores_Unknown_Or_Bad_Input()
        {
            var sim = Make(1, out _); float m = sim.Agents[0].Mood;
            sim.Upset(99, 0.5f); sim.Upset(0, -1f); sim.Upset(0, float.NaN); Assert.AreEqual(m, sim.Agents[0].Mood);
            sim.Upset(0, 0.5f); Assert.AreEqual(m - 0.5f, sim.Agents[0].Mood, 1e-4f);
        }

        [Test] public void Add_And_Ctor_Validation_And_Bad_Dt()
        {
            var sim = Make(1, out _); Assert.AreEqual(ErrorCode.Duplicate, sim.Add(new PassengerAgent(0, "x", Card())).Code); Assert.AreEqual(ErrorCode.InvalidArgument, sim.Add(null).Code);
            Assert.Throws<System.ArgumentNullException>(() => new PassengerSimulation(null)); Assert.Throws<System.ArgumentNullException>(() => new PassengerAgent(1, "x", null));
            float m = sim.Agents[0].Mood; sim.Step(0f, World(90)); sim.Step(-1f, World(90)); sim.Step(float.NaN, World(90)); Assert.AreEqual(m, sim.Agents[0].Mood);
        }

        [Test] public void Forty_Passengers_Ai_Step_Is_Under_1ms_On_This_Host()
        {
            var sim = Make(40, out _); var w = World(90); for (int i = 0; i < 600; i++) sim.Step(1f / 60f, w);      // warm up, reach steady state
            var sw = new Stopwatch(); double worst = 0, sum = 0; const int N = 2000;
            for (int i = 0; i < N; i++) { sw.Restart(); sim.Step(1f / 60f, w); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; sum += ms; if (ms > worst) worst = ms; }
            UnityEngine.Debug.Log($"D02 benchmark (MEASURED, i5-12400F, editor, 40 passengers): mean {sum / N:0.0000} ms, worst {worst:0.000} ms over {N} steps");
            Assert.Less(sum / N, 1.0, "mean ms per step"); 
        }
    }
}