using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;

namespace TerribleTransit.Meta.Tests
{
    /// <summary>The later buses share a <see cref="BusType"/> with an older one: the shop and the career tell them apart by item.</summary>
    public class FleetShopTests
    {
        static CompanyEconomy Money(double cash)
        {
            var e = new CompanyEconomy();
            e.Award("start", Currency.Cash, cash);
            return e;
        }

        [Test] public void A_New_Company_Owns_Only_The_Starter_Bus()
        {
            var shop = new Garage();
            foreach (var item in Garage.AllBuses) Assert.AreEqual(item.Id == Garage.StarterId, shop.Owns(item.Id), item.Id);
        }

        [Test] public void Every_Bus_Has_Its_Own_Number()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (var item in Garage.AllBuses) Assert.IsTrue(seen.Add(item.Code), item.Id);
            foreach (var item in Garage.Buses) Assert.AreEqual((int)item.Bus.Value, item.Code, item.Id + " keeps the number old saves hold");
        }

        [Test] public void A_Later_Bus_Is_Bought_Chosen_And_Saved_As_Itself()
        {
            var shop = new Garage();
            Assert.IsFalse(shop.Select("bus.heritage").IsOk, "not bought yet");
            Assert.IsTrue(shop.Buy("bus.hopper", Money(100000), 3, 10).IsOk);
            Assert.IsFalse(shop.OwnsBus(BusType.Minibus), "the midibus is not the minibus");
            Assert.IsTrue(shop.Select("bus.hopper").IsOk);

            Assert.IsTrue(Garage.TryParse(shop.Write(), out var loaded));
            Assert.AreEqual("bus.hopper", loaded.SelectedId);
            Assert.AreEqual(BusType.Minibus, loaded.SelectedBus);
            Assert.IsFalse(loaded.Owns("bus.minibus"));
        }

        [Test] public void A_Garage_Saved_Before_The_Fleet_Loads_Unchanged()
        {
            const string old = "1\n1\nbus.city bus.minibus";
            Assert.IsTrue(Garage.TryParse(old, out var shop));
            Assert.AreEqual("bus.minibus", shop.SelectedId);
            Assert.AreEqual(old, shop.Write());
        }

        [Test] public void A_Later_Bus_Is_Parked_Paid_For_And_Sold_Apart_From_Its_Type()
        {
            var shop = new Garage(); var money = Money(100000); var career = new CompanyCareer();
            Assert.IsTrue(shop.Buy("bus.heritage", money, 3, 10).IsOk);
            Assert.Greater(career.DailyCost(shop), 0, "it is not free to keep just because it shares the city bus's type");

            Assert.IsTrue(career.Mothball(shop, "bus.heritage").IsOk);
            Assert.IsFalse(career.CanDrive(shop, "bus.heritage"));
            Assert.IsTrue(career.CanDrive(shop, BusType.CityBus), "the city bus is another bus");
            Assert.IsTrue(CompanyCareer.TryParse(career.Write(), out var loaded));
            Assert.IsTrue(loaded.IsMothballed("bus.heritage"));
            Assert.IsFalse(loaded.IsMothballed(BusType.CityBus));

            Assert.IsTrue(loaded.Sell(money, shop, "bus.heritage", 0f).IsOk);
            Assert.IsFalse(shop.Owns("bus.heritage"));
            Assert.IsTrue(shop.Owns(Garage.StarterId));
        }
    }
}
