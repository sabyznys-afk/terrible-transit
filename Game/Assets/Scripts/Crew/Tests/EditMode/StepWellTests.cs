using System;
using System.IO;
using NUnit.Framework;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>Stairs in the door zone of the tall coaches: continuous feet height, and the low buses unchanged.</summary>
    public class StepWellTests : CrewTestBase
    {
        static CrewLayout Layout(string name)
        {
            foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var path = Path.Combine(root, "Assets/Layout/" + name);
                if (File.Exists(path)) return CrewLayoutJson.Parse(File.ReadAllText(path));
            }
            Assert.Fail("layout file not found: " + name);
            return null;
        }

        static CrewWorld WorldOf(string file) => new CrewWorld(Layout(file));

        [Test] public void Low_Buses_Have_No_Step_Well_And_A_Flat_Floor()
        {
            foreach (var file in new[] { "city_bus_layout.json", "minibus_layout.json", "party_bus_layout.json" })
            {
                var world = WorldOf(file);
                Assert.IsNull(world.Layout.stepWell, file);
                float floor = world.Layout.floorY, edge = world.Layout.halfWidth + world.Tuning.WallThickness / 2f;
                foreach (var door in world.Layout.doors)
                    for (float x = -world.Layout.halfWidth; x <= edge + 1f; x += 0.01f)
                    {
                        var s = new CrewState { Active = true, Level = CrewLevel.Cabin, X = x, Z = door.z };
                        Assert.AreEqual(x > edge ? 0f : floor, world.FeetY(s), 0f, file + " x " + x);
                    }
                Assert.AreEqual(world.Layout.roofY, world.FeetY(new CrewState { Level = CrewLevel.Roof, X = 0f, Z = 0f }), 0f);
            }
        }

        [Test] public void Tall_Coaches_Have_A_Step_Well()
        {
            Assert.AreEqual(3, WorldOf("regional_coach_layout.json").Layout.stepWell.risers);
            Assert.AreEqual(5, WorldOf("highway_coach_layout.json").Layout.stepWell.risers);
        }

        [TestCase("regional_coach_layout.json")]
        [TestCase("highway_coach_layout.json")]
        public void Walking_Through_A_Door_Is_Continuous_And_Rises_To_The_Floor(string file)
        {
            var world = WorldOf(file); var l = world.Layout;
            float edge = l.halfWidth + world.Tuning.WallThickness / 2f, previous = 0f, max = 0f;
            foreach (var door in l.doors)
            {
                previous = world.FeetY(new CrewState { Level = CrewLevel.Cabin, X = edge + 0.5f, Z = door.z });
                Assert.AreEqual(0f, previous, 0f, "kerb");
                for (float x = edge + 0.5f; x >= -l.halfWidth; x -= 0.002f)
                {
                    float y = world.FeetY(new CrewState { Level = CrewLevel.Cabin, X = x, Z = door.z });
                    Assert.GreaterOrEqual(y, previous - 1e-6f, "never down while walking in, x " + x);
                    max = Math.Max(max, y - previous);
                    previous = y;
                }
                Assert.AreEqual(l.floorY, previous, 1e-6f, "floor inside");
            }
            Assert.Less(max, 0.03f, "no jump between 2 mm steps (one riser takes several centimetres of walking)");
        }

        [TestCase("regional_coach_layout.json")]
        [TestCase("highway_coach_layout.json")]
        public void Sideways_Out_Of_The_Door_Zone_Is_Continuous_And_The_Floor_Elsewhere_Is_Flat(string file)
        {
            var world = WorldOf(file); var l = world.Layout;
            var door = l.doors[0];
            float x = l.halfWidth - 0.2f, previous = world.FeetY(new CrewState { Level = CrewLevel.Cabin, X = x, Z = door.z });
            Assert.Less(previous, l.floorY, "inside the stair");
            for (float z = door.z; z <= Math.Min(door.z + 2f, l.halfLength); z += 0.002f)      // past the end wall is outside the bus
            {
                float y = world.FeetY(new CrewState { Level = CrewLevel.Cabin, X = x, Z = z });
                Assert.AreEqual(previous, y, 0.02f, "z " + z);
                previous = y;
            }
            Assert.AreEqual(l.floorY, previous, 1e-6f, "the aisle beside the stairs");
            Assert.AreEqual(l.floorY, world.FeetY(new CrewState { Level = CrewLevel.Cabin, X = 0f, Z = door.z }), 1e-6f, "the aisle in front of the door");
        }

        [Test] public void Stair_Fraction_Is_Monotone_Bounded_And_Ends_At_One()
        {
            foreach (int risers in new[] { 1, 3, 5 })
            {
                Assert.AreEqual(0f, CrewWorld.StairFraction(0f, risers), 0f);
                Assert.AreEqual(1f, CrewWorld.StairFraction(1f, risers), 0f);
                float last = 0f;
                for (float u = 0f; u <= 1f; u += 0.001f)
                {
                    float f = CrewWorld.StairFraction(u, risers);
                    Assert.GreaterOrEqual(f, last - 1e-6f); Assert.LessOrEqual(f, 1f + 1e-6f);
                    last = f;
                }
            }
            Assert.AreEqual(1f, CrewWorld.StairFraction(0.5f, 0), 0f, "no risers: flat");
        }

        [Test] public void Crew_Walking_Into_A_Tall_Coach_Climbs_Without_A_Jump()
        {
            var world = WorldOf("highway_coach_layout.json"); Use(world); L = world.Layout;
            var door = L.doors[0];
            Put(0, L.halfWidth + world.Tuning.WallThickness + 0.4f, door.z);
            Inputs[0].MoveX = -1f;
            float last = world.FeetY(Crew[0]), worst = 0f;
            for (int n = 0; n < 240; n++)
            {
                Step(Dt, CrewDoors.Stopped(true, true));
                float y = world.FeetY(Crew[0]); worst = Math.Max(worst, Math.Abs(y - last)); last = y;
            }
            Assert.Less(worst, 0.2f, "per frame: a riser at walking pace, never the whole floor height");
            Assert.AreEqual(L.floorY, last, 1e-4f);
        }
    }
}
