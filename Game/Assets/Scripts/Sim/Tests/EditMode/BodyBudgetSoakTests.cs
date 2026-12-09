using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>B04: the production BodyBudget under a SIMULATED hour (216,000 ticks at 60 Hz) of random promote/demote/release traffic.</summary>
    public class BodyBudgetSoakTests
    {
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void Soak_1h_Never_Exceeds_60_Roots_Or_Per_Kind_Caps(int seed)
        {
            var b = new BodyBudget(); var rnd = new Random(seed); int demotions = 0; b.Demoted += (id, k) => demotions++;
            var held = new HashSet<int>(); long maxRoots = 0; const int Ticks = 60 * 60 * 60;
            for (int t = 0; t < Ticks; t++)
            {
                for (int op = 0; op < 3; op++)
                {
                    int id = rnd.Next(0, 400); var kind = (BodyKind)rnd.Next(0, 3);
                    switch (rnd.Next(5))
                    {
                        case 0: case 1: case 2: b.TryAcquire(kind, id, rnd.Next(0, 100), out _); break;
                        case 3: b.Release(id); break;
                        default: b.TryPromoteToActive(id); break;
                    }
                }
                if (b.DynamicRoots > BodyBudgetLimits.Total || b.Count(BodyKind.ActivePassenger) > BodyBudgetLimits.ActivePassenger ||
                    b.Count(BodyKind.LooseObject) > BodyBudgetLimits.LooseObject || b.Count(BodyKind.CarryProxy) > BodyBudgetLimits.CarryProxy ||
                    b.DynamicRoots != b.Count(BodyKind.ActivePassenger) + b.Count(BodyKind.LooseObject) + b.Count(BodyKind.CarryProxy))
                    Assert.Fail($"invariant broken at tick {t}: roots={b.DynamicRoots}");
                maxRoots = Math.Max(maxRoots, b.DynamicRoots);
            }
            UnityEngine.Debug.Log($"B04 soak seed {seed}: {Ticks} ticks, max dynamic roots {maxRoots}, demotions {demotions}");
            Assert.LessOrEqual(maxRoots, 60); Assert.Greater(demotions, 0, "the soak actually hit the caps");
        }
    }
}