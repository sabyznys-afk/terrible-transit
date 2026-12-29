using NUnit.Framework;

namespace TerribleTransit.Levels.Tests
{
    /// <summary>The morning's timetable: a time of day by which the bus should be at each stop.</summary>
    public class TimetableTests
    {
        static float[] Even(LegFacts leg)
        {
            var at = new float[leg.Stops];
            for (int k = 0; k < at.Length; k++) at[k] = leg.LengthM * (k + 0.5f) / leg.Stops;
            return at;
        }

        [Test] public void Every_Stop_Is_Due_Later_Than_The_One_Before_By_At_Least_The_Drive()
        {
            var at = new[] { 50f, 170f, 700f, 760f };
            var due = Timetable.Build(at, 3f, 1f);
            Assert.AreEqual(4, due.Length);
            Assert.Greater(due[0], at[0] / LevelRules.CruiseMps, "braking for the first stop takes time too");
            for (int k = 1; k < due.Length; k++) Assert.Greater(due[k] - due[k - 1], (at[k] - at[k - 1]) / LevelRules.CruiseMps, "stop " + k);
        }

        [Test] public void More_Slack_And_More_People_Give_More_Time()
        {
            var at = new[] { 100f, 400f, 900f };
            var tight = Timetable.Build(at, 3f, 1f);
            Assert.AreEqual(tight[2] * 1.5f, Timetable.Build(at, 3f, 1.5f)[2], 0.01f);
            Assert.Greater(Timetable.Build(at, 6f, 1f)[2], tight[2]);
            Assert.AreEqual(tight[0], Timetable.Build(at, 6f, 1f)[0], 0.001f, "nobody has boarded before the first stop");
        }

        [Test] public void A_Level_On_Time_At_Every_Stop_Is_Inside_Its_Time_Limit()
        {
            for (int level = 1; level <= LevelTable.Count; level++)
                for (int crew = LevelRules.MinCrew; crew <= LevelRules.MaxCrew; crew++)
                {
                    var rules = LevelRules.For(level, crew);
                    float start = 0f;
                    for (int leg = 0; leg < rules.Legs.Count; leg++)
                    {
                        var due = Timetable.ForLeg(rules, leg, Even(rules.Legs[leg]), start);
                        Assert.Greater(due[0], start, "level " + level + " leg " + leg);
                        start = due[due.Length - 1];
                    }
                    Assert.LessOrEqual(start, rules.TimeLimitSec, "level " + level + " crew " + crew);
                    Assert.Greater(start, rules.TimeLimitSec * 0.75f, "level " + level + ": the timetable is not far tighter than the clock");
                }
        }

        [Test] public void The_Clock_Reads_As_A_Time_Of_Day()
        {
            Assert.AreEqual("06:00", Timetable.Clock(Timetable.MorningStartSec, 0f));
            Assert.AreEqual("06:04", Timetable.Clock(Timetable.MorningStartSec, 299.9f), "a minute shows when it has begun, not before");
            Assert.AreEqual("07:10", Timetable.Clock(Timetable.MorningStartSec, 4200f));
            Assert.AreEqual("00:01", Timetable.Clock(23 * 3600 + 59 * 60, 120f), "past midnight");
        }

        [Test] public void Each_Leg_Starts_Where_Its_Share_Of_The_Clock_Does()
        {
            var rules = LevelRules.For(6, 4);
            Assert.AreEqual(2, rules.Legs.Count);
            Assert.AreEqual(0f, Timetable.LegStartSec(rules, 0));
            float second = Timetable.LegStartSec(rules, 1);
            Assert.Greater(second, 0f); Assert.Less(second, rules.TimeLimitSec);
            float first = LevelRules.CleanLegSec(rules.Legs[0], 0f), other = LevelRules.CleanLegSec(rules.Legs[1], 0f);
            Assert.AreEqual(first / (first + other), second / rules.TimeLimitSec, 0.05f, "in proportion to how long the legs take");
        }

        [Test] public void The_Time_Of_Day_Follows_The_Sky()
        {
            Assert.AreEqual(Timetable.MorningStartSec, Timetable.StartSecFor(LevelSky.Sunny));
            Assert.AreEqual("22:00", Timetable.Clock(Timetable.StartSecFor(LevelSky.Night), 0f), "a night level does not start at six");
            Assert.AreEqual("17:00", Timetable.Clock(Timetable.StartSecFor(LevelSky.GoldenHour), 0f));
        }

        [Test] public void A_Stop_Counts_Once_And_A_Missed_One_Is_Never_In_Time()
        {
            var due = new[] { 30f, 60f, 90f, 120f };
            var done = new bool[4]; int missed = 0;
            var p = new Punctuality();
            p.StartLeg(4);
            done[0] = true; p.Observe(i => done[i], missed, 10f, due);
            p.Observe(i => done[i], missed, 11f, due);
            Assert.AreEqual(1, p.Timed, "once"); Assert.AreEqual(1, p.InTime);
            done[1] = true; p.Observe(i => done[i], missed, 60f + Timetable.GraceSec + 1f, due);
            Assert.AreEqual(2, p.Timed); Assert.AreEqual(1, p.InTime, "late");
            done[2] = true; missed = 1; p.Observe(i => done[i], missed, 70f, due);
            Assert.AreEqual(3, p.Timed); Assert.AreEqual(1, p.InTime, "driven past, however early");
            p.StartLeg(2);
            done[0] = true; p.Observe(i => i == 0, 0, 5f, new[] { 30f, 60f });
            Assert.AreEqual(4, p.Timed, "the next leg adds to the same shift"); Assert.AreEqual(2, p.InTime);
        }

        [Test] public void Stops_Already_Done_When_The_Leg_Is_Picked_Up_Are_Not_Counted()
        {
            var p = new Punctuality();
            p.StartLeg(3, i => i == 0, 1);        // a resumed shift: one stop behind it, and it was missed
            p.Observe(i => i <= 1, 1, 10f, new[] { 30f, 60f, 90f });
            Assert.AreEqual(1, p.Timed); Assert.AreEqual(1, p.InTime);
        }

        [Test] public void Late_Is_Only_Past_The_Grace()
        {
            Assert.IsTrue(Timetable.OnTime(100f, 100f + Timetable.GraceSec));
            Assert.IsFalse(Timetable.OnTime(100f, 100.5f + Timetable.GraceSec));
            Assert.IsTrue(Timetable.OnTime(100f, 20f), "early is on time");
        }
    }
}
