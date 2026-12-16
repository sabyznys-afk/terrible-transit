using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>Real steering: kinematic bicycle model (pure maths) and the route follower around it. Numbers are SIMULATED (60 Hz fixed step), assumptions flagged in HandlingProfile.</summary>
    public class BusSteeringTests
    {
        const float Dt = 1f / 60f, Deg = (float)Math.PI / 180f;
        static readonly int[] Turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 };

        static RouteSource Straight()
        {
            var specs = new List<string> { "id: s0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" }; for (int i = 1; i < 12; i++) specs.Add("id: s" + i + "\ngenerate:\n  kind: straight\n");
            return new RouteSource("s", RouteBaker.BakeSpecs(specs).Value);
        }
        static RouteSource Curvy()
        {
            var specs = new List<string>(); for (int i = 0; i < Turns.Length; i++) specs.Add((i == 0 ? "id: c0\nstart: [0,0,0]\n" : "id: c" + i + "\n") + (Turns[i] == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + Turns[i] + "\n"));
            return new RouteSource("c", RouteBaker.BakeSpecs(specs).Value);
        }
        static RouteSource Load(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", name));
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) texts.Add(File.ReadAllText(f));
            var baked = RouteBaker.BakeSpecs(texts); Assert.IsTrue(baked.IsOk, baked.Detail); return new RouteSource(name, baked.Value);
        }
        static BusRouteFollower Manual(RouteSource r, float speed) { var b = new BusRouteFollower(r) { TargetSpeedMps = speed, AutoSteer = false }; return b; }
        static void Run(BusRouteFollower b, float seconds) { int n = (int)(seconds * 60f); for (int i = 0; i < n; i++) b.Step(); }
        static float Progress(BusRouteFollower b) => b.RouteChunk * 150f + b.RouteT * 150f;
        static float LateralVelocity(BusRouteFollower b) { float y = b.YawDegrees * Deg; return b.Velocity.X * (float)Math.Cos(y) - b.Velocity.Z * (float)Math.Sin(y); }

        // ---------------------------------------------------------------- pure bicycle model
        [TestCase(5f), TestCase(12f), TestCase(20f)] public void Turning_Radius_Equals_Wheelbase_Over_Tan_Steer(float deg)
        {
            const float L = 7.4f, v = 5f, dt = 1f / 120f; float d = deg * Deg, r = L / (float)Math.Tan(d); int n = (int)(2f * (2f * (float)Math.PI * r / v) / dt);
            float psi = 0f; double x = 0, z = 0, minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                float w = BicycleModel.YawRate(v, d, L, 100f, out bool grip); Assert.IsFalse(grip); psi = BicycleModel.Wrap(psi + w * dt);
                x += Math.Sin(psi) * v * dt; z += Math.Cos(psi) * v * dt; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }
            Assert.AreEqual(r, (maxX - minX) / 2.0, r * 0.02, "radius from the x extent"); Assert.AreEqual(r, (maxZ - minZ) / 2.0, r * 0.02, "radius from the z extent");
        }

        [Test] public void YawRate_Is_Speed_Times_Tan_Steer_Over_Wheelbase_And_Zero_At_Standstill()
        {
            Assert.AreEqual(10f * (float)Math.Tan(0.2f) / 7.4f, BicycleModel.YawRate(10f, 0.2f, 7.4f, 100f, out _), 1e-5f);
            Assert.AreEqual(0f, BicycleModel.YawRate(0f, 0.5f, 7.4f, 100f, out _)); Assert.AreEqual(0f, BicycleModel.YawRate(-3f, 0.5f, 7.4f, 100f, out _), "reversing is not modelled");
            Assert.AreEqual(-BicycleModel.YawRate(10f, 0.2f, 7.4f, 100f, out _), BicycleModel.YawRate(10f, -0.2f, 7.4f, 100f, out _), 1e-6f, "left is the mirror of right");
        }

        [Test] public void Steer_Limit_Fades_With_Speed_Between_The_Profile_Values()
        {
            var p = HandlingProfiles.City; float prev = float.MaxValue;
            Assert.AreEqual(p.MaxSteerDeg * Deg, BicycleModel.SteerLimitRad(0f, p.MaxSteerDeg, p.HighSpeedSteerDeg, p.SteerFadeSpeedMps), 1e-5f);
            Assert.AreEqual(p.HighSpeedSteerDeg * Deg, BicycleModel.SteerLimitRad(p.SteerFadeSpeedMps, p.MaxSteerDeg, p.HighSpeedSteerDeg, p.SteerFadeSpeedMps), 1e-5f);
            Assert.AreEqual(p.HighSpeedSteerDeg * Deg, BicycleModel.SteerLimitRad(99f, p.MaxSteerDeg, p.HighSpeedSteerDeg, p.SteerFadeSpeedMps), 1e-5f, "never below the high-speed lock");
            for (float v = 0f; v <= 30f; v += 1f) { float l = BicycleModel.SteerLimitRad(v, p.MaxSteerDeg, p.HighSpeedSteerDeg, p.SteerFadeSpeedMps); Assert.LessOrEqual(l, prev + 1e-6f); prev = l; }
        }

        [Test] public void Steer_Angle_Moves_No_Faster_Than_The_Rate()
        {
            float s = 0f; for (int i = 0; i < 10; i++) { float n = BicycleModel.StepSteer(s, 1f, 1f, Dt); Assert.AreEqual(Dt, n - s, 1e-6f); s = n; }
            Assert.AreEqual(1f, BicycleModel.StepSteer(0.999f, 1f, 5f, Dt), 1e-6f, "arrives exactly, no overshoot"); Assert.AreEqual(0f, BicycleModel.Wrap(float.NaN)); Assert.AreEqual(0f, BicycleModel.Wrap(float.PositiveInfinity));
        }

        // ---------------------------------------------------------------- follower: steering feel
        [Test] public void Follower_Yaw_Follows_The_Bicycle_Law_With_Zero_Lateral_Velocity()
        {
            var b = Manual(Straight(), 8f); b.CorridorHalfWidthM = 0f; Run(b, 6f);
            b.SteerCommand = 0.4f;
            for (int i = 0; i < 120; i++)
            {
                b.Step(); Assert.AreEqual(0f, LateralVelocity(b), 1e-3f, "velocity is aligned with the heading every tick"); Assert.AreEqual(0f, b.LocalVelocity.X); Assert.AreEqual(b.SpeedKph / 3.6f, b.LocalVelocity.Z, 1e-4f);
                float expect = b.SpeedKph / 3.6f * (float)Math.Tan(b.SteerAngleRad) / b.WheelbaseM; Assert.AreEqual(expect, b.YawRateRadPerSec, 1e-4f);
            }
            Assert.Greater(b.SteerAngleRad, 0.1f); Assert.Greater(b.LateralOffsetM, 0.1f, "turning right moved the bus right of the centreline"); Assert.IsFalse(b.GripLimited, "no grip loss at 8 m/s with moderate steering");
        }

        [Test] public void Straight_Line_Is_Stable_Without_Steering()
        {
            var b = Manual(Straight(), 15f); float yaw0 = b.YawDegrees; Run(b, 30f);
            Assert.AreEqual(yaw0, b.YawDegrees, 0.01f); Assert.AreEqual(0f, b.LateralOffsetM, 1e-4f); Assert.AreEqual(0f, b.SteerAngleRad); Assert.AreEqual(0f, b.LocalAcceleration.X, 1e-4f);
        }

        [Test] public void Left_And_Right_Are_Mirror_Images_And_Wheels_Return_To_Centre()
        {
            var r = Manual(Straight(), 8f); var l = Manual(Straight(), 8f); r.CorridorHalfWidthM = l.CorridorHalfWidthM = 0f; Run(r, 4f); Run(l, 4f);
            r.SteerCommand = 0.5f; l.SteerCommand = -0.5f; Run(r, 1f); Run(l, 1f);
            Assert.AreEqual(r.SteerAngleRad, -l.SteerAngleRad, 1e-5f); Assert.AreEqual(r.LateralOffsetM, -l.LateralOffsetM, 1e-3f);
            r.SteerCommand = 0f; Run(r, 2f); Assert.AreEqual(0f, r.SteerAngleRad, 1e-6f, "releasing the wheel centres the front wheels");
        }

        [Test] public void Steering_Rate_Is_Limited_And_Lock_Fades_With_Speed()
        {
            var b = Manual(Straight(), 0f); b.SteerCommand = 1f; float prev = 0f, lockStart = b.MaxSteerDeg * Deg; int ticks = 0;
            while (Math.Abs(b.SteerAngleRad) < lockStart - 1e-4f && ticks < 1000) { b.Step(); Assert.LessOrEqual(Math.Abs(b.SteerAngleRad - prev), b.SteerRateDegPerSec * Deg * Dt + 1e-6f); prev = b.SteerAngleRad; ticks++; }
            Assert.AreEqual(b.MaxSteerDeg / b.SteerRateDegPerSec, ticks * Dt, 2.5f * Dt, "full lock takes lock/rate seconds");
            b.CorridorHalfWidthM = 0f; b.TargetSpeedMps = 25f; Run(b, 12f); Assert.Greater(b.SpeedKph / 3.6f, 24.9f); Assert.LessOrEqual(b.SteerAngleRad, b.HighSpeedSteerDeg * Deg + 1e-4f, "at 25 m/s only the high-speed lock is left");
        }

        [Test] public void Standstill_Steering_Turns_The_Wheels_But_Not_The_Bus()
        {
            var b = Manual(Straight(), 0f); float yaw0 = b.YawDegrees; b.SteerCommand = 1f; Run(b, 2f);
            Assert.Greater(b.SteerAngleRad, 0.4f); Assert.AreEqual(yaw0, b.YawDegrees, 1e-4f); Assert.AreEqual(0f, b.LateralOffsetM, 1e-5f);
        }

        [Test] public void Grip_Loss_Only_Beyond_The_Lateral_Acceleration_Limit()
        {
            var b = Manual(Straight(), 20f); b.CorridorHalfWidthM = 0f; Run(b, 12f); b.SteerCommand = 1f; bool grip = false;
            for (int i = 0; i < 60; i++) { b.Step(); grip |= b.GripLimited; Assert.LessOrEqual(Math.Abs(b.LocalAcceleration.X), b.MaxLatAccelMps2 * 1.01f + 1e-3f); Assert.AreEqual(0f, LateralVelocity(b), 1e-3f, "understeer still has no sideways slide"); }
            Assert.IsTrue(grip, "full lock at 20 m/s exceeds the grip limit");
        }

        [Test] public void Corridor_Edge_Scrapes_Slows_And_Never_Teleports()
        {
            var b = Manual(Straight(), 12f); Run(b, 5f); b.SteerCommand = 1f; bool edge = false; Float3 last = b.Position; float speedAtEdge = -1f;
            for (int i = 0; i < 60 * 8; i++)
            {
                b.Step(); Assert.LessOrEqual(Math.Abs(b.LateralOffsetM), b.CorridorHalfWidthM + 1e-4f); Assert.LessOrEqual(Math.Sqrt((b.Position - last).SqrMagnitude), 12f * Dt + 0.05, "no jump"); last = b.Position;
                if (b.EdgeContact && !edge) { edge = true; speedAtEdge = b.SpeedKph / 3.6f; }
            }
            Assert.IsTrue(edge, "steering into the kerb reaches the edge"); Assert.Greater(speedAtEdge, 0f); Assert.IsFalse(float.IsNaN(b.Position.X + b.YawDegrees));
            Assert.LessOrEqual(Math.Abs(b.HeadingErrorRad), BusRouteFollower.MaxHeadingErrorRad + 0.05f);
            b.SteerCommand = -1f; Run(b, 6f); Assert.Less(b.LateralOffsetM, b.CorridorHalfWidthM - 0.1f, "steering away leaves the edge again");
        }

        [Test] public void Hostile_Inputs_Never_Poison_The_State()
        {
            var b = Manual(Curvy(), 12f); float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 99f, -99f, 0f };
            for (int i = 0; i < 60 * 40; i++)
            {
                b.SteerCommand = bad[i / 30 % bad.Length]; b.AssistLevel = bad[(i / 45) % bad.Length]; b.Step(); b.Step(float.NaN); b.Step(-1f);
                Assert.IsFalse(float.IsNaN(b.Position.X + b.Position.Z + b.YawDegrees + b.SteerAngleRad + b.LateralOffsetM + b.LocalAcceleration.X + b.LocalAcceleration.Z) || float.IsInfinity(b.Position.X), "tick " + i);
            }
        }

        // ---------------------------------------------------------------- follower: staying on the road
        static void AssertAutopilotFollows(RouteSource r, float speed, float maxCross, string label)
        {
            var b = new BusRouteFollower(r) { TargetSpeedMps = speed }; float worst = 0f, worstHead = 0f; int ticks = 0; bool edge = false;
            while (!b.AtEnd && ticks < 60 * 60 * 30) { b.Step(); ticks++; worst = Math.Max(worst, Math.Abs(b.LateralOffsetM)); worstHead = Math.Max(worstHead, Math.Abs(b.HeadingErrorRad)); edge |= b.EdgeContact; }
            UnityEngine.Debug.Log($"Steering autopilot (SIM, 60 Hz) {label} at {speed} m/s: worst cross-track {worst:0.000} m, worst heading error {worstHead / Deg:0.0} deg, finished={b.AtEnd}");
            Assert.IsTrue(b.AtEnd, label + " reaches the end"); Assert.LessOrEqual(worst, maxCross, label + " cross-track"); Assert.IsFalse(edge, label + " never scrapes the kerb");
        }

        [Test] public void Autopilot_Follows_The_Curvy_Demo_Route_Centreline() => AssertAutopilotFollows(Curvy(), 12f, 0.5f, "12-chunk demo route");
        [Test] public void Autopilot_Follows_The_Sample_Chunks_Centreline() => AssertAutopilotFollows(Load("Samples"), 12f, 0.5f, "samples");
        [TestCase("Stage1/RouteA_DowntownLoop"), TestCase("Stage1/RouteB_HillRoad"), TestCase("Stage2/RouteC_Harbour"), TestCase("Stage2/RouteD_Ridge"), TestCase("Stage4/RouteF_Intercity")]
        public void Autopilot_Follows_The_Real_Route_Data(string name) => AssertAutopilotFollows(Load(name), 8f, 1.5f, name);

        [Test] public void Lane_Assist_Keeps_A_Hands_Off_Player_On_The_Road_And_Steering_Overrides_It()
        {
            var b = Manual(Curvy(), 10f); b.AssistLevel = 1f; float worst = 0f; int ticks = 0;
            while (!b.AtEnd && ticks < 60 * 60 * 30) { b.Step(); ticks++; worst = Math.Max(worst, Math.Abs(b.LateralOffsetM)); }
            Assert.IsTrue(b.AtEnd); Assert.LessOrEqual(worst, 0.5f, "assist 1 with the wheel released equals the autopilot");
            var o = Manual(Curvy(), 10f); o.AssistLevel = 1f; Run(o, 5f); o.SteerCommand = 1f; Run(o, 2f); Assert.Greater(o.SteerAngleRad, 0.05f, "full wheel input overrides the assist");
        }

        [Test] public void Unsteered_Bus_Leaves_The_Centreline_On_A_Bend_But_Stays_In_The_Corridor()
        {
            var b = Manual(Curvy(), 12f); float worst = 0f; int ticks = 0;
            while (!b.AtEnd && ticks < 60 * 60 * 30) { b.Step(); ticks++; worst = Math.Max(worst, Math.Abs(b.LateralOffsetM)); Assert.LessOrEqual(Math.Abs(b.LateralOffsetM), b.CorridorHalfWidthM + 1e-4f); }
            Assert.IsTrue(b.AtEnd, "even a driver who never steers gets to the end (the kerb deflects)"); Assert.GreaterOrEqual(worst, b.CorridorHalfWidthM - 1e-3f, "the player has to steer: the bus went straight on to the kerb");
        }

        // ---------------------------------------------------------------- bookkeeping
        [Test] public void Progress_Is_Monotonic_And_Finite_Under_Chaotic_Steering()
        {
            var rnd = new Random(5); var b = Manual(Curvy(), 15f); float last = 0f; int ticks = 0; float cmd = 0f;
            while (!b.AtEnd && ticks < 60 * 60 * 30)
            {
                if (ticks % 40 == 0) cmd = (float)(rnd.NextDouble() * 2 - 1); b.SteerCommand = cmd; b.Step(); ticks++;
                Assert.GreaterOrEqual(Progress(b) + 1e-3f, last); last = Progress(b); Assert.IsFalse(float.IsNaN(b.Position.X + b.Position.Z + b.YawDegrees)); Assert.LessOrEqual(Math.Abs(b.LateralOffsetM), b.CorridorHalfWidthM + 1e-4f);
            }
            Assert.IsTrue(b.AtEnd, "finishes the route");
        }

        [Test] public void Two_Followers_With_The_Same_Inputs_Are_Bit_Identical()
        {
            BusRouteFollower Go() { var b = new BusRouteFollower(Curvy()) { TargetSpeedMps = 14f }; for (int i = 0; i < 60 * 40; i++) { b.AutoSteer = (i / 600) % 2 == 0; b.SteerCommand = (float)Math.Sin(i * 0.013); b.Step(); } return b; }
            var a = Go(); var c = Go(); Assert.AreEqual(a.Position, c.Position); Assert.AreEqual(a.YawDegrees, c.YawDegrees); Assert.AreEqual(a.SteerAngleRad, c.SteerAngleRad); Assert.AreEqual(a.LocalAcceleration, c.LocalAcceleration);
        }

        [Test] public void Profiles_Carry_Different_Steering_Geometry()
        {
            var seen = new HashSet<float>(); foreach (var t in new[] { BusType.Minibus, BusType.CityBus, BusType.RegionalCoach, BusType.HighwayCoach, BusType.PartyBus })
            {
                var p = HandlingProfiles.For(t); Assert.Greater(p.WheelbaseM, 2f); Assert.Greater(p.MaxSteerDeg, p.HighSpeedSteerDeg); Assert.Greater(p.HighSpeedSteerDeg, 0f); Assert.Greater(p.SteerRateDegPerSec, 10f); Assert.Greater(p.MaxLatAccelMps2, 1f);
                var b = BusRouteFollower.ForProfile(Straight(), p); Assert.AreEqual(p.WheelbaseM, b.WheelbaseM); seen.Add(p.MaxSteerDeg / p.SteerRateDegPerSec);
            }
            Assert.AreEqual(7.4f, HandlingProfiles.City.WheelbaseM, "city bus wheelbase");
            Assert.AreEqual(5, seen.Count, "every bus type has its own steering time");
        }
    }
}
