using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Crew;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>Real physics against the inside of the bus, and falling and getting up again (DR-0032).</summary>
    public class RiderPhysicsPlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen" };
        Scene _scene; Transform _bus, _world; PassengerCrowd _crowd; GameObject[] _models; CrewLayout _layout; RagdollWorld _shell;

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("RiderPhysics", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = Object.Instantiate(Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")).transform;
            foreach (var c in _bus.GetComponentsInChildren<Collider>()) c.enabled = false;
            _bus.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _world = new GameObject("World").transform;
            _models = Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray();
            _crowd = new PassengerCrowd(_models, BusSeats.Read(_bus));
            SceneManager.SetActiveScene(previous);
            _layout = CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json"));
            _shell = new RagdollWorld(_layout, _world); _shell.Snap(_bus.position, _bus.rotation);
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        static GameObject Load(string path)
        {
            var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(g, path); return g;
        }

        static Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, stop * 40f - place), Quaternion.identity);
        readonly ShiftView _view = new ShiftView();
        void Show(DemoShift s, float lurch = 0f, CrewSight? helper = null)
        {
            s.DoorwayOccupied ??= () => _crowd.DoorwayOccupied; _view.Read(s, 0f); _view.Lurch = lurch;
            _view.Crew.Clear(); if (helper.HasValue) _view.Crew.Add(helper.Value);
            _crowd.Tick(Step, _view, _bus, _world, Spot);
        }
        void Run(DemoShift s, float at, float seconds) { for (float t = 0; t < seconds; t += Step) { s.Tick(Step, at, 0f, null); Show(s); } }
        void Physics3D(int steps) { var ps = _scene.GetPhysicsScene(); for (int i = 0; i < steps; i++) { _shell.Follow(_bus.position, _bus.rotation, 0.02f); ps.Simulate(0.02f); } }

        // a weighted ball shot at something inside the bus
        Rigidbody Ball(Vector3 at, Vector3 velocity)
        {
            var g = new GameObject("Ball"); SceneManager.MoveGameObjectToScene(g, _scene); g.transform.position = at;
            g.AddComponent<SphereCollider>().radius = 0.1f;
            var rb = g.AddComponent<Rigidbody>(); rb.mass = 5f; rb.useGravity = false; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity; return rb;
        }

        // past(p, m): the ball's middle is closer than m to going beyond the face it was shot at. Contacts with the kinematic shell are
        // found after a step has moved a body, so a fast ball (16 cm a step here, radius 10 cm) sinks into a slab for one step: its middle
        // must never cross the face, and it has to be pushed back out again
        IEnumerator Shoot(Vector3 at, Vector3 velocity, System.Func<Vector3, float, bool> past, string what)
        {
            var ball = Ball(at, velocity);
            for (int i = 0; i < 80; i++) { Physics3D(1); Assert.IsFalse(past(ball.position, 0f), what + " passed through at " + ball.position); }
            Assert.IsFalse(past(ball.position, 0.08f), what + " did not push it back out, it rests at " + ball.position);
            Object.Destroy(ball.gameObject); yield return null;
        }

        [UnityTest] public IEnumerator Walls_Doorway_Ceiling_Floor_Seats_And_Poles_Stop_What_Comes_At_Them()
        {
            float floor = _layout.floorY, hw = _layout.halfWidth, ceiling = BusInterior.CeilingOf(_layout);
            yield return Shoot(new Vector3(0f, floor + 1.4f, 2f), new Vector3(-8f, 0f, 0f), (p, m) => p.x < -hw + m, "the left wall");
            yield return Shoot(new Vector3(0f, floor + 0.9f, _layout.doors[1].z), new Vector3(8f, 0f, 0f), (p, m) => p.x > hw - m, "the closed doorway");
            yield return Shoot(new Vector3(0f, floor + 1.5f, 0f), new Vector3(0f, 8f, 0f), (p, m) => p.y > ceiling - m, "the ceiling");
            yield return Shoot(new Vector3(0f, floor + 0.8f, 0f), new Vector3(0f, -8f, 0f), (p, m) => p.y < floor + m, "the floor");
            var seat = _layout.seats[0];
            yield return Shoot(new Vector3(seat.x, floor + 1.4f, seat.z + 0.05f), new Vector3(0f, -6f, 0f), (p, m) => p.y < floor + BusInterior.SeatTop + m, "a seat");
            var door = _layout.doors[0];
            float x = 1.12f, z = door.z - door.width * 0.5f - 0.05f;          // the pole by the front door
            yield return Shoot(new Vector3(x - 0.5f, floor + 1.4f, z), new Vector3(6f, 0f, 0f), (p, m) => p.x > x - m, "a pole");
        }

        [UnityTest] public IEnumerator The_Shell_Knows_How_Fast_Each_Point_Of_The_Bus_Moves()
        {
            _shell.Follow(Vector3.zero, Quaternion.identity, 0.02f);
            _shell.Follow(Vector3.zero, Quaternion.AngleAxis(0.02f * Mathf.Rad2Deg, Vector3.up), 0.02f);       // 1 rad/s to the right
            var ahead = _shell.PointVelocity(new Vector3(0f, 0f, 5f));
            Assert.AreEqual(5f, ahead.x, 0.05f); Assert.AreEqual(0f, ahead.z, 0.05f);
            Assert.Greater(_shell.ColliderCount, 60); Assert.AreEqual(1, _shell.Root.GetComponentsInChildren<Rigidbody>().Length);
            yield return null;
        }

        [UnityTest] public IEnumerator Several_Figures_Thrown_Hard_In_Every_Direction_Stay_Inside_The_Bus()
        {
            var dolls = new List<SkeletonRagdoll>();
            var throws = new[] { new Vector3(5f, 1f, 0f), new Vector3(-5f, 1f, 0f), new Vector3(0f, 1f, 6f), new Vector3(0f, 1f, -6f) };
            float[] at = { 1.3f, -1f, 5.5f, -5.5f };
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            for (int i = 0; i < throws.Length; i++)
            {
                var g = Object.Instantiate(_models[i], _bus); g.transform.localPosition = new Vector3(0f, _layout.floorY, at[i]);
                dolls.Add(g.AddComponent<SkeletonRagdoll>());
            }
            SceneManager.SetActiveScene(previous);
            yield return null;
            for (int i = 0; i < throws.Length; i++) Assert.IsTrue(dolls[i].Knock(_world, throws[i], Vector3.zero), "thrown " + i);
            float floor = _layout.floorY, hw = _layout.halfWidth, hl = _layout.halfLength, ceiling = BusInterior.CeilingOf(_layout);
            for (int frame = 0; frame < 100; frame++)
            {
                Physics3D(4);
                foreach (var d in dolls)
                {
                    if (d.Current != SkeletonRagdoll.Phase.Ragdoll) continue;
                    foreach (var body in d.GetComponentsInChildren<Rigidbody>())
                    {
                        var p = _bus.InverseTransformPoint(body.worldCenterOfMass);
                        Assert.That(p.x, Is.InRange(-hw, hw), body.name + " through a side, frame " + frame);
                        Assert.That(p.z, Is.InRange(-hl, hl), body.name + " through an end, frame " + frame);
                        Assert.That(p.y, Is.InRange(floor - 0.05f, ceiling), body.name + " through floor or ceiling, frame " + frame);
                    }
                }
                yield return null;
            }
        }

        DemoShift Full(string archetype)
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 40; i++) s.Sim.Add(new PassengerAgent(900 + i, archetype, new RuleCardData { CardId = "r" + i, ArchetypeId = archetype }));
            _crowd.Physics = _shell;
            Run(s, 200f, 45f);
            return s;
        }

        [UnityTest] public IEnumerator Riders_Who_Fell_Together_Get_Up_In_Free_Places_And_Walk_Back()
        {
            var s = Full("sally"); yield return null;
            var was = new Dictionary<int, SkeletonRagdoll.Phase>(); var spots = new List<Vector3>(); int most = 0;
            var walk = new CrewWorld(_layout);
            float until = Time.time + 15f; int frames = 0;
            for (; Time.time < until; frames++)
            {
                Show(s, frames < 8 ? -7f : 0f); Physics3D(5);
                most = Mathf.Max(most, _crowd.TumblingNow);
                foreach (var r in _crowd.Riders)
                {
                    if (r.Tumble == null) continue;
                    was.TryGetValue(r.Id, out var before);
                    if (before == SkeletonRagdoll.Phase.Ragdoll && r.Tumble.Current == SkeletonRagdoll.Phase.Blending) spots.Add(r.Root.localPosition);
                    was[r.Id] = r.Tumble.Current;
                }
                yield return null;
                if (frames > 60 && most > 0 && _crowd.TumblingNow == 0) break;
            }
            Assert.Greater(most, 1, "several at once");
            Assert.AreEqual(0, _crowd.TumblingNow, "everybody got up");
            Assert.Greater(spots.Count, 0);
            foreach (var p in spots)
            {
                Assert.IsTrue(walk.IsWalkable(CrewLevel.Cabin, p.x, p.z, CrewDoors.Moving), "a free place to stand: " + p);
                foreach (var shape in BusInterior.Build(_layout).Where(b => b.Name.StartsWith("seat_") || b.Name.StartsWith("pole_")))
                    Assert.IsFalse(shape.Contains(new Vector3(p.x, shape.Centre.y, p.z)), "not in a " + shape.Name + ": " + p);
            }
            for (float t = 0; t < 40f; t += Step) Show(s);
            Assert.IsTrue(_crowd.Riders.Where(r => r.Aboard).All(r => !r.Walking), "back at their places");
        }

        [UnityTest] public IEnumerator A_Hard_Fall_Waits_For_A_Crew_Member()
        {
            var s = Full("gertrude"); yield return null;
            for (int i = 0; i < 10; i++) { Show(s, -9f); Physics3D(5); yield return null; }
            var down = _crowd.Riders.FirstOrDefault(r => r.Tumble != null && r.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll);
            Assert.IsNotNull(down, "somebody is down");
            for (float until = Time.time + SkeletonRagdoll.MaxSeconds + 0.5f; Time.time < until;) { Show(s); Physics3D(5); yield return null; }
            Assert.AreEqual(SkeletonRagdoll.Phase.Ragdoll, down.Tumble.Current, "still down when a lighter fall would be over");
            var at = _bus.InverseTransformPoint(down.Tumble.Pelvis.position);
            var helper = new CrewSight { Level = CrewLevel.Cabin, X = at.x, Z = at.z + 0.6f };
            for (float until = Time.time + 2f; Time.time < until && down.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll;) { Show(s, 0f, helper); Physics3D(5); yield return null; }
            Assert.AreNotEqual(SkeletonRagdoll.Phase.Ragdoll, down.Tumble.Current, "helped up");
        }
    }
#endif
}
