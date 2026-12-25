using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Meta;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>DR-0017: the shift is driven with the company's upgrades fitted.</summary>
    public class BusUpgradeShiftTests
    {
        static readonly float[] Stops = { 0f, 100f, 200f };

        [Test] public void The_Shift_Takes_Its_Factors_From_The_Garage()
        {
            var money = new CompanyEconomy(); money.Award("start", Currency.Cash, 100000);
            var shop = new Garage();
            var shift = new DemoShift(Stops);
            shift.Equip(shop);
            Assert.AreEqual(1f, shift.Mechanic.WearFactor); Assert.AreEqual(1f, shift.Door.MoveFactor);
            foreach (var id in new[] { "up.tyres.1", "up.tyres.2", "up.cooling.1", "up.fuel.1", "up.doors.1" }) Assert.IsTrue(shop.Buy(id, money, 3, 10).IsOk, id);
            shift.Equip(shop);
            Assert.AreEqual(BusUpgrades.Factor(UpgradeKind.Tyres, 2), shift.Mechanic.WearFactor);
            Assert.AreEqual(BusUpgrades.Factor(UpgradeKind.Cooling, 1), shift.Mechanic.HeatFactor);
            Assert.AreEqual(BusUpgrades.Factor(UpgradeKind.Fuel, 1), shift.Mechanic.FuelFactor);
            Assert.AreEqual(BusUpgrades.Factor(UpgradeKind.Doors, 1), shift.Door.MoveFactor);
        }
    }
}
