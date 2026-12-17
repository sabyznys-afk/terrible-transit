using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Achievements.Tests
{
    /// <summary>Wraps MockPlatform and counts how often each achievement id was passed to UnlockAchievement.</summary>
    sealed class CountingPlatform : IPlatformService
    {
        public readonly MockPlatform Inner = new MockPlatform();
        public readonly Dictionary<string, int> UnlockCalls = new Dictionary<string, int>();
        public readonly Dictionary<string, int> AcceptedCalls = new Dictionary<string, int>();
        public PlatformState State => Inner.State; public PlayerId LocalUser => Inner.LocalUser; public string LocalUserName => Inner.LocalUserName; public bool CloudEnabled => Inner.CloudEnabled;
        public Result Initialize() => Inner.Initialize(); public void Shutdown() => Inner.Shutdown(); public void RunCallbacks() => Inner.RunCallbacks();
        public Result SetRichPresence(string k, string v) => Inner.SetRichPresence(k, v); public Result ClearRichPresence() => Inner.ClearRichPresence();
        public Result UnlockAchievement(string id)
        {
            UnlockCalls[id] = UnlockCalls.TryGetValue(id, out int n) ? n + 1 : 1;
            var r = Inner.UnlockAchievement(id);
            if (r.IsOk) AcceptedCalls[id] = AcceptedCalls.TryGetValue(id, out int m) ? m + 1 : 1;
            return r;
        }
        public Result<bool> IsAchievementUnlocked(string id) => Inner.IsAchievementUnlocked(id);
        public Result TimelineMarker(string t, double o) => Inner.TimelineMarker(t, o);
        public Result<string> CreateJoinTicket() => Inner.CreateJoinTicket();
        public event Action<string> JoinRequested { add { } remove { } }
        public Result CloudWrite(string n, byte[] d) => Inner.CloudWrite(n, d); public Result<byte[]> CloudRead(string n) => Inner.CloudRead(n);
        public Result<CloudFileInfo> CloudStat(string n) => Inner.CloudStat(n); public Result ResolveConflict(string n, CloudChoice c) => Inner.ResolveConflict(n, c);
        public event Action<CloudConflict> CloudConflictDetected { add { } remove { } }
    }

    public class AchievementTests
    {
        static CountingPlatform OnlinePlatform() { var p = new CountingPlatform(); Assert.IsTrue(p.Initialize().IsOk); return p; }

        /// <summary>Test-mode batch: exactly meets every clause of the definition and reports nothing else.</summary>
        static FactBatch Satisfying(AchievementDefinition d)
        {
            var b = new FactBatch();
            foreach (var c in d.Clauses) b.Set(c.Fact, c.Threshold);
            return b;
        }

        // ---------- catalogue ----------

        [Test]
        public void Catalogue_Has_Fifty_Unique_Well_Formed_Definitions()
        {
            Assert.AreEqual(AchievementCatalog.ExpectedCount, AchievementCatalog.Count);
            Assert.AreEqual(50, AchievementCatalog.All.Select(d => d.Id).Distinct().Count());
            foreach (var d in AchievementCatalog.All) Assert.IsTrue(Regex.IsMatch(d.Id, "^[a-z0-9_]+$"), d.Id);
        }

        [Test]
        public void Every_Threshold_Is_Reachable_And_Not_Trivial()
        {
            foreach (var d in AchievementCatalog.All)
                foreach (var c in d.Clauses)
                {
                    var r = Facts.RangeOf(c.Fact);
                    if (c.Op == Compare.AtLeast) { Assert.LessOrEqual(c.Threshold, r.Max, d.Id + " unreachable"); Assert.Greater(c.Threshold, r.Min, d.Id + " always true"); }
                    else { Assert.GreaterOrEqual(c.Threshold, r.Min, d.Id + " unreachable"); Assert.Less(c.Threshold, r.Max, d.Id + " always true"); }
                }
        }

        [Test]
        public void No_Two_Definitions_Share_A_Condition()
        {
            string Key(AchievementDefinition d) => string.Join(";", d.Clauses.OrderBy(c => (int)c.Fact).Select(c => (int)c.Fact + (c.Op == Compare.AtLeast ? ">=" : "<=") + c.Threshold));
            var keys = AchievementCatalog.All.Select(Key).ToList();
            Assert.AreEqual(keys.Count, keys.Distinct().Count());
        }

        [Test]
        public void Every_Fact_Is_Used_By_At_Least_One_Definition()
        {
            var used = new HashSet<FactId>(AchievementCatalog.All.SelectMany(d => d.Clauses.Select(c => c.Fact)));
            for (int i = 0; i < Facts.Count; i++) Assert.IsTrue(used.Contains((FactId)i), "unused fact " + (FactId)i);
            Assert.AreEqual(Facts.Count, Enum.GetValues(typeof(FactId)).Length);
        }

        // ---------- localisation proposal ----------

        static string FindRepoFile(string relative)
        {
            foreach (var start in new[] { TestContext.CurrentContext.TestDirectory, Directory.GetCurrentDirectory() })
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    var p = Path.Combine(dir.FullName, relative);
                    if (File.Exists(p)) return p;
                }
            Assert.Fail("not found: " + relative); return null;
        }

        static Dictionary<string, string> Section(string json, string lang, string nextLang)
        {
            int a = json.IndexOf("\"" + lang + "\": {", StringComparison.Ordinal);
            Assert.GreaterOrEqual(a, 0, lang);
            int b = nextLang == null ? json.Length : json.IndexOf("\"" + nextLang + "\": {", StringComparison.Ordinal);
            var d = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(json.Substring(a, b - a), "\"(ach\\.[^\"]+)\":\\s*\"([^\"]*)\"")) d.Add(m.Groups[1].Value, m.Groups[2].Value);
            return d;
        }

        [Test]
        public void Proposed_Strings_Cover_Every_Definition_In_En_And_Cs_With_Placeholder_Parity()
        {
            string json = File.ReadAllText(FindRepoFile("Documentation/Production/data/achievement_strings.json"));
            var en = Section(json, "en", "cs"); var cs = Section(json, "cs", null);
            string Ph(string s) => string.Join(",", Regex.Matches(s, "\\{[^}]*\\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
            foreach (var d in AchievementCatalog.All)
                foreach (var key in new[] { d.NameKey, d.DescriptionKey })
                {
                    Assert.IsTrue(en.ContainsKey(key) && en[key].Length > 0, "en " + key);
                    Assert.IsTrue(cs.ContainsKey(key) && cs[key].Length > 0, "cs " + key);
                    Assert.AreEqual(Ph(en[key]), Ph(cs[key]), "placeholders " + key);
                    Assert.That(Ph(en[key]), Is.EqualTo("").Or.EqualTo("{0}"), key);
                }
            Assert.AreEqual(100, en.Count); Assert.AreEqual(100, cs.Count);   // no orphan keys
            foreach (var d in AchievementCatalog.All) Assert.AreNotEqual(en[d.NameKey], en[d.DescriptionKey]);
        }

        // ---------- triggering ----------

        [Test]
        public void Test_Mode_Trigger_Of_All_Fifty()
        {
            foreach (var d in AchievementCatalog.All)
            {
                var platform = OnlinePlatform(); var svc = new AchievementService(platform);
                var fired = new List<string>(); svc.Unlocked += x => fired.Add(x.Id);
                var fresh = svc.Consume(Satisfying(d));
                CollectionAssert.Contains(fresh, d.Id);
                Assert.IsTrue(svc.IsUnlocked(d.Id), d.Id);
                Assert.IsTrue(platform.Inner.IsAchievementUnlocked(d.Id).Value, d.Id + " not pushed to platform");
                Assert.AreEqual(1, fired.Count(x => x == d.Id), d.Id);
                // replay of the same batch is a no-op
                Assert.AreEqual(0, svc.Consume(Satisfying(d)).Count);
                Assert.AreEqual(1, fired.Count(x => x == d.Id)); Assert.AreEqual(1, platform.UnlockCalls[d.Id]);
            }
        }

        [Test]
        public void A_Missed_Or_Missing_Clause_Does_Not_Unlock()
        {
            foreach (var d in AchievementCatalog.All)
                for (int skip = 0; skip < d.Clauses.Length; skip++)
                {
                    var missing = new FactBatch(); var missed = new FactBatch();
                    for (int i = 0; i < d.Clauses.Length; i++)
                    {
                        var c = d.Clauses[i];
                        if (i == skip) missed.Set(c.Fact, c.Op == Compare.AtLeast ? c.Threshold - 1 : c.Threshold + 1);
                        else { missing.Set(c.Fact, c.Threshold); missed.Set(c.Fact, c.Threshold); }
                    }
                    Assert.IsFalse(d.IsMetBy(missing), d.Id + " clause " + skip + " absent");
                    Assert.IsFalse(d.IsMetBy(missed), d.Id + " clause " + skip + " missed");
                    Assert.IsFalse(new AchievementService(OnlinePlatform()).Consume(missed).Contains(d.Id));
                }
        }

        [Test]
        public void Nan_And_Infinity_Count_As_Not_Reported()
        {
            var b = new FactBatch().Set(FactId.PassengersLost, double.NaN).Set(FactId.ShiftStars, 5).Set(FactId.PassengersDelivered, 20);
            AchievementCatalog.TryGet("nobody_left_behind", out var d);
            Assert.IsFalse(d.IsMetBy(b));                       // an at-most clause on a missing fact must not pass
            Assert.IsFalse(d.IsMetBy(null));
            Assert.IsFalse(new FactBatch().Set(FactId.ShiftStars, double.PositiveInfinity).TryGet(FactId.ShiftStars, out _));
        }

        [Test]
        public void Hand_Written_Shift_Scenarios_Unlock_What_A_Player_Expects()
        {
            // Written by hand, not derived from the definitions.
            var svc = new AchievementService(OnlinePlatform());
            var first = svc.Consume(new FactBatch().Set(FactId.ShiftStars, 5).Set(FactId.ShiftsCompleted, 1).Set(FactId.PassengersDelivered, 12).Set(FactId.PassengersLost, 0));
            CollectionAssert.AreEquivalent(new[] { "first_shift", "five_stars", "nobody_left_behind" }, first);
            var bad = svc.Consume(new FactBatch().Set(FactId.ShiftStars, 5).Set(FactId.ShiftsCompleted, 2).Set(FactId.PassengersDelivered, 12).Set(FactId.PassengersLost, 2));
            Assert.AreEqual(0, bad.Count);
            var cash = svc.Consume(new FactBatch().Set(FactId.CashBalance, 12000));
            CollectionAssert.AreEquivalent(new[] { "first_thousand", "ten_thousand" }, cash);
        }

        // ---------- exactly once ----------

        [Test]
        public void Replaying_One_Batch_Many_Times_Fires_Once_Each()
        {
            var platform = OnlinePlatform(); var svc = new AchievementService(platform);
            int events = 0; svc.Unlocked += _ => events++;
            var batch = new FactBatch().Set(FactId.ShiftsCompleted, 10).Set(FactId.ShiftStars, 5);
            var firstRun = svc.Consume(batch).Count;
            for (int i = 0; i < 20; i++) Assert.AreEqual(0, svc.Consume(batch).Count);
            Assert.Greater(firstRun, 0);
            Assert.AreEqual(firstRun, events);
            Assert.IsTrue(platform.UnlockCalls.Values.All(n => n == 1));
        }

        [Test]
        public void Consuming_Null_Changes_Nothing()
        {
            var svc = new AchievementService(OnlinePlatform());
            Assert.AreEqual(0, svc.Consume(null).Count); Assert.AreEqual(0, svc.UnlockedCount);
        }

        // ---------- persistence ----------

        [Test]
        public void Save_String_Round_Trips_And_Is_In_Catalogue_Order()
        {
            var p = new AchievementProgress();
            Assert.IsTrue(p.Add("stage_3")); Assert.IsTrue(p.Add("first_shift")); Assert.IsFalse(p.Add("first_shift")); Assert.IsFalse(p.Add("not_an_achievement"));
            Assert.AreEqual("1|first_shift,stage_3", p.Write());
            Assert.IsTrue(AchievementProgress.TryParse(p.Write(), out var back));
            Assert.AreEqual(p.Write(), back.Write());
            Assert.IsTrue(AchievementProgress.TryParse(new AchievementProgress().Write(), out var empty)); Assert.AreEqual(0, empty.Count);
        }

        [TestCase(null)] [TestCase("")] [TestCase("1")] [TestCase("2|first_shift")] [TestCase("1|nope")] [TestCase("1|first_shift,first_shift")]
        [TestCase("1|first_shift|x")] [TestCase("1|first_shift,")] [TestCase("1| first_shift")]
        public void Damaged_Save_Is_Refused_As_A_Whole(string text)
        {
            Assert.IsFalse(AchievementProgress.TryParse(text, out var p));
            Assert.AreEqual(0, p.Count);
        }

        [Test]
        public void Reload_Then_Replay_Does_Not_Fire_Again()
        {
            var platform = OnlinePlatform(); var a = new AchievementService(platform);
            var batch = new FactBatch().Set(FactId.ShiftsCompleted, 1);
            a.Consume(batch);
            Assert.IsTrue(AchievementProgress.TryParse(a.Progress.Write(), out var loaded));
            var b = new AchievementService(platform, loaded); int events = 0; b.Unlocked += _ => events++;
            Assert.AreEqual(0, b.Consume(batch).Count); Assert.AreEqual(0, events); Assert.AreEqual(1, platform.UnlockCalls["first_shift"]);
            b.Load(null); Assert.AreEqual(0, b.UnlockedCount);            // a refused save means a fresh set
        }

        // ---------- platform ----------

        [Test]
        public void Offline_Platform_Unlocks_Locally_Once_And_Syncs_Later_Once()
        {
            var platform = new CountingPlatform();                        // never initialised: every call fails
            var svc = new AchievementService(platform); int events = 0; svc.Unlocked += _ => events++;
            var batch = new FactBatch().Set(FactId.ShiftsCompleted, 1);
            Assert.AreEqual(1, svc.Consume(batch).Count);
            Assert.AreEqual(0, svc.Consume(batch).Count);
            Assert.AreEqual(1, events); Assert.IsTrue(svc.IsUnlocked("first_shift"));
            Assert.AreEqual(0, svc.SyncWithPlatform());                   // still offline: nothing pushed, nothing lost
            Assert.IsTrue(platform.Initialize().IsOk);
            Assert.AreEqual(1, svc.SyncWithPlatform());
            Assert.AreEqual(0, svc.SyncWithPlatform());
            Assert.AreEqual(1, platform.AcceptedCalls["first_shift"]);
            Assert.AreEqual(1, events);
        }

        [Test]
        public void Platform_Held_Achievement_Is_Adopted_Without_An_Event()
        {
            var platform = OnlinePlatform(); platform.Inner.UnlockAchievement("rank_3");
            var svc = new AchievementService(platform); int events = 0; svc.Unlocked += _ => events++;
            Assert.AreEqual(0, svc.SyncWithPlatform());
            Assert.IsTrue(svc.IsUnlocked("rank_3")); Assert.AreEqual(0, events);
            Assert.AreEqual(0, svc.Consume(new FactBatch().Set(FactId.Rank, 3)).Count);
            Assert.IsFalse(platform.UnlockCalls.ContainsKey("rank_3"));
        }

        [Test]
        public void Constructor_Refuses_No_Platform() => Assert.Throws<ArgumentNullException>(() => new AchievementService(null));

        // ---------- 1000 random shift replays ----------

        /// <summary>Independent oracle: evaluates a definition against a plain dictionary, not against FactBatch or Clause.</summary>
        static bool OracleMet(AchievementDefinition d, Dictionary<FactId, double> v)
        {
            foreach (var c in d.Clauses)
            {
                if (!v.TryGetValue(c.Fact, out double x)) return false;
                if (c.Op == Compare.AtLeast ? !(x >= c.Threshold) : !(x <= c.Threshold)) return false;
            }
            return true;
        }

        static Dictionary<FactId, double> RandomShift(Random rng)
        {
            var v = new Dictionary<FactId, double>();
            for (int i = 0; i < Facts.Count; i++)
            {
                if (rng.NextDouble() < 0.25) continue;                    // fact not reported this time
                var r = Facts.RangeOf((FactId)i);
                double hi = Math.Min(r.Max, r.Min + 40);                  // most values are modest, so thresholds fall at different shifts
                double roll = rng.NextDouble();
                double x = roll < 0.08 ? r.Max : roll < 0.20 ? r.Min : Math.Round(r.Min + rng.NextDouble() * (hi - r.Min));
                v[(FactId)i] = x;
            }
            return v;
        }

        static FactBatch ToBatch(Dictionary<FactId, double> v) { var b = new FactBatch(); foreach (var kv in v) b.Set(kv.Key, kv.Value); return b; }

        [Test]
        public void Exactly_Once_Over_1000_Random_Shift_Replays()
        {
            var rng = new Random(20261217);
            var platform = OnlinePlatform();
            var events = new Dictionary<string, int>();
            AchievementService Make(AchievementProgress p) { var s = new AchievementService(platform, p); s.Unlocked += d => events[d.Id] = events.TryGetValue(d.Id, out int n) ? n + 1 : 1; return s; }
            var svc = Make(null);
            var history = new List<Dictionary<FactId, double>>();
            var expected = new HashSet<string>();
            int unlockedAfterFirst = -1, reloads = 0, replays = 0;

            for (int shift = 0; shift < 1000; shift++)
            {
                var facts = RandomShift(rng); history.Add(facts);
                svc.Consume(ToBatch(facts));
                foreach (var d in AchievementCatalog.All) if (OracleMet(d, facts)) expected.Add(d.Id);
                if (shift == 0) unlockedAfterFirst = svc.UnlockedCount;

                // replay one or several earlier shifts (any order, duplicates allowed)
                int again = rng.Next(4) == 0 ? 0 : rng.Next(1, 4);
                for (int k = 0; k < again; k++) { svc.Consume(ToBatch(history[rng.Next(history.Count)])); replays++; }

                // now and then the game is saved, closed and loaded again
                if (rng.Next(20) == 0)
                {
                    Assert.IsTrue(AchievementProgress.TryParse(svc.Progress.Write(), out var loaded));
                    svc = Make(loaded); reloads++;
                }

                Assert.AreEqual(expected.Count, svc.UnlockedCount, "after shift " + shift);
            }

            CollectionAssert.AreEquivalent(expected, AchievementCatalog.All.Where(d => svc.IsUnlocked(d.Id)).Select(d => d.Id));
            foreach (var id in expected)
            {
                Assert.AreEqual(1, events[id], "event count " + id);
                Assert.AreEqual(1, platform.UnlockCalls[id], "platform calls " + id);
            }
            CollectionAssert.AreEquivalent(expected, events.Keys);
            CollectionAssert.AreEquivalent(expected, platform.UnlockCalls.Keys);
            // the run must be a real test of the mechanism, not a run where nothing happens
            Assert.GreaterOrEqual(expected.Count, 45, "random shifts should reach nearly all achievements");
            Assert.Less(unlockedAfterFirst, 40, "not everything may unlock in the first shift");
            Assert.Greater(reloads, 20); Assert.Greater(replays, 1000);
        }
    }
}
