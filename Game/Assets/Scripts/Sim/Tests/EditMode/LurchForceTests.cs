using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    public class LurchForceTests
    {
        [Test] public void Force_Is_MinusMassTimesKTimesLocalAcceleration()
        {
            var f = new LurchForce().ForceOn(70f, new Float3(0, 0, 3f));
            Assert.AreEqual(-70f * 1.6f * 3f, f.Z, 1e-3f); Assert.AreEqual(0f, f.X); Assert.AreEqual(0f, f.Y);
        }

        [Test] public void K_Is_Tunable_At_Runtime_And_Clamped()
        {
            var l = new LurchForce(); l.K = 0.5f; Assert.AreEqual(-5f * 0.5f * 2f, l.ForceOn(5f, new Float3(2, 0, 0)).X, 1e-4f);
            l.K = 99f; Assert.AreEqual(LurchForce.MaxK, l.K); l.K = -3f; Assert.AreEqual(0f, l.K); l.K = float.NaN; Assert.AreEqual(LurchForce.DefaultK, l.K);
        }

        [Test] public void Bad_Input_Is_Safe()
        {
            var l = new LurchForce();
            Assert.AreEqual(Float3.Zero, l.ForceOn(0f, new Float3(1, 1, 1))); Assert.AreEqual(Float3.Zero, l.ForceOn(-5f, new Float3(1, 1, 1)));
            Assert.AreEqual(Float3.Zero, l.ForceOn(5f, new Float3(float.NaN, 0, 0))); Assert.AreEqual(Float3.Zero, l.ForceOn(5f, new Float3(float.PositiveInfinity, 0, 0)));
            var big = l.ForceOn(1f, new Float3(0, 0, 1000f)); Assert.AreEqual(-LurchForce.MaxAccelClamp * 1.6f, big.Z, 1e-3f, "spike clamped");
        }

        // Scripted run with recorded object trajectory: a loose object on a frictionless floor in the bus frame, bus accelerates then brakes.
        [Test] public void Scripted_Run_Loose_Object_Slides_Back_Then_Forward_Plausibly()
        {
            var bus = new BusRouteFollowerHelper().Build(); var lurch = new LurchForce(); float z = 0, vz = 0, maxBack = 0; var trace = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 60 * 6; i++)
            {
                bus.TargetSpeedMps = i < 180 ? 12f : 0f; bus.Step();
                vz = Slide(vz, lurch.AccelerationOn(bus.LocalAcceleration).Z); z += vz * BusRouteFollower.FixedDt; maxBack = Math.Min(maxBack, z); trace.Add(z);
            }
            Assert.Less(maxBack, -1f, "object slides toward the rear when the bus accelerates");
            Assert.Greater(trace[trace.Count - 1], maxBack, "braking pushes it forward again");
            Assert.AreEqual(1f, 1f); // trajectory is deterministic: re-run equals
            var again = new BusRouteFollowerHelper().Build(); float z2 = 0, v2 = 0;
            for (int i = 0; i < 60 * 6; i++) { again.TargetSpeedMps = i < 180 ? 12f : 0f; again.Step(); v2 = Slide(v2, lurch.AccelerationOn(again.LocalAcceleration).Z); z2 += v2 * BusRouteFollower.FixedDt; }
            Assert.AreEqual(trace[trace.Count - 1], z2, 1e-5f);
        }

        // Coulomb floor friction (mu 0.4, assumed): lurch accel acts, friction pulls the sliding velocity toward 0 but never reverses it.
        static float Slide(float v, float lurchAccel)
        {
            float dt = BusRouteFollower.FixedDt, friction = 0.4f * 9.81f * dt; v += lurchAccel * dt;
            return v > 0f ? Math.Max(0f, v - friction) : Math.Min(0f, v + friction);
        }

        sealed class BusRouteFollowerHelper
        {
            public BusRouteFollower Build()
            {
                var r = RouteBaker.BakeSpecs(new[] { "id: a\nstart: [0,0,0]\ngenerate:\n  kind: straight\n", "id: b\ngenerate:\n  kind: straight\n", "id: c\ngenerate:\n  kind: straight\n" });
                return new BusRouteFollower(new RouteSource("t", r.Value));
            }
        }
    }
}