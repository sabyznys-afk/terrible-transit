using System.Collections;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Sim.Tests
{
    public class BusLocalPhysicsBenchTests
    {
        const double GateMs = 4.0; const float GateJitterCm = 2f;

        [UnityTest] public IEnumerator Benchmark_24_40_60_Bodies_WritesReport_AndMeetsGate()
        {
            yield return null;
            var sb = new StringBuilder(); var results = new BenchResult[3]; int[] counts = { 24, 40, 60 };
            for (int k = 0; k < 3; k++) { BusLocalPhysicsBench.Run(counts[k], 120); results[k] = BusLocalPhysicsBench.Run(counts[k]); }   // first run = JIT/PhysX warm-up
            sb.AppendLine("# B01 bus-local physics benchmark (MEASURED, not modelled)");
            sb.AppendLine($"Unity {Application.unityVersion}, {SystemInfo.processorType}, {SystemInfo.processorCount} threads, dt=1/60, {BusLocalPhysicsBench.DefaultSteps} steps, seed 12345, own physics scene");
            sb.AppendLine("Gate (accept): host physics <= 4 ms at 60 bodies (p95 used) and no jitter > 2 cm.\n");
            sb.AppendLine("| bodies | mean ms | p95 ms | max ms | max jitter cm (from 5 s of cruise, DR-0002) | max jitter cm (whole cruise, info) | max slide cm (whole run) |\n|---|---|---|---|---|---|---|");
            foreach (var r in results) sb.AppendLine($"| {r.Bodies} | {r.MeanMs:0.000} | {r.P95Ms:0.000} | {r.MaxMs:0.000} | {r.MaxJitterCm:0.00} | {r.CruiseJitterCm:0.00} | {r.MaxSlideCm:0.0} |");
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports")); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "b01_physics_benchmark.md"), sb.ToString());
            TestContext.WriteLine(sb.ToString());
            var r60 = results[2];
            Assert.LessOrEqual(r60.P95Ms, GateMs, "physics p95 at 60 bodies");
            foreach (var r in results) Assert.LessOrEqual(r.MaxJitterCm, GateJitterCm, "jitter at " + r.Bodies);
        }
    }
}