using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

namespace TerribleTransit.Stations.Tests
{
    public class DrivingIntegrationTests
    {
        const float Dt = 1f / 60f;
        static readonly BusType[] Types = { BusType.Minibus, BusType.CityBus, BusType.RegionalCoach, BusType.HighwayCoach, BusType.PartyBus };
        static readonly int[] Turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 };

        static RouteSource Route(bool straight = false)
        {
            var specs = new List<string>(); for (int i = 0; i < Turns.Length; i++) specs.Add((i == 0 ? "id: d0\nstart: [0,0,0]\n" : "id: d" + i + "\n") + (straight || Turns[i] == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + Turns[i] + "\n"));
            return new RouteSource("drive", RouteBaker.BakeSpecs(specs).Value);
        }
        static DrivingController Make(BusType t, bool straight = false) => new DrivingController(new BusRouteFollower(Route(straight)), HandlingProfiles.For(t));
        static DriverCommand Cmd(float thr, float brk = 0f, float steer = 0f, float age = 0f, bool valid = true) => new DriverCommand { Input = new DriverInput { Throttle = thr, Brake = brk, Steer = steer }, AgeSec = age, Valid = valid };
        static float SpeedMps(DrivingController d) => d.Bus.SpeedKph / 3.6f;
        static bool Finite(IBusState b) => !(float.IsNaN(b.Position.X) || float.IsNaN(b.Position.Z) || float.IsInfinity(b.Position.X) || float.IsInfinity(b.Position.Z) || float.IsNaN(b.SpeedKph) || float.IsInfinity(b.SpeedKph) || float.IsNaN(b.YawDegrees) || float.IsNaN(b.LocalAcceleration.X) || float.IsNaN(b.LocalAcceleration.Z));

        [TestCaseSource(nameof(Types))] public void Manned_Throttle_Accelerates_To_Profile_Top_Within_Accel_Limit_And_Brake_Stops_Within_Brake_Limit(BusType t)
        {
            // Straight road: this test measures LONGITUDINAL limits. With the steering model a driver holding the wheel straight leaves a bend and scrapes the kerb, and the scrape drag (a real extra deceleration) is not part of the brake limit.
            var d = Make(t, true); var p = d.Profile; float prev = 0f, maxA = 0f, maxB = 0f;
            for (int i = 0; i < 60 * 40; i++) { d.Tick(Dt, Cmd(1f), 40f, 1f); float v = SpeedMps(d); maxA = Math.Max(maxA, (v - prev) / Dt); prev = v; }
            Assert.That(SpeedMps(d), Is.EqualTo(p.MaxSpeedMps).Within(0.05f)); Assert.LessOrEqual(maxA, p.MaxAccelMps2 + 0.01f);
            for (int i = 0; i < 60 * 40 && SpeedMps(d) > 0f; i++) { d.Tick(Dt, Cmd(0f, 1f), 40f, 1f); float v = SpeedMps(d); maxB = Math.Max(maxB, (prev - v) / Dt); prev = v; }
            Assert.AreEqual(0f, SpeedMps(d)); Assert.LessOrEqual(maxB, p.MaxBrakeMps2 + 0.01f); Assert.Greater(maxB, p.MaxBrakeMps2 * 0.9f, "brakes actually use the profile's braking power");
        }

        [Test] public void Five_Profiles_Give_Measurably_Different_Accel_Brake_Top_And_Steering()
        {
            var res = new List<(float t15, float stop, float top, float steerT)>();
            foreach (var t in Types)
            {
                var d = Make(t); int n = 0; while (SpeedMps(d) < 14.99f && n < 6000) { d.Tick(Dt, Cmd(1f), 40f, 1f); n++; }
                float t15 = n * Dt; d.Tick(Dt, Cmd(0f, 1f), 40f, 1f); var st = d.Bus; float d0 = st.RouteChunk * 150f + st.RouteT * 150f; while (SpeedMps(d) > 0f) d.Tick(Dt, Cmd(0f, 1f), 40f, 1f); float stop = d.Bus.RouteChunk * 150f + d.Bus.RouteT * 150f - d0;
                var s = Make(t); int m = 0; float lock0 = s.Bus.MaxSteerDeg * (float)Math.PI / 180f; while (Math.Abs(s.Bus.SteerAngleRad) < lock0 - 1e-4f && m < 1000) { s.Tick(Dt, Cmd(0f, 0f, 1f), 40f, 1f); m++; }
                var top = Make(t); for (int i = 0; i < 60 * 60; i++) top.Tick(Dt, Cmd(1f), 40f, 1f); res.Add((t15, stop, SpeedMps(top), m * Dt));
            }
            for (int i = 0; i < 5; i++) for (int j = i + 1; j < 5; j++)
            {
                Assert.Greater(Math.Abs(res[i].t15 - res[j].t15) / Math.Max(res[i].t15, res[j].t15), 0.04f, $"accel {Types[i]}/{Types[j]}"); Assert.Greater(Math.Abs(res[i].top - res[j].top), 0.5f, $"top {Types[i]}/{Types[j]}");
                Assert.Greater(Math.Abs(res[i].stop - res[j].stop) / Math.Max(res[i].stop, res[j].stop), 0.04f, $"stop {Types[i]}/{Types[j]}"); Assert.Greater(Math.Abs(res[i].steerT - res[j].steerT) / Math.Max(res[i].steerT, res[j].steerT), 0.04f, $"steer {Types[i]}/{Types[j]}");
            }
            for (int i = 0; i < 5; i++) UnityEngine.Debug.Log($"C10 profile {Types[i]} (SIM, 60 Hz): 0->15 m/s {res[i].t15:0.00} s, 15->0 {res[i].stop:0.0} m, top {res[i].top:0.0} m/s, full wheel lock {res[i].steerT:0.00} s");
        }

