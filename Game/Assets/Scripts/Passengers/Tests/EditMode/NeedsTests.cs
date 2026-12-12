using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    public class NeedsTests
    {
        const float Dt = 0.1f;
        readonly Dictionary<string, float> _world = new Dictionary<string, float> { { "bus.noise", 45f }, { "bus.lurch", 0f }, { NeedSystem.Karaoke, 0f } };
        PassengerSimulation _sim; NeedSystem _needs;

        static List<RuleCardData> Cards(string text) { var r = RuleCardParser.Parse(text); Assert.IsTrue(r.IsOk, r.Detail); return r.Value; }

        void Start(string needLines, int riders = 1)
        {
            _sim = new PassengerSimulation(new BodyBudget(), 1); _needs = new NeedSystem();
            _needs.Load(Cards("card: t\narchetype: t\n" + needLines));
            for (int i = 1; i <= riders; i++) Assert.IsTrue(_sim.Add(new PassengerAgent(i, "t", new RuleCardData { CardId = "c" + i, ArchetypeId = "t" })).IsOk);
        }

        void Run(float seconds) { for (int i = 0; i < seconds / Dt; i++) { _sim.Step(Dt, _world); _needs.Step(Dt, _sim, _world); } }
        /// <summary>Boarding (2 s) and the quiet time after sitting down.</summary>
        void SettleIn() => Run(PassengerSimulation.BoardingSeconds + NeedSystem.SettleSec + 0.5f);
        PassengerAgent A(int id = 1) => _sim.Agents.First(a => a.Id == id);

        [Test] public void Need_Lines_Parse_Onto_The_Card()
        {
            var c = Cards("card: a\nneed: music rider.boredom >= 0.5\nneed: smooth bus.lurch > 2\nneed: quiet bus.noise > 50\nneed: chat rider.boredom >= 0.1\n")[0];
            CollectionAssert.AreEqual(new[] { NeedKind.Music, NeedKind.SmoothRide, NeedKind.Quiet, NeedKind.Chat }, c.Needs.Select(n => n.Kind).ToArray());
            Assert.AreEqual("bus.lurch", c.Needs[1].When.Key);
        }

        [TestCase("card: a\nneed: snacks bus.noise > 1\n")]
        [TestCase("card: a\nneed: music\n")]
        [TestCase("card: a\nneed: quiet bus.noise ~ 4\n")]
        public void A_Bad_Need_Line_Is_Refused(string text) => Assert.AreEqual(ErrorCode.Malformed, RuleCardParser.Parse(text).Code);

        [Test] public void Every_Shipped_Card_Asks_For_Something_The_Game_Can_Answer()
        {
            var cards = Cards(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Passengers", "Cards", "archetypes.rulecards.txt")));
            var keys = new[] { "bus.noise", "bus.lurch", NeedSystem.Boredom };
            foreach (var id in PassengerBehaviours.ArchetypeIds)
            {
                var card = cards.Single(c => c.ArchetypeId == id);
                Assert.Greater(card.Needs.Count, 0, id);
                foreach (var n in card.Needs) CollectionAssert.Contains(keys, n.When.Key, id);
            }
        }

        [Test] public void Nothing_Is_Asked_Right_After_Boarding_And_Nothing_Without_Cards()
        {
            Start("need: chat bus.noise > 0\n");
            Run(PassengerSimulation.BoardingSeconds + NeedSystem.SettleSec - 0.5f);
            Assert.AreEqual(NeedKind.None, _needs.Of(1));
            Run(1f); Assert.AreEqual(NeedKind.Chat, _needs.Of(1));
            _needs.Load(null); Run(30f);
            Assert.AreEqual(NeedKind.None, _needs.Of(1)); Assert.AreEqual(0, _needs.Open);
        }

        [Test] public void A_Bored_Rider_Wants_Karaoke_And_Is_Thankful_When_It_Plays()
        {
            Start("need: music rider.boredom >= 0.2\n");
            SettleIn(); Run(NeedSystem.GraceSec + 12f);     // left waiting, so there is a mood to win back
            Assert.AreEqual(NeedKind.Music, _needs.Of(1));
            float mood = A().Mood;
            _world[NeedSystem.Karaoke] = 1f; Run(0.2f);
            Assert.AreEqual(NeedKind.Thanks, _needs.Of(1)); Assert.Greater(A().Mood, mood + NeedSystem.MetCheer - 0.05f, "a jump that slow recovery cannot produce"); Assert.Less(A().Boredom, 0.05f); Assert.AreEqual(1, _needs.Met);
            Run(NeedSystem.ThanksSec + 0.2f); Assert.AreEqual(NeedKind.None, _needs.Of(1), "the thanks passes");
        }

        [Test] public void Quiet_Is_Met_As_Soon_As_The_Noise_Stops()
        {
            _world["bus.noise"] = 75f;
            Start("need: quiet bus.noise > 50\n"); SettleIn();
            Assert.AreEqual(NeedKind.Quiet, _needs.Of(1));
            _world["bus.noise"] = 10f; Run(0.2f);
            Assert.AreEqual(NeedKind.Thanks, _needs.Of(1));
        }

        [Test] public void A_Rough_Ride_Is_Forgiven_Only_After_A_While_Of_Smooth_Driving()
        {
            Start("need: smooth bus.lurch > 2\n"); SettleIn();
            _world["bus.lurch"] = 4f; Run(0.3f); Assert.AreEqual(NeedKind.SmoothRide, _needs.Of(1));
            _world["bus.lurch"] = 0f; Run(NeedSystem.CalmSec - 1f); Assert.AreEqual(NeedKind.SmoothRide, _needs.Of(1));
            _world["bus.lurch"] = 4f; Run(0.3f);                        // another jolt starts the count again
            _world["bus.lurch"] = 0f; Run(NeedSystem.CalmSec - 1f); Assert.AreEqual(NeedKind.SmoothRide, _needs.Of(1));
            Run(1.5f); Assert.AreEqual(NeedKind.Thanks, _needs.Of(1));
        }

        [Test] public void Wanting_A_Word_Needs_A_Person_And_Attending_Soothes_Any_Need()
        {
            Start("need: chat rider.boredom >= 0\n"); SettleIn();
            _world[NeedSystem.Karaoke] = 1f; Run(3f);
            Assert.AreEqual(NeedKind.Chat, _needs.Of(1), "no station answers that");
            Assert.IsTrue(_needs.Attend(_sim, 1, out var kind)); Assert.AreEqual(NeedKind.Chat, kind);
            Assert.AreEqual(NeedKind.Thanks, _needs.Of(1));
            Assert.IsFalse(_needs.Attend(_sim, 1, out _), "nothing left to help with");
            Assert.IsFalse(_needs.Attend(_sim, 99, out _), "nobody there");
            Run(NeedSystem.SoothedSec - 2f); Assert.AreEqual(NeedKind.None, _needs.Of(1), "left alone for a while");
            Run(4f); Assert.AreEqual(NeedKind.Chat, _needs.Of(1), "and then asks again");
        }

        [Test] public void An_Ignored_Need_Spoils_The_Mood_But_Only_So_Far_And_Then_Lapses()
        {
            Start("need: chat rider.boredom >= 0\n"); SettleIn();
            float before = A().Mood;
            Run(NeedSystem.GiveUpSec - 2f); Assert.Less(A().Mood, before - 0.5f);
            Assert.AreEqual(PassengerState.Agitated, A().State, "an ignored passenger makes a scene");
            Assert.GreaterOrEqual(A().Mood, NeedSystem.MoodFloor - 0.01f);
            Run(2f); Assert.AreEqual(NeedKind.None, _needs.Of(1)); Assert.AreEqual(1, _needs.Ignored); Assert.AreEqual(0f, A().Unmet);
            Run(6f); Assert.Greater(A().Mood, 0.6f, "and calms down again afterwards");
        }

        [Test] public void Only_A_Few_Ask_At_Once_And_A_Leaver_Asks_Nothing()
        {
            Start("need: chat rider.boredom >= 0\n", 20); SettleIn();
            Assert.AreEqual(NeedSystem.MaxOpen, _needs.Open);
            int asking = Enumerable.Range(1, 20).First(i => _needs.Of(i) == NeedKind.Chat);
            _sim.Alight(asking); Run(0.2f);
            Assert.AreEqual(NeedKind.None, _needs.Of(asking)); Assert.AreEqual(NeedSystem.MaxOpen, _needs.Open, "somebody else takes the turn");
        }

        [Test] public void Forty_Riders_Cost_Less_Than_A_Millisecond_A_Step()
        {
            Start("need: chat rider.boredom >= 0\nneed: smooth bus.lurch > 2\n", 40); SettleIn();
            var sw = Stopwatch.StartNew(); const int n = 2000;
            for (int i = 0; i < n; i++) _needs.Step(Dt, _sim, _world);
            Assert.Less(sw.Elapsed.TotalMilliseconds / n, 1.0);
        }
    }
}
