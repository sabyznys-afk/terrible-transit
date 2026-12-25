using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Achievements.Tests
{
    /// <summary>E08: each achievement fed by the career totals or by a one-moment fact unlocks exactly once, also after a save and reload.</summary>
    public class AchievementCareerTests
    {
        static AchievementService Service(Dictionary<string, int> fired)
        {
            var platform = new MockPlatform(); platform.Initialize();
            var s = new AchievementService(platform);
            s.Unlocked += d => fired[d.Id] = fired.TryGetValue(d.Id, out int n) ? n + 1 : 1;
            return s;
        }

        static AchievementCareer Reload(AchievementCareer c)
        {
            Assert.IsTrue(AchievementCareer.TryParse(c.Write(), out var back));
            Assert.AreEqual(c.Write(), back.Write());
            return back;
        }

        [Test]
        public void Career_Achievements_Unlock_Exactly_Once()
        {
            var fired = new Dictionary<string, int>(); var s = Service(fired);
            var c = new AchievementCareer();
            string[] stations = { "Driver", "DoorOperator", "Conductor", "Mechanic", "Entertainer", "Navigator", "RoofOperator", "Supervisor" };
            for (int i = 0; i < 30; i++)
            {
                c.Shift(4, 2000);
                c.EventLivedThrough(); c.EventSeen("event" + (i % 22)); c.Recovered(); c.Assisted();
                c.StationUsed(stations[i % stations.Length]); c.PassengerDelivered("type" + (i % 7)); c.PassedFirstTry(1 + i % 12);
                s.Consume(c.Report(new FactBatch()));
                c = Reload(c);
                s.Consume(c.Report(new FactBatch()));
            }
            foreach (var id in new[] { "streak_5", "streak_15", "lifetime_fares", "first_event", "events_25", "event_collector", "event_master",
                "recoveries_10", "helping_hand", "stations_3", "all_stations", "meet_the_crowd", "first_try_10" })
                Assert.AreEqual(1, fired.TryGetValue(id, out int n) ? n : 0, id);
        }

        [Test]
        public void A_Weak_Shift_Breaks_The_Streak_And_Repeats_Do_Not_Count_Twice()
        {
            var c = new AchievementCareer();
            c.Shift(5, 10); c.Shift(4, 0); Assert.AreEqual(2, c.StarStreak);
            c.Shift(3, -5); Assert.AreEqual(0, c.StarStreak); Assert.AreEqual(10, c.LifetimeFares);
            c.StationUsed("Driver"); c.StationUsed("Driver"); c.PassedFirstTry(3); c.PassedFirstTry(3); c.EventSeen("fog_bank"); c.EventSeen("fog_bank");
            Assert.AreEqual(1, c.StationTypes); Assert.AreEqual(1, c.FirstTryPasses); Assert.AreEqual(1, c.EventTypes);
        }

        [Test]
        public void Vips_Are_Counted_For_Good_And_A_Line_Without_Them_Still_Reads()
        {
            var fired = new Dictionary<string, int>(); var s = Service(fired);
            var c = new AchievementCareer();
            c.Vip(0); c.Vip(-3); Assert.AreEqual(0, c.Vips);
            for (int i = 0; i < 26; i++) { c.Vip(1); c = Reload(c); s.Consume(c.Report(new FactBatch())); }
            Assert.AreEqual(26, c.Vips);
            Assert.AreEqual(1, fired["vip_first"]); Assert.AreEqual(1, fired["vip_25"]);
            Assert.IsTrue(AchievementCareer.TryParse("1|3|0|0|0|0||||", out var old), "written before VIPs existed");
            Assert.AreEqual(3, old.StarStreak); Assert.AreEqual(0, old.Vips);
        }

        [TestCase("time_to_spare")]
        [TestCase("spotless_bus")]
        [TestCase("calm_under_fire")]
        [TestCase("chaos_cap")]
        [TestCase("back_on_the_bus")]
        [TestCase("survived_the_drop")]
        public void One_Moment_Achievements_Unlock_Exactly_Once(string id)
        {
            var fired = new Dictionary<string, int>(); var s = Service(fired);
            AchievementDefinition d = null; foreach (var a in AchievementCatalog.All) if (a.Id == id) d = a;
            var b = new FactBatch(); foreach (var clause in d.Clauses) b.Set(clause.Fact, clause.Threshold);
            s.Consume(b); s.Consume(b);
            Assert.AreEqual(1, fired[id]);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("1|1|2")]
        [TestCase("2|0|0|0|0|0||||")]
        [TestCase("1|-1|0|0|0|0||||")]
        [TestCase("1|0|0|0|0|0|a,a|||")]
        [TestCase("1|0|0|0|0|0|a b|||")]
        public void A_Damaged_Line_Is_Refused(string line)
        {
            Assert.IsFalse(AchievementCareer.TryParse(line, out var c));
            Assert.AreEqual(new AchievementCareer().Write(), c.Write());
        }
    }
}
