using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    /// <summary>A17: a reward id pays once, and a new reward is never mistaken for an old one.</summary>
    public class RewardTests
    {
        [Test] public void A_Thousand_Forced_Duplicates_Pay_Once_Also_After_A_Save_And_Load()
        {
            var wallet = new CompanyEconomy();
            for (int i = 0; i < 1000; i++)
            {
                Assert.IsTrue(wallet.AwardFare("shift:a", 100, 10).IsOk);
                Assert.IsTrue(wallet.Award("rep:a", Currency.Reputation, 3).IsOk);
                if (i % 100 == 0) Assert.IsTrue(CompanyEconomy.TryParse(wallet.Write(), out wallet));
            }
            Assert.AreEqual(110, wallet.Get(Currency.Cash));
            Assert.AreEqual(3, wallet.Get(Currency.Reputation));
        }

        // the game makes a new planner for every shift and every leg, while the wallet's ledger of paid ids is saved for good
        [Test] public void A_Later_Shifts_HotSeat_Stamps_Are_Not_Mistaken_For_Duplicates()
        {
            var wallet = new CompanyEconomy();
            var crew = new List<PlayerId> { new PlayerId(1), new PlayerId(2) };
            double first = PlayHotSeat(wallet, crew);
            Assert.Greater(first, 0);
            Assert.AreEqual(2 * first, PlayHotSeat(wallet, crew) + 0, "the second shift's challenge pays like the first");
        }

        static double PlayHotSeat(CompanyEconomy wallet, List<PlayerId> crew)
        {
            var planner = new AssignmentPlanner();
            Assert.IsTrue(planner.SetCrew(crew, null).IsOk);
            Assert.IsTrue(planner.StartHotSeat(0).IsOk);
            Assert.IsTrue(planner.Swap(crew[0], crew[1], 1).IsOk);
            var awards = planner.TakeAwards();
            Assert.IsNotEmpty(awards);
            foreach (var a in awards) wallet.Award(a.RewardId, Currency.ChaosStamps, a.Stamps);
            return wallet.Get(Currency.ChaosStamps);
        }
    }
}
