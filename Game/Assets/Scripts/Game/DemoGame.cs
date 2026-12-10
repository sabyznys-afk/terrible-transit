using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Passengers;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// First playable scene: one bus, one route, the driver cockpit and its HUD. Everything is placeholder boxes built at start from the
    /// serialized route chunks, string tables and materials (assigned by TerribleTransit.Build.BuildScript.CreateDemoScene).
    /// </summary>
    public sealed class DemoGame : MonoBehaviour
    {
        public TextAsset[] RouteChunks; public TextAsset StringsEn, StringsCs;
        public Material RoadMaterial, BlockMaterial, StopMaterial, GroundMaterial, BusMaterial, GlassMaterial, WheelMaterial, PassengerMaterial, AngryMaterial;
        public float SpeedLimitMps = 13.9f;   // 50 km/h, PROVISIONAL

        public static readonly PlayerId LocalPlayer = new PlayerId(1);
        public BusDriveBehaviour Bus { get; private set; }
        public DriverCockpit Cockpit { get; private set; }
        public DriverHudView Hud { get; private set; }
        public Camera Camera { get; private set; }
        public Canvas HelpCanvas { get; private set; }
        public Transform BusVisual { get; private set; }
        public DemoShift Shift { get; private set; }
        public DoorOperatorStation DoorStation { get; private set; }
        public ConductorStation ConductorStation { get; private set; }
        public MechanicStation MechanicStation { get; private set; }
        public EntertainerStation EntertainerStation { get; private set; }
        public NavigatorStation NavigatorStation { get; private set; }
        public RoofOperatorStation RoofStation { get; private set; }
        public SupervisorStation SupervisorStation { get; private set; }
        readonly Dictionary<StationId, StationBase> _others = new Dictionary<StationId, StationBase>();
        static readonly StationId[] Order = { StationId.Driver, StationId.DoorOperator, StationId.Conductor, StationId.Mechanic, StationId.Entertainer, StationId.Navigator, StationId.RoofOperator, StationId.Supervisor };
        static readonly string[] StationKeys = { "driver", "door", "conductor", "mechanic", "entertainer", "navigator", "roof", "supervisor" };
        /// <summary>The local player left the wheel while standing: the bus stays where it is.</summary>
        public bool Parked { get; private set; }
        /// <summary>Station the local player mans, or null.</summary>
        public StationId? Station
        {
            get
            {
                if (Cockpit.Operator == LocalPlayer) return StationId.Driver;
                foreach (var pair in _others) if (pair.Value.Operator == LocalPlayer) return pair.Key;
                return null;
            }
        }

        RouteSource _route; ILocalization _loc; Text _help, _status, _summary;
        readonly Dictionary<int, MeshRenderer> _figures = new Dictionary<int, MeshRenderer>();
        List<float> _stopDistances; List<Vector3> _stopPlaces; List<Quaternion> _stopFacing;
        DriverInputBehaviour _input; GameObject _world;
        Vector3 _prevPos, _curPos; Quaternion _prevRot, _curRot;

        void Start()
        {
            var specs = RouteChunks.Where(t => t != null).OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.text);
            var baked = RouteBaker.BakeSpecs(specs);
            if (!baked.IsOk) { Debug.LogError("Route failed to bake: " + baked.Detail); enabled = false; return; }
            _route = new RouteSource("downtown", baked.Value);

            var loc = new LocalizationService(Application.systemLanguage == SystemLanguage.Czech ? "cs" : "en");
            loc.Add(StringTable.Parse("en", StringsEn.text).Value); loc.Add(StringTable.Parse("cs", StringsCs.text).Value); _loc = loc;

            RouteScenery.Build(_route, RoadMaterial, BlockMaterial, StopMaterial, GroundMaterial);
            FindStops();

            var cam = new GameObject("ChaseCamera", typeof(Camera), typeof(AudioListener)); Camera = cam.GetComponent<Camera>(); Camera.farClipPlane = 600f;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Hud = DriverHudView.Create(_loc);
            BuildHelp();
            SpawnBus(input: new KeyboardGamepadInput());
        }

        /// <summary>(Re)creates the bus at the route start with the local player seated. Tests pass their own input service.</summary>
        public void SpawnBus(IInputService input)
        {
            if (_world != null) DestroyImmediate(_world);
            _world = new GameObject("BusWorld");

            var sim = new GameObject("BusSim"); sim.transform.SetParent(_world.transform);
            Bus = sim.AddComponent<BusDriveBehaviour>(); Bus.Init(_route, HandlingProfiles.City); Bus.SpeedLimitMps = SpeedLimitMps;
            var registry = new StationRegistry(); Parked = false;
            Cockpit = DriverCockpit.Create(sim.transform, registry, Bus, new Vector3(-0.7f, 0f, 4.5f));
            DoorStation = sim.AddComponent<DoorOperatorStation>(); DoorStation.Init(registry);
            ConductorStation = sim.AddComponent<ConductorStation>(); ConductorStation.Init(registry);
            MechanicStation = sim.AddComponent<MechanicStation>(); MechanicStation.Init(registry);
            EntertainerStation = sim.AddComponent<EntertainerStation>(); EntertainerStation.Init(registry);
            NavigatorStation = sim.AddComponent<NavigatorStation>(); NavigatorStation.Init(registry);
            RoofStation = sim.AddComponent<RoofOperatorStation>(); RoofStation.Init(registry);
            SupervisorStation = sim.AddComponent<SupervisorStation>(); SupervisorStation.Init(registry);
            _others.Clear();
            foreach (var st in new StationBase[] { DoorStation, ConductorStation, MechanicStation, EntertainerStation, NavigatorStation, RoofStation, SupervisorStation }) _others[st.Id] = st;
            _figures.Clear(); Shift = new DemoShift(_stopDistances);
            _input = sim.AddComponent<DriverInputBehaviour>(); _input.Init(input, LocalPlayer, Cockpit.Station, Bus);
            var presenter = sim.AddComponent<DriverHudPresenter>(); presenter.View = Hud; presenter.Bus = Bus; presenter.Station = Cockpit.Station; presenter.LocalPlayer = LocalPlayer;
            Cockpit.Interact(LocalPlayer);

            BusVisual = BuildBusVisual(_world.transform);
            _curPos = _prevPos = Bus.transform.position; _curRot = _prevRot = Bus.transform.rotation;
            BusVisual.SetPositionAndRotation(_curPos, _curRot);
            PlaceCamera(true);
        }

        void FindStops()
        {
            _stopDistances = new List<float>(); _stopPlaces = new List<Vector3>(); _stopFacing = new List<Quaternion>();
            float before = 0f;
            for (int c = 0; c < _route.ChunkCount; c++)
            {
                float length = _route.GetChunk(c).Value.LengthMeters;
                foreach (var t in _route.StopPositions(c))
                {
                    var p = _route.Sample(c, t);
                    var fwd = new Vector3(p.Tangent.X, p.Tangent.Y, p.Tangent.Z).normalized;
                    _stopDistances.Add(before + t * length);
                    _stopPlaces.Add(new Vector3(p.Position.X, p.Position.Y, p.Position.Z) + Vector3.Cross(Vector3.up, fwd) * (RouteScenery.RoadHalfWidthM + 1.2f));
                    _stopFacing.Add(Quaternion.LookRotation(fwd));
                }
                before += length;
            }
        }

        /// <summary>Metres driven along the route.</summary>
        public float BusDistance
        {
            get
            {
                var b = Bus.Controller.Bus; float d = 0f;
                for (int c = 0; c < b.RouteChunk; c++) d += _route.GetChunk(c).Value.LengthMeters;
                return d + b.RouteT * _route.GetChunk(b.RouteChunk).Value.LengthMeters;
            }
        }

        void FixedUpdate()
        {
            if (Bus == null || Shift == null) return;
            var b = Bus.Controller.Bus;
            Shift.MechanicManned = MechanicStation.IsManned; Shift.EntertainerManned = EntertainerStation.IsManned;
            Shift.NavigatorManned = NavigatorStation.IsManned; Shift.RoofManned = RoofStation.IsManned; Shift.SupervisorManned = SupervisorStation.IsManned;
            Shift.Throttle01 = Bus.Controller.LastOutput.TargetSpeedMps / DriverLogic.MaxSpeedMps;
            Shift.Tick(Time.fixedDeltaTime, BusDistance, b.SpeedKph / 3.6f, b, DoorStation.IsManned, ConductorStation.IsManned);
            Bus.Hold = Parked || Shift.Door.State != DoorState.Closed;
            Bus.Controller.Power = Shift.Mechanic.PowerFactor;
        }

        // Passengers are capsules: in a row at their stop, in a seat or in the aisle once aboard, red when upset.
        void DrawPassengers()
        {
            var seen = new HashSet<int>();
            for (int s = 0; s < Shift.StopCount; s++)
            {
                var queue = Shift.Waiting(s);
                for (int i = 0; i < queue.Count; i++)
                    Figure(queue[i].Id, _world.transform, _stopPlaces[s] + _stopFacing[s] * new Vector3(0f, 0.8f, -1.5f - i * 0.8f), PassengerMaterial, seen);
            }
            int seat = 0, standing = 0;
            foreach (var a in Shift.Sim.Agents)
            {
                if (a.State == PassengerState.Alighted) continue;
                Vector3 at;
                if (a.HoldsSeat) { at = new Vector3(seat % 2 == 0 ? -0.75f : 0.75f, 1.75f, 3.6f - (seat / 2) * 1.1f); seat++; }
                else { at = new Vector3(0f, 2.0f, 3.2f - standing * 0.9f); standing++; }
                Figure(a.Id, BusVisual, at, a.State == PassengerState.Agitated ? AngryMaterial : PassengerMaterial, seen);
            }
            var gone = _figures.Keys.Where(k => !seen.Contains(k)).ToList();
            foreach (var k in gone) { if (_figures[k] != null) Destroy(_figures[k].gameObject); _figures.Remove(k); }
        }

        void Figure(int id, Transform parent, Vector3 localPosition, Material material, HashSet<int> seen)
        {
            seen.Add(id);
            if (!_figures.TryGetValue(id, out var r) || r == null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule); g.name = "Passenger" + id; Destroy(g.GetComponent<Collider>());
                g.transform.localScale = new Vector3(0.55f, 0.7f, 0.55f);
                r = g.GetComponent<MeshRenderer>(); _figures[id] = r;
            }
            if (r.transform.parent != parent) r.transform.SetParent(parent, false);
            r.transform.localPosition = localPosition;
            if (r.sharedMaterial != material) r.sharedMaterial = material;
        }

        string Status()
        {
            var lines = new List<string> { string.Format(_loc.T("game.shift.score"), Shift.Aboard, DemoShift.Capacity, Shift.Delivered, Shift.Fares) };
            int next = Shift.NextStop;
            if (Shift.Boarding) lines.Add(_loc.T("game.shift.boarding"));
            else if (Shift.DockedStop >= 0 && Shift.Served(Shift.DockedStop) && Shift.Door.State == DoorState.Closed) lines.Add(_loc.T("game.shift.go"));
            else if (next >= 0 && Shift.StopDistance(next) - BusDistance < 60f) lines.Add(string.Format(_loc.T("game.shift.brake"), Shift.Waiting(next).Count));
            else if (next >= 0) lines.Add(string.Format(_loc.T("game.shift.waiting"), Shift.Waiting(next).Count));
            if (Shift.Angry > 0) lines.Add(string.Format(_loc.T("game.shift.angry"), Shift.Angry));
            if (Shift.Missed + Shift.LeftAngry > 0) lines.Add(string.Format(_loc.T("game.shift.lost"), Shift.Missed, Shift.LeftAngry));
            lines.Add(_loc.T("game.door." + Shift.Door.State.ToString().ToLowerInvariant()));
            lines.Add(string.Format(_loc.T("game.fare.queue"), Shift.Conductor.Queue.Count));
            if (Shift.OpenDispute >= 0) lines.Add(_loc.T("game.fare.dispute"));

            var mechanic = Shift.Mechanic;
            lines.Add(string.Format(_loc.T("game.engine"), Mathf.RoundToInt(mechanic.Heat), Mathf.RoundToInt(mechanic.Fuel), Mathf.RoundToInt(mechanic.TyreHealth)));
            if (mechanic.FuseBlown) lines.Add(_loc.T("game.fault.fuse"));
            if (mechanic.Overheating) lines.Add(_loc.T("game.fault.heat"));
            lines.Add(_loc.T("game.music." + Shift.Entertainer.Mode.ToString().ToLowerInvariant()));

            if (Shift.Roof.Items.Count > 0) lines.Add(string.Format(_loc.T("game.roof"), Shift.Roof.Items.Count, Shift.Unstrapped, Shift.Roof.Lost));
            if (Shift.Complaints.Count > 0) lines.Add(string.Format(_loc.T("game.complaints"), Shift.Complaints.Count));

            var station = Station;
            lines.Add(_loc.T("game.station." + (station.HasValue ? StationKeys[System.Array.IndexOf(Order, station.Value)] : "none")));
            if (station == StationId.Navigator)
                foreach (var ahead in Shift.StopsAhead(BusDistance).Take(3)) lines.Add(string.Format(_loc.T("game.callout"), Mathf.RoundToInt(ahead.Value), Shift.Waiting(ahead.Key).Count));
            if (station == StationId.RoofOperator) lines.Add(_loc.T("game.action.strap"));
            if (station == StationId.Supervisor && Shift.Complaints.Count > 0)
            {
                var c = Shift.Complaints[0];
                lines.Add(string.Format(_loc.T("game.complaint"), Mathf.RoundToInt(c.SpeedKph), Mathf.RoundToInt(DemoShift.PeeveSpeedMps * 3.6f), c.Lurch.ToString("0.0"), DemoShift.PeeveLurchMps2.ToString("0.0")));
                lines.Add(string.Format(_loc.T("game.action.rule"), Shift.Supervisor.StampsLeft));
            }
            if (station == StationId.Mechanic) lines.Add(_loc.T("game.action.repair"));
            if (station == StationId.Entertainer) lines.Add(_loc.T("game.action.music"));
            if (station == StationId.DoorOperator) lines.Add(_loc.T(Shift.Door.State == DoorState.Open || Shift.Door.State == DoorState.Opening ? "game.action.close" : "game.action.open"));
            if (station == StationId.Conductor) lines.Add(_loc.T(Shift.OpenDispute >= 0 ? "game.action.settle" : "game.action.fare"));
            if (station == StationId.Driver && Shift.Door.State != DoorState.Closed) lines.Add(_loc.T("game.doors_hold"));
            if (Parked) lines.Add(_loc.T("game.parked"));
            return string.Join("\n", lines);
        }

        /// <summary>Shown once every stop is served or passed; empty before that.</summary>
        public string Summary() => !Shift.Finished ? "" : string.Join("\n", new[]
        {
            _loc.T("game.summary.title"),
            string.Format(_loc.T("game.summary.delivered"), Shift.Delivered),
            string.Format(_loc.T("game.summary.fares"), Shift.Fares),
            string.Format(_loc.T("game.summary.missed"), Shift.Missed),
            string.Format(_loc.T("game.summary.walked"), Shift.LeftAngry),
            string.Format(_loc.T("game.summary.disputes"), Shift.DisputesLost),
            string.Format(_loc.T("game.summary.luggage"), Shift.Roof.Lost),
            string.Format(_loc.T("game.summary.rulings"), Shift.Supervisor.Upheld, Shift.Supervisor.Upheld + Shift.Supervisor.Overruled),
        });

        public void ToggleSeat() { if (Station.HasValue) TakeStation(null); else TakeStation(StationId.Driver); }

        /// <summary>Move the local player to the driver, door or conductor station; null leaves everything to Clunky Auto.</summary>
        public void TakeStation(StationId? wanted)
        {
            var now = Station;
            if (now == wanted) return;
            if (now == StationId.Driver) { Parked = Bus.Controller.Bus.SpeedKph / 3.6f < DemoShift.DockSpeedMps; Cockpit.Leave(LocalPlayer); }
            else if (now.HasValue) _others[now.Value].SetOperator(PlayerId.None);

            if (wanted == StationId.Driver) { Parked = false; Cockpit.Interact(LocalPlayer); }
            else if (wanted.HasValue) _others[wanted.Value].Interact(LocalPlayer);
        }

        static StationId NextStation(StationId? now) => Order[now.HasValue ? (System.Array.IndexOf(Order, now.Value) + 1) % Order.Length : 0];

        /// <summary>The second button: only the supervisor has one (reject the complaint).</summary>
        public void StationSecondAction() { if (Station == StationId.Supervisor) Shift.Rule(false); }

        /// <summary>The action button of the manned station.</summary>
        public void StationAction()
        {
            if (Station == StationId.DoorOperator) Shift.DoorAction(Bus.Controller.Bus.SpeedKph / 3.6f);
            else if (Station == StationId.Conductor) Shift.ConductorAction();
            else if (Station == StationId.Mechanic) Shift.MechanicAction(Bus.Controller.Bus.SpeedKph / 3.6f);
            else if (Station == StationId.Entertainer) Shift.EntertainerAction();
            else if (Station == StationId.RoofOperator) Shift.StrapLuggage();
            else if (Station == StationId.Supervisor) Shift.Rule(true);
        }

        Transform BuildBusVisual(Transform parent)
        {
            var root = new GameObject("BusVisual").transform; root.SetParent(parent, false);
            RouteScenery.Box(root, "Floor", new Vector3(0f, 0.85f, 0f), Quaternion.identity, new Vector3(2.5f, 0.9f, 11f), BusMaterial);
            foreach (var x in new[] { -1.2f, 1.2f }) RouteScenery.Box(root, "Side", new Vector3(x, 1.5f, 0f), Quaternion.identity, new Vector3(0.1f, 0.4f, 11f), BusMaterial);
            RouteScenery.Box(root, "Front", new Vector3(0f, 1.9f, 5.45f), Quaternion.identity, new Vector3(2.5f, 1.2f, 0.1f), BusMaterial);
            RouteScenery.Box(root, "Windscreen", new Vector3(0f, 2.1f, 5.51f), Quaternion.identity, new Vector3(2.3f, 0.7f, 0.06f), GlassMaterial);
            foreach (var x in new[] { -0.9f, 0.9f }) RouteScenery.Box(root, "TailLight", new Vector3(x, 0.9f, -5.5f), Quaternion.identity, new Vector3(0.35f, 0.2f, 0.07f), StopMaterial);
            foreach (var x in new[] { -1.2f, 1.2f }) foreach (var z in new[] { -3.8f, 3.8f })
                RouteScenery.Box(root, "Wheel", new Vector3(x, 0.45f, z), Quaternion.identity, new Vector3(0.35f, 0.9f, 0.9f), WheelMaterial);
            return root;
        }

        void BuildHelp()
        {
            var go = new GameObject("Help", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); HelpCanvas = go.GetComponent<Canvas>(); HelpCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = DriverHudView.Reference; scaler.matchWidthOrHeight = 0.5f;
            var t = new GameObject("HelpText", typeof(RectTransform)).AddComponent<Text>(); var rt = t.rectTransform; rt.SetParent(go.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); rt.anchoredPosition = new Vector2(-24f, 24f); rt.sizeDelta = new Vector2(520f, 180f);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = 20; t.color = Color.white; t.alignment = TextAnchor.LowerRight; t.raycastTarget = false;
            var edge = t.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0f, 0f, 0f, 0.8f); edge.effectDistance = new Vector2(1.5f, -1.5f);   // readable on the bright sky; the copies below inherit it
            _help = t;
            var s = Instantiate(t, go.transform); s.name = "StatusText"; var sr = s.rectTransform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0f, 1f); sr.anchoredPosition = new Vector2(24f, -64f); sr.sizeDelta = new Vector2(620f, 540f);
            s.alignment = TextAnchor.UpperLeft; s.fontSize = 22; _status = s;
            var u = Instantiate(t, go.transform); u.name = "SummaryText"; var ur = u.rectTransform;
            ur.anchorMin = ur.anchorMax = ur.pivot = new Vector2(0.5f, 0.5f); ur.anchoredPosition = new Vector2(0f, 90f); ur.sizeDelta = new Vector2(700f, 340f);
            u.alignment = TextAnchor.MiddleCenter; u.fontSize = 32; u.text = ""; _summary = u;
        }

        void Update()
        {
            if (Bus == null) return;
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton0)) ToggleSeat();
            if (Input.GetKeyDown(KeyCode.Alpha1)) TakeStation(StationId.Driver);
            if (Input.GetKeyDown(KeyCode.Alpha2)) TakeStation(StationId.DoorOperator);
            if (Input.GetKeyDown(KeyCode.Alpha3)) TakeStation(StationId.Conductor);
            if (Input.GetKeyDown(KeyCode.Alpha4)) TakeStation(StationId.Mechanic);
            if (Input.GetKeyDown(KeyCode.Alpha5)) TakeStation(StationId.Entertainer);
            if (Input.GetKeyDown(KeyCode.Alpha6)) TakeStation(StationId.Navigator);
            if (Input.GetKeyDown(KeyCode.Alpha7)) TakeStation(StationId.RoofOperator);
            if (Input.GetKeyDown(KeyCode.Alpha8)) TakeStation(StationId.Supervisor);
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton3)) StationSecondAction();
            if (Input.GetKeyDown(KeyCode.JoystickButton5)) TakeStation(NextStation(Station));
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton2)) StationAction();
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton7)) SpawnBus(new KeyboardGamepadInput());
            if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();

            var lines = new List<string> { _loc.T("game.help.drive"), _loc.T(Station.HasValue ? "game.help.leave" : "game.help.take"), _loc.T("game.help.stations"), _loc.T("game.help.restart"), _loc.T("game.help.quit") };
            if (Cockpit.Operator != LocalPlayer && !Parked) lines.Insert(0, _loc.T("game.autopilot"));
            if (Bus.Controller.Bus.AtEnd) lines.Insert(0, _loc.T("game.route_end"));
            var text = string.Join("\n", lines); if (_help.text != text) _help.text = text;
            var status = Status(); if (_status.text != status) _status.text = status;
            var summary = Summary(); if (_summary.text != summary) _summary.text = summary;
        }

        // The bus moves in FixedUpdate; the picture interpolates between the last two poses so it stays smooth at any frame rate.
        void LateUpdate()
        {
            if (Bus == null) return;
            if (Bus.transform.position != _curPos || Bus.transform.rotation != _curRot) { _prevPos = _curPos; _prevRot = _curRot; _curPos = Bus.transform.position; _curRot = Bus.transform.rotation; }
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            BusVisual.SetPositionAndRotation(Vector3.Lerp(_prevPos, _curPos, a), Quaternion.Slerp(_prevRot, _curRot, a));
            DrawPassengers();
            PlaceCamera(false);
        }

        void PlaceCamera(bool snap)
        {
            var want = BusVisual.position + BusVisual.rotation * new Vector3(0f, 7f, -15f);
            var t = Camera.transform;
            t.position = snap ? want : Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            t.LookAt(BusVisual.position + BusVisual.rotation * new Vector3(0f, 1.5f, 6f));
        }
    }
}
