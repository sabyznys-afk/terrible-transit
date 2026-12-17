using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Meta;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>Property tests of the free mode contracts (K06). No Unity types: Tests/Levels.DotNet runs this file in CI too.</summary>
    public class FreeContractTests
    {
        const int Seeds = 20000, DrivenSeeds = 1000;
        static readonly ContractTier[] Tiers = { ContractTier.Tier1, ContractTier.Tier2, ContractTier.Endgame };

        // spread over the whole range, the two ends included
        static ulong Seed(int i) => i == 0 ? 0UL : i == 1 ? ulong.MaxValue : FreeContracts.SeedFor(77UL, (ulong)i);

        static void Check(bool ok, string what, FreeContract c) { if (!ok) Assert.Fail(what + " | seed " + c.Seed + " | " + FreeContracts.Describe(c)); }

        [Test]
        public void Every_Contract_Is_Valid([ValueSource(nameof(Tiers))] ContractTier tier)
        {
            for (int i = 0; i < Seeds; i++)
            {
                var c = FreeContracts.Generate(Seed(i), tier, 2 + i % 7);
                var r = c.Rules; var s = r.Spec;
                Check(c.Tier == tier && s.Number == 0 && r.Crew == 2 + i % 7, "identity", c);
                Check(r.Legs.Count >= 1 && r.Legs.Count <= 4, "legs", c);
                for (int k = 0; k < r.Legs.Count; k++)
                {
                    Check(LevelRoutes.All.Any(x => x.Folder == r.Legs[k].Folder), "a shipped route", c);
                    Check(k == 0 || r.Legs[k].Folder != r.Legs[k - 1].Folder, "not the same road twice in a row", c);
                }
                Check(r.MinWaiting >= 1 && r.MaxWaiting >= r.MinWaiting && r.MaxWaiting <= 10, "crowd", c);
                Check(s.Sky >= LevelSky.Sunny && s.Sky <= LevelSky.Night, "weather", c);
                Check(s.HazardIntensity >= 0f && s.HazardIntensity <= 1f, "hazard", c);
                Check(r.MaxAngry >= r.Legs.Count * LevelRules.CrowdWalkOutsPerLeg && r.MaxAngry < r.ExpectedBoarders, "angry limit", c);
                Check(r.MaxMissedStops >= 0 && r.MaxMissedStops <= 3, "missed limit", c);
                Check(r.TimeLimitSec >= c.NeededSec * 1.09f && r.TimeLimitSec <= r.CleanRunSec * 2.5f, "time limit neither short nor idle", c);
                Check(r.BreakdownGraceSec > FreeContracts.BreakdownDelaySec, "grace longer than a repair by Clunky Auto", c);
                Check(c.Breakdowns.Count == r.Breakdowns && r.Breakdowns <= 7, "breakdown count", c);
                float before = -1f;
                foreach (var p in c.Breakdowns)
                {
                    Check(p.Leg >= 0 && p.Leg < r.Legs.Count && p.At01 >= 0f && p.At01 <= 1f && p.Leg + p.At01 > before, "breakdowns on the road, in order", c);
                    before = p.Leg + p.At01;
                }
                Check(c.Reward > 0 && c.Reward % 10 == 0 && c.Reward <= 4000, "reward", c);
                Check(c.Goals.Count >= 1 && c.Goals.Select(g => g.Kind).Distinct().Count() == c.Goals.Count, "goals", c);
                foreach (var g in c.Goals)
                {
                    Check(g.Bonus > 0 && g.Bonus < c.Reward, "bonus", c);
                    if (g.Kind == ContractGoalKind.NoMissedStops) Check(r.MaxMissedStops > 0, "goal stricter than the limit", c);
                    if (g.Kind == ContractGoalKind.AngryAtMost) Check(g.Target >= r.Legs.Count * LevelRules.CrowdWalkOutsPerLeg && g.Target < r.MaxAngry, "angry goal", c);
                    if (g.Kind == ContractGoalKind.FinishWithin) Check(g.Target >= c.NeededSec && g.Target < r.TimeLimitSec, "time goal", c);
                }
            }
        }

        // A crew driven metre by metre through the real judge, with its own kinematics rather than the generator's estimate:
        // every stop full, every breakdown left to Clunky Auto, one more stall per leg, walk-outs as measured in DR-0009 (up to 7 a leg).
        sealed class Driver
        {
            public float ExtraSecPerStop, RepairSec = 10f;        // DemoShift.AutoRepairSec
            const float Dt = 0.5f, V = LevelRules.CruiseMps, Up = LevelRules.AccelMps2, Down = LevelRules.BrakeMps2;
            FreeContract _c; LevelRun _run; int _angry; float _progress;

            public LevelRun Drive(FreeContract c)
            {
                _c = c; _run = new LevelRun(c.Rules);
                for (int leg = 0; leg < c.Rules.Legs.Count && _run.Status == LevelStatus.Running; leg++)
                {
                    var road = c.Rules.Legs[leg];
                    var faults = c.Breakdowns.Where(p => p.Leg == leg).Select(p => p.At01 * road.LengthM).ToList();
                    float at = 0f; int fault = 0; _angry = 0; _progress = 0f;
                    Wait(c.Rules.Spec.HazardIntensity * 45f, false);      // road events
                    Wait(RepairSec, true);                                // a stall nobody planned
                    for (int stop = 0; stop < road.Stops; stop++)
                    {
                        float target = (stop + 1) * road.LengthM / road.Stops;
                        while (fault < faults.Count && faults[fault] <= target)
                        {
                            RunTo(ref at, Math.Max(at, faults[fault++]), road.LengthM);
                            Wait(RepairSec, true);
                        }
                        RunTo(ref at, target, road.LengthM);
                        float boarding = stop < road.Stops - 1 ? c.Rules.MaxWaiting * LevelRules.BoardSecPerPassenger : 0f;
                        Wait(2f * LevelRules.DoorMoveSec + boarding + ExtraSecPerStop, false);
                        _angry = Math.Min(7, stop);
                    }
                    Step(0f, false, true);
                }
                return _run;
            }

            // from standstill to standstill
            void RunTo(ref float at, float target, float length)
            {
                float v = 0f;
                while (target - at > 0.01f && _run.Status == LevelStatus.Running)
                {
                    float left = target - at;
                    v = Math.Min(Math.Min(V, v + Up * Dt), Math.Max(1f, (float)Math.Sqrt(2f * Down * left)));
                    float move = Math.Min(left, v * Dt);
                    at += move; _progress = at / length;
                    Step(move / v, false, false);
                }
            }

            void Wait(float seconds, bool broken)
            {
                for (float left = seconds; left > 0f; left -= Dt) Step(Math.Min(Dt, left), broken, false);
            }

            void Step(float dt, bool broken, bool done)
            {
                var i = LevelInput.Healthy(dt);
                i.BrokenDown = broken; i.LegAngryLeavers = _angry; i.LegProgress01 = _progress; i.LegCompleted = done;
                _run.Step(i);
            }
        }

        [Test]
        public void Every_Contract_Can_Be_Completed_With_All_Its_Goals([ValueSource(nameof(Tiers))] ContractTier tier)
        {
            var driver = new Driver();
            for (int i = 0; i < DrivenSeeds; i++)
                for (int crew = LevelRules.MinCrew; crew <= LevelRules.MaxCrew; crew++)
                {
                    var c = FreeContracts.Generate(Seed(i), tier, crew);
                    var run = driver.Drive(c);
                    if (run.Status != LevelStatus.Passed) Check(false, "not completed: " + run.Reason + " after " + run.ElapsedSec + " s", c);
                    foreach (var goal in c.Goals) if (!goal.Met(run)) Check(false, "goal not met: " + goal.Kind + " at " + run.ElapsedSec + " s, angry " + run.Angry, c);
                    Check(c.Pay(run) == c.Reward + c.Goals.Sum(g => g.Bonus), "full pay", c);
                }
        }

        [Test]
        public void The_Limits_Still_Bite([ValueSource(nameof(Tiers))] ContractTier tier)
        {
            for (int i = 0; i < 100; i++)
            {
                var c = FreeContracts.Generate(Seed(i), tier, 4);
                var slow = new Driver { ExtraSecPerStop = 60f }.Drive(c);
                Check(slow.Reason == LevelFailReason.TimeUp, "a minute lost at every stop runs out of time", c);
                int kept = c.Pay(slow);
                Check(kept >= 0 && kept < c.Reward, "a fail keeps only a part", c);
                Check(new Driver { RepairSec = 300f }.Drive(c).Reason == LevelFailReason.BrokenDownTooLong, "a bus left broken", c);
            }
        }

        [Test]
        public void The_Same_Seed_Gives_The_Same_Contract_And_Other_Seeds_Differ([ValueSource(nameof(Tiers))] ContractTier tier)
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < 2000; i++)
            {
                var a = FreeContracts.Describe(FreeContracts.Generate(Seed(i), tier, 4));
                Assert.AreEqual(a, FreeContracts.Describe(FreeContracts.Generate(Seed(i), tier, 4)));
                Assert.IsTrue(seen.Add(a), a);
            }
        }

        [Test]
        public void The_Variety_Covers_Every_Route_Sky_Goal_And_Breakdown([ValueSource(nameof(Tiers))] ContractTier tier)
        {
            var routes = new HashSet<string>(); var skies = new HashSet<LevelSky>(); var goals = new HashSet<ContractGoalKind>(); var faults = new HashSet<BreakdownKind>();
            for (int i = 0; i < 2000; i++)
            {
                var c = FreeContracts.Generate(Seed(i), tier, 4);
                foreach (var leg in c.Rules.Legs) routes.Add(leg.Folder);
                foreach (var g in c.Goals) goals.Add(g.Kind);
                foreach (var p in c.Breakdowns) faults.Add(p.Kind);
                skies.Add(c.Rules.Spec.Sky);
            }
            Assert.AreEqual(LevelRoutes.All.Count, routes.Count); Assert.AreEqual(6, skies.Count); Assert.AreEqual(3, goals.Count); Assert.AreEqual(3, faults.Count);
        }

        [Test]
        public void A_Contract_Is_The_Same_Job_For_Every_Crew()
        {
            for (int i = 0; i < 500; i++)
            {
                var two = FreeContracts.Generate(Seed(i), ContractTier.Tier2, 2);
                var eight = FreeContracts.Generate(Seed(i), ContractTier.Tier2, 8);
                CollectionAssert.AreEqual(two.Rules.Legs.Select(l => l.Folder).ToArray(), eight.Rules.Legs.Select(l => l.Folder).ToArray());
                Assert.AreEqual(two.Rules.Spec.Sky, eight.Rules.Spec.Sky);
                Assert.AreEqual(two.Reward, eight.Reward);
                Assert.Less(two.Rules.ExpectedBoarders, eight.Rules.ExpectedBoarders);
            }
        }

        [Test]
        public void The_Board_Offers_Only_Open_Tiers_And_Never_Runs_Out()
        {
            var seen = new HashSet<ContractTier>();
            foreach (ulong first in new[] { 0UL, 1000000UL, ulong.MaxValue - 1UL })
                foreach (int rank in new[] { 1, 4, 8, 10 })
                {
                    var board = FreeContracts.Offers(5UL, first, 30, 3, rank, 4);
                    Assert.AreEqual(30, board.Count);
                    foreach (var c in board) { Assert.IsTrue(ContractTiers.IsOpen(c.Tier, 3, rank)); seen.Add(c.Tier); }
                    Assert.AreEqual(30, board.Select(c => c.Seed).Distinct().Count());
                }
            Assert.AreEqual(3, seen.Count);
            Assert.AreEqual(ContractTier.Tier1, FreeContracts.Offers(5UL, 0UL, 1, 0, 0, 4)[0].Tier);
            Assert.Throws<ArgumentOutOfRangeException>(() => FreeContracts.Generate(1UL, (ContractTier)3, 4));
        }

        [Test]
        public void A_Contract_Is_Not_Booked_As_A_Level()
        {
            var c = FreeContracts.Generate(9UL, ContractTier.Tier1, 4);
            var run = new Driver().Drive(c);
            var progress = new LevelProgress();
            Assert.AreEqual(0, progress.Record(run, 1f).Cash);
            Assert.AreEqual(0, progress.HighestPassed);
            Assert.AreEqual(0, c.Pay(new LevelRun(c.Rules)), "a running shift");
            Assert.AreEqual(0, c.Pay(new LevelRun(LevelRules.For(1, 4))), "another shift's run");
        }
    }
}
