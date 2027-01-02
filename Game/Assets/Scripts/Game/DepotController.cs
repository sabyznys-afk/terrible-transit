using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Localization;
using TerribleTransit.Net;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The depot before a shift (G08, prototype): the crew walks about the indoor depot hall (DepotHall), the host chooses the line and
    /// the bus at the carrier desk, everybody says they are ready at the dispatch window, and the host starts the shift. Alone it is
    /// the same hall with one person, who is ready by being the host. First person by default (eyes, mouse look), chase view otherwise. The choice lives in DepotState (host authoritative, carried by
    /// DepotLink); this class is the scene, the walking and the keys. See Documentation/DEPOT.md.
    /// </summary>
    public sealed class DepotController : MonoBehaviour
    {
        public DemoGame Game { get; private set; }
        /// <summary>Whether a player's Play alone / Host goes through the depot. Automated runs (-tt..., batch mode) skip it unless asked (-ttDepot).</summary>
        public bool Enabled { get; set; }
        public bool Active { get; private set; }
        public DepotState State { get; private set; }
        public DepotWorld World { get; private set; }
        public DepotLink Link { get; private set; }
        public DepotScreen Screen { get; } = new DepotScreen();
        public DepotBody Local { get { return _local; } }
        /// <summary>Replaces the walking keys (x east, z north); for tests.</summary>
        public Func<Vector2> MoveSource { get; set; }
        public DepotSpot? Near { get; private set; }
        /// <summary>The camera is somebody else's (screenshots): the depot does not move it.</summary>
        public bool FreeCamera { get; set; }
        public ulong Me { get; private set; }
        /// <summary>The indoor hall (built on the first visit).</summary>
        public DepotHall Hall { get; private set; }
        /// <summary>Where the local player looks (degrees; yaw 0 = north). First person walks relative to the yaw.</summary>
        public float LookYaw => _lookYaw;
        public float LookPitch => _lookPitch;
        /// <summary>The mouse is captured: first person, walking (no list, no menu), the depot owns the camera, the window has focus.</summary>
        public bool WantsCursorLock => Active && Game != null && Game.FirstPerson && Walking && !FreeCamera && Application.isFocused;
        /// <summary>A list is open, or the main menu is over the yard: the player does not walk.</summary>
        public bool Walking => Active && !Screen.Modal && (Game.Menu == null || Game.Menu.DepotWalking);

        LocalizationService _loc; DepotBody _local;
        Transform _root; TextMesh _routeText, _busText, _dispatchText, _crewText, _fuelText, _suppliesText, _chargerText;

        /// <summary>How long one job on the bus takes, standing at it.</summary>
        public const float JobSeconds = 3f;
        DepotTask _job; float _jobLeft;
        float _lookYaw, _lookPitch;
        readonly Dictionary<ulong, Figure> _figures = new Dictionary<ulong, Figure>();
        readonly List<ulong> _gone = new List<ulong>();
        int _shownVersion = -1; float _modalRefresh, _infoTimer; DepotSpotKind? _open;
        bool _repairing;      // the bus bay's second page: body repairs

        sealed class Figure { public Transform Root; public PassengerFigure Body; public TextMesh Tag; public Vector3 Target; public float Yaw; public bool Moving; }

        public void Init(DemoGame game, LocalizationService loc)
        {
            Game = game; _loc = loc;
            var args = Environment.GetCommandLineArgs();
            Enabled = !DemoGame.Unattended || args.Contains("-ttDepot");
            Screen.Build(transform); Screen.Show(false);
        }

        string T(string key) => _loc.T(key);

        // ------------------------------------------------------------ entering and leaving
        /// <summary>Play alone: the same yard, one person, who is ready by being the host.</summary>
        public void EnterSolo()
        {
            if (!Enabled) return;
            Begin(DemoGame.LocalPlayer.Value);
            State.Add(Me, true);
            ChooseCurrent();
        }

        // what was chosen in the menu or driven last is what the boards show
        // (a bus another host drove us in is not ours: an unowned one falls back to the starter bus)
        void ChooseCurrent() { State.SelectBus(Me, Game.BusTag(Game.ShiftBus).Length == 0 ? Game.ShiftBus : 0); State.SelectRoute(Me, Game.ShiftRoute); }

        /// <summary>The session reached its lobby: everybody stands in the yard. The host's roster is the depot's roster.</summary>
        public void EnterSession(SessionService session)
        {
            if (!Enabled || session == null || Active) return;
            Begin(session.LocalPlayer.Value);
            Link = new DepotLink(session, State, World);
            if (session.IsHost) { State.Add(Me, true); ChooseCurrent(); }
        }

        void Begin(ulong me)
        {
            if (Active) Exit();
            Me = me;
            Game.LeaveConditionRun(); Game.LeaveBodyRun(); Game.LeaveFuelRun();       // the tank is written down; the next shift says for itself whether it buys fuel
            State = new DepotState(DepotCatalog.AllBuses, Game.Lines) { NeedsPreparation = true };
            _job = DepotTask.None;
            BuildScene();
            var spawn = World.Spawn(0);
            _local = new DepotBody { X = spawn.x, Z = spawn.z, Yaw = 0f };
            Active = true; _root.gameObject.SetActive(true);
            _lookYaw = 0f; _lookPitch = LevelPitch;
            Game.EnterDepotView();
            Hall.SetIndoor(true, Game.Weather, Game.Clouds, Game.City != null ? Game.City.gameObject : null, Game.Camera);
            _shownVersion = -1; Near = null; _open = null;
            Screen.Show(true); Screen.Close();
            Screen.Say(T("depot.welcome"), 6f);
            SnapCamera();
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            Link?.Dispose(); Link = null;
            Screen.Close(); Screen.Show(false); _open = null;
            if (_root != null) _root.gameObject.SetActive(false);
            foreach (var f in _figures.Values) if (f.Root != null) Destroy(f.Root.gameObject);
            _figures.Clear();
            if (Hall != null) Hall.SetIndoor(false, null, null, null, null);
            Game.LeaveDepotView();
        }

        /// <summary>The host picked a level on the menu page: the boards show it and its first road.</summary>
        public void LevelChosen()
        {
            if (!Active) return;
            if (Game.SelectedLevel > 0) State.SelectRoute(Me, Game.LineOf(Game.LegsOf(Game.SelectedLevel)[0]));
            else if (Game.ContractsOpen && Game.SelectedContract != null) State.SelectRoute(Me, Game.LineOf(Game.SelectedContract.Rules.Legs[0]));
            _shownVersion = -1;
        }

        // the level the host's shift will play, or 0 (free mode, no levels, or a client, who is not told before the start)
        int HostLevel => Game.LevelsOn && State.IsHost(Me) ? Game.SelectedLevel : 0;

        /// <summary>Start from the dispatcher: the host starts the session's shift, alone it simply begins.</summary>
        public bool StartShift()
        {
            if (!Active) return false;
            if (!State.CanStart) { Screen.Say(T(WhyKey(State.Check))); return false; }
            if (Game.Net.Session != null) return Game.Net.StartShift();
            if (!Game.PrepareRoute(State.Bus, State.Route)) { Screen.Say(Game.RouteRefused); return false; }
            Game.AbandonLevel();            // booked while its own bus and line are still set
            Game.ApplySelection(State.Bus, State.Route);
            Exit();
            Game.Restart();
            Game.BoardFromDepot();
            return true;
        }

        public static string WhyKey(StartCheck check)
        {
            switch (check)
            {
                case StartCheck.NotReady: return "depot.why.not_ready";
                case StartCheck.NoHost: return "depot.why.no_host";
                case StartCheck.NoChoice: return "depot.why.no_choice";
                case StartCheck.NotPrepared: return "depot.why.not_prepared";
                default: return "depot.why.ok";
            }
        }

        // ------------------------------------------------------------ the hall
        void BuildScene()
        {
            if (_root != null && _builtLanguage == _loc.Language) return;
            if (_root != null) { DestroyImmediate(_root.gameObject); _routeText = null; }      // the signs are written once: rebuild in the new language
            _builtLanguage = _loc.Language;
            World = DepotHall.Plan(DepotCatalog.Buses);
            _root = new GameObject("DepotYard").transform; _root.SetParent(transform, false);
            Hall = new DepotHall { OwnModel = type => Game.BodyOf(type)?.Prefab };
            Hall.Build(_root, DepotCatalog.Buses, Game.RoadMaterial, Game.BusPrefab, T);
            _routeText = Hall.RouteText; _busText = Hall.BusText; _dispatchText = Hall.DispatchText; _crewText = Hall.CrewText; _fuelText = Hall.FuelText; _suppliesText = Hall.SuppliesText; _chargerText = Hall.ChargerText;
            UiFonts.Apply(_root);
            _root.gameObject.SetActive(false);
        }

        string _builtLanguage;

        void OnDestroy()
        {
            if (Hall != null) Hall.SetIndoor(false, null, null, null, null);       // never leave the sun off behind a destroyed depot
        }

        void RefreshBoards()
        {
            if (_routeText == null) return;
            var route = State.SelectedRoute; var bus = State.SelectedBus;
            _routeText.text = HostLevel > 0 ? T("depot.board.route") + "\n" + string.Format(T("level.info.title"), HostLevel)
                : T("depot.board.route") + "\n" + T(route.NameKey) + "\n" + string.Format(T(route.InfoKey), route.Stops, Mathf.RoundToInt(route.LengthM));
            _busText.text = T(bus.NameKey) + (bus.Placeholder ? "\n" + T("depot.placeholder") : "");
            _crewText.text = T("depot.board.crew") + "\n" + T("depot.board.crew2");
            _fuelText.text = T("depot.fuel.hall_sign");     // no job here: fuel is pumped by hand beside the bus (DR-0033)
            _suppliesText.text = T("depot.job.supplies") + "\n" + T((State.Prepared & DepotTask.Supplies) != 0 ? "depot.job.ready" : "depot.job.open");
            _chargerText.text = T("depot.job.battery") + "\n" + T((State.Prepared & DepotTask.Battery) != 0 ? "depot.job.ready" : "depot.job.open");
            _dispatchText.text = T("depot.board.dispatch") + "\n" + string.Format(T("depot.crew.ready"), State.ReadyCount, State.Count);
            Hall.ShowChosen(State.Bus);
            _shownVersion = State.Version;
        }

        // ------------------------------------------------------------ frame
        string NameOf(ulong id)
        {
            var s = Game.Net != null ? Game.Net.Session : null;
            if (s != null) foreach (var p in s.Players) if (p.Id.Value == id) return p.Name;
            return id == Me ? T("hud.you") : "P" + id;
        }

        void Update()
        {
            if (!Active) return;
            float dt = Time.deltaTime;
            bool menuUp = Game.Menu != null && !Game.Menu.DepotWalking;
            Screen.Show(!menuUp);
            if (State.Version != _shownVersion) RefreshBoards();

            if (Walking)
            {
                Vector2 move = MoveSource != null ? MoveSource() : PlayerAxes.Walk(KeyBindings.Active);
                bool eyes = Game.FirstPerson;
                if (eyes)
                {
                    Look();
                    float r = _lookYaw * Mathf.Deg2Rad, sin = Mathf.Sin(r), cos = Mathf.Cos(r);
                    move = new Vector2(move.x * cos + move.y * sin, -move.x * sin + move.y * cos);       // forward is where you look
                }
                _local = World.Step(_local, move.x, move.y, dt, KeyBindings.Active.Held(KeyBindings.Sprint));
                if (eyes) _local.Yaw = _lookYaw;
            }
            else if (_local.Moving) _local.Moving = false;
            Link?.Tick(dt, _local);
            TickJob(dt);
            UpdateFigures(dt);
            if (menuUp) return;

            Screen.Tick(dt);
            if (World.TryNearest(_local.X, _local.Z, out var spot)) Near = spot; else Near = null;
            Screen.SetPrompt(Near.HasValue && Walking ? Prompt(Near.Value.Kind) : null);

            if (Screen.Modal) { ModalKeys(dt); }
            else
            {
                if (Near.HasValue && Walking && Pressed(KeyBindings.Active.Primary(KeyBindings.Seat), KeyBindings.Active.Secondary(KeyBindings.Seat), KeyCode.Return, KeyCode.JoystickButton0)) Open(Near.Value.Kind);
                else if (Walking && (GameKeys.Down(KeyCode.Escape) || KeyBindings.Active.Down(KeyBindings.MenuOpen) || GameKeys.Down(KeyCode.JoystickButton7))) Game.Menu.OpenOverDepot();
            }
            _infoTimer -= Time.unscaledDeltaTime;
            if (_infoTimer <= 0f) { _infoTimer = 0.2f; Screen.SetInfo(InfoText()); }
        }

        static bool Pressed(params KeyCode[] keys) { foreach (var k in keys) if (GameKeys.Down(k)) return true; return false; }

        float _axisHeld;
        void ModalKeys(float dt)
        {
            float v = PlayerAxes.Stick("Stick Y");
            var keys = KeyBindings.Active;
            bool up = GameKeys.Down(KeyCode.UpArrow) || keys.Down(KeyBindings.MenuUp), down = GameKeys.Down(KeyCode.DownArrow) || keys.Down(KeyBindings.MenuDown);
            if (Mathf.Abs(v) > 0.6f) { if (_axisHeld == 0f) { if (v > 0) up = true; else down = true; } _axisHeld = v; } else _axisHeld = 0f;
            if (up) Screen.Move(-1);
            if (down) Screen.Move(1);
            if (Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.JoystickButton0) || keys.Down(KeyBindings.MenuConfirm) || keys.Down(KeyBindings.Seat)) { Screen.Confirm(); if (Screen.Modal) Refresh(); else _open = null; }
            else if (Pressed(KeyCode.Escape, KeyCode.JoystickButton1) || keys.Down(KeyBindings.MenuBack) || keys.Down(KeyBindings.MenuOpen)) { Screen.Close(); _open = null; }
            _modalRefresh -= dt;
            if (_open.HasValue && _modalRefresh <= 0f) { _modalRefresh = 0.25f; Refresh(); }
        }

        string InfoText()
        {
            var bus = State.SelectedBus; var route = State.SelectedRoute;
            var lines = new List<string>
            {
                T("depot.title"),
                T("depot.info.bus") + ": " + T(bus.NameKey) + (bus.Placeholder ? " (" + T("depot.placeholder.short") + ")" : ""),
                HostLevel > 0 ? string.Format(T("level.info.title"), HostLevel)
                    : T("depot.info.route") + ": " + T(route.NameKey) + " · " + string.Format(T(route.InfoKey), route.Stops, Mathf.RoundToInt(route.LengthM)),
            };
            // a contract chosen alone is not driven in a session, so a session's depot does not announce it
            if (HostLevel == 0 && Game.ContractsOpen && Game.SelectedContract != null) lines.Add(T("contract.depot"));
            if (State.Count > 1) lines.Add(string.Format(T("depot.crew.ready"), State.ReadyCount, State.Count));
            // nobody's choices have arrived: the host is still on the results page (or the first update is on its way)
            if (Link != null && State.Count == 0) lines.Add(T("menu.results.wait_host"));
            lines.Add(Checklist());
            lines.Add(T("depot.hint"));
            return string.Join("\n", lines);
        }

        public static DepotTask TaskOf(DepotSpotKind kind) =>
            kind == DepotSpotKind.Supplies ? DepotTask.Supplies : kind == DepotSpotKind.Charger ? DepotTask.Battery : DepotTask.None;

        static DepotSpotKind SpotOfTask(DepotTask job) => job == DepotTask.Fuel ? DepotSpotKind.Fuel : job == DepotTask.Supplies ? DepotSpotKind.Supplies : DepotSpotKind.Charger;

        static string JobKey(DepotTask job) => job == DepotTask.Fuel ? "depot.job.fuel" : job == DepotTask.Supplies ? "depot.job.supplies" : "depot.job.battery";

        /// <summary>The job being done just now, or none.</summary>
        public DepotTask Job => _job;

        // a job goes on while its worker stands at it; walking away drops it
        void TickJob(float dt)
        {
            if (_job == DepotTask.None) return;
            var spot = World.SpotOf(SpotOfTask(_job));
            float dx = _local.X - spot.X, dz = _local.Z - spot.Z;
            if (dx * dx + dz * dz > spot.Radius * spot.Radius) { _job = DepotTask.None; return; }
            _jobLeft -= dt;
            if (_jobLeft > 0f) return;
            if (Link != null) Link.AskPrepare(_job); else State.Prepare(Me, _job);
            _job = DepotTask.None;
        }

        string Prompt(DepotSpotKind kind)
        {
            var job = TaskOf(kind);
            if (job != DepotTask.None)
            {
                if ((State.Prepared & job) != 0) return T(JobKey(job)) + ": " + T("depot.job.ready");
                if (_job == job) return T(JobKey(job)) + "  " + Mathf.RoundToInt(100f * (1f - _jobLeft / JobSeconds)) + " %";
            }
            return "[" + KeyBindings.KeyName(KeyBindings.Active.Primary(KeyBindings.Seat)) + "]  " + T(PromptKey(kind));
        }

        string Checklist()
        {
            var parts = new List<string>();
            foreach (var job in new[] { DepotTask.Supplies, DepotTask.Battery })
                parts.Add(T(JobKey(job)) + ": " + T((State.Prepared & job) != 0 ? "depot.job.ready" : "depot.job.open"));
            return string.Join("\n", parts);
        }

        static string PromptKey(DepotSpotKind kind)
        {
            switch (kind)
            {
                case DepotSpotKind.RouteBoard: return "depot.prompt.route";
                case DepotSpotKind.BusBay: return "depot.prompt.bus";
                case DepotSpotKind.CrewBoard: return "depot.prompt.crew";
                case DepotSpotKind.Fuel: return "depot.prompt.fuel_info";
                case DepotSpotKind.Supplies: return "depot.prompt.supplies";
                case DepotSpotKind.Charger: return "depot.prompt.charger";
                default: return "depot.prompt.dispatch";
            }
        }

        // ------------------------------------------------------------ the lists
        /// <summary>Press the use key at a place (the keys, a test, or a click).</summary>
        public void Open(DepotSpotKind kind)
        {
            if (!Active) return;
            if (kind == DepotSpotKind.RouteBoard && HostLevel > 0) { Game.Menu.OpenLevelsOverDepot(); return; }      // levels set the road
            if (kind == DepotSpotKind.Fuel)
            {
                var chosen = State.SelectedBus;
                int percent = Mathf.FloorToInt(Game.Tanks.Get(chosen.Id, TerribleTransit.Stations.FuelTable.StartPercent));
                Screen.Say(State.IsHost(Me) ? string.Format(T("depot.fuel.info"), percent) : T("depot.fuel.info_guest"), 8f);
                return;
            }
            var job = TaskOf(kind);
            if (job != DepotTask.None)
            {
                if ((State.Prepared & job) != 0) { Screen.Say(T("depot.job.done_already"), 3f); return; }
                if (_job != job) { _job = job; _jobLeft = JobSeconds; }
                return;
            }
            if (kind == DepotSpotKind.CrewBoard)
            {
                if (Game.Net.Session == null) { Screen.Say(T("depot.crew.solo"), 5f); return; }
                Game.Menu.OpenOverDepot(); return;
            }
            _open = kind; _repairing = false; _modalRefresh = 0.25f; Refresh(true);
        }

        void Refresh(bool fresh = false)
        {
            if (!_open.HasValue) return;
            bool host = State.IsHost(Me);
            var items = new List<DepotScreen.Item>();
            string heading, footer = T("depot.close_hint");
            switch (_open.Value)
            {
                case DepotSpotKind.RouteBoard:
                    heading = T("depot.head.route");
                    // K08: a demo picks no line, its levels drive their own routes
                    for (int i = 0; Game.DemoAllows(DemoFeature.RouteSelect) && i < State.Routes.Count; i++)
                    {
                        int at = i; var r = State.Routes[i];
                        items.Add(new DepotScreen.Item
                        {
                            Label = T(r.NameKey) + (State.Route == i ? "   " + T("depot.chosen") : ""),
                            Detail = T(r.NoteKey) + "\n\n" + string.Format(T(r.InfoKey), r.Stops, Mathf.RoundToInt(r.LengthM)) + (host ? "" : "\n\n" + T("depot.host_only")),
                            Chosen = State.Route == i, Do = () => Choose(() => { if (!State.SelectRoute(Me, at)) return false; Game.ClearContract(); return true; })
                        });
                    }
                    if (host && Game.LevelsOn) items.Add(new DepotScreen.Item { Label = T("menu.title.levels"), Detail = Game.AllLevelsOpen ? string.Format(T("level.info.progress"), Game.Progress.PassedCount, Game.LevelCount, Game.Progress.Cash) : T("level.free.note"), Do = () => { Game.Menu.OpenLevelsOverDepot(); return true; } });
                    if (items.Count == 0) items.Add(new DepotScreen.Item { Label = T("depot.close"), Detail = "", Do = () => true });
                    break;
                case DepotSpotKind.BusBay:
                    if (_repairing && host) { heading = T("depot.repair.head"); RepairItems(items); break; }
                    heading = T("depot.head.bus");
                    for (int i = 0; i < State.Buses.Count; i++)
                    {
                        if (!Game.BusListed(i)) continue;
                        int at = i; var b = State.Buses[i];
                        string tag = Game.BusTag(i), shop = Game.GarageSummary();
                        items.Add(new DepotScreen.Item
                        {
                            Label = T(b.NameKey) + (b.Placeholder ? " *" : "") + (State.Bus == i ? "   " + T("depot.chosen") : tag.Length > 0 ? "   " + tag : ""),
                            Detail = T(b.NoteKey) + (b.Placeholder ? "\n\n" + T("depot.placeholder.long") : "") + (shop.Length > 0 ? "\n\n" + shop : "") + (host ? "" : "\n\n" + T("depot.host_only")),
                            Chosen = State.Bus == i, Do = () =>
                            {
                                // only the host buys; a client is told so by Choose
                                string refused = State.IsHost(Me) ? Game.TryTakeBus(at) : null;
                                if (refused != null) { Screen.Say(refused); Game.Audio?.PlayAction("sfx.ui.menu.denied"); return false; }
                                return Choose(() => State.SelectBus(Me, at));
                            }
                        });
                    }
                    var bent = host ? Game.BodyOf(State.Bus) : null;
                    if (bent != null && bent.Any)
                        items.Add(new DepotScreen.Item
                        {
                            Label = string.Format(T("depot.repair.open"), bent.Price), Detail = T(State.Buses[State.Bus].NameKey) + "\n\n" + Game.WalletLine(),
                            Do = () => { ShowRepairs(true); return false; }
                        });
                    break;
                default:
                    heading = T("depot.head.dispatch");
                    if (host) items.Add(new DepotScreen.Item { Label = T("depot.start"), Detail = CrewText(), Enabled = State.CanStart, Do = () => { StartShift(); return false; } });
                    else
                    {
                        bool ready = State.IsReady(Me);
                        items.Add(new DepotScreen.Item { Label = T(ready ? "depot.unready" : "depot.ready"), Detail = CrewText(), Chosen = ready, Do = () => { Link?.AskReady(!ready); if (Link == null) State.SetReady(Me, !ready); return false; } });
                    }
                    items.Add(new DepotScreen.Item { Label = T("depot.close"), Detail = CrewText(), Do = () => true });
                    break;
            }
            Screen.Open(heading, footer, items);
        }

        // the workshop: the dearest parts one by one, everything at once, and the way back
        void RepairItems(List<DepotScreen.Item> items)
        {
            const int MostParts = 6;
            int bus = State.Bus;
            var body = Game.BodyOf(bus);
            var parts = new List<BusZone>();
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) if (body.Level((BusZone)i) > 0) parts.Add((BusZone)i);
            parts.Sort((a, b) => BusBodyDamage.PriceOf(b, body.Points(b)).CompareTo(BusBodyDamage.PriceOf(a, body.Points(a))));
            string about = T(State.Buses[bus].NameKey) + "\n\n" + Game.WalletLine();
            for (int i = 0; i < parts.Count && i < MostParts; i++)
            {
                var zone = parts[i];
                string name = Capital(T(DemoGame.ZoneKey(zone)));
                items.Add(new DepotScreen.Item
                {
                    Label = string.Format(T("depot.repair.item"), name, T("crash.level." + body.Level(zone)), BusBodyDamage.PriceOf(zone, body.Points(zone))),
                    Detail = about, Do = () => Mend(bus, zone, name)
                });
            }
            if (parts.Count > 0) items.Add(new DepotScreen.Item { Label = string.Format(T("depot.repair.all"), body.Price), Detail = about, Do = () => Mend(bus, null, T("depot.repair.head")) });
            items.Add(new DepotScreen.Item { Label = T("depot.repair.back"), Detail = about, Do = () => { ShowRepairs(false); return false; } });
        }

        static string Capital(string words) => words.Length == 0 ? words : char.ToUpper(words[0]) + words.Substring(1);

        // opened afresh, so that the focus starts at the top
        void ShowRepairs(bool repairs) { _repairing = repairs; Screen.Close(); Refresh(); }

        bool Mend(int bus, BusZone? zone, string name)
        {
            if (Game.RepairBody(bus, zone)) Screen.Say(string.Format(T("crash.fixed"), name));
            else { Screen.Say(T("crash.no_money")); Game.Audio?.PlayAction("sfx.ui.menu.denied"); }
            return false;       // the list stays open
        }

        bool Choose(Func<bool> select)
        {
            if (!select()) Screen.Say(T("depot.host_only")); else Refresh();
            return false;       // the list stays open so the result can be seen
        }

        string CrewText()
        {
            var lines = new List<string> { string.Format(T("depot.crew.ready"), State.ReadyCount, State.Count), "" };
            foreach (var id in State.Players)
                lines.Add(NameOf(id) + "  -  " + (State.IsHost(id) ? T("menu.lobby.host") : T(State.IsReady(id) ? "menu.lobby.is_ready" : "menu.lobby.waiting")));
            lines.Add(""); lines.Add(Checklist());
            lines.Add(""); lines.Add(T(WhyKey(State.Check)));
            return string.Join("\n", lines);
        }

        // ------------------------------------------------------------ people
        void UpdateFigures(float dt)
        {
            var cam = Game.Camera;
            Show(Me, _local.X, _local.Z, _local.Yaw, _local.Moving, true, dt, cam);
            if (Link != null)
            {
                foreach (var pair in Link.Others) Show(pair.Key, pair.Value.X, pair.Value.Z, pair.Value.Yaw, pair.Value.Moving, false, dt, cam);
                _gone.Clear();
                foreach (var id in _figures.Keys) if (id != Me && !Link.Others.ContainsKey(id)) _gone.Add(id);
                foreach (var id in _gone) { if (_figures[id].Root != null) Destroy(_figures[id].Root.gameObject); _figures.Remove(id); }
            }
        }

        void Show(ulong id, float x, float z, float yaw, bool moving, bool mine, float dt, Camera cam)
        {
            if (!_figures.TryGetValue(id, out var f) || f.Root == null) _figures[id] = f = MakeFigure(id, x, z, yaw);
            var target = new Vector3(x, DepotHall.Floor, z);
            bool ownEyes = mine && Game.FirstPerson && !FreeCamera;      // your own head and name are not in your eyes
            f.Root.gameObject.GetComponentInChildren<FigureRig>(true).HeadHidden = ownEyes;
            f.Body.transform.localPosition = ownEyes ? new Vector3(0f, 0f, -FigureRig.EyesBack) : Vector3.zero;
            if (f.Tag.gameObject.activeSelf == ownEyes) f.Tag.gameObject.SetActive(!ownEyes);
            f.Root.position = mine || (target - f.Root.position).sqrMagnitude > 25f ? target : Vector3.Lerp(f.Root.position, target, 1f - Mathf.Exp(-14f * dt));
            f.Root.rotation = ownEyes ? Quaternion.Euler(0f, yaw, 0f) : Quaternion.Slerp(f.Root.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-14f * dt));
            f.Body.Tick(dt); f.Body.Set(moving ? PassengerPose.walk : PassengerPose.idle);
            // the hall is crossed at a jog: the walk clip plays faster, capped before it looks frantic
            if (moving && f.Body.Animator != null) { f.Body.Stride(DepotWorld.WalkSpeed); f.Body.Animator.speed = Mathf.Min(2f, f.Body.Animator.speed); }
            if (cam != null) f.Tag.transform.rotation = cam.transform.rotation;
            string name = NameOf(id); if (f.Tag.text != name) f.Tag.text = name;
        }

        Figure MakeFigure(ulong id, float x, float z, float yaw)
        {
            var root = new GameObject("Crew" + id).transform; root.SetParent(transform, false);
            root.position = new Vector3(x, DepotHall.Floor, z); root.rotation = Quaternion.Euler(0f, yaw, 0f);
            var prefabs = Game.PassengerPrefabs; var model = CrewFigures.ModelOf(Game.CrewPrefabs, id);
            if (model == null) model = prefabs[(int)(id % (ulong)prefabs.Length)];
            var body = RouteScenery.Spawn(model, root.position, root.rotation, root).GetComponent<PassengerFigure>();
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.Dress((int)(id % 4)); body.gameObject.AddComponent<FigureRig>();
            body.Live(TerribleTransit.Passengers.PassengerManner.For((int)(id & 0x7fffffff), null), (int)(id & 0x7fffffff), ofTheCrew: true);      // not in step with each other
            var tag = new GameObject("Name").AddComponent<TextMesh>(); tag.transform.SetParent(root, false); tag.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center; tag.fontSize = 48; tag.characterSize = 0.05f; tag.fontStyle = FontStyle.Bold;
            uint c = ShiftHud.RoleColours[(int)(id % (ulong)ShiftHud.RoleColours.Length)];
            tag.color = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
            var font = UiFonts.Current; tag.font = font; tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return new Figure { Root = root, Body = body, Tag = tag };
        }

        // ------------------------------------------------------------ camera
        public const float LevelPitch = 4f, ChaseBack = 6f, ChaseHeight = 3.4f, CameraWallMargin = 0.5f;

        /// <summary>Mouse look (first person, walking): captured cursor or the right button, pitch clamped like the shift's.</summary>
        void Look()
        {
            if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
            {
                _lookYaw += Input.GetAxis("Mouse X") * 4f;
                _lookPitch -= Input.GetAxis("Mouse Y") * 3f;
            }
            _lookPitch = Mathf.Clamp(_lookPitch, -DemoGame.PitchLimit, DemoGame.PitchLimit);
            _lookYaw = Mathf.Repeat(_lookYaw + 180f, 360f) - 180f;
        }

        /// <summary>The eye of the walking figure.</summary>
        public Vector3 EyePosition => new Vector3(_local.X, DepotHall.Floor + DepotHall.EyeHeight, _local.Z);

        /// <summary>Third person: behind the figure (south, the view of the bays), pulled in before a wall or an obstacle, under the roof.</summary>
        Vector3 ChasePoint()
        {
            float x = _local.X, z = _local.Z, bx = x, bz = z;
            for (int i = 1; i <= 12; i++)
            {
                float tz = z - ChaseBack * i / 12f;
                if (!World.InsideWalls(x, tz, CameraWallMargin) || World.InObstacle(x, tz, 0.2f)) break;
                bz = tz;
            }
            return new Vector3(bx, Mathf.Min(DepotHall.Floor + ChaseHeight, DepotHall.Floor + DepotHall.Ceiling - 0.8f), bz);
        }

        void SnapCamera() => PlaceCamera(0f, true);

        void PlaceCamera(float dt, bool snap)
        {
            var cam = Game.Camera; if (cam == null) return;
            if (Game.FirstPerson)
            {
                cam.transform.SetPositionAndRotation(EyePosition, Quaternion.Euler(_lookPitch, _lookYaw, 0f));
                cam.nearClipPlane = DemoGame.FirstPersonNear; cam.fieldOfView = DemoGame.FirstPersonFov;
                return;
            }
            var want = ChasePoint();
            var at = snap ? want : Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-6f * dt));
            // the lerp runs between points inside, but keep it inside walls and roof whatever happened before (a teleport, a free camera)
            at.x = Mathf.Clamp(at.x, World.MinX + CameraWallMargin, World.MaxX - CameraWallMargin);
            at.z = Mathf.Clamp(at.z, World.MinZ + CameraWallMargin, World.MaxZ - CameraWallMargin);
            at.y = Mathf.Clamp(at.y, DepotHall.Floor + 0.5f, DepotHall.Floor + DepotHall.Ceiling - 0.8f);
            cam.transform.position = at;
            cam.transform.LookAt(new Vector3(_local.X, DepotHall.Floor + 1.2f, _local.Z + 3f));
            cam.nearClipPlane = DemoGame.ChaseNear; cam.fieldOfView = DemoGame.ChaseFov;
        }

        void LateUpdate()
        {
            if (!Active || Game.Camera == null || FreeCamera) return;
            PlaceCamera(Time.deltaTime, false);
        }

        // ------------------------------------------------------------ test and capture hooks
        /// <summary>Stand at a place (tests and screenshots).</summary>
        public void StandAt(DepotSpotKind kind, float dx = 0f, float dz = 0f)
        {
            var s = World.SpotOf(kind); _local.X = s.X + dx; _local.Z = s.Z + dz; _local.Moving = false;
            _lookYaw = s.Facing; _lookPitch = 12f; _local.Yaw = s.Facing; SnapCamera();
        }

        public void Teleport(float x, float z) { _local.X = x; _local.Z = z; _local.Moving = false; SnapCamera(); }
    }
}
