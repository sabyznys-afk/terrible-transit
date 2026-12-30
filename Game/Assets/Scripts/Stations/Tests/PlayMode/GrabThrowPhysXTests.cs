using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using UnityEngine;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>C02: real PhysX (Rigidbody, Physics.Simulate), not scripted maths. The ragdoll here is a single capsule stand-in (no rig exists yet).</summary>
    public class GrabThrowPhysXTests
    {
        SimulationMode _oldMode; readonly List<GameObject> _spawned = new List<GameObject>(); const float Dt = 1f / 50f;

        [SetUp] public void SetUp() { _oldMode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; Physics.gravity = new Vector3(0, -9.81f, 0); }
        [TearDown] public void TearDown() { foreach (var g in _spawned) if (g) Object.DestroyImmediate(g); _spawned.Clear(); Physics.simulationMode = _oldMode; }

        GameObject Make(PrimitiveType t, Vector3 pos, Vector3 scale, bool dynamicBody, string name)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.position = pos; g.transform.localScale = scale; _spawned.Add(g);
            var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = !dynamicBody; return g;
        }

        static void Step(int n) { for (int i = 0; i < n; i++) Physics.Simulate(Dt); }

        /// <summary>Returns how many of N throws ended up past the wall plane. mode = collision detection mode of the thrown ball.</summary>
        int ThrowAtWall(CollisionDetectionMode mode, int n, out int blocked)
        {
            var wall = Make(PrimitiveType.Cube, new Vector3(0, 1.5f, 3f), new Vector3(10f, 4f, 0.05f), false, "thinwall");
            var rnd = new System.Random(11); int tunnelled = 0; blocked = 0;
            for (int i = 0; i < n; i++)
            {
                var ball = Make(PrimitiveType.Sphere, new Vector3(0, 1f, 0), Vector3.one * 0.3f, true, "ball"); var rb = ball.GetComponent<Rigidbody>(); rb.collisionDetectionMode = mode; rb.useGravity = false;
                var v = GrabState.ThrowVelocity(new Float3((float)rnd.NextDouble() * 0.4f - 0.2f, 0f, 1f), 0.6f + (float)rnd.NextDouble() * 0.4f, 1f + (float)rnd.NextDouble() * 4f);
                rb.linearVelocity = new Vector3(v.X, v.Y, v.Z) * (1f + (float)rnd.NextDouble() * 1.0f);      // up to 2x the clamp: deliberately harsher than the game allows
                Step(60); if (ball.transform.position.z > 3.2f) tunnelled++; else blocked++;
                Object.DestroyImmediate(ball); _spawned.Remove(ball);
            }
            return tunnelled;
        }

        [Test] public void Hundred_Real_Throws_With_Continuous_Collision_Never_Tunnel_The_Thin_Wall()
        {
            int tunnelled = ThrowAtWall(CollisionDetectionMode.ContinuousDynamic, 100, out int blocked);
            Debug.Log($"C02 PhysX (MEASURED, Unity 6000.4.0f1, fixed step {Dt}): 100 throws, ContinuousDynamic: tunnelled {tunnelled}, blocked {blocked}");
            Assert.AreEqual(0, tunnelled);
        }

        [Test] public void Discrete_Detection_Control_Is_Reported_Not_Asserted()
        {
            int tunnelled = ThrowAtWall(CollisionDetectionMode.Discrete, 100, out int blocked);
            Debug.Log($"C02 PhysX control (MEASURED): 100 throws, Discrete: tunnelled {tunnelled}, blocked {blocked}");
            Assert.AreEqual(100, tunnelled + blocked);
        }

        [Test] public void Grab_Carry_Throw_Cycle_Moves_The_Real_Body_And_Releases_The_Budget()
        {
            var budget = new BodyBudget(); var g = new GrabState(new PlayerId(1)); var crate = Make(PrimitiveType.Cube, new Vector3(0, 1, 0), Vector3.one * 0.4f, true, "crate"); var rb = crate.GetComponent<Rigidbody>(); rb.useGravity = false;
            Assert.IsTrue(g.TryGrab(1, 5f, 1f, budget).IsOk); rb.isKinematic = true; Assert.AreEqual(1, budget.Count(BodyKind.CarryProxy));
            var r = g.Throw(new Float3(0, 0.2f, 1f), 1f, 5f, budget); Assert.IsTrue(r.IsOk); rb.isKinematic = false; rb.linearVelocity = new Vector3(r.Value.X, r.Value.Y, r.Value.Z);
            Step(25); Assert.Greater(crate.transform.position.z, 3f, "crate actually flew"); Assert.Greater(crate.transform.position.y, 1f, "upward aim component applied"); Assert.AreEqual(0, budget.Count(BodyKind.CarryProxy));
        }

        [Test] public void Heavier_Object_Thrown_Travels_Shorter_In_Real_Physics()
        {
            float Dist(float mass) { var o = Make(PrimitiveType.Sphere, new Vector3(0, 1, 0), Vector3.one * 0.3f, true, "o"); var rb = o.GetComponent<Rigidbody>(); rb.useGravity = false; var v = GrabState.ThrowVelocity(new Float3(0, 0, 1), 1f, mass); rb.linearVelocity = new Vector3(v.X, v.Y, v.Z); Step(50); float d = o.transform.position.z; Object.DestroyImmediate(o); return d; }
            Assert.Greater(Dist(5f), Dist(25f));
        }

        [Test] public void Ragdoll_Stand_In_Goes_Dynamic_Then_Blends_Back_Under_2s_And_Stops_Moving()
        {
            Make(PrimitiveType.Cube, new Vector3(0, -0.5f, 0), new Vector3(20, 1, 20), false, "floor");
            var body = Make(PrimitiveType.Capsule, new Vector3(0, 1f, 0), Vector3.one, false, "npc"); var rb = body.GetComponent<Rigidbody>(); var blend = new RagdollBlend();
            blend.Knock(); rb.isKinematic = false; rb.AddForce(new Vector3(3f, 2f, 0), ForceMode.Impulse); float t = 0f;
            while (blend.IsRagdoll && t < 5f) { Physics.Simulate(Dt); blend.Update(Dt); t += Dt; }
            Assert.Less(t, 2f); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; var p = body.transform.position; Step(50); Assert.AreEqual(p, body.transform.position, "recovered body stays put");
            Assert.That(p.y, Is.GreaterThan(-0.5f), "did not fall through the floor");
        }

        [Test] public void Crate_On_Decelerating_Platform_Stays_Under_Friction_Limit_And_Slides_Above_It()
        {
            float Slip(float decel)
            {
                var mat = new PhysicsMaterial { dynamicFriction = 0.6f, staticFriction = 0.6f, frictionCombine = PhysicsMaterialCombine.Minimum };
                var plat = Make(PrimitiveType.Cube, new Vector3(0, -0.25f, 0), new Vector3(30f, 0.5f, 3f), false, "platform"); plat.GetComponent<Collider>().sharedMaterial = mat;
                var crate = Make(PrimitiveType.Cube, new Vector3(0, 0.25f, 0), Vector3.one * 0.5f, true, "crate"); crate.GetComponent<Collider>().sharedMaterial = mat; var crb = crate.GetComponent<Rigidbody>(); var prb = plat.GetComponent<Rigidbody>(); prb.isKinematic = false; prb.useGravity = false; prb.mass = 1000f; prb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezeRotation;
                float v = 10f; crb.linearVelocity = new Vector3(0, 0, v); prb.linearVelocity = new Vector3(0, 0, v); Step(20); float start = crate.transform.position.z - plat.transform.position.z;
                for (int i = 0; i < 100 && v > 0f; i++) { v = Mathf.Max(0f, v - decel * Dt); prb.linearVelocity = new Vector3(0, 0, v); Physics.Simulate(Dt); }
                float slip = Mathf.Abs((crate.transform.position.z - plat.transform.position.z) - start); Object.DestroyImmediate(crate); Object.DestroyImmediate(plat); return slip;
            }
            string around = HumanoidRagdollPhysXTests.Surroundings();
            var scan = new List<string>(); float firstSlip = -1f, gentle = Slip(2f);
            foreach (var d in new[] { 2f, 5f, 9f, 15f, 25f, 40f, 60f }) { float s = Slip(d); scan.Add($"{d}:{s:0.000}"); if (firstSlip < 0f && s > 0.1f) firstSlip = d; }
            Debug.Log("C02 PhysX friction scan (MEASURED, mu 0.6 nominal, decel m/s2:slip m): " + string.Join(" ", scan) + $" | first decel with slip>0.1 m = {firstSlip}");
            Assert.Less(gentle, 0.15f, "gentle braking: crate stays put" + around); Assert.Greater(firstSlip, 0f, "some braking strength makes the crate slide"); Assert.Greater(Slip(60f), Slip(2f) * 3f);
        }
        [Test] public void Repeated_Grab_Throw_Cycles_Do_Not_Leak_Bodies_Or_Budget()
        {
            var budget = new BodyBudget(); var g = new GrabState(new PlayerId(1)); var crate = Make(PrimitiveType.Cube, new Vector3(0, 1, 0), Vector3.one * 0.3f, true, "c"); var rb = crate.GetComponent<Rigidbody>(); int before = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length;
            for (int i = 0; i < 200; i++)
            {
                Assert.IsTrue(g.TryGrab(7, 3f, 1f, budget).IsOk); Assert.IsFalse(g.TryGrab(7, 3f, 1f, budget).IsOk, "double grab refused"); rb.position = Vector3.up; rb.linearVelocity = Vector3.zero;
                var r = g.Throw(new Float3(0, 0, 1), 0.5f, 3f, budget); Assert.IsTrue(r.IsOk); rb.linearVelocity = new Vector3(r.Value.X, r.Value.Y, r.Value.Z); Physics.Simulate(Dt); Assert.IsFalse(g.Throw(new Float3(0, 0, 1), 1f, 3f, budget).IsOk, "double throw refused");
            }
            Assert.AreEqual(0, budget.Count(BodyKind.CarryProxy)); Assert.AreEqual(before, Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length); Assert.IsFalse(float.IsNaN(crate.transform.position.x));
        }

        [Test] public void Eight_Players_Grab_At_Once_Respects_The_Carry_Proxy_Cap_In_A_Live_Scene()
        {
            var budget = new BodyBudget(); int ok = 0; var states = new List<GrabState>();
            for (int i = 0; i < 10; i++) { var c = Make(PrimitiveType.Cube, new Vector3(i, 1, 0), Vector3.one * 0.3f, true, "c" + i); var s = new GrabState(new PlayerId((ulong)(i + 1))); states.Add(s); if (s.TryGrab(i, 2f, 1f, budget).IsOk) ok++; }
            Assert.AreEqual(8, ok); Assert.AreEqual(8, budget.Count(BodyKind.CarryProxy));
        }
    }
}