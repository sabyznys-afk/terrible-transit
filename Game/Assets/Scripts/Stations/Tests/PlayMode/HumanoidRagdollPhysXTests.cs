using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>C02 stage 2: procedural 16-bone humanoid ragdoll on real PhysX (Physics.simulationMode = Script, Physics.Simulate). Executed 2026-12-11: 12 of 12 pass on PhysX PGS (see the MEASURED log lines).</summary>
    public class HumanoidRagdollPhysXTests
    {
        SimulationMode _oldMode; readonly List<GameObject> _spawned = new List<GameObject>(); const float Dt = 1f / 50f;

        [SetUp] public void SetUp() { _oldMode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; Physics.gravity = new Vector3(0, -9.81f, 0); }
        [TearDown] public void TearDown() { foreach (var g in _spawned) if (g) Object.DestroyImmediate(g); _spawned.Clear(); Physics.simulationMode = _oldMode; }

        static void Step(int n) { for (int i = 0; i < n; i++) Physics.Simulate(Dt); }

        /// <summary>For failure messages of the moving-platform tests: what an earlier test left standing above the floor along
        /// the platform's way, and the global physics settings that such a test could have changed.</summary>
        internal static string Surroundings()
        {
            Physics.SyncTransforms();
            var found = new List<string>();
            foreach (var c in Physics.OverlapBox(new Vector3(0f, 1.1f, 14f), new Vector3(4f, 1f, 18f)))
            {
                string path = c.name; for (var t = c.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                if (found.Count < 12) found.Add($"{c.gameObject.scene.name}:{path} at {c.bounds.center}");
            }
            return $" | in the way before the test: {(found.Count == 0 ? "nothing" : string.Join("; ", found))} | default layer ignores itself: {Physics.GetIgnoreLayerCollision(0, 0)}, contact offset {Physics.defaultContactOffset}, sleep threshold {Physics.sleepThreshold}, solver iterations {Physics.defaultSolverIterations}";
        }
        static int BodyCount() => Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        GameObject Floor() { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "floor"; g.transform.position = new Vector3(0, -0.5f, 0); g.transform.localScale = new Vector3(60, 1, 60); _spawned.Add(g); return g; }
        RagdollController Spawn(Vector3 pos, IBodyBudget budget = null, int id = int.MinValue)
        {
            var c = HumanoidRagdollBuilder.Build("ragdoll", pos, Quaternion.identity, null, budget, id); c.ExternalTick = true; _spawned.Add(c.gameObject); return c;
        }
        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        static float MaxSpeed(RagdollController c) { float m = 0; foreach (var b in c.Bones) m = Mathf.Max(m, b.Body.linearVelocity.magnitude); return m; }
        static float MaxJointExceed(RagdollController c)
        {
            float worst = float.NegativeInfinity;
            foreach (var b in c.Bones)
            {
                if (b.ParentIndex < 0) continue;
                var rel = Quaternion.Inverse(c.Bones[b.ParentIndex].Transform.rotation) * b.Transform.rotation;
                worst = Mathf.Max(worst, Quaternion.Angle(Quaternion.identity, rel) - b.Spec.MaxJointAngle);
            }
            return worst;      // <= 0 means every joint is inside its conservative limit bound
        }

        [Test] public void Rig_Has_All_Bones_Joints_And_About_75kg()
        {
            var c = Spawn(Vector3.zero);
            Assert.AreEqual(RagdollBones.All.Length, c.Bones.Count); Assert.AreEqual(16, c.Bones.Count);
            int joints = 0; foreach (var n in RagdollBones.All) { var b = c.Find(n); Assert.IsNotNull(b, n); Assert.IsNotNull(b.Body, n); Assert.IsNotNull(b.Collider, n); if (b.Joint != null) joints++; else Assert.AreEqual(RagdollBones.Pelvis, n); }
            Assert.AreEqual(15, joints);
            foreach (var b in c.Bones) if (b.Joint != null) { Assert.IsTrue(b.Joint.enableProjection, b.Name); Assert.GreaterOrEqual(b.Body.solverIterations, 10, b.Name); }
            Assert.AreEqual(HumanoidSpec.TargetTotalMassKg, c.TotalMass, 2f); Debug.Log($"C02 ragdoll rig (MEASURED): bones {c.Bones.Count}, joints {joints}, total mass {c.TotalMass:0.0} kg, worst adjacent mass ratio {HumanoidSpec.WorstMassRatio():0.0}");
            Assert.LessOrEqual(HumanoidSpec.WorstMassRatio(), HumanoidSpec.MaxAdjacentMassRatio);
            Assert.AreEqual(RagdollPhase.Animated, c.Phase); foreach (var b in c.Bones) Assert.IsTrue(b.Body.isKinematic, b.Name);
        }

        [Test] public void Knocked_Ragdoll_Falls_And_Comes_To_Rest_Without_NaN_Or_Explosion()
        {
            Floor(); var c = Spawn(Vector3.zero); Assert.IsTrue(c.Knock(new Vector3(150f, 0, 0))); Assert.AreEqual(RagdollPhase.Ragdoll, c.Phase);
            float maxSpeed = 0f; float minY = float.MaxValue;
            for (int i = 0; i < 500; i++)
            {
                Physics.Simulate(Dt); maxSpeed = Mathf.Max(maxSpeed, MaxSpeed(c));
                foreach (var b in c.Bones) { Assert.IsTrue(Finite(b.Transform.position), b.Name + " finite @" + i); minY = Mathf.Min(minY, b.Collider.bounds.min.y); }
            }
            Debug.Log($"C02 ragdoll fall (MEASURED): max bone speed {maxSpeed:0.00} m/s, lowest collider point {minY:0.000} m, final max speed {MaxSpeed(c):0.000} m/s, pelvis y {c.Pelvis.Transform.position.y:0.000}");
            Assert.Less(maxSpeed, 15f, "no explosion"); Assert.Greater(minY, -0.1f, "no bone below the floor"); Assert.Less(MaxSpeed(c), 0.5f, "came to rest");
            Assert.Less(c.Pelvis.Transform.position.y, 0.6f, "lies down");
        }

        [Test] public void Joint_Limits_Hold_During_A_Hard_Fall()
        {
            Floor(); var c = Spawn(Vector3.zero); c.Knock(new Vector3(0, 0, 900f)); float worst = float.NegativeInfinity;
            var perBone = new Dictionary<string, float>(); var over = new Dictionary<string, int>();
            for (int i = 0; i < 300; i++)
            {
                Physics.Simulate(Dt); worst = Mathf.Max(worst, MaxJointExceed(c));
                foreach (var b in c.Bones)
                {
                    if (b.ParentIndex < 0) continue;
                    float ex = Quaternion.Angle(Quaternion.identity, Quaternion.Inverse(c.Bones[b.ParentIndex].Transform.rotation) * b.Transform.rotation) - b.Spec.MaxJointAngle;
                    if (!perBone.ContainsKey(b.Name) || ex > perBone[b.Name]) perBone[b.Name] = ex;
                    if (ex > 15f) { over.TryGetValue(b.Name, out int k); over[b.Name] = k + 1; }
                }
            }
            foreach (var kv in perBone) if (kv.Value > 0f) Debug.Log($"C02 ragdoll joint diag: {kv.Key} worst excess {kv.Value:0.0} deg, steps over +15: {(over.TryGetValue(kv.Key, out int k2) ? k2 : 0)}/300");
            Debug.Log($"C02 ragdoll joint limits (MEASURED): worst excess over the conservative per-joint bound = {worst:0.0} deg (negative = inside)");
            Assert.Less(worst, 15f, "limb angles within limits + 15 deg tolerance");
        }

        int ThrowAtWall(bool ccd, int n, out int tunnelled)
        {
            tunnelled = 0; int blocked = 0; var rnd = new System.Random(5);
            for (int k = 0; k < n; k++)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = new Vector3(0, 2f, 3f); wall.transform.localScale = new Vector3(20f, 6f, 0.05f);
                var floor = Floor();
                var c = Spawn(Vector3.zero); c.Ccd = ccd;
                // a 60 kg crate at 20..50 m/s hits the pelvis: momentum transfer m*v becomes the knock impulse (harsher than any game throw)
                float speed = 20f + (float)rnd.NextDouble() * 30f; const float crateMass = 60f; c.Knock(new Vector3((float)rnd.NextDouble() * 200f - 100f, 0, crateMass * speed));
                float maxZ = float.MinValue; for (int i = 0; i < 100; i++) { Physics.Simulate(Dt); foreach (var b in c.Bones) maxZ = Mathf.Max(maxZ, b.Transform.position.z); }
                if (maxZ > 3.2f) tunnelled++; else blocked++;
                var dead = c.gameObject; _spawned.Remove(dead); Object.DestroyImmediate(dead); Object.DestroyImmediate(wall); Object.DestroyImmediate(floor); _spawned.Remove(floor);
            }
            return blocked;
        }

        [Test] public void Ragdoll_Hit_By_A_Crate_Impulse_Does_Not_Tunnel_A_Thin_Wall_With_ContinuousDynamic()
        {
            int blocked = ThrowAtWall(true, 20, out int tunnelled);
            Debug.Log($"C02 ragdoll wall (MEASURED, 20 hits, crate impulse 1200-3000 N*s on 75 kg, wall 0.05 m, step {Dt}): ContinuousDynamic tunnelled {tunnelled}, blocked {blocked}");
            Assert.AreEqual(0, tunnelled);
        }

        [Test] public void Discrete_Control_For_The_Ragdoll_Is_Reported_Not_Asserted()
        {
            int blocked = ThrowAtWall(false, 20, out int tunnelled);
            Debug.Log($"C02 ragdoll wall control (MEASURED): Discrete tunnelled {tunnelled}, blocked {blocked}"); Assert.AreEqual(20, tunnelled + blocked);
        }

        [Test] public void Recovery_Takes_Under_2s_Ends_Kinematic_And_Upright_With_Low_Pose_Error()
        {
            Floor(); var budget = new BodyBudget(); var c = Spawn(Vector3.zero, budget, 77);
            Assert.IsTrue(c.Knock(new Vector3(200f, 0, 100f))); Assert.AreEqual(1, budget.Count(BodyKind.ActivePassenger)); Assert.AreEqual(1, budget.DynamicRoots, "16 rigidbodies count as ONE dynamic root");
            Step(120); float lying = c.PoseError(); c.Recover(); Assert.AreEqual(RagdollPhase.Recovering, c.Phase); Assert.AreEqual(0, budget.DynamicRoots, "kinematic again: root released");
            float t = 0f; float mid = -1f;
            while (c.Phase == RagdollPhase.Recovering && t < 3f) { Physics.Simulate(Dt); c.Tick(Dt); t += Dt; if (mid < 0f && t >= 0.7f) mid = c.PoseError(); }
            Debug.Log($"C02 ragdoll recovery (MEASURED): lying pose error {lying:0.00} m, mid-blend {mid:0.00} m, recovered in {t:0.00} s, final pose error {c.PoseError():0.0000} m / {c.PoseAngleError():0.00} deg");
            Assert.Less(t, 2f); Assert.AreEqual(RagdollPhase.Animated, c.Phase); foreach (var b in c.Bones) Assert.IsTrue(b.Body.isKinematic, b.Name);
            Assert.Less(c.PoseError(), 0.02f); Assert.Less(c.PoseAngleError(), 2f); Assert.Greater(Vector3.Dot(c.Pelvis.Transform.up, Vector3.up), 0.99f, "upright");
            Assert.Greater(mid, c.PoseError(), "blend actually moved between lying and standing"); Assert.AreEqual(0, budget.DynamicRoots);
            Step(50); Assert.Less(c.PoseError(), 0.02f, "stays on the pose");
        }

        [Test] public void Fifty_Knock_Recover_Cycles_Are_Stable_And_Do_Not_Leak()
        {
            Floor(); var budget = new BodyBudget(); var c = Spawn(Vector3.zero, budget); int bodies = BodyCount(); int transforms = c.GetComponentsInChildren<Transform>().Length; Vector3 start = c.transform.position;
            for (int i = 0; i < 50; i++)
            {
                Assert.IsTrue(c.Knock(new Vector3((i % 2 == 0 ? 1 : -1) * 150f, 0, 0))); Step(60);
                foreach (var b in c.Bones) Assert.IsTrue(Finite(b.Transform.position), "cycle " + i);
                c.Recover(); int guard = 0; while (c.Phase == RagdollPhase.Recovering && guard++ < 200) { Physics.Simulate(Dt); c.Tick(Dt); }
                Assert.AreEqual(RagdollPhase.Animated, c.Phase, "cycle " + i); Assert.Less(c.PoseError(), 0.02f, "cycle " + i);
            }
            float drift = Vector3.Distance(start, c.transform.position);
            Debug.Log($"C02 ragdoll 50 cycles (MEASURED): root drift {drift:0.00} m, rigidbodies {BodyCount()} (before {bodies}), budget roots {budget.DynamicRoots}");
            Assert.AreEqual(bodies, BodyCount()); Assert.AreEqual(transforms, c.GetComponentsInChildren<Transform>().Length); Assert.AreEqual(0, budget.DynamicRoots); Assert.Less(drift, 5f);
        }

        [Test] public void Ragdoll_On_A_Decelerating_Platform_Slides_Further_When_Braking_Harder()
        {
            string around = Surroundings();
            float Slide(float decel, out float maxSpeed)
            {
                var plat = GameObject.CreatePrimitive(PrimitiveType.Cube); plat.transform.position = new Vector3(0, -0.25f, 0); plat.transform.localScale = new Vector3(6f, 0.5f, 120f);
                var prb = plat.AddComponent<Rigidbody>(); prb.useGravity = false; prb.mass = 5000f; prb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezeRotation;
                var c = Spawn(Vector3.zero); float v = 10f; prb.linearVelocity = new Vector3(0, 0, v); c.Knock(Vector3.zero, new Vector3(0, 0, v)); maxSpeed = 0f;
                Step(25); float z0 = c.Pelvis.Transform.position.z - plat.transform.position.z;
                for (int i = 0; i < 400; i++)
                {
                    v = Mathf.Max(0f, v - decel * Dt); prb.linearVelocity = new Vector3(0, 0, v); Physics.Simulate(Dt); maxSpeed = Mathf.Max(maxSpeed, MaxSpeed(c));
                    foreach (var b in c.Bones) { Assert.IsTrue(Finite(b.Transform.position)); if (b.Collider.bounds.min.y < -0.08f) Debug.Log($"C02 ragdoll platform diag: decel {decel} step {i} {b.Name} lowest {b.Collider.bounds.min.y:0.000} speed {b.Body.linearVelocity.magnitude:0.0}"); Assert.Greater(b.Collider.bounds.min.y, -0.15f, $"no bone through the platform: {b.Name}, decel {decel}, step {i}{around}"); }
                }
                float slide = (c.Pelvis.Transform.position.z - plat.transform.position.z) - z0;
                var dead = c.gameObject; _spawned.Remove(dead); Object.DestroyImmediate(dead); Object.DestroyImmediate(plat); return slide;
            }
            float gentle = Slide(2f, out float gs), hard = Slide(12f, out float hs);
            Debug.Log($"C02 ragdoll lurch (MEASURED, platform 10 m/s, mu 0.6 nominal): decel 2 -> pelvis slid {gentle:0.00} m (max bone speed {gs:0.0}); decel 12 -> slid {hard:0.00} m (max bone speed {hs:0.0})");
            Assert.Greater(hard, gentle, "harder braking slides further" + around); Assert.Greater(hard, 0.5f, "hard braking slides the body" + around); Assert.Less(hs, 30f);
        }

        [Test] public void Budget_Refusal_Leaves_The_Ragdoll_Animated_And_13th_Active_Is_Denied()
        {
            Floor(); var budget = new BodyBudget(); var list = new List<RagdollController>();
            for (int i = 0; i < 12; i++) { var c = Spawn(new Vector3(i * 2f, 0, 0), budget, i + 1); Assert.IsTrue(c.Knock(Vector3.zero)); list.Add(c); }
            var extra = Spawn(new Vector3(0, 0, 4f), budget, 99); Assert.IsFalse(extra.Knock(Vector3.zero)); Assert.AreEqual(RagdollPhase.Animated, extra.Phase); foreach (var b in extra.Bones) Assert.IsTrue(b.Body.isKinematic);
            Assert.AreEqual(12, budget.Count(BodyKind.ActivePassenger)); Assert.IsFalse(extra.Knock(new Vector3(float.NaN, 0, 0)));
            var first = list[0].gameObject; _spawned.Remove(first); Object.DestroyImmediate(first); Assert.AreEqual(11, budget.Count(BodyKind.ActivePassenger), "destroy releases the budget");
        }

        [Test] public void Destroy_Mid_Recovery_Leaves_No_Errors_Bodies_Or_Budget()
        {
            Floor(); var budget = new BodyBudget(); int before = BodyCount(); var c = Spawn(Vector3.zero, budget); c.Knock(new Vector3(100f, 0, 0)); Step(50); c.Recover(); for (int i = 0; i < 10; i++) { Physics.Simulate(Dt); c.Tick(Dt); }
            var go = c.gameObject; Object.DestroyImmediate(go); _spawned.Remove(go); Step(10);
            Assert.AreEqual(before, BodyCount()); Assert.AreEqual(0, budget.DynamicRoots); LogAssert.NoUnexpectedReceived();
            // also destroy while still dynamic
            var d = Spawn(new Vector3(3, 0, 0), budget); d.Knock(Vector3.zero); Step(5); Assert.AreEqual(1, budget.DynamicRoots); var go2 = d.gameObject; Object.DestroyImmediate(go2); _spawned.Remove(go2); Step(5);
            Assert.AreEqual(0, budget.DynamicRoots); Assert.AreEqual(before, BodyCount()); LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator Deferred_Destroy_Mid_Recovery_Leaves_No_Orphans()
        {
            Floor(); var budget = new BodyBudget(); int before = BodyCount(); var c = Spawn(Vector3.zero, budget); c.Knock(new Vector3(100f, 0, 0)); Step(40); c.Recover(); Step(5); c.Tick(Dt);
            var go = c.gameObject; _spawned.Remove(go); Object.Destroy(go); yield return null; Step(5); yield return null;
            Assert.AreEqual(before, BodyCount()); Assert.AreEqual(0, budget.DynamicRoots); LogAssert.NoUnexpectedReceived();
        }

        [Test] public void Twelve_Ragdolls_At_Once_Stay_Finite_And_Step_Time_Is_Logged()
        {
            Floor(); var budget = new BodyBudget(); var list = new List<RagdollController>(); var rnd = new System.Random(3);
            for (int i = 0; i < 12; i++) { var c = Spawn(new Vector3((i % 4) * 2.5f, 0, (i / 4) * 2.5f), budget, i + 1); Assert.IsTrue(c.Knock(new Vector3((float)rnd.NextDouble() * 300f - 150f, 0, (float)rnd.NextDouble() * 300f - 150f))); list.Add(c); }
            var sw = new Stopwatch(); double worstMs = 0, totalMs = 0; int n = 250;
            for (int i = 0; i < n; i++) { sw.Restart(); Physics.Simulate(Dt); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; totalMs += ms; worstMs = System.Math.Max(worstMs, ms); }
            float maxSpeed = 0f, minY = float.MaxValue; foreach (var c in list) { maxSpeed = Mathf.Max(maxSpeed, MaxSpeed(c)); foreach (var b in c.Bones) { Assert.IsTrue(Finite(b.Transform.position)); minY = Mathf.Min(minY, b.Collider.bounds.min.y); } }
            Debug.Log($"C02 ragdoll stress (MEASURED, Unity editor PlayMode, 12 ragdolls = 192 bodies/180 joints, {n} steps): mean {totalMs / n:0.00} ms/step, worst {worstMs:0.00} ms, final max speed {maxSpeed:0.00} m/s, lowest point {minY:0.000} m, budget roots {budget.DynamicRoots}");
            Assert.AreEqual(12, budget.DynamicRoots); Assert.Greater(minY, -0.15f); Assert.Less(totalMs / n, 100.0, "generous editor bound; the logged mean is the evidence");
        }
    }
}
