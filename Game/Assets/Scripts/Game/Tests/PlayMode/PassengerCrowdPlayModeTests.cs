using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>The passenger models doing what the simulation says: boarding, walking to a seat, reacting, leaving.</summary>
    public class PassengerCrowdPlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen" };
        Scene _scene; Transform _bus, _world; PassengerCrowd _crowd; GameObject[] _models;

        float _capture;

        [SetUp] public void SetUp()
        {
            // the ragdoll's get-up timers count frame time: let it pass at the same rate as the steps the test takes
            _capture = Time.captureDeltaTime; Time.captureDeltaTime = Step;
            _scene = SceneManager.CreateScene("CrowdCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = Object.Instantiate(Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")).transform;
            foreach (var c in _bus.GetComponentsInChildren<Collider>()) c.enabled = false;
            _world = new GameObject("World").transform;
            _models = Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray();
            _crowd = new PassengerCrowd(_models, BusSeats.Read(_bus));
            SceneManager.SetActiveScene(previous);
        }

        [UnityTearDown] public IEnumerator TearDown() { Time.captureDeltaTime = _capture; yield return SceneManager.UnloadSceneAsync(_scene); }

        static GameObject Load(string path)
        {
            var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(g, path); return g;
        }

        static Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, stop * 40f - place), Quaternion.identity);
        readonly ShiftView _view = new ShiftView();
        void Show(DemoShift s, float lurch = 0f) { s.DoorwayOccupied ??= () => _crowd.DoorwayOccupied; _view.Read(s, 0f); _view.Lurch = lurch; _crowd.Tick(Step, _view, _bus, _world, Spot); }
        void Run(DemoShift s, float at, float seconds, float lurch = 0f) { for (float t = 0; t < seconds; t += Step) { s.Tick(Step, at, 0f, null); Show(s, lurch); } }

        [Test] public void Every_Model_Is_A_Humanoid_With_Three_Levels_Of_Detail_Inside_The_Budget()
        {
            var budget = new[] { 4000, 2000, 700 };
            foreach (var model in _models)
            {
                var figure = model.GetComponent<PassengerFigure>();
                Assert.IsTrue(figure.Animator.avatar.isHuman && figure.Animator.avatar.isValid, model.name);
                var lods = model.GetComponent<LODGroup>().GetLODs();
                Assert.AreEqual(3, lods.Length, model.name);
                for (int level = 0; level < 3; level++)
                {
                    long Tris(Renderer r) => ((SkinnedMeshRenderer)r).sharedMesh.GetIndexCount(0) / 3;
                    // one face and one hairstyle are shown at a time
                    var shown = lods[level].renderers.Where(r => (!r.name.StartsWith("face_") || r.name.StartsWith("face_calm")) && !r.name.StartsWith("hair_b"));
                    Assert.LessOrEqual(shown.Sum(Tris), budget[level], model.name + " LOD" + level);
                }
            }
        }

        [UnityTest] public IEnumerator Clips_Actually_Move_The_Body()
        {
            var seen = new List<string>();
            var g = Object.Instantiate(_models[0]); SceneManager.MoveGameObjectToScene(g, _scene);
            var animator = g.GetComponent<Animator>(); animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var figure = g.GetComponent<PassengerFigure>();
            Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            yield return null;
            Vector3 Hips() => g.transform.InverseTransformPoint(Bone(HumanBodyBones.Hips).position);
            Vector3 Hand() => g.transform.InverseTransformPoint(Bone(HumanBodyBones.RightHand).position);
            Vector3 Head() => g.transform.InverseTransformPoint(Bone(HumanBodyBones.Head).position);
            IEnumerator Pose(PassengerPose p) { figure.Play(p, 0f); animator.Play(p.ToString(), 0, p == PassengerPose.walk ? 0.25f : 0.999f); animator.Update(0f); yield return null; }

            yield return Pose(PassengerPose.idle); animator.Play("idle", 0, 0f); animator.Update(0f);
            float standing = Hips().y, headStanding = Head().y;
            Assert.Greater(standing, 0.6f, "stands on its feet"); Assert.Less(Hand().y, standing + 0.2f, "arms hang, not a T-pose");
            animator.Play("sit_idle", 0, 0f); animator.Update(0f); Assert.Less(Hips().y, standing - 0.12f, "sits lower");
            animator.Play("idle_hold_rail", 0, 0f); animator.Update(0f); Assert.Greater(Hand().y, headStanding - 0.15f, "reaches for the rail");
            animator.Play("fall", 0, 0.99f); animator.Update(0f); Assert.Less(Head().y, 0.6f, "ends on the floor");
            animator.Play("get_up", 0, 0.99f); animator.Update(0f); Assert.AreEqual(headStanding, Head().y, 0.1f, "and gets up again");
            Object.Destroy(g);
        }

        [Test] public void A_Case_Strikes_Only_When_Fast_Free_Low_Close_And_Coming_Towards()
        {
            var b = new LooseBags.Bag { X = 0f, Z = 0f, Y = 1f, VZ = LooseBags.KnockSpeed + 0.5f };
            Assert.IsTrue(LooseBags.Strikes(b, 0f, 0.3f));
            Assert.IsFalse(LooseBags.Strikes(b, 0f, -0.3f), "flying away from them");
            Assert.IsFalse(LooseBags.Strikes(b, 0f, LooseBags.KnockReach + 0.1f), "not there yet");
            b.Y = LooseBags.KnockHeight + 0.1f; Assert.IsFalse(LooseBags.Strikes(b, 0f, 0.3f), "over their head"); b.Y = 1f;
            b.Carrier = 5; Assert.IsFalse(LooseBags.Strikes(b, 0f, 0.3f), "in somebody's hands"); b.Carrier = 0;
            b.VZ = LooseBags.KnockSpeed - 0.5f; Assert.IsFalse(LooseBags.Strikes(b, 0f, 0.3f), "too slow to hurt");
        }

        [UnityTest] public IEnumerator A_Flying_Case_Knocks_A_Standing_Passenger_Over_Once()
        {
            var s = new DemoShift(Stops);
            Show(s);
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            var rider = _crowd.Of(s.Sim.Agents[0].Id);
            Assert.IsTrue(rider.Aboard && rider.Seat < 0, "on their feet, just inside the door");
            var at = rider.Root.localPosition;
            var bag = new LooseBags.Bag { X = at.x, Z = at.z - 0.3f, Y = 1f, VZ = 7f, Airborne = true };
            int falls = _crowd.Falls;
            Assert.AreSame(rider, _crowd.StrikeWith(bag));
            Assert.AreEqual(falls + 1, _crowd.Falls);
            Assert.AreEqual(PassengerPose.fall, rider.Figure.Pose, "no ragdoll world here, so the authored fall");
            Assert.Less(bag.VZ, 0f, "the case bounces off");
            bag.VZ = 7f;
            Assert.AreNotSame(rider, _crowd.StrikeWith(bag), "not again while they are still down");
            Assert.IsFalse(_crowd.Knock(-12345, Vector3.forward), "nobody by that number");
            yield return null;
        }

        [UnityTest] public IEnumerator Passengers_Board_Walk_To_Their_Own_Seat_Sit_Down_And_Leave()
        {
            var s = new DemoShift(Stops);
            Show(s);
            int waiting = s.Waiting(0).Count;
            Assert.AreEqual(s.StopCount > 0 ? Enumerable.Range(0, s.StopCount).Sum(i => s.Waiting(i).Count) : 0, _crowd.Riders.Count(), "everybody waiting is drawn");
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            var first = _crowd.Of(s.Sim.Agents[0].Id);
            Assert.IsTrue(first.Aboard && first.Walking, "walks in through the door");
            Assert.AreEqual(_bus, first.Root.parent);
            Run(s, 100f, 40f);
            yield return null;
            var riders = _crowd.Riders.Where(r => r.Aboard).ToList();
            Assert.AreEqual(waiting, riders.Count);
            Assert.IsTrue(riders.All(r => !r.Walking), "everybody arrived");
            var seated = riders.Where(r => r.Seat >= 0).ToList();
            Assert.Greater(seated.Count, 0);
            Assert.AreEqual(seated.Count, seated.Select(r => r.Seat).Distinct().Count(), "one person per seat");
            Assert.IsTrue(seated.All(r => r.Figure.Pose == PassengerPose.sit_idle || r.Figure.Pose == PassengerPose.sleep || r.Figure.Pose == PassengerPose.sit_down));

            var leaver = seated[0];
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);                    // people leave at a stop with the door open
            s.Sim.Alight(leaver.Id);
            Show(s); Assert.IsTrue(leaver.Leaving);
            for (int i = 0; i < 250 && _crowd.Of(leaver.Id) != null; i++) Show(s);
            Assert.IsNull(_crowd.Of(leaver.Id), "gone after walking out");
        }

        [UnityTest] public IEnumerator Standing_Passengers_Stumble_And_Fall_With_Hard_Driving_And_Recover()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "f" + i, ArchetypeId = "carl" }));
            Run(s, 200f, 45f); yield return null;
            var standing = _crowd.Riders.Where(r => r.Aboard && r.Seat < 0 && !r.Walking).ToList();
            Assert.Greater(standing.Count, 0, "more people than seats leaves some standing");
            var one = standing[0];
            Run(s, 200f, 0.4f, -4.5f); Assert.AreEqual(PassengerPose.react_lurch, one.Figure.Pose);
            Run(s, 200f, 3f); Run(s, 200f, 0.5f, -7f); Assert.AreEqual(PassengerPose.fall, one.Figure.Pose);
            Run(s, 200f, 1.6f); Assert.AreEqual(PassengerPose.get_up, one.Figure.Pose);
            Run(s, 200f, 3f);
            Assert.That(one.Figure.Pose, Is.EqualTo(PassengerPose.idle_hold_rail).Or.EqualTo(PassengerPose.angry_idle));
        }

        // DR-0032 replaces DR-0026's "a full service brake drops nobody": careful driving drops nobody, a full-pedal stop can
        [UnityTest] public IEnumerator Careful_Braking_Drops_Nobody_And_A_Full_Pedal_Stop_Drops_Somebody_Holding_Nothing()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) s.Sim.Add(new PassengerAgent(900 + i, "sally", new RuleCardData { CardId = "b" + i, ArchetypeId = "sally" }));
            Run(s, 200f, 45f); yield return null;
            var standing = _crowd.Riders.Where(r => r.Aboard && r.Seat < 0 && !r.Walking).ToList();
            Assert.Greater(standing.Count, 0);
            int falls = _crowd.Falls;
            Run(s, 200f, 2f, -TerribleTransit.Stations.DrivingController.LiftOffMps2);
            Assert.AreEqual(falls, _crowd.Falls, "lifting off throws nobody down");
            bool stumbled = false;
            for (int i = 0; i < 8; i++) { Run(s, 200f, 0.25f, -3f); stumbled |= standing[0].Figure.Pose == PassengerPose.react_lurch; }
            Assert.IsTrue(stumbled, "they feel a firm brake");
            Assert.AreEqual(falls, _crowd.Falls, "and keep their feet");
            Run(s, 200f, 2f, -TerribleTransit.Sim.HandlingProfiles.City.MaxBrakeMps2);
            Assert.Greater(_crowd.Falls, falls, "an emergency stop drops somebody (no rails or poles without a layout)");
        }

        [UnityTest] public IEnumerator Standing_Passengers_Sway_With_The_Bus_And_Straighten_Again()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "w" + i, ArchetypeId = "carl" }));
            Run(s, 200f, 45f); yield return null;
            var one = _crowd.Riders.First(r => r.Aboard && r.Seat < 0 && !r.Walking);
            Run(s, 200f, 1f, -2f);
            var up = _bus.InverseTransformDirection(one.Root.up);
            Assert.Greater(up.z, 0.02f, "braking tips them forward");
            Assert.Less(Vector3.Angle(up, Vector3.up), PassengerCrowd.LeanMax + 0.5f, "a sway, not a fall");
            _crowd.Lateral = 2f; Run(s, 200f, 1f);
            Assert.Less(_bus.InverseTransformDirection(one.Root.up).x, -0.02f, "and out of a bend");
            _crowd.Lateral = 0f; Run(s, 200f, 1f);
            Assert.Less(Vector3.Angle(_bus.InverseTransformDirection(one.Root.up), Vector3.up), 0.5f, "upright again");
        }

        // 3 m/s2 of braking is above the flinch level for most riders (2.5) but thick-skinned Carl keeps his balance 1.3 times better (PassengerCrowd.Rider.Brace)
        IEnumerator Brake(string who, System.Action<PassengerCrowd.Rider> check)
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) { var a = i < 22 ? "carl" : who; s.Sim.Add(new PassengerAgent(900 + i, a, new RuleCardData { CardId = "n" + i, ArchetypeId = a })); }
            Run(s, 200f, 45f); yield return null;
            var one = _crowd.Riders.FirstOrDefault(r => r.Id >= 922 && r.Aboard && r.Seat < 0 && !r.Walking);
            Assert.IsNotNull(one, "one of the last two stands: " + string.Join(",", _crowd.Riders.Where(r => r.Aboard && r.Seat < 0 && !r.Walking).Select(r => r.Id)));
            Run(s, 200f, 0.6f, -3f); check(one);
        }
        [UnityTest] public IEnumerator A_Clients_Riders_Fall_Only_When_The_Host_Says_So()
        {
            _crowd.FollowFalls = true;
            var s = new DemoShift(Stops);
            Run(s, 0f, 1f); Run(s, 100f, 20f); Run(s, 200f, 45f); yield return null;
            var rider = _crowd.Riders.First(r => r.Aboard && r.Seat < 0 && !r.Walking);
            int falls = _crowd.Falls;
            Run(s, 200f, 8f, -7f);
            Assert.AreEqual(falls, _crowd.Falls, "the brake alone drops nobody on a client");
            _view.Read(s, 0f); _view.Lurch = 0f;
            for (int i = 0; i < _view.Passengers.Count; i++)
                if (_view.Passengers[i].Id == rider.Id) { var p = _view.Passengers[i]; p.Down = true; _view.Passengers[i] = p; }
            _crowd.Tick(Step, _view, _bus, _world, Spot);
            Assert.AreEqual(falls + 1, _crowd.Falls);
            _crowd.Tick(Step, _view, _bus, _world, Spot);
            Assert.AreEqual(falls + 1, _crowd.Falls, "one fall for one fall of the host");
        }

        [Test] public void Who_Is_Down_Survives_The_Wire()
        {
            var host = new ShiftView(); var client = new ShiftView();
            host.Passengers.Add(new PassengerSight { Id = 7, Stop = -1, State = PassengerState.Standing, HoldsSeat = true, Down = true, Mood = 1f });
            host.Passengers.Add(new PassengerSight { Id = 8, Stop = -1, State = PassengerState.Agitated, Mood = 1f });
            Assert.IsTrue(client.DecodePassengers(host.EncodePassengers()));
            Assert.IsTrue(client.Passengers[0].Down); Assert.IsTrue(client.Passengers[0].HoldsSeat);
            Assert.AreEqual(PassengerState.Standing, client.Passengers[0].State);
            Assert.IsFalse(client.Passengers[1].Down); Assert.AreEqual(PassengerState.Agitated, client.Passengers[1].State);
        }

        [UnityTest] public IEnumerator Thick_Skinned_Carl_Does_Not_Flinch_At_The_Same_Brake() => Brake("carl", r => Assert.AreNotEqual(PassengerPose.react_lurch, r.Figure.Pose));

        [UnityTest] public IEnumerator Nobody_Falls_Twice_In_A_Row_Under_A_Brake_That_Never_Lets_Up()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "f" + i, ArchetypeId = "carl" }));
            Run(s, 200f, 45f); yield return null;
            int standing = _crowd.Riders.Count(r => r.Aboard && r.Seat < 0 && !r.Walking); Assert.Greater(standing, 0);
            int before = _crowd.Falls;
            Run(s, 200f, 8f, -7f);
            Assert.Greater(_crowd.Falls, before, "a hard brake throws somebody");
            Assert.LessOrEqual(_crowd.Falls - before, 2 * standing, "at most about one fall per rider per 4 s cooldown");
        }

        [UnityTest] public IEnumerator Somebody_Who_Is_Leaving_Waits_At_A_Shut_Door_Until_It_Opens()
        {
            var s = new DemoShift(Stops); Show(s);
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            Run(s, 100f, 40f); yield return null;
            var leaver = _crowd.Riders.First(r => r.Aboard && r.Seat >= 0 && !r.Walking);
            Assert.AreEqual(TerribleTransit.Stations.DoorState.Closed, s.Door.State, "the door is shut between stops");
            s.Sim.Alight(leaver.Id);
            for (int i = 0; i < 300; i++) Show(s);                                    // plenty of time to walk to the door
            Assert.IsNotNull(_crowd.Of(leaver.Id), "still inside: the door is shut");
            Assert.Greater(_crowd.WaitedAtDoor, 0); Assert.Less(_crowd.Of(leaver.Id).Root.localPosition.x, _crowd.Of(leaver.Id).Root.parent.InverseTransformPoint(_bus.position).x + 5f);
            Assert.GreaterOrEqual(_crowd.Of(leaver.Id).Root.localPosition.y, BusSeats.Read(_bus).Door.y - 0.06f, "never went down the steps through a closed door");
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            for (int i = 0; i < 250 && _crowd.Of(leaver.Id) != null; i++) Show(s);
            Assert.IsNull(_crowd.Of(leaver.Id), "walked out once the door opened");
        }

        [UnityTest] public IEnumerator A_Boarding_Passenger_Walks_From_The_Stop_To_The_Door_Without_Jumping()
        {
            var s = new DemoShift(Stops); Show(s);
            for (int i = 0; i < 300 && s.Aboard == 0; i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            var first = _crowd.Of(s.Sim.Agents[0].Id); Assert.IsNotNull(first); Assert.IsTrue(first.Aboard);
            var last = first.Root.position; float worst = 0f; int frames = 0;
            while (first.Walking && frames++ < 600) { s.Tick(Step, 100f, 0f, null); Show(s); worst = Mathf.Max(worst, Vector3.Distance(last, first.Root.position)); last = first.Root.position; }
            Assert.Less(frames, 600, "arrives"); Assert.Less(worst, 0.4f, "moves a step at a time: no vanishing at the stop and no popping up at the door");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Hard_Brake_Throws_Riders_As_Real_Ragdolls_And_Everybody_Gets_Up_Again()
        {
            var layout = TerribleTransit.Crew.CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json"));
            _crowd.Physics = new RagdollWorld(layout, _world); _crowd.Physics.Snap(_bus.position, _bus.rotation);
            var ps = _scene.GetPhysicsScene();
            var s = new DemoShift(Stops);
            for (int i = 0; i < 24; i++) s.Sim.Add(new PassengerAgent(900 + i, "carl", new RuleCardData { CardId = "r" + i, ArchetypeId = "carl" }));
            Run(s, 200f, 45f); yield return null;
            int standing = _crowd.Riders.Count(r => r.Aboard && r.Seat < 0 && !r.Walking); Assert.Greater(standing, 0);
            int most = 0, frames = 0;
            for (; frames < 700; frames++)
            {
                float lurch = frames < 20 ? -7f : 0f;                                    // one hard stop, then calm
                s.Tick(Step, 200f, 0f, null); Show(s, lurch);
                _crowd.Physics.Follow(_bus.position, _bus.rotation, Step);
                for (int k = 0; k < 5; k++) ps.Simulate(0.02f);
                most = Mathf.Max(most, _crowd.TumblingNow);
                yield return null;
                if (frames > 60 && most > 0 && _crowd.TumblingNow == 0 && _crowd.Riders.All(r => r.Tumble == null || r.Tumble.Current == SkeletonRagdoll.Phase.Animated)) break;
            }
            Assert.Greater(_crowd.Tumbles, 0, "somebody was thrown as a ragdoll, not just animated"); Assert.Greater(most, 0);
            Assert.AreEqual(0, _crowd.TumblingNow, "everybody got up again (after " + frames + " frames)");
            Assert.LessOrEqual(_crowd.Tumbles, 2 * standing, "no endless falling");
            foreach (var r in _crowd.Riders.Where(r => r.Aboard)) Assert.AreEqual(0, r.Root.GetComponentsInChildren<Rigidbody>().Length, "no physics left on " + r.Id);
        }

        [UnityTest] public IEnumerator Forty_Passengers_Are_All_Drawn_And_A_Picture_Is_Saved()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 40; i++) s.Sim.Add(new PassengerAgent(900 + i, Names[i % Names.Length], new RuleCardData { CardId = "p" + i, ArchetypeId = Names[i % Names.Length] }));
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            // between stops, and kept content: a crowded bus would otherwise lose upset riders before they are counted
            for (float t = 0; t < 40f; t += Step) { foreach (var a in s.Sim.Agents) s.Sim.AdjustMood(a.Id, 1f); s.Tick(Step, 200f, 0f, null); Show(s); }
            SceneManager.SetActiveScene(active);
            Assert.AreEqual(40, s.Aboard, "all forty are still on board in the simulation");
            var riders = _crowd.Riders.Where(r => r.Aboard).ToList();
            Assert.AreEqual(40, riders.Count);
            Assert.IsTrue(riders.All(r => Mathf.Abs(r.Root.localPosition.x) < 1.25f && r.Root.localPosition.z > -7.25f && r.Root.localPosition.z < 7.25f), "everybody is inside the 14.5 m bus");
            Assert.GreaterOrEqual(riders.Count(r => r.Seat >= 0), 20, "the seats fill up");
            Assert.AreEqual(riders.Count(r => r.Seat >= 0), riders.Where(r => r.Seat >= 0).Select(r => r.Seat).Distinct().Count(), "one person per seat");
            yield return null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            SceneManager.SetActiveScene(_scene);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.76f, 0.90f);
            foreach (var r in _bus.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("roof_") || r.name.StartsWith("body_upper") || r.name.StartsWith("body_window_band") || r.name.StartsWith("interior_lining") || r.name.StartsWith("ceiling_") || r.name.StartsWith("glass_")) r.enabled = false;
            cam.fieldOfView = 50f; cam.transform.position = new Vector3(8f, 9f, 5f); cam.transform.LookAt(new Vector3(0f, 0.8f, -0.8f));
            yield return null; yield return null;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "bus14"));
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, "bus14_forty_passengers.png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            SceneManager.SetActiveScene(active);
        }
    }
#endif
}
