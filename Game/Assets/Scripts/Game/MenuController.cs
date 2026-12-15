using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Net;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The visible menus: title, join, lobby with role choice, pause, settings and the connection screens. Which screen is
    /// shown and what its buttons do is MenuFlow (F02) and, in a session, SessionMenuBridge (A02); this class draws them,
    /// feeds them keyboard, gamepad and mouse, and carries out what only the game can do.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public MenuFlow Flow { get; private set; }
        public SessionMenuBridge Bridge { get; private set; }
        /// <summary>The menu over a running shift (Esc).</summary>
        public bool Paused { get; private set; }
        /// <summary>A menu is on screen.</summary>
        public bool Open => !DepotWalking && (Flow.Current != Screen.InShift || Paused);
        /// <summary>The player is walking about the depot (G08) and no menu is over it.</summary>
        public bool DepotWalking => _game != null && _game.InDepot && !_depotMenu;
        bool _depotMenu;
        /// <summary>Open the menu over the depot: the pause menu alone, the lobby (crew board) in a session.</summary>
        public void OpenOverDepot()
        {
            if (!_game.InDepot) return;
            _depotMenu = true; _dirty = true;
            if (Flow.Current == Screen.InShift) { Paused = true; Flow.ShowFromSession(Screen.InShift); }
        }
        /// <summary>The shift itself is on screen (not a menu page), so its sounds may play.</summary>
        public bool OnShiftScreen => Flow.Current == Screen.InShift;
        /// <summary>Game keys are for the menu: it is open, or it was closed by a key press this very frame.</summary>
        public bool Blocking => Open || Time.frameCount == _closedFrame;
        public Canvas Canvas { get; private set; }
        public string Heading => _heading.text;
        public string Body => _body.text;

        DemoGame _game; LocalizationService _loc; UiInput _keys; MenuKeys _raw;
        RectTransform _panel; Text _heading, _body; InputField _name, _address; Text _nameLabel, _addressLabel;
        readonly List<Row> _rows = new List<Row>();
        int _closedFrame = -1; float _refresh; bool _froze, _unattended, _dirty = true;

        sealed class Row { public MenuFlow.Item Item; public GameObject Go; public Image Back, Mark; public Text Label, Number; }

        /// <summary>Keyboard and gamepad through the legacy input manager, as the menu's UiInput wants them.</summary>
        sealed class MenuKeys : IInputService
        {
            public bool Typing;
            public bool Pressed(string action, PlayerId player)
            {
                if (action == UiInput.ActionId(UiAction.Up)) return Typing ? Input.GetKey(KeyCode.UpArrow) : Input.GetAxisRaw("Vertical") > 0.5f;
                if (action == UiInput.ActionId(UiAction.Down)) return Typing ? Input.GetKey(KeyCode.DownArrow) : Input.GetAxisRaw("Vertical") < -0.5f;
                if (action == UiInput.ActionId(UiAction.Confirm)) return Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.JoystickButton0) || !Typing && Input.GetKey(KeyCode.Space);
                if (action == UiInput.ActionId(UiAction.Back)) return Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.JoystickButton1);
                return false;
            }
            public string GlyphFor(string action) => action;
        }

        public void Init(DemoGame game, LocalizationService loc)
        {
            _game = game; _loc = loc;
            _raw = new MenuKeys(); _keys = new UiInput(_raw, DemoGame.LocalPlayer);
            // automated runs (tests, network check, measurement) go straight into the game
            _unattended = Application.isBatchMode || Environment.GetCommandLineArgs().Any(a => a.StartsWith("-tt"));
            Flow = new MenuFlow();
            Shape();
            Flow.ScreenChanged += OnScreen;
            Flow.Command += OnCommand;
            _game.Net.Created += OnSession;
            _game.Net.Left += OnLeft;
            _game.Net.Closing += () => { Bridge?.Dispose(); Bridge = null; };
            _game.Net.Polled += () => Bridge?.Tick();
            Build();
            ApplySettings();
            if (_unattended) Flow.ShowFromSession(Screen.InShift);
        }

        void OnDestroy()
        {
            Bridge?.Dispose();
            if (_froze) Time.timeScale = 1f;
            if (Canvas != null) Destroy(Canvas.gameObject);
        }

        // ------------------------------------------------------------ what each screen offers in this build
        void Shape()
        {
            var s = _game.Settings;
            Flow.Define(Screen.Title,
                MenuFlow.A("solo", "menu.title.solo", () => { _game.Restart(); Paused = false; Flow.ShowFromSession(Screen.InShift); _game.Depot.EnterSolo(); }),
                MenuFlow.A("host", "menu.title.host", () => _game.Net.Host(NetPlay.LocalAddress(), NetPlay.DefaultPort, s.Name)),
                MenuFlow.I("join", "menu.title.join", Screen.Join),
                MenuFlow.I("settings", "menu.title.settings", Screen.Settings),
                MenuFlow.I("quit", "menu.title.quit", Screen.Quit));
            Flow.Define(Screen.Settings,
                MenuFlow.A("language", "menu.settings.language", () => Change(() => s.Language = s.EffectiveLanguage == "cs" ? "en" : "cs")),
                MenuFlow.A("fullscreen", "menu.settings.fullscreen", () => Change(() => s.Fullscreen = !s.Fullscreen)),
                MenuFlow.A("vsync", "menu.settings.vsync", () => Change(() => s.VSync = !s.VSync)),
                MenuFlow.I("audio", "menu.settings.audio", Screen.SettingsAudio),
                MenuFlow.I("controls", "menu.settings.controls", Screen.SettingsControls),
                MenuFlow.I("access", "menu.settings.accessibility", Screen.SettingsAccessibility),
                MenuFlow.Bk("back", "menu.common.back"));
            var volumes = new List<MenuFlow.Item>();
            for (int i = 0; i < VolumeKeys.Length - 1; i++)       // no voice chat row until voice exists
            {
                int bus = i;
                volumes.Add(MenuFlow.A("volume." + i, "menu.volume." + VolumeKeys[i], () => Change(() => s.Volumes[bus] = (s.Volumes[bus] + 1) % (GameSettings.VolumeSteps + 1))));
            }
            volumes.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.SettingsAudio, volumes.ToArray());
            Flow.Define(Screen.SettingsAccessibility,
                MenuFlow.A("scale", "menu.settings.text_size", () => Change(() => s.UiScale = (s.UiScale + 1) % GameSettings.UiScales.Length)),
                MenuFlow.A("camera", "menu.settings.steady_camera", () => Change(() => s.SteadyCamera = !s.SteadyCamera)),
                MenuFlow.Bk("back", "menu.common.back"));
            ShapeHostLost();
            ShapeShift(false, false);
        }

        /// <summary>Rejoin is offered only when the link was lost, not when the host left.</summary>
        void ShapeHostLost()
        {
            var items = new List<MenuFlow.Item>();
            if (_game.Net.CanRejoin) items.Add(MenuFlow.A("rejoin", "menu.hostlost.rejoin", () => { if (_game.Net.Rejoin()) Bridge?.ExpectJoin(); _dirty = true; }));
            items.Add(MenuFlow.Bk("leave", "menu.hostlost.leave"));
            Flow.Define(Screen.HostLost, items.ToArray());
        }

        void ShapeShift(bool networked, bool host)
        {
            var items = new List<MenuFlow.Item> { MenuFlow.A("resume", "menu.shift.resume", () => { Paused = false; _closedFrame = Time.frameCount; _dirty = true; }) };
            if (!networked) items.Add(MenuFlow.A("restart", "menu.shift.restart", () => { _game.Restart(); Paused = false; _closedFrame = Time.frameCount; _dirty = true; }));
            if (!networked && _game.Depot != null) items.Add(MenuFlow.A("depot", "menu.shift.depot", () => { Paused = false; _closedFrame = Time.frameCount; _dirty = true; _game.Depot.EnterSolo(); }));
            items.Add(MenuFlow.I("settings", "menu.title.settings", Screen.Settings));
            items.Add(MenuFlow.Bk("leave", "menu.shift.leave"));
            Flow.Define(Screen.InShift, items.ToArray());
        }

        void ShapeLobby(bool host)
        {
            var items = new List<MenuFlow.Item>();
            foreach (var id in ShiftHud.Order) { var station = id; items.Add(MenuFlow.A("station." + (int)id, "hud.role." + ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, id)], () => { _game.Net.Lobby?.Pick(station); })); }
            if (_game.Depot != null) items.Add(MenuFlow.A("depot", "menu.lobby.depot", () => { _depotMenu = false; _dirty = true; }));
            items.Add(host ? MenuFlow.A("start", "menu.lobby.start", () => _game.Net.StartShift()) : MenuFlow.A("ready", "menu.lobby.ready", ToggleReady));
            items.Add(MenuFlow.Bk("leave", "menu.lobby.leave"));
            Flow.Define(Screen.Lobby, items.ToArray());
        }

        void ToggleReady()
        {
            var s = _game.Net.Session; if (s == null) return;
            var me = s.Players.FirstOrDefault(p => p.Id == s.LocalPlayer);
            if (_game.InDepot && _game.Depot.Link != null) _game.Depot.Link.AskReady(!me.Ready); else s.SetReady(!me.Ready);
        }

        // ------------------------------------------------------------ events
        void OnSession(SessionService session)
        {
            Bridge?.Dispose();
            Paused = false;
            // role and join are only known after the first state change, so the lobby is shaped then
            session.StateChanged += (was, now) =>
            {
                if (now == SessionState.Lobby) { ShapeLobby(session.IsHost); ShapeShift(true, session.IsHost); }
                _dirty = true;
            };
            Bridge = new SessionMenuBridge(Flow, session, SessionOptions.Default("demo", session.BuildId));
        }

        void OnLeft(bool dropped)
        {
            var bridge = Bridge; Bridge = null;
            if (bridge == null) return;
            bridge.Tick();                     // a refused join has to reach its error screen before we let go
            bridge.Dispose();
            _depotMenu = false; _game.Depot?.Exit();
            Paused = false; ShapeShift(false, false);
            var at = Flow.Current;
            if (dropped) ShapeHostLost();
            if (dropped && _game.Net.CanRejoin) Flow.ShowFromSession(Screen.HostLost);     // also after a rejoin attempt that failed
            else if (dropped && at != Screen.ConnectionError && at != Screen.HostLost) Flow.ShowFromSession(Screen.ConnectionError);
            else if (!dropped && (at == Screen.Lobby || at == Screen.InShift)) Flow.ShowFromSession(_unattended ? Screen.InShift : Screen.Title);
            _dirty = true;
        }

        void OnScreen(Screen from, Screen to)
        {
            _dirty = true;
            if (to == Screen.InShift && from != Screen.InShift) _closedFrame = Time.frameCount;     // the key that started is not a game key
            if (to != Screen.Title || from == Screen.Title) return;
            Paused = false; _depotMenu = false; _game.Depot?.Exit();
            if (_game.Net.Session != null) _game.Net.Leave();
            else if (from == Screen.InShift) _game.Restart();
        }

        void OnCommand(string id)
        {
            if (id != "join") return;
            var s = _game.Settings;
            s.PlayerName = _name.text; s.HostAddress = _address.text.Trim(); s.Save();
            if (_game.Net.Join(s.HostAddress, NetPlay.DefaultPort, s.Name)) Bridge?.ExpectJoin();
            _dirty = true;
        }

        void Change(Action change)
        {
            change(); _game.Settings.Save(); ApplySettings(); _dirty = true;
        }

        void ApplySettings()
        {
            var s = _game.Settings;
            _loc.Language = s.EffectiveLanguage;
            _game.Audio?.Apply(s);
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            if (!_unattended && !Application.isEditor) UnityEngine.Screen.fullScreenMode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            var size = DriverHudView.Reference / GameSettings.UiScales[s.UiScale];
            foreach (var canvas in new[] { Canvas, _game.ShiftHud.Canvas, _game.Hud.Canvas })
                if (canvas != null && canvas.TryGetComponent<CanvasScaler>(out var scaler)) scaler.referenceResolution = size;
            _game.ShiftHud.Relabel();
        }

        // ------------------------------------------------------------ input
        /// <summary>Open the menu over a running shift, as Esc does.</summary>
        public void Pause()
        {
            if (Flow.Current != Screen.InShift || Paused) return;
            Paused = true; _dirty = true;
            Flow.ShowFromSession(Screen.InShift);       // focus back on Resume
        }

        /// <summary>One navigation step, from keys, pad or a test.</summary>
        public void Handle(UiAction action)
        {
            if (!Open) return;
            if (action == UiAction.Back && _game.InDepot && Flow.Current == Screen.Lobby) { _depotMenu = false; _dirty = true; return; }      // Back from the crew board returns to the yard; Leave still leaves
            if (action == UiAction.Back && Flow.Current == Screen.InShift) { Paused = false; _closedFrame = Time.frameCount; _dirty = true; return; }   // Back resumes; it never leaves
            Flow.Handle(action);
            if (action != UiAction.Back || Flow.Current != Screen.InShift) _game.Audio?.Play(GameSound.UiClick);
            _dirty = true;
            if (Flow.QuitRequested) Application.Quit();
        }

        void Update()
        {
            if (Flow == null) return;
            _raw.Typing = _name.isFocused || _address.isFocused;
            bool up = _keys.Pressed(UiAction.Up), down = _keys.Pressed(UiAction.Down), confirm = _keys.Pressed(UiAction.Confirm), back = _keys.Pressed(UiAction.Back);
            if (_depotMenu && Flow.Current == Screen.InShift && !Paused) _depotMenu = false;      // the pause menu over the depot was closed
            bool menuKey = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton6) || Input.GetKeyDown(KeyCode.JoystickButton7);
            if (!Open) { if (menuKey && !_game.InDepot) Pause(); }
            else
            {
                if (up) Handle(UiAction.Up);
                if (down) Handle(UiAction.Down);
                if (confirm) Handle(UiAction.Confirm);
                else if (back || menuKey && Flow.Current == Screen.InShift) Handle(UiAction.Back);
            }

            // alone the world waits behind a menu; a network shift never stops
            bool freeze = Open && _game.Link == null;
            if (freeze && !_froze) { Time.timeScale = 0f; _froze = true; }
            else if (!freeze && _froze) { Time.timeScale = 1f; _froze = false; }

            _refresh -= Time.unscaledDeltaTime;
            if (_dirty || _refresh <= 0f) { _refresh = 0.1f; Render(); }
        }

        // ------------------------------------------------------------ drawing
        static Color Tok(uint c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));

        void Build()
        {
            var go = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 10;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

            var shade = Panel((RectTransform)go.transform, "Shade", Vector2.zero, Vector2.zero, new Color(0.03f, 0.07f, 0.09f, 0.72f));
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
            _panel = Panel(shade, "Panel", Vector2.zero, new Vector2(860, 640), Tok(0xF215222B));
            Panel(_panel, "Stripe", new Vector2(0, 317), new Vector2(860, 6), Tok(0xFFFAA614));
            _heading = Label(_panel, new Vector2(40, -30), new Vector2(780, 50), 36, UiTokens.Text); _heading.fontStyle = FontStyle.Bold;
            _body = Label(_panel, new Vector2(460, -100), new Vector2(370, 510), 18, UiTokens.TextMuted);

            _nameLabel = Label(_panel, new Vector2(460, -100), new Vector2(370, 24), 17, UiTokens.Text);
            _name = Field(_panel, new Vector2(460, -128), 12);
            _addressLabel = Label(_panel, new Vector2(460, -184), new Vector2(370, 24), 17, UiTokens.Text);
            _address = Field(_panel, new Vector2(460, -212), 15);
            _name.text = _game.Settings.PlayerName; _address.text = _game.Settings.HostAddress;
            _name.onEndEdit.AddListener(v => { _game.Settings.PlayerName = v; _game.Settings.Save(); });
        }

        void Render()
        {
            _dirty = false;
            bool open = Open;
            if (Canvas.enabled != open) Canvas.enabled = open;
            bool covering = _game.InDepot || open && !Paused && Flow.Current != Screen.InShift;       // full-screen menus hide the shift HUD
            _game.ShiftHud.Canvas.enabled = !covering; _game.Hud.Canvas.enabled = !covering;
            if (!open) return;

            var at = Flow.Current;
            var items = Flow.ItemsOf(at);
            if (_rows.Count != items.Count || !_rows.Select(r => r.Item).SequenceEqual(items)) Rebuild(items);
            foreach (var r in _rows)
            {
                bool focused = Flow.Navigator.FocusedId == r.Item.Id;
                r.Back.color = Tok(focused ? 0xFFFAA614 : 0xFF24404D);
                r.Label.color = Tok(focused ? 0xFF15222Bu : UiTokens.Text);
                Set(r.Label, Caption(r.Item));
            }
            Set(_heading, T(HeadingKey(at)));
            bool join = at == Screen.Join, settings = at == Screen.Settings;
            _name.gameObject.SetActive(join || settings); _nameLabel.gameObject.SetActive(join || settings);
            _address.gameObject.SetActive(join); _addressLabel.gameObject.SetActive(join);
            Set(_nameLabel, T("menu.join.name")); Set(_addressLabel, T("net.address"));
            _body.rectTransform.anchoredPosition = new Vector2(460, join ? -270 : settings ? -184 : -100);
            Set(_body, BodyText(at));
        }

        void Rebuild(IReadOnlyList<MenuFlow.Item> items)
        {
            foreach (var r in _rows) Destroy(r.Go);
            _rows.Clear();
            float step = Mathf.Min(58f, 510f / Mathf.Max(1, items.Count));
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var rt = Panel(_panel, item.Id, Vector2.zero, new Vector2(380, step - 8f), Tok(0xFF24404D));
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(40, -100 - i * step);
                var row = new Row { Item = item, Go = rt.gameObject, Back = rt.GetComponent<Image>() };
                row.Back.raycastTarget = true;
                float indent = 16f;
                int station = StationOfItem(item);
                if (station >= 0)
                {
                    int n = Array.IndexOf(ShiftHud.Order, (StationId)station);
                    var mark = Panel(rt, "Mark", Vector2.zero, new Vector2(30, 30), Tok(ShiftHud.RoleColours[n]));
                    mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0, 0.5f); mark.anchoredPosition = new Vector2(8, 0);
                    var num = Label(mark, Vector2.zero, new Vector2(30, 30), 18, 0xFF15222B); num.alignment = TextAnchor.MiddleCenter; num.fontStyle = FontStyle.Bold; num.text = (n + 1).ToString();
                    indent = 48f;
                }
                row.Label = Label(rt, new Vector2(indent, 0), new Vector2(380 - indent - 8, step - 8f), 20, UiTokens.Text); row.Label.alignment = TextAnchor.MiddleLeft;
                var button = row.Go.AddComponent<Button>(); button.targetGraphic = row.Back; button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() =>
                {
                    EventSystem.current?.SetSelectedGameObject(null);        // otherwise Enter would press it a second time
                    if (Flow.Navigator.SetFocus(item.Id).IsOk) Handle(UiAction.Confirm);
                });
                var hover = row.Go.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => { Flow.Navigator.SetFocus(item.Id); _dirty = true; });
                hover.triggers.Add(enter);
                _rows.Add(row);
            }
        }

        static readonly string[] VolumeKeys = { "master", "music", "effects", "ambience", "interface", "voice" };

        static int StationOfItem(MenuFlow.Item item) => item.Id.StartsWith("station.") ? int.Parse(item.Id.Substring(8)) : -1;

        string Caption(MenuFlow.Item item)
        {
            var s = _game.Settings;
            string label = T(item.LabelKey);
            int station = StationOfItem(item);
            if (station >= 0)
            {
                var lobby = _game.Net.Lobby; var session = _game.Net.Session;
                ulong who = lobby == null ? 0 : lobby.Picks[station];
                return who == 0 || session == null ? label : label + "  ·  " + (who == session.LocalPlayer.Value ? T("hud.you") : NameOf(who));
            }
            switch (item.Id)
            {
                case "language": return label + ": " + T("menu.settings.language_name");
                case "fullscreen": return label + ": " + OnOff(s.Fullscreen);
                case "vsync": return label + ": " + OnOff(s.VSync);
                case string v when v.StartsWith("volume."): return label + ": " + s.Volumes[int.Parse(v.Substring(7))] * 10 + " %";
                case "scale": return label + ": " + Mathf.RoundToInt(GameSettings.UiScales[s.UiScale] * 100f) + " %";
                case "camera": return label + ": " + OnOff(s.SteadyCamera);
                case "ready":
                    var net = _game.Net.Session;
                    return net != null && net.Players.Any(p => p.Id == net.LocalPlayer && p.Ready) ? T("menu.lobby.not_ready") : label;
            }
            return label;
        }

        string OnOff(bool on) => T(on ? "menu.on" : "menu.off");
        string NameOf(ulong player) { var p = _game.Net.Session.Players.FirstOrDefault(x => x.Id.Value == player); return p.Name ?? "P" + player; }

        static string HeadingKey(Screen s)
        {
            switch (s)
            {
                case Screen.Title: return "menu.head.title";
                case Screen.Join: return "menu.head.join";
                case Screen.Lobby: return "menu.head.lobby";
                case Screen.InShift: return "menu.head.pause";
                case Screen.SettingsAudio: return "menu.settings.audio";
                case Screen.SettingsControls: return "menu.settings.controls";
                case Screen.SettingsAccessibility: return "menu.settings.accessibility";
                case Screen.Quit: return "menu.title.quit";
                case Screen.ConnectionError: case Screen.HostLost: return "menu.head.error";
                default: return "menu.title.settings";
            }
        }

        string BodyText(Screen at)
        {
            switch (at)
            {
                case Screen.Title: return T("menu.body.title");
                case Screen.Join: return _game.Net.Message;
                case Screen.Lobby: return LobbyText();
                case Screen.InShift: return _game.Link == null ? T("menu.body.paused") : T("menu.body.live");
                case Screen.SettingsControls: return T("menu.body.controls");
                case Screen.ConnectionError: case Screen.HostLost:
                    string why = Bridge?.StatusKey != null ? T(Bridge.StatusKey) : "";
                    return why.Length > 0 ? why : _game.Net.Message;
                default: return "";
            }
        }

        string LobbyText()
        {
            var session = _game.Net.Session; var lobby = _game.Net.Lobby;
            if (session == null || lobby == null) return "";
            var lines = new List<string>();
            if (session.IsHost) lines.Add(string.Format(T("net.hosting"), UdpTransport.EndPointOf(session.HostAddress).Address));
            foreach (var p in session.Players)
            {
                var pick = lobby.Of(p.Id);
                string role = pick.HasValue ? T("hud.role." + ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, pick.Value)]) : T("menu.lobby.no_role");
                string state = p.IsHost ? T("menu.lobby.host") : T(p.Ready ? "menu.lobby.is_ready" : "menu.lobby.waiting");
                lines.Add(p.Name + "  —  " + role + "  (" + state + ")");
            }
            // a short introduction of the role under the pointer, or of the chosen one
            string focused = Flow.Navigator.FocusedId;
            int station = focused != null && focused.StartsWith("station.") ? int.Parse(focused.Substring(8)) : lobby.Of(session.LocalPlayer) is StationId mine ? (int)mine : -1;
            if (station >= 0) { lines.Add(""); lines.Add(T("role.intro." + ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, (StationId)station)])); }
            return string.Join("\n", lines);
        }

        string T(string key) => _loc.T(key);
        static void Set(Text t, string s) { if (t.text != s) t.text = s; }

        static RectTransform Panel(RectTransform parent, string name, Vector2 at, Vector2 size, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchoredPosition = at; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = colour; img.raycastTarget = false;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 at, Vector2 size, int font, uint colour)
        {
            var go = new GameObject("text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = at; rt.sizeDelta = size;
            var t = go.AddComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = font; t.color = Tok(colour);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, font - 6); t.resizeTextMaxSize = font;
            return t;
        }

        static InputField Field(RectTransform parent, Vector2 at, int limit)
        {
            var rt = Panel(parent, "Field", Vector2.zero, new Vector2(370, 40), Tok(0xFFF5F1E6));
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = at;
            var image = rt.GetComponent<Image>(); image.raycastTarget = true;
            var text = Label(rt, new Vector2(10, -6), new Vector2(350, 28), 20, 0xFF15222B);
            text.supportRichText = false; text.resizeTextForBestFit = false; text.raycastTarget = false;
            var field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = image; field.textComponent = text; field.characterLimit = limit;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }
    }
}
