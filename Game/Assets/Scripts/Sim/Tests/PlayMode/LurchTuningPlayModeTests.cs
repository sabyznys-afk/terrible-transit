using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>B03: k is tunable at runtime through LurchTuning (console path) and the force on a real Rigidbody scales with k.</summary>
    public class LurchTuningPlayModeTests
    {
        SimulationMode _mode;

        [SetUp] public void SetUp() { LurchTuning.Reset(); _mode = Physics.simulationMode; }
        [TearDown] public void TearDown() { LurchTuning.Reset(); Physics.simulationMode = _mode; }

        [Test] public void Default_K_Is_1_6()
        {
            Assert.AreEqual(1.6f, LurchForce.DefaultK, 1e-6f);
            Assert.AreEqual(1.6f, new LurchForce().K, 1e-6f);
            Assert.AreEqual(1.6f, LurchTuning.K, 1e-6f);
        }

        [Test] public void Console_Sets_Resets_And_Rejects_Garbage()
        {
            float seen = -1f; System.Action<float> h = k => seen = k; LurchTuning.Changed += h;
            try
            {
                Assert.IsTrue(LurchTuning.TryConsole("lurch.k 2.5")); Assert.AreEqual(2.5f, LurchTuning.K, 1e-6f); Assert.AreEqual(2.5f, seen, 1e-6f);
                Assert.IsTrue(LurchTuning.TryConsole("lurch.k=99")); Assert.AreEqual(LurchForce.MaxK, LurchTuning.K, 1e-6f);
                Assert.IsFalse(LurchTuning.TryConsole("lurch.k abc")); Assert.IsFalse(LurchTuning.TryConsole("lurch.k NaN"));
                Assert.IsFalse(LurchTuning.TryConsole("other 1")); Assert.IsFalse(LurchTuning.TryConsole(null));
                Assert.AreEqual(LurchForce.MaxK, LurchTuning.K, 1e-6f, "rejected commands leave k unchanged");
                Assert.IsTrue(LurchTuning.TryConsole("lurch.k reset")); Assert.AreEqual(LurchForce.DefaultK, LurchTuning.K, 1e-6f);
            }
            finally { LurchTuning.Changed -= h; }
        }

        [UnityTest] public IEnumerator Rigidbody_Velocity_Scales_With_K_Set_At_Runtime()
        {
            var accel = new Float3(0f, 0f, 3f); const int Steps = 30;
            float vDefault = Drive(accel, Steps);
            yield return null;
            Assert.IsTrue(LurchTuning.TryConsole("lurch.k 3.2"));
            float vDouble = Drive(accel, Steps);
            yield return null;
            Assert.IsTrue(LurchTuning.TryConsole("lurch.k 0"));
            float vZero = Drive(accel, Steps);

            float expected = -LurchForce.DefaultK * 3f * Time.fixedDeltaTime * Steps;   // v = F/m * dt * n, F = -m k a
            Assert.AreEqual(expected, vDefault, Mathf.Abs(expected) * 0.02f, "default k = 1.6 drives the body");
            Assert.AreEqual(2f, vDouble / vDefault, 0.02f, "doubling k doubles the response");
            Assert.AreEqual(0f, vZero, 1e-4f, "k = 0 disables lurch");
        }

        // Runs a fresh frictionless, gravity-free body under the shared lurch force; returns its final Z velocity (m/s).
        static float Drive(Float3 localAccel, int steps)
        {
            Physics.simulationMode = SimulationMode.Script;
            var go = new GameObject("LurchProbe"); go.transform.position = new Vector3(0f, 1000f, 0f);
            var rb = go.AddComponent<Rigidbody>(); rb.useGravity = false; rb.mass = 5f; rb.linearDamping = 0f; rb.angularDamping = 0f;
            try
            {
                for (int i = 0; i < steps; i++)
                {
                    var f = LurchTuning.Shared.ForceOn(rb.mass, localAccel);
                    rb.AddForce(new Vector3(f.X, f.Y, f.Z), ForceMode.Force);
                    Physics.Simulate(Time.fixedDeltaTime);
                }
                return rb.linearVelocity.z;
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
