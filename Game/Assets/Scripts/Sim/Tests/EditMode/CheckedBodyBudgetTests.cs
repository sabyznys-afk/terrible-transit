using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>B04: the runtime invariant check (CheckedBodyBudget) fires on a broken budget and never fires during a seeded churn soak.</summary>
    public class CheckedBodyBudgetTests
    {
        [TestCase(11)] [TestCase(12)] [TestCase(13)]
        public void Seeded_Churn_Soak_Never_Exceeds_60_Dynamic_Roots(int seed)
        {
            var b = new CheckedBodyBudget(); var rnd = new System.Random(seed); int violations = 0, demotions = 0;
            b.InvariantViolated += (op, roots) => violations++; b.Demoted += (id, k) => demotions++;
            const int Steps = 200_000;
            for (int s = 0; s < Steps; s++)
            {
                int id = rnd.Next(0, 300);
                switch (rnd.Next(6))
                {
                    case 0: case 1: b.TryAcquire((BodyKind)rnd.Next(0, 3), id, rnd.Next(0, 100), out _); break;
                    case 2: case 3: b.TryPromoteToActive(id); break;
                    case 4: b.Demote(id); break;
                    default: b.Release(id); break;
                }
                Assert.LessOrEqual(b.DynamicRoots, 60, "step " + s);
            }
            Debug.Log($"B04 checked soak seed {seed}: {Steps} steps, {b.Checks} checks, max dynamic roots {b.MaxDynamicRootsSeen}, demotions {demotions}");
            Assert.AreEqual(Steps, b.Checks, "every operation was checked");
            Assert.AreEqual(0, violations); Assert.AreEqual(0, b.InvariantViolations);
            Assert.LessOrEqual(b.MaxDynamicRootsSeen, 60);
            Assert.AreEqual(60, BodyBudgetLimits.Total, "cap under test is 60");
            Assert.Greater(b.MaxDynamicRootsSeen, 40, "soak actually pushed the budget near its cap");
            Assert.Greater(demotions, 0, "soak actually hit the per-kind caps");
        }

        [Test] public void Broken_Budget_Is_Counted_And_Raised()
        {
            var b = new CheckedBodyBudget(new LeakyBudget()); string seenOp = null; int seenRoots = 0;
            b.InvariantViolated += (op, roots) => { seenOp = op; seenRoots = roots; };
            for (int i = 0; i < BodyBudgetLimits.LooseObject; i++) b.TryAcquire(BodyKind.LooseObject, i, 1, out _);
            for (int i = 0; i < BodyBudgetLimits.CarryProxy; i++) b.TryAcquire(BodyKind.CarryProxy, 100 + i, 1, out _);
            for (int i = 0; i < BodyBudgetLimits.ActivePassenger; i++) b.TryPromoteToActive(200 + i);
            Assert.AreEqual(60, b.DynamicRoots);
            Assert.AreEqual(0, b.InvariantViolations, "60 is allowed");
            LogAssert.Expect(LogType.Assert, new Regex("BodyBudget invariant broken after TryPromoteToActive"));
            b.TryPromoteToActive(999);
            Assert.AreEqual(1, b.InvariantViolations); Assert.AreEqual("TryPromoteToActive", seenOp); Assert.AreEqual(61, seenRoots);
        }

        // Deliberately broken budget: tracks per-kind counts but enforces no caps. Only for the fault-injection test.
        sealed class LeakyBudget : IBodyBudget
        {
            readonly int[] _n = new int[3];
            public event Action<int, BodyKind> Demoted { add { } remove { } }
            public int DynamicRoots => _n[0] + _n[1] + _n[2];
            public int Count(BodyKind kind) => _n[(int)kind];
            public bool IsDynamic(int bodyId) => false;
            public bool TryAcquire(BodyKind kind, int bodyId, int priority, out int evictedBodyId) { evictedBodyId = -1; _n[(int)kind]++; return true; }
            public void Release(int bodyId) { }
            public bool TryPromoteToActive(int passengerId) => TryAcquire(BodyKind.ActivePassenger, passengerId, 0, out _);
            public void Demote(int passengerId) { }
        }
    }
}
