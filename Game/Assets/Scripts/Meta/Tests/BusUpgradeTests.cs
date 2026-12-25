using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;

namespace TerribleTransit.Meta.Tests
{
    /// <summary>DR-0017: four upgrades for the company's buses, three levels each, bought in order.</summary>
    public class BusUpgradeTests
    {
        static CompanyEconomy Rich()
        {
            var e = new CompanyEconomy();
            e.Award("start", Currency.Cash, 100000);
            return e;
        }

        [Test] public void Levels_Are_Bought_In_Order_And_Paid_Once()
        {
            var shop = new Garage(); var money = Rich();
            Assert.AreEqual(0, BusUpgrades.Level(shop, UpgradeKind.Tyres));
            Assert.AreEqual(ErrorCode.Denied, shop.Buy(BusUpgrades.Id(UpgradeKind.Tyres, 2), money, 3, 10).Code, "not before level 1");
            var first = BusUpgrades.Next(shop, UpgradeKind.Tyres);
            Assert.AreEqual("up.tyres.1", first.Id);
            Assert.IsTrue(shop.Buy(first.Id, money, 0, 10).IsOk);
            Assert.AreEqual(1, BusUpgrades.Level(shop, UpgradeKind.Tyres));
            Assert.AreEqual(100000 - first.Price, money.Get(Currency.Cash));
            Assert.AreEqual(0, BusUpgrades.Level(shop, UpgradeKind.Fuel), "each kind has its own ladder");
        }

        [Test] public void The_Ladder_Ends_And_Every_Purchase_Counts()
        {
            var shop = new Garage(); var money = Rich();
            foreach (UpgradeKind kind in System.Enum.GetValues(typeof(UpgradeKind)))
                for (var item = BusUpgrades.Next(shop, kind); item != null; item = BusUpgrades.Next(shop, kind))
                    Assert.IsTrue(shop.Buy(item.Id, money, 3, 10).IsOk, item.Id);
            Assert.AreEqual(12, BusUpgrades.Bought(shop));
            Assert.AreEqual(BusUpgrades.MaxLevel, BusUpgrades.Level(shop, UpgradeKind.Doors));
            Assert.AreEqual(Garage.StarterBus, shop.SelectedBus);
        }

        [Test] public void Upgrades_Survive_Saving_And_Are_Not_Buses()
        {
            var shop = new Garage(); var money = Rich();
            Assert.IsTrue(shop.Buy("up.cooling.1", money, 0, 10).IsOk);
            Assert.IsTrue(Garage.TryParse(shop.Write(), out var loaded));
            Assert.AreEqual(1, BusUpgrades.Level(loaded, UpgradeKind.Cooling));
            foreach (var bus in Garage.Buses) Assert.IsFalse(bus.Id.StartsWith("up."));
        }

        [Test] public void Each_Level_Takes_A_Little_More_Off()
        {
            foreach (UpgradeKind kind in System.Enum.GetValues(typeof(UpgradeKind)))
            {
                Assert.AreEqual(1f, BusUpgrades.Factor(kind, 0));
                for (int level = 1; level <= BusUpgrades.MaxLevel; level++) Assert.Less(BusUpgrades.Factor(kind, level), BusUpgrades.Factor(kind, level - 1));
                Assert.Greater(BusUpgrades.Factor(kind, BusUpgrades.MaxLevel), 0.4f, "never a free ride");
            }
        }
    }
}
