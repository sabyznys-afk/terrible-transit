namespace TerribleTransit.Game
{
    // apart from DemoShift.cs: the plain .NET test projects compile that file without the Meta assembly
    public sealed partial class DemoShift
    {
        /// <summary>DR-0017: fits the company's upgrades to this shift's bus.</summary>
        public void Equip(TerribleTransit.Meta.Garage shop)
        {
            float Factor(TerribleTransit.Meta.UpgradeKind kind) => TerribleTransit.Meta.BusUpgrades.Factor(kind, TerribleTransit.Meta.BusUpgrades.Level(shop, kind));
            Mechanic.WearFactor = Factor(TerribleTransit.Meta.UpgradeKind.Tyres);
            Mechanic.HeatFactor = Factor(TerribleTransit.Meta.UpgradeKind.Cooling);
            Mechanic.FuelFactor = Factor(TerribleTransit.Meta.UpgradeKind.Fuel);
            Door.MoveFactor = Factor(TerribleTransit.Meta.UpgradeKind.Doors);
        }
    }
}
