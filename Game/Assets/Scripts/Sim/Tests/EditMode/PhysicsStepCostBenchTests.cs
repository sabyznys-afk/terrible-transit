using System;
using System.Diagnostics;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>
    /// B07 (S-12) perf pass, CPU-side gate only: cost per 60 Hz step of the body-budget manager (CheckedBodyBudget over
    /// BodyBudget) plus the LurchForce loop at 60 dynamic roots, MEASURED in the editor with a Stopwatch, asserted against a
    /// generous fraction of the 16.67 ms frame. It does NOT measure PhysX, rendering or the build: the real "&gt;=60 fps
    /// min-spec at 24 pax" acceptance needs the Unity Profiler on a player build on min-spec hardware (not automated here).
    /// No physics behaviour is changed; the loop only reads the existing APIs.
    /// </summary>
    public class PhysicsStepCostBenchTests
    {
        const int Roots = 60, Steps = 3600, Warmup = 600;
        const double FrameMs = 1000.0 / 60.0, BudgetFraction = 0.05;   // generous: 5% of a frame = 0.83 ms per step

        [Test] public void Budget_And_Lurch_Loop_At_60_Roots_Costs_Under_5_Percent_Of_A_Frame()
        {
            var budget = new CheckedBodyBudget(); var lurch = new LurchForce(); var rnd = new Random(12345);
            var mass = new float[Roots]; for (int i = 0; i < Roots; i++) mass[i] = 40f + i;
            Fill(budget);
            Assert.AreEqual(Roots, budget.DynamicRoots, "bench runs at the 60-root cap");
            double sink = 0; for (int s = 0; s < Warmup; s++) sink += Step(budget, lurch, mass, rnd, s);
            var sw = Stopwatch.StartNew();
            for (int s = 0; s < Steps; s++) sink += Step(budget, lurch, mass, rnd, s);
            sw.Stop();
            double perStepMs = sw.Elapsed.TotalMilliseconds / Steps, fraction = perStepMs / FrameMs;
            UnityEngine.Debug.Log($"B07 bench (MEASURED, editor, not a build): {perStepMs * 1000.0:0.0} us/step at {Roots} roots = {fraction * 100.0:0.000}% of a 60 Hz frame (sink {sink:0})");
            Assert.AreEqual(0, budget.InvariantViolations, "budget invariants held during the bench");
            Assert.LessOrEqual(budget.MaxDynamicRootsSeen, Roots);
            Assert.Less(fraction, BudgetFraction, $"per-step cost {perStepMs:0.0000} ms");
        }

        [Test] public void Lurch_Results_In_Bench_Match_Reference_Formula()
        {
            var l = new LurchForce(); var a = new Float3(1.5f, 0f, -2f); var f = l.ForceOn(70f, a);
            Assert.AreEqual(-70f * LurchForce.DefaultK * 1.5f, f.X, 1e-3f); Assert.AreEqual(70f * LurchForce.DefaultK * 2f, f.Z, 1e-3f);
        }

        static void Fill(IBodyBudget b)
        {
            int id = 0;
            for (int i = 0; i < BodyBudgetLimits.ActivePassenger; i++) b.TryAcquire(BodyKind.ActivePassenger, id++, 50, out _);
            for (int i = 0; i < BodyBudgetLimits.LooseObject; i++) b.TryAcquire(BodyKind.LooseObject, id++, 50, out _);
            for (int i = 0; i < BodyBudgetLimits.CarryProxy && b.DynamicRoots < BodyBudgetLimits.Total; i++) b.TryAcquire(BodyKind.CarryProxy, id++, 50, out _);
            for (int i = 0; b.DynamicRoots < Roots && i < 200; i++) b.TryAcquire(BodyKind.LooseObject, id++, 50, out _);
        }

        static double Step(IBodyBudget b, LurchForce lurch, float[] mass, Random rnd, int step)
        {
            // budget churn typical of a busy stop: a few acquire/release requests per step
            int id = rnd.Next(0, 400);
            b.TryAcquire((BodyKind)rnd.Next(0, 3), id, rnd.Next(0, 100), out _);
            b.Release(rnd.Next(0, 400));
            b.TryAcquire(BodyKind.LooseObject, rnd.Next(0, 400), rnd.Next(0, 100), out _);
            // lurch loop over every dynamic root
            var acc = new Float3((float)Math.Sin(step * 0.05) * 3f, 0f, (float)Math.Cos(step * 0.03) * 4f);
            double sum = 0; for (int i = 0; i < mass.Length; i++) { var f = lurch.ForceOn(mass[i], acc); sum += f.X + f.Z; }
            return sum;
        }
    }
}
