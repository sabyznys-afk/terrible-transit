using System;
using NUnit.Framework;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>
    /// The small-bus part of the angry limit (E10, DR-0009 follow-up). The pass rates it was tuned for come from the campaign
    /// simulator (Tests/Balance.DotNet --bus all, MODEL output); these tests only pin the rule itself. No Unity types.
    /// </summary>
    public class SmallBusTuningTests
    {
        static readonly float Minibus = BusLoad.Minibus.Factor, Regional = BusLoad.RegionalCoach.Factor;

        [TestCase(1f, 0.06f, 1f)]
        [TestCase(1.12f, 0.06f, 1f)]
        [TestCase(0.38461538f, 0.06f, 0.8f)]
        [TestCase(0.38461538f, 0.034f, 0.8f)]
        [TestCase(0.38461538f, 0.12f, 1f)]
        [TestCase(0.38461538f, 0.216f, 1f)]
        [TestCase(0.38461538f, 0.09f, 0.9f)]
        public void The_Share_Cut_Is_Table_Driven(float load, float tableShare, float expected) =>
            Assert.AreEqual(expected, LevelRules.SmallBusShare(tableShare, load), 1e-4f);

        [Test]
        public void A_Bus_Between_The_Minibus_And_The_City_Bus_Gets_Part_Of_The_Cut()
        {
            float regional = LevelRules.SmallBusShare(0.05f, Regional);
            Assert.Greater(regional, LevelRules.SmallBusShare(0.05f, Minibus));
            Assert.Less(regional, 1f);
            Assert.AreEqual(0f, LevelRules.Smallness(1f), 0f);
            Assert.AreEqual(0f, LevelRules.Smallness(1.1f), 0f);
            Assert.AreEqual(1f, LevelRules.Smallness(Minibus), 1e-4f);
        }

        [Test]
        public void The_Cut_Is_Monotone_In_Load_And_Table_Share()
        {
            for (float load = 0.38f; load < 1.2f; load += 0.02f)
                for (float share = 0.03f; share < 0.3f; share += 0.01f)
                {
                    float f = LevelRules.SmallBusShare(share, load);
                    Assert.That(f, Is.InRange(0.8f, 1f));
                    Assert.GreaterOrEqual(LevelRules.SmallBusShare(share, load + 0.02f), f - 1e-5f, "a bigger bus never gets a bigger cut");
                    Assert.GreaterOrEqual(LevelRules.SmallBusShare(share + 0.01f, load), f - 1e-5f, "an easier level never gets a bigger cut");
                }
        }

        static int Round(float v) => (int)Math.Floor(v + 0.5f);

        [Test]
        public void Minibus_Limit_Is_The_Cut_Share_Or_The_Floor([Range(1, 20)] int level)
        {
            var r = LevelRules.For(level, 4, BusLoad.Minibus);     // crew of four: every crew factor on the share is 1
            float cut = level >= 11 ? 0.8f : level <= 9 ? 1f : LevelRules.SmallBusShare(r.Spec.MaxAngryShare, Minibus);
            Assert.AreEqual(Math.Max(r.WalkOutFloor, Round(r.ExpectedBoarders * r.Spec.MaxAngryShare * cut)), r.MaxAngry, "level " + level);
        }

        [Test]
        public void The_City_Bus_Keeps_The_Plain_Share([Range(1, 20)] int level)
        {
            var r = LevelRules.For(level, 4, BusLoad.City);
            Assert.AreEqual(Math.Max(r.WalkOutFloor, (int)(r.ExpectedBoarders * r.Spec.MaxAngryShare)), r.MaxAngry, "level " + level);
            Assert.AreEqual(1f, LevelRules.BusShare(r.Spec.MaxAngryShare, 1f), 0f);
        }

        [TestCase(1.0769f, 0.034f, 1.0667f)]     // highway coach: 28 / 26 of the way is 2/3 of the party bus's
        [TestCase(1.1154f, 0.034f, 1.1f)]        // party bus: the whole raise
        [TestCase(1.1154f, 0.06f, 1.1f)]
        [TestCase(1.1154f, 0.12f, 1f)]
        [TestCase(1.1154f, 0.216f, 1f)]
        [TestCase(1.3f, 0.034f, 1.1f)]           // never more than the cap
        public void The_Big_Bus_Raise_Is_Table_Driven(float load, float tableShare, float expected) =>
            Assert.AreEqual(expected, LevelRules.BigBusShare(tableShare, load), 2e-3f);

        [Test]
        public void Big_Buses_Never_Get_A_Smaller_Limit_Than_Plain_And_Only_On_Hard_Levels([Range(1, 20)] int level)
        {
            foreach (var bus in new[] { BusLoad.HighwayCoach, BusLoad.PartyBus })
            {
                var r = LevelRules.For(level, 4, bus);
                int plain = Math.Max(r.WalkOutFloor, (int)(r.ExpectedBoarders * r.Spec.MaxAngryShare));
                Assert.GreaterOrEqual(r.MaxAngry, plain, bus.Capacity + " level " + level);
                if (level <= 9) { Assert.AreEqual(1f, LevelRules.BusShare(r.Spec.MaxAngryShare, r.Bus.Factor), 0f, "easy levels are untouched"); Assert.AreEqual(plain, r.MaxAngry, 1, "easy levels are untouched (a whole number can differ by one where the float product sits on an integer; Mono and .NET round it differently)"); }
                Assert.LessOrEqual(r.MaxAngry, plain + (int)Math.Ceiling(plain * 0.11f) + 1, "a raise of at most about a tenth");
            }
        }

        [Test]
        public void The_Minibus_Floor_Follows_Its_Size_Faster_Than_The_Regional_Coach_And_Never_Exceeds_It([ValueSource(typeof(Crews), nameof(Crews.All))] int crew)
        {
            for (int level = 1; level <= 20; level++)
            {
                var mini = LevelRules.For(level, crew, BusLoad.Minibus);
                var reg = LevelRules.For(level, crew, BusLoad.RegionalCoach);
                var city = LevelRules.For(level, crew);
                Assert.LessOrEqual(mini.WalkOutFloor, reg.WalkOutFloor, "level " + level);
                Assert.LessOrEqual(reg.WalkOutFloor, city.WalkOutFloor, "level " + level);
                Assert.LessOrEqual(mini.MaxAngry, reg.MaxAngry, "level " + level);
            }
        }

        static class Crews { public static readonly int[] All = { 2, 3, 4, 5, 6, 7, 8 }; }
    }
}
