using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Achievements;

namespace TerribleTransit.Achievements.Tests
{
    /// <summary>
    /// E08: walks every achievement definition. Each one is fed exactly its threshold facts and must unlock exactly once:
    /// not again on repeated updates, not again after the progress is saved and loaded (also into a new service), and not
    /// when any single clause is missed by one step. Uses the CountingPlatform of AchievementTests (same assembly).
    /// </summary>
    public class AchievementWalkTests
    {
        static CountingPlatform Online() { var p = new CountingPlatform(); Assert.IsTrue(p.Initialize().IsOk); return p; }

        static FactBatch Exactly(AchievementDefinition d)
        {
            var b = new FactBatch();
            foreach (var c in d.Clauses) b.Set(c.Fact, c.Threshold);
            return b;
        }

        public static IEnumerable<string> Ids() => AchievementCatalog.All.Select(d => d.Id);

        [TestCaseSource(nameof(Ids))]
        public void Unlocks_Exactly_Once_Also_After_Save_And_Reload(string id)
        {
            Assert.IsTrue(AchievementCatalog.TryGet(id, out var d));
            var platform = Online();
            var service = new AchievementService(platform);
            int events = 0; service.Unlocked += a => { if (a.Id == id) events++; };
            var batch = Exactly(d);

            var fresh = service.Consume(batch);
            Assert.AreEqual(1, fresh.Count(x => x == id), "first batch must unlock " + id);
            Assert.IsTrue(service.IsUnlocked(id));
            Assert.AreEqual(1, events); Assert.AreEqual(1, platform.UnlockCalls[id]);

            for (int i = 0; i < 5; i++) Assert.AreEqual(0, service.Consume(batch).Count(x => x == id), "repeat " + i);   // repeated updates
            Assert.AreEqual(1, events); Assert.AreEqual(1, platform.UnlockCalls[id]);

            // a richer batch (everything above the threshold) is also not a second unlock
            var bigger = new FactBatch();
            foreach (var c in d.Clauses) bigger.Set(c.Fact, c.Op == Compare.AtLeast ? Facts.RangeOf(c.Fact).Max : Facts.RangeOf(c.Fact).Min <= c.Threshold ? c.Threshold : Facts.RangeOf(c.Fact).Min);
            service.Consume(bigger);
            Assert.AreEqual(1, events); Assert.AreEqual(1, platform.UnlockCalls[id]);

            // save, reload into the same service and into a brand new one
            string saved = service.Progress.Write();
            Assert.IsTrue(AchievementProgress.TryParse(saved, out var loaded));
            Assert.IsTrue(loaded.IsUnlocked(id));
            service.Load(loaded);
            Assert.AreEqual(0, service.Consume(batch).Count(x => x == id));
            var second = new AchievementService(platform, loaded);
            int events2 = 0; second.Unlocked += a => { if (a.Id == id) events2++; };
            Assert.AreEqual(0, second.Consume(batch).Count(x => x == id));
            Assert.AreEqual(0, events2); Assert.AreEqual(1, events); Assert.AreEqual(1, platform.UnlockCalls[id]);

            // a fresh platform that does not know it yet is told once by the sync, and then stays quiet
            var other = Online(); var third = new AchievementService(other, loaded);
            third.SyncWithPlatform(); third.SyncWithPlatform(); third.Consume(batch);
            Assert.AreEqual(1, other.UnlockCalls[id]);
            Assert.AreEqual(saved, third.Progress.Write());
        }

        [TestCaseSource(nameof(Ids))]
        public void Does_Not_Unlock_When_Any_Single_Clause_Is_Missed(string id)
        {
            Assert.IsTrue(AchievementCatalog.TryGet(id, out var d));
            for (int miss = 0; miss < d.Clauses.Length; miss++)
            {
                var c = d.Clauses[miss];
                double off = c.Op == Compare.AtLeast ? c.Threshold - 1 : c.Threshold + 1;
                var batch = new FactBatch();
                for (int k = 0; k < d.Clauses.Length; k++) batch.Set(d.Clauses[k].Fact, k == miss ? off : d.Clauses[k].Threshold);
                // duplicate facts in one definition would make this unreliable: the later Set wins
                if (d.Clauses.Count(x => x.Fact == c.Fact) > 1) continue;
                var service = new AchievementService(Online());
                Assert.IsFalse(service.Consume(batch).Contains(id), id + " unlocked although clause " + miss + " (" + c.Fact + ") was missed");
                // a clause fact that is not reported at all never satisfies it either
                var without = new FactBatch();
                for (int k = 0; k < d.Clauses.Length; k++) if (k != miss) without.Set(d.Clauses[k].Fact, d.Clauses[k].Threshold);
                if (d.Clauses.Count(x => x.Fact == c.Fact) == 1) Assert.IsFalse(new AchievementService(Online()).Consume(without).Contains(id), id + " unlocked without " + c.Fact);
            }
        }

        [Test]
        public void All_Definitions_One_After_Another_On_One_Service_Each_Unlock_Once()
        {
            var platform = Online(); var service = new AchievementService(platform);
            var events = new Dictionary<string, int>();
            service.Unlocked += a => events[a.Id] = events.TryGetValue(a.Id, out int n) ? n + 1 : 1;
            foreach (var d in AchievementCatalog.All) service.Consume(Exactly(d));
            foreach (var d in AchievementCatalog.All) service.Consume(Exactly(d));    // second pass changes nothing
            Assert.AreEqual(AchievementCatalog.Count, service.UnlockedCount, "ids that never unlocked: " + string.Join(",", AchievementCatalog.All.Where(d => !service.IsUnlocked(d.Id)).Select(d => d.Id)));
            foreach (var d in AchievementCatalog.All) { Assert.AreEqual(1, events[d.Id], d.Id); Assert.AreEqual(1, platform.UnlockCalls[d.Id], d.Id); }
            Assert.IsTrue(AchievementProgress.TryParse(service.Progress.Write(), out var back));
            Assert.AreEqual(AchievementCatalog.Count, back.Count);
        }
    }
}
