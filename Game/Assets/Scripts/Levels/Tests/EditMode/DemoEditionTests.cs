using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Levels.Tests
{
    /// <summary>K08: the demo policy. A full build is unchanged: the demo is off unless asked for.</summary>
    public class DemoEditionTests
    {
        [Test] public void A_Full_Build_Allows_Every_Feature_And_Level()
        {
            foreach (var r in DemoEdition.All) Assert.IsTrue(DemoEdition.Allows(false, r.Feature), r.Feature.ToString());
            for (int n = 1; n <= LevelTable.Count; n++) Assert.IsTrue(DemoEdition.LevelAllowed(false, n));
            Assert.IsFalse(DemoEdition.LevelAllowed(false, 0));
            Assert.IsFalse(DemoEdition.LevelAllowed(false, LevelTable.Count + 1));
        }

        [Test] public void The_Demo_Has_Stage_One_Only()
        {
            Assert.AreEqual(DemoPlan.Shifts, DemoEdition.LevelCount);
            Assert.IsTrue(DemoEdition.LevelAllowed(true, 1));
            Assert.IsTrue(DemoEdition.LevelAllowed(true, DemoPlan.Shifts));
            Assert.IsFalse(DemoEdition.LevelAllowed(true, DemoPlan.Shifts + 1));
            Assert.IsTrue(DemoEdition.Allows(true, DemoFeature.Stage1Levels));
            Assert.IsFalse(DemoEdition.Allows(true, DemoFeature.Stage2PlusLevels));
        }

        [Test] public void The_Demo_Leaves_Out_Multiplayer_Free_Driving_And_Other_Buses()
        {
            Assert.IsFalse(DemoEdition.Allows(true, DemoFeature.Multiplayer));
            Assert.IsFalse(DemoEdition.Allows(true, DemoFeature.FreeDriving));
            Assert.IsFalse(DemoEdition.Allows(true, DemoFeature.GarageOtherBuses));
            Assert.IsTrue(DemoEdition.Allows(true, DemoFeature.GarageCityBus));
            Assert.IsTrue(DemoEdition.Allows(true, DemoFeature.Settings));
        }

        [Test] public void A_Demo_Drops_The_Automation_Hooks_From_The_Command_Line()
        {
            var args = new[] { "game.exe", "-demo", "-ttNet", "host", "-ttPort", "7777", "-ttPerf", "r.json", "-screen-width", "800" };
            CollectionAssert.AreEqual(new[] { "game.exe", "-demo", "host", "7777", "r.json", "-screen-width", "800" }, DemoEdition.CommandLine(true, args));
        }

        [Test] public void A_Full_Game_Keeps_Every_Argument()
        {
            var args = new[] { "game.exe", "-ttNet", "join", "-ttSmoke", "out" };
            CollectionAssert.AreEqual(args, DemoEdition.CommandLine(false, args));
        }

        [Test] public void The_Demo_Drives_The_City_Bus_Only([Values] BusType bus)
        {
            Assert.AreEqual(bus == BusType.CityBus, DemoEdition.BusAllowed(true, bus));
            Assert.IsTrue(DemoEdition.BusAllowed(false, bus));
        }

        [Test] public void The_Demo_Sells_No_Upgrades()
        {
            Assert.IsFalse(DemoEdition.Allows(true, DemoFeature.Upgrades));
            Assert.IsTrue(DemoEdition.Allows(false, DemoFeature.Upgrades));
        }

        [Test] public void Every_Rule_Is_Wired()
        {
            foreach (var r in DemoEdition.All) Assert.IsTrue(r.WiredToday, r.Feature.ToString());
        }

        [Test] public void Every_Feature_Has_Exactly_One_Rule_With_A_Reason()
        {
            var seen = new System.Collections.Generic.HashSet<DemoFeature>();
            foreach (var r in DemoEdition.All) { Assert.IsTrue(seen.Add(r.Feature), "duplicate " + r.Feature); Assert.IsNotEmpty(r.Why); }
            Assert.AreEqual(System.Enum.GetValues(typeof(DemoFeature)).Length, seen.Count);
        }

        [Test] public void The_Demo_Is_Off_Without_The_Switch()
        {
            Assert.IsFalse(DemoPlan.Requested(new[] { "game.exe" }));
        }
    }
}
