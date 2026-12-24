using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Levels;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>A08: the level clock and the bus take up where a checkpoint left them.</summary>
    public sealed class ResumeTests
    {
        [Test] public void A_level_run_goes_on_from_its_checkpoint()
        {
            var rules = LevelRules.For(1, 2);
            var run = new LevelRun(rules);
            run.Resume(0, 42f, 1, 0, 0.5f);
            Assert.AreEqual(42f, run.ElapsedSec); Assert.AreEqual(1, run.PriorAngry); Assert.AreEqual(1, run.Angry); Assert.AreEqual(0.5f / rules.Legs.Count, run.Progress01, 1e-5f);
            run.Step(new LevelInput { Dt = 1f, BusHealth01 = 1f });
            Assert.AreEqual(43f, run.ElapsedSec); Assert.AreEqual(LevelStatus.Running, run.Status);
            var clamped = new LevelRun(rules); clamped.Resume(99, -5f, -1, -1, 7f);
            Assert.AreEqual(rules.Legs.Count - 1, clamped.Leg); Assert.AreEqual(0f, clamped.ElapsedSec); Assert.AreEqual(0, clamped.Angry);
        }

        [Test] public void The_bus_stands_where_the_checkpoint_left_it()
        {
            var specs = new List<string> { "id: s0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" };
            for (int i = 1; i < 6; i++) specs.Add("id: s" + i + "\ngenerate:\n  kind: straight\n");
            var route = new RouteSource("s", RouteBaker.BakeSpecs(specs).Value);
            var bus = new BusRouteFollower(route);
            bus.ResumeAt(400f, 0f, 0f, 0f);
            float travelled = 0f; for (int c = 0; c < bus.RouteChunk; c++) travelled += route.GetChunk(c).Value.LengthMeters;
            travelled += bus.RouteT * route.GetChunk(bus.RouteChunk).Value.LengthMeters;
            Assert.AreEqual(400f, travelled, 0.5f);
            Assert.AreEqual(0f, bus.SpeedKph);
            bus.ResumeAt(1e9f, 0f, 0f, 0f);
            Assert.AreEqual(route.ChunkCount - 1, bus.RouteChunk); Assert.AreEqual(1f, bus.RouteT, 1e-3f);
        }
    }
}
