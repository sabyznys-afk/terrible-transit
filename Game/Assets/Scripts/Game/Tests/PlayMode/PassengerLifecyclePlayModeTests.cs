using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>G07: how a passenger moves between the kerb and the seat: the steps, standing up first, no sliding, skating or jumping.</summary>
    public class PassengerLifecyclePlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen" };
        Scene _scene; Transform _bus, _world; PassengerCrowd _crowd; GameObject[] _models; BusSeats _seats;
        float _queueShift;

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("LifecycleCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = Object.Instantiate(Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")).transform;
            foreach (var c in _bus.GetComponentsInChildren<Collider>()) c.enabled = false;
            _world = new GameObject("World").transform;
            _models = Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray();
            _seats = BusSeats.Read(_bus);
            _crowd = new PassengerCrowd(_models, _seats);
            _queueShift = 0f;
            SceneManager.SetActiveScene(previous);
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        static GameObject Load(string path) { var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path); Assert.IsNotNull(g, path); return g; }
        Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, stop * 40f - place + _queueShift), Quaternion.identity);
        readonly ShiftView _view = new ShiftView();
        void Show(DemoShift s, float lurch = 0f) { s.DoorwayOccupied ??= () => _crowd.DoorwayOccupied; _view.Read(s, 0f); _view.Lurch = lurch; _crowd.Tick(Step, _view, _bus, _world, Spot); }

        /// <summary>Stop 0 with the door open until the first rider is inside.</summary>
        PassengerCrowd.Rider FirstAboard(DemoShift s)
        {
            Show(s);
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            return _crowd.Of(s.Sim.Agents[0].Id);
        }

        IEnumerable<PassengerCrowd.Rider> Seated() => _crowd.Riders.Where(r => r.Aboard && r.Seat >= 0 && !r.Walking && !r.Leaving);

        PassengerCrowd.Rider SettledSeatedRider(DemoShift s)
        {
            FirstAboard(s);
            for (float t = 0; t < 40f; t += Step) { s.Tick(Step, 100f, 0f, null); Show(s); }
            return Seated().First();
        }

        [UnityTest] public IEnumerator Boarding_Plays_The_Board_Step_From_Kerb_To_Floor()
        {
            var s = new DemoShift(Stops);
            var r = FirstAboard(s);
            float? low = null, high = null;
            for (int i = 0; i < 200 && r.Walking; i++)
            {
                s.Tick(Step, 100f, 0f, null); Show(s);
                if (r.Figure.Pose != PassengerPose.board_step) continue;
                float y = r.Root.localPosition.y; low = Mathf.Min(low ?? y, y); high = Mathf.Max(high ?? y, y);
            }
            Assert.IsNotNull(low, "board_step played");
            Assert.Less(low.Value, _seats.Door.y - 0.15f, "starts below the floor");
            Assert.Greater(high.Value, _seats.Door.y - 0.08f, "ends at the floor");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Seated_Leaver_Stands_Up_Walks_And_Steps_Down()
        {
            var s = new DemoShift(Stops);
            var leaver = SettledSeatedRider(s);
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            s.Sim.Alight(leaver.Id);
            var order = new List<PassengerPose>(); float lowest = 10f; var root = leaver.Root;
            for (int i = 0; i < 300 && _crowd.Of(leaver.Id) != null; i++)
            {
                Show(s);
                if (root == null || _crowd.Of(leaver.Id) == null) break;
                if (order.Count == 0 || order[order.Count - 1] != leaver.Figure.Pose) order.Add(leaver.Figure.Pose);
                lowest = Mathf.Min(lowest, root.localPosition.y);
            }
            var said = string.Join(">", order);
            Assert.IsNull(_crowd.Of(leaver.Id), "gone: " + said);
            int up = order.IndexOf(PassengerPose.stand_up), walk = order.IndexOf(PassengerPose.walk), down = order.IndexOf(PassengerPose.exit_step);
            Assert.That(up >= 0 && walk > up && down > walk, "stand_up, walk, exit_step in that order: " + said);
            Assert.Less(lowest, 0.1f, "steps down to the kerb");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Leaver_Walks_Off_Down_The_Pavement_And_Stays_There_When_The_Bus_Leaves()
        {
            var s = new DemoShift(Stops);
            var leaver = SettledSeatedRider(s);
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            s.Sim.Alight(leaver.Id);
            var root = leaver.Root;
            var exit = _bus.TransformPoint(new Vector3(_seats.Door.x + 1.1f, 0f, _seats.Door.z));
            Vector3? previous = null; var last = exit; float farthest = 0f, worst = 0f; bool off = false;
            for (int i = 0; i < 600 && _crowd.Of(leaver.Id) != null; i++)
            {
                Show(s);
                if (root == null || _crowd.Of(leaver.Id) == null) break;
                var at = root.position;
                off |= Vector3.Distance(at, exit) < 0.02f;                  // the step is finished: both feet on the road
                if (!off) continue;
                _bus.position += _bus.forward * 0.5f;                        // the bus drives off at once
                if (previous.HasValue) worst = Mathf.Max(worst, Vector3.Distance(previous.Value, at));
                previous = last = at;
                farthest = Mathf.Max(farthest, Vector2.Distance(new Vector2(at.x, at.z), new Vector2(exit.x, exit.z)));
            }
            Assert.IsTrue(off, "stepped down to the kerb");
            Assert.IsNull(_crowd.Of(leaver.Id), "removed in the end");
            Assert.Greater(farthest, 3.5f, "walks away from the door before going");
            Assert.Greater(last.x, exit.x + 0.3f, "on the pavement side, clear of the kerb");
            Assert.Less(worst, 0.4f, "stays on the pavement: the bus does not drag them along");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Leaver_Goes_Down_While_The_Step_Down_Clip_Plays()
        {
            var s = new DemoShift(Stops);
            var leaver = SettledSeatedRider(s);
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            s.Sim.Alight(leaver.Id);
            float lowest = 10f; bool seen = false;
            for (int i = 0; i < 300 && _crowd.Of(leaver.Id) != null; i++)
            {
                Show(s);
                if (_crowd.Of(leaver.Id) == null) break;
                if (leaver.Figure.Pose != PassengerPose.exit_step || !leaver.Figure.Busy) continue;
                seen = true; lowest = Mathf.Min(lowest, leaver.Root.localPosition.y);
            }
            Assert.IsTrue(seen, "exit_step played");
            Assert.Less(lowest, _seats.Door.y - 0.15f, "the body comes down with the clip, not after it");
            yield return null;
        }

        [UnityTest] public IEnumerator Dropping_Off_The_List_Half_Way_Up_The_Step_Does_Not_Make_The_Model_Jump()
        {
            var s = new DemoShift(Stops);
            var r = FirstAboard(s);
            for (int i = 0; i < 200 && !(r.Figure.Pose == PassengerPose.board_step && r.Root.localPosition.y > 0.08f); i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            Assert.AreEqual(PassengerPose.board_step, r.Figure.Pose, "caught on the step");
            var last = r.Root.localPosition; float worst = 0f;
            for (int i = 0; i < 40 && _crowd.Of(r.Id) != null; i++)
            {
                _view.Read(s, 0f);
                for (int k = _view.Passengers.Count - 1; k >= 0; k--) if (_view.Passengers[k].Id == r.Id) _view.Passengers.RemoveAt(k);
                _crowd.Tick(Step, _view, _bus, _world, Spot);
                if (_crowd.Of(r.Id) == null || r.Root.parent != _bus) break;
                worst = Mathf.Max(worst, Vector3.Distance(last, r.Root.localPosition)); last = r.Root.localPosition;
            }
            Assert.Less(worst, 0.4f, "moves on from where they are");
            yield return null;
        }

        [UnityTest] public IEnumerator Losing_A_Seat_Stands_Up_Before_Walking_Away()
        {
            var s = new DemoShift(Stops);
            var r = SettledSeatedRider(s);
            var at = r.Root.localPosition;
            void WithoutSeat()
            {
                _view.Read(s, 0f);
                for (int i = 0; i < _view.Passengers.Count; i++)
                    if (_view.Passengers[i].Id == r.Id) { var p = _view.Passengers[i]; p.HoldsSeat = false; _view.Passengers[i] = p; }
                _crowd.Tick(Step, _view, _bus, _world, Spot);
            }
            WithoutSeat();
            Assert.AreEqual(PassengerPose.stand_up, r.Figure.Pose);
            for (int i = 0; i < 5; i++) WithoutSeat();
            Assert.Less(Vector3.Distance(at, r.Root.localPosition), 0.02f, "stays put while getting up");
            for (int i = 0; i < 20; i++) WithoutSeat();
            Assert.Greater(Vector3.Distance(at, r.Root.localPosition), 0.2f, "then walks to the standing place");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Walker_Knocked_Down_Does_Not_Slide_And_Gets_Up_Before_Walking_On()
        {
            var s = new DemoShift(Stops);
            var r = FirstAboard(s);
            for (int i = 0; i < 100 && !(r.Walking && r.Figure.Pose == PassengerPose.walk && r.Root.localPosition.y > _seats.Door.y - 0.01f); i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            Assert.IsTrue(r.Walking && r.Figure.Pose == PassengerPose.walk, "walking inside: " + r.Figure.Pose);
            Assert.IsTrue(_crowd.Knock(r.Id, Vector3.right * 6f));
            var at = r.Root.localPosition;
            var order = new List<PassengerPose>(); float slid = 0f;
            for (int i = 0; i < 60; i++)
            {
                s.Tick(Step, 100f, 0f, null); Show(s);
                var pose = r.Figure.Pose;
                if (order.Count == 0 || order[order.Count - 1] != pose) order.Add(pose);
                if (pose == PassengerPose.fall || pose == PassengerPose.get_up) slid = Mathf.Max(slid, Vector3.Distance(at, r.Root.localPosition));
            }
            Assert.Less(slid, 0.02f, "no sliding while down");
            Assert.That(order.IndexOf(PassengerPose.get_up), Is.GreaterThanOrEqualTo(0), "gets up: " + string.Join(">", order));
            Assert.Less(order.IndexOf(PassengerPose.fall), order.IndexOf(PassengerPose.get_up));
            yield return null;
        }

        [UnityTest] public IEnumerator Walk_Playback_Matches_The_Ground_Speed_For_Each_Body_Size()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 8; i++) s.Sim.Add(new PassengerAgent(900 + i, Names[i], new RuleCardData { CardId = "w" + i, ArchetypeId = Names[i] }));
            var last = new Dictionary<int, Vector3>(); var checkedOn = new HashSet<string>();
            for (int t = 0; t < 120; t++)
            {
                s.Tick(Step, 200f, 0f, null); Show(s);
                foreach (var r in _crowd.Riders.Where(r => r.Aboard))
                {
                    var now = r.Root.localPosition;
                    if (last.TryGetValue(r.Id, out var was) && r.Walking && r.Figure.Pose == PassengerPose.walk)
                    {
                        float speed = Vector3.Distance(was, now) / Step;
                        if (speed > 0.95f * PassengerCrowd.WalkSpeed * r.Gait.Pace)     // a full stride, not the end of a leg
                        {
                            float made = PassengerGait.ClipGroundSpeed(r.Figure.Animator);
                            Assert.AreEqual(speed, made * r.Figure.Animator.speed, speed * 0.12f, r.Archetype + " skates");
                            checkedOn.Add(r.Archetype);
                        }
                    }
                    last[r.Id] = now;
                }
            }
            Assert.GreaterOrEqual(checkedOn.Count, 6, "measured several body sizes");
            yield return null;
        }

        [UnityTest] public IEnumerator The_Queue_At_A_Stop_Walks_Forward_Instead_Of_Jumping()
        {
            var s = new DemoShift(Stops); Show(s);
            var r = _crowd.Riders.First(x => !x.Aboard);
            var was = r.Root.position;
            _queueShift = 1.5f; float worst = 0f; bool walked = false;
            for (int i = 0; i < 30; i++)
            {
                Show(s);
                worst = Mathf.Max(worst, Vector3.Distance(was, r.Root.position)); was = r.Root.position;
                walked |= r.Figure.Pose == PassengerPose.walk;
            }
            Assert.Less(worst, 0.3f, "no jump");
            Assert.IsTrue(walked, "walks there");
            Assert.AreEqual(PassengerPose.idle, r.Figure.Pose, "and stops");
            yield return null;
        }

        [UnityTest] public IEnumerator Walkers_Going_The_Same_Way_Keep_Apart_And_All_Arrive()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 8; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "k" + i, ArchetypeId = "carl" }));
            float closest = 10f; string pair = "";
            for (int t = 0; t < 400; t++)
            {
                s.Tick(Step, 200f, 0f, null); Show(s);
                var moving = _crowd.Riders.Where(r => r.Aboard && r.Walking && r.Figure.Pose == PassengerPose.walk).ToList();
                if (t < 15) continue;                           // they all appear at the door together in this set-up
                for (int i = 0; i < moving.Count; i++)
                    for (int j = i + 1; j < moving.Count; j++)
                    {
                        float d = Vector3.Distance(moving[i].Root.localPosition, moving[j].Root.localPosition);
                        if (d >= closest) continue;
                        closest = d; pair = $" (t={t} #{moving[i].Id} at {moving[i].Root.localPosition:F2} and #{moving[j].Id} at {moving[j].Root.localPosition:F2})";
                    }
            }
            Assert.Greater(closest, 0.3f, "two people walking do not occupy the same spot" + pair);
            Assert.IsTrue(_crowd.Riders.Where(r => r.Aboard).All(r => !r.Walking), "nobody is stuck in the aisle");
            yield return null;
        }

        [Test] public void Every_Launch_Archetype_Has_Its_Own_Way_Of_Moving()
        {
            string[] launch = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron_and_rhonda", "tina", "ian", "sid" };
            var gaits = launch.Select(PassengerGait.For).ToList();
            Assert.AreEqual(launch.Length, gaits.Select(g => (g.Pace, g.Lean, g.HeadTilt, g.ArmsOut)).Distinct().Count(), "no two alike");
            Assert.Less(PassengerGait.For("gertrude").Pace, PassengerGait.For("karen").Pace, "the old lady is slower");
            Assert.That(gaits.All(g => g.Pace >= 0.7f && g.Pace <= 1.25f && Mathf.Abs(g.Lean) <= 18f));
        }

        /// <summary>Measured on the drawn mesh, not the skeleton: the models carry a seated reshape that moves the skin away from the bones.</summary>
        [UnityTest] public IEnumerator Seated_Feet_Are_Drawn_On_The_Floor()
        {
            PassengerFigure.CullOffscreen = false;
            var mesh = new Mesh();
            try
            {
                var s = new DemoShift(Stops);
                SettledSeatedRider(s);
                var riders = Seated().ToArray();
                foreach (var r in riders) r.Figure.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // sitting down blends over game time (clip cross-fade, hip height, pose shapes), so wait in seconds: frames can be 2 ms
                for (float until = Time.time + 1f; Time.time < until; ) { Show(s); yield return null; }
                int checkedRiders = 0;
                foreach (var r in riders)
                {
                    if (r.Figure.Pose != PassengerPose.sit_idle && r.Figure.Pose != PassengerPose.sleep) continue;
                    var skin = r.Figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(k => k.name == "body");
                    skin.BakeMesh(mesh, true);
                    float low = mesh.vertices.Min(v => (skin.transform.position + skin.transform.rotation * v).y) - r.Root.position.y;
                    Assert.That(low, Is.InRange(-0.03f, 0.03f), r.Archetype + " " + r.Figure.Pose + ": lowest drawn point above its floor");
                    checkedRiders++;
                }
                Assert.Greater(checkedRiders, 2, "several people were sitting");
            }
            finally { PassengerFigure.CullOffscreen = true; Object.Destroy(mesh); }
        }
    }
#endif
}
