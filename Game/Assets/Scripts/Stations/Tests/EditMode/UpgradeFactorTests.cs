using NUnit.Framework;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>DR-0017: an upgraded bus burns, heats and wears less, and its door moves faster.</summary>
    public class UpgradeFactorTests
    {
        [SetUp] public void Up() => StationTuning.Reset();

        static MechanicLogic Drive(MechanicLogic m)
        {
            for (int i = 0; i < 600; i++) m.Update(0.1f, 12f, 0.8f, 0.5f);
            return m;
        }

        [Test] public void Factors_Of_One_Change_Nothing_And_Smaller_Ones_Spare_The_Bus()
        {
            var plain = Drive(new MechanicLogic());
            var same = Drive(new MechanicLogic { FuelFactor = 1f, HeatFactor = 1f, WearFactor = 1f });
            var better = Drive(new MechanicLogic { FuelFactor = 0.7f, HeatFactor = 0.7f, WearFactor = 0.7f });
            Assert.AreEqual(plain.Fuel, same.Fuel); Assert.AreEqual(plain.Heat, same.Heat); Assert.AreEqual(plain.TyreHealth, same.TyreHealth);
            Assert.Greater(better.Fuel, plain.Fuel); Assert.Less(better.Heat, plain.Heat); Assert.Greater(better.TyreHealth, plain.TyreHealth);
        }

        [Test] public void A_Faster_Door_Is_Open_Sooner()
        {
            var plain = new DoorLogic(); var quick = new DoorLogic { MoveFactor = 0.5f };
            plain.Open(0f); quick.Open(0f);
            float half = DoorLogic.MoveSeconds * 0.6f;
            plain.Update(half, false, 1f); quick.Update(half, false, 1f);
            Assert.AreEqual(DoorState.Opening, plain.State); Assert.AreEqual(DoorState.Open, quick.State);
        }
    }
}
