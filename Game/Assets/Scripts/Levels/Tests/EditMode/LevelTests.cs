using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Levels.EditModeTests
{
    public class LevelTests
    {
        static readonly int[] Crews = { 2, 3, 4, 5, 6, 7, 8 };
        static readonly BusType[] Buses = { BusType.Minibus, BusType.CityBus, BusType.RegionalCoach, BusType.HighwayCoach, BusType.PartyBus };

        [Test]
        public void There_Are_Twenty_Levels_In_Order()
        {
            Assert.AreEqual(20, LevelTable.All.Count);
            for (int n = 1; n <= 20; n++) Assert.AreEqual(n, LevelTable.Get(n).Number);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => LevelTable.Get(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => LevelTable.Get(21));
        }

        [Test]
        public void Route_Facts_Match_The_Baked_Routes()
        {
            string root = Path.Combine(Application.dataPath, "Routes");
            foreach (var leg in LevelRoutes.All)
            {
                var r = RouteIndex.Load(root, leg.Folder); Assert.IsTrue(r.IsOk, r.Detail);
                float length = 0f; int stops = 0;
                for (int c = 0; c < r.Value.ChunkCount; c++) { length += r.Value.GetChunk(c).Value.LengthMeters; stops += r.Value.StopPositions(c).Count; }
                Assert.AreEqual(leg.LengthM, length, leg.LengthM * 0.01f, leg.Folder);
                Assert.AreEqual(leg.Stops, stops, leg.Folder);
            }
        }

        [Test]
        public void Estimate_Assumptions_Fit_The_Game()
        {
            Assert.AreEqual(DoorLogic.MoveSeconds, LevelRules.DoorMoveSec);
            Assert.AreEqual(BoardingFlow.DoorSecPerPassenger / StationRules.ClunkyAutoEfficiency, LevelRules.BoardSecPerPassenger, 0.01f);
            foreach (var type in Buses)
            {
                var p = HandlingProfiles.For(type);
                Assert.LessOrEqual(LevelRules.CruiseMps, p.MaxSpeedMps, p.Id);
                Assert.LessOrEqual(LevelRules.AccelMps2, p.MaxAccelMps2, p.Id);
                Assert.LessOrEqual(LevelRules.BrakeMps2, p.MaxBrakeMps2, p.Id);
            }
        }

        [Test]
        public void Levers_Never_Get_Easier_With_The_Level([ValueSource(nameof(Crews))] int crew)
        {
            for (int n = 2; n <= LevelTable.Count; n++)
            {
                LevelRules a = LevelRules.For(n - 1, crew), b = LevelRules.For(n, crew);
                string at = "level " + n;
                Assert.GreaterOrEqual(b.Spec.Legs.Count, a.Spec.Legs.Count, at);
                Assert.GreaterOrEqual(b.Spec.Legs.Sum(l => l.LengthM), a.Spec.Legs.Sum(l => l.LengthM), at);
                Assert.GreaterOrEqual(b.MinWaiting, a.MinWaiting, at);
                Assert.GreaterOrEqual(b.MaxWaiting, a.MaxWaiting, at);
                Assert.LessOrEqual(b.Spec.MaxAngryShare, a.Spec.MaxAngryShare, at);
                Assert.LessOrEqual(b.MaxMissedStops, a.MaxMissedStops, at);
                Assert.LessOrEqual(b.Spec.TimeSlack, a.Spec.TimeSlack, at);
                Assert.GreaterOrEqual(b.Breakdowns, a.Breakdowns, at);
                Assert.LessOrEqual(b.BreakdownGraceSec, a.BreakdownGraceSec, at);
                Assert.GreaterOrEqual(b.Spec.HazardIntensity, a.Spec.HazardIntensity, at);
                Assert.GreaterOrEqual((int)b.Spec.Sky, (int)a.Spec.Sky, at);
                Assert.GreaterOrEqual(b.Spec.Reward, a.Spec.Reward, at);
            }
        }

        [Test]
        public void Every_Level_Is_Passable_In_Principle([ValueSource(nameof(Crews))] int crew)
        {
            float slowest = Buses.Min(t => HandlingProfiles.For(t).MaxSpeedMps);
            foreach (var spec in LevelTable.All)
            {
                var r = LevelRules.For(spec.Number, crew);
                float flatOut = spec.Legs.Sum(l => l.LengthM) / slowest;
                Assert.Greater(r.TimeLimitSec, flatOut, "level " + spec.Number + ": the slowest bus, without stopping");
                Assert.GreaterOrEqual(r.TimeLimitSec, r.CleanRunSec * 1.03f, "level " + spec.Number + ": a clean run with all stops");
                Assert.GreaterOrEqual(r.MaxAngry, r.Legs.Count * LevelRules.CrowdWalkOutsPerLeg, "level " + spec.Number + ": riders who leave a full bus whatever the crew does");
                Assert.Greater(r.BreakdownGraceSec, 10f, "a repair takes a moment");

                var run = new LevelRun(r);
                for (int leg = 0; leg < r.Legs.Count; leg++)
                {
                    var input = LevelInput.Healthy(r.CleanRunSec / r.Legs.Count); input.LegCompleted = true;
                    run.Step(input);
                }
                Assert.AreEqual(LevelStatus.Passed, run.Status, "level " + spec.Number);
            }
        }

        [Test]
        public void Small_Crews_Get_Fewer_Passengers_And_More_Time()
        {
            foreach (var spec in LevelTable.All)
            {
                LevelRules two = LevelRules.For(spec.Number, 2), eight = LevelRules.For(spec.Number, 8);
                Assert.Less(two.ExpectedBoarders, eight.ExpectedBoarders);
                Assert.LessOrEqual(two.Breakdowns, eight.Breakdowns);
                Assert.GreaterOrEqual(two.BreakdownGraceSec, eight.BreakdownGraceSec);
                Assert.Greater(two.TimeLimitSec / two.CleanRunSec, eight.TimeLimitSec / eight.CleanRunSec);
            }
            Assert.AreEqual(2, LevelRules.For(1, 0).Crew); Assert.AreEqual(8, LevelRules.For(1, 99).Crew);
        }

        static LevelRun Run(int level = 9) => new LevelRun(LevelRules.For(level, 4));

        [Test]
        public void Each_Limit_Fails_With_Its_Own_Reason_Only_When_Exceeded()
        {
            var run = Run(); var i = LevelInput.Healthy(1f);
            i.LegAngryLeavers = run.Rules.MaxAngry; Assert.AreEqual(LevelStatus.Running, run.Step(i));
            i.LegAngryLeavers++; Assert.AreEqual(LevelStatus.Failed, run.Step(i)); Assert.AreEqual(LevelFailReason.TooManyAngry, run.Reason);

            run = Run(); i = LevelInput.Healthy(1f); i.LegMissedStops = run.Rules.MaxMissedStops + 1; run.Step(i);
            Assert.AreEqual(LevelFailReason.TooManyMissedStops, run.Reason);

            run = Run(); i = LevelInput.Healthy(1f); i.BusHealth01 = 0f; run.Step(i);
            Assert.AreEqual(LevelFailReason.BusDestroyed, run.Reason);

            run = Run(); i = LevelInput.Healthy(run.Rules.TimeLimitSec);
            Assert.AreEqual(LevelStatus.Running, run.Step(i)); Assert.AreEqual(0f, run.RemainingSec);
            run.Step(LevelInput.Healthy(1f)); Assert.AreEqual(LevelFailReason.TimeUp, run.Reason);
        }

        [Test]
        public void A_Repaired_Breakdown_Restarts_The_Grace_Period()
        {
            var run = Run(); var broken = LevelInput.Healthy(run.Rules.BreakdownGraceSec); broken.BrokenDown = true;
            run.Step(broken); run.Step(LevelInput.Healthy(1f)); run.Step(broken);
            Assert.AreEqual(LevelStatus.Running, run.Status);
            broken.Dt = 1f; run.Step(broken);
            Assert.AreEqual(LevelFailReason.BrokenDownTooLong, run.Reason);
        }

        [Test]
        public void Counts_Add_Up_Over_The_Legs_And_A_Finished_Run_Stays_Finished()
        {
            var run = Run(); Assert.AreEqual(2, run.Rules.Legs.Count);
            var i = LevelInput.Healthy(1f); i.LegAngryLeavers = run.Rules.MaxAngry; i.LegCompleted = true;
            Assert.AreEqual(LevelStatus.Running, run.Step(i)); Assert.AreEqual(1, run.Leg); Assert.AreEqual(0.5f, run.Progress01);
            i.LegAngryLeavers = 1; run.Step(i);
            Assert.AreEqual(LevelStatus.Failed, run.Status, "the last leg does not pass over a broken limit");
            run.Step(LevelInput.Healthy(100f)); Assert.AreEqual(2f, run.ElapsedSec);
        }

        [Test]
        public void The_Same_Inputs_Give_The_Same_Result()
        {
            var rules = LevelRules.For(20, 5);
            var a = rules.PlanBreakdowns(42); var b = LevelRules.For(20, 5).PlanBreakdowns(42);
            Assert.AreEqual(rules.Breakdowns, a.Count);
            CollectionAssert.AreEqual(a, b);
            CollectionAssert.AreNotEqual(a, rules.PlanBreakdowns(43));
            float last = -1f;
            foreach (var p in a) { Assert.That(p.Leg, Is.InRange(0, rules.Legs.Count - 1)); Assert.That(p.At01, Is.InRange(0f, 1f)); Assert.Greater(p.Leg + p.At01, last); last = p.Leg + p.At01; }
            LevelRun x = new LevelRun(rules), y = new LevelRun(rules);
            for (int s = 0; s < 100000; s++)
            {
                var i = LevelInput.Healthy(1f / 60f); i.LegAngryLeavers = s / 5000;
                Assert.AreEqual(x.Step(i), y.Step(i));
            }
            Assert.AreEqual(x.ElapsedSec, y.ElapsedSec); Assert.AreEqual(x.Reason, y.Reason);
        }

        static LevelRun Finished(int level, bool pass, float progress = 0.5f)
        {
            var run = new LevelRun(LevelRules.For(level, 4));
            if (pass) for (int k = 0; k < run.Rules.Legs.Count; k++) { var i = LevelInput.Healthy(1f); i.LegCompleted = true; run.Step(i); }
            else { var i = LevelInput.Healthy(1f); i.LegProgress01 = progress; run.Step(i); run.Abandon(); }
            return run;
        }

        [Test]
        public void Failing_Repeats_The_Level_And_Keeps_Part_Of_The_Money()
        {
            var p = new LevelProgress();
            var pay = p.Record(Finished(1, false), 1f);
            Assert.AreEqual(35, pay.Cash); Assert.AreEqual(1, p.HighestUnlocked); Assert.AreEqual(1, p.Attempts[0]);
            pay = p.Record(Finished(1, true), 0.8f);
            Assert.AreEqual(200, pay.Cash); Assert.IsTrue(pay.Unlocked); Assert.AreEqual(2, p.HighestUnlocked);
            Assert.AreEqual(100, p.Record(Finished(1, true), 0.8f).Cash, "a replay pays half");
            Assert.AreEqual(0, p.Record(Finished(3, true), 1f).Cash, "locked level");
            Assert.AreEqual(335, p.Cash);
        }

        [Test]
        public void Free_Mode_Opens_After_Level_Twenty()
        {
            var p = new LevelProgress();
            for (int n = 1; n <= 20; n++)
            {
                Assert.IsFalse(p.FreeModeUnlocked);
                Assert.AreEqual(n == 20, p.Record(Finished(n, true), 1f).FreeModeJustUnlocked);
            }
            Assert.IsTrue(p.FreeModeUnlocked); Assert.AreEqual(20, p.HighestUnlocked);
        }

        [Test]
        public void The_Save_Round_Trips_And_Damage_Is_Refused()
        {
            var p = new LevelProgress(); p.Record(Finished(1, true), 1f); p.Record(Finished(2, false), 0f);
            Assert.IsTrue(LevelProgress.TryParse(p.Write(), out var q));
            Assert.AreEqual(p.Write(), q.Write()); Assert.AreEqual(2, q.HighestUnlocked);
            foreach (var bad in new[] { null, "", "2|0|0|0", "1|21|0|" + string.Join(",", new int[20]), "1|0|-5|" + string.Join(",", new int[20]), "1|0|0|1,2" })
            {
                Assert.IsFalse(LevelProgress.TryParse(bad, out var fresh), bad);
                Assert.AreEqual(0, fresh.HighestPassed);
            }
        }
    }
}
