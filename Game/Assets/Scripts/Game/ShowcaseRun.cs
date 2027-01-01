using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class DemoGame
    {
        /// <summary>A capture run looks the same on every PC: default settings (English, first person) and English signs.</summary>
        void PrepareShowcase()
        {
            if (DemoMode || ShowcaseRun.RequestedFolder() == null) return;
            Settings = new GameSettings();
            FirstPerson = true;
            CityText.English = true;
            CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        }

        void AttachShowcase()
        {
            var folder = ShowcaseRun.RequestedFolder();
            if (folder == null) return;
            var run = gameObject.AddComponent<ShowcaseRun>(); run.Game = this; run.Folder = folder;
            // the pictures show the game a player sees: what other automated runs leave out is switched on here
            TrafficOn = GlassOn = CityLifeOn = true;
        }
    }

    /// <summary>
    /// Gameplay captures from the built game: -ttShowcase folder. Drives the real bus through fixed scenes, writes numbered PNG
    /// frames and showcase.json (what each frame showed and what happened in each scene), then quits.
    /// -ttShowcaseScenes a,b,c picks scenes; -ttShowcaseFps N sets the frames captured per second of game time (default 5).
    /// Game time advances 1/30 s per rendered frame, so the frames are evenly spaced however slow the PC is: these pictures
    /// say nothing about frame rate (that is -ttPerf). Ragdoll scenes are not here (-ttRagdollDemo).
    /// </summary>
    [DefaultExecutionOrder(10000)]      // the camera is placed after the game has placed its own
    public sealed class ShowcaseRun : MonoBehaviour
    {
        public const string Switch = "-ttShowcase";
        const int GameFps = 30;
        /// <summary>The whole run in real seconds before it is given up.</summary>
        const float LimitSeconds = 2400f;

        public DemoGame Game; public string Folder;

        public static string RequestedFolder() => Value(Switch);

        static string Value(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        /// <summary>The player's hands: the same axes a pad gives.</summary>
        sealed class Pilot : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer;
            public float Axis(string action, PlayerId p) =>
                action == DriverActions.Throttle ? Throttle : action == DriverActions.Brake ? Brake : action == DriverActions.Steer ? Steer : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }

        delegate void Pose(float u, out Vector3 from, out Vector3 to, out float fov);

        readonly Pilot _pilot = new Pilot();
        readonly StringBuilder _frameLog = new StringBuilder();
        readonly List<string> _sceneLog = new List<string>(), _errors = new List<string>();
        readonly Dictionary<string, string> _facts = new Dictionary<string, string>();
        readonly List<Canvas> _hidden = new List<Canvas>();

        // driving: what the pilot is asked to do
        bool _drive, _fullBrake; float _kph; float? _stopAt;
        // picture: null pose is the game's own camera
        Pose _pose; float _u; bool _hud = true;
        string _scene = "", _view = ""; int _frame, _fps = 5; bool _done; float _began, _lastProgress;
        float _peakDecel, _peakLateral; bool _touched;
        bool _damagedBusReady;
        int _riderId = 900;

        Sim.BusRouteFollower Bus => Game.Bus.Controller.Bus;

        void Awake() { Application.runInBackground = true; Application.logMessageReceived += OnLog; }
        void OnDestroy() { Application.logMessageReceived -= OnLog; Time.captureFramerate = 0; }

        void OnLog(string message, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && _errors.Count < 50) _errors.Add(_scene + ": " + type + ": " + message);
        }

        void Start()
        {
            Directory.CreateDirectory(Folder);
            if (int.TryParse(Value("-ttShowcaseFps"), out int fps)) _fps = Mathf.Clamp(fps, 1, GameFps);
            _began = _lastProgress = Time.realtimeSinceStartup;
            QualitySettings.vSyncCount = 0;
            Time.captureFramerate = GameFps;
            Game.HandsOff = true;
            StartCoroutine(RunAll());
        }

        IEnumerator RunAll()
        {
            while (Game.Bus == null || Game.CrewWorld == null) yield return null;
            var scenes = new (string Name, Func<IEnumerator> Play)[]
            {
                ("city", City), ("exterior", Exterior), ("interior", Interior), ("driving", Driving), ("night", Night), ("rain", Rain),
                ("passengers", Passengers), ("boarding_outside", BoardingOutside), ("boarding_inside", BoardingInside),
                ("braking", Braking), ("collision", Collision), ("damaged", Damaged), ("hud", Hud)
            };
            var asked = Value("-ttShowcaseScenes")?.Split(',');
            foreach (var s in scenes)
            {
                if (asked != null && !asked.Contains(s.Name)) continue;
                _scene = s.Name; _facts.Clear();
                int first = _frame + 1;
                yield return Guarded(s.Play());
                _drive = false; _fullBrake = false; _stopAt = null; _pose = null;
                _sceneLog.Add("{\"scene\":" + Quoted(s.Name) + ",\"firstFrame\":" + first + ",\"lastFrame\":" + _frame
                    + string.Concat(_facts.Select(f => "," + Quoted(f.Key) + ":" + f.Value)) + "}");
                Write(false);
            }
            Finish();
        }

        // a scene that throws is logged and the run goes on with the next one
        IEnumerator Guarded(IEnumerator scene)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(scene);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                bool more;
                try { more = top.MoveNext(); }
                catch (Exception e) { _errors.Add(_scene + ": " + e); _facts["failed"] = Quoted(e.Message); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) stack.Push(inner); else yield return top.Current;
            }
        }

        void Update()
        {
            if (_done) return;
            float now = Time.realtimeSinceStartup;
            if (now - _began > LimitSeconds || now - _lastProgress > 180f) { _errors.Add(_scene + ": gave up, the run took too long"); Finish(); return; }
            if (Game.Bus == null) return;
            if (Game.Shift != null) foreach (var a in Game.Shift.Sim.Agents) Game.Shift.Sim.AdjustMood(a.Id, 1f);    // nobody storms off mid-picture
            Steer();
        }

        // ------------------------------------------------------------ driving

        void Steer()
        {
            _pilot.Throttle = _pilot.Brake = _pilot.Steer = 0f;
            if (!_drive) return;
            float v = Bus.SignedSpeedMps, target = _kph / 3.6f;
            if (_stopAt.HasValue)
            {
                float left = _stopAt.Value - Game.BusDistance;
                target = left <= 0.4f ? 0f : Mathf.Min(target, Mathf.Max(2.4f, Mathf.Sqrt(2f * 1.2f * left)));
            }
            if (_fullBrake) target = 0f;
            float limit = Mathf.Max(1f, Game.Bus.SpeedLimitMps);
            if (v > target + 0.4f) _pilot.Brake = _fullBrake ? 1f : Mathf.Clamp01((v - target) * 0.5f);
            else if (target > 0.1f) _pilot.Throttle = Mathf.Clamp(target / limit, 0.17f, 1f);
            // a held brake on a standing free-roaming bus means reverse: let go once stood
            if (v < 0.15f && target <= 0f) _pilot.Brake = 0f;
            if (Bus.FreeRoaming && (v > 0.2f || _pilot.Throttle > 0f)) _pilot.Steer = FollowRoute(Mathf.Abs(v));
        }

        float FollowRoute(float speed)
        {
            float ahead = Mathf.Min(Game.Route.TotalLengthMeters, Game.BusDistance + Mathf.Max(9f, speed * 1.3f));
            var p = RouteScenery.Point(Game.Route, ahead, RouteScenery.LaneOffsetM, 0f, out _);
            float a = SmokeDriver.Bearing(Bus.Position.X, Bus.Position.Z, Bus.YawDegrees * Mathf.Deg2Rad, p.x, p.z);
            return Mathf.Clamp(a * 2.5f, -1f, 1f);
        }

        /// <summary>A new bus at the route start, this weather, this many riders already inside.</summary>
        IEnumerator Fresh(string weather, int riders, int alightAt = -1, bool freeRoam = true, bool autoDoors = true, bool hud = false)
        {
            _damagedBusReady = false;
            _drive = false; _fullBrake = false; _stopAt = null; _pose = null; _hud = hud;
            Game.FreeRoam = freeRoam;
            Game.DriverlessStops = !autoDoors;          // off: the doors open by themselves at a stop
            Game.TidyHud = true; Game.StationHuds = true; Game.TutorialOn = false; Game.BreakdownsOn = true;
            Game.SpawnBus(_pilot);
            Game.Weather?.Apply(weather);
            Game.SetFirstPerson(true);
            var names = Game.PassengerPrefabs.Select(p => p.GetComponent<PassengerFigure>().Archetype).Select(n => n == "ron" ? "ron_and_rhonda" : n).ToArray();
            for (int i = 0; i < riders; i++)
            {
                var name = names[i % names.Length];
                var agent = new PassengerAgent(_riderId++, name, new RuleCardData { CardId = "show" + i, ArchetypeId = name });
                if (alightAt >= 0 && i % 2 == 0) agent.Destination = alightAt;
                Game.Shift.Sim.Add(agent);
            }
            _facts["weather"] = Quoted(weather);
            _facts["ridersAdded"] = riders.ToString(CultureInfo.InvariantCulture);
            yield return Wait(riders > 0 ? 7f : 2f);          // streaming, and riders find their places
        }

        static IEnumerator Wait(float seconds)
        {
            for (int i = Mathf.CeilToInt(seconds * GameFps); i > 0; i--) yield return null;
        }

        IEnumerator DriveUntil(Func<bool> done, float timeoutSec)
        {
            for (int i = Mathf.CeilToInt(timeoutSec * GameFps); i > 0 && !done(); i--) { _lastProgress = Time.realtimeSinceStartup; yield return null; }
        }

        /// <summary>The first stop far enough ahead of the start to approach.</summary>
        int FirstStop()
        {
            for (int i = 0; i < Game.Stops.Count; i++) if (Game.Stops[i] > 45f) return i;
            return Mathf.Max(0, Game.Stops.Count - 1);
        }

        // ------------------------------------------------------------ pictures

        void LateUpdate()
        {
            if (_done || Game.Camera == null) return;
            if (!_hud)
            {
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; _hidden.Add(c); }
            }
            else if (_hidden.Count > 0) { foreach (var c in _hidden) if (c != null) c.enabled = true; _hidden.Clear(); }
            if (_pose == null) return;
            _pose(_u, out var from, out var to, out float fov);
            var t = Game.Camera.transform;
            t.position = from; t.rotation = Quaternion.LookRotation(to - from);
            Game.Camera.fieldOfView = fov; Game.Camera.nearClipPlane = 0.1f;
        }

        /// <summary>The game's own camera: the driver's eyes or the chase view.</summary>
        void GameView(bool firstPerson, bool hud)
        {
            _pose = null; _hud = hud; _view = firstPerson ? "driver" : "chase";
            Game.SetFirstPerson(firstPerson);
        }

        IEnumerator Shot(string view, Pose pose)
        {
            _view = view; _pose = pose; _u = 0f; _hud = false;
            Game.SetFirstPerson(false);          // the driver's whole body is drawn
            pose(0f, out var from, out _, out _);
            if (Game.City != null) Game.City.Refresh(from, true);
            yield return Wait(0.4f);
        }

        IEnumerator Record(float seconds) { yield return RecordWhile(seconds, null); }

        /// <summary>Capture for this long of game time, or until the condition says stop.</summary>
        IEnumerator RecordWhile(float seconds, Func<bool> goOn)
        {
            int total = Mathf.CeilToInt(seconds * GameFps), step = Mathf.Max(1, GameFps / _fps);
            float before = Bus.SignedSpeedMps;
            for (int i = 0; i < total && (goOn == null || goOn()); i++)
            {
                _u = total > 1 ? i / (float)(total - 1) : 0f;
                yield return new WaitForEndOfFrame();
                float speed = Bus.SignedSpeedMps, decel = (Mathf.Abs(before) - Mathf.Abs(speed)) * GameFps;
                before = speed;
                if (i > 0 && !Bus.EdgeContact) _peakDecel = Mathf.Max(_peakDecel, decel);
                _peakLateral = Mathf.Max(_peakLateral, Mathf.Abs(Bus.LocalAcceleration.X));
                _touched |= Bus.EdgeContact;
                if (i % step == 0) Capture();
                _lastProgress = Time.realtimeSinceStartup;
                yield return null;
            }
        }

        void Capture()
        {
            var tex = new Texture2D(UnityEngine.Screen.width, UnityEngine.Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); tex.Apply();
            string file = (++_frame).ToString("0000", CultureInfo.InvariantCulture) + "_" + _scene + ".png";
            File.WriteAllBytes(Path.Combine(Folder, file), tex.EncodeToPNG());
            Destroy(tex);
            if (_frameLog.Length > 0) _frameLog.Append(",\n");
            _frameLog.Append("{\"file\":").Append(Quoted(file)).Append(",\"view\":").Append(Quoted(_view)).Append(",\"t\":").Append(N(Time.time))
                .Append(",\"kph\":").Append(N(Bus.SignedSpeedMps * 3.6f)).Append(",\"routeM\":").Append(N(Game.BusDistance))
                .Append(",\"door\":").Append(Quoted(Game.Shift.Door.State.ToString())).Append(",\"aboard\":").Append(Game.Shift.Aboard)
                .Append(",\"health\":").Append(N(Game.BusHealth01)).Append('}');
        }

        // ------------------------------------------------------------ places

        /// <summary>A point in the bus's own frame (right, up, forward).</summary>
        Vector3 OnBus(float x, float y, float z) => Game.BusVisual.position + Game.BusVisual.rotation * new Vector3(x, y, z);

        /// <summary>How far a camera can go from start along a direction before it would stand inside a building.</summary>
        float Free(Vector3 start, Vector3 direction, float wanted)
        {
            if (Game.City == null) return wanted;
            float clear = 0f;
            for (float d = 0f; d <= wanted; d += 0.5f)
            {
                var p = start + direction * d;
                var at = new P2(p.x, p.z);
                foreach (var b in Game.City.Plan.Buildings)
                    if (p.y < b.Height && Math.Abs(P2.Dot(at - b.Footprint.Center, b.Footprint.AxisX)) <= b.Footprint.Width * 0.5 + 0.6
                        && Math.Abs(P2.Dot(at - b.Footprint.Center, b.Footprint.AxisZ)) <= b.Footprint.Depth * 0.5 + 0.6) return clear;
                clear = d;
            }
            return wanted;
        }

        static void Fixed(Vector3 a, Vector3 b, float f, out Vector3 from, out Vector3 to, out float fov) { from = a; to = b; fov = f; }

        // ------------------------------------------------------------ scenes

        IEnumerator City()
        {
            yield return Fresh("sunny", 0);
            foreach (float start in new[] { 40f, 330f, 880f, 1150f })
            {
                float d = Mathf.Min(start, Game.Route.TotalLengthMeters - 90f);
                yield return Shot("street_" + (int)start, (float u, out Vector3 from, out Vector3 to, out float fov) =>
                {
                    from = RouteScenery.Point(Game.Route, d + u * 30f, 0f, 3.2f, out _);
                    to = RouteScenery.Point(Game.Route, d + u * 30f + 50f, 1.2f, 3f, out _);
                    fov = 65f;
                });
                yield return Record(3f);
            }
            yield return Shot("aerial", (float u, out Vector3 from, out Vector3 to, out float fov) =>
                Fixed(new Vector3(-650f + u * 120f, 430f, -250f), new Vector3(200f, 0f, 800f), 55f, out from, out to, out fov));
            yield return Record(3f);
        }

        IEnumerator Exterior()
        {
            yield return Fresh("sunny", 0);
            float reach = Game.CrewWorld.Layout.halfLength + 7f;
            yield return Shot("orbit", (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                var dir = Game.BusVisual.rotation * Quaternion.Euler(0f, 30f + u * 360f, 0f) * Vector3.forward;
                to = OnBus(0f, 1.6f, 0f);
                var eye = to + Vector3.up * 1.4f;
                float r = Mathf.Max(5f, Free(eye, dir, reach));
                from = eye + dir * r;
                fov = r < reach - 3f ? 75f : 58f;
            });
            yield return Record(14f);
        }

        IEnumerator Interior()
        {
            yield return Fresh("sunny", 14);
            var l = Game.CrewWorld.Layout;
            float y = l.floorY, half = l.halfLength;
            var shots = new (string Name, Vector3 From, Vector3 To)[]
            {
                ("front_to_rear", new Vector3(-0.2f, y + 1.85f, half - 2.2f), new Vector3(0f, y + 0.9f, -half + 1f)),
                ("rear_to_front", new Vector3(0.1f, y + 1.85f, -half + 1f), new Vector3(0f, y + 0.9f, half - 1f)),
                ("middle", new Vector3(-0.7f, y + 1.7f, 0f), new Vector3(0.8f, y + 0.8f, 2.5f)),
                ("cab", new Vector3(0.3f, y + 1.9f, half - 3f), new Vector3(-0.6f, y + 1f, half - 0.5f)),
            };
            foreach (var s in shots)
            {
                yield return Shot(s.Name, (float u, out Vector3 from, out Vector3 to, out float fov) =>
                {
                    from = OnBus(s.From.x, s.From.y, s.From.z); to = OnBus(s.To.x + (u - 0.5f) * 0.5f, s.To.y, s.To.z); fov = 72f;
                });
                yield return Record(3f);
            }
        }

        IEnumerator DriveViews(string weather)
        {
            yield return Fresh(weather, 8);
            _kph = 35f; _drive = true;
            yield return DriveUntil(() => Game.BusDistance > 25f, 20f);
            GameView(true, true);
            yield return Record(7f);
            GameView(false, false);
            yield return Record(7f);
            float height = 2.4f;
            yield return Shot("side_follow", (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                to = OnBus(0f, 1.4f, 1f);
                var right = Game.BusVisual.right * -1f;
                var eye = OnBus(0f, height, 6f);
                from = eye + right * Mathf.Max(2.5f, Free(eye, right, 7f)); fov = 62f;
            });
            yield return Record(5f);
            _facts["routeM"] = N(Game.BusDistance);
        }

        IEnumerator Driving() { yield return DriveViews("sunny"); }
        IEnumerator Night() { yield return DriveViews("night"); }
        IEnumerator Rain() { yield return DriveViews("rain"); }

        Pose Pavement(float stopM, float back, float height) =>
            (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                from = RouteScenery.Point(Game.Route, stopM - back + u * 1.5f, 0.5f, height, out _);
                to = RouteScenery.Point(Game.Route, stopM + 3f, 6f, 1.3f, out _);
                fov = 58f;
            };

        IEnumerator Passengers()
        {
            yield return Fresh("sunny", 0);
            int stop = FirstStop();
            _facts["stop"] = stop.ToString(CultureInfo.InvariantCulture);
            _facts["waiting"] = Game.Shift.Waiting(stop).Count.ToString(CultureInfo.InvariantCulture);
            float m = Game.Stops[stop];
            yield return Shot("stop_wide", Pavement(m, 7f, 2.3f));
            yield return Record(6f);
            yield return Shot("stop_close", Pavement(m, 3f, 1.7f));
            yield return Record(6f);
        }

        IEnumerator Boarding(bool inside)
        {
            var probe = Game.Stops;
            int stop = FirstStop();
            yield return Fresh("sunny", 10, stop);
            float m = probe[stop];
            int waiting = Game.Shift.Waiting(stop).Count, delivered = Game.Shift.Delivered;
            _kph = 30f; _stopAt = m; _drive = true;
            GameView(false, false);
            yield return DriveUntil(() => Game.BusDistance > m - 30f, 60f);
            var door = Game.BusVisual.Find("Anchors")?.Find("Door_front");
            var at = door != null ? door.localPosition : new Vector3(1.3f, 0.4f, Game.CrewWorld.Layout.halfLength - 1.5f);
            float side = Mathf.Sign(at.x == 0f ? 1f : at.x);
            if (inside)
            {
                float y = Game.CrewWorld.Layout.floorY;
                yield return Shot("inside_door", (float u, out Vector3 from, out Vector3 to, out float fov) =>
                {
                    from = OnBus(-side * 0.6f, y + 1.9f, at.z - 4f); to = OnBus(side * 0.6f, y + 0.7f, at.z); fov = 75f;
                });
            }
            else
            {
                yield return Shot("outside_door", (float u, out Vector3 from, out Vector3 to, out float fov) =>
                {
                    var right = Game.BusVisual.right * side;
                    var eye = OnBus(at.x, 2.2f, at.z + 3.5f);
                    from = eye + right * Mathf.Max(2f, Free(eye, right, 5f)); to = OnBus(at.x, 1.1f, at.z - 0.5f); fov = 65f;
                });
            }
            yield return Record(18f);
            _facts["waitingBefore"] = waiting.ToString(CultureInfo.InvariantCulture);
            _facts["waitingAfter"] = Game.Shift.Waiting(stop).Count.ToString(CultureInfo.InvariantCulture);
            _facts["alighted"] = (Game.Shift.Delivered - delivered).ToString(CultureInfo.InvariantCulture);
            _facts["docked"] = Game.Shift.Served(stop) ? "true" : "false";
        }

        IEnumerator BoardingOutside() { yield return Boarding(false); }
        IEnumerator BoardingInside() { yield return Boarding(true); }

        /// <summary>Where the route turns most within 30 m, past the first 80 m.</summary>
        float SharpestCorner(out float degrees)
        {
            float best = 80f; degrees = 0f;
            for (float d = 80f; d < Mathf.Min(1600f, Game.Route.TotalLengthMeters - 60f); d += 5f)
            {
                RouteScenery.Point(Game.Route, d, 0f, 0f, out var a);
                RouteScenery.Point(Game.Route, d + 30f, 0f, 0f, out var b);
                float turn = Quaternion.Angle(a, b);
                if (turn > degrees + 1f) { degrees = turn; best = d; }
            }
            return best;
        }

        IEnumerator Braking()
        {
            yield return Fresh("sunny", 26);
            float corner = SharpestCorner(out float degrees);
            _kph = 40f; _drive = true;
            GameView(false, false);
            yield return DriveUntil(() => Game.BusDistance > corner - 35f, 240f);
            _peakDecel = _peakLateral = 0f;
            int falls = Game.Crowd.Falls, tumbles = Game.Crowd.Tumbles;
            yield return Record(5f);
            var y = Game.CrewWorld.Layout.floorY;
            Pose cabin = (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                from = OnBus(-0.2f, y + 1.85f, Game.CrewWorld.Layout.halfLength - 2.2f); to = OnBus(0f, y + 0.9f, -3f); fov = 75f;
            };
            yield return Shot("cornering_cabin", cabin);
            yield return Record(5f);
            _kph = 45f;
            yield return DriveUntil(() => Bus.SignedSpeedMps * 3.6f > 38f, 30f);
            yield return Shot("braking_cabin", cabin);
            yield return Record(1f);
            _fullBrake = true;
            yield return Record(4f);
            _fullBrake = false;
            yield return DriveUntil(() => Bus.SignedSpeedMps * 3.6f > 36f, 30f);
            GameView(false, false);
            _fullBrake = true;
            yield return Record(4f);
            _facts["cornerAtM"] = N(corner); _facts["cornerDegreesIn30m"] = N(degrees);
            _facts["peakDecelMps2"] = N(_peakDecel); _facts["peakLateralMps2"] = N(_peakLateral);
            _facts["falls"] = (Game.Crowd.Falls - falls).ToString(CultureInfo.InvariantCulture);
            _facts["tumbles"] = (Game.Crowd.Tumbles - tumbles).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Stands the bus 20 to 30 m in front of a building near the start, facing it, with a clear run.</summary>
        bool LineUpWithAWall()
        {
            var world = Game.RoamWorld;
            float x0 = Bus.Position.X, z0 = Bus.Position.Z, halfL = Game.CrewWorld.Layout.halfLength, halfW = Game.CrewWorld.Layout.halfWidth + 0.095f;
            var near = world.Solids.Where(s => s.HalfWidth >= 3f && s.HalfLength >= 3f)
                .OrderBy(s => (s.X - x0) * (s.X - x0) + (s.Z - z0) * (s.Z - z0)).Take(80);
            foreach (var s in near)
                for (int k = 0; k < 4; k++)
                {
                    float yaw = s.Yaw + k * Mathf.PI * 0.5f, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
                    float depth = k % 2 == 0 ? s.HalfLength : s.HalfWidth;
                    float back = depth + halfL + 24f, x = s.X - sin * back, z = s.Z - cos * back;
                    bool clear = true;
                    for (float d = 0f; d <= 20f && clear; d += 1f) clear = world.Free(new Sim.RoamBox(x + sin * d, z + cos * d, halfW + 0.3f, halfL, yaw));
                    if (clear && Bus.PlaceAt(x, z, yaw * Mathf.Rad2Deg)) return true;
                }
            return false;
        }

        IEnumerator Crash()
        {
            if (!LineUpWithAWall()) { _facts["failed"] = Quoted("no building with a clear run was found"); yield break; }
            Game.Bus.SyncPose();
            float health = Game.BusHealth01;
            Pose watch = (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                var left = -Game.BusVisual.right;
                var eye = OnBus(0f, 3.2f, Game.CrewWorld.Layout.halfLength + 2f);
                from = eye + left * Mathf.Max(3f, Free(eye, left, 11f)); to = OnBus(0f, 1.5f, Game.CrewWorld.Layout.halfLength - 2f); fov = 62f;
            };
            yield return Shot("crash_outside", watch);
            yield return Record(1f);
            _drive = false; _touched = false;
            float before = 0f;
            // straight ahead with the throttle down until something stops the bus (no route following here)
            int frames = 0;
            yield return RecordWhile(15f, () =>
            {
                _pilot.Throttle = 1f; _pilot.Brake = 0f; _pilot.Steer = 0f;
                if (!_touched) before = Mathf.Max(before, Mathf.Abs(Bus.SignedSpeedMps));
                return !_touched || ++frames < GameFps / 2;
            });
            _pilot.Throttle = 0f;
            _facts["hit"] = _touched ? "true" : "false";
            _facts["kphBeforeImpact"] = N(before * 3.6f);
            yield return Record(3f);
            _facts["healthBefore"] = N(health); _facts["healthAfter"] = N(Game.BusHealth01);
            _facts["broken"] = Quoted(string.Join(",", Enum.GetValues(typeof(Sim.BusSystem)).Cast<Sim.BusSystem>().Where(b => Game.Shift.Damage.IsFailed(b))));
            _facts["panesShattered"] = Game.BusPanesShattered.ToString(CultureInfo.InvariantCulture);
        }

        IEnumerator Collision()
        {
            yield return Fresh("sunny", 6);
            yield return Crash();
            float y = Game.CrewWorld.Layout.floorY;
            yield return Shot("damage_front", (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                var dir = Game.BusVisual.rotation * Quaternion.Euler(0f, -70f + u * 140f, 0f) * Vector3.forward;
                to = OnBus(0f, 1.6f, Game.CrewWorld.Layout.halfLength);
                from = to + Vector3.up + dir * Mathf.Max(3f, Free(to + Vector3.up, dir, 6f)); fov = 60f;
            });
            yield return Record(5f);
            GameView(true, true);
            yield return Record(3f);
            _damagedBusReady = true;
        }

        IEnumerator Damaged()
        {
            bool carried = _damagedBusReady;
            if (!carried) yield return Fresh("sunny", 6);
            int injected = 0;
            // the crash of the scene before may only have scratched it: make it plainly damaged, and say so
            while (Game.BusHealth01 > 0.7f && injected < 6) { Game.Shift.Damage.Collision(1f, injected % 2 == 0 ? 1 : -1); injected++; yield return null; }
            bool drawn = !Game.BodyDamage.Any;
            if (drawn) Game.Batter();                  // the body shows where it was struck, not how low the health is
            _facts["bodyDamageInjected"] = drawn ? "true" : "false";
            _facts["sameBusAsCollision"] = carried ? "true" : "false";
            _facts["injectedCollisions"] = injected.ToString(CultureInfo.InvariantCulture);
            _facts["health"] = N(Game.BusHealth01);
            Bus.BackToRoad(); Game.Bus.SyncPose();
            yield return Wait(1f);
            float from0 = Game.BusDistance;
            _kph = 30f; _drive = true;
            GameView(false, false);
            yield return Record(5f);
            GameView(true, true);
            yield return Record(5f);
            float left = Game.CrewWorld.Layout.halfLength;
            yield return Shot("damaged_outside", (float u, out Vector3 from, out Vector3 to, out float fov) =>
            {
                var dir = Game.BusVisual.rotation * Quaternion.Euler(0f, -40f - u * 60f, 0f) * Vector3.forward;
                to = OnBus(0f, 1.5f, 1f);
                from = to + Vector3.up * 1.2f + dir * Mathf.Max(4f, Free(to + Vector3.up * 1.2f, dir, left + 5f)); fov = 62f;
            });
            yield return Record(5f);
            _facts["metresDriven"] = N(Game.BusDistance - from0);
            _damagedBusReady = false;
        }

        IEnumerator Hud()
        {
            int stop = FirstStop();
            // doors as a player has them: they move when asked, so the door hint is on screen
            yield return Fresh("sunny", 6, -1, true, false, true);
            float m = Game.Stops[stop];
            _kph = 35f; _stopAt = m; _drive = true;
            GameView(true, true);
            yield return Record(5f);
            yield return DriveUntil(() => Game.BusDistance > m - 25f, 60f);
            yield return Record(8f);
            GameView(false, true);
            yield return Record(3f);
        }

        // ------------------------------------------------------------ report

        static string N(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "0" : v.ToString("0.00", CultureInfo.InvariantCulture);

        static string Quoted(string s) => "\"" + string.Concat((s ?? "").Select(c =>
            c == '"' ? "\\\"" : c == '\\' ? "\\\\" : c < ' ' ? "\\u" + ((int)c).ToString("x4") : c.ToString())) + "\"";

        void Write(bool finished)
        {
            File.WriteAllText(Path.Combine(Folder, "showcase.json"),
                "{\"finished\":" + (finished ? "true" : "false") + ",\"fps\":" + _fps + ",\"frameCount\":" + _frame
                + ",\"width\":" + UnityEngine.Screen.width + ",\"height\":" + UnityEngine.Screen.height
                + ",\"errors\":[" + string.Join(",", _errors.Select(Quoted)) + "]"
                + ",\n\"scenes\":[\n" + string.Join(",\n", _sceneLog) + "\n],\n\"frames\":[\n" + _frameLog + "\n]}\n");
        }

        void Finish()
        {
            if (_done) return;
            _done = true;
            StopAllCoroutines();
            Time.captureFramerate = 0;
            Write(true);
            Debug.Log("ttShowcase done: " + _frame + " frames");
            Application.Quit();
        }
    }
}
