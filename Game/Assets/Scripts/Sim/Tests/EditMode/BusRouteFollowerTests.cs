using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    public class BusRouteFollowerTests
    {
        static RouteSource Samples()
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", "Samples"));
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) texts.Add(File.ReadAllText(f));
            var baked = RouteBaker.BakeSpecs(texts); Assert.IsTrue(baked.IsOk, baked.Detail); return new RouteSource("samples", baked.Value);
        }

        struct Trace { public List<Float3> Pos; public float MaxStep, MaxYawStepDeg, MaxLocalAccel; public int Ticks; public bool Reached; }

        static Trace Drive(RouteSource r, float speed = 15f)
        {
            var bus = new BusRouteFollower(r) { TargetSpeedMps = speed }; var t = new Trace { Pos = new List<Float3>() };
            Float3 last = bus.Position; float lastYaw = bus.YawDegrees;
            for (int i = 0; i < 60 * 120 && !bus.AtEnd; i++)
            {
                bus.Step(); t.Pos.Add(bus.Position);
                t.MaxStep = Math.Max(t.MaxStep, (float)Math.Sqrt((bus.Position - last).SqrMagnitude));
                float dy = Math.Abs(bus.YawDegrees - lastYaw); if (dy > 180f) dy = 360f - dy; t.MaxYawStepDeg = Math.Max(t.MaxYawStepDeg, dy);
                t.MaxLocalAccel = Math.Max(t.MaxLocalAccel, (float)Math.Sqrt(bus.LocalAcceleration.SqrMagnitude));
                last = bus.Position; lastYaw = bus.YawDegrees; t.Ticks++;
            }
            t.Reached = bus.AtEnd && bus.RouteChunk == r.ChunkCount - 1; return t;
        }

        [Test] public void Follows_3_SampleChunks_To_The_End_Smoothly()
        {
            var t = Drive(Samples());
            Assert.IsTrue(t.Reached, "reaches the end of chunk 3");
            Assert.LessOrEqual(t.MaxStep, 15f / 60f + 0.01f, "no position jumps (max one tick of travel)");
            Assert.LessOrEqual(t.MaxYawStepDeg, 2.5f, "no heading snaps incl. chunk boundaries");
        }

        [Test] public void Acceleration_IsExported()
        {
            var t = Drive(Samples()); Assert.Greater(t.MaxLocalAccel, 1f, "start-up acceleration visible in LocalAcceleration");
            var bus = new BusRouteFollower(Samples()) { TargetSpeedMps = 10f, MaxAccelMps2 = 2f };
            for (int i = 0; i < 30; i++) bus.Step();
            Assert.AreEqual(2f, bus.LocalAcceleration.Z, 0.05f, "forward accel equals the limit while accelerating");
        }

        [Test] public void Replay_10Runs_AreIdentical_Within1cm()
        {
            var first = Drive(Samples());
            for (int run = 1; run < 10; run++)
            {
                var again = Drive(Samples()); Assert.AreEqual(first.Pos.Count, again.Pos.Count);
                for (int i = 0; i < first.Pos.Count; i++) Assert.LessOrEqual(Math.Sqrt((first.Pos[i] - again.Pos[i]).SqrMagnitude), 0.01, "tick " + i);
            }
        }

        [Test] public void State_Fields_AreConsistent()
        {
            var bus = new BusRouteFollower(Samples(), BusType.PartyBus, "party") { TargetSpeedMps = 20f };
            for (int i = 0; i < 120; i++) bus.Step();
            Assert.AreEqual(120u, bus.Tick); Assert.AreEqual(BusType.PartyBus, bus.Type); Assert.AreEqual("party", bus.HandlingProfileId);
            Assert.AreEqual(bus.SpeedKph / 3.6f, bus.LocalVelocity.Z, 1e-3f); Assert.AreEqual(0, bus.RouteChunk); Assert.That(bus.RouteT, Is.InRange(0f, 1f));
        }

        [Test] public void Braking_NeverGoesNegative_And_Stops()
        {
            var bus = new BusRouteFollower(Samples()) { TargetSpeedMps = 12f };
            for (int i = 0; i < 300; i++) bus.Step(); bus.TargetSpeedMps = 0f;
            for (int i = 0; i < 600; i++) bus.Step();
            Assert.AreEqual(0f, bus.SpeedKph, 1e-3f); Assert.GreaterOrEqual(bus.RouteT, 0f);
        }

        [Test] public void BadInput_Handled()
        {
            Assert.Throws<ArgumentNullException>(() => new BusRouteFollower(null));
            Assert.Throws<ArgumentException>(() => new BusRouteFollower(new RouteSource("e", new ChunkData[0])));
            var bus = new BusRouteFollower(Samples()) { TargetSpeedMps = -5f }; bus.Step(0f); bus.Step(-1f); bus.Step(float.NaN); bus.Step();
            Assert.AreEqual(1u, bus.Tick); Assert.AreEqual(0f, bus.SpeedKph);
        }
    }
}