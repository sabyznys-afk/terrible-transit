using System;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>
    /// Money against the level rewards (E10). Exact rule outputs only: what the table pays and what the garage sells. How long a
    /// real crew takes, and whether it passes at the quality assumed here, is a MODEL (Documentation/ECONOMY_TUNING.md), not played.
    /// There is no repair, fuel or fare price in the game today: buses are the only cash sink, so these tests pace them.
    /// </summary>
    public class EconomyPacingTests
    {
        /// <summary>Every 5 passed levels open one garage stage (DemoGame.LevelsPerStage; the game assembly is not visible here, so it is repeated and pinned).</summary>
        const int LevelsPerStage = 5;

        /// <summary>First-pass reward of levels 1..n at the nominal quality (x1.0: quality 0.8 and no Chaos Bonus). A first pass pays full, a replay half.</summary>
        static int Income(int levels) => Enumerable.Range(1, Math.Min(levels, LevelTable.Count)).Sum(l => LevelTable.Get(l).Reward);

        static int StarsFor(int levels, int stars) => levels * Ranks.ReputationForShift(stars);

        [Test]
        public void The_Campaign_Pays_What_The_Table_Says()
        {
            Assert.AreEqual(1200, Income(5));
            Assert.AreEqual(3650, Income(10));
            Assert.AreEqual(8200, Income(15));
            Assert.AreEqual(16350, Income(20));
            for (int l = 2; l <= LevelTable.Count; l++) Assert.GreaterOrEqual(LevelTable.Get(l).Reward, LevelTable.Get(l - 1).Reward, "rewards never fall with the level");
        }

        [Test]
        public void Bus_Prices_Are_Pinned()
        {
            var prices = Garage.Buses.ToDictionary(b => b.Id, b => b.Price);
            Assert.AreEqual(0, prices["bus.city"]);
            Assert.AreEqual(1500, prices["bus.minibus"]);
            Assert.AreEqual(3000, prices["bus.regional"]);
            Assert.AreEqual(6500, prices["bus.highway"]);
            Assert.AreEqual(13000, prices["bus.party"]);
        }

        [Test]
        public void Every_Bus_Can_Be_Bought_Within_Five_Levels_Of_Its_Gate_With_Level_Money_Alone()
        {
            foreach (var bus in Garage.Buses)
            {
                int gate = bus.MinStage * LevelsPerStage;
                int due = Math.Min(LevelTable.Count, Math.Max(gate + LevelsPerStage, 6));
                Assert.LessOrEqual(bus.Price, Income(due), bus.Id + ": priced above the level money earned by level " + due);
            }
        }

        [Test]
        public void A_Later_Gate_Never_Costs_Less()
        {
            double last = -1;
            foreach (var bus in Garage.Buses.OrderBy(b => b.MinStage).ThenBy(b => b.Price))
            {
                Assert.GreaterOrEqual(bus.Price, last, bus.Id + " is cheaper than a bus with an earlier gate");
                last = bus.Price;
            }
        }

        [Test]
        public void All_Buses_Cost_Between_Three_Quarters_And_One_And_A_Half_Campaigns()
        {
            double total = Garage.Buses.Sum(b => b.Price);
            Assert.GreaterOrEqual(total, 0.75 * Income(20), "the campaign's money would pile up unused");
            Assert.LessOrEqual(total, 1.5 * Income(20), "the last bus would need a long grind after the campaign");
        }

        [Test]
        public void Rank_Gates_Are_Reached_At_Four_Stars_A_Shift_Soon_After_The_Stage_Gate()
        {
            foreach (var bus in Garage.Buses.Where(b => b.MinStage > 0))
            {
                int due = Math.Min(LevelTable.Count, bus.MinStage * LevelsPerStage + LevelsPerStage);
                Assert.GreaterOrEqual(Ranks.For(StarsFor(due, 4)), bus.MinRank, bus.Id + " needs a rank not reached by level " + due + " at 4 stars");
            }
        }
    }
}
