using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>
    /// B04: a simulated hour of shifts in which the game's own PassengerCrowd throws real PhysX ragdolls (SkeletonRagdoll) through the
    /// shift's body budget. Frames have a fixed length and physics is stepped by hand, so the run does not depend on the machine.
    /// Every frame the rigid bodies really in the scene are counted against the budget. Every third shift the budget is nearly filled
    /// by stand-in claims, so that the cap itself refuses ragdolls. Active passengers of the simulation have no rigid body in the game.
    /// </summary>
    public class BodyBudgetRagdollSoakPlayModeTests
    {
        const float SoakSeconds = 3600f, ShiftSeconds = 360f, Frame = 0.2f, PhysicsStep = 0.02f;
        const float StopSpacing = 300f, Cycle = 40f, Dwell = 20f;
        const int StandInCarry = BodyBudgetLimits.CarryProxy, StandInLoose = BodyBudgetLimits.LooseObject - 1, StandInIdBase = 5000000;
        static readonly float[] Stops = Enumerable.Range(1, 9).Select(i => i * StopSpacing).ToArray();
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid" };

        Scene _scene; float _capture, _scale;

        [SetUp] public void SetUp()
        {
            _capture = Time.captureDeltaTime; _scale = Time.timeScale;
            Time.captureDeltaTime = Frame; Time.timeScale = 1f;
            _scene = SceneManager.CreateScene("BudgetSoak", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.captureDeltaTime = _capture; Time.timeScale = _scale;
            yield return SceneManager.UnloadSceneAsync(_scene);
        }

        static GameObject Load(string path)
        {
            var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(g, path); return g;
        }

        static Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, Stops[Mathf.Clamp(stop, 0, Stops.Length - 1)] - place), Quaternion.identity);

        // dwell at a stop, then drive to the next one with a smooth speed profile
        static void BusAt(float t, out float distance, out float speed)
        {
            int leg = (int)(t / Cycle); float into = t - leg * Cycle;
            if (leg >= Stops.Length) { distance = Stops[Stops.Length - 1]; speed = 0f; return; }
            float from = leg == 0 ? 0f : Stops[leg - 1], to = Stops[leg], driving = Cycle - Dwell;
            if (into >= driving) { distance = to; speed = 0f; return; }
            float u = into / driving;
            distance = Mathf.Lerp(from, to, u * u * (3f - 2f * u));
            speed = (to - from) * 6f * u * (1f - u) / driving;
        }

        [UnityTest, Timeout(1200000)] public IEnumerator One_Simulated_Hour_Of_Real_Ragdolls_Never_Exceeds_Sixty_Dynamic_Roots()
        {
            var busPrefab = Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab");
            var models = Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray();
            var layout = TerribleTransit.Crew.CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json"));
            var physics = _scene.GetPhysicsScene();
            var view = new ShiftView();
            var bodies = new List<Rigidbody>(); var owners = new HashSet<SkeletonRagdoll>();
            var random = new System.Random(4004);

            float simulated = 0f; int shifts = 0, tumbles = 0, refused = 0, mostRagdolls = 0, mostRoots = 0, mostActive = 0; long checks = 0;
            while (simulated < SoakSeconds)
            {
                // one shift: a fresh bus, crowd and budget, as DemoGame.SpawnBus makes them
                var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
                var root = new GameObject("Shift");
                var bus = Object.Instantiate(busPrefab, root.transform).transform;
                foreach (var c in bus.GetComponentsInChildren<Collider>()) c.enabled = false;
                var world = new GameObject("World").transform; world.SetParent(root.transform, false);
                var crowd = new PassengerCrowd(models, BusSeats.Read(bus));
                var shift = new DemoShift(Stops, (ulong)++shifts, true);
                crowd.Bodies = shift.Bodies;
                crowd.Physics = new RagdollWorld(layout, world); crowd.Physics.Snap(bus.position, bus.rotation);
                SceneManager.SetActiveScene(previous);

                bool saturated = shifts % 3 == 0;
                if (saturated)
                {
                    for (int i = 0; i < StandInLoose; i++) Assert.IsTrue(shift.Bodies.TryAcquire(BodyKind.LooseObject, StandInIdBase + i, 0, out _));
                    for (int i = 0; i < StandInCarry; i++) Assert.IsTrue(shift.Bodies.TryAcquire(BodyKind.CarryProxy, StandInIdBase + 1000 + i, 0, out _));
                }
                int standInLoose = saturated ? StandInLoose : 0, extra = 0;

                int frames = Mathf.RoundToInt(ShiftSeconds / Frame);
                for (int frame = 0; frame < frames && simulated < SoakSeconds; frame++, simulated += Frame)
                {
                    float t = frame * Frame;
                    BusAt(t, out float distance, out float speed);
                    // keep the bus crowded and content enough to stay aboard, so that there is somebody standing to be thrown
                    if (frame % 25 == 0)
                    {
                        while (shift.Aboard < DemoShift.Capacity && shift.Sim.Add(new PassengerAgent(1000 + extra, "carl", new RuleCardData { CardId = "s" + extra, ArchetypeId = "carl" })).IsOk) extra++;
                        foreach (var a in shift.Sim.Agents) shift.Sim.AdjustMood(a.Id, random.Next(4) == 0 ? -0.5f : 1f);
                    }
                    shift.Tick(Frame, distance, speed, null);
                    bool braking = speed > 1f && frame % 100 < 10;
                    view.Read(shift, distance); view.Lurch = braking ? -7f : 0f;
                    int before = crowd.Tumbles, fell = crowd.Falls;
                    crowd.Tick(Frame, view, bus, world, Spot);
                    if (frame % 40 == 20)
                        foreach (var id in crowd.Riders.Where(r => r.Aboard).Select(r => r.Id).ToList())
                            crowd.Knock(id, new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f));
                    tumbles += crowd.Tumbles - before;
                    // falls that became the animated clip while every loose-object slot was taken
                    if (saturated && shift.Bodies.Count(BodyKind.LooseObject) == BodyBudgetLimits.LooseObject) refused += (crowd.Falls - fell) - (crowd.Tumbles - before);

                    int steps = Mathf.RoundToInt(Frame / PhysicsStep);
                    var from = bus.position; var to = new Vector3(0f, 0f, distance);
                    for (int k = 1; k <= steps; k++)
                    {
                        bus.position = Vector3.Lerp(from, to, k / (float)steps);
                        crowd.Physics.Follow(bus.position, bus.rotation, PhysicsStep);
                        physics.Simulate(PhysicsStep);
                    }
                    yield return null;          // LateUpdate of the ragdolls and the deferred destruction of leavers

                    bodies.Clear(); owners.Clear();
                    root.GetComponentsInChildren(true, bodies);
                    foreach (var rb in bodies)
                    {
                        if (rb.isKinematic) continue;
                        var owner = rb.GetComponentInParent<SkeletonRagdoll>(true);
                        Assert.IsNotNull(owner, "a dynamic body outside the budget: " + rb.name);
                        owners.Add(owner);
                    }
                    int active = shift.Bodies.Count(BodyKind.ActivePassenger), roots = shift.Bodies.DynamicRoots;
                    Assert.AreEqual(owners.Count, shift.Bodies.Count(BodyKind.LooseObject) - standInLoose, "shift " + shifts + " frame " + frame + ": real ragdolls and budget claims differ");
                    Assert.LessOrEqual(roots, BodyBudgetLimits.Total, "shift " + shifts + " frame " + frame);
                    Assert.LessOrEqual(active + owners.Count, BodyBudgetLimits.Total);
                    Assert.AreEqual(0, shift.Bodies.InvariantViolations, "shift " + shifts + " frame " + frame);
                    if (saturated) Assert.LessOrEqual(owners.Count, BodyBudgetLimits.LooseObject - StandInLoose);
                    mostRagdolls = Mathf.Max(mostRagdolls, owners.Count); mostRoots = Mathf.Max(mostRoots, roots); mostActive = Mathf.Max(mostActive, active);
                }

                checks += shift.Bodies.Checks;
                Object.DestroyImmediate(root);          // whatever is still tumbling gives its claim back
                Assert.AreEqual(standInLoose, shift.Bodies.Count(BodyKind.LooseObject), "shift " + shifts + ": claims left after teardown");
                yield return null;
            }

            Debug.Log($"[B04] soak: {simulated:0} simulated s, {shifts} shifts, {tumbles} ragdolls, {refused} refused by a full budget, most at once {mostRagdolls}, most active passengers {mostActive}, most dynamic roots {mostRoots}, {checks} budget checks");
            Assert.GreaterOrEqual(simulated, SoakSeconds - Frame);
            Assert.Greater(tumbles, 50, "the soak must really throw ragdolls");
            Assert.Greater(mostRagdolls, 1);
            Assert.Greater(refused, 0, "the cap was never reached");
        }
    }
#endif
}
