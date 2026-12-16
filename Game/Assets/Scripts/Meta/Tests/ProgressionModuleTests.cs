using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;

namespace TerribleTransit.Meta.Tests
{
    public class ProgressionModuleTests
    {
        [TestCase(-5, 1)] [TestCase(0, 1)] [TestCase(39, 1)] [TestCase(40, 2)] [TestCase(100, 3)] [TestCase(200, 4)] [TestCase(320, 5)]
        [TestCase(460, 6)] [TestCase(620, 7)] [TestCase(800, 8)] [TestCase(1000, 9)] [TestCase(1249, 9)] [TestCase(1250, 10)] [TestCase(1000000, 10)]
        public void Rank_Table(double reputation, int rank) => Assert.AreEqual(rank, Ranks.For(reputation));

        [Test]
        public void Ranks_Rise_Strictly_And_Only_Real_Shifts_Give_Reputation()
        {
            for (int r = Ranks.Lowest + 1; r <= Ranks.Highest; r++) Assert.Greater(Ranks.ReputationNeeded(r), Ranks.ReputationNeeded(r - 1));
            Assert.AreEqual(0, Ranks.ReputationForShift(0));
            Assert.AreEqual(0, Ranks.ReputationForShift(6));
            Assert.AreEqual(5 * Ranks.ReputationPerStar, Ranks.ReputationForShift(5));
        }

        [TestCase(ContractTier.Tier1, 0, 1, true)]
        [TestCase(ContractTier.Tier2, 1, 10, false)]
        [TestCase(ContractTier.Tier2, 2, 3, false)]
        [TestCase(ContractTier.Tier2, 2, 4, true)]
        [TestCase(ContractTier.Endgame, 2, 10, false)]
        [TestCase(ContractTier.Endgame, 3, 7, false)]
        [TestCase(ContractTier.Endgame, 3, 8, true)]
        public void Contract_Tier_Table(ContractTier tier, int stage, int rank, bool open) => Assert.AreEqual(open, ContractTiers.IsOpen(tier, stage, rank));

        [TestCase("bus.minibus", 0, 2, 1500, ErrorCode.Ok)]
        [TestCase("bus.minibus", 0, 1, 1500, ErrorCode.Denied)]
        [TestCase("bus.minibus", 0, 2, 1499, ErrorCode.Denied)]
        [TestCase("bus.regional", 0, 10, 100000, ErrorCode.Denied)]
        [TestCase("bus.regional", 1, 4, 6000, ErrorCode.Ok)]
        [TestCase("bus.highway", 2, 6, 18000, ErrorCode.Ok)]
        [TestCase("bus.party", 3, 8, 40000, ErrorCode.Ok)]
        [TestCase("bus.city", 0, 1, 0, ErrorCode.Duplicate)]
        [TestCase("bus.hover", 3, 10, 100000, ErrorCode.NotFound)]
        public void Shop_Table(string id, int stage, int rank, double cash, ErrorCode expected)
        {
            var economy = new CompanyEconomy();
            economy.Award("start", Currency.Cash, cash);
            var garage = new Garage();
            bool owned = garage.Owns(id);
            Assert.AreEqual(expected, garage.Buy(id, economy, stage, rank).Code);
            Assert.AreEqual(owned || expected == ErrorCode.Ok, garage.Owns(id));
            if (expected != ErrorCode.Ok) Assert.AreEqual(cash, economy.Get(Currency.Cash), "a refusal costs nothing");
        }

        [Test]
        public void A_Bought_Bus_Can_Be_Driven_Paid_Once_And_Survives_Saving()
        {
            var economy = new CompanyEconomy();
            economy.Award("start", Currency.Cash, 4000);
            var garage = new Garage();
            Assert.AreEqual(Garage.StarterBus, garage.SelectedBus);
            Assert.IsFalse(garage.Select(BusType.Minibus).IsOk);
            Assert.IsTrue(garage.Buy("bus.minibus", economy, 0, 2).IsOk);
            Assert.AreEqual(ErrorCode.Duplicate, garage.Buy("bus.minibus", economy, 0, 2).Code);
            Assert.AreEqual(2500, economy.Get(Currency.Cash));
            Assert.IsTrue(garage.Select(BusType.Minibus).IsOk);

            Assert.IsTrue(Garage.TryParse(garage.Write(), out var loaded));
            Assert.AreEqual(BusType.Minibus, loaded.SelectedBus);
            Assert.IsTrue(loaded.OwnsBus(BusType.CityBus));
            foreach (var bad in new[] { null, "", "2\n1\nbus.city", "1\n4\nbus.city", "1\nx\nbus.city", "1\n1\nbus.hover", "1\n1" })
                Assert.IsFalse(Garage.TryParse(bad, out _), bad);
        }

        [Test]
        public void Extra_Items_Sell_For_Stamps_And_Never_For_Reputation()
        {
            var hat = new ShopItem("cosmetic.hat", Currency.ChaosStamps, 3, 0, 1);
            var economy = new CompanyEconomy();
            economy.Award("s", Currency.ChaosStamps, 3);
            var garage = new Garage(new[] { hat });
            Assert.IsTrue(garage.Buy(hat.Id, economy, 0, 1).IsOk);
            Assert.AreEqual(0, economy.Get(Currency.ChaosStamps));
            Assert.IsTrue(Garage.TryParse(garage.Write(), out var loaded, new[] { hat }));
            Assert.IsTrue(loaded.Owns(hat.Id));
            Assert.Throws<ArgumentException>(() => new ShopItem("x", Currency.Reputation, 1, 0, 1));
        }
    }
}
