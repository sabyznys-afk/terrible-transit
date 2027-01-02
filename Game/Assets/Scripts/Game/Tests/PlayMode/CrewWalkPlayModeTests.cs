using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Walking crew in the committed demo scene: the station walk, the walls and each other, doors, ladder and a moving bus.</summary>
    public class CrewWalkPlayModeTests
    {
        sealed class Scripted : IInputService, IAxisInputSource
        {
            public float Throttle, Steer, Brake;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : a == DriverActions.Steer ? Steer : a == DriverActions.Brake ? Brake : 0f;
        }

        static readonly PlayerId Mate = new PlayerId(2);
        float _scale; Scene _previous, _isolated;
        DemoGame _game; Scripted _drive; CrewInput _walk;

        [SetUp] public void SetUp()
        {
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("CrewTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _drive = new Scripted(); _walk = default;
            _game.SpawnBus(_drive); _game.WalkControls = () => _walk;
            yield return Sim(0.3f);
        }

        static (bool, float, float) At(float x, float z) => (true, x, z);

        [UnityTest] public IEnumerator Suitcases_Lie_In_The_Aisle_And_Can_Be_Carried_Put_Down_And_Thrown()
        {
            yield return Load();
            Assert.AreEqual(3, _game.Bags.All.Count, "three cases at the start of a shift");
            foreach (var b in _game.Bags.All) Assert.IsTrue(_game.CrewWorld.IsWalkable(CrewLevel.Cabin, b.X, b.Z, CrewDoors.Moving), "in the aisle, not in a seat");


            var bags = new LooseBags(_game.CrewWorld); var bag = bags.Spawn(0.1f, 0f); const ulong me = 7;
            var near = new CrewState { Active = true, Level = CrewLevel.Cabin, X = 0.1f, Z = 0.6f };
            var far = new CrewState { Active = true, Level = CrewLevel.Cabin, X = 0.1f, Z = 4f };
            Assert.IsFalse(bags.Grab(me, far), "out of reach"); Assert.IsTrue(bags.Grab(me, near)); Assert.IsFalse(bags.Grab(me, near), "one case at a time");
            bags.Step(0.02f, 0f, 0f, CrewDoors.Moving, id => At(0.1f, 1f)); Assert.AreEqual(1f, bag.Z, 1e-4f, "it travels with the carrier");
            Assert.IsTrue(bags.Throw(me, near, 180f)); Assert.IsTrue(bag.Airborne);
            float apex = 0f; for (int i = 0; i < 100 && bag.Airborne; i++) { bags.Step(0.02f, 0f, 0f, CrewDoors.Moving, id => At(0f, 0f)); apex = Mathf.Max(apex, bag.Y); }
            Assert.IsFalse(bag.Airborne, "it comes down"); Assert.AreEqual(1, bags.Landings); Assert.Greater(apex, 1.2f, "it flew");
            Assert.Less(bag.Z, near.Z, "thrown toward the rear (yaw 180)"); Assert.IsTrue(_game.CrewWorld.IsWalkable(CrewLevel.Cabin, bag.X, bag.Z, CrewDoors.Moving), "never inside a wall");

            Assert.IsTrue(bags.Grab(me, new CrewState { Active = true, Level = CrewLevel.Cabin, X = bag.X, Z = bag.Z }));
            Assert.IsTrue(bags.Drop(me, new CrewState { Active = true, Level = CrewLevel.Cabin, X = 0.1f, Z = 2f }, 0f, CrewDoors.Moving)); Assert.IsNull(bags.Carrying(me));
            yield return Sim(0.5f);
        }

        [Test] public void A_Bag_Cannot_Be_Put_Down_Or_Thrown_From_The_Roof_And_Drops_When_Its_Carrier_Vanishes()
        {
            var world = new CrewWorld(CrewLayoutJson.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Layout/city_bus_layout.json"))));
            var bags = new LooseBags(world); var bag = bags.Spawn(0.1f, 0f); const ulong me = 9;
            Assert.IsTrue(bags.Grab(me, new CrewState { Active = true, Level = CrewLevel.Cabin, X = 0.1f, Z = 0.3f }));
            var roof = new CrewState { Active = true, Level = CrewLevel.Roof, X = 0.1f, Z = 0.3f };
            Assert.IsFalse(bags.Drop(me, roof, 0f, CrewDoors.Moving), "no putting a case down on the roof"); Assert.IsFalse(bags.Throw(me, roof, 0f), "no throwing from up there"); Assert.IsNotNull(bags.Carrying(me));
            bags.Step(0.02f, 0f, 0f, CrewDoors.Moving, id => (true, 0.1f, 0.3f)); Assert.AreEqual(LooseBags.CarryHeight, bag.Y, 1e-4f);
            bags.Step(0.02f, 0f, 0f, CrewDoors.Moving, id => (false, 0f, 0f));
            Assert.IsNull(bags.Carrying(me), "the carrier is gone"); Assert.AreEqual(LooseBags.RestHeight, bag.Y, 1e-4f, "the case lies on the floor, it does not hang in the air");
        }

        [Test] public void The_Bag_List_Survives_The_Wire_And_A_Damaged_Message_Changes_Nothing()
        {
            var world = new CrewWorld(CrewLayoutJson.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Layout/city_bus_layout.json"))));
            var host = new LooseBags(world); var a = host.Spawn(0.1f, 0.5f); var b = host.Spawn(-0.1f, -2f); b.Carrier = 7; b.Y = LooseBags.CarryHeight; a.Airborne = true; a.Y = 0.6f;
            var bytes = host.Encode(); Assert.Less(bytes.Length, 1000);
            var client = new LooseBags(world); client.Spawn(3f, 3f);                            // a stale local bag with another id is replaced
            Assert.IsTrue(client.Decode(bytes)); Assert.AreEqual(2, client.All.Count);
            Assert.AreEqual(0.5f, client.All[0].Z, 1e-5f); Assert.IsTrue(client.All[0].Airborne); Assert.AreEqual(7UL, client.Carrying(7)?.Carrier);
            var first = client.All[0]; Assert.IsTrue(client.Decode(bytes)); Assert.AreSame(first, client.All[0], "the same objects are kept by id");
            Assert.IsFalse(client.Decode(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(bytes, bytes.Length - 1)))); Assert.IsFalse(client.Decode(new byte[] { 200 })); Assert.AreEqual(2, client.All.Count);
            var nan = (byte[])bytes.Clone(); nan[1 + 4 + 3] = 0x7F; nan[1 + 4 + 2] = 0xC0; nan[1 + 4 + 1] = 0; nan[1 + 4] = 0; Assert.IsFalse(client.Decode(nan), "NaN position");
        }

        [Test] public void A_Lying_Case_Slides_Under_Hard_Braking_But_Not_Under_Gentle_Driving()
        {
            var world = new CrewWorld(CrewLayoutJson.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Layout/city_bus_layout.json"))));
            var bags = new LooseBags(world); var gentle = bags.Spawn(0.1f, 0f); var hard = bags.Spawn(0.1f, 0f);
            for (int i = 0; i < 50; i++) bags.Step(0.02f, 0f, 1.5f, CrewDoors.Moving, id => (false, 0f, 0f));
            Assert.AreEqual(0f, gentle.Z, 1e-4f, "friction holds it at 1.5 m/s2");
            hard.Z = 0f; for (int i = 0; i < 50; i++) { hard.VX = 0; bags.Step(0.02f, 0f, -4f, CrewDoors.Moving, id => (false, 0f, 0f)); }
            Assert.Greater(hard.Z, 0.3f, "braking at 4 m/s2 slides it forward");
        }

        [UnityTest] public IEnumerator The_Bus_Body_Squats_Dives_And_Leans_With_Its_Real_Motion()
        {
            yield return Load();
            float minPitch = 0f, maxPitch = 0f, maxRoll = 0f, maxTilt = 0f;
            void Watch() { minPitch = Mathf.Min(minPitch, _game.Suspension.Pitch); maxPitch = Mathf.Max(maxPitch, _game.Suspension.Pitch); maxRoll = Mathf.Max(maxRoll, Mathf.Abs(_game.Suspension.Roll)); maxTilt = Mathf.Max(maxTilt, Vector3.Angle(_game.BusVisual.up, _game.Bus.transform.up)); }
            // the tilt is compared up to up: this coroutine sees the drawn bus one frame behind the driven one, so after a slow frame in a corner
            // the two differ in heading by several degrees although the body leans by less than three
            _drive.Throttle = 1f; for (float end = Time.time + 6f; Time.time < end;) { Watch(); yield return null; }
            Assert.Less(minPitch, -0.3f, "the tail squats while pulling away");
            _drive.Throttle = 0f; _drive.Steer = 1f; for (float end = Time.time + 3f; Time.time < end;) { Watch(); yield return null; }
            _drive.Steer = 0f; _drive.Brake = 1f; for (float end = Time.time + 4f; Time.time < end;) { Watch(); yield return null; }
            Assert.Greater(maxPitch, 0.8f, "the nose dives under braking");
            Assert.Greater(maxRoll, 0.2f, "the body leans in the corner");
            Assert.Greater(maxTilt, 0.8f, "the picture of the bus really is tilted against the simulated bus");
            Assert.Less(maxTilt, 5f, "but within comfort limits (camera rides on it)");
        }

        static string Diag(SkeletonRagdoll rd, GameObject g)
        {
            var a = rd.GetComponent<Animator>(); var s = a.GetCurrentAnimatorStateInfo(0); var n = a.GetNextAnimatorStateInfo(0);
            return $"animator enabled {a.enabled} active {a.isActiveAndEnabled} speed {a.speed} cull {a.cullingMode} state {(s.IsName("idle_hold_rail") ? "idle_hold_rail" : s.IsName("get_up") ? "get_up" : s.IsName("idle") ? "idle" : s.shortNameHash.ToString())} t {s.normalizedTime:F2} inTransition {a.IsInTransition(0)} pelvis local {rd.Pelvis.localPosition} rootLocal {g.transform.localPosition} timeScale {Time.timeScale} root-world-scale {g.transform.lossyScale}";
        }
        static float Elapsed(SkeletonRagdoll r) => r.Elapsed;
        static string Ray(PhysicsScene ps, Transform bus) { bool h = ps.Raycast(bus.position + Vector3.up * 3f, Vector3.down, out var hit, 10f); return h ? hit.collider.name + " at " + hit.point : "none"; }

        [UnityTest] public IEnumerator A_Passenger_Skeleton_Tumbles_In_The_Moving_Bus_Stays_Inside_And_Gets_Up()
        {
            yield return Load();
            Time.timeScale = 1f;       // at the real pace, as in the game: the bus is drawn at most a step or two away from where the physics has it
            var shell = _game.Crowd.Physics; Assert.IsNotNull(shell, "the bus shell exists");
            var ps = _game.BusVisual.gameObject.scene.GetPhysicsScene();       // the test loads the game in its own physics scene, which Unity does not step by itself
            _drive.Throttle = 1f; for (float end = Time.time + 5f; Time.time < end;) { yield return new WaitForFixedUpdate(); ps.Simulate(Time.fixedDeltaTime); }          // up to speed first, the shell following
            var layout = _game.CrewWorld.Layout; var bus = _game.BusVisual;
            var g = Object.Instantiate(_game.PassengerPrefabs[0], bus); g.transform.localPosition = new Vector3(0f, layout.floorY, 0f); g.transform.localRotation = Quaternion.identity;
            var rd = g.AddComponent<SkeletonRagdoll>(); Assert.IsTrue(rd.Usable, "the passenger rig is a valid humanoid");
            var worldGo = new GameObject("TumbleWorld"); SceneManager.MoveGameObjectToScene(worldGo, bus.gameObject.scene); var world = worldGo.transform;     // same physics scene as the bus shell
            float Height() => bus.InverseTransformPoint(rd.Pelvis.position).y - layout.floorY;
            float standing = Height(); Assert.Greater(standing, 0.6f, "pelvis height when standing");
            Assert.IsTrue(rd.Knock(world, shell.Velocity, bus.forward * 40f), "knocked");
            Assert.AreEqual(12, rd.BodyCount); Assert.IsFalse(rd.GetComponent<Animator>().enabled, "the animation yields to physics");
            Assert.IsNull(g.GetComponentInParent<DemoGame>(), "the tumbling figure left the moving bus hierarchy"); Assert.AreSame(world, g.transform.parent);
            _drive.Throttle = 0f; _drive.Brake = 1f;                                                               // and the bus brakes hard while they lie there
            float lowest = standing; string outside = null; int seen = -1;
            for (float end = Time.time + 6f; Time.time < end && !rd.IsReadyToRecover(shell.Velocity);)
            {
                yield return new WaitForFixedUpdate();
                // one step of the body for every step of the bus, however long a frame takes, and one look per frame, before its first step:
                // the bus is drawn once per frame, so later in the frame the body is ahead of the picture
                bool look = Time.frameCount != seen; seen = Time.frameCount;
                if (!look) { ps.Simulate(Time.fixedDeltaTime); continue; }
                var p = bus.InverseTransformPoint(rd.Pelvis.position); lowest = Mathf.Min(lowest, Height());
                if (outside == null && (Mathf.Abs(p.x) > layout.halfWidth + 0.05f || Mathf.Abs(p.z) > layout.halfLength + 0.05f || p.y < layout.floorY - 0.3f)) outside = $"t={Elapsed(rd):F2}s ray {Ray(ps, bus)} follows {shell.Follows} target {shell.LastTarget} v {shell.Velocity} shellRb {shell.Root.GetComponent<Rigidbody>().position} shell {shell.Root.position} bus {bus.position} floorBounds {shell.Root.Find("floor").GetComponent<Collider>().bounds} bodyKinematic {rd.Pelvis.GetComponent<Rigidbody>().isKinematic} layerPelvis {rd.Pelvis.gameObject.layer} shellLayer {shell.Root.Find("floor").gameObject.layer} local pelvis {p} floorY {layout.floorY} half {layout.halfWidth}x{layout.halfLength} speed {_game.View.SpeedKph:F1}";
                ps.Simulate(Time.fixedDeltaTime);
            }
            Assert.IsTrue(rd.IsReadyToRecover(shell.Velocity), "settled or timed out"); Assert.Less(lowest, 0.4f, "the body ended up on the floor, not standing"); Assert.IsNull(outside, "never left the cabin or fell through the floor");
            rd.Recover(bus, layout.halfWidth, layout.halfLength, a => a.CrossFadeInFixedTime("get_up", 0.1f));
            Assert.AreEqual(SkeletonRagdoll.Phase.Blending, rd.Current); Assert.IsTrue(rd.GetComponent<Animator>().enabled);
            Assert.AreSame(bus, g.transform.parent); Assert.AreEqual(0, g.GetComponentsInChildren<Rigidbody>().Length, "the physics parts are gone again");
            for (float end = Time.time + 1.5f; Time.time < end;) yield return null;
            rd.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;       // no camera looks at this test passenger, and a culled animator stops writing the pose
            yield return null; yield return null; float afterGetUp = Height();
            rd.GetComponent<Animator>().CrossFadeInFixedTime("idle_hold_rail", 0.15f, 0);                     // what the crowd does once the get-up has played
            for (float end = Time.time + 1.5f; Time.time < end;) yield return null;
            Assert.AreEqual(SkeletonRagdoll.Phase.Animated, rd.Current);
            Assert.Greater(Height(), 0.55f, "standing again after the get-up animation (pelvis height at the end of get_up: " + afterGetUp.ToString("F2") + "; " + Diag(rd, g) + ")");
            var lp = bus.InverseTransformPoint(rd.Pelvis.position); Assert.LessOrEqual(Mathf.Abs(lp.x), layout.halfWidth); Assert.LessOrEqual(Mathf.Abs(lp.z), layout.halfLength);
        }

        [UnityTest] public IEnumerator R_Needs_A_Second_Press_Before_It_Throws_The_Shift_Away()
        {
            yield return Load();
            Assert.IsFalse(_game.ConfirmRestart(10f), "the first press only asks"); Assert.IsFalse(string.IsNullOrEmpty(_game.Notice));
            Assert.IsTrue(_game.ConfirmRestart(11.5f), "a second press soon after confirms");
            Assert.IsFalse(_game.ConfirmRestart(12f), "and the next one asks again");
            Assert.IsFalse(_game.ConfirmRestart(20f), "a press long after the first does not count as a confirmation");
        }

        [UnityTest] public IEnumerator A_Button_That_Does_Nothing_Says_Why()
        {
            yield return Load();
            _game.GoToStation(StationId.Mechanic); yield return Until(() => _game.Station == StationId.Mechanic, "walk to the mechanic", 25f);
            _game.StationAction();                                                         // a fresh bus: nothing needs fixing
            Assert.AreEqual(_game.Text("hud.fail.mechanic"), _game.Notice);
            Assert.IsFalse(string.IsNullOrEmpty(_game.Notice));
        }

        [UnityTest] public IEnumerator Pushing_Into_A_Wall_Does_Not_Play_The_Walk_Cycle()
        {
            yield return Load();
            _game.GoToStation(StationId.Conductor); yield return Until(() => _game.Station == StationId.Conductor, "walk to the conductor", 25f);
            var sights = new System.Collections.Generic.List<CrewSight>();
            bool Moving() { sights.Clear(); _game.Roster.Read(sights); foreach (var c in sights) if (c.Player == DemoGame.LocalPlayer.Value) return c.Moving; Assert.Fail("player not in the crew"); return false; }
            _walk = new CrewInput { MoveZ = 1f }; yield return Sim(0.4f); Assert.IsTrue(Moving(), "walking down the aisle " + string.Join(";", sights.ConvertAll(c => c.Player + " " + c.X + "," + c.Z + " " + c.Level + " " + c.Moving)) + " station " + _game.Station);
            _walk = new CrewInput { MoveX = -1f }; yield return Sim(3f);                  // out to the wall and on pushing
            Assert.IsFalse(Moving(), "leaning on the wall is not walking");
        }

        static IEnumerator Sim(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        static IEnumerator Until(System.Func<bool> done, string what, float seconds)
        {
            float end = Time.time + seconds;
            while (!done()) { Assert.Less(Time.time, end, "timed out: " + what); yield return null; }
        }

        CrewState Of(PlayerId player)
        {
            Assert.IsTrue(_game.Roster.TryGet(player, out var s), "player has a body");
            return s;
        }

        void AssertInsideBus(CrewState s, string when)
        {
            var layout = _game.CrewWorld.Layout;
            Assert.LessOrEqual(Mathf.Abs(s.X), layout.halfWidth - layout.crewRadius + 0.001f, "inside the side walls " + when);
            Assert.LessOrEqual(Mathf.Abs(s.Z), layout.halfLength - layout.crewRadius + 0.001f, "inside the end walls " + when);
        }

        [UnityTest] public IEnumerator A_Player_Walks_To_Every_Station_And_Mans_It_On_Arrival()
        {
            yield return Load();
            Assert.IsTrue(_game.CrewWorld.CanUseStation(Of(_game.Me), StationId.Driver), "starts at the wheel");
            foreach (var id in new[] { StationId.DoorOperator, StationId.Conductor, StationId.Mechanic, StationId.Entertainer, StationId.Navigator, StationId.RoofOperator, StationId.Supervisor, StationId.Driver })
            {
                var from = Of(_game.Me);
                _game.GoToStation(id);
                yield return Until(() => _game.Station == id, "walk to " + id, 25f);
                var at = Of(_game.Me);
                Assert.IsTrue(_game.CrewWorld.CanUseStation(at, id), "stands at " + id);
                Assert.Greater(Vector2.Distance(new Vector2(from.X, from.Z), new Vector2(at.X, at.Z)), 0.2f, "really moved to " + id);
                yield return Sim(0.4f);
                var body = _game.Figures.Of(_game.Me);
                Assert.AreEqual(id, body.Station); Assert.Less(Vector2.Distance(new Vector2(body.Root.localPosition.x, body.Root.localPosition.z), new Vector2(at.X, at.Z)), 0.2f, "figure is where the body is");
                Assert.AreEqual((System.Array.IndexOf(ShiftHud.Order, id) + 1).ToString(), body.Tag.text, "number over the head");
            }
        }

        [UnityTest] public IEnumerator Walls_And_Other_Crew_Stop_A_Walker_And_Walking_Away_Leaves_The_Station()
        {
            yield return Load();
            _game.TakeStation(StationId.Conductor);
            _game.AddCrew(Mate); _game.TakeStationFor(Mate, StationId.DoorOperator);
            var mate = Of(Mate);

            _walk = new CrewInput { MoveX = -1f }; yield return Sim(3f);
            AssertInsideBus(Of(_game.Me), "after walking into the left wall");
            _walk = new CrewInput { MoveZ = -1f }; yield return Sim(2f);
            Assert.IsNull(_game.Station, "walking out of reach leaves the station");

            for (int i = 0; i < 40; i++)
            {
                var me = Of(_game.Me); mate = Of(Mate);
                var to = new Vector2(mate.X - me.X, mate.Z - me.Z).normalized;
                _walk = new CrewInput { MoveX = to.x, MoveZ = to.y };
                yield return Sim(0.25f);
                me = Of(_game.Me); mate = Of(Mate);
                Assert.Greater(Vector2.Distance(new Vector2(me.X, me.Z), new Vector2(mate.X, mate.Z)), 2f * _game.CrewWorld.Radius - 0.01f, "two bodies never overlap");
                AssertInsideBus(me, "while pushing against a colleague");
            }
            Assert.AreEqual(StationId.DoorOperator, _game.StationOf(Mate), "a braced colleague keeps their station");
        }

        [UnityTest] public IEnumerator Nobody_Falls_Out_While_The_Bus_Accelerates_Turns_And_Brakes()
        {
            yield return Load();
            _game.AddCrew(Mate);                                   // stands loose in the aisle, holding nothing
            var start = Of(Mate); float farthest = 0f;
            for (int phase = 0; phase < 6; phase++)
            {
                _drive.Throttle = phase % 2 == 0 ? 1f : 0f; _drive.Brake = phase % 2 == 0 ? 0f : 1f; _drive.Steer = phase < 3 ? 1f : -1f;
                float end = Time.time + 4f;
                while (Time.time < end)
                {
                    var s = Of(Mate); AssertInsideBus(s, "in phase " + phase);
                    farthest = Mathf.Max(farthest, Vector2.Distance(new Vector2(s.X, s.Z), new Vector2(start.X, start.Z)));
                    yield return null;
                }
            }
            Assert.Greater(farthest, 0.02f, "hard braking moved the loose passenger of the crew");
            Assert.IsTrue(_game.CrewWorld.CanUseStation(Of(_game.Me), StationId.Driver), "the seated driver was not pushed");
        }

        [UnityTest] public IEnumerator Doors_Let_Crew_Out_Only_While_Open_And_The_Bus_Waits_For_Them()
        {
            yield return Load();
            var layout = _game.CrewWorld.Layout;
            _game.AddCrew(Mate);
            _drive.Brake = 1f; yield return Until(() => _game.View.SpeedKph < 0.2f, "the bus stopped at the wheel", 40f);    // the doors only work at a standstill
            _game.TakeStation(StationId.DoorOperator);
            var door = layout.doors[1];                            // the middle door
            IEnumerator Walk(float x, float z, float seconds)
            {
                float end = Time.time + seconds;
                while (Time.time < end)
                {
                    var s = Of(Mate); var to = new Vector2(x - s.X, z - s.Z);
                    if (to.magnitude < 0.08f) break;
                    to.Normalize(); _game.WalkWishFor(Mate, new CrewInput { MoveX = to.x, MoveZ = to.y });
                    yield return null;
                }
                _game.WalkWishFor(Mate, default);
            }
            yield return Walk(0.1f, door.z, 6f);
            yield return Walk(2.0f, door.z, 3f);
            AssertInsideBus(Of(Mate), "with the door shut");

            yield return Until(() => _game.Station == StationId.DoorOperator && _game.View.SpeedKph < 0.5f, "at the door station with the bus stopped", 40f);
            _game.StationAction();
            yield return Until(() => _game.Shift.Door.State == DoorState.Open, "doors open", 10f);
            yield return Walk(2.0f, door.z, 6f);
            Assert.IsTrue(_game.CrewWorld.IsOutside(Of(Mate)), "walked out to the kerb");

            _game.StationAction();
            yield return Until(() => _game.Shift.Door.State == DoorState.Closed, "doors close", 20f);
            _game.TakeStation(StationId.Driver); _drive.Brake = 0f; _drive.Throttle = 1f;
            yield return Sim(3f);
            Assert.AreEqual(0f, _game.View.SpeedKph, 0.1f, "the bus does not leave without them (DR-0024)");
            Assert.IsTrue(_game.CrewWorld.IsOutside(Of(Mate)), "and they stay where they are");

            _drive.Throttle = 0f; _game.TakeStation(StationId.DoorOperator); _game.StationAction();
            yield return Until(() => _game.Shift.Door.State == DoorState.Open, "doors open again", 10f);
            yield return Walk(0.1f, door.z, 8f);
            AssertInsideBus(Of(Mate), "back through the door");
            _game.StationAction();
            yield return Until(() => _game.Shift.Door.State == DoorState.Closed, "doors close", 20f);
            _game.TakeStation(StationId.Driver); _drive.Throttle = 1f;
            yield return Until(() => _game.View.SpeedKph > 5f, "with everybody aboard the bus leaves", 15f);
        }

        [UnityTest] public IEnumerator The_Ladder_Leads_To_The_Roof_And_Back_And_First_Person_Sits_At_The_Eyes()
        {
            yield return Load();
            _game.GoToStation(StationId.RoofOperator);
            yield return Until(() => _game.Station == StationId.RoofOperator, "walk to the roof station", 25f);
            _walk = new CrewInput { Climb = true }; yield return Sim(0.3f); _walk = default; yield return Sim(0.3f);
            Assert.AreEqual(CrewLevel.Roof, Of(_game.Me).Level, "climbed up");
            Assert.Greater(_game.Figures.Of(_game.Me).Root.localPosition.y, 2.5f, "figure on the roof");
            _walk = new CrewInput { Climb = true }; yield return Sim(0.3f); _walk = default; yield return Sim(0.3f);
            Assert.AreEqual(CrewLevel.Cabin, Of(_game.Me).Level, "climbed down");

            _game.TakeStation(StationId.Conductor); yield return Sim(0.3f);
            _game.SetFirstPerson(true); yield return null; yield return null;
            var body = _game.Figures.Of(_game.Me);
            Assert.Less(Vector3.Distance(_game.Camera.transform.position, body.Root.position + _game.BusVisual.up * _game.CrewWorld.Layout.crewEye), 0.05f, "camera at the eyes");
            Assert.IsTrue(body.Rig.HeadHidden, "own head hidden"); Assert.IsTrue(body.Figure.gameObject.activeSelf, "own body visible");
            Picture("first_person");
            _game.SetFirstPerson(false); yield return null; yield return null;
            Assert.IsTrue(body.Figure.gameObject.activeSelf);
        }

        [UnityTest] public IEnumerator The_Roof_Operator_Straps_Luggage_Up_At_The_Rack_And_Keeps_The_Job_There()
        {
            yield return Load();
            _drive.Brake = 1f; yield return Until(() => _game.View.SpeedKph < 0.2f, "the bus stopped at the wheel", 40f);
            _game.TakeStation(StationId.RoofOperator);
            // loose luggage is lost to any jolt, and the bus brakes to a halt when the driver leaves the wheel: load it once it stands still
            yield return Until(() => _game.View.SpeedKph < 0.2f && Mathf.Abs(_game.Lurch) < 0.3f, "the bus standing still", 60f);
            _game.Shift.Roof.Load(new Luggage { Id = 901, MassKg = 10f, HeightM = 0.4f });
            _game.Shift.Roof.Load(new Luggage { Id = 902, MassKg = 10f, HeightM = 0.4f });
            yield return Sim(0.3f);
            _game.StationAction();
            Assert.AreEqual(2, _game.Shift.Unstrapped, "the straps cannot be reached from the cabin");

            _walk = new CrewInput { Climb = true }; yield return Sim(0.3f); _walk = default; yield return Sim(0.3f);
            var rack = _game.CrewWorld.Layout.roofWork;
            float end = Time.time + 10f;
            while (Time.time < end && !_game.CrewWorld.CanUseRoofWork(Of(_game.Me)))
            {
                var s = Of(_game.Me); var to = new Vector2(rack.x - s.X, rack.z - s.Z).normalized;
                _walk = new CrewInput { MoveX = to.x, MoveZ = to.y }; yield return null;
            }
            _walk = default; yield return Sim(0.5f);
            Assert.IsTrue(_game.CrewWorld.CanUseRoofWork(Of(_game.Me)), "reached the rack");
            Assert.AreEqual(StationId.RoofOperator, _game.Station, "walking on the roof keeps the job");
            Assert.AreEqual(2, _game.BusArt.LuggageShown);
            Picture("roof_work");

            _game.StationAction(); _game.StationAction(); yield return Sim(0.3f);
            Assert.AreEqual(0, _game.Shift.Unstrapped, "strapped from the rack");
        }

        [UnityTest] public IEnumerator Choosing_A_Station_Says_What_Happens()
        {
            yield return Load();
            _game.AddCrew(Mate); _game.TakeStationFor(Mate, StationId.Conductor);
            yield return Sim(0.3f);
            _game.GoToStation(StationId.Conductor);
            Assert.AreEqual(StationId.Driver, _game.Station, "a taken station is refused");
            StringAssert.Contains(_game.Text("hud.role.conductor"), _game.Notice);
            _game.GoToStation(StationId.Mechanic);
            yield return Sim(0.3f);
            StringAssert.Contains(_game.Text("hud.role.mechanic"), _game.Notice);
            yield return Until(() => _game.Station == StationId.Mechanic, "arrives", 25f);
            yield return Sim(0.3f);
            Assert.AreEqual("", _game.Notice, "nothing left to say");
        }

        [UnityTest] public IEnumerator Eight_Crew_Sent_From_One_Spot_All_Reach_Their_Stations()
        {
            yield return Load();
            _game.TakeStation(StationId.Supervisor);
            var wanted = new[] { StationId.Driver, StationId.DoorOperator, StationId.Conductor, StationId.Mechanic, StationId.Entertainer, StationId.Navigator, StationId.RoofOperator };
            for (int i = 0; i < wanted.Length; i++) _game.AddCrew(new PlayerId((ulong)(i + 2)));      // they appear crowded in the aisle
            yield return Sim(0.5f);
            for (int i = 0; i < wanted.Length; i++) _game.GoToStationFor(new PlayerId((ulong)(i + 2)), wanted[i]);
            yield return Until(() =>
            {
                for (int i = 0; i < wanted.Length; i++) if (_game.StationOf(new PlayerId((ulong)(i + 2))) != wanted[i]) return false;
                return true;
            }, "everybody gets there", 30f);
            Assert.AreEqual(StationId.Supervisor, _game.Station, "the player already seated was not disturbed");
        }

        [UnityTest] public IEnumerator Eight_Crew_Stand_At_Eight_Stations_And_A_Picture_Is_Saved()
        {
            yield return Load();
            for (int i = 1; i < ShiftHud.Order.Length; i++) { var p = new PlayerId((ulong)(i + 1)); _game.AddCrew(p); _game.TakeStationFor(p, ShiftHud.Order[i]); }
            yield return Sim(1f);
            Assert.AreEqual(8, _game.Figures.Count);
            for (int i = 0; i < ShiftHud.Order.Length; i++)
            {
                var p = new PlayerId((ulong)(i + 1));
                Assert.AreEqual(ShiftHud.Order[i], _game.StationOf(p));
                Assert.IsTrue(_game.CrewWorld.CanUseStation(Of(p), ShiftHud.Order[i]), ShiftHud.Order[i] + " has room for its operator");
            }
            _game.SetFirstPerson(false); yield return null;      // first person is the default now; this picture is the chase view
            Picture("chase_view");
            _game.Camera.transform.position = _game.BusVisual.TransformPoint(new Vector3(6.5f, 10.5f, -1.5f));
            _game.Camera.transform.LookAt(_game.BusVisual.TransformPoint(new Vector3(0f, 0.6f, 0.2f)));
            var view = new PlayerId[8]; for (int i = 0; i < view.Length; i++) view[i] = new PlayerId((ulong)(i + 1));
            foreach (var p in view) _game.Figures.Of(p).Tag.transform.rotation = _game.Camera.transform.rotation;
            Picture("eight_crew");
        }

        void Picture(string name)
        {
            var camera = _game.Camera;
            var rt = new RenderTexture(1280, 800, 24); camera.targetTexture = rt; camera.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; camera.targetTexture = null;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "crew"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
