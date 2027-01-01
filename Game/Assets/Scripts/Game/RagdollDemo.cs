using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.Game
{
    /// <summary>
    /// -ttRagdollDemo &lt;folder&gt; in the built game (muted and saving nothing, like every -tt run): the game's own bus, crowd and
    /// physics with a few passengers put where they can be seen. The bus is moved out to open ground and driven through the real
    /// driving model: a passenger holding a rail, one holding nothing, a hard brake, a sharp corner, the fall and the getting up,
    /// and the same seen from the driver's seat. Nothing is posed: the demonstration only drives and films. Writes
    /// frame_00000.png ... at <see cref="Rate"/> frames a second of game time and ragdoll_demo.json, then quits (0: it ran to the
    /// end without errors). Start it in a window, not with -batchmode -nographics.
    /// </summary>
    [DefaultExecutionOrder(2000)]                  // the camera is placed after the game has drawn the bus where it is this frame
    public sealed class RagdollDemo : MonoBehaviour
    {
        public const string Switch = "-ttRagdollDemo";
        public const int Rate = 30, Width = 1280, Height = 720;
        /// <summary>The whole run in real seconds before it is given up (writing pictures is slow).</summary>
        public const float LimitSeconds = 1200f;
        const float Far = 3000f;
        const int Holder = 700, Free = 705, Second = 706, AtPole = 701, SitterA = 801, SitterB = 802;

        public DemoGame Game; public string Folder;
        public bool Done { get; private set; }

        public static string RequestedFolder()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, Switch);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        [Serializable] public sealed class Fall
        {
            public int step, id, frame, getUpFrame = -1, standingFrame = -1, escapes, jointCorrections;
            public string rider, stepName, worstJoint, heldBy, doing;
            public float worstJointAtSeconds, stoodX, stoodZ;
            public bool ragdoll = true, leftCabin;
            public float peakSpeedMps, secondsDown, secondsGettingUp, worstJointExcessDegrees, travelledM;
        }
        [Serializable] public sealed class Step { public int number, fromFrame, toFrame; public string name; public float peakForwardMps2, peakSidewaysMps2, peakSpeedKph; public string note = ""; }
        [Serializable] public sealed class Sample { public int frame; public float speedKph, forwardMps2, sidewaysMps2; }
        [Serializable] public sealed class Log
        {
            public int framesPerSecond = Rate, frames;
            public bool completed, monitorShown;
            public List<Step> steps = new List<Step>(); public List<Fall> falls = new List<Fall>(); public List<Sample> motion = new List<Sample>();
            public List<string> errors = new List<string>();
        }

        enum View { Rail, Free, Aisle, Side, Fallen, Driver }

        readonly Log _log = new Log();
        readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        readonly Dictionary<int, Fall> _open = new Dictionary<int, Fall>();
        readonly Dictionary<int, Vector3> _from = new Dictionary<int, Vector3>();
        Camera _camera; RenderTexture _target; Texture2D _picture; Step _step; View _view; int _follow; bool _filming, _snap; Vector3 _eye, _look;
        float _began;

        BusRouteFollower Bus => Game.Bus.Controller.Bus;
        PassengerCrowd Crowd => Game.Crowd;

        void Awake() { Application.runInBackground = true; Application.logMessageReceived += OnLog; }
        void OnDestroy() { Application.logMessageReceived -= OnLog; Time.captureFramerate = 0; }
        void OnLog(string message, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && _log.errors.Count < 50) _log.errors.Add(type + ": " + message);
        }

        void Start()
        {
            _began = Time.realtimeSinceStartup;
            Directory.CreateDirectory(Folder);
            Time.captureFramerate = Rate;          // game time moves one frame per frame, however long a picture takes to write
            StartCoroutine(Run());
        }

        void Update() { if (!Done && Time.realtimeSinceStartup - _began > LimitSeconds) Finish(false, "timed out"); }

        IEnumerator Run()
        {
            while (Game.Bus == null || Game.Crowd == null || Game.BusVisual == null) yield return null;
            yield return null; yield return null;
            Game.StageRagdollDemo(new Vector3(Far, 0f, Far), Spots(), Riders(), _pilot);
            Backdrop();
            MakeCamera();
            // they board by the door and walk to their places
            float until = Time.time + 40f;
            yield return null;
            while (Time.time < until && !Settled()) yield return Drive(0f, 0f, 0f);   // no pedal: a held brake backs up
            if (!Settled()) { Finish(false, "the passengers did not reach their places"); yield break; }
            yield return Drive(0f, 0f, 0f);
            if (Crowd.Of(Holder).Support != RiderSupport.Rail) { Finish(false, "the rider who is to hold the rail has no rail in reach"); yield break; }

            _filming = true;
            // 1: somebody who holds on, through gentle driving
            Begin(1, "holding a rail", View.Rail);
            yield return Cruise(7f, 4f);
            yield return Brake(0.4f, 3f);
            yield return Cruise(7f, 2f);
            // 2: somebody who holds nothing: leans, catches themselves, stays up
            Begin(2, "standing unsupported", View.Free);
            yield return Brake(0.45f, 3f);
            yield return Cruise(8f, 3f);
            yield return Brake(0.45f, 3f);
            // 3: full brake from speed
            Begin(3, "hard braking", View.Aisle);
            yield return Cruise(11f, 6f);
            yield return Brake(1f, 45f);
            yield return Stand(0.8f);
            // 5: the fall itself, close
            Begin(5, "full-body fall among the seats", View.Fallen);
            _follow = _open.Keys.DefaultIfEmpty(Free).First();
            yield return Stand(1.5f);
            // 6: getting up and walking back
            Begin(6, "recovery and standing up", View.Fallen);
            yield return Recover();
            // 4: a corner at the limit of the tyres
            Begin(4, "sharp cornering", View.Side);
            yield return Cruise(9.5f, 5f);
            MakeRoomForTheCorner();
            yield return Turn(9.5f, 1f, 4f);
            yield return Turn(8f, 0f, 1.5f);
            yield return Brake(0.4f, 20f);
            yield return Recover();
            // and what the driver gets to see of it
            Begin(7, "from the driver's seat", View.Driver);
            yield return Cruise(11f, 6f);
            yield return Brake(1f, 45f);
            yield return Recover();
            End();
            Finish(true, null);
        }

        // ---- the people

        static Vector3[] Spots() => new[]
        {
            new Vector3(0.40f, 0f, 1.35f),      // beside the right-hand rail
            new Vector3(0.00f, 0f, 0.10f),      // middle of the aisle: nothing in reach
            new Vector3(0.00f, 0f, -1.55f),
            new Vector3(0.78f, 0f, 0.75f),      // at the pole by the middle door
        };

        (int id, string archetype, string role)[] Riders()
        {
            var all = new[] { (SitterA, "gertrude", "seated"), (SitterB, "gertrude", "seated, second"), (Holder, "sid", "holding the rail"),
                (Free, "pete", "unsupported"), (Second, "ian", "unsupported, rear"), (AtPole, "sid", "at the pole") };
            foreach (var r in all) _names[r.Item1] = r.Item3;
            return all;
        }

        bool Settled()
        {
            int seen = 0;
            foreach (var r in Crowd.Riders)
            {
                if (!_names.ContainsKey(r.Id)) continue;
                // somebody reading or looking at a phone is still in their place; somebody still getting up is not
                if (!r.Aboard || r.Walking || (r.Figure.Pose == PassengerPose.get_up && r.Figure.Busy) || (r.Seat < 0 && r.Standing < 0)) return false;
                seen++;
            }
            return seen == _names.Count;
        }

        // ---- driving: the same commands a driver's pedals and wheel make

        IEnumerator Drive(float throttle, float brake, float steer)
        {
            _pilot.Throttle = throttle; _pilot.Brake = brake; _pilot.Steer = steer;
            if (Game.Bus.Hold && throttle > 0f && _step != null) _step.note = "the bus was held while driving";
            Game.DemoRidersStayContent();
            yield return null;
            if (!_filming) yield break;
            yield return new WaitForEndOfFrame();
            Observe();
            Write();
        }

        const float DriverLogicTop = TerribleTransit.Stations.DriverLogic.MaxSpeedMps;

        /// <summary>The demo's pedals and wheel. The game reads them as it reads a player's: a command pushed straight to the bus
        /// is overwritten by the driver station in the same step, and the bus never moved.</summary>
        internal sealed class Pilot : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer;
            public float Axis(string action, PlayerId p) => action == DriverActions.Throttle ? PastDeadzone(Throttle) : action == DriverActions.Brake ? PastDeadzone(Brake) : action == DriverActions.Steer ? Steer : 0f;
            // the pedals are read with a deadzone, as a player's are: send the raw travel that reads as the share meant here
            static readonly float Deadzone = new DriverInputSettings().Deadzone;
            static float PastDeadzone(float v) => v > 0f ? Deadzone + (1f - Deadzone) * v : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }
        readonly Pilot _pilot = new Pilot();

        /// <summary>Get to a speed and hold it.</summary>
        IEnumerator Cruise(float mps, float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return Drive(PedalFor(mps), 0f, 0f);
        }

        // a light pedal pulls away gently: press well down until nearly there, then rest it where it asks for that speed
        float PedalFor(float mps) => Mathf.Abs(Bus.SignedSpeedMps) < mps - 1f ? DrivingController.FullPullThrottle : mps / DriverLogicTop;

        IEnumerator Turn(float mps, float steer, float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return Drive(PedalFor(mps), 0f, steer);
        }

        /// <summary>Brake until nearly standing (never held longer: a held brake backs the bus up).</summary>
        IEnumerator Brake(float pedal, float most)
        {
            for (float until = Time.time + most; Time.time < until && Bus.SignedSpeedMps > 0.15f;) yield return Drive(0f, pedal, 0f);
        }

        IEnumerator Stand(float seconds) { for (float until = Time.time + seconds; Time.time < until;) yield return Drive(0f, 0f, 0f); }

        // film until everybody is on their feet and back in their place
        IEnumerator Recover()
        {
            for (float until = Time.time + 25f; Time.time < until && (_open.Count > 0 || !Settled());) yield return Drive(0f, 0f, 0f);
            if (_open.Count > 0) _step.note += "somebody was still down after 25 s. ";
            yield return Stand(1f);
        }

        // ---- what happened

        void Begin(int number, string name, View view)
        {
            End();
            _step = new Step { number = number, name = name, fromFrame = _log.frames };
            _log.steps.Add(_step);
            _view = view; _snap = true;
        }

        void End() { if (_step != null) _step.toFrame = Mathf.Max(_step.fromFrame, _log.frames - 1); }

        void Observe()
        {
            var felt = Game.RiderMotion; float kph = Game.Bus.Controller.Bus.SpeedKph;
            _log.motion.Add(new Sample { frame = _log.frames, speedKph = kph, forwardMps2 = felt.Az, sidewaysMps2 = felt.Ax });
            _step.peakSpeedKph = Mathf.Max(_step.peakSpeedKph, kph);
            _step.peakForwardMps2 = Mathf.Max(_step.peakForwardMps2, Mathf.Abs(felt.Az));
            _step.peakSidewaysMps2 = Mathf.Max(_step.peakSidewaysMps2, Mathf.Abs(felt.Ax));
            _log.monitorShown |= Game.CabinMonitor != null && Game.CabinMonitor.Showing;
            foreach (var r in Crowd.Riders)
            {
                if (!_names.TryGetValue(r.Id, out var who)) continue;
                var doll = r.Tumble;
                var phase = doll != null ? doll.Current : SkeletonRagdoll.Phase.Animated;
                bool clip = r.Figure.Pose == PassengerPose.fall && phase == SkeletonRagdoll.Phase.Animated;
                if (!_open.TryGetValue(r.Id, out var f))
                {
                    if (phase != SkeletonRagdoll.Phase.Ragdoll && !clip) continue;
                    f = new Fall { step = _step.number, stepName = _step.name, id = r.Id, rider = who, frame = _log.frames, ragdoll = !clip };
                    f.heldBy = r.FellHolding.ToString(); f.doing = r.FellDoing.ToString(); f.stoodX = r.FellAt.x; f.stoodZ = r.FellAt.z;
                    _log.falls.Add(f); _open[r.Id] = f;
                    if (doll != null) _from[r.Id] = Game.BusVisual.InverseTransformPoint(doll.Pelvis.position);
                }
                if (phase == SkeletonRagdoll.Phase.Ragdoll)
                {
                    f.secondsDown = (_log.frames - f.frame) / (float)Rate;
                    f.peakSpeedMps = doll.PeakSpeed; f.escapes = doll.Escapes; f.worstJointExcessDegrees = doll.WorstJointExcess;
                    f.worstJoint = doll.WorstJoint.ToString(); f.worstJointAtSeconds = doll.WorstJointAt; f.jointCorrections = doll.JointCorrections;
                    var pelvis = Game.BusVisual.InverseTransformPoint(doll.Pelvis.position);
                    if (_from.TryGetValue(r.Id, out var start)) f.travelledM = Mathf.Max(f.travelledM, new Vector2(pelvis.x - start.x, pelvis.z - start.z).magnitude);
                    f.leftCabin |= Crowd.Physics != null && Crowd.Physics.Outside(pelvis);
                    continue;
                }
                if (f.getUpFrame < 0 && (phase == SkeletonRagdoll.Phase.Blending || r.Figure.Pose == PassengerPose.get_up)) f.getUpFrame = _log.frames;
                if (phase != SkeletonRagdoll.Phase.Animated || r.Figure.Pose == PassengerPose.fall || (r.Figure.Pose == PassengerPose.get_up && r.Figure.Busy)) continue;
                f.standingFrame = _log.frames;
                if (f.getUpFrame >= 0) f.secondsGettingUp = (f.standingFrame - f.getUpFrame) / (float)Rate;
                _open.Remove(r.Id);
            }
        }

        // ---- pictures

        void MakeCamera()
        {
            var main = Game.Camera;
            _camera = new GameObject("RagdollDemoCamera", typeof(Camera)).GetComponent<Camera>();
            _camera.CopyFrom(main);
            _target = new RenderTexture(Width, Height, 24) { antiAliasing = 4, name = "RagdollDemo" };
            _camera.targetTexture = _target; _camera.depth = main.depth + 1f; _camera.nearClipPlane = 0.08f; _camera.useOcclusionCulling = false;
            var data = _camera.GetUniversalAdditionalCameraData(); var from = main.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = from.renderPostProcessing; data.renderShadows = true;
            _picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        }

        void LateUpdate()
        {
            if (_camera == null || Game.BusVisual == null) return;
            var bus = Game.BusVisual; float floor = Game.CrewFloorY;
            Vector3 eye, look; float fov = 60f;
            Vector3 Of(int id, Vector3 other)
            {
                var r = Crowd.Of(id); if (r == null || r.Root == null) return other;
                var doll = r.Tumble;
                return bus.InverseTransformPoint(doll != null && doll.Current == SkeletonRagdoll.Phase.Ragdoll ? doll.Pelvis.position : r.Root.position + bus.up * 0.9f);
            }
            switch (_view)
            {
                case View.Rail:
                    look = Of(Holder, new Vector3(0.4f, floor + 1f, 1.35f)); eye = new Vector3(-0.85f, floor + 1.75f, look.z + 1.7f); fov = 55f; break;
                case View.Free:
                    look = Of(Free, new Vector3(0f, floor + 1f, 0.1f)); eye = new Vector3(-0.9f, floor + 1.7f, look.z + 1.9f); fov = 55f; break;
                case View.Side:
                    eye = new Vector3(-0.95f, floor + 1.75f, 2.4f); look = new Vector3(0.25f, floor + 0.75f, -0.4f); fov = 70f; break;
                case View.Fallen:
                    var down = Of(_follow, new Vector3(0f, floor, 0f));
                    look = new Vector3(down.x, floor + 0.45f, down.z); eye = new Vector3(down.x > 0f ? -0.2f : 0.2f, floor + 1.75f, down.z + 1.6f); fov = 62f; break;
                case View.Driver:
                    _camera.transform.SetPositionAndRotation(Game.Camera.transform.position, Game.Camera.transform.rotation);
                    _camera.fieldOfView = Game.Camera.fieldOfView; return;
                default:
                    eye = new Vector3(0f, floor + 1.85f, 3.7f); look = new Vector3(0f, floor + 0.7f, -0.4f); fov = 68f; break;
            }
            // a gentle follow; a new step cuts
            float keep = _snap ? 0f : Mathf.Exp(-4f * Time.deltaTime); _snap = false;
            _eye = Vector3.Lerp(eye, _eye, keep); _look = Vector3.Lerp(look, _look, keep);
            _camera.transform.position = bus.TransformPoint(_eye);
            _camera.transform.rotation = Quaternion.LookRotation(bus.TransformPoint(_look) - _camera.transform.position, bus.up);
            _camera.fieldOfView = fov;
        }

        void Write()
        {
            var was = RenderTexture.active;
            RenderTexture.active = _target;
            _picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0); _picture.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(Folder, "frame_" + _log.frames.ToString("00000", System.Globalization.CultureInfo.InvariantCulture) + ".png"), _picture.EncodeToPNG());
            _log.frames++;
        }

        // open ground with something to drive past, or the windows would show a bus that stands still
        Material _paint;
        void Backdrop()
        {
            _paint = Game.RoadMaterial;
            Block("Ground", new Vector3(Far, -0.07f, Far), new Vector3(1200f, 0.1f, 1200f), new Color(0.33f, 0.45f, 0.27f), Quaternion.identity);
            for (int i = -6; i <= 80; i++)
            {
                Post(new Vector3(Far - 7f, 0f, Far + i * 6f));
                _rightPosts.Add(Post(new Vector3(Far + 7f, 0f, Far + i * 6f + 3f)));
            }
        }

        GameObject Post(Vector3 at) => Block("Post", at + Vector3.up * 1.3f, new Vector3(0.25f, 3.2f, 0.25f), new Color(0.85f, 0.83f, 0.75f), Quaternion.identity);

        readonly List<GameObject> _rightPosts = new List<GameObject>();

        // the corner goes to the right, through the row of posts on that side: the ones it would cross go before it starts
        void MakeRoomForTheCorner()
        {
            float at = Game.BusVisual.position.z;
            foreach (var post in _rightPosts) if (post.transform.position.z > at - 10f && post.transform.position.z < at + 45f) post.SetActive(false);
        }

        GameObject Block(string name, Vector3 at, Vector3 size, Color colour, Quaternion turn)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "Demo" + name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetPositionAndRotation(at, turn); g.transform.localScale = size;
            var r = g.GetComponent<MeshRenderer>(); if (_paint != null) r.sharedMaterial = _paint;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); r.SetPropertyBlock(block);
            return g;
        }

        void Finish(bool completed, string why)
        {
            if (Done) return;
            Done = true;
            _log.completed = completed;
            if (why != null) _log.errors.Add(why);
            End();
            File.WriteAllText(Path.Combine(Folder, "ragdoll_demo.json"), JsonUtility.ToJson(_log, true));
            Debug.Log("ttRagdollDemo done: " + _log.frames + " frames, " + _log.falls.Count + " falls, " + (completed ? "completed" : why));
            Time.captureFramerate = 0;
            Application.Quit(completed && _log.errors.Count == 0 ? 0 : 1);
        }
    }

    public sealed partial class DemoGame
    {
        List<int> _demoRiders;

        internal float CrewFloorY => CrewWorld.Layout.floorY;

        /// <summary>
        /// For <see cref="RagdollDemo"/>: a free-driving bus on open ground at <paramref name="at"/>, two seats and the given
        /// standing places, and these passengers aboard in the simulation. From there on everything is the game's own.
        /// </summary>
        internal void StageRagdollDemo(Vector3 at, Vector3[] standing, (int id, string archetype, string role)[] riders, IInputService pilot)
        {
            FreeRoam = true;
            SpawnBus(pilot);
            var bus = Bus.Controller.Bus;
            bus.EnableFreeRoam(new RoamWorld(-1e6f, 1e6f, -1e6f, 1e6f, null), CrewWorld.Layout.halfLength, RoamHalfWidthM);
            bus.PlaceAt(at.x, at.z, 0f);
            Bus.SyncPose(); SnapBusVisuals();
            SetFirstPerson(true);                                  // the driver's view shows the cab screen

            var seats = BusSeats.Read(BusVisual);
            seats.Seats.RemoveAll(s => !(s.x < 0f && s.z < 1.2f && s.z > -0.6f));      // two seats in view; everybody else stands
            int kept = seats.Seats.Count;
            float floor = seats.Door.y;
            seats.Standing.Clear();
            foreach (var s in standing) seats.Standing.Add(new Vector3(s.x, floor, s.z));
            var physics = Crowd.Physics;
            Crowd = new PassengerCrowd(PassengerPrefabs, seats, 0) { Physics = physics, Bodies = Shift.Bodies, QueueHoldsPlaces = false };
            ResetRiderMotion();

            Shift.Sim.SetLayout(kept, 0, 40);
            _demoRiders = new List<int>();
            foreach (var r in riders)
            {
                Shift.Sim.Add(new PassengerAgent(r.id, r.archetype, new RuleCardData { CardId = "demo" + r.id, ArchetypeId = r.archetype }));
                _demoRiders.Add(r.id);
            }
        }

        // nobody gets cross enough to leave or make a scene while being filmed
        internal void DemoRidersStayContent()
        {
            if (_demoRiders == null) return;
            foreach (var id in _demoRiders) Shift.Sim.AdjustMood(id, Time.deltaTime);
        }
    }
}
