using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>
    /// Levels and contracts for buses that hold fewer (or more) people than the city bus they were tuned for. No Unity types:
    /// Tests/Levels.DotNet runs this file in CI too. The pass rates themselves come from the campaign simulator (Tests/Balance.DotNet --bus all).
    /// </summary>
    public class BusCapacityTests
    {
        static readonly int[] Crews = { 2, 3, 4, 5, 6, 7, 8 };
        static readonly (string Name, string Layout, BusLoad Load)[] Others =
        {
            ("minibus", "minibus", BusLoad.Minibus), ("regional", "regional_coach", BusLoad.RegionalCoach),
            ("highway", "highway_coach", BusLoad.HighwayCoach), ("party", "party_bus", BusLoad.PartyBus),
        };
        static string LayoutDir([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", "Layout"));

        // entries of one array of the layout file ("seats": [ {...}, {...} ], "standing": [ ... ]), counted by their opening braces
        static int Entries(string json, string array)
        {
            var m = Regex.Match(json, "\"" + array + "\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            Assert.IsTrue(m.Success, array);
            return Regex.Matches(m.Groups[1].Value, "\\{").Count;
        }

        [Test]
        public void The_Bus_Numbers_Are_Those_Of_The_Layout_Files()
        {
            var all = new[] { ("city_bus", BusLoad.City) }.Concat(Others.Select(o => (o.Layout, o.Load)));
            foreach (var (file, load) in all)
            {
                string json = File.ReadAllText(Path.Combine(LayoutDir(), file + "_layout.json"));
                int seats = Entries(json, "seats"), standing = Entries(json, "standing");
                Assert.AreEqual(seats, load.Seats, file + " seats");
                Assert.AreEqual(seats + standing, load.Capacity, file + " capacity");
                Assert.AreEqual(Math.Min(4, seats / 4), load.PrioritySeats, file + " priority seats");
            }
            Assert.AreEqual(24, BusLoad.City.Seats); Assert.AreEqual(26, BusLoad.City.Capacity); Assert.AreEqual(4, BusLoad.City.PrioritySeats);
            Assert.IsTrue(BusLoad.City.IsReference);
            foreach (BusType type in Enum.GetValues(typeof(BusType))) Assert.Greater(BusLoad.For(type).Capacity, BusLoad.For(type).Seats - 1, type.ToString());
        }

        [Test]
        public void The_City_Bus_Keeps_Every_Number_It_Had([ValueSource(nameof(Crews))] int crew)
        {
            for (int level = 1; level <= LevelTable.Count; level++)
                foreach (var city in new[] { BusLoad.City, BusLoad.Of(24, 26), BusLoad.For(BusType.CityBus) })
                {
                    LevelRules was = LevelRules.For(level, crew), now = LevelRules.For(level, crew, city);
                    string at = "level " + level + " crew " + crew;
                    Assert.AreEqual(was.MinWaiting, now.MinWaiting, at); Assert.AreEqual(was.MaxWaiting, now.MaxWaiting, at);
                    Assert.AreEqual(was.MaxAngry, now.MaxAngry, at); Assert.AreEqual(was.MaxMissedStops, now.MaxMissedStops, at);
                    Assert.AreEqual(was.TimeLimitSec, now.TimeLimitSec, at); Assert.AreEqual(was.CleanRunSec, now.CleanRunSec, at);
                    Assert.AreEqual(was.ExpectedBoarders, now.ExpectedBoarders, at);
                    Assert.AreEqual(was.Breakdowns, now.Breakdowns, at); Assert.AreEqual(was.BreakdownGraceSec, now.BreakdownGraceSec, at);
                }
        }

        [Test]
        public void A_Smaller_Bus_Meets_Fewer_People_And_A_Bigger_One_More([ValueSource(nameof(Crews))] int crew)
        {
            for (int level = 1; level <= LevelTable.Count; level++)
            {
                var city = LevelRules.For(level, crew);
                foreach (var o in Others)
                {
                    var r = LevelRules.For(level, crew, o.Load);
                    string at = o.Name + " level " + level + " crew " + crew;
                    Assert.GreaterOrEqual(r.MinWaiting, 1, at); Assert.GreaterOrEqual(r.MaxWaiting, r.MinWaiting, at);
                    Assert.AreEqual(city.MaxMissedStops, r.MaxMissedStops, at + ": missed stops do not depend on the bus");
                    Assert.AreEqual(city.Breakdowns, r.Breakdowns, at + ": breakdowns do not depend on the bus");
                    Assert.AreEqual(city.BreakdownGraceSec, r.BreakdownGraceSec, at);
                    if (o.Load.Capacity < BusLoad.ReferenceCapacity)
                    {
                        Assert.LessOrEqual(r.MaxWaiting, city.MaxWaiting, at); Assert.LessOrEqual(r.MaxAngry, city.MaxAngry, at);
                        Assert.LessOrEqual(r.TimeLimitSec, city.TimeLimitSec, at); Assert.LessOrEqual(r.ExpectedBoarders, city.ExpectedBoarders, at);
                        Assert.Greater(r.TimeLimitSec, city.TimeLimitSec * 0.85f, at + ": the clock is mostly driving, not boarding");
                    }
                    else
                    {
                        Assert.GreaterOrEqual(r.MaxWaiting, city.MaxWaiting, at); Assert.GreaterOrEqual(r.MaxAngry, city.MaxAngry, at);
                        Assert.GreaterOrEqual(r.TimeLimitSec, city.TimeLimitSec, at + ": a bigger bus boards more people and does not get a tighter clock");
                    }
                }
            }
        }

        [Test]
        public void Every_Level_Is_Passable_In_Principle_In_Every_Bus([ValueSource(nameof(Crews))] int crew)
        {
            foreach (var o in Others)
                foreach (var spec in LevelTable.All)
                {
                    var r = LevelRules.For(spec.Number, crew, o.Load);
                    string at = o.Name + " level " + spec.Number;
                    Assert.GreaterOrEqual(r.TimeLimitSec, r.CleanRunSec * 1.03f, at + ": a clean run with all stops");
                    Assert.Greater(r.TimeLimitSec, spec.Legs.Sum(l => l.LengthM) / 13.9f, at + ": flat out");
                    Assert.Greater(r.WalkOutFloor, 0, at + ": the walk-outs nobody can stop");
                    Assert.GreaterOrEqual(r.MaxAngry, r.WalkOutFloor, at);
                    Assert.GreaterOrEqual(r.WalkOutFloor, (int)(r.Legs.Count * LevelRules.CrowdWalkOutsPerLeg * r.Bus.Factor * 0.5f), at + ": no lower than half the proportional floor");
                    Assert.Greater(r.BreakdownGraceSec, 10f, at);

                    var run = new LevelRun(r);
                    for (int leg = 0; leg < r.Legs.Count; leg++)
                    {
                        var input = LevelInput.Healthy(r.CleanRunSec / r.Legs.Count); input.LegCompleted = true; input.LegAngryLeavers = r.WalkOutFloor / r.Legs.Count;
                        run.Step(input);
                    }
                    Assert.AreEqual(LevelStatus.Passed, run.Status, at);
                }
        }

        [Test]
        public void Levels_Never_Get_Easier_With_The_Level_In_Any_Bus([ValueSource(nameof(Crews))] int crew)
        {
            foreach (var o in Others)
                for (int n = 2; n <= LevelTable.Count; n++)
                {
                    LevelRules a = LevelRules.For(n - 1, crew, o.Load), b = LevelRules.For(n, crew, o.Load);
                    string at = o.Name + " level " + n;
                    Assert.GreaterOrEqual(b.MinWaiting, a.MinWaiting, at); Assert.GreaterOrEqual(b.MaxWaiting, a.MaxWaiting, at);
                    Assert.LessOrEqual(b.MaxMissedStops, a.MaxMissedStops, at);
                    Assert.GreaterOrEqual(b.Breakdowns, a.Breakdowns, at);
                    Assert.LessOrEqual(b.BreakdownGraceSec, a.BreakdownGraceSec, at);
                }
        }

        [Test]
        public void A_Contract_Is_The_Same_Contract_In_Every_Bus_With_Limits_Scaled()
        {
            foreach (var tier in new[] { ContractTier.Tier1, ContractTier.Tier2, ContractTier.Endgame })
                for (int i = 0; i < 2000; i++)
                {
                    ulong seed = FreeContracts.SeedFor(91UL, (ulong)i); int crew = 2 + i % 7;
                    var city = FreeContracts.Generate(seed, tier, crew);
                    Assert.AreEqual(FreeContracts.Describe(city), FreeContracts.Describe(FreeContracts.Generate(seed, tier, crew, BusLoad.City)), "the city bus is the default");
                    foreach (var o in Others)
                    {
                        var c = FreeContracts.Generate(seed, tier, crew, o.Load);
                        string at = o.Name + " " + FreeContracts.Describe(c);
                        Assert.AreEqual(city.Rules.Legs.Select(l => l.Folder), c.Rules.Legs.Select(l => l.Folder), at);
                        Assert.AreEqual(city.Reward, c.Reward, at); Assert.AreEqual(city.Rules.Spec.Sky, c.Rules.Spec.Sky, at);
                        Assert.AreEqual(city.Breakdowns.Count, c.Breakdowns.Count, at);
                        Assert.AreEqual(city.Rules.MaxMissedStops, c.Rules.MaxMissedStops, at);
                        Assert.AreEqual(city.Goals.Count > 0, c.Goals.Count > 0, at);
                        var r = c.Rules;
                        Assert.GreaterOrEqual(r.MinWaiting, 1, at);
                        Assert.GreaterOrEqual(r.TimeLimitSec, c.NeededSec * 1.09f, at + ": time limit not short");
                        Assert.GreaterOrEqual(r.MaxAngry, r.WalkOutFloor, at);
                        foreach (var g in c.Goals)
                        {
                            if (g.Kind == ContractGoalKind.AngryAtMost) Assert.That(g.Target >= r.WalkOutFloor && g.Target < r.MaxAngry, at + ": angry goal");
                            if (g.Kind == ContractGoalKind.FinishWithin) Assert.That(g.Target >= c.NeededSec && g.Target < r.TimeLimitSec, at + ": time goal");
                        }
                        Assert.AreSame(c, c.ForBus(o.Load));
                        Assert.AreEqual(FreeContracts.Describe(c), FreeContracts.Describe(city.ForBus(o.Load)), "re-scaling a drawn contract gives the one drawn for that bus");
                    }
                }
        }
    }
}
