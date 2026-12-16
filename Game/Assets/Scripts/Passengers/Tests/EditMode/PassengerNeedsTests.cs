using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    public class PassengerNeedsTests
    {
        static RuleCardData Card()
        {
            var c = new RuleCardData { CardId = "n", ArchetypeId = "t" };
            c.WantAll.Add(new Condition("bus.seats_free", CompareOp.Gt, 0f));
            c.PeeveAny.Add(new Condition("bus.noise", CompareOp.Gt, 50f));
            c.PeeveAny.Add(new Condition("bus.speed", CompareOp.Gt, 17f));
            return c;
        }

        [Test] public void Each_Card_Condition_Becomes_A_Need_With_Its_Key()
        {
            var needs = PassengerNeeds.Derive(Card(), new Dictionary<string, float> { ["bus.seats_free"] = 3f, ["bus.noise"] = 20f, ["bus.speed"] = 5f });
            Assert.AreEqual(3, needs.Count);
            Assert.AreEqual(NeedKind.Want, needs[0].Kind); Assert.AreEqual("needs.key.bus_seats_free", needs[0].LabelKey);
            Assert.AreEqual(NeedKind.Peeve, needs[1].Kind); Assert.AreEqual("needs.key.bus_noise", needs[1].LabelKey);
            foreach (var n in needs) { Assert.IsTrue(n.Met); Assert.AreEqual(1f, n.Satisfaction01); }
            Assert.AreEqual(1f, PassengerNeeds.Satisfaction(needs));
        }

        [Test] public void Needs_Reflect_The_Card_Exactly_Like_IsSatisfied()
        {
            var card = Card();
            var worlds = new[]
            {
                new Dictionary<string, float> { ["bus.seats_free"] = 3f, ["bus.noise"] = 20f, ["bus.speed"] = 5f },
                new Dictionary<string, float> { ["bus.seats_free"] = 0f, ["bus.noise"] = 20f, ["bus.speed"] = 5f },
                new Dictionary<string, float> { ["bus.seats_free"] = 3f, ["bus.noise"] = 90f, ["bus.speed"] = 5f },
                new Dictionary<string, float> { ["bus.seats_free"] = 3f, ["bus.noise"] = 20f, ["bus.speed"] = 25f },
                new Dictionary<string, float>(),
            };
            foreach (var w in worlds)
            {
                var needs = PassengerNeeds.Derive(card, w); bool allMet = true; foreach (var n in needs) allMet &= n.Met;
                Assert.AreEqual(card.IsSatisfied(w), allMet);
                Assert.AreEqual(allMet, PassengerNeeds.Satisfaction(needs) >= 1f);
            }
        }

        [Test] public void Unmet_Peeve_Gets_Less_Satisfied_The_Further_Past_The_Threshold()
        {
            var card = Card();
            float a = PassengerNeeds.Derive(card, new Dictionary<string, float> { ["bus.seats_free"] = 1f, ["bus.noise"] = 55f })[1].Satisfaction01;
            float b = PassengerNeeds.Derive(card, new Dictionary<string, float> { ["bus.seats_free"] = 1f, ["bus.noise"] = 95f })[1].Satisfaction01;
            Assert.Less(a, 1f); Assert.Less(b, a); Assert.GreaterOrEqual(b, 0f);
            var bad = PassengerNeeds.Derive(card, new Dictionary<string, float> { ["bus.seats_free"] = float.NaN, ["bus.noise"] = float.PositiveInfinity });
            foreach (var n in bad) Assert.That(n.Satisfaction01, Is.InRange(0f, 1f));
        }

        [Test] public void Card_Without_Conditions_Gives_One_Overall_Need_And_Null_Card_None()
        {
            var needs = PassengerNeeds.Derive(new RuleCardData { CardId = "e" }, null);
            Assert.AreEqual(1, needs.Count); Assert.AreEqual(PassengerNeeds.OverallKey, needs[0].LabelKey); Assert.IsTrue(needs[0].Met);
            Assert.AreEqual(0, PassengerNeeds.Derive(null, null).Count);
        }

        [Test] public void Board_Lists_Passengers_By_Id_With_Mood_And_Is_Deterministic()
        {
            var w = new Dictionary<string, float> { ["bus.seats_free"] = 0f, ["bus.noise"] = 70f, ["bus.speed"] = 5f };
            List<NeedsBoardRow> Run()
            {
                var sim = new PassengerSimulation(new BodyBudget(), 7);
                foreach (var id in new[] { 5, 2, 9 }) Assert.IsTrue(sim.Add(new PassengerAgent(id, "a" + id, Card())).IsOk);
                for (int i = 0; i < 10; i++) sim.Step(1f / 30f, w);
                return PassengerNeeds.Board(sim.Agents, w);
            }
            var x = Run(); var y = Run();
            Assert.AreEqual(3, x.Count); Assert.AreEqual(2, x[0].PassengerId); Assert.AreEqual(5, x[1].PassengerId); Assert.AreEqual(9, x[2].PassengerId);
            for (int i = 0; i < x.Count; i++)
            {
                Assert.AreEqual(x[i].PassengerId, y[i].PassengerId); Assert.AreEqual(x[i].Mood, y[i].Mood); Assert.AreEqual(x[i].Boredom, y[i].Boredom);
                Assert.AreEqual(x[i].Satisfaction01, y[i].Satisfaction01); Assert.AreEqual(2, x[i].Unmet);
                Assert.AreEqual(x[i].Needs.Count, y[i].Needs.Count);
                for (int k = 0; k < x[i].Needs.Count; k++) { Assert.AreEqual(x[i].Needs[k].Met, y[i].Needs[k].Met); Assert.AreEqual(x[i].Needs[k].Satisfaction01, y[i].Needs[k].Satisfaction01); }
            }
            Assert.AreEqual(0, PassengerNeeds.Board(null, w).Count);
        }
    }
}
