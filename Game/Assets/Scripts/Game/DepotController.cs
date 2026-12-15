using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Net;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The depot before a shift (G08, prototype): the crew walks about the generated "Vozovna" yard, the host chooses the bus at the
    /// bay and the line at the route board, everybody says they are ready at the dispatcher, and the host starts the shift. Alone it is
    /// the same yard with one person, who is ready by being the host. The choice lives in DepotState (host authoritative, carried by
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
        /// <summary>A list is open, or the main menu is over the yard: the player does not walk.</summary>
        public bool Walking => Active && !Screen.Modal && (Game.Menu == null || Game.Menu.DepotWalking);

        LocalizationService _loc; DepotBody _local;
        Transform _root, _bayBus; TextMesh _routeText, _busText, _dispatchText, _crewText;
        readonly Dictionary<ulong, Figure> _figures = new Dictionary<ulong, Figure>();
        readonly List<ulong> _gone = new List<ulong>();
        MaterialPropertyBlock _block;       // made in Init: a native object cannot be created in a MonoBehaviour's field initializer
        int _shownVersion = -1; float _modalRefresh, _infoTimer; DepotSpotKind? _open;
        Vector3 _camVelocity;
        const float BoardTextSize = 0.22f;

        sealed class Figure { public Transform Root; public PassengerFigure Body; public TextMesh Tag; public Vector3 Target; public float Yaw; public bool Moving; }

        public void Init(DemoGame game, LocalizationService loc)
        {
            Game = game; _loc = loc;
            _block = new MaterialPropertyBlock();
            var args = Environment.GetCommandLineArgs();
            bool unattended = Application.isBatchMode || args.Any(a => a.StartsWith("-tt"));
            Enabled = !unattended || args.Contains("-ttDepot");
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
        }

        /// <summary>The session reached its lobby: everybody stands in the yard. The host's roster is the depot's roster.</summary>
        public void EnterSession(SessionService session)
        {
            if (!Enabled || session == null || Active) return;
            Begin(session.LocalPlayer.Value);
            Link = new DepotLink(session, State, World);
            if (session.IsHost) { State.Add(Me, true); }
        }

        void Begin(ulong me)
        {
            if (Active) Exit();
            Me = me;
            State = new DepotState(DepotCatalog.Buses, Game.Catalog);
            BuildScene();
            var spawn = World.Spawn(0);
            _local = new DepotBody { X = spawn.x, Z = spawn.z, Yaw = 0f };
            Active = true; _root.gameObject.SetActive(true);
            Game.EnterDepotView();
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
            Game.LeaveDepotView();
        }

        /// <summary>Start from the dispatcher: the host starts the session's shift, alone it simply begins.</summary>
        public bool StartShift()
        {
            if (!Active) return false;
            if (!State.CanStart) { Screen.Say(T(WhyKey(State.Check))); return false; }
            if (Game.Net.Session != null) return Game.Net.StartShift();
            Game.ApplySelection(State.Bus, State.Route);
            Exit();
            Game.Restart();
            return true;
        }

        public static string WhyKey(StartCheck check)
        {
            switch (check)
            {
                case StartCheck.NotReady: return "depot.why.not_ready";
                case StartCheck.NoHost: return "depot.why.no_host";
                case StartCheck.NoChoice: return "depot.why.no_choice";
                default: return "depot.why.ok";
            }
        }

        // ------------------------------------------------------------ the yard
        void BuildScene()
        {
            if (_root != null) return;
            World = BuildWorld(Game.City);
            _root = new GameObject("DepotYard").transform; _root.SetParent(transform, false);
            float cx = World.CentreX, z0 = World.MinZ, y = 0.12f;
            var paint = new Color(0.98f, 0.78f, 0.22f); var steel = new Color(0.30f, 0.34f, 0.38f); var board = new Color(0.10f, 0.20f, 0.27f);

            // the gate sign: the first thing everybody sees
            Cube("GatePostL", new Vector3(cx - 8.5f, 4.2f, z0 + 1.8f), new Vector3(0.4f, 8.4f, 0.4f), steel);
            Cube("GatePostR", new Vector3(cx + 8.5f, 4.2f, z0 + 1.8f), new Vector3(0.4f, 8.4f, 0.4f), steel);
            Cube("GateBoard", new Vector3(cx, 8.4f, z0 + 1.8f), new Vector3(17.4f, 1.7f, 0.3f), board);
            Sign(new Vector3(cx, 8.4f, z0 + 1.6f), T("depot.title"), 0.3f, paint);

            // route board
            float bx = cx - 24f, bz = z0 + 16f;
            Cube("BoardPostA", new Vector3(bx - 1.5f, 1.4f, bz), new Vector3(0.18f, 2.8f, 0.18f), steel);
            Cube("BoardPostB", new Vector3(bx + 1.5f, 1.4f, bz), new Vector3(0.18f, 2.8f, 0.18f), steel);
            Cube("RouteBoard", new Vector3(bx, 2.3f, bz), new Vector3(3.6f, 1.7f, 0.14f), board);
            _routeText = Sign(new Vector3(bx, 2.3f, bz - 0.12f), "", BoardTextSize, Color.white);

            // bus bay: painted outline and the chosen bus
            float yx = cx + 6f, yz = z0 + 17f;
            Cube("BayFront", new Vector3(yx, y, yz - 2.4f), new Vector3(14f, 0.03f, 0.18f), paint);
            Cube("BayBack", new Vector3(yx, y, yz + 2.4f), new Vector3(14f, 0.03f, 0.18f), paint);
            Cube("BayLeft", new Vector3(yx - 7f, y, yz), new Vector3(0.18f, 0.03f, 4.8f), paint);
            Cube("BayRight", new Vector3(yx + 7f, y, yz), new Vector3(0.18f, 0.03f, 4.8f), paint);
            Cube("BaySignPost", new Vector3(yx - 9f, 1.2f, z0 + 14f), new Vector3(0.14f, 2.4f, 0.14f), steel);
            Cube("BaySign", new Vector3(yx - 9f, 2.6f, z0 + 14f), new Vector3(4.2f, 1.1f, 0.12f), board);
            _busText = Sign(new Vector3(yx - 9f, 2.6f, z0 + 13.88f), "", 0.15f, Color.white);
            if (Game.BusPrefab != null)
            {
                var bus = RouteScenery.Spawn(Game.BusPrefab, new Vector3(yx, y, yz), Quaternion.Euler(0f, 90f, 0f), _root);
                _bayBus = bus.transform;
            }

            // crew board
            float kx = cx + 26f, kz = z0 + 16f;
            Cube("CrewPostA", new Vector3(kx - 1.5f, 1.4f, kz), new Vector3(0.18f, 2.8f, 0.18f), steel);
            Cube("CrewPostB", new Vector3(kx + 1.5f, 1.4f, kz), new Vector3(0.18f, 2.8f, 0.18f), steel);
            Cube("CrewBoard", new Vector3(kx, 2.3f, kz), new Vector3(3.6f, 1.7f, 0.14f), board);
            _crewText = Sign(new Vector3(kx, 2.3f, kz - 0.12f), "", BoardTextSize, Color.white);

            // dispatcher
            float dx = cx + 40f, dz = z0 + 16f;
            Cube("Kiosk", new Vector3(dx, 0.9f, dz), new Vector3(1.8f, 1.8f, 1.2f), steel);
            Cube("KioskScreen", new Vector3(dx, 1.45f, dz - 0.62f), new Vector3(1.5f, 0.8f, 0.05f), board);
            _dispatchText = Sign(new Vector3(dx, 1.45f, dz - 0.67f), "", 0.12f, Color.white);
            Cube("KioskRoof", new Vector3(dx, 2.0f, dz), new Vector3(2.2f, 0.12f, 1.6f), paint);
            _root.gameObject.SetActive(false);
        }

        /// <summary>The yard from the city's Vozovna zone: its outline, and its buses, shed and office as things to walk around.</summary>
        static DepotWorld BuildWorld(CityWorld city)
        {
            var plan = city != null ? city.Plan : null;
            var zone = plan?.Zones.FirstOrDefault(z => z.Kind == ZoneKind.BusDepot);
            if (zone == null) return DepotWorld.Vozovna();
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in zone.Outline) { x0 = Mathf.Min(x0, (float)p.X); x1 = Mathf.Max(x1, (float)p.X); z0 = Mathf.Min(z0, (float)p.Z); z1 = Mathf.Max(z1, (float)p.Z); }
            var world = DepotWorld.Layout(new DepotWorld(x0, z0, x1, z1));
            world.TrimTo(zone.Outline.Select(p => ((float)p.X, (float)p.Z)).ToList());
            foreach (var item in Hubs.Plan(plan))
            {
                if (item.Kind != Hubs.Bus && item.Kind != Hubs.DepotShed && item.Kind != Hubs.Office) continue;
                if (!zone.Contains(item.At)) continue;
                bool turned = Mathf.Abs(Mathf.Repeat((float)item.Yaw, 180f) - 90f) < 1f;
                world.AddBox((float)item.At.X, (float)item.At.Z, (float)(turned ? item.D : item.W), (float)(turned ? item.W : item.D));
            }
            return world;
        }

        Transform Cube(string name, Vector3 centre, Vector3 size, Color colour)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            var collider = g.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            g.transform.SetParent(_root, false); g.transform.position = centre; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>(); if (Game.RoadMaterial != null) r.sharedMaterial = Game.RoadMaterial;
            _block.Clear(); _block.SetColor("_BaseColor", colour); _block.SetColor("_Color", colour); r.SetPropertyBlock(_block);
            return g.transform;
        }

        TextMesh Sign(Vector3 at, string text, float size, Color colour)
        {
            var t = new GameObject("Text").AddComponent<TextMesh>(); t.transform.SetParent(_root, false); t.transform.position = at;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.fontSize = 64; t.characterSize = size; t.fontStyle = FontStyle.Bold; t.color = colour; t.text = text;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        void RefreshBoards()
        {
            if (_routeText == null) return;
            var route = State.SelectedRoute; var bus = State.SelectedBus;
            _routeText.text = T("depot.board.route") + "\n" + T(route.NameKey) + "\n" + string.Format(T("depot.route.info"), route.Stops, Mathf.RoundToInt(route.LengthM));
            _busText.text = T(bus.NameKey) + (bus.Placeholder ? "\n" + T("depot.placeholder") : "");
            _crewText.text = T("depot.board.crew") + "\n" + T("depot.board.crew2");
            _dispatchText.text = T("depot.board.dispatch") + "\n" + string.Format(T("depot.crew.ready"), State.ReadyCount, State.Count);
            if (_bayBus != null) _bayBus.localScale = new Vector3(1f, 1f, bus.BodyScaleZ);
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
                Vector2 move = MoveSource != null ? MoveSource() : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                _local = World.Step(_local, move.x, move.y, dt);
            }
            else if (_local.Moving) _local.Moving = false;
            Link?.Tick(dt, _local);
            UpdateFigures(dt);
            if (menuUp) return;

            Screen.Tick(dt);
            if (World.TryNearest(_local.X, _local.Z, out var spot)) Near = spot; else Near = null;
            Screen.SetPrompt(Near.HasValue && Walking ? "[E]  " + T(PromptKey(Near.Value.Kind)) : null);

            if (Screen.Modal) { ModalKeys(dt); }
            else
            {
                if (Near.HasValue && Walking && Pressed(KeyCode.E, KeyCode.Return, KeyCode.JoystickButton0)) Open(Near.Value.Kind);
                else if (Walking && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton7))) Game.Menu.OpenOverDepot();
            }
            _infoTimer -= Time.unscaledDeltaTime;
            if (_infoTimer <= 0f) { _infoTimer = 0.2f; Screen.SetInfo(InfoText()); }
        }

        static bool Pressed(params KeyCode[] keys) { foreach (var k in keys) if (Input.GetKeyDown(k)) return true; return false; }

        float _axisHeld;
        void ModalKeys(float dt)
        {
            float v = Input.GetAxisRaw("Vertical");
            bool up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W), down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            if (Mathf.Abs(v) > 0.6f) { if (_axisHeld == 0f) { if (v > 0) up = true; else down = true; } _axisHeld = v; } else _axisHeld = 0f;
            if (up) Screen.Move(-1);
            if (down) Screen.Move(1);
            if (Pressed(KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.E, KeyCode.JoystickButton0)) { Screen.Confirm(); Refresh(); }
            else if (Pressed(KeyCode.Escape, KeyCode.Backspace, KeyCode.JoystickButton1, KeyCode.N)) { Screen.Close(); _open = null; }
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
                T("depot.info.route") + ": " + T(route.NameKey) + " · " + string.Format(T("depot.route.info"), route.Stops, Mathf.RoundToInt(route.LengthM)),
            };
            if (State.Count > 1) lines.Add(string.Format(T("depot.crew.ready"), State.ReadyCount, State.Count));
            lines.Add(T("depot.hint"));
            return string.Join("\n", lines);
        }

        static string PromptKey(DepotSpotKind kind)
        {
            switch (kind)
            {
                case DepotSpotKind.RouteBoard: return "depot.prompt.route";
                case DepotSpotKind.BusBay: return "depot.prompt.bus";
                case DepotSpotKind.CrewBoard: return "depot.prompt.crew";
                default: return "depot.prompt.dispatch";
            }
        }

        // ------------------------------------------------------------ the lists
        /// <summary>Press the use key at a place (the keys, a test, or a click).</summary>
        public void Open(DepotSpotKind kind)
        {
            if (!Active) return;
            if (kind == DepotSpotKind.CrewBoard)
            {
                if (Game.Net.Session == null) { Screen.Say(T("depot.crew.solo"), 5f); return; }
                Game.Menu.OpenOverDepot(); return;
            }
            _open = kind; _modalRefresh = 0.25f; Refresh(true);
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
                    for (int i = 0; i < State.Routes.Count; i++)
                    {
                        int at = i; var r = State.Routes[i];
                        items.Add(new DepotScreen.Item
                        {
                            Label = T(r.NameKey) + (State.Route == i ? "   " + T("depot.chosen") : ""),
                            Detail = T(r.NoteKey) + "\n\n" + string.Format(T("depot.route.info"), r.Stops, Mathf.RoundToInt(r.LengthM)) + (host ? "" : "\n\n" + T("depot.host_only")),
                            Chosen = State.Route == i, Do = () => Choose(() => State.SelectRoute(Me, at))
                        });
                    }
                    break;
                case DepotSpotKind.BusBay:
                    heading = T("depot.head.bus");
                    for (int i = 0; i < State.Buses.Count; i++)
                    {
                        int at = i; var b = State.Buses[i];
                        items.Add(new DepotScreen.Item
                        {
                            Label = T(b.NameKey) + (b.Placeholder ? " *" : "") + (State.Bus == i ? "   " + T("depot.chosen") : ""),
                            Detail = T(b.NoteKey) + (b.Placeholder ? "\n\n" + T("depot.placeholder.long") : "") + (host ? "" : "\n\n" + T("depot.host_only")),
                            Chosen = State.Bus == i, Do = () => Choose(() => State.SelectBus(Me, at))
                        });
                    }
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
            if (cam != null && Walking && !FreeCamera) FollowCamera(dt, false);
        }

        void Show(ulong id, float x, float z, float yaw, bool moving, bool mine, float dt, Camera cam)
        {
            if (!_figures.TryGetValue(id, out var f) || f.Root == null) _figures[id] = f = MakeFigure(id, x, z, yaw);
            var target = new Vector3(x, 0.12f, z);
            f.Root.position = mine || (target - f.Root.position).sqrMagnitude > 25f ? target : Vector3.Lerp(f.Root.position, target, 1f - Mathf.Exp(-14f * dt));
            f.Root.rotation = Quaternion.Slerp(f.Root.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-14f * dt));
            f.Body.Tick(dt); f.Body.Set(moving ? PassengerPose.walk : PassengerPose.idle);
            if (cam != null) f.Tag.transform.rotation = cam.transform.rotation;
            string name = NameOf(id); if (f.Tag.text != name) f.Tag.text = name;
        }

        Figure MakeFigure(ulong id, float x, float z, float yaw)
        {
            var root = new GameObject("Crew" + id).transform; root.SetParent(transform, false);
            root.position = new Vector3(x, 0.12f, z); root.rotation = Quaternion.Euler(0f, yaw, 0f);
            var prefabs = Game.PassengerPrefabs; var model = prefabs[(int)(id % (ulong)prefabs.Length)];
            var body = RouteScenery.Spawn(model, root.position, root.rotation, root).GetComponent<PassengerFigure>();
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.Dress((int)(id % 4));
            var tag = new GameObject("Name").AddComponent<TextMesh>(); tag.transform.SetParent(root, false); tag.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center; tag.fontSize = 48; tag.characterSize = 0.05f; tag.fontStyle = FontStyle.Bold;
            uint c = ShiftHud.RoleColours[(int)(id % (ulong)ShiftHud.RoleColours.Length)];
            tag.color = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tag.font = font; tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return new Figure { Root = root, Body = body, Tag = tag };
        }

        // ------------------------------------------------------------ camera
        Vector3 WantedCamera() => new Vector3(_local.X, 9.5f, _local.Z - 12f);

        void SnapCamera()
        {
            var cam = Game.Camera; if (cam == null) return;
            cam.transform.position = WantedCamera(); cam.transform.LookAt(new Vector3(_local.X, 1f, _local.Z + 4f));
        }

        void FollowCamera(float dt, bool snap)
        {
            var cam = Game.Camera; if (cam == null) return;
            var want = WantedCamera();
            cam.transform.position = snap ? want : Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-6f * dt));
            cam.transform.LookAt(new Vector3(_local.X, 1f, _local.Z + 4f));
        }

        void LateUpdate()
        {
            if (!Active || Game.Camera == null || FreeCamera) return;
            if (!Walking) FollowCamera(Time.deltaTime, false);
            Game.Camera.nearClipPlane = 0.3f; Game.Camera.fieldOfView = 60f;
        }

        // ------------------------------------------------------------ test and capture hooks
        /// <summary>Stand at a place (tests and screenshots).</summary>
        public void StandAt(DepotSpotKind kind, float dx = 0f, float dz = 0f)
        {
            var s = World.SpotOf(kind); _local.X = s.X + dx; _local.Z = s.Z + dz; _local.Moving = false; SnapCamera();
        }

        public void Teleport(float x, float z) { _local.X = x; _local.Z = z; _local.Moving = false; SnapCamera(); }
    }
}
