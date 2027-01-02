using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Crew;
using TerribleTransit.Levels;
using TerribleTransit.Localization;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using TerribleTransit.UI.Runtime;
using TerribleTransit.WN;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The playable scene: one bus, one route, eight stations. Alone or as the host of a network shift this runs the simulation;
    /// as a client it only draws the ShiftView the host sends. The world is built at start from the serialized route chunks,
    /// string tables and art (assigned by TerribleTransit.Build.BuildScript.CreateDemoScene).
    /// </summary>
    public sealed partial class DemoGame : MonoBehaviour
    {
        public IRouteSource Route => _route;
        public IReadOnlyList<float> Stops => _stopDistances;
        public TextAsset[] RouteChunks; public TextAsset StringsEn, StringsCs;
        /// <summary>F06: the other language tables; each asset is named after its language.</summary>
        public TextAsset[] StringsMore;
        /// <summary>The other route folders of RouteIndex, offered after the lines of <see cref="RouteChunks"/>.</summary>
        public RouteSet[] ExtraRoutes;
        [System.Serializable] public sealed class RouteSet { public string Folder; public TextAsset[] Chunks; }
        public Material RoadMaterial, GroundMaterial;
        public GameObject BusPrefab; public GameObject[] CrewPrefabs, PassengerPrefabs, StreetModules, TownPrefabs; public GameObject BusStopPrefab; public TextAsset StreetLayout;
        public Material ToyboxSkyMaterial;
        public Material ToyboxRainMaterial, ToyboxSplashMaterial;
        public ScriptableObject ToyboxGradeProfile;     // a VolumeProfile (this assembly does not reference the render pipeline)
        /// <summary>Far enough for the outer mountain ring from either end of the city.</summary>
        public const float FarPlaneM = 6500f;
        public ToyboxWeather Weather { get; private set; }
        public ToyboxClouds Clouds { get; private set; }
        /// <summary>Minutes one in-game day takes while playing (assumed; 0 keeps the sun still).</summary>
        public float DayMinutes = 12f;
        public TextAsset BusLayoutData;                 // the shared geometry of the bus (DR-0004)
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
        /// <summary>0 = pure manual steering, 1 = full lane assist. Assumed default, not tuned by play.</summary>
        public const float LaneAssist = 0.8f;
        public DriverCockpit Cockpit { get; private set; }
        public DriverHudView Hud { get; private set; }
        public ShiftHud ShiftHud { get; private set; }
        public NetPlay Net { get; private set; }
        public MenuController Menu { get; private set; }
        /// <summary>The language this player reads. It comes from the settings when the game starts.</summary>
        public string UiLanguage { get => _loc.Language; set { _loc.Language = value; UiFonts.Use(value); } }
        /// <summary>The pre-shift depot (G08): where the crew chooses bus and route. Null until Start.</summary>
        public DepotController Depot { get; private set; }
        /// <summary>The depot is on screen: the shift world is hidden and stands still.</summary>
        public bool InDepot => Depot != null && Depot.Active;
        /// <summary>The lines of the depot, measured from the baked route chunks (see DepotCatalog).</summary>
        public IReadOnlyList<DepotRoute> Catalog { get; private set; }
        /// <summary>Every line a crew can choose: <see cref="Catalog"/> first (same indices), then one per extra route folder.
        /// The route index of the depot and of ShiftStartParams points into this list, which is the same on every screen.</summary>
        public IReadOnlyList<DepotRoute> Lines { get; private set; }
        /// <summary>F05 captions of sounds; shown when the setting is on.</summary>
        public CaptionHud Captions { get; private set; }
        /// <summary>Where the company is kept when <see cref="KeepProgress"/>; tests give it a folder of their own.</summary>
        public CompanyStorage Storage { get; set; }
        readonly List<List<ChunkData>> _roads = new List<List<ChunkData>>();
        int _road; GameObject _street; int _depotLeftFrame = -1; GameLoop? _captionedMusic;
        /// <summary>The generated city (null when the plain street is used).</summary>
        public CityWorld City => _city;
        public int ShiftBus { get; private set; }
        public int ShiftRoute { get; private set; }
        List<ChunkData> _baked; HandlingProfile _profile = HandlingProfiles.City;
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

        public GameAudio Audio { get; private set; }
        public CrewWorld CrewWorld { get; private set; }
        /// <summary>Host and offline: the walking crew. Null on a client.</summary>
        public CrewRoster Roster { get; private set; }
        public CrewFigures Figures { get; private set; }
        /// <summary>Replaces the walking keys; for tests.</summary>
        public System.Func<CrewInput> WalkControls { get; set; }
        /// <summary>Tests hold "look back" here; a player holds the key.</summary>
        public System.Func<bool> LookBackControl { get; set; }
        /// <summary>The seated driver is looking over the shoulder.</summary>
        public bool LookingBack { get; private set; }
        public DriverMirrors Mirrors { get; private set; }
        /// <summary>People on the pavements and cars in the other lane. A played game has them; automated runs stay as they were.</summary>
        public bool CityLifeOn { get => _cityLifeOn ?? !Unattended; set => _cityLifeOn = value; }
        bool? _cityLifeOn;
        public CityLife Life { get; private set; }

        void TickCityLife()
        {
            if (!CityLifeOn || _city == null) { if (Life != null) DestroyImmediate(Life.gameObject); Life = null; return; }
            if (!_city.gameObject.activeInHierarchy) return;
            if (Life == null)
            {
                Life = new GameObject("CityLife").AddComponent<CityLife>();
                Life.transform.SetParent(_city.transform, false);           // goes when the street goes
                Life.Init(PassengerPrefabs, TrafficShown ? null : TownPrefabs);   // traffic brings its own cars
            }
            Life.Tick(Time.deltaTime, _route, View.BusDistance);
        }
        public const float LookBackLean = 0.45f;
        /// <summary>Camera through your own eyes instead of the one following the bus.</summary>
        public bool FirstPerson { get; private set; }
        FirstPersonHands _hands; GearLeverView _lever;
        float _lookYaw, _lookPitch, _yawRate; Vector3 _lastForward = Vector3.forward;
        /// <summary>The bus body on its springs (visual only; the same accelerations that push the crew drive it).</summary>
        public BusSuspension Suspension { get; } = new BusSuspension();
        /// <summary>The things that happen on this shift's road (host and solo; a client is told the warnings and hits in the view).</summary>
        public ShiftEvents Events { get; private set; }
        /// <summary>Seed of the road events: different on each shift of the company, the same when the same shift is played again.</summary>
        public ulong ShiftSeed => ActiveContract != null ? AttemptSeed : ActiveLevel > 0 ? LevelSeed : 1UL + (ulong)Company.Shifts * 7919UL + (ulong)Company.Stage * 104729UL;
        /// <summary>Road events can be switched off (tests that need a quiet road).</summary>
        public bool RoadEvents = true;
        /// <summary>A hard fall of a standing rider is real physics on the visible skeleton (needs the bus shell; tests may switch it off).</summary>
        public bool RagdollPassengers = true;
        readonly ReplicaInterpolator _replicaPose = new ReplicaInterpolator();   // A04: the client's smoothed bus pose
        Quaternion _tilt = Quaternion.identity; Vector3 _seenForward = Vector3.forward, _seenPos; float _seenYawRate, _seenVLat, _seenALat;
        /// <summary>Sideways acceleration of the bus as the screen sees it, m/s2 (right turn positive).</summary>
        public float LateralAccel { get; private set; }
        readonly List<(PlayerId, StationId)> _arrived = new List<(PlayerId, StationId)>();

        /// <summary>What to tell this player about the station they asked for.</summary>
        public string Notice { get; private set; } = "";
        int _roofLost = -1, _seenWarn = -1, _seenHit = -1, _seenAvoid = -1;
        /// <summary>Suitcases in the aisle: G picks one up or puts it down, T throws it. Host and solo only (see LooseBags).</summary>
        public LooseBags Bags { get; private set; }
        int _landings;
        StationId? _heading; float _headingFor, _noticeFor;
        const float HeadingTimeout = 25f, NoticeSeconds = 3f;

        public const string CompanyKey = "tt.company";
        /// <summary>The company's progress (DR-0006). Booked by whoever runs the simulation: offline or the host.</summary>
        public Company Company { get; private set; } = new Company();
        /// <summary>Whether progress is read from and written to this PC; automated runs leave it alone.</summary>
        public bool KeepProgress { get; set; }
        /// <summary>Stars and money of the finished shift; 0 stars while it runs.</summary>
        public int ShiftStars { get; private set; }
        public int ShiftCash { get; private set; }
        bool _promoted;

        /// <summary>Station this player mans, or null.</summary>
        public StationId? Station => Replica ? FromView(Me) : StationOf(Me);

        public StationId? StationOf(PlayerId player)
        {
            if (player.IsNone) return null;
            if (Cockpit.Operator == player) return StationId.Driver;
            if (CrewPlanning && Planner.InCrew(player)) { var main = Planner.StationsOf(player)[0]; if (main != StationId.Driver && _others[main].Operator == player) return main; }
            foreach (var pair in _others) if (pair.Value.Operator == player) return pair.Key;
            return null;
        }

        StationId? FromView(PlayerId player)
        {
            for (int i = 0; i < View.Operators.Length; i++) if (View.Operators[i] == player.Value) return (StationId)i;
            return null;
        }

        RouteSource _route; CityWorld _city; LocalizationService _loc; DriverInputBehaviour _input; GameObject _world;
        List<float> _stopDistances; float _speed;
        Vector3 _prevPos, _curPos; Quaternion _prevRot, _curRot;
        readonly Dictionary<ulong, string> _names = new Dictionary<ulong, string>();

        float _hudTimer;

        public string Text(string key) => _loc.T(key);

        /// <summary>Command-line switches of the measuring and screenshot runs. -ttSmoke is not one: it drives the game a player gets.</summary>
        public static bool IsAutomatedArg(string a) => a.StartsWith("-tt") && a != SmokeRun.Switch;

        /// <summary>The command line the game obeys: a demo player drops the -tt hooks (K08).</summary>
        public static string[] Args
        {
            get
            {
                var all = System.Environment.GetCommandLineArgs();
                return TerribleTransit.Levels.DemoEdition.CommandLine(TerribleTransit.Levels.DemoPlan.Requested(all), all);
            }
        }

        /// <summary>A PlayMode test run from the editor's Test Runner window: not batch mode, yet nobody is playing.</summary>
        public static bool UnderTestRunner => Application.isEditor && UnityEngine.SceneManagement.SceneManager.sceneCount > 0
            && UnityEngine.SceneManagement.SceneManager.GetSceneAt(0).name.StartsWith("InitTestScene", System.StringComparison.Ordinal);

        /// <summary>Batch mode, a -tt argument or the Test Runner: no title menu, no depot, no sound, no grabbed cursor.</summary>
        public static bool Unattended => Application.isBatchMode || UnderTestRunner || Args.Any(IsAutomatedArg);

        void Start()
        {
            var specs = RouteChunks.Where(t => t != null).OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.text);
            var baked = RouteBaker.BakeSpecs(specs);
            if (!baked.IsOk) { Debug.LogError("Route failed to bake: " + baked.Detail); enabled = false; return; }
            _baked = baked.Value;
            _route = new RouteSource("downtown", _baked);
            Catalog = DepotCatalog.Routes(_baked.Select(c => c.Stops.Length).ToList());
            BuildLines();

            Settings = GameSettings.Load();
            FirstPerson = !Settings.ThirdPerson;          // first person is the default for every station; camera.mode 'third' or V gives the chase view
            DemoMode = TerribleTransit.Levels.DemoPlan.Requested(System.Environment.GetCommandLineArgs());      // K08, off by default
            // a measurement (-ttPerf) uses the default settings, so two PCs and two days measure the same thing; nothing is saved
            if (!DemoMode && PerfProbe.RequestedReport() != null) { Settings = new GameSettings(); FirstPerson = true; }
            PrepareShowcase();      // -ttShowcase
            var args = Args;
            var smoke = SmokeRun.RequestedFolder();
            KeepProgress = !Application.isBatchMode && !args.Any(a => IsAutomatedArg(a) && a != "-ttWeather")
                // a scene added on top of another one is a test run (also in the editor's test runner): no real save there
                && gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetSceneAt(0);
            // the same rule for the live systems: automated runs switch on what they test
            BreakdownsOn = DirectorEvents = ArchetypeCards = ShopOpen = RecoveryOn = KeepProgress;
            DecisionsOn = KeepProgress;                   // the shift asks the crew what to do
            FreeRoam = KeepProgress;                      // a played game drives anywhere; automated runs ask for it
            DriverlessStops = KeepProgress;               // a bus nobody drives waits at the next stop
            RiderSegmentsOn = KeepProgress;               // free driving's crowd is made of rider segments
            CrewPlanning = StationHuds = TutorialOn = ProfilePages = KeepProgress;
            VfxPhases = args.Contains(VfxPhasesArg);
            MusicCandidates = Settings.MusicCandidates; SoundCandidates = Settings.SoundCandidates;      // A07: the crew planner, the station HUDs, the tutorial and the profile pages are part of a played game, not of the automated runs
            _levelsOn = KeepProgress;                     // levels are how a player plays; automated runs ask for them
            AllLevelsOpen = DirectStart = KeepProgress;
            TidyHud = KeepProgress;
            // the smoke run keeps its company beside its pictures: the player's own save is never touched
            if (KeepProgress) { Storage = smoke != null ? SmokeRun.Storage(smoke) : DemoMode ? CompanyStorage.ForDemo() : CompanyStorage.ForPlayer(); LoadCompany(); if (smoke == null && !DemoMode) StartCloud(); }
            _loc = new LocalizationService("en") { Expand = KeyText.Expand };      // key help names the keys bound now
            _loc.Add(StringTable.Parse("en", StringsEn.text).Value); _loc.Add(StringTable.Parse("cs", StringsCs.text).Value);
            if (StringsMore != null)
                foreach (var asset in StringsMore)
                {
                    if (asset == null) continue;
                    var table = StringTable.Parse(asset.name, asset.text);
                    if (table.IsOk) _loc.Add(table.Value); else Debug.LogError("String table " + asset.name + ": " + table.Detail);
                }
            _loc.Language = Settings.EffectiveLanguage;
            UiFonts.Use(Settings.EffectiveLanguage);

            if (KeepProgress && !_garageUnreadable) { ShiftBus = CompanyBus(); _profile = DepotCatalog.AllBuses[ShiftBus].Handling; }
            UseBusBody();
            FindStops();
            // the painted words of the city follow the language: English, except for a player who chose Czech
            if (KeepProgress) TerribleTransit.CityGen.CityText.English = Settings.EffectiveLanguage != "cs";
            // numbers are written as the English text around them expects, whatever the system's region is
            if (KeepProgress) System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            BuildStreet(_route, _stopDistances);

            var cam = new GameObject("ChaseCamera", typeof(Camera), typeof(AudioListener)); Camera = cam.GetComponent<Camera>(); Camera.farClipPlane = FarPlaneM;
            cam.GetComponent<Camera>().allowMSAA = true;
            cam.GetComponent<Camera>().useOcclusionCulling = true;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
            // one weather system: light, sky, haze, rain, wetness and grading (-ttWeather NAME, F5-F10)
            Weather = ToyboxWeather.CreateRuntime(transform, sun, Camera, ToyboxSkyMaterial, ToyboxRainMaterial, ToyboxSplashMaterial, ToyboxGradeProfile, ToyboxWeather.Requested());
            Clouds = ToyboxClouds.Create(transform, Weather, Camera != null ? Camera.transform : null);
            // a played shift has a moving sun: one day in DayMinutes (not for tests, screenshots or any -tt run, which keep their chosen look)
            if (!Application.isBatchMode && !UnderTestRunner && !args.Any(x => x.StartsWith("-tt")) && DayMinutes > 0f) Weather.StartDay(DayMinutes * 60f, 0.36f);

            Hud = DriverHudView.Create(_loc);
            Hud.Compact = true;      // the shift panels show the next stop
            ShiftHud = ShiftHud.Create(_loc); ShiftHud.BackDriverHud(Hud); ShiftHud.ShowHelp(!TidyHud); ShiftHud.DeclutterDriver = TidyHud; LayHud();
            Audio = GameAudio.Create(transform); Audio.Apply(Settings);
            Captions = CaptionHud.Create(key => _loc.T(key), DriverHudView.Reference); Captions.transform.SetParent(transform, false);
            Captions.Captions.Enabled = Settings.Captions;
            Audio.Sounded += sound => Captions.Captions.OnSound(sound.ToString(), Time.unscaledTimeAsDouble);
            SpawnBus(input: PlayerControls());
            Net = gameObject.AddComponent<NetPlay>(); Net.Game = this;
            WatchNet();
            Depot = gameObject.AddComponent<DepotController>(); Depot.Init(this, _loc);
            Menu = gameObject.AddComponent<MenuController>(); Menu.Init(this, _loc);
            if (_city != null) _city.Target = Camera;
            if (!DemoMode) AttachAutomationRigs();
            // the smoke run drives what a player gets, so a demo has it too: the nightly demo build is judged by it
            if (smoke != null) { var run = gameObject.AddComponent<SmokeRun>(); run.Game = this; run.Folder = smoke; }
        }

        // the screenshot and measurement runs asked for on the command line; a demo has none (K08)
        void AttachAutomationRigs()
        {
            var shots = CityShots.RequestedFolder();
            if (shots != null && _city != null) { var rig = gameObject.AddComponent<CityShots>(); rig.Game = this; rig.World = _city; rig.Folder = shots; }
            var depotShots = DepotShots.RequestedFolder();
            if (depotShots != null) { var rig = gameObject.AddComponent<DepotShots>(); rig.Game = this; rig.Folder = depotShots; }
            var falls = RagdollDemo.RequestedFolder();
            if (falls != null) { var rig = gameObject.AddComponent<RagdollDemo>(); rig.Game = this; rig.Folder = falls; }
            var report = PerfProbe.RequestedReport();
            if (report != null) { var probe = gameObject.AddComponent<PerfProbe>(); probe.Game = this; probe.ReportPath = report; }
            AttachShowcase();
        }

        /// <summary>(Re)creates the bus at the route start with this player at the wheel. Tests pass their own input service.</summary>
        public void SpawnBus(IInputService input)
        {
            if (!_legChange) AbandonLevel();             // throwing a running level away is a failed attempt
            _boarding = false;
            _wjMirror?.Abandon(); _wjMirror = null; _wjHeard = -1;      // another shift or game: the old host's job is not this one's
            FuelBeforeRespawn();
            ConditionBeforeRespawn();
            BodyBeforeRespawn();
            if (_world != null) DestroyImmediate(_world);
            PrepareLevel();
            UseBusBody();
            _restartAsk = -100f;
            _world = new GameObject("BusWorld");
            LocalInput = input;

            var sim = new GameObject("BusSim"); sim.transform.SetParent(_world.transform);
            Bus = sim.AddComponent<BusDriveBehaviour>(); Bus.Init(_route, _profile); Bus.SpeedLimitMps = SpeedLimitMps;
            Bus.Controller.Bus.AssistLevel = LaneAssist;   // keyboard players cannot hold a curved road with the wheel alone; the player's own steering input overrides it
            var registry = new StationRegistry(); _registry = registry; ResetPlanner(); ClearTells(); Parked = false; ResetUnmanned(); _netStowed = 0; _netWallet = ""; _netVips = 0; _netCounted = false; _judgedCases = null;
            Cockpit = DriverCockpit.Create(sim.transform, registry, Bus, new Vector3(-0.7f, 0f, 4.5f * LengthScale));
            DoorStation = sim.AddComponent<DoorOperatorStation>(); DoorStation.Init(registry);
            ConductorStation = sim.AddComponent<ConductorStation>(); ConductorStation.Init(registry);
            MechanicStation = sim.AddComponent<MechanicStation>(); MechanicStation.Init(registry);
            EntertainerStation = sim.AddComponent<EntertainerStation>(); EntertainerStation.Init(registry);
            NavigatorStation = sim.AddComponent<NavigatorStation>(); NavigatorStation.Init(registry);
            RoofStation = sim.AddComponent<RoofOperatorStation>(); RoofStation.Init(registry);
            SupervisorStation = sim.AddComponent<SupervisorStation>(); SupervisorStation.Init(registry);
            _others.Clear();
            foreach (var st in new StationBase[] { DoorStation, ConductorStation, MechanicStation, EntertainerStation, NavigatorStation, RoofStation, SupervisorStation }) _others[st.Id] = st;
            bool wasNight = Shift?.Night != null;
            Shift = NewShift(); if (wasNight || Shift.Night != null) Menu?.Reshape();      // the pause menu of a night shift has an End shift row
            Shift.VipBoarded += OnVipBoarded; Shift.VipArrived += OnVipArrived; Lurch = 0f; _speed = 0f; View = new ShiftView { AwaitingHost = Replica };
            Events = new ShiftEvents(ShiftSeed, _stopDistances, Run != null ? Run.Rules.Spec.HazardIntensity : TransitHazard(-1f)); Events.Warned += OnEventWarned; Events.Happened += OnEventHappened;
            NewShiftSystems();
            NewRoam();
            _input = sim.AddComponent<DriverInputBehaviour>(); _input.Init(input, Me, Cockpit.Station, Bus);
            var presenter = sim.AddComponent<DriverHudPresenter>(); presenter.View = Hud; presenter.Bus = Bus; presenter.Station = Cockpit.Station; presenter.LocalPlayer = Me;
            // C10: a network client has no simulated bus and no operator of its own, so its driver HUD reads the host's view
            presenter.UseReplicated = () => Replica;
            presenter.Doors = () => View.Door; presenter.DoorKey = DoorKeyName; presenter.ReplicatedGear = () => View.GearBox;
            presenter.ReplicatedSpeedKph = () => Station == StationId.Driver ? PredictedSpeedKph ?? View.SpeedKph : (float?)null;
            Cockpit.Interact(Me);
            Roster = new CrewRoster(CrewWorld); Roster.Place(Me, StationId.Driver);
            Bags = new LooseBags(CrewWorld); if (!Replica) SpawnBags(); _landings = 0; _bagSeen = false;
            ShiftStars = 0; ShiftCash = 0; _promoted = false; _partServed = _partKept = _partCare = _partQuality = 0; _heading = null; _noticeFor = 0f; Notice = ""; _roofLost = -1; _seenKnocks = -1; _knockFor = 0f; _seenWarn = _seenHit = _seenAvoid = -1;
            _lastForward = sim.transform.forward; _yawRate = 0f;
            _replicaPose.Reset();                                                    // a restart, new shift or rejoin starts a fresh pose buffer
            Suspension.Reset(); _tilt = Quaternion.identity; _seenForward = sim.transform.forward; _seenYawRate = 0f; _seenVLat = 0f; _seenALat = 0f; _seenPos = Bus.transform.position; LateralAccel = 0f;

            BusArt = new DemoBusArt(BodyPrefab, _world.transform);
            if (OwnBody != null) { BusArt.WheelbaseM = _profile.WheelbaseM; BusArt.RadiusM = OwnWheelRadius; }     // its own axles and tyres
            // the cabin stays dry in the rain: a unit box from just above the ground to under the roof
            var dry = new GameObject("DryCabin").transform; dry.SetParent(BusVisual, false);
            dry.localPosition = new Vector3(0f, 1.475f + FloorLift * 0.5f, 0f); dry.localScale = new Vector3(CrewWorld.Layout.halfWidth * 2f + 0.09f, 2.75f + FloorLift, CrewWorld.Layout.halfLength * 2f);
            if (Weather != null) Weather.Shelters = new[] { dry };
            Figures = new CrewFigures(PassengerPrefabs[0], CrewWorld, RoadMaterial, CrewPrefabs);
            Crowd = new PassengerCrowd(PassengerPrefabs, BusSeats.Read(BusVisual), BusPrioritySeats);
            if (Shift != null) Crowd.Bodies = Shift.Bodies;      // B04: tumbling figures count against the same 60 dynamic roots
            if (RagdollPassengers) { Crowd.Physics = new RagdollWorld(CrewWorld.Layout, _world.transform); Crowd.Physics.Snap(Bus.transform.position, Bus.transform.rotation); }
            _hands = new FirstPersonHands(BusArt, RoadMaterial);
            _hands.ShowBlocks(CrewPrefabs == null || CrewPrefabs.Length == 0);
            _lever = new GearLeverView(BusArt, RoadMaterial);
            _lookYaw = 0f; _lookPitch = FirstPersonPitch; ApplyLens();
            _curPos = _prevPos = Bus.transform.position; _curRot = _prevRot = Bus.transform.rotation;
            ResetRiderMotion();
            BusVisual.SetPositionAndRotation(_curPos, _curRot);
            FillView();
            PlaceCamera(true);
            if (_city != null) { _city.Target = Camera; _city.Refresh(Camera.transform.position, true); }
            if (InDepot) _world.SetActive(false);        // the shift waits behind the depot
            ApplyLevelWeather();
            if (Replica) DrawOnly();                     // a client's own new leg: it still only draws
            if (!_legChange) ApplyResume();
            FuelAfterSpawn();
            ConditionAfterSpawn();
            BodyAfterSpawn();
        }

        /// <summary>The depot opens: the bus world is put away and the shift HUD is hidden until the shift starts.</summary>
        public void EnterDepotView()
        {
            if (_world != null) _world.SetActive(false);
            if (ShiftHud != null) ShiftHud.Canvas.enabled = false;
            if (Hud != null) Hud.Canvas.enabled = false;
        }

        /// <summary>The depot closed: the shift world is shown again (a new shift replaces it at once).</summary>
        public void LeaveDepotView()
        {
            _depotLeftFrame = Time.frameCount;      // the key that closed the depot is not a game key
            if (_world == null) return;
            _world.SetActive(true); ApplyLens(); PlaceCamera(true);
        }

        /// <summary>Use this bus and this line for the next shift (indices into DepotCatalog). The route is the city's road line cut to the line's chunks and stops.</summary>
        public void ApplySelection(int bus, int route)
        {
            if (Lines == null) return;
            ShiftBus = Mathf.Clamp(bus, 0, DepotCatalog.AllBuses.Count - 1); ShiftRoute = Mathf.Clamp(route, 0, Lines.Count - 1);
            if (!BusAllowed(ShiftBus)) ShiftBus = DepotCatalog.BusIndexOf(TerribleTransit.Meta.Garage.StarterBus);      // K08: a demo save or depot choice cannot bring another bus
            if (IsScenarioLine(ShiftRoute) && !DemoAllows(TerribleTransit.Levels.DemoFeature.RouteSelect)) ShiftRoute = 0;
            DropScenario();
            var line = Lines[ShiftRoute]; var road = _roads[line.Road]; var chunks = new List<ChunkData>(); int passed = 0;
            if (line.Road != _road)
            {
                // another road: the street is built along all of it (the lines of one road share one street)
                _road = line.Road;
                _route = new RouteSource("road-" + line.Id, road); FindStops();
                BuildStreet(_route, _stopDistances);
            }
            if (line.Scenario != null)
            {
                if (UseScenario(ShiftRoute)) return;
                ShiftRoute = 0; line = Lines[0];          // no route fits this bus: the downtown line instead
            }
            for (int c = line.FirstChunk; c < line.FirstChunk + line.ChunkCount && c < road.Count; c++)
            {
                var from = road[c];
                chunks.Add(new ChunkData { Id = from.Id, Stage = from.Stage, Points = from.Points, Stops = line.Serve(from.Stops, ref passed) });
            }
            _route = new RouteSource("downtown-" + line.Id, chunks);
            FindStops();
            _profile = DepotCatalog.AllBuses[ShiftBus].Handling;
        }

        /// <summary>Choose bus and line outside the depot: the bus is put at the start of the line at once.</summary>
        public void Select(int bus, int route) { if (!PrepareRoute(bus, route)) return; AbandonLevel(); ApplySelection(bus, route); Restart(); }

        void BuildLines()
        {
            _roads.Clear(); _roads.Add(_baked); _road = 0;
            var lines = new List<DepotRoute>(Catalog);
            if (ExtraRoutes != null)
                foreach (var set in ExtraRoutes)
                {
                    if (set == null || set.Chunks == null || set.Chunks.Length == 0) continue;
                    var road = RouteBaker.BakeSpecs(set.Chunks.Where(t => t != null).OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.text));
                    if (!road.IsOk) { Debug.LogError("Route " + set.Folder + " failed to bake: " + road.Detail); continue; }
                    var line = DepotCatalog.Extra(set.Folder, _roads.Count, road.Value.Select(c => c.Stops.Length).ToList(), road.Value.Sum(c => c.Length));
                    if (line == null) { Debug.LogError("Route " + set.Folder + " has no name in the depot"); continue; }
                    _roads.Add(road.Value); lines.Add(line);
                }
            AddScenarioLines(lines);
            Lines = lines;
        }

        void BuildStreet(IRouteSource route, IReadOnlyList<float> stops)
        {
            var scene = gameObject.scene;
            if (_street != null) { scene = _street.scene; DestroyImmediate(_street); _city = null; }
            if (TownPrefabs != null && TownPrefabs.Length > 0)
            {
                _city = CityWorld.Build(route, stops, TownPrefabs, BusStopPrefab);
                _city.Target = Camera;
                _street = _city.gameObject;
            }
            else
                _street = RouteScenery.Build(route, stops, StreetLayout.text, StreetModules, RoadMaterial, GroundMaterial);
            KeepBaseCity();
            // a rebuilt street goes where the old one was, not into whatever scene happens to be active
            if (_street.scene != scene && scene.isLoaded && scene != gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_street, scene);
        }

        /// <summary>Read the company from <see cref="Storage"/> (once at start when progress is kept).</summary>
        public void LoadCompany() { if (Storage != null) { Company = Storage.Load(); LoadWallet(); } }

        /// <summary>
        /// Write the company to <see cref="Storage"/>; false when nothing was written. A save that falls into a physics step
        /// is only handed over there: a worker writes it, so the step never waits for the disk.
        /// </summary>
        public bool SaveCompany()
        {
            if (!KeepProgress || Storage == null) return false;
            if (Time.inFixedTimeStep)
            {
                if (!Storage.SaveInBackground(Company, WalletFields())) return false;
                _cloudSyncDue = true;
                return true;
            }
            if (!Storage.Save(Company, WalletFields())) return false;
            SyncCloud();
            return true;
        }

        /// <summary>The start parameters the host sent (or the host itself used): the same bus and line on every screen.</summary>
        public void ApplyShiftParams(ShiftStartParams p)
        {
            _netLevel = p.Stage >= 1 && p.Stage <= LevelTable.Count ? p.Stage : 0; _netLeg = 0;      // the level travels in the stage field
            _netNight = p.Stage == NightStage;
            if (IsScenarioLine(p.RouteIndex)) RouteSeed = p.ShiftSeed;
            ApplySelection(DepotCatalog.BusIndexOfWire(p.Bus), p.RouteIndex);
        }

        // the bus world is a root object in whatever scene was active when it was made, so it does not go with the game by itself
        void OnDestroy() { Storage?.Flush(); if (_world != null) Destroy(_world); }

        /// <summary>Start the route again with whatever input is in use.</summary>
        public void Restart() => SpawnBus(PlayerControls());

        public const float RestartConfirmSeconds = 3f, PadLookDegPerSec = 110f;
        float _restartAsk = -100f;
        /// <summary>The R key throws the whole shift away, so the first press only asks; a second press within a few seconds does it.</summary>
        public bool ConfirmRestart(float now)
        {
            if (now - _restartAsk <= RestartConfirmSeconds) { _restartAsk = -100f; return true; }
            _restartAsk = now; Notice = _loc.T("hud.restart_confirm"); _noticeFor = NoticeSeconds; return false;
        }

        KeyboardGamepadInput PlayerControls() => new KeyboardGamepadInput { Blocked = () => Menu != null && Menu.Open || JobsOwnKeys, BumpersShift = () => BumpersShiftGears };

        /// <summary>F07: the pad bumpers shift gears (and are not "climb" / "next station") while seated as driver with the manual gearbox.</summary>
        bool BumpersShiftGears => PadGearShift.Claims(Station == StationId.Driver, ManualGearboxActive);

        /// <summary>Called by CrewLink when a network shift begins (link set) or ends (null).</summary>
        public void Attach(CrewLink link, PlayerId me)
        {
            if (Bus != null && StationOf(Me).HasValue) TakeStationFor(Me, null);
            if (Me != me) Roster?.Remove(Me);
            Link = link; Me = me; _own.Forget();
            if (link != null && !link.IsHost) StopDirector();      // a client only draws what the host says
            if (link == null) return;
            _input.Adapter.LocalPlayer = me;
            Bus.GetComponent<DriverHudPresenter>().LocalPlayer = me;
            if (link.IsHost) { TakeStationFor(me, StationId.Driver); return; }
            View.AwaitingHost = true;          // nothing of this shift has been heard yet
            DrawOnly();
        }

        // the host drives the simulation
        void DrawOnly()
        {
            _input.Adapter.LocalPlayer = Me; Bus.GetComponent<DriverHudPresenter>().LocalPlayer = Me;
            Bus.enabled = false; _input.enabled = false;
            Roster = null; View.Crew.Clear();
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
                if (Roaming) return _progress;
                var b = Bus.Controller.Bus; float d = 0f;
                for (int c = 0; c < b.RouteChunk; c++) d += _route.GetChunk(c).Value.LengthMeters;
                return d + b.RouteT * _route.GetChunk(b.RouteChunk).Value.LengthMeters;
            }
        }

        void FixedUpdate()
        {
            if (InDepot) return;
            StepRiderPhysics(Time.fixedDeltaTime);
            if (Replica) { StepPrediction(Time.fixedDeltaTime); return; }          // A04: a client driver drives ahead of the host
            if (Bus == null || Shift == null || _advanceLeg) return;
            var b = Bus.Controller.Bus;
            float speed = b.SpeedKph / 3.6f;
            TrackLurch(b.SignedSpeedMps, Time.fixedDeltaTime); _speed = speed;
            if (LevelOver)
            {
                // judged: the bus stops and the shift stands still (a test may have judged it itself)
                if (ShiftStars == 0) FinishLevel();
                SettleCareer();
                Bus.Hold = true; StepCrew(Time.fixedDeltaTime, speed); return;
            }
            Shift.MechanicManned = MechanicStation.IsManned; Shift.EntertainerManned = EntertainerStation.IsManned;
            Shift.NavigatorManned = NavigatorStation.IsManned; Shift.RoofManned = RoofStation.IsManned; Shift.SupervisorManned = SupervisorStation.IsManned;
            Shift.Throttle01 = Bus.Controller.LastOutput.TargetSpeedMps / DriverLogic.MaxSpeedMps;
            TickRoam();
            foreach (StationId id in ShiftHud.Order) Shift.SetCrew(id, OperatorOf(id));     // C17: who mans what, for crew fatigue and the rest call
            Shift.RefusingPassengers = KeepProgress; int refusals = Shift.RefusalJams;
            Shift.AutoDoors = !DriverlessStops;            // a played game's doors move when somebody presses (DR-0022)
            Shift.AutoRepairsDamage = !BreakdownsOn;       // and what is broken stays broken until somebody mends it
            Shift.DoorwayOccupied ??= DoorwayBusy;
            Shift.Tick(Time.fixedDeltaTime, BusDistance, speed, b, DoorStation.IsManned, ConductorStation.IsManned);
            if (Shift.RefusalJams > refusals) Announce("hud.door_blocked");
            bool outside = Roster != null && Roster.AnyOutside;
            if (_boarding && !outside && Shift.Door.State == DoorState.Closed) _boarding = false;
            TickFuel(Time.fixedDeltaTime, speed);
            TickCondition();
            Bus.Hold = Parked || Shift.Door.State != DoorState.Closed || outside || NozzleOut || JobsHoldBus;
            // shut doors and somebody on the pavement: say why the bus will not move, for as long as it lasts
            if (outside && Shift.Door.State == DoorState.Closed && _noticeFor <= 0f) Announce("hud.crew_outside");
            TickUnmanned(speed);
            TickPlanner();
            TrackStations(Time.fixedDeltaTime);
            TickShiftSystems(Time.fixedDeltaTime, speed, b);
            StepIncidents(Time.fixedDeltaTime);
            StepCrew(Time.fixedDeltaTime, speed);
            if (Run != null) StepLevel(Time.fixedDeltaTime);
            else if (Shift.Finished && ShiftStars == 0) BookShift();
            TickTransit(Time.fixedDeltaTime, speed);
            SettleCareer();                         // after the line's service report, which the contract is judged on
            TickRecovery(Time.fixedDeltaTime);      // E09: host and offline only (a client returned above)
        }

        /// <summary>What the finished route is judged on. Whoever is still aboard did not get where they were going.</summary>
        public ShiftStats Stats() => Shift.Night != null ? NightRules.Stats(Shift) : new ShiftStats
        {
            Stops = Shift.StopCount, Missed = Shift.Missed, Delivered = Shift.Delivered, LeftAngry = Shift.LeftAngry + Shift.Aboard,
            Mistakes = Shift.DisputesLost + Shift.Roof.Lost + Shift.Supervisor.Overruled + Shift.RestoredMistakes + Shift.IncidentsIgnored
        };

        int _partServed, _partKept, _partCare, _partQuality;

        void BookShift()
        {
            var stats = Stats();
            _judgedCases = StowedCases;
            Progression.Parts(stats, out _partServed, out _partKept, out _partCare, out _partQuality);
            // a night shift on which nobody was carried pays nothing and leaves no record
            if (Shift.Night != null && Shift.Calls == 0) { ShiftStars = 1; ShiftCash = 0; return; }
            int pay = Progression.Cash(Company.Stage, stats);
            if (Shift.Night != null) pay = NightRules.Pay(pay, Shift.Calls, Shift.StopCount);
            ShiftStars = Progression.Stars(stats); ShiftCash = pay + StowTip + VipTip;
            // a short night shift pays its fares, but stars, reputation, company progress and achievements need a route's worth of calls
            bool counts = Shift.Night == null || NightRules.CountsAsShift(Shift.Calls, Shift.StopCount);
            if (counts) _promoted = Company.Record(ShiftStars, ShiftCash);
            BookEconomy(counts);
            CareerRunEnded(counts, stats, TerribleTransit.Economy.LedgerKind.Fare, counts);
            if (VipTip > 0) ShiftHud.Extra = ShiftHud.Extra.Length > 0 ? VipLine(Vips) + "\n" + ShiftHud.Extra : VipLine(Vips);
            if (StowTip > 0) ShiftHud.Extra = ShiftHud.Extra.Length > 0 ? StowLine() + "\n" + ShiftHud.Extra : StowLine();
            TellStowed();
            if (counts) ReportAchievementFacts(stats, false);
            SaveCompany();
            IssueReceipt(ReceiptKind.Shift, counts, stats);
        }

        /// <summary>Which doors the crew can walk through right now.</summary>
        public CrewDoors Doors
        {
            get
            {
                bool stopped = Bus.Controller.Bus.SpeedKph / 3.6f < DemoShift.DockSpeedMps, open = Shift.Door.State == DoorState.Open;
                return stopped ? CrewDoors.Stopped(open, open) : CrewDoors.Moving;
            }
        }

        void StepCrew(float dt, float speed)
        {
            // the bus pushes people: forward from speeding up and braking, sideways from turning
            var forward = Bus.transform.forward;
            float turn = Vector3.SignedAngle(_lastForward, forward, Vector3.up) * Mathf.Deg2Rad / dt;
            _lastForward = forward; _yawRate = Mathf.Lerp(_yawRate, turn, 0.2f);

            if (Roster.Has(Me)) Roster.Wish(Me, LocalWalk());
            _arrived.Clear();
            if (!Replica) Bags.Step(dt, _signedSpeed * _yawRate, Lurch, Doors, id => Roster.TryGet(new PlayerId(id), out var c) ? (true, c.X, c.Z) : (false, 0f, 0f));
            if (!Replica) StrikeRidersWithBags();
            if (Crowd != null) Crowd.InTheWay(Roster.Riders);
            Roster.Step(dt, _signedSpeed * _yawRate, Lurch, Doors, StationOf, _arrived);
            foreach (var (player, station) in _arrived) if (!Claim(player, station) && OperatorOf(station) != player) Deny(player, station);      // seated by the plan or the lobby meanwhile
            // whoever has walked out of reach of their station has left it
            foreach (StationId id in ShiftHud.Order)
            {
                var player = OperatorOf(id);
                if (id == StationId.Driver || player.IsNone || !Roster.TryGet(player, out var s) || IsSecondaryHat(player, id)) continue;
                if (id == StationId.RoofOperator && s.Level == CrewLevel.Roof) continue;      // the straps are up there (DR-0004)
                if (!s.Braced && !CrewWorld.CanUseStation(s, id)) Claim(player, null);
            }
        }

        PlayerId OperatorOf(StationId id) => id == StationId.Driver ? Cockpit.Operator : _others[id].Operator;

        /// <summary>Where this player's walking comes from. At the wheel the same keys drive instead.</summary>
        public CrewInput LocalWalk()
        {
            var input = default(CrewInput);
            if (Menu != null && Menu.Open || PingModel != null && PingModel.IsOpen || JobsOwnKeys) return input;
            if (WalkControls != null) input = WalkControls();
            else
            {
                var walk = PlayerAxes.Walk(KeyBindings.Active);
                var move = new Vector3(walk.x, 0f, walk.y);
                if (FirstPerson) move = Quaternion.Euler(0f, _lookYaw, 0f) * move;   // forward is where you look
                input = new CrewInput { MoveX = move.x, MoveZ = move.z, Climb = PadGearShift.Held(KeyBindings.Active, KeyBindings.Climb, BumpersShiftGears),
                    Sprint = KeyBindings.Active.Held(KeyBindings.Sprint) };
            }
            if (Station == StationId.Driver) { input.MoveX = 0f; input.MoveZ = 0f; }
            return input;
        }

        OwnWalk _own;
        readonly List<(float x, float z)> _inMyWay = new List<(float x, float z)>();

        /// <summary>Called by CrewLink on a client when the host's crew positions have just been read into the view.</summary>
        public void HostCrewArrived() { if (View.TryCrew(Me.Value, out var mine)) _own.Heard(mine); }

        CrewDoors SeenDoors
        {
            get
            {
                bool stopped = View.SpeedKph / 3.6f < DemoShift.DockSpeedMps, open = View.Door == DoorState.Open;
                return stopped ? CrewDoors.Stopped(open, open) : CrewDoors.Moving;
            }
        }

        public void AddCrew(PlayerId player)
        {
            if (Roster == null) return;
            Roster.Add(player);
            if (!_planOrder.Contains(player)) _planOrder.Add(player);
            Replan();
        }

        public void RemoveCrew(PlayerId player)
        {
            Roster?.Remove(player);
            _planOrder.Remove(player); _planOptOut.Remove(player.Value); _manualDrivers.Remove(player.Value);
            Replan();
        }
        public void WalkWishFor(PlayerId player, CrewInput input)
        {
            if (Roster == null) return;
            if (StationOf(player) == StationId.Driver) { input.MoveX = 0f; input.MoveZ = 0f; }
            Roster.Wish(player, input);
        }

        /// <summary>Host and offline: describe the shift as it is now.</summary>
        // who is down on this screen goes into the view the crew receive
        void MarkFallen()
        {
            if (Crowd == null) return;
            for (int i = 0; i < View.Passengers.Count; i++)
            {
                var p = View.Passengers[i];
                if (Crowd.Of(p.Id) is PassengerCrowd.Rider r && r.Down) { p.Down = true; View.Passengers[i] = p; }
            }
        }

        void FillView()
        {
            View.Read(Shift, BusDistance);
            FillRoamView();
            MarkFallen();
            if (LevelOver) View.Finished = true;          // a failed level ends short of the terminus; clients are told it is over
            View.BusPosition = Bus.transform.position; View.BusRotation = Bus.transform.rotation;
            View.GearBox = (byte)(GearShown - GearAuto);
            View.SpeedKph = Bus.Controller.Bus.SpeedKph; View.Lurch = Lurch; View.Parked = Parked; View.AtEnd = Bus.Controller.Bus.AtEnd;
            View.Operators[(int)StationId.Driver] = Cockpit.Operator.Value;
            foreach (var pair in _others) View.Operators[(int)pair.Key] = pair.Value.Operator.Value;
            Roster.Read(View.Crew);
            View.Stars = ShiftStars; View.CashEarned = ShiftCash; View.Promoted = _promoted;
            View.PartServed = _partServed; View.PartKept = _partKept; View.PartCare = _partCare; View.PartQuality = _partQuality;
            View.CompanyStage = Company.Stage; View.CompanyShifts = Company.Shifts; View.CompanyCash = Company.Cash; View.GoodShifts = Company.GoodShifts;
        }

        Pose WaitingSpot(int stop, int place)
        {
            if (OnScenario) return ScenarioWaitingSpot(stop, place);
            var at = RouteScenery.Point(_route, _stopDistances[Mathf.Clamp(stop, 0, _stopDistances.Count - 1)] + 3f - place * 0.8f, 4.3f, 0.15f, out var facing);
            if (Ground != null) at.y = Ground.Height(at.x, at.z);
            return new Pose(at, facing * Quaternion.Euler(0f, -90f, 0f));   // looking at the road
        }

        /// <summary>The end-of-route summary; empty before that.</summary>
        public string Summary() => ShiftHud.SummaryText;

        public void ToggleSeat()
        {
            if (Station.HasValue) { TakeStation(null); return; }
            if (UseServicePoint()) return;       // a pump, the filler and the like come before a seat
            // only the station you are standing at: E never carries you across the bus
            if (View.TryCrew(Me.Value, out var c))
                foreach (var id in ShiftHud.Order)
                    if (CrewWorld.CanUseStation(new CrewState { Active = true, Level = c.Level, X = c.X, Z = c.Z }, id) && View.Operators[(int)id] == 0) { GoToStation(id); return; }
            Notice = _loc.T("hud.no_seat_here"); _noticeFor = NoticeSeconds;
        }

        /// <summary>Walk to a station and man it on arrival (the number keys).</summary>
        public void GoToStation(StationId wanted)
        {
            if (Station == wanted) { AgreeToSwap(wanted); return; }
            ulong holder = View.Operators[(int)wanted];
            if (holder != 0 && holder != Me.Value) { _heading = null; if (!AskForSeat(wanted)) Say("hud.taken", wanted); return; }
            _heading = wanted; _headingFor = 0f; _noticeFor = 0f; _walkingLine = null;
            if (Replica) Link.Send(CrewCommand.Take, wanted); else GoToStationFor(Me, wanted);
        }

        string _walkingLine;

        void Say(string key, StationId station)
        {
            Notice = string.Format(_loc.T(key), _loc.T("hud.role." + ShiftHud.Keys[System.Array.IndexOf(ShiftHud.Order, station)]));
            _noticeFor = NoticeSeconds;
        }

        // Works the same for a host and a client: only what the shift view says is used.
        void Follow(float dt)
        {
            if (_heading.HasValue)
            {
                var goal = _heading.Value; ulong holder = View.Operators[(int)goal];
                var walk = LocalWalk();
                _headingFor += dt;
                if (Station == goal || walk.MoveX != 0f || walk.MoveZ != 0f) { _heading = null; if (Notice == _walkingLine) Notice = ""; return; }
                if (holder != 0 && holder != Me.Value) { _heading = null; Say("hud.taken", goal); return; }
                if (_headingFor > HeadingTimeout) { _heading = null; Say("hud.no_way", goal); return; }
                if (_noticeFor > 0f && Notice != _walkingLine) { _noticeFor -= dt; return; }       // somebody has something to say first
                Say("hud.walking", goal); _walkingLine = Notice; return;
            }
            if (_noticeFor > 0f) { _noticeFor -= dt; if (_noticeFor <= 0f) Notice = ""; }
        }

        /// <summary>Is this player's body at the luggage rack on the roof (from what the screen knows).</summary>
        public bool AtRack => View.TryCrew(Me.Value, out var c) && CrewWorld.CanUseRoofWork(new CrewState { Active = true, Level = c.Level, X = c.X, Z = c.Z });

        /// <summary>Host rules: a station somebody else mans is refused. The old station is left as the walk starts.</summary>
        public void GoToStationFor(PlayerId player, StationId wanted)
        {
            if (StationOf(player) == wanted) return;
            var holder = OperatorOf(wanted);
            if (holder == player) return;
            if (!holder.IsNone) { if (!TrySwapForHotSeat(player, wanted) && !(player == Me && Planner.IsHotSeatActive)) Deny(player, wanted); return; }
            if (Roster.Add(player) && !_planOrder.Contains(player)) _planOrder.Add(player);
            // A15: the first to ask owns the station while they walk to it; a walk that stopped gives it up
            _claims.Retain((key, who) => key.Kind == ClaimKind.Station && Roster.GoalOf(who) == (StationId)key.Id);
            if (!_claims.TryClaim(player, ClaimKey.Station((int)wanted), Time.timeAsDouble, HeadingTimeout).IsOk) { Deny(player, wanted); return; }
            if (Roster.GoalOf(player) == wanted) return;               // already on the way: asking again changes nothing
            if (Roster.TryGet(player, out var s) && CrewWorld.CanUseStation(s, wanted)) { Roster.CancelWalk(player); Claim(player, wanted); return; }
            Claim(player, null);
            Roster.WalkTo(player, wanted, Doors);
        }

        readonly InteractionArbiter _claims = new InteractionArbiter();

        /// <summary>Host: this player's request lost; say so on their screen.</summary>
        void Deny(PlayerId player, StationId wanted)
        {
            if (player == Me) ShowDenied(ClaimKind.Station, (int)wanted); else Link?.Deny(player, ClaimKind.Station, (int)wanted);
        }

        /// <summary>What this screen shows when a request of ours was refused (a client hears it from the host).</summary>
        public void ShowDenied(ClaimKind kind, int id)
        {
            if (kind == ClaimKind.Bag) { BagSay("hud.bag_none"); return; }
            if (System.Array.IndexOf(ShiftHud.Order, (StationId)id) < 0) return;
            if (_heading == (StationId)id) _heading = null;
            Say("hud.taken", (StationId)id);
        }

        /// <summary>Put this player on a station at once, without the walk; null leaves it to Clunky Auto.</summary>
        public void TakeStation(StationId? wanted)
        {
            if (!Replica) { TakeStationFor(Me, wanted); return; }
            if (wanted.HasValue) Link.Send(CrewCommand.Take, wanted.Value); else Link.Send(CrewCommand.Release);
        }

        /// <summary>Host: a shift that starts from the depot starts on foot. Everybody stands at the open front door and boards (DR-0025).</summary>
        public void BoardFromDepot()
        {
            if (Replica || Roster == null) return;
            int n = 0;
            foreach (var p in Roster.Players()) { TakeStationFor(p, null); Roster.PlaceOutside(p, n++); }
            Shift.Door.Open(0f);
            Parked = false; _boarding = true;
            FuelFromDepot();
            ConditionFromDepot();
            BodyFromDepot();
        }
        bool _boarding;

        /// <summary>The crew is still getting on at the depot: the level's time limits have not begun.</summary>
        public bool CrewBoarding => _boarding;

        /// <summary>Host, at the start of a network shift: seat everybody as chosen in the lobby. With no choice the host drives.</summary>
        public void AssignStations(ulong[] picks)
        {
            TakeStationFor(Me, null);
            for (int i = 0; i < picks.Length; i++) if (picks[i] != 0) TakeStationFor(new PlayerId(picks[i]), (StationId)i);
            if (!StationOf(Me).HasValue && Cockpit.Operator.IsNone) TakeStationFor(Me, StationId.Driver);
            Parked = false;
            foreach (var p in Roster.Players()) if (!_planOrder.Contains(p)) _planOrder.Add(p);
            _planOptOut.Clear();
            Replan();
        }

        /// <summary>Host: seat a player at once (lobby assignment, tests). Their body is put at the station.</summary>
        public void TakeStationFor(PlayerId player, StationId? wanted)
        {
            Roster?.CancelWalk(player);
            if (Claim(player, wanted) && wanted.HasValue) Roster?.Place(player, wanted.Value);
        }

        /// <summary>Host rules for manning. A station somebody else mans is refused and nothing changes.</summary>
        bool Claim(PlayerId player, StationId? wanted)
        {
            var now = StationOf(player);
            if (now == wanted) return false;
            if (CrewPlanning && !_restoringCrew) { ReleaseExtraHats(player); if (!wanted.HasValue) _planOptOut.Add(player.Value); else _planOptOut.Remove(player.Value); }
            if (wanted.HasValue && !(wanted == StationId.Driver ? Cockpit.CanInteract(player) : _others[wanted.Value].CanInteract(player))) return false;
            if (now == StationId.Driver) { Parked = Bus.Controller.Bus.SpeedKph / 3.6f < DemoShift.DockSpeedMps; Cockpit.Leave(player); }
            else if (now.HasValue) _others[now.Value].SetOperator(PlayerId.None);

            if (wanted == StationId.Driver) { Parked = false; Cockpit.Interact(player); }
            else if (wanted.HasValue) _others[wanted.Value].Interact(player);
            return StationOf(player) == wanted;
        }

        static StationId NextStation(StationId? now) => ShiftHud.Order[now.HasValue ? (System.Array.IndexOf(ShiftHud.Order, now.Value) + 1) % ShiftHud.Order.Length : 0];

        /// <summary>The action button of the manned station.</summary>
        void SpawnBags()
        {
            // three cases in the aisle, wherever there is room
            int placed = 0;
            for (float z = 1.5f; z > -6f && placed < 3; z -= 0.5f)
                foreach (float x in new[] { 0.1f, 0f, -0.1f })
                    if (!Bags.InBay(x, z) && CrewWorld.IsWalkable(CrewLevel.Cabin, x, z, CrewDoors.Moving)) { Bags.Spawn(x, z); placed++; z -= 1.5f; break; }
        }

        bool BagHands(PlayerId who, out CrewState me, out float yaw)
        {
            yaw = 0f; me = default;
            if (StationOf(who).HasValue || !Roster.TryGet(who, out me)) return false;
            if (View.TryCrew(who.Value, out var sight)) yaw = sight.Yaw;
            return true;
        }

        bool _hadBag; bool _bagSeen;

        /// <summary>A client has no say in the result of G / T: it sees its own hands fill or empty in the host's list and says so.</summary>
        void SayBagChangesFromView()
        {
            var mine = Bags.Carrying(Me.Value); bool has = mine != null;
            if (_bagSeen && has != _hadBag)
            {
                bool flew = !has && Bags.All.Any(b => b.Airborne);
                var down = has || flew ? null : Bags.All.FirstOrDefault(b => b.Carrier == 0 && Bags.InBay(b.X, b.Z));
                if (down != null) Notice = _loc.T("hud.bag_stowed_here"); else BagSay(has ? "hud.bag_grabbed" : flew ? "hud.bag_thrown" : "hud.bag_dropped");
                if (down != null) _noticeFor = NoticeSeconds;
                Audio?.PlayAction(has ? "sfx.station.crew.grab" : flew ? "sfx.station.crew.throw" : "sfx.station.crew.drop");
            }
            _hadBag = has; _bagSeen = true;
        }

        // picking a case up also says where it belongs
        void BagSay(string key) { Notice = _loc.T(key) + (key == "hud.bag_grabbed" ? "\n" + _loc.T("hud.bag_stow_hint") : ""); _noticeFor = NoticeSeconds; }

        /// <summary>Show a short line about something that happened in the session (a vote).</summary>
        public void Notify(string text) { Notice = text; _noticeFor = NoticeSeconds; }

        /// <summary>How much a suitcase to the body spoils a passenger's mood (assumed, not tuned by play).</summary>
        public const float BagHitUpset = 0.25f;
        /// <summary>How long a client keeps a hit its figure cannot play yet: it may be half way down a step (s).</summary>
        const float KnockKeptFor = PassengerCrowd.StepSeconds + 0.5f;
        int _seenKnocks = -1, _knockId; float _knockFor;

        /// <summary>Host: flying and sliding cases run into whoever is in their way.</summary>
        void StrikeRidersWithBags()
        {
            if (Crowd == null) return;
            foreach (var bag in Bags.All)
            {
                var hit = Crowd.StrikeWith(bag); if (hit == null) continue;
                Shift.Sim.Upset(hit.Id, BagHitUpset);
                View.BagKnocks++; View.LastKnockId = hit.Id;
                Announce("hud.bag_hit", GameSound.Bump);
            }
        }

        /// <summary>A client is told who was hit and plays it: the fall starts away from the nearest case.</summary>
        void ShowBagKnocksFromView()
        {
            if (_seenKnocks >= 0 && View.BagKnocks > _seenKnocks)
            {
                _knockId = View.LastKnockId; _knockFor = KnockKeptFor;
                Announce("hud.bag_hit", GameSound.Bump);
            }
            _seenKnocks = View.BagKnocks;
            if (_knockFor <= 0f) return;
            _knockFor -= Time.deltaTime;
            if (Crowd.Of(_knockId) is PassengerCrowd.Rider r && r.Root != null)
            {
                var away = Vector3.forward; float best = float.MaxValue;
                foreach (var b in Bags.All)
                {
                    var d = r.Root.localPosition - new Vector3(b.X, r.Root.localPosition.y, b.Z);
                    if (b.Carrier == 0 && d.sqrMagnitude < best) { best = d.sqrMagnitude; away = d; }
                }
                if (Crowd.Knock(_knockId, away)) _knockFor = 0f;
            }
        }

        /// <summary>Host: somebody (the host's own player or a client's intent) presses G.</summary>
        public void GrabOrDropBagFor(PlayerId who)
        {
            if (!BagHands(who, out var me, out float yaw)) { if (who == Me) BagSay("hud.bag_station"); return; }
            string say;
            var held = Bags.Carrying(who.Value);
            if (held != null) { Bags.Drop(who.Value, me, yaw, Doors); say = "hud.bag_dropped"; if (who == Me) Audio?.PlayAction("sfx.station.crew.drop"); }
            else
            {
                bool got = Bags.Grab(who.Value, me); say = got ? "hud.bag_grabbed" : "hud.bag_none";
                if (who == Me) Audio?.PlayAction(got ? "sfx.station.crew.grab" : "sfx.station.crew.denied");
            }
            if (who == Me) BagSay(say);
            if (who == Me && held != null && held.Stowed)
                Notice = string.Format(_loc.T("hud.bag_stowed"), Bags.StowedCount, Bags.All.Count);
        }

        /// <summary>The tip for the cases stowed in the luggage bay, earlier legs of the shift included.</summary>
        /// <summary>VIPs delivered over every leg driven, and what they tip (DR-0016).</summary>
        int Vips => _earlierVips + (Shift?.VipsDelivered ?? 0);
        public int VipTip => DemoShift.VipTip * Vips;
        int _earlierVips;
        string VipLine(int vips) => string.Format(_loc.T("game.result.vip"), vips, DemoShift.VipTip * vips);
        void OnVipBoarded() => Announce("hud.vip.aboard", GameSound.StopChime);
        void OnVipArrived() => Announce("hud.vip.arrived", GameSound.Fare);
        public int StowTip => LooseBags.TipPerCase * StowedCases;
        int StowedCases => _judgedCases ?? _earlierStowed + (Bags?.StowedCount ?? 0);
        int _earlierStowed;
        int? _judgedCases;                      // frozen at the verdict: the cases can still be carried about afterwards
        string StowLine() => StowTip > 0 ? string.Format(_loc.T("game.result.stowed"), StowedCases, StowTip) : "";

        /// <summary>Host: somebody presses T.</summary>
        public void ThrowBagFor(PlayerId who)
        {
            if (!BagHands(who, out var me, out float yaw)) { if (who == Me) BagSay("hud.bag_station"); return; }
            bool thrown = Bags.Throw(who.Value, me, yaw); if (thrown) View.BagThrows++;
            if (who == Me) Audio?.PlayAction(thrown ? "sfx.station.crew.throw" : "sfx.station.crew.denied");
            if (who == Me) BagSay(thrown ? "hud.bag_thrown" : "hud.bag_empty");
        }

        /// <summary>G: pick up the nearest case, or put the one in your hands down. A client asks the host.</summary>
        public void GrabOrDropBag() { if (Replica) { if (Station.HasValue) BagSay("hud.bag_station"); else Link?.SendBag(false); } else GrabOrDropBagFor(Me); }

        /// <summary>T: throw the case you carry the way you face.</summary>
        public void ThrowBag() { if (Replica) { if (Station.HasValue) BagSay("hud.bag_station"); else Link?.SendBag(true); } else ThrowBagFor(Me); }

        public void StationAction()
        {
            TutorialNotify(TerribleTransit.Tutorial.TutorialEvent.Acknowledged);
            if (Replica) { Link.Send(CrewCommand.Action); Audio?.PlayAction("sfx.station.crew.interact"); return; }
            var r = StationActionFor(Me);
            if (r.HasValue && (r.Value.IsOk || NothingToDo(r.Value))) NotifyAction(ActionStationOf(Me));
            if (r.HasValue) Audio?.PlayAction(r.Value.IsOk ? "sfx.station.crew.interact" : "sfx.station.crew.denied");
            if (r.HasValue) SayFailed(r.Value);
        }

        // a calm shift: the right button was pressed and there was nothing to do, which is enough for the tutorial's step
        static bool NothingToDo(Result r) => r.Detail == "nothing to fix" || r.Detail == "nothing loose" || r.Detail == "no complaint" || r.Detail == "nobody to serve";

        bool DoorwayBusy() => Crowd != null && Crowd.DoorwayOccupied;

        /// <summary>The shift's clock stands while the sim is done boarding and the crew only waits for figures still walking through the
        /// open door: the time limits count driving and serving, not that walk (DR-0022).</summary>
        public bool ClockHeld => _boarding || Shift != null && Shift.DockedStop >= 0 && Shift.Door.State != DoorState.Closed && Shift.Pending.Count == 0 && DoorwayBusy();

        KeyCode _doorKeyFor; string _doorKeyText;
        string DoorKeyName()       // the HUD asks every frame: spelt out only when the binding changed
        {
            var key = KeyBindings.Active.Primary(KeyBindings.Doors);
            if (key != _doorKeyFor || _doorKeyText == null) { _doorKeyFor = key; _doorKeyText = KeyBindings.Active.Keys("/", KeyBindings.Doors); }
            return _doorKeyText;
        }

        /// <summary>The door button, the driver's and the door operator's. Null when the player has neither station.</summary>
        public Result? DoorButtonFor(PlayerId player)
        {
            var hats = HatsOf(player);
            if (!hats.Contains(StationId.Driver) && !hats.Contains(StationId.DoorOperator)) return null;
            return Shift.DoorAction(Bus.Controller.Bus.SpeedKph / 3.6f);
        }

        public void DoorButton()
        {
            if (Replica) { Link.Send(CrewCommand.Doors); return; }
            var r = DoorButtonFor(Me);
            if (!r.HasValue) return;
            string key = StationFeedback.Key(StationId.DoorOperator, r.Value);
            if (key != null) { Notice = _loc.T(key); _noticeFor = NoticeSeconds; }
        }

        // tell the player why nothing happened
        void SayFailed(Result result)
        {
            if (!Station.HasValue) return;
            string key = StationFeedback.Key(Station.Value, result);
            if (key != null) { Notice = _loc.T(key); _noticeFor = NoticeSeconds; }
        }

        /// <summary>The second button: only the supervisor has one (reject the complaint).</summary>
        public void StationSecondAction()
        {
            if (Replica) { Link.Send(CrewCommand.SecondAction); return; }
            var r = StationSecondActionFor(Me);
            if (r.HasValue) SayFailed(r.Value);
        }

        /// <summary>What the second button did, or null when the player's station has none.</summary>
        public Result? StationSecondActionFor(PlayerId player)
        {
            if (ActionStationOf(player) != StationId.Supervisor) return null;
            var r = Shift.Rule(false);
            if (r.IsOk) Audio?.PlayAction("sfx.station.supervisor.stamp_overrule");
            return r;
        }

        /// <summary>What the manned station's button did, or null when the player has no button.</summary>
        public Result? StationActionFor(PlayerId player)
        {
            if (AttendIncident(player)) return Result.Ok;      // somebody in trouble within reach comes first
            if (FuelDeliveryFor(player)) return Result.Ok;     // an empty tank
            var station = ActionStationOf(player);
            if (station == StationId.DoorOperator) return Shift.DoorAction(Bus.Controller.Bus.SpeedKph / 3.6f);
            if (station == StationId.Conductor) return Shift.ConductorAction();
            if (station == StationId.Mechanic) return MechanicButton();
            if (station == StationId.Navigator) return Result.Ok;      // the map is on the board: reading it is the job, and the tutorial hears of it
            if (station == StationId.Entertainer) return Shift.EntertainerAction();
            if (station == StationId.RoofOperator) return Roster.TryGet(player, out var s) && CrewWorld.CanUseRoofWork(s) ? Shift.StrapLuggage() : Result.Fail(ErrorCode.InvalidState, "not at the rack");
            if (station == StationId.Supervisor)
            {
                var ruled = Shift.Rule(true);
                if (ruled.IsOk) Audio?.PlayAction("sfx.station.supervisor.stamp_uphold");
                return ruled;
            }
            return null;
        }

        public enum ExtraButton { Pa, Genre, Rest }

        /// <summary>The extra station buttons: PA and genre for the entertainer, the rest call for the supervisor. A client asks the host.</summary>
        public void StationExtraAction(ExtraButton button)
        {
            if (Replica) { Link.Send(button == ExtraButton.Pa ? CrewCommand.Pa : button == ExtraButton.Genre ? CrewCommand.Genre : CrewCommand.Rest); return; }
            var r = StationExtraActionFor(Me, button);
            if (r.HasValue) SayFailed(r.Value);
        }

        /// <summary>What the extra button did, or null when the player's station has no such button.</summary>
        public Result? StationExtraActionFor(PlayerId player, ExtraButton button)
        {
            var station = ActionStationOf(player);
            if (station == StationId.Entertainer && button == ExtraButton.Pa) return Shift.PaAction();
            if (station == StationId.Entertainer && button == ExtraButton.Genre) return Shift.GenreAction();
            if (station == StationId.Supervisor && button == ExtraButton.Rest)
            {
                var tired = Shift.CrewFatigue(); var helped = tired.Count > 0 ? Shift.CrewAt(tired[0].Key) : PlayerId.None;
                var rested = Shift.RestCallAction();
                if (rested.IsOk) { Audio?.PlayAction("sfx.station.supervisor.rest_call"); TrackAssist(player, helped); }
                return rested;
            }
            return null;
        }

        /// <summary>The side board for this player's station: the host reads its shift, a client the board the host sends.</summary>
        string BoardText()
        {
            if (Shift == null) return "";
            if (Replica) return NetBoardText();
            var station = Station;
            if (station == StationId.Entertainer) return _loc.T("game.help.entertainer_extra");
            if (station == StationId.Supervisor)
            {
                // beside a station plate the passengers are on the Needs Board already and the card is shorter: the four most tired only
                bool docked = StationHudShown == StationId.Supervisor;
                var fatigue = Shift.CrewFatigue(); if (docked && fatigue.Count > 4) fatigue.RemoveRange(4, fatigue.Count - 4);
                return _loc.T("game.help.supervisor_extra") + "\n" + ShiftHud.NeedsBoardText(_loc, fatigue, Shift.Supervisor.RestCooldown <= 0f, docked ? null : Shift.NeedsBoard());
            }
            if (station == StationId.Navigator)
            {
                // C11 map as text: the next few stops with the distance to each
                float at = BusDistance; var p = Shift.ProjectOnMap(at); var nodes = Shift.Map.Nodes;
                var lines = new List<string> { _loc.T("hud.map.title") };
                if (p.PastEnd) { lines.Add(_loc.T("game.route_end")); return string.Join("\n", lines); }
                for (int i = p.NextNode; i >= 0 && i < nodes.Count && i < p.NextNode + 4; i++)
                    lines.Add(string.Format(_loc.T("hud.map.node"), i + 1, Mathf.Max(0, Mathf.RoundToInt(nodes[i].DistanceM - at))));
                return string.Join("\n", lines);
            }
            return "";
        }

        string Help()
        {
            var lines = new List<string>();
            if (View.Operators[(int)StationId.Driver] != Me.Value && !View.Parked) lines.Add(_loc.T("game.autopilot"));
            lines.Add(_loc.T(Station.HasValue ? "game.help.leave" : "game.help.take"));
            lines.Add(_loc.T("game.help.stations"));
            lines.Add(_loc.T("game.help.walk"));
            lines.Add(_loc.T("hud.help.details"));
            if (JobsOn && !Replica) lines.Add(KeyBindings.KeyName(JobsKey) + ": " + _loc.T("job.menu.title"));
            lines.Add(_loc.T("net.help"));
            lines.Add(_loc.T("game.help.restart"));
            return string.Join("\n", lines);
        }

        void Update()
        {
            UpdateCursor();
            TickPlatform();
            TickCheckpoint(Time.unscaledDeltaTime);
            SyncCloudWhenWritten();
            UpdateCaptions();
            SyncActionAudio();
            ApplyGearbox();
            if (Bus == null || InDepot) { HideNight(); HideJobs(); return; }
            if (_advanceLeg) AdvanceLeg();
            TickJobs(Time.deltaTime);
            var keys = KeyBindings.Active;       // F05: every action below follows the player's key map
            if (!HandsOff && !JobsOwnKeys && (Menu == null || !Menu.Blocking) && Time.frameCount != _depotLeftFrame)
            {
                if (keys.Down(KeyBindings.Seat)) ToggleSeat();
                for (int i = 0; i < ShiftHud.Order.Length; i++) if (keys.Down(KeyBindings.GoStations[i])) GoToStation(ShiftHud.Order[i]);
                if (keys.Down(KeyBindings.View)) SetFirstPerson(!FirstPerson);
                if (FirstPerson)
                {
                    // the right stick looks around (axes are in ProjectSettings/InputManager.asset); never throws if a build lacks them
                    float px = PlayerAxes.Stick("Look Pad X"), py = PlayerAxes.Stick("Look Pad Y") * PlayerAxes.LookYSign;
                    _lookYaw += px * PadLookDegPerSec * Time.unscaledDeltaTime; _lookPitch = Mathf.Clamp(_lookPitch - py * PadLookDegPerSec * 0.7f * Time.unscaledDeltaTime, -PitchLimit, PitchLimit);
                }
                if (FirstPerson && (WantsCursorLock || Input.GetMouseButton(1)))        // the cursor is captured while playing: the mouse looks without a button
                {
                    _lookYaw += Input.GetAxis("Mouse X") * 4f;
                    _lookPitch = Mathf.Clamp(_lookPitch - Input.GetAxis("Mouse Y") * 3f * PlayerAxes.LookYSign, -PitchLimit, PitchLimit);
                }
                if (FirstPerson) ClampLook();
                if (keys.Down(KeyBindings.StationSecond)) StationSecondAction();
                if (PadGearShift.Down(keys, KeyBindings.NextStation, BumpersShiftGears)) GoToStation(NextStation(Station));
                if (keys.Down(KeyBindings.StationAction)) StationAction();
                bool padAnswers = PadAnswers || CallPadAnswers;       // the D-pad is then the incident's, not the doors' or the way back to the road
                if (keys.Down(KeyBindings.Doors) && !(padAnswers && GameKeys.Down(GameKeys.PadUp))) DoorButton();
                if (keys.Down(KeyBindings.Gears)) ToggleGearSelector();
                if (keys.Down(KeyBindings.Grab)) GrabOrDropBag();
                if (keys.Down(KeyBindings.Throw)) ThrowBag();
                // extra station buttons: PA, genre (entertainer), rest call (supervisor)
                if (keys.Down(KeyBindings.Pa)) StationExtraAction(ExtraButton.Pa);
                if (keys.Down(KeyBindings.Genre)) StationExtraAction(ExtraButton.Genre);
                if (keys.Down(KeyBindings.Rest)) StationExtraAction(ExtraButton.Rest);
                TickNightKeys(keys, padAnswers);
                TickCallKeys(keys, padAnswers);
                if (keys.Down(KeyBindings.Help)) ShiftHud.ToggleHelp();
                if (keys.Down(KeyBindings.Details)) ToggleDetails();
                if (keys.Down(KeyBindings.Emote)) PlayEmote();
                if (keys.Down(KeyBindings.BackToRoad) && !(padAnswers && GameKeys.Down(GameKeys.PadDown))) ReturnToRoad();
                if (keys.Down(KeyBindings.Restart) && Link == null && ConfirmRestart(Time.unscaledTime)) Restart();
            }

            Follow(Time.deltaTime);
            TickStartHint(Time.deltaTime);
            UpdatePing(); TickTutorial(Time.deltaTime); TickCandidateAudio(Time.deltaTime); TickActionAudio();
            TickNightScene(Time.deltaTime);
            _hudTimer -= Time.unscaledDeltaTime;                 // text ten times a second: building strings every frame is waste
            if (_hudTimer > 0f) return;
            _hudTimer = StationTuning.Active.HudRefreshSeconds;
            _names.Clear();
            if (Net != null && Net.Session != null) foreach (var p in Net.Session.Players) _names[p.Id.Value] = p.Name;
            ShiftHud.Board = BoardText();
            WriteEventLines();
            UpdateNight();
            WriteLevelHud();
            ShiftHud.Networked = Link != null; ShiftHud.Client = Replica; ShiftHud.Notice =Notice.Length == 0 && Replica && !View.TryCrew(Me.Value, out _) ? _loc.T("hud.board_next_stop") : Notice; ShiftHud.AtRack = AtRack;
            ShiftHud.BodyPrompt = MechanicBodyPrompt();
            ShiftHud.Render(View, Me, Station, _names, BusCapacity, BusArt.Open, Help());
            UpdateStationHuds();
        }

        // F05: the caption setting, and the music (a loop has no "played" moment, so a change of it is captioned)
        void UpdateCaptions()
        {
            if (Captions == null) return;
            Captions.Captions.Enabled = Settings.Captions;
            var music = Audio.MusicPlaying;
            if (music == _captionedMusic) return;
            _captionedMusic = music;
            if (music == GameLoop.Radio) Captions.Captions.Push("caption.music_radio", Time.unscaledTimeAsDouble, null);
            else if (music == GameLoop.Karaoke) Captions.Captions.Push("caption.music_karaoke", Time.unscaledTimeAsDouble, null);
        }

        // The bus moves in FixedUpdate (or with network messages); the picture eases between poses so it stays smooth.
        void Announce(string key, GameSound? sound = null)
        {
            Notice = _loc.T(key); _noticeFor = NoticeSeconds; if (sound.HasValue) Audio.Play(sound.Value);
            if (Link != null && !Replica && NetNotice.ForBus(key, out var code)) TellOthers(new NetNotice { Code = code });
        }

        /// <summary>A client has no event plan: it sees the counts rise in the replicated view and tells the player the same thing the host heard (sound comes from AudioCues).</summary>
        void ShowRoadEventsFromView()
        {
            string key = null;
            if (_seenWarn >= 0 && View.RoadWarnings > _seenWarn) key = "event." + ((ShiftEventKind)View.LastWarnKind).ToString().ToLowerInvariant() + ".warn";
            else if (_seenHit >= 0 && View.RoadHits > _seenHit) key = "event." + ((ShiftEventKind)View.LastHitKind).ToString().ToLowerInvariant() + ".hit";
            else if (_seenAvoid >= 0 && View.RoadAvoids > _seenAvoid) key = "event." + ((ShiftEventKind)View.LastHitKind).ToString().ToLowerInvariant() + ".avoided";
            _seenWarn = View.RoadWarnings; _seenHit = View.RoadHits; _seenAvoid = View.RoadAvoids;       // joining a shift in progress, or a new shift, starts quietly
            if (key != null) { Notice = _loc.T(key); _noticeFor = NoticeSeconds; if (key == "event.pothole.hit") { Suspension.PitchRate += 10f; Suspension.RollRate += 6f; } }
        }

        void OnEventWarned(ShiftEvent e) { Announce(ShiftEvents.Key(e, "warn")); View.RoadWarnings++; View.LastWarnKind = (byte)e.Kind; }

        void OnEventHappened(ShiftEvent e)
        {
            if (e.Outcome == ShiftEventOutcome.Avoided) { Announce(ShiftEvents.Key(e, "avoided"), GameSound.StopChime); View.RoadAvoids++; View.LastHitKind = (byte)e.Kind; return; }
            if (e.Kind == ShiftEventKind.Pothole) { Suspension.PitchRate += 14f * e.Effect; Suspension.RollRate += 9f * e.Effect; }      // the body bounces on its springs
            Announce(ShiftEvents.Key(e, "hit")); View.RoadHits++; View.LastHitKind = (byte)e.Kind;
        }

        /// <summary>F05: how much the body tilts and shakes on its springs (visual only): 1 normal, 0.35 steady camera, 0 reduced motion.</summary>
        public static float MotionScale(GameSettings s) => s.ReducedMotion ? 0f : s.SteadyCamera ? 0.35f : 1f;

        /// <summary>Tilt the body with the acceleration it has and remember the sideways push for the riders.</summary>
        void RideOnSprings()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var forward = BusVisual.rotation * Vector3.forward;                    // the pose was just set without the tilt, in every mode
            float turn = Vector3.SignedAngle(_seenForward, forward, Vector3.up) * Mathf.Deg2Rad / dt;
            _seenForward = forward; _seenYawRate = Mathf.Lerp(_seenYawRate, Mathf.Clamp(turn, -1.5f, 1.5f), 1f - Mathf.Exp(-8f * dt));
            // sideways push = the turn of the route (speed x yaw rate) plus the lane change the driver steers (change of the sideways speed)
            var right = Vector3.Cross(Vector3.up, forward);
            float vLat = Vector3.Dot(BusVisual.position - _seenPos, right) / dt; _seenPos = BusVisual.position;
            if (Mathf.Abs(vLat) > 8f) vLat = 0f;                                        // a teleport (restart, resync) is not a lane change
            float aLat = (vLat - _seenVLat) / dt; _seenVLat = vLat;
            _seenALat = Mathf.Lerp(_seenALat, Mathf.Clamp(aLat, -8f, 8f), 1f - Exp8(dt));
            float speed = (_riderMotion.ForwardSpeed < -0.05f ? -View.SpeedKph : View.SpeedKph) / 3.6f; LateralAccel = speed * _seenYawRate + _seenALat;
            Suspension.Scale = MotionScale(Settings);
            if (Bus != null && Bus.Controller != null) Suspension.Damper = Bus.Controller.Bus.Handling.Damping;
            Suspension.Step(dt, View.Lurch, LateralAccel);
            Suspension.Speed = speed; Suspension.Tick(dt);
            _tilt = Suspension.Tilt;
            BusVisual.rotation = BusVisual.rotation * _tilt;
        }

        static float Exp8(float dt) => Mathf.Exp(-8f * dt);

        void LateUpdate()
        {
            if (Bus == null) return;
            if (InDepot)
            {
                RoamHud?.Show(false);
                GroundDepot();
                // hook for the depot: the audio keeps running (menu/depot bed) while the shift world is put away
                if (Audio != null && BusVisual != null)
                {
                    Audio.Paused = Menu != null && Menu.Open;
                    Audio.Tick(View, BusVisual, Me, Time.deltaTime, false, CrewWorld.Layout.floorY);
                }
                return;
            }
            if (Replica)
            {
                // A04: draw the host's bus a little in the past from the buffered BusState poses (repeats of the View are ignored)
                _replicaPose.Push(Time.time, View.BusPosition, View.BusRotation, View.BusDistance, View.SpeedKph / 3.6f);
                // a client at the wheel sees its predicted bus instead
                bool sampled = _replicaPose.Sample(Time.time, out var drawnPos, out var drawnRot);
                if (TryPredictedPose(out var aheadPos, out var aheadRot)) BusVisual.SetPositionAndRotation(aheadPos, aheadRot);
                else if (sampled) BusVisual.SetPositionAndRotation(drawnPos, drawnRot);
                else BusVisual.rotation = BusVisual.rotation * Quaternion.Inverse(_tilt);   // nothing arrived yet: keep the pose without the body tilt
                // the host's bus jumped (back to the road, a restart): the cabin shell is put there, not swept through the riders
                if (_replicaPose.Snapped) { Crowd?.Physics?.Snap(BusVisual.position, BusVisual.rotation); _riderMotion.Reset(); }
                FollowNetLeg();
            }
            else
            {
                FillView();
                if (Bus.transform.position != _curPos || Bus.transform.rotation != _curRot) { _prevPos = _curPos; _prevRot = _curRot; _curPos = Bus.transform.position; _curRot = Bus.transform.rotation; }
                float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                BusVisual.SetPositionAndRotation(Vector3.Lerp(_prevPos, _curPos, a), Quaternion.Slerp(_prevRot, _curRot, a));
            }
            ReadRiderMotion();
            RideOnSprings();
            BusArt.SetDoors(View.Door == DoorState.Open || View.Door == DoorState.Opening || View.Door == DoorState.Jammed, Time.deltaTime);   // jammed: held by whoever is in it
            BusArt.LightsOut = (View.Broken & (1 << (int)BusSystem.Lights)) != 0;
            DrawBody();
            BusArt.WheelAngleDeg = SimWheelDeg;
            BusArt.Alive(View.SpeedKph / 3.6f, _seenYawRate, View.Lurch, Weather != null ? Weather.Look.Night : 0f, Time.deltaTime);
            BusArt.Dash?.Show(View.SpeedKph);
            ShowCab();
            BusArt.Roll((Roaming && Bus.Controller.Bus.Reversing ? -View.SpeedKph : View.SpeedKph) / 3.6f, Time.deltaTime);
            BusArt.SetStowBay(Bags, CrewWorld.Layout.floorY, RoadMaterial);
            BusArt.SetFloorBags(Bags.All, CrewWorld.Layout.floorY, RoadMaterial, Time.time);
            if (Replica) SayBagChangesFromView();
            if (Bags.Landings > _landings) { _landings = Bags.Landings; Audio.Play(GameSound.Bump); }
            DrawCondition();
            DrawFuel(Time.deltaTime);
            Crowd.FollowFalls = Replica; Crowd.OwnManner = true;
            Crowd.Lateral = LateralAccel; Crowd.Tick(Time.deltaTime, View, BusVisual, _world.transform, WaitingSpot);
            GroundPeople();
            View.Tumbles = Crowd.Tumbles;
            TickVfxMoments();
            if (Replica) ReportRejoinedFinish();
            if (Replica) { Crowd.InTheWay(_inMyWay); _own.Apply(Time.deltaTime, LocalWalk(), View.Crew, SeenDoors, _inMyWay); }
            bool eyes = FirstPerson && !OnTitle;          // the title screen shows the bus from outside
            Figures.Ground = Ground;
            Figures.LeftGrip = BusVisual.TransformPoint(_hands.Grip(0)); Figures.RightGrip = BusVisual.TransformPoint(_hands.Grip(1));
            Figures.Tick(Time.deltaTime, View, BusVisual, Me, eyes, Camera, _lookYaw, !OnTitle);
            ApplyWornCosmetics();
            TickEmote(Time.deltaTime);
            TickNetLooks(Time.deltaTime);
            Crowd.Inspect(FirstPerson ? Camera : null, _loc.T);
            if (!View.AwaitingHost)      // a client's zeros are not where the counting starts
            {
                if (_roofLost >= 0 && View.RoofLost > _roofLost) { Notice = _loc.T("hud.bag_lost"); _noticeFor = NoticeSeconds; }
                _roofLost = View.RoofLost;
                if (Replica) { ShowRoadEventsFromView(); ShowBagKnocksFromView(); }
            }
            Audio.Paused = Menu != null && Menu.Open;
            Audio.Tick(View, BusVisual, Me, Time.deltaTime, Menu == null || Menu.OnShiftScreen, CrewWorld.Layout.floorY);
            ShowLuggage();
            _hands?.Tick(eyes && Station == StationId.Driver);
            bool atWheel = eyes && Station == StationId.Driver;
            LookingBack = atWheel && (Menu == null || !Menu.Open) && (LookBackControl != null ? LookBackControl() : KeyBindings.Active.Held(KeyBindings.LookBack));
            if (Mirrors == null) Mirrors = gameObject.AddComponent<DriverMirrors>();
            Mirrors.Tick(Camera, BusVisual, CrewWorld.Layout.halfWidth, CrewWorld.Layout.halfLength, CrewWorld.Layout.floorY, atWheel);
            KnockMirrors();
            TickCityLife();
            TickTraffic();
            TickGlass();
            ApplyLens();
            if (!OnTitle) PlaceCamera(false);
            UpdateRoamHud();
        }

        public const float FirstPersonPitch = 8f, PitchLimit = 70f, DriverYawLimit = 110f, FirstPersonFov = 75f, FirstPersonNear = 0.08f, ChaseFov = 60f, ChaseNear = 0.3f;

        public void SetFirstPerson(bool on)
        {
            FirstPerson = on; _lookYaw = 0f; _lookPitch = FirstPersonPitch;
            ApplyLens();
            UpdateCursor();
            PlaceCamera(true);
        }

        /// <summary>Apply the camera.mode setting now (the settings menu calls this after changing it).</summary>
        public void ApplyCameraSetting() => SetFirstPerson(!Settings.ThirdPerson);

        bool OnTitle => Menu != null && Menu.OnTitle;

        void ApplyLens()
        {
            bool fp = FirstPerson && !OnTitle;
            Camera.nearClipPlane = fp ? FirstPersonNear : ChaseNear;
            Camera.fieldOfView = fp ? FirstPersonFov : ChaseFov;
        }

        /// <summary>The look direction stays in range: the seated driver cannot turn far enough to look through the seat back; others turn all the way round.</summary>
        void ClampLook()
        {
            _lookPitch = Mathf.Clamp(_lookPitch, -PitchLimit, PitchLimit);
            _lookYaw = Station == StationId.Driver ? Mathf.Clamp(_lookYaw, -DriverYawLimit, DriverYawLimit) : Mathf.Repeat(_lookYaw + 180f, 360f) - 180f;
        }

        /// <summary>Eye height above the feet for the station this player mans (null: walking), from the bus layout JSON.</summary>
        public float EyeHeight(StationId? station) => CrewWorld.Layout.EyeOf(station?.ToString());

        /// <summary>The mouse is captured and hidden: first person, in the shift, no menu open, window focused; in the depot hall while walking in first person (DepotController decides).</summary>
        public bool WantsCursorLock => InDepot ? Depot.WantsCursorLock : !HandsOff && FirstPerson && Bus != null && !GearSelectorOpen && (Menu == null || !Menu.Open) && Application.isFocused;
        /// <summary>A measurement drives by itself (PerfProbe): no key, mouse or pad reaches the game and the cursor stays free.</summary>
        public bool HandsOff { get; set; }

        void UpdateCursor()
        {
            if (Application.isBatchMode || UnderTestRunner) return;
            bool lockIt = WantsCursorLock;
            var mode = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible == lockIt) Cursor.visible = !lockIt;
        }

        void OnApplicationFocus(bool focused) { if (!focused && !Application.isBatchMode) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }

        void PlaceCamera(bool snap)
        {
            var t = Camera.transform;
            if (FirstPerson && Figures.Of(Me) is CrewFigures.Body body && body.Root != null)
            {
                t.position = body.Root.position + BusVisual.up * EyeHeight(Station);
                t.rotation = BusVisual.rotation * Quaternion.Euler(_lookPitch, _lookYaw, 0f);
                if (LookingBack)
                {
                    // lean into the aisle, past the seat back, and look down the bus
                    var local = BusVisual.InverseTransformPoint(t.position);
                    local.x = Mathf.MoveTowards(local.x, 0f, LookBackLean);
                    t.position = BusVisual.TransformPoint(local);
                    t.rotation = BusVisual.rotation * Quaternion.Euler(FirstPersonPitch, 180f, 0f);
                }
                return;
            }
            // the roof is always on: someone walking the deck in third person is followed from under the ceiling
            if (Station != StationId.Driver && View.TryCrew(Me.Value, out var crew) && crew.Level == CrewLevel.Cabin && Figures.Of(Me) is CrewFigures.Body own && own.Root != null)
            {
                var layout = CrewWorld.Layout; var feet = BusVisual.InverseTransformPoint(own.Root.position);
                float side = layout.halfWidth - 0.5f, end = layout.halfLength - 0.35f;
                var eye = new Vector3(Mathf.Clamp(feet.x, -side, side), Mathf.Min(layout.floorY + 2.05f, layout.roofY - 0.45f), Mathf.Clamp(feet.z - 2.6f, -end, end));
                t.position = BusVisual.TransformPoint(eye);                // fixed to the bus: a lag would push it through a wall
                t.rotation = Quaternion.LookRotation(BusVisual.TransformPoint(new Vector3(feet.x, layout.floorY + 0.9f, feet.z + 0.8f)) - t.position, BusVisual.up);
                return;
            }
            float back = Mathf.Lerp(1f, LengthScale, 0.7f);             // a shorter bus is followed from closer
            var want = BusVisual.position + BusVisual.rotation * new Vector3(0f, 7f, -15f) * back;
            t.position = snap || Settings.SteadyCamera || Settings.ReducedMotion ? want : Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            t.LookAt(BusVisual.position + BusVisual.rotation * new Vector3(0f, 0f, 3f * back));   // keeps the bus above the station panel
        }
    }
}
