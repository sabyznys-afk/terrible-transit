using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TerribleTransit.Sim
{
    public struct BenchResult
    {
        public int Bodies, Steps;
        public double MeanMs, P95Ms, MaxMs;
        public float MaxJitterCm;       // largest |second difference| of a body's bus-local position in the judged part of the cruise (DR-0002)
        public float CruiseJitterCm;    // the same over the whole cruise, including the pile relaxing after acceleration (information only)
        public float MaxSlideCm;        // largest bus-local displacement of any body during the whole run (information only)
    }

    /// <summary>
    /// B01 spike (S-02): N dynamic bodies on a kinematic bus that drives with accelerations and turns.
    /// Measures host physics cost per step and bus-local jitter. Results are MEASURED on the machine that runs it.
    /// </summary>
    public static class BusLocalPhysicsBench
    {
        public const float Dt = 1f / 60f;
        /// <summary>Script in steps: accelerate, cruise (constant velocity, straight), brake and turn. Jitter is judged
        /// from 5 s into the cruise (DR-0002); acceleration relaxing out of the pile is not jitter.</summary>
        public const int CruiseFrom = 200, JudgeFrom = CruiseFrom + 300, BrakeFrom = 800, DefaultSteps = 1000;

        public static BenchResult Run(int bodies, int steps = DefaultSteps, int seed = 12345)
        {
            // its own physics scene, so that what other code did in the default one cannot change the result (DR-0003)
            var scene = SceneManager.CreateScene("Bench" + System.Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var physics = scene.GetPhysicsScene();
            var root = new GameObject("BenchBus"); SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                var bus = new GameObject("Bus"); bus.transform.SetParent(root.transform);
                var rb = bus.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
                // floor + walls as colliders on the kinematic bus (bus-local frame)
                AddBox(bus.transform, new Vector3(0, -0.1f, 0), new Vector3(3f, 0.2f, 12f));
                AddBox(bus.transform, new Vector3(-1.6f, 1f, 0), new Vector3(0.2f, 2f, 12f));
                AddBox(bus.transform, new Vector3(1.6f, 1f, 0), new Vector3(0.2f, 2f, 12f));
                AddBox(bus.transform, new Vector3(0, 1f, -6.1f), new Vector3(3f, 2f, 0.2f));
                AddBox(bus.transform, new Vector3(0, 1f, 6.1f), new Vector3(3f, 2f, 0.2f));
                AddBox(bus.transform, new Vector3(0, 2.1f, 0), new Vector3(3f, 0.2f, 12f));

                var rnd = new System.Random(seed); var list = new Rigidbody[bodies]; var local0 = new Vector3[bodies];
                for (int i = 0; i < bodies; i++)
                {
                    var go = i % 3 == 0 ? GameObject.CreatePrimitive(PrimitiveType.Capsule) : GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.transform.SetParent(root.transform);
                    float x = -1.2f + 2.4f * (float)rnd.NextDouble(), z = -5.4f + 10.8f * (float)rnd.NextDouble();
                    go.transform.position = new Vector3(x, 0.6f + 0.35f * (i % 4), z);
                    go.transform.localScale = i % 3 == 0 ? new Vector3(0.5f, 0.8f, 0.5f) : Vector3.one * 0.4f;
                    var b = go.AddComponent<Rigidbody>(); b.mass = i % 3 == 0 ? 70f : 5f; b.interpolation = RigidbodyInterpolation.None;
                    b.linearDamping = 0.05f; b.angularDamping = 0.2f; list[i] = b;
                }
                // warm-up: settle on a stationary bus (not timed)
                for (int i = 0; i < 180; i++) physics.Simulate(Dt);
                for (int i = 0; i < bodies; i++) local0[i] = bus.transform.InverseTransformPoint(list[i].position);

                var times = new double[steps]; var sw = new Stopwatch(); float maxJit = 0, maxCruise = 0, maxSlide = 0;
                var prevLocal = new Vector3[bodies]; var prev2Local = new Vector3[bodies];
                Vector3 pos = Vector3.zero; float speed = 0; float yaw = 0;
                for (int s = 0; s < steps; s++)
                {
                    float accel = s < CruiseFrom ? 3f : (s < BrakeFrom ? 0f : -4f); float yawRate = s >= BrakeFrom + 50 ? 0.5f : 0f;
                    speed = Mathf.Max(0f, speed + accel * Dt); yaw += yawRate * Dt;
                    pos += Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * Vector3.forward * (speed * Dt);
                    rb.MovePosition(pos); rb.MoveRotation(Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
                    sw.Restart(); physics.Simulate(Dt); sw.Stop(); times[s] = sw.Elapsed.TotalMilliseconds;
                    for (int i = 0; i < bodies; i++)
                    {
                        var l = bus.transform.InverseTransformPoint(list[i].position);
                        maxSlide = Mathf.Max(maxSlide, (l - local0[i]).magnitude);
                        if (s >= CruiseFrom + 2 && s < BrakeFrom)
                        {
                            float j = (l - 2f * prevLocal[i] + prev2Local[i]).magnitude;
                            maxCruise = Mathf.Max(maxCruise, j);
                            if (s >= JudgeFrom) maxJit = Mathf.Max(maxJit, j);
                        }
                        prev2Local[i] = prevLocal[i]; prevLocal[i] = l;
                    }
                }
                System.Array.Sort(times);
                double sum = 0; foreach (var t in times) sum += t;
                return new BenchResult { Bodies = bodies, Steps = steps, MeanMs = sum / steps, P95Ms = times[(int)(steps * 0.95) - 1], MaxMs = times[steps - 1],
                    MaxJitterCm = maxJit * 100f, CruiseJitterCm = maxCruise * 100f, MaxSlideCm = maxSlide * 100f };
            }
            finally { Object.DestroyImmediate(root); SceneManager.UnloadSceneAsync(scene); }
        }

        static void AddBox(Transform parent, Vector3 center, Vector3 size)
        {
            var c = new GameObject("Wall").AddComponent<BoxCollider>(); c.transform.SetParent(parent, false); c.center = center; c.size = size;
        }
    }
}