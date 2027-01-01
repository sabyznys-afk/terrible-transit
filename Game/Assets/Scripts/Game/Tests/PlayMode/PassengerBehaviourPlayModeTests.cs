using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>DR-0030: back to their place after a fall, turning to the bus at a stop, turning instead of snapping, looking up on a jolt, waiting at a shut door.</summary>
    public class PassengerBehaviourPlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen" };
        Scene _scene; Transform _bus, _world; PassengerCrowd _crowd; BusSeats _seats; bool _cull;

        float _capture;

        [SetUp] public void SetUp()
        {
            // the ragdoll's get-up timers count frame time: let it pass at the same rate as the steps the test takes
            _capture = Time.captureDeltaTime; Time.captureDeltaTime = Step;
            _cull = PassengerFigure.CullOffscreen;
            _scene = SceneManager.CreateScene("BehaviourCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = Object.Instantiate(Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")).transform;
            foreach (var c in _bus.GetComponentsInChildren<Collider>()) c.enabled = false;
            _world = new GameObject("World").transform;
            _seats = BusSeats.Read(_bus);
            _crowd = new PassengerCrowd(Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray(), _seats);
            SceneManager.SetActiveScene(previous);
        }

        [UnityTearDown] public IEnumerator TearDown() { PassengerFigure.CullOffscreen = _cull; Time.captureDeltaTime = _capture; yield return SceneManager.UnloadSceneAsync(_scene); }

        static GameObject Load(string path) { var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path); Assert.IsNotNull(g, path); return g; }
        static Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, stop * 40f - place), Quaternion.identity);
        readonly ShiftView _view = new ShiftView();
        void Show(DemoShift s, float lurch = 0f) { s.DoorwayOccupied ??= () => _crowd.DoorwayOccupied; _view.Read(s, 0f); _view.Lurch = lurch; _crowd.Tick(Step, _view, _bus, _world, Spot); }
        /// <summary>Between stops, everybody kept content (nobody gets off early while a test is watching them).</summary>
        void Run(DemoShift s, float seconds) { for (float t = 0; t < seconds; t += Step) { foreach (var a in s.Sim.Agents) s.Sim.AdjustMood(a.Id, 1f); s.Tick(Step, 200f, 0f, null); Show(s); } }
        static DemoShift WithCarls(int count)
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < count; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "h" + i, ArchetypeId = "carl" }));
            return s;
        }
        IEnumerable<PassengerCrowd.Rider> Standing() => _crowd.Riders.Where(r => r.Aboard && r.Seat < 0 && r.Standing >= 0 && !r.Walking);
        float OffPlace(PassengerCrowd.Rider r) { var d = r.Root.localPosition - _crowd.PlaceOf(r); d.y = 0f; return d.magnitude; }
        float OffFront(PassengerCrowd.Rider r) => Vector3.Angle(_bus.InverseTransformDirection(r.Root.forward), Vector3.forward);

        [UnityTest] public IEnumerator A_Rider_Who_Gets_Up_Away_From_Their_Place_Walks_Back_To_It()
        {
            var s = WithCarls(24);
            Run(s, 45f); yield return null;
            var one = Standing().First();
            Assert.IsTrue(_crowd.Knock(one.Id, Vector3.forward * 6f));
            // where a tumbling body might have landed: in the aisle, a metre back
            var landed = new Vector3(0f, one.Root.localPosition.y, one.Root.localPosition.z - 1f);
            one.Root.localPosition = landed;
            float early = 0f; bool walked = false;
            for (int i = 0; i < 200; i++)
            {
                Run(s, Step);
                var pose = one.Figure.Pose;
                if (pose == PassengerPose.fall || pose == PassengerPose.get_up) early = Mathf.Max(early, Vector3.Distance(landed, one.Root.localPosition));
                walked |= pose == PassengerPose.walk;
            }
            Assert.Less(early, 0.02f, "stays where they are until they are up");
            Assert.IsTrue(walked, "walks, not slides");
            Assert.IsFalse(one.Walking, "arrived");
            Assert.Less(OffPlace(one), 0.05f, "back at their own place");
            Assert.Less(OffFront(one), 2f, "facing the front again");
        }

        [UnityTest] public IEnumerator A_Walker_Thrown_Aside_Goes_Back_By_The_Aisle()
        {
            var s = WithCarls(8);
            float aisle = _seats.Door.z - 1.5f;
            PassengerCrowd.Rider one = null;
            for (int i = 0; i < 200 && one == null; i++)
            {
                Run(s, Step);
                one = _crowd.Riders.FirstOrDefault(r => r.Aboard && r.Walking && r.Figure.Pose == PassengerPose.walk && Mathf.Abs(r.Root.localPosition.x) < 0.05f && r.Root.localPosition.z < aisle);
            }
            Assert.IsNotNull(one, "somebody walking down the aisle");
            Assert.IsTrue(_crowd.Knock(one.Id, Vector3.right * 6f));
            var landed = one.Root.localPosition; landed.x = 0.9f; one.Root.localPosition = landed;     // thrown in among the seats
            bool inAisle = false;
            for (int i = 0; i < 400 && (i < 5 || one.Walking || one.Figure.Busy); i++)
            {
                Run(s, Step);
                inAisle |= Mathf.Abs(one.Root.localPosition.x) < 0.05f;
                if (!inAisle) Assert.AreEqual(landed.z, one.Root.localPosition.z, 0.02f, "out into the aisle first, not across the seats");
            }
            Assert.IsTrue(inAisle, "by the aisle");
            Assert.IsFalse(one.Walking, "arrived");
            Assert.Less(OffPlace(one), 0.05f, "at their own place");
            yield return null;
        }

        /// <summary>One hard stop with real ragdolls, then calm until everybody is on their feet.</summary>
        IEnumerator Throw(DemoShift s)
        {
            var layout = TerribleTransit.Crew.CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json"));
            _crowd.Physics = new RagdollWorld(layout, _world); _crowd.Physics.Snap(_bus.position, _bus.rotation);
            var ps = _scene.GetPhysicsScene();
            Run(s, 45f); yield return null;
            float until = Time.time + 12f; int frames = 0;
            for (; Time.time < until; frames++)
            {
                Show(s, frames < 20 ? -7f : 0f);                                    // the simulation stands still: only the bodies move
                _crowd.Physics.Follow(_bus.position, _bus.rotation, Step);
                for (int k = 0; k < 5; k++) ps.Simulate(0.02f);
                yield return null;
                if (frames > 60 && _crowd.Tumbles > 0 && _crowd.Riders.All(r => r.Tumble == null || r.Tumble.Current == SkeletonRagdoll.Phase.Animated)) break;
            }
            Assert.Greater(_crowd.Tumbles, 0, "somebody was thrown");
            Assert.AreEqual(0, _crowd.TumblingNow, "everybody got up");
        }

        [UnityTest] public IEnumerator Riders_Thrown_As_Ragdolls_All_End_Up_Back_At_Their_Places()
        {
            var s = WithCarls(24);
            yield return Throw(s);
            for (float t = 0; t < 30f; t += Step) Show(s);
            var thrown = _crowd.Riders.Where(r => r.Aboard && r.Tumble != null).ToList();
            Assert.Greater(thrown.Count, 0);
            foreach (var r in thrown)
            {
                Assert.IsFalse(r.Walking, "arrived " + r.Id);
                Assert.Less(OffPlace(r), 0.05f, "back at their own place " + r.Id);
                Assert.AreEqual(_bus, r.Root.parent, "in the bus again " + r.Id);
            }
        }

        [UnityTest] public IEnumerator A_Rider_Who_Once_Fell_Still_Holds_The_Door_On_The_Way_Out()
        {
            var s = WithCarls(24);
            yield return Throw(s);
            for (float t = 0; t < 30f; t += Step) Show(s);
            Assert.IsFalse(_crowd.DoorwayOccupied, "nobody in the doorway yet");
            var leaver = _crowd.Riders.First(r => r.Aboard && r.Tumble != null);
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            s.Sim.Alight(leaver.Id);
            Show(s);
            Assert.IsTrue(_crowd.DoorwayOccupied, "the door waits for them like for anybody else");
        }

        [UnityTest] public IEnumerator A_Waiting_Rider_Turns_To_The_Bus_As_It_Comes_And_Back_When_It_Is_Gone()
        {
            var s = new DemoShift(Stops);
            var far = new Vector3(0f, 0f, -300f);
            _bus.position = far; Show(s);
            var at = Spot(0, 0).position;
            var r = _crowd.Riders.First(x => !x.Aboard && Vector3.Distance(x.Root.position, at) < 0.1f);
            Show(s);
            Assert.Less(Quaternion.Angle(r.Root.rotation, Quaternion.identity), 0.5f, "a bus far away: they stand as the stop has them");

            _bus.position = new Vector3(0f, 0f, -20f);
            var to = _bus.TransformPoint(_seats.Door) - at; to.y = 0f;
            Show(s);
            float first = Quaternion.Angle(r.Root.rotation, Quaternion.identity);
            Assert.That(first, Is.InRange(1f, PassengerCrowd.WatchTurnDegreesPerSec * Step + 0.5f), "starts to turn, no snap");
            for (int i = 0; i < 20; i++) Show(s);
            Assert.Less(Vector3.Angle(r.Root.forward, to), 2f, "facing the front door");
            Assert.Less(Vector3.Distance(r.Root.position, at), 0.01f, "without leaving their place");

            _bus.position = far;
            for (int i = 0; i < 20; i++) Show(s);
            Assert.Less(Quaternion.Angle(r.Root.rotation, Quaternion.identity), 0.5f, "and back");
            yield return null;
        }

        [UnityTest] public IEnumerator Nobody_Snaps_Round_While_Boarding_And_Settling()
        {
            var s = new DemoShift(Stops); Show(s);
            var last = new Dictionary<int, Quaternion>(); float worst = 0f; string who = ""; bool turned = false;
            for (int i = 0; i < 500; i++)
            {
                s.Tick(Step, 100f, 0f, null); Show(s);
                foreach (var r in _crowd.Riders)
                {
                    var now = r.Root.rotation;
                    if (last.TryGetValue(r.Id, out var was))
                    {
                        float d = Quaternion.Angle(was, now); turned |= d > 5f;
                        if (d > worst) { worst = d; who = $"{r.Id} at frame {i}, {r.Figure.Pose}"; }
                    }
                    last[r.Id] = now;
                }
            }
            Assert.Greater(s.Aboard, 0, "somebody boarded");
            Assert.IsTrue(turned, "and turned on the way");
            Assert.Less(worst, PassengerCrowd.TurnDegreesPerSec * Step + 2f, "a turn takes time: " + who);
            yield return null;
        }

        /// <summary>One crowd frame with the door and the speed as given; the simulation stands still.</summary>
        void Frame(DemoShift s, DoorState door, float kph = 0f) { _view.Read(s, 0f); _view.Door = door; _view.SpeedKph = kph; _crowd.Tick(Step, _view, _bus, _world, Spot); }

        PassengerCrowd.Rider StartsToBoard(DemoShift s)
        {
            Show(s);
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            var r = _crowd.Of(s.Sim.Agents[0].Id);
            Assert.IsTrue(r.Aboard && r.Walking && r.Root.localPosition.x > _seats.Door.x + 1f, "set off from the stop, still outside");
            return r;
        }

        [UnityTest] public IEnumerator A_Boarding_Passenger_Waits_Outside_A_Shut_Door_Until_It_Opens()
        {
            var s = new DemoShift(Stops);
            var r = StartsToBoard(s);
            for (int i = 0; i < 200; i++) Frame(s, DoorState.Closed);
            Assert.Greater(r.Root.localPosition.x, _seats.Door.x + 0.5f, "never through the shut door");
            Assert.Less(r.Root.localPosition.y, _seats.Door.y - 0.05f, "nor up the step");
            Assert.IsTrue(r.Walking, "still means to get on");
            Assert.AreEqual(PassengerPose.idle, r.Figure.Pose, "stands and waits");
            for (int i = 0; i < 300 && r.Walking; i++) Frame(s, DoorState.Open);
            Assert.IsFalse(r.Walking, "walked in once it opened");
            Assert.Less(r.Root.localPosition.x, _seats.Door.x, "inside");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Bus_That_Drives_Off_Does_Not_Tow_The_Passenger_Outside_Its_Door()
        {
            var s = new DemoShift(Stops);
            var r = StartsToBoard(s);
            for (int i = 0; i < 200; i++) Frame(s, DoorState.Closed);
            Assert.Greater(r.Root.localPosition.x, _seats.Door.x + 0.5f, "set-up: waiting outside");
            Frame(s, DoorState.Closed, 20f);
            Assert.Less(r.Root.localPosition.x, _seats.Door.x + 0.05f, "inside, as the simulation has them");
            for (int i = 0; i < 300 && r.Walking; i++) Frame(s, DoorState.Closed, 20f);
            Assert.IsFalse(r.Walking, "on from the door");
            Assert.Less(Mathf.Abs(r.Root.localPosition.x), _seats.Door.x - 0.2f, "well inside the bus");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Jolt_Makes_Riders_Put_Down_What_They_Were_Doing()
        {
            PassengerFigure.CullOffscreen = false;          // no camera looks at them
            var s = WithCarls(24);
            Run(s, 45f); yield return null;
            bool Busy() => _crowd.Riders.Any(r => r.Aboard && r.Figure.Acting != IdleAction.None);
            for (int i = 0; i < 600 && !Busy(); i++) { Show(s); yield return null; }
            Assert.IsTrue(Busy(), "somebody has something to do");
            for (float until = Time.time + 1f; Time.time < until; ) { Show(s, -3f); yield return null; }
            var still = _crowd.Riders.Where(r => r.Aboard && r.Figure.Acting != IdleAction.None).Select(r => r.Id + " " + r.Figure.Acting).ToList();
            Assert.IsEmpty(still, string.Join(", ", still));
        }
    }
#endif
}
