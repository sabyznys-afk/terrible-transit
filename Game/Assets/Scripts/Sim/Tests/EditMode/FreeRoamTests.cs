using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>Free driving on a made-up world: a straight 600 m road north from the origin, one house, a pond, a map edge.</summary>
    public class FreeRoamTests
    {
        const float Dt = 1f / 60f, HalfL = 6f, HalfW = 1.275f;

        static RouteSource Road()
        {
            var specs = new List<string> { "id: r0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" };
            for (int i = 1; i < 4; i++) specs.Add("id: r" + i + "\ngenerate:\n  kind: straight\n");
            return new RouteSource("r", RouteBaker.BakeSpecs(specs).Value);
        }

        static readonly RoamBox House = new RoamBox(30f, 100f, 6f, 6f, 0f);

        static BusRouteFollower Bus(out RoamWorld world, Func<float, float, bool> water = null)
        {
            var line = new List<(float X, float Z)>();
            for (float z = 0f; z <= 600f; z += 4f) line.Add((0f, z));
            world = new RoamWorld(-100f, 100f, -50f, 650f, line, water);
            world.Add(House);
            var bus = new BusRouteFollower(Road()) { AutoSteer = false };
            bus.EnableFreeRoam(world, HalfL, HalfW);
            return bus;
        }

        static void Drive(BusRouteFollower bus, float speed, float steer, float seconds, float brake = 0f)
        {
            for (int i = 0; i < seconds / Dt; i++)
            {
                bus.TargetSpeedMps = speed; bus.SteerCommand = steer; bus.ReverseInput = brake; bus.Step(Dt);
                Assert.IsTrue(bus.Roam.Free(bus.Box), "the bus is inside something at " + bus.Position.X + ", " + bus.Position.Z);
            }
        }

        [Test] public void Leaves_The_Road_Corridor_And_Comes_Back()
        {
            var bus = Bus(out _);
            Assert.IsTrue(bus.PlaceAt(-20f, 50f, 0f));
            Assert.Greater(bus.OffRoadM, 19f);
            Drive(bus, 8f, 0f, 4f);
            Assert.AreEqual(-20f, bus.Position.X, 0.05f, "nothing pulls it back");
            Assert.Greater(bus.Position.Z, 70f);
            Assert.IsFalse(bus.OnRoad);
            Assert.IsTrue(bus.PlaceAt(1f, bus.Position.Z, 0f));
            Assert.IsTrue(bus.OnRoad);
            Assert.AreEqual(bus.Position.Z, bus.RouteDistanceM, 1.5f);
        }

        [Test] public void Cannot_Drive_Through_A_House_And_Can_Reverse_Away()
        {
            var bus = Bus(out _);
            Assert.IsTrue(bus.PlaceAt(30f, 70f, 0f));
            Drive(bus, 15f, 0f, 6f);
            Assert.Less(bus.Position.Z + HalfL, 94.01f, "stopped at the wall");
            Assert.Greater(bus.Position.Z + HalfL, 93f);
            Assert.Less(bus.SpeedKph, 1f);
            float at = bus.Position.Z;
            Drive(bus, 0f, 0f, 3f, 1f);
            Assert.IsTrue(bus.Reversing);
            Assert.Less(bus.Position.Z, at - 4f);
            Assert.LessOrEqual(bus.SpeedKph, BusRouteFollower.ReverseSpeedMps * 3.6f + 0.01f);
            Drive(bus, 0f, 0f, 2f);
            Assert.AreEqual(0f, bus.SpeedKph, 0.01f, "letting go of the brake stops it");
            Assert.AreEqual(0, bus.Returns);
        }

        [Test] public void The_Autopilot_Never_Reverses()
        {
            var bus = Bus(out _); bus.AutoSteer = true;
            Drive(bus, 0f, 0f, 3f, 1f);
            Assert.AreEqual(0f, bus.Position.Z, 1e-3f);
        }

        [Test] public void Map_Edge_And_Water_Hold()
        {
            var bus = Bus(out var world, (x, z) => z > 200f && z < 230f);
            Assert.IsTrue(bus.PlaceAt(50f, 20f, 90f));
            Drive(bus, 20f, 0f, 8f);
            Assert.LessOrEqual(bus.Position.X + HalfL, 100.01f);
            Assert.IsTrue(bus.PlaceAt(50f, 150f, 0f));
            Drive(bus, 10f, 0f, 13f);
            Assert.Less(bus.Position.Z, 200f - HalfL + 0.01f, "the pond stops it");
            Assert.IsTrue(bus.PlaceAt(0f, 150f, 0f));
            Drive(bus, 10f, 0f, 13f);
            Assert.Greater(bus.Position.Z, 240f, "the road crosses the water");
            Assert.IsFalse(world.Free(new RoamBox(30f, 100f, HalfW, HalfL, 0f)));
        }

        [Test] public void Solids_Never_Reach_Into_The_Road()
        {
            Bus(out var world);
            Assert.IsFalse(world.Add(new RoamBox(1f, 300f, 2f, 2f, 0f)));
            Assert.IsTrue(world.Add(new RoamBox(8f, 300f, 2f, 2f, 0f)));
        }

        [Test] public void Back_To_Road_Puts_It_On_The_Line_Facing_Along_It()
        {
            var bus = Bus(out _);
            Assert.IsTrue(bus.PlaceAt(-40f, 120f, 135f));
            bus.BackToRoad();
            Assert.AreEqual(0f, bus.Position.X, 0.05f);
            Assert.AreEqual(120f, bus.Position.Z, 2f);
            Assert.AreEqual(0f, bus.YawDegrees, 0.1f);
            Assert.AreEqual(0f, bus.SpeedKph);
            Assert.AreEqual(1, bus.Returns);
            Assert.AreEqual(0, bus.AutoReturns);
        }

        [Test] public void The_Autopilot_Off_The_Road_Holds_Then_Is_Put_Back()
        {
            var bus = Bus(out _);
            Assert.IsTrue(bus.PlaceAt(-40f, 120f, 90f));
            bus.AutoSteer = true;
            Drive(bus, 8f, 0f, 2f);
            Assert.AreEqual(-40f, bus.Position.X, 0.05f, "it does not set off across country");
            Drive(bus, 8f, 0f, 2f);
            Assert.AreEqual(0f, bus.Position.X, 0.1f);
            Assert.AreEqual(1, bus.AutoReturns);
            Drive(bus, 8f, 0f, 5f);
            Assert.Greater(bus.Position.Z, 140f, "and drives on");
        }

        [Test] public void Boxed_In_With_No_Move_Left_It_Is_Put_Back_By_Itself()
        {
            var bus = Bus(out var world);
            Assert.IsTrue(bus.PlaceAt(-30f, 300f, 0f));
            foreach (var (x, z) in new[] { (-30f, 307.05f), (-30f, 292.95f) }) Assert.IsTrue(world.Add(new RoamBox(x, z, 3f, 1f, 0f)));
            foreach (float x in new[] { -32.3f, -27.7f }) Assert.IsTrue(world.Add(new RoamBox(x, 300f, 1f, 8f, 0f)));
            Assert.IsFalse(bus.CanMove());
            Drive(bus, 8f, 0f, 1f);
            Assert.AreEqual(1, bus.AutoReturns);
            Assert.AreEqual(0f, bus.Position.X, 0.1f);
        }

        /// <summary>Random inputs for a long time: never inside anything, never outside, and always able to get moving again.</summary>
        public static void Soak(BusRouteFollower bus, int seed, int steps)
        {
            var random = new Random(seed);
            float speed = 0f, steer = 0f, brake = 0f;
            for (int i = 0; i < steps; i++)
            {
                if (i % 45 == 0)
                {
                    speed = random.Next(3) == 0 ? 0f : (float)random.NextDouble() * 30f;
                    steer = (float)random.NextDouble() * 2f - 1f;
                    brake = speed == 0f && random.Next(2) == 0 ? 1f : 0f;
                    bus.AutoSteer = random.Next(12) == 0;
                }
                if (random.Next(2000) == 0) bus.BackToRoad();
                bus.TargetSpeedMps = speed; bus.SteerCommand = steer; bus.ReverseInput = brake; bus.Step(Dt);
                Assert.IsFalse(float.IsNaN(bus.Position.X + bus.Position.Z + bus.YawDegrees));
                Assert.IsTrue(bus.Roam.Free(bus.Box), "step " + i + " seed " + seed + ": inside something or outside at " + bus.Position.X + ", " + bus.Position.Z);
                if (i % 500 != 499) continue;
                // can always move again: either it can as it stands, or back-to-road gets it going
                if (!bus.CanMove()) bus.BackToRoad();
                Assert.IsTrue(bus.CanMove(), "step " + i + " seed " + seed + ": wedged at " + bus.Position.X + ", " + bus.Position.Z);
            }
        }

        [Test] public void Random_Input_Soak([Values(1, 2, 3, 4)] int seed)
        {
            var bus = Bus(out var world, (x, z) => z > 200f && z < 230f);
            var random = new Random(seed * 77);
            for (int i = 0; i < 120; i++)
                world.Add(new RoamBox((float)random.NextDouble() * 200f - 100f, (float)random.NextDouble() * 400f - 30f,
                    1f + (float)random.NextDouble() * 5f, 1f + (float)random.NextDouble() * 5f, (float)random.NextDouble() * 6.28f));
            bus.BackToRoad();
            Soak(bus, seed, 40000);
            Assert.Greater(bus.OdometerM, 300f);
        }

        [Test] public void Same_Inputs_Give_The_Same_State()
        {
            var a = Bus(out _); var b = Bus(out _);
            Soak(a, 9, 3000); Soak(b, 9, 3000);
            Assert.AreEqual(a.Position.X, b.Position.X); Assert.AreEqual(a.Position.Z, b.Position.Z); Assert.AreEqual(a.YawDegrees, b.YawDegrees);
        }
    }
}
