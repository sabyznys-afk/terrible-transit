using NUnit.Framework;

namespace TerribleTransit.Levels.Tests
{
    /// <summary>The campaign as days: day N is level N, derived from the saved progress (no new save field).</summary>
    public class DayPlanTests
    {
        [Test] public void A_Fresh_Campaign_Is_Day_1_And_Has_Nothing_To_Continue()
        {
            var p = new LevelProgress();
            Assert.AreEqual(1, DayPlan.DayOf(p, LevelTable.Count));
            Assert.IsFalse(DayPlan.HasCampaign(p));
            Assert.IsFalse(DayPlan.Finished(p, LevelTable.Count));
        }

        [Test] public void Day_Is_The_Levels_Passed_In_A_Row_Plus_One()
        {
            Assert.AreEqual(4, DayPlan.DayOf(new LevelProgress { HighestPassed = 3 }, LevelTable.Count));
            Assert.AreEqual(20, DayPlan.DayOf(new LevelProgress { HighestPassed = 19 }, LevelTable.Count));
        }

        [Test] public void The_Last_Day_Stays_When_Every_Level_Is_Passed()
        {
            var p = new LevelProgress { HighestPassed = LevelTable.Count };
            Assert.AreEqual(LevelTable.Count, DayPlan.DayOf(p, LevelTable.Count));
            Assert.IsTrue(DayPlan.Finished(p, LevelTable.Count));
            Assert.AreEqual(LevelTable.Count, DayPlan.DayOf(p), "the overload uses the level table");
        }

        [Test] public void A_Smaller_Level_Count_Clamps_The_Day_As_In_The_Demo()
        {
            Assert.AreEqual(5, DayPlan.DayOf(new LevelProgress { HighestPassed = 5 }, 5));
            Assert.AreEqual(5, DayPlan.DayOf(new LevelProgress { HighestPassed = 12 }, 5));
            Assert.AreEqual(1, DayPlan.DayOf(null, 5));
            Assert.AreEqual(1, DayPlan.DayOf(new LevelProgress(), 0));
        }

        [Test] public void A_Level_Passed_Out_Of_Order_Is_A_Campaign_But_Does_Not_Move_The_Day()
        {
            var p = new LevelProgress();
            p.Best[14] = new LevelBest { Passed = true, TimeSec = 100, Stars = 3 };
            Assert.IsTrue(DayPlan.HasCampaign(p));
            Assert.AreEqual(1, DayPlan.DayOf(p, LevelTable.Count));
        }

        [Test] public void An_Attempt_Alone_Is_A_Campaign_At_Day_1()
        {
            var p = new LevelProgress();
            p.Attempts[6] = 1;
            Assert.IsTrue(DayPlan.HasCampaign(p));
            Assert.AreEqual(1, DayPlan.DayOf(p, LevelTable.Count));
        }

        [Test] public void Null_Progress_Is_Not_A_Campaign()
        {
            Assert.IsFalse(DayPlan.HasCampaign(null));
            Assert.IsFalse(DayPlan.Finished(null, LevelTable.Count));
        }

        [Test] public void The_Day_Survives_The_Save_Format()
        {
            var p = new LevelProgress { HighestPassed = 7, Cash = 120 };
            Assert.IsTrue(LevelProgress.TryParse(p.Write(), out var back));
            Assert.AreEqual(8, DayPlan.DayOf(back, LevelTable.Count));
            Assert.IsTrue(DayPlan.HasCampaign(back));
        }

        [Test] public void A_New_Game_Is_All_Zeros_And_Keeps_The_Open_Rule()
        {
            var old = new LevelProgress { HighestPassed = 9, Cash = 400, AllOpen = true };
            old.Attempts[3] = 5; old.Best[3] = new LevelBest { Passed = true, TimeSec = 80, Stars = 4 };
            var fresh = DayPlan.Fresh(old);
            Assert.AreEqual(0, fresh.HighestPassed); Assert.AreEqual(0, fresh.Cash);
            Assert.IsTrue(fresh.AllOpen);
            Assert.IsFalse(DayPlan.HasCampaign(fresh));
            Assert.AreEqual(1, DayPlan.DayOf(fresh, LevelTable.Count));
            Assert.AreEqual(new LevelProgress().Write(), fresh.Write());
            Assert.AreEqual(new LevelProgress().WriteBest(), fresh.WriteBest());
            Assert.IsFalse(DayPlan.Fresh(null).AllOpen);
            Assert.AreEqual(9, old.HighestPassed, "the old object is not changed");
        }

        [Test] public void After_A_Pass_The_Next_Day_Follows()
        {
            var p = new LevelProgress { AllOpen = true };
            var run = new LevelRun(LevelRules.For(1, 1));
            run.Step(LevelInput.Healthy(100f));
            for (int leg = 0; leg < run.Rules.Legs.Count; leg++) { var done = LevelInput.Healthy(0f); done.LegCompleted = true; run.Step(done); }
            Assert.AreEqual(LevelStatus.Passed, run.Status);
            p.Record(run, 0.8f, 4);
            Assert.AreEqual(2, DayPlan.DayOf(p, LevelTable.Count));
        }
    }
}
