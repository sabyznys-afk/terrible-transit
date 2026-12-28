using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers.Tests
{
    public class IncidentTests
    {
        static IncidentBoard Board() => new IncidentBoard(7UL);
        static List<IncidentNews> Run(IncidentBoard b, float seconds, System.Action<float> each = null)
        {
            var news = new List<IncidentNews>();
            for (float t = 0f; t < seconds - 0.001f; t += 0.5f) { each?.Invoke(0.5f); b.Step(0.5f, news); }
            return news;
        }

        [Test] public void Every_Kind_Has_Time_To_Answer_It_And_A_Price_For_Not_Doing_So()
        {
            foreach (IncidentKind kind in System.Enum.GetValues(typeof(IncidentKind)))
            {
                var r = IncidentRules.For(kind);
                Assert.Greater(r.Patience, 4f * r.Work, kind + ": a walk down the bus has to fit");
                Assert.Greater(r.Work, 0f, kind.ToString());
                Assert.IsTrue(r.IgnoredMoodHit > 0f || r.Fine > 0, kind + " costs nothing when ignored");
            }
        }

        [Test] public void Work_Settles_It_And_The_Right_Role_Is_Twice_As_Quick()
        {
            var rule = IncidentRules.For(IncidentKind.Sick);
            var other = rule.Best == StationId.Driver ? StationId.Navigator : StationId.Driver;
            foreach (var (who, needed) in new[] { (other, rule.Work), (rule.Best, rule.Work * 0.5f) })
            {
                var b = Board(); Assert.IsTrue(b.Start(IncidentKind.Sick, 3));
                var news = new List<IncidentNews>();
                b.Work(3, who, needed * 0.8f, news);
                Assert.AreEqual(1, b.Open.Count, "not yet, " + who);
                b.Work(3, who, needed * 0.3f, news);
                Assert.AreEqual(0, b.Open.Count, who.ToString());
                Assert.AreEqual(IncidentOutcome.Settled, news.Single().Outcome);
                Assert.AreEqual(who, news.Single().By);
            }
        }

        [Test] public void Ignored_Too_Long_It_Is_Paid_For_Once_And_Is_Still_There()
        {
            var b = Board(); b.Start(IncidentKind.Smoking, 1);
            var news = Run(b, IncidentRules.For(IncidentKind.Smoking).Patience * 3f);
            var bad = news.Single();
            Assert.AreEqual(IncidentOutcome.Ignored, bad.Outcome);
            Assert.Greater(bad.Fine, 0);
            Assert.AreEqual(1, b.Open.Count, "somebody still has to deal with it");
            Assert.IsTrue(b.Open[0].Overdue);
        }

        [Test] public void Somebody_Alone_Gets_Longer()
        {
            var b = Board(); b.PatienceScale = 2f; b.Start(IncidentKind.Smoking, 1);
            float patience = IncidentRules.For(IncidentKind.Smoking).Patience;
            Assert.IsEmpty(Run(b, patience * 1.5f));
            Assert.AreEqual(patience * 0.5f, b.SecondsLeft(b.Open[0]), 0.6f);
            Assert.AreEqual(IncidentOutcome.Ignored, Run(b, patience).Single().Outcome);
            Assert.AreEqual(0f, b.SecondsLeft(b.Open[0]));
        }

        [Test] public void Somebody_Who_Leaves_Takes_Their_Incident_With_Them()
        {
            var b = Board(); b.Start(IncidentKind.LoudTalker, 4);
            var news = new List<IncidentNews>();
            b.Gone(4, news);
            Assert.AreEqual(0, b.Open.Count);
            Assert.AreEqual(IncidentOutcome.Left, news.Single().Outcome);
            b.Gone(99, news);
            Assert.AreEqual(1, news.Count);
        }

        [Test] public void One_At_A_Time_Per_Person_And_Not_More_Than_The_Cap()
        {
            var b = Board();
            Assert.IsTrue(b.Start(IncidentKind.LoudTalker, 1));
            Assert.IsFalse(b.Start(IncidentKind.Sick, 1));
            for (int id = 2; id <= IncidentBoard.MaxOpen; id++) Assert.IsTrue(b.Start(IncidentKind.AisleBlock, id));
            Assert.IsFalse(b.Start(IncidentKind.AisleBlock, 100));
        }

        static List<IncidentCandidate> FullBus() =>
            PassengerBehaviours.ArchetypeIds.OrderBy(s => s, System.StringComparer.Ordinal).Select((a, i) => new IncidentCandidate(i + 1, a, i % 2 == 0)).ToList();

        static List<(float At, IncidentKind Kind, int Who)> Plan(float hazard, ulong seed, float seconds)
        {
            var b = new IncidentBoard(seed); var made = new List<(float, IncidentKind, int)>(); var news = new List<IncidentNews>();
            var bus = FullBus();
            for (float t = 0f; t < seconds; t += 0.5f)
            {
                if (b.Plan(0.5f, hazard, bus) is Incident i) { made.Add((t, i.Kind, i.PassengerId)); b.Gone(i.PassengerId, news); }
                b.Step(0.5f, news);
            }
            return made;
        }

        [Test] public void Nothing_Happens_Where_The_Level_Has_No_Hazard()
        {
            Assert.IsEmpty(Plan(0f, 7UL, 3600f));
        }

        [Test] public void The_Harder_The_Level_The_Sooner_They_Come_With_Quiet_Between()
        {
            var mild = Plan(0.3f, 7UL, 1800f); var hard = Plan(1f, 7UL, 1800f);
            Assert.Greater(mild.Count, 3); Assert.Greater(hard.Count, mild.Count);
            for (int i = 1; i < hard.Count; i++) Assert.GreaterOrEqual(hard[i].At - hard[i - 1].At, IncidentBoard.LeastGap - 0.6f);
            Assert.GreaterOrEqual(hard[0].At, IncidentBoard.LeastGap - 0.6f, "not the moment the shift starts");
            CollectionAssert.AreEqual(hard, Plan(1f, 7UL, 1800f), "the same shift, the same incidents");
            CollectionAssert.AreNotEqual(hard, Plan(1f, 8UL, 1800f));
            Assert.GreaterOrEqual(Plan(1f, 7UL, 7200f).Select(i => i.Kind).Distinct().Count(), 6, "variety");
        }

        [Test] public void The_Person_Has_To_Fit_The_Incident()
        {
            foreach (var (_, kind, who) in Plan(1f, 11UL, 7200f))
            {
                var p = FullBus().Single(c => c.Id == who);
                Assert.Greater(IncidentRules.Weight(kind, p.Archetype), 0f, kind + " for " + p.Archetype);
                if (kind == IncidentKind.AisleBlock) Assert.IsFalse(p.Seated, "a seated rider blocks no aisle");
                if (kind == IncidentKind.Dozing) Assert.IsTrue(p.Seated, "dozing is done sitting");
            }
            Assert.AreEqual(0f, IncidentRules.Weight(IncidentKind.Smoking, "gertrude"));
            Assert.Greater(IncidentRules.Weight(IncidentKind.Dozing, "sally"), IncidentRules.Weight(IncidentKind.Dozing, "carl"));
        }
    }
}
