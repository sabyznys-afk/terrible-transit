using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The playable scene: one bus, one route, eight stations. Alone or as the host of a network shift this runs the simulation;
    /// as a client it only draws the ShiftView the host sends. The world is built at start from the serialized route chunks,
    /// string tables and art (assigned by TerribleTransit.Build.BuildScript.CreateDemoScene).
    /// </summary>
    public sealed class DemoGame : MonoBehaviour
    {
        public TextAsset[] RouteChunks; public TextAsset StringsEn, StringsCs;
        public Material RoadMaterial, GroundMaterial;
        public GameObject BusPrefab; public GameObject[] PassengerPrefabs, StreetModules; public TextAsset StreetLayout;
        public float SpeedLimitMps = 13.9f;   // 50 km/h, PROVISIONAL

        /// <summary>The player of an offline game, and the host of a network one.</summary>
        public static readonly PlayerId LocalPlayer = new PlayerId(1);
        /// <summary>Who this screen belongs to.</summary>
        public PlayerId Me { get; private set; } = LocalPlayer;
        public CrewLink Link { get; private set; }
        /// <summary>A client: the host runs the simulation, this side only draws.</summary>
        public bool Replica => Link != null && !Link.IsHost;
        public ShiftView View { get; private set; } = new ShiftView();

        public BusDriveBehaviour Bus { get; private set; }
        public DriverCockpit Cockpit { get; private set; }
        public DriverHudView Hud { get; private set; }
        public ShiftHud ShiftHud { get; private set; }
        public NetPlay Net { get; private set; }
        public MenuController Menu { get; private set; }
        public GameSettings Settings { get; private set; }
        public Camera Camera { get; private set; }
        public Canvas HelpCanvas => ShiftHud.Canvas;
        public Transform BusVisual => BusArt?.Root;
        public DemoBusArt BusArt { get; private set; }
        public DemoShift Shift { get; private set; }
        public PassengerCrowd Crowd { get; private set; }
        public DoorOperatorStation DoorStation { get; private set; }
        public ConductorStation ConductorStation { get; private set; }
        public MechanicStation MechanicStation { get; private set; }
        public EntertainerStation EntertainerStation { get; private set; }
        public NavigatorStation NavigatorStation { get; private set; }
        public RoofOperatorStation RoofStation { get; private set; }
        public SupervisorStation SupervisorStation { get; private set; }
        readonly Dictionary<StationId, StationBase> _others = new Dictionary<StationId, StationBase>();
        /// <summary>The bus was left standing by its driver: it stays where it is.</summary>
        public bool Parked { get; private set; }
        /// <summary>Forward acceleration of the bus, m/s2, smoothed; negative when braking.</summary>
        public float Lurch { get; private set; }
        /// <summary>Where this player's driving comes from.</summary>
        public IInputService LocalInput { get; set; }

        /// <summary>Station this player mans, or null.</summary>
        public StationId? Station => Replica ? FromView(Me) : StationOf(Me);

        public StationId? StationOf(PlayerId player)
        {
            if (player.IsNone) return null;
            if (Cockpit.Operator == player) return StationId.Driver;
            foreach (var pair in _others) if (pair.Value.Operator == player) return pair.Key;
            return null;
        }

        StationId? FromView(PlayerId player)
        {
            for (int i = 0; i < View.Operators.Length; i++) if (View.Operators[i] == player.Value) return (StationId)i;
            return null;
        }

        RouteSource _route; LocalizationService _loc; DriverInputBehaviour _input; GameObject _world;
        List<float> _stopDistances; float _speed;
        Vector3 _prevPos, _curPos; Quaternion _prevRot, _curRot;
        readonly Dictionary<ulong, string> _names = new Dictionary<ulong, string>();

        float _hudTimer;

        public string Text(string key) => _loc.T(key);

        void Start()
        {
            var specs = RouteChunks.Where(t => t != null).OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.text);
            var baked = RouteBaker.BakeSpecs(specs);
            if (!baked.IsOk) { Debug.LogError("Route failed to bake: " + baked.Detail); enabled = false; return; }
            _route = new RouteSource("downtown", baked.Value);

            Settings = GameSettings.Load();
            _loc = new LocalizationService("en");
            _loc.Add(StringTable.Parse("en", StringsEn.text).Value); _loc.Add(StringTable.Parse("cs", StringsCs.text).Value);
            _loc.Language = Settings.EffectiveLanguage;

            FindStops();
            RouteScenery.Build(_route, _stopDistances, StreetLayout.text, StreetModules, RoadMaterial, GroundMaterial);

            var cam = new GameObject("ChaseCamera", typeof(Camera), typeof(AudioListener)); Camera = cam.GetComponent<Camera>(); Camera.farClipPlane = 600f;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Hud = DriverHudView.Create(_loc);
            ShiftHud = ShiftHud.Create(_loc);
            SpawnBus(input: PlayerControls());
            Net = gameObject.AddComponent<NetPlay>(); Net.Game = this;
            Menu = gameObject.AddComponent<MenuController>(); Menu.Init(this, _loc);
            var report = PerfProbe.RequestedReport();
            if (report != null) { var probe = gameObject.AddComponent<PerfProbe>(); probe.Game = this; probe.ReportPath = report; }
        }

        /// <summary>(Re)creates the bus at the route start with this player at the wheel. Tests pass their own input service.</summary>
        public void SpawnBus(IInputService input)
        {
            if (_world != null) DestroyImmediate(_world);
            _world = new GameObject("BusWorld");
            LocalInput = input;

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
            Shift = new DemoShift(_stopDistances); Lurch = 0f; _speed = 0f; View = new ShiftView();
            _input = sim.AddComponent<DriverInputBehaviour>(); _input.Init(input, Me, Cockpit.Station, Bus);
            var presenter = sim.AddComponent<DriverHudPresenter>(); presenter.View = Hud; presenter.Bus = Bus; presenter.Station = Cockpit.Station; presenter.LocalPlayer = Me;
            Cockpit.Interact(Me);

            BusArt = new DemoBusArt(BusPrefab, _world.transform);
            Crowd = new PassengerCrowd(PassengerPrefabs, BusSeats.Read(BusVisual));
            _curPos = _prevPos = Bus.transform.position; _curRot = _prevRot = Bus.transform.rotation;
            BusVisual.SetPositionAndRotation(_curPos, _curRot);
            FillView();
            PlaceCamera(true);
        }

        /// <summary>Start the route again with whatever input is in use.</summary>
        public void Restart() => SpawnBus(PlayerControls());

        KeyboardGamepadInput PlayerControls() => new KeyboardGamepadInput { Blocked = () => Menu != null && Menu.Open };

        /// <summary>Called by CrewLink when a network shift begins (link set) or ends (null).</summary>
        public void Attach(CrewLink link, PlayerId me)
        {
            if (Bus != null && StationOf(Me).HasValue) TakeStationFor(Me, null);
            Link = link; Me = me;
            if (link == null) return;
            _input.Adapter.LocalPlayer = me;
            Bus.GetComponent<DriverHudPresenter>().LocalPlayer = me;
            if (link.IsHost) { TakeStationFor(me, StationId.Driver); return; }
            Bus.enabled = false; _input.enabled = false;           // the host drives the simulation
        }

        void FindStops()
        {
            _stopDistances = new List<float>();
            float before = 0f;
            for (int c = 0; c < _route.ChunkCount; c++)
            {
                float length = _route.GetChunk(c).Value.LengthMeters;
                foreach (var t in _route.StopPositions(c)) _stopDistances.Add(before + t * length);
                before += length;
            }
            _stopDistances.Sort();
        }

        /// <summary>Metres driven along the route.</summary>
        public float BusDistance
        {
            get
            {
                if (Replica) return View.BusDistance;
                var b = Bus.Controller.Bus; float d = 0f;
                for (int c = 0; c < b.RouteChunk; c++) d += _route.GetChunk(c).Value.LengthMeters;
                return d + b.RouteT * _route.GetChunk(b.RouteChunk).Value.LengthMeters;
            }
        }

        void FixedUpdate()
        {
            if (Bus == null || Shift == null || Replica) return;
            var b = Bus.Controller.Bus;
            float speed = b.SpeedKph / 3.6f;
            Lurch = Mathf.Lerp(Lurch, (speed - _speed) / Time.fixedDeltaTime, 0.2f); _speed = speed;
            Shift.MechanicManned = MechanicStation.IsManned; Shift.EntertainerManned = EntertainerStation.IsManned;
            Shift.NavigatorManned = NavigatorStation.IsManned; Shift.RoofManned = RoofStation.IsManned; Shift.SupervisorManned = SupervisorStation.IsManned;
            Shift.Throttle01 = Bus.Controller.LastOutput.TargetSpeedMps / DriverLogic.MaxSpeedMps;
            Shift.Tick(Time.fixedDeltaTime, BusDistance, speed, b, DoorStation.IsManned, ConductorStation.IsManned);
            Bus.Hold = Parked || Shift.Door.State != DoorState.Closed;
            Bus.Controller.Power = Shift.Mechanic.PowerFactor;
        }

        /// <summary>Host and offline: describe the shift as it is now.</summary>
        void FillView()
        {
            View.Read(Shift, BusDistance);
            View.BusPosition = Bus.transform.position; View.BusRotation = Bus.transform.rotation;
            View.SpeedKph = Bus.Controller.Bus.SpeedKph; View.Lurch = Lurch; View.Parked = Parked; View.AtEnd = Bus.Controller.Bus.AtEnd;
            View.Operators[(int)StationId.Driver] = Cockpit.Operator.Value;
            foreach (var pair in _others) View.Operators[(int)pair.Key] = pair.Value.Operator.Value;
        }

        Pose WaitingSpot(int stop, int place)
        {
            var at = RouteScenery.Point(_route, _stopDistances[Mathf.Clamp(stop, 0, _stopDistances.Count - 1)] + 3f - place * 0.8f, 4.3f, 0.15f, out var facing);
            return new Pose(at, facing * Quaternion.Euler(0f, -90f, 0f));   // looking at the road
        }

        /// <summary>The end-of-route summary; empty before that.</summary>
        public string Summary() => ShiftHud.SummaryText;

        public void ToggleSeat() { if (Station.HasValue) TakeStation(null); else TakeStation(StationId.Driver); }

        /// <summary>Move this player to a station; null leaves it to Clunky Auto.</summary>
        public void TakeStation(StationId? wanted)
        {
            if (!Replica) { TakeStationFor(Me, wanted); return; }
            if (wanted.HasValue) Link.Send(CrewCommand.Take, wanted.Value); else Link.Send(CrewCommand.Release);
        }

        /// <summary>Host, at the start of a network shift: seat everybody as chosen in the lobby. With no choice the host drives.</summary>
        public void AssignStations(ulong[] picks)
        {
            TakeStationFor(Me, null);
            for (int i = 0; i < picks.Length; i++) if (picks[i] != 0) TakeStationFor(new PlayerId(picks[i]), (StationId)i);
            if (!StationOf(Me).HasValue && Cockpit.Operator.IsNone) TakeStationFor(Me, StationId.Driver);
            Parked = false;
        }

        /// <summary>Host rules for moving any player. A station somebody else mans is refused and nothing changes.</summary>
        public void TakeStationFor(PlayerId player, StationId? wanted)
        {
            var now = StationOf(player);
            if (now == wanted) return;
            if (wanted.HasValue && !(wanted == StationId.Driver ? Cockpit.CanInteract(player) : _others[wanted.Value].CanInteract(player))) return;
            if (now == StationId.Driver) { Parked = Bus.Controller.Bus.SpeedKph / 3.6f < DemoShift.DockSpeedMps; Cockpit.Leave(player); }
            else if (now.HasValue) _others[now.Value].SetOperator(PlayerId.None);

            if (wanted == StationId.Driver) { Parked = false; Cockpit.Interact(player); }
            else if (wanted.HasValue) _others[wanted.Value].Interact(player);
        }

        static StationId NextStation(StationId? now) => ShiftHud.Order[now.HasValue ? (System.Array.IndexOf(ShiftHud.Order, now.Value) + 1) % ShiftHud.Order.Length : 0];

        /// <summary>The action button of the manned station.</summary>
        public void StationAction() { if (Replica) Link.Send(CrewCommand.Action); else StationActionFor(Me); }

        /// <summary>The second button: only the supervisor has one (reject the complaint).</summary>
        public void StationSecondAction() { if (Replica) Link.Send(CrewCommand.SecondAction); else StationSecondActionFor(Me); }

        public void StationSecondActionFor(PlayerId player) { if (StationOf(player) == StationId.Supervisor) Shift.Rule(false); }

        public void StationActionFor(PlayerId player)
        {
            var station = StationOf(player);
            if (station == StationId.DoorOperator) Shift.DoorAction(Bus.Controller.Bus.SpeedKph / 3.6f);
            else if (station == StationId.Conductor) Shift.ConductorAction();
            else if (station == StationId.Mechanic) Shift.MechanicAction(Bus.Controller.Bus.SpeedKph / 3.6f);
            else if (station == StationId.Entertainer) Shift.EntertainerAction();
            else if (station == StationId.RoofOperator) Shift.StrapLuggage();
            else if (station == StationId.Supervisor) Shift.Rule(true);
        }

        string Help()
        {
            var lines = new List<string>();
            if (View.Operators[(int)StationId.Driver] != Me.Value && !View.Parked) lines.Add(_loc.T("game.autopilot"));
            lines.Add(_loc.T(Station.HasValue ? "game.help.leave" : "game.help.take"));
            lines.Add(_loc.T("game.help.stations"));
            lines.Add(_loc.T("net.help"));
            lines.Add(_loc.T("game.help.restart"));
            return string.Join("\n", lines);
        }

        void Update()
        {
            if (Bus == null) return;
            if (Menu == null || !Menu.Blocking)
            {
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton0)) ToggleSeat();
                for (int i = 0; i < ShiftHud.Order.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) TakeStation(ShiftHud.Order[i]);
                if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton3)) StationSecondAction();
                if (Input.GetKeyDown(KeyCode.JoystickButton5)) TakeStation(NextStation(Station));
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton2)) StationAction();
                if (Input.GetKeyDown(KeyCode.H)) ShiftHud.ToggleHelp();
                if (Input.GetKeyDown(KeyCode.R) && Link == null) Restart();
            }

            _hudTimer -= Time.unscaledDeltaTime;                 // text ten times a second: building strings every frame is waste
            if (_hudTimer > 0f) return;
            _hudTimer = 0.1f;
            _names.Clear();
            if (Net != null && Net.Session != null) foreach (var p in Net.Session.Players) _names[p.Id.Value] = p.Name;
            ShiftHud.Render(View, Me, Station, _names, DemoShift.Capacity, BusArt.Open, Help());
        }

        // The bus moves in FixedUpdate (or with network messages); the picture eases between poses so it stays smooth.
        void LateUpdate()
        {
            if (Bus == null) return;
            if (Replica)
            {
                float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
                bool far = (BusVisual.position - View.BusPosition).sqrMagnitude > 25f;
                BusVisual.SetPositionAndRotation(far ? View.BusPosition : Vector3.Lerp(BusVisual.position, View.BusPosition, k), far ? View.BusRotation : Quaternion.Slerp(BusVisual.rotation, View.BusRotation, k));
            }
            else
            {
                FillView();
                if (Bus.transform.position != _curPos || Bus.transform.rotation != _curRot) { _prevPos = _curPos; _prevRot = _curRot; _curPos = Bus.transform.position; _curRot = Bus.transform.rotation; }
                float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                BusVisual.SetPositionAndRotation(Vector3.Lerp(_prevPos, _curPos, a), Quaternion.Slerp(_prevRot, _curRot, a));
            }
            BusArt.SetDoors(View.Door == DoorState.Open || View.Door == DoorState.Opening, Time.deltaTime);
            Crowd.Tick(Time.deltaTime, View, BusVisual, _world.transform, WaitingSpot);
            PlaceCamera(false);
        }

        void PlaceCamera(bool snap)
        {
            var want = BusVisual.position + BusVisual.rotation * new Vector3(0f, 7f, -15f);
            var t = Camera.transform;
            t.position = snap || Settings.SteadyCamera ? want : Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            t.LookAt(BusVisual.position + BusVisual.rotation * new Vector3(0f, 0f, 3f));   // keeps the bus above the station panel
        }
    }
}
