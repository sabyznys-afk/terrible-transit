using NUnit.Framework;
using TerribleTransit.Save;
using TerribleTransit.Sim;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>Body damage through the real save file format.</summary>
    public class BodySaveTests
    {
        [Test] public void Damage_Comes_Back_From_A_Save_File_Beside_What_Was_There()
        {
            var bus = new BusBodyDamage();
            bus.Add(BusZone.FrontBumper, 72.4f); bus.Add(BusZone.Windscreen, 7.9f); bus.Add(BusZone.WheelRearRight, 100f);
            var other = new BusBodyDamage(); other.Add(BusZone.DoorFront, 31f);
            var books = new BusBodyBooks(); books.Store("city_14m5", bus); books.Store("coach", other);

            var doc = new SaveDocument(SaveFormat.CurrentVersion);
            doc.Set("bodydamage", books.Write()); doc.Set("fuel", "kept");
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(SaveFormat.Serialize(doc), out var read));
            Assert.AreEqual("kept", read.Get("fuel"));
            Assert.IsTrue(BusBodyBooks.TryParse(read.Get("bodydamage"), out var back));

            var loaded = new BusBodyDamage();
            back.Load("city_14m5", loaded);
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++)
                Assert.AreEqual(bus.Level((BusZone)i), loaded.Level((BusZone)i), ((BusZone)i).ToString());
            Assert.AreEqual(72f, loaded.Points(BusZone.FrontBumper));
            Assert.AreEqual(0, loaded.Level(BusZone.Windscreen), "7.9 points is still no damage after saving");
            back.Load("coach", loaded);
            Assert.AreEqual(31f, loaded.Points(BusZone.DoorFront));
            Assert.AreEqual(0f, loaded.Points(BusZone.FrontBumper), "each bus keeps its own");
        }
    }
}