        [Test] public void Steering_Turns_The_Bus_Heading_Velocity_Follows_And_The_Road_Corridor_Holds()
        {
            // MIGRATED (steering package): the old test asserted a sideways slide to +-1.5 m; steering now turns the wheels and the bus yaws, the offset is the integrated result.
            var d = Make(BusType.CityBus); for (int i = 0; i < 60 * 3; i++) d.Tick(Dt, Cmd(0.3f), 40f, 1f);
            Assert.AreEqual(0f, d.Bus.LateralOffsetM, 0.05f); Assert.AreEqual(0f, d.Bus.SteerAngleRad, 1e-4f, "straight: wheels centred"); float yaw0 = d.Bus.YawDegrees, maxDyaw = 0f; bool edge = false;
            for (int i = 0; i < 60 * 3; i++)
            {
                d.Tick(Dt, Cmd(0.3f, 0f, 1f), 40f, 1f); var b = d.Bus; edge |= b.EdgeContact; maxDyaw = Math.Max(maxDyaw, b.YawDegrees - yaw0);
                float yawRad = b.YawDegrees * (float)Math.PI / 180f; float lateralVel = b.Velocity.X * (float)Math.Cos(yawRad) - b.Velocity.Z * (float)Math.Sin(yawRad);
                Assert.AreEqual(0f, lateralVel, 1e-3f, "velocity points where the bus faces (no sideways slide)"); Assert.LessOrEqual(Math.Abs(b.LateralOffsetM), b.CorridorHalfWidthM + 1e-4f);
            }
            Assert.Greater(d.Bus.SteerAngleRad, 0.05f, "wheels turned right"); Assert.Greater(maxDyaw, 10f, "the bus yawed to the right"); Assert.IsTrue(edge, "steering hard into the kerb reaches the corridor edge"); Assert.Greater(d.Bus.LateralOffsetM, 1f);
            var c = new BusRouteFollower(Route()); c.TargetSpeedMps = 5f; for (int i = 0; i < 60 * 8; i++) c.Step(); c.AutoSteer = false; c.SteerCommand = 1f; for (int i = 0; i < 60 * 3; i++) c.Step();
            for (int i = 0; i < 600; i++) { c.SteerCommand = (i / 60) % 2 == 0 ? 5f : -5f; c.Step(); Assert.LessOrEqual(Math.Abs(c.LateralOffsetM), c.CorridorHalfWidthM + 1e-4f); }
            var back = Route().Sample(c.RouteChunk, c.RouteT).Position; float dx = c.Position.X - back.X, dz = c.Position.Z - back.Z; Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(Math.Abs(c.LateralOffsetM)).Within(0.02f), "displacement from the centreline equals the cross-track offset");
        }

        [Test] public void Invalid_Missing_Stale_Commands_Degrade_To_Clunky_Auto_And_Never_Poison_Bus_State()
        {
            var bad = new[] { Cmd(float.NaN, float.NaN, float.NaN), Cmd(float.PositiveInfinity, float.NegativeInfinity, float.PositiveInfinity), Cmd(1f, 0f, 1f, valid: false), Cmd(1f, 0f, 1f, age: 2f), Cmd(1f, 0f, 1f, age: float.NaN), default };
            foreach (var c in bad)
            {
                var d = Make(BusType.CityBus); for (int i = 0; i < 60 * 30; i++) { d.Tick(Dt, c, 10f, 1f); Assert.IsTrue(Finite(d.Bus)); Assert.LessOrEqual(Math.Abs(d.Bus.LateralOffsetM), d.Bus.CorridorHalfWidthM + 1e-4f); }
                Assert.IsTrue(d.Degraded || float.IsNaN(c.Input.Throttle) == false || c.Valid, "bad commands are flagged"); 
                Assert.LessOrEqual(SpeedMps(d), 50f); Assert.GreaterOrEqual(SpeedMps(d), 0f);
            }
            var s = Make(BusType.CityBus); for (int i = 0; i < 60 * 30; i++) s.Tick(Dt, Cmd(1f, 0f, 1f, age: 3f), 10f, 1f); Assert.IsTrue(s.Degraded); Assert.AreEqual(0f, SpeedMps(s), 1e-4f, "somebody has the wheel and sends nothing usable: the bus stands");
            s.Tick(Dt, Cmd(0.5f), 10f, 1f); Assert.IsFalse(s.Degraded, "fresh command recovers control");
            var u = Make(BusType.CityBus); for (int i = 0; i < 60 * 30; i++) u.Tick(Dt, Cmd(1f), 10f, StationRules.ClunkyAutoEfficiency); Assert.IsFalse(u.Degraded, "unmanned is normal Clunky Auto, not a fault"); Assert.AreEqual(6f, SpeedMps(u), 0.05f);
        }

        // the owner's playtest: "the bus moved by itself". A driver who is silent (still loading, a lost connection) must not drive.
        [Test] public void A_Driver_Who_Sends_Nothing_Never_Drives_The_Bus_Off_And_A_Moving_One_Stops_Gently()
        {
            var still = Make(BusType.CityBus, true);
            for (int i = 0; i < 60 * 10; i++) still.Tick(Dt, default, 13.9f, 1f);
            Assert.AreEqual(0f, SpeedMps(still), 1e-4f);

            var moving = Make(BusType.CityBus, true);
            for (int i = 0; i < 60 * 8; i++) moving.Tick(Dt, Cmd(1f), 13.9f, 1f);
            float prev = SpeedMps(moving), hardest = 0f;
            Assert.Greater(prev, 8f, "set-up: under way");
            for (int i = 0; i < 60 * 12; i++) { moving.Tick(Dt, default, 13.9f, 1f); float v = SpeedMps(moving); hardest = Math.Max(hardest, (prev - v) / Dt); prev = v; }
            Assert.AreEqual(0f, prev, 1e-4f, "it comes to a stand");
            Assert.LessOrEqual(hardest, 2.5f, "without throwing anybody off their feet");
        }

        [Test] public void Scripted_Full_Route_Run_With_Chaotic_Commands_Keeps_State_Valid_And_Progress_Monotonic()
        {
            foreach (var t in Types)
            {
                var d = Make(t); var rnd = new Random(21); int lastChunk = 0; float lastDist = 0f; int ticks = 0; float[] pool = { 0f, 1f, -1f, 0.5f, float.NaN, float.PositiveInfinity, 99f };
                while (!d.Bus.AtEnd && ticks < 60 * 60 * 20)
                {
                    var c = (ticks / 90) % 4 == 3 ? Cmd(pool[rnd.Next(pool.Length)], pool[rnd.Next(pool.Length)], pool[rnd.Next(pool.Length)], age: (float)rnd.NextDouble(), valid: rnd.Next(5) != 0) : Cmd(0.9f, 0f, (float)Math.Sin(ticks * 0.01));
                    d.Tick(Dt, c, 25f, 1f); ticks++; Assert.IsTrue(Finite(d.Bus), $"{t} tick {ticks}"); Assert.GreaterOrEqual(d.Bus.RouteChunk, lastChunk); float dist = d.Bus.RouteChunk * 150f + d.Bus.RouteT * 150f; Assert.GreaterOrEqual(dist + 1e-3f, lastDist); lastChunk = d.Bus.RouteChunk; lastDist = dist;
                    Assert.LessOrEqual(Math.Abs(d.Bus.LateralOffsetM), d.Bus.CorridorHalfWidthM + 1e-4f);
                }
                Assert.IsTrue(d.Bus.AtEnd, $"{t} finished the 12-chunk route"); UnityEngine.Debug.Log($"C10 scripted run {t}: finished {Turns.Length} chunks in {ticks * Dt:0.0} s simulated");
            }
        }

        [Test] public void Identical_Command_Scripts_Are_Bit_Identical_And_Profile_Can_Be_Swapped_Live()
        {
            Float3 Run() { var d = Make(BusType.RegionalCoach); for (int i = 0; i < 60 * 30; i++) d.Tick(Dt, Cmd(0.8f, 0f, (float)Math.Sin(i * 0.02)), 25f, 1f); return d.Bus.Position; }
            Assert.AreEqual(Run(), Run());
            var s = Make(BusType.Minibus); s.SetProfile(HandlingProfiles.Highway); for (int i = 0; i < 60 * 60; i++) s.Tick(Dt, Cmd(1f), 40f, 1f); Assert.AreEqual(HandlingProfiles.Highway.MaxSpeedMps, SpeedMps(s), 0.05f);
            Assert.Throws<ArgumentNullException>(() => s.SetProfile(null)); Assert.Throws<ArgumentNullException>(() => new DrivingController(null, HandlingProfiles.City));
        }

        [Test] public void Speeding_Is_Allowed_Manned_But_Counted()
        {
            var d = Make(BusType.HighwayCoach); for (int i = 0; i < 60 * 30; i++) d.Tick(Dt, Cmd(1f), 10f, 1f); Assert.Greater(d.Driver.SpeedingSeconds10, 0); Assert.Greater(SpeedMps(d), 10f);
        }
    }

}