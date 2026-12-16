using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    public class ChaosMonkeyTests
    {
        static readonly string[] Routes = { "Stage1/RouteA_DowntownLoop", "Stage1/RouteB_HillRoad", "Stage2/RouteC_Harbour", "Stage2/RouteD_Ridge", "Stage3/RouteE_Quarry", "Stage4/RouteF_Intercity" };

        static RouteSource Load(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", name));
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) texts.Add(File.ReadAllText(f));
            return new RouteSource(name, RouteBaker.BakeSpecs(texts).Value);
        }

        /// <summary>Random speed commands (including 0, negative and NaN garbage) for 40 seeds; the bus must always finish the route with finite state and no jumps.</summary>
        [TestCaseSource(nameof(Routes))] public void Chaos_Monkey_Completes_Route(string name)
        {
            var route = Load(name);
            for (int seed = 1; seed <= 40; seed++)
            {
                var rnd = new Random(seed); var bus = new BusRouteFollower(route); float hold = 0; int zeroTicks = 0; Float3 last = bus.Position; int ticks = 0;
                while (!bus.AtEnd && ticks < 60 * 60 * 10)
                {
                    if (hold <= 0)
                    {
                        int roll = rnd.Next(10); hold = 1f + (float)rnd.NextDouble() * 4f;
                        bus.TargetSpeedMps = roll == 0 ? -10f : roll == 1 ? float.NaN : roll == 2 && zeroTicks < 600 ? 0f : 5f + (float)rnd.NextDouble() * 25f;
                    }
                    hold -= BusRouteFollower.FixedDt; bus.Step(); ticks++;
                    zeroTicks = bus.SpeedKph < 0.1f ? zeroTicks + 1 : 0;
                    Assert.IsFalse(float.IsNaN(bus.Position.X + bus.Position.Z + bus.YawDegrees), $"{name} seed {seed}: NaN state");
                    Assert.LessOrEqual(Math.Sqrt((bus.Position - last).SqrMagnitude), 30f * BusRouteFollower.FixedDt + 0.01, $"{name} seed {seed}: jump at tick {ticks}");
                    last = bus.Position;
                    if (zeroTicks > 600) bus.TargetSpeedMps = 10f;        // monkey gives up holding still after 10 s
                }
                Assert.IsTrue(bus.AtEnd && bus.RouteChunk == route.ChunkCount - 1, $"{name} seed {seed}: did not finish");
            }
        }
    }
}