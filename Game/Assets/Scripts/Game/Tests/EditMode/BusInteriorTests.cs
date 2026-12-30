using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>The solid inside of each bus as data (BusInterior).</summary>
    public class BusInteriorTests
    {
        static readonly string[] Layouts = { "city_bus_layout", "minibus_layout", "regional_coach_layout", "highway_coach_layout", "party_bus_layout" };

        static string Text(string name) => File.ReadAllText("Assets/Layout/" + name + ".json");
        static CrewLayout Load(string name) => CrewLayoutJson.Parse(Text(name));
        static bool Solid(List<BusShapePart> shapes, Vector3 p) => shapes.Any(s => s.Contains(p));

        [TestCaseSource(nameof(Layouts))] public void Nobody_Can_Leave_The_Bus_Through_A_Side_An_End_Or_A_Doorway(string name)
        {
            var l = Load(name); var shapes = BusInterior.Build(l);
            float ceiling = BusInterior.CeilingOf(l);
            for (float y = l.floorY + 0.05f; y < ceiling - 0.05f; y += 0.2f)
            {
                for (float z = -l.halfLength + 0.01f; z < l.halfLength; z += 0.07f)
                {
                    Assert.IsTrue(Solid(shapes, new Vector3(l.halfWidth + 0.1f, y, z)), $"right side y={y} z={z}");
                    Assert.IsTrue(Solid(shapes, new Vector3(-l.halfWidth - 0.1f, y, z)), $"left side y={y} z={z}");
                }
                for (float x = -l.halfWidth; x <= l.halfWidth; x += 0.07f)
                {
                    Assert.IsTrue(Solid(shapes, new Vector3(x, y, l.halfLength + 0.1f)), $"front y={y} x={x}");
                    Assert.IsTrue(Solid(shapes, new Vector3(x, y, -l.halfLength - 0.1f)), $"back y={y} x={x}");
                }
            }
            foreach (var d in l.doors) Assert.IsTrue(shapes.Any(s => s.Name == "door_" + d.id), "the doorway is closed: " + d.id);
        }

        [TestCaseSource(nameof(Layouts))] public void There_Is_A_Floor_And_A_Ceiling_At_The_Real_Height(string name)
        {
            var l = Load(name); var shapes = BusInterior.Build(l);
            for (float z = -l.halfLength + 0.05f; z < l.halfLength; z += 0.1f)
                Assert.IsTrue(Solid(shapes, new Vector3(0f, l.floorY - 0.02f, z)), "floor at z " + z);
            Assert.Greater(l.ceilingY, 0f, "the layout names its ceiling");
            var top = shapes.Single(s => s.Name == "ceiling");
            Assert.AreEqual(l.ceilingY, top.Min.y, 1e-4f);
        }

        [TestCaseSource(nameof(Layouts))] public void Seats_Have_A_Base_And_A_Back_And_Poles_And_Rails_Are_Capsules(string name)
        {
            var l = Load(name); var shapes = BusInterior.Build(l);
            Assert.GreaterOrEqual(shapes.Count(s => s.Name.StartsWith("seat_")), l.seats.Length);
            Assert.GreaterOrEqual(shapes.Count(s => s.Name.StartsWith("back_")), l.seats.Length);
            Assert.Greater(l.poles.Length, 0); Assert.Greater(l.rails.Length, 0);
            Assert.AreEqual(l.poles.Length + l.rails.Length, shapes.Count(s => s.Capsule));
            foreach (var p in shapes.Where(s => s.Capsule))
            {
                Assert.Less(Mathf.Abs(p.Centre.x), l.halfWidth, p.Name + " is inside");
                Assert.LessOrEqual(p.Max.y, BusInterior.CeilingOf(l) + p.Radius + 1e-3f, p.Name);
            }
            // nothing stands in the middle of a marked standing place
            foreach (var at in l.seats) Assert.IsTrue(Solid(shapes, new Vector3(at.x, l.floorY + 0.3f, at.z)), "a seat at " + at.x + " " + at.z);
            Assert.Less(shapes.Count, 200, "a small budget of primitive colliders: " + shapes.Count);
        }

        [Test] public void Coaches_Have_Step_Wells_Under_Their_Doors()
        {
            var l = Load("highway_coach_layout"); var shapes = BusInterior.Build(l);
            Assert.IsNotNull(l.stepWell);
            foreach (var d in l.doors)
            {
                Assert.AreEqual(l.stepWell.risers, shapes.Count(s => s.Name.StartsWith("step_" + d.id + "_")));
                Assert.IsFalse(Solid(shapes, new Vector3(l.halfWidth - 0.1f, l.floorY - 0.05f, d.z)), "the floor is open above the stairs of " + d.id);
                Assert.IsTrue(Solid(shapes, new Vector3(l.halfWidth - 0.1f, -0.05f, d.z)), "and there is ground at the bottom");
            }
        }

        [Test] public void A_Layout_Without_Poles_Or_Heights_Still_Reads()
        {
            var text = Regex.Replace(Text("city_bus_layout"), "\"(poles|rails)\"\\s*:\\s*\\[[^\\]]*\\],", "");
            text = Regex.Replace(text, "\"(ceilingY|doorHeight|seatHeight)\"\\s*:\\s*[0-9.]+\\s*,", "");
            var l = CrewLayoutJson.Parse(text);
            Assert.AreEqual(0, l.poles.Length); Assert.AreEqual(0, l.rails.Length); Assert.AreEqual(0f, l.ceilingY);
            var shapes = BusInterior.Build(l);
            Assert.AreEqual(0, shapes.Count(s => s.Capsule));
            Assert.AreEqual(RiderSupport.None, BusInterior.Handhold(l, 0.4f, 0f, out _));
            Assert.Greater(BusInterior.CeilingOf(l), l.floorY + 2f);
        }

        [Test] public void A_Pole_Or_A_Rail_Is_Held_Only_When_In_Reach()
        {
            var l = Load("city_bus_layout");
            var door = l.doors[0];
            Assert.AreEqual(RiderSupport.Pole, BusInterior.Handhold(l, 0.8f, door.z - door.width * 0.5f - 0.05f, out var grip), "by the door pole");
            Assert.AreEqual(l.floorY + BusInterior.PoleGripHeight, grip.y, 1e-4f);
            Assert.AreEqual(RiderSupport.Rail, BusInterior.Handhold(l, 0.4f, 0.3f, out grip), "under the rail");
            Assert.AreEqual(0.3f, grip.z, 1e-4f);
            Assert.AreEqual(RiderSupport.None, BusInterior.Handhold(l, -0.8f, 0.1f, out _), "out in the open");
        }
    }
}
