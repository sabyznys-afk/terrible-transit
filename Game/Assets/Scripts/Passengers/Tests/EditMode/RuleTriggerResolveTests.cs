using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    /// <summary>D04a-c / D05: each archetype's rule (card + behaviour) triggers and resolves. D07: tick benchmark at 40. All numbers are PROVISIONAL.</summary>
    public class RuleTriggerResolveTests
    {
        sealed class FakeBus : IBusState
        {
            public Float3 Accel = Float3.Zero;
            public Float3 Position => Float3.Zero; public Float3 Velocity => Float3.Zero; public Float3 LocalAcceleration => Accel; public Float3 LocalVelocity => Float3.Zero;
            public float YawDegrees => 0f; public float SpeedKph => 0f; public BusType Type => BusType.CityBus; public string HandlingProfileId => "t";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        static readonly string[] Ids = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron_and_rhonda", "tina", "ian", "sid", "rita", "pete", "frank", "cathy" };

        const float Dt = 0.1f;

        /// <summary>Default cruise: 10 m/s, no lurch, the unmanned radio (45), ramp deployed, door fine.</summary>
        static Dictionary<string, float> World(float speed = 10f, float lurch = 0f, float noise = 45f, bool jam = false) =>
            new Dictionary<string, float> { ["bus.speed"] = speed, ["bus.lurch"] = lurch, ["bus.noise"] = noise, ["bus.ramp_deployed"] = 1f, ["bus.door_jammed"] = jam ? 1f : 0f };

        static void Run(PassengerSimulation sim, float seconds, Dictionary<string, float> w)
        {
            var bus = new FakeBus { Accel = new Float3(w["bus.lurch"], 0f, 0f) };
            for (int i = 0; i < (int)(seconds / Dt); i++) sim.Step(Dt, w, bus);
        }

        static PassengerSimulation Board(string id, out PassengerAgent agent)
        {
            var sim = new PassengerSimulation(new BodyBudget(), 1UL);
            sim.SetLayout(24, 4, 26);
            agent = new PassengerAgent(1, id, ArchetypeRuleCards.Create(id));
            Assert.IsTrue(sim.Add(agent).IsOk);
            Run(sim, 3f, World());
            Assert.That(agent.State, Is.EqualTo(PassengerState.Seated).Or.EqualTo(PassengerState.Standing), id + " did not settle");
            return sim;
        }

        static TestCaseData Case(string id, Dictionary<string, float> trigger, EscalationAction first) => new TestCaseData(id, trigger, first).SetName("Rule_Triggers_And_Resolves_" + id);

        public static IEnumerable<TestCaseData> Cases()
        {
            yield return Case("carl", World(lurch: 6f), EscalationAction.Complain);
            yield return Case("gertrude", World(lurch: 3f), EscalationAction.Complain);
            yield return Case("zed", World(speed: 19f), EscalationAction.LeaveEarly);
            yield return Case("brad", World(noise: 10f), EscalationAction.BlockDoor);
            yield return Case("stan", World(lurch: 4f), EscalationAction.CallSupervisor);
            yield return Case("sally", World(noise: 75f), EscalationAction.Complain);
            yield return Case("chad", World(noise: 75f), EscalationAction.BlockDoor);
            yield return Case("karen", World(speed: 18f), EscalationAction.Complain);
            yield return Case("ron_and_rhonda", World(lurch: 4f), EscalationAction.Complain);
            yield return Case("tina", World(jam: true), EscalationAction.LeaveEarly);
            yield return Case("ian", World(lurch: 5f), EscalationAction.Complain);
            yield return Case("sid", World(speed: 22f), EscalationAction.BlockDoor);
            yield return Case("rita", World(lurch: 3f), EscalationAction.Complain);
            yield return Case("pete", World(noise: 75f), EscalationAction.Complain);
            yield return Case("frank", World(lurch: 3f), EscalationAction.Complain);
            yield return Case("cathy", World(speed: 22f), EscalationAction.None);      // never escalates, only gets agitated
        }

        [TestCaseSource(nameof(Cases))]
        public void Rule_Triggers_And_Resolves(string id, Dictionary<string, float> trigger, EscalationAction first)
        {
            var card = ArchetypeRuleCards.Create(id);
            Assert.IsTrue(card.IsSatisfied(World()), "default cruise must satisfy the card");

            // trigger: step until agitated
            var sim = Board(id, out var a);
            var seen = new List<EscalationAction>(); sim.Escalated += (_, act) => seen.Add(act);
            for (int i = 0; i < 200 && a.State != PassengerState.Agitated; i++) Run(sim, Dt, trigger);
            Assert.AreEqual(PassengerState.Agitated, a.State, "rule did not trigger");

            // resolve: the cause stops before the passenger does anything drastic
            Run(sim, 60f, World());
            Assert.That(a.State, Is.EqualTo(PassengerState.Seated).Or.EqualTo(PassengerState.Standing), "rule did not resolve");
            Assert.AreEqual(EscalationAction.None, a.Escalation);
            Assert.IsFalse(a.BlockingDoor);
            Assert.IsFalse(a.IsActive);

            // left alone, the archetype's own escalation happens
            seen.Clear();
            for (int i = 0; i < 600 && (seen.Count == 0 || first == EscalationAction.None); i++) Run(sim, Dt, trigger);
            if (first == EscalationAction.None) Assert.IsEmpty(seen);
            else { Assert.IsNotEmpty(seen, "no escalation"); Assert.AreEqual(first, seen[0]); }
        }

        [Test] public void Runtime_Cards_Match_The_Card_File()
        {
            string path = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Passengers", "Cards", "archetypes.rulecards.txt"));
            var file = RuleCardParser.Parse(File.ReadAllText(path)); Assert.IsTrue(file.IsOk, file.Detail);
            Assert.AreEqual(Ids.Length, file.Value.Count);
            foreach (var f in file.Value)
            {
                var c = ArchetypeRuleCards.Create(f.ArchetypeId);
                Assert.IsNotNull(c, f.ArchetypeId);
                Assert.AreEqual(f.Want, c.Want); Assert.AreEqual(f.Peeve, c.Peeve); Assert.AreEqual(f.Quirk, c.Quirk);
                CollectionAssert.AreEqual(f.WantAll, c.WantAll, f.ArchetypeId + " want");
                CollectionAssert.AreEqual(f.PeeveAny, c.PeeveAny, f.ArchetypeId + " peeve");
            }
            Assert.IsNull(ArchetypeRuleCards.Create("nobody")); Assert.IsNull(ArchetypeRuleCards.Create(null));
        }

        [Test] public void D07_Forty_Passenger_Tick_Benchmark()
        {
            var sim = new PassengerSimulation(new BodyBudget(), 7UL);
            sim.SetLayout(24, 4, 40);
            for (int i = 0; i < 40; i++) Assert.IsTrue(sim.Add(new PassengerAgent(i, Ids[i % Ids.Length], ArchetypeRuleCards.Create(Ids[i % Ids.Length]))).IsOk);
            var calm = World(); var rough = World(speed: 23f, lurch: 3f, noise: 75f, jam: true);
            var bus = new FakeBus { Accel = new Float3(3f, 0f, 0f) };
            for (int i = 0; i < 600; i++) sim.Step(1f / 60f, calm, bus);      // warm up
            var sw = new Stopwatch(); double sum = 0, worst = 0; const int N = 3000;
            for (int i = 0; i < N; i++)
            {
                var w = i / 300 % 2 == 0 ? rough : calm;                       // alternate so moods, escalations and body slots keep changing
                sw.Restart(); sim.Step(1f / 60f, w, bus); sw.Stop();
                double ms = sw.Elapsed.TotalMilliseconds; sum += ms; if (ms > worst) worst = ms;
            }
            UnityEngine.Debug.Log($"D07 benchmark: 40 passengers, {N} ticks, mean {sum / N:0.0000} ms, worst {worst:0.000} ms (budget 1 ms mean; asserted bound 5 ms)");
            Assert.Less(sum / N, 5.0, "mean ms per tick");
        }
    }
}
