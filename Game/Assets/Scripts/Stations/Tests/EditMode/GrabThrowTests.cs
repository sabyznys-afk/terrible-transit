using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Stations.Tests
{
    public class GrabThrowTests
    {
        [Test] public void Grab_Carry_Throw_Cycle_Releases_Budget()
        {
            var budget = new BodyBudget(); var g = new GrabState(new PlayerId(1));
            Assert.IsTrue(g.TryGrab(10, 5f, 1.0f, budget).IsOk); Assert.IsTrue(g.IsCarrying); Assert.AreEqual(1, budget.Count(BodyKind.CarryProxy));
            var t = g.Throw(new Float3(0, 0.3f, 1f), 1f, 5f, budget); Assert.IsTrue(t.IsOk); Assert.IsFalse(g.IsCarrying); Assert.AreEqual(0, budget.Count(BodyKind.CarryProxy));
            Assert.Greater(t.Value.Z, 8f);
        }

        [Test] public void Grab_Rules_Distance_Mass_State_Player()
        {
            var g = new GrabState(new PlayerId(1));
            Assert.AreEqual(ErrorCode.Denied, g.TryGrab(1, 5f, 3f).Code); Assert.AreEqual(ErrorCode.Denied, g.TryGrab(1, 5f, float.NaN).Code);
            Assert.AreEqual(ErrorCode.Denied, g.TryGrab(1, 99f, 1f).Code); Assert.AreEqual(ErrorCode.Denied, g.TryGrab(1, 0f, 1f).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, g.TryGrab(-1, 5f, 1f).Code);
            Assert.IsTrue(g.TryGrab(1, 5f, 1f).IsOk); Assert.AreEqual(ErrorCode.InvalidState, g.TryGrab(2, 5f, 1f).Code);
            Assert.AreEqual(ErrorCode.Denied, new GrabState(PlayerId.None).TryGrab(1, 5f, 1f).Code);
            Assert.AreEqual(ErrorCode.InvalidState, new GrabState(new PlayerId(2)).Drop().Code); Assert.AreEqual(ErrorCode.InvalidState, new GrabState(new PlayerId(2)).Throw(new Float3(0, 0, 1), 1f, 5f).Code);
        }

        [Test] public void Carry_Proxy_Budget_Of_8_Is_Enforced()
        {
            var budget = new BodyBudget(); int ok = 0, denied = 0;
            for (int i = 0; i < 10; i++) { var r = new GrabState(new PlayerId((ulong)(i + 1))).TryGrab(100 + i, 5f, 1f, budget); if (r.IsOk) ok++; else if (r.Code == ErrorCode.QuotaExceeded) denied++; }
            Assert.AreEqual(BodyBudgetLimits.CarryProxy, ok); Assert.AreEqual(2, denied);
        }

        [Test] public void Drop_Releases_And_Allows_New_Grab()
        {
            var budget = new BodyBudget(); var g = new GrabState(new PlayerId(1)); g.TryGrab(1, 5f, 1f, budget); Assert.IsTrue(g.Drop(budget).IsOk); Assert.AreEqual(0, budget.Count(BodyKind.CarryProxy)); Assert.IsTrue(g.TryGrab(2, 5f, 1f, budget).IsOk);
        }

        [TestCase(0f, 5f)] [TestCase(0.5f, 5f)] [TestCase(1f, 5f)] [TestCase(1f, 25f)] [TestCase(1f, 1f)] [TestCase(5f, 5f)] [TestCase(-1f, 5f)]
        public void Throw_Speed_Is_Bounded_And_Heavier_Goes_Slower(float charge, float mass)
        {
            var v = GrabState.ThrowVelocity(new Float3(0, 0, 1), charge, mass); float sp = (float)Math.Sqrt(v.SqrMagnitude);
            Assert.GreaterOrEqual(sp, 0f); Assert.LessOrEqual(sp, GrabState.MaxThrowSpeed + 1e-4f);
            if (mass > 5f) Assert.Less(sp, (float)Math.Sqrt(GrabState.ThrowVelocity(new Float3(0, 0, 1), charge, 5f).SqrMagnitude) + 1e-4f);
        }

        [Test] public void Throw_Bad_Input_Is_Safe()
        {
            Assert.AreEqual(Float3.Zero, GrabState.ThrowVelocity(Float3.Zero, 1f, 5f)); Assert.AreEqual(Float3.Zero, GrabState.ThrowVelocity(new Float3(0, 0, 1), 1f, 0f));
            Assert.AreEqual(Float3.Zero, GrabState.ThrowVelocity(new Float3(float.NaN, 0, 1), 1f, 5f));
            var g = new GrabState(new PlayerId(1)); g.TryGrab(1, 5f, 1f); Assert.AreEqual(ErrorCode.InvalidArgument, g.Throw(Float3.Zero, 1f, 5f).Code); Assert.IsTrue(g.IsCarrying, "failed throw keeps the object");
        }

        [Test] public void Hundred_Throws_Never_Tunnel_Through_A_Thin_Wall()
        {
            var rnd = new Random(3); int tunnelled = 0;
            for (int i = 0; i < 100; i++)
            {
                var v = GrabState.ThrowVelocity(new Float3((float)rnd.NextDouble() - 0.5f, 0.2f, 1f), (float)rnd.NextDouble(), 1f + (float)rnd.NextDouble() * 24f);
                var a = new Float3(0, 1, 0); float dt = 1f / 60f; bool wallHit = false, passedWithoutHit = false; float wallZ = 3f;
                for (int s = 0; s < 120; s++)
                {
                    var b = a + v * dt; bool crosses = SweptHit.CrossesWallZ(a, b, 0.15f, wallZ, 0.05f);
                    if (crosses) { wallHit = true; break; }
                    if (a.Z < wallZ && b.Z > wallZ + 0.025f) passedWithoutHit = true; a = b;
                }
                if (passedWithoutHit && !wallHit) tunnelled++;
            }
            Assert.AreEqual(0, tunnelled);
        }

        [Test] public void Ragdoll_Blends_Back_In_Under_2_Seconds()
        {
            var r = new RagdollBlend(); Assert.IsFalse(r.IsRagdoll); r.Knock(); Assert.IsTrue(r.IsRagdoll); float t = 0; while (r.IsRagdoll && t < 5f) { r.Update(1f / 60f); t += 1f / 60f; }
            Assert.Less(t, 2f); Assert.AreEqual(0f, r.Weight); r.Update(-1f); Assert.AreEqual(0f, r.Weight);
        }
    }
}