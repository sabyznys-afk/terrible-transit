using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Localization;
using TerribleTransit.Net;
using TerribleTransit.Stations;
using TerribleTransit.Meta;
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
    public sealed partial class MenuController : MonoBehaviour
    {
        public MenuFlow Flow { get; private set; }
        public SessionMenuBridge Bridge { get; private set; }
        /// <summary>Where the title's Host button listens; unset means the LAN address and the default port. Tests use loopback.</summary>
        public System.Net.IPAddress HostAddress { get; set; }
        public int HostPort { get; set; }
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
            _depotMenu = true; _dirty = true; _openedFrame = Time.frameCount;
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
        RectTransform _panel, _panelShadow, _wordmark, _rule; Text _heading, _body, _markTop, _markBottom; InputField _name, _address; Text _nameLabel, _addressLabel;
        Image _shade, _panelFace;
        // G07 layout of the current page: where the rows start, how wide they are, how the panel is sized (title is a narrow card on the left)
        float _top = 100f, _rowW = 380f, _builtRowW, _builtTop, _drift;
        /// <summary>Seconds the sun takes for a whole day while the title screen is up (the shift itself uses DemoGame.DayMinutes).</summary>
        public const float TitleDaySeconds = 150f;
        /// <summary>The title screen is up: the live city runs behind it with a slow camera drift.</summary>
        public bool OnTitle => Flow != null && Flow.Current == Screen.Title;
        readonly List<Row> _rows = new List<Row>();
        int _closedFrame = -1, _openedFrame = -1; float _refresh; bool _froze, _unattended, _dirty = true;

        List<MenuFlow.Item> _joinDefaults, _resultsDefaults; MenuFlow.Item _endShift;

        sealed class Row { public MenuFlow.Item Item; public GameObject Go; public Image Back, Mark; public Text Label, Number; }

        /// <summary>Keyboard and gamepad through the legacy input manager, as the menu's UiInput wants them.</summary>
        sealed class MenuKeys : IInputService
        {
            public bool Typing;
            public bool Pressed(string action, PlayerId player)
            {
                // keys go through GameKeys (Input.GetKey or a test's GameKeys.Press), so a PlayMode test presses the same path; the arrows are also in the Vertical axis
                // arrows, Enter, Esc, the left stick and pad A / B are fixed, so no key map can lock a player out; the bound keys come on top
                var keys = KeyBindings.Active;
                if (action == UiInput.ActionId(UiAction.Up)) return GameKeys.Held(KeyCode.UpArrow) || !Typing && (PlayerAxes.Stick("Stick Y") > 0.5f || keys.Held(KeyBindings.MenuUp));
                if (action == UiInput.ActionId(UiAction.Down)) return GameKeys.Held(KeyCode.DownArrow) || !Typing && (PlayerAxes.Stick("Stick Y") < -0.5f || keys.Held(KeyBindings.MenuDown));
                if (action == UiInput.ActionId(UiAction.Confirm)) return GameKeys.Held(KeyCode.Return) || GameKeys.Held(KeyCode.KeypadEnter) || GameKeys.Held(KeyCode.JoystickButton0) || !Typing && keys.Held(KeyBindings.MenuConfirm);
                if (action == UiInput.ActionId(UiAction.Back)) return GameKeys.Held(KeyCode.Escape) || GameKeys.Held(KeyCode.JoystickButton1) || !Typing && keys.Held(KeyBindings.MenuBack);
                return false;
            }
            public string GlyphFor(string action) => action;
        }

        public void Init(DemoGame game, LocalizationService loc)
        {
            _game = game; _loc = loc;
            _raw = new MenuKeys(); _keys = new UiInput(_raw, DemoGame.LocalPlayer);
            // automated runs (tests, network check, measurement) go straight into the game
            _unattended = DemoGame.Unattended;
            Flow = new MenuFlow();
            _joinDefaults = Flow.ItemsOf(Screen.Join).ToList();
            _resultsDefaults = Flow.ItemsOf(Screen.Results).ToList();
            _endShift = Flow.ItemsOf(Screen.InShift).First(i => i.Id == "end");
            ShowResultsAfterShift = !_unattended;
            Build();
            Shape();
            Flow.ScreenChanged += OnScreen;
            Flow.Command += OnCommand;
            _game.Net.Created += OnSession;
            _game.Net.Left += OnLeft;
            _game.Net.Closing += () => { Bridge?.Dispose(); Bridge = null; };
            _game.Net.Polled += () => Bridge?.Tick();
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
            ShapeTitle();
            ShapeLevels();
            ShapeDay();
            ShapeSettings(false);
            ShapeAudio();
            ShapeProfile();
            Flow.Define(Screen.SettingsAccessibility,
                MenuFlow.A("scale", "menu.settings.text_size", () => Change(() => s.UiScale = (s.UiScale + 1) % GameSettings.UiScales.Length)),
                MenuFlow.A("camera", "menu.settings.steady_camera", () => Change(() => s.SteadyCamera = !s.SteadyCamera)),
                MenuFlow.A("cameramode", "menu.settings.camera_mode", () => Change(() => { s.CameraMode = s.ThirdPerson ? GameSettings.CameraFirst : GameSettings.CameraThird; _game.ApplyCameraSetting(); })),
                MenuFlow.A("captions", "menu.settings.captions", () => Change(() => s.Captions = !s.Captions)),
                MenuFlow.A("swapsticks", "menu.settings.swap_sticks", () => Change(() => { s.SwapSticks = !s.SwapSticks; s.ApplyControls(); })),
                MenuFlow.A("invertlook", "menu.settings.invert_look", () => Change(() => { s.InvertLook = !s.InvertLook; s.ApplyControls(); })),
                MenuFlow.A("colorvision", "menu.settings.color_vision", () => Change(() => { s.ColorVision = (s.ColorVision + 1) % GameSettings.ColorVisionModes; s.ApplyControls(); })),
                MenuFlow.A("reducedmotion", "menu.settings.reduced_motion", () => Change(() => s.ReducedMotion = !s.ReducedMotion)),
                MenuFlow.A("holdtoggle", "menu.settings.hold_toggle", () => Change(() => { s.HoldAsToggle = !s.HoldAsToggle; s.ApplyControls(); })),
                MenuFlow.Bk("back", "menu.common.back"));
            // F05 Controls: one row per bindable action (Confirm, then press the new key), reset to defaults, back
            var binds = new List<MenuFlow.Item>();
            foreach (var a in KeyBindings.Actions) { var action = a; binds.Add(MenuFlow.A("bind." + action, BindLabelKey(action), () => { _listening = action; _listenFrame = Time.frameCount; _bindStatus = ""; _dirty = true; })); }
            binds.Add(MenuFlow.A("bind.reset", "controls.reset", () => Change(() => { s.Bindings.ResetToDefaults(); _bindStatus = T("controls.reset_done"); })));
            binds.Add(MenuFlow.A("gearbox", "menu.settings.manual_gearbox", () => Change(() => { s.ManualGearbox = !s.ManualGearbox; _game.ApplyGearbox(); })));
            binds.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.SettingsControls, binds.ToArray());
            ShapeGarage();
            var lines = new List<MenuFlow.Item>();
            // choosing a line by hand is free mode
            for (int i = 0; i < _game.Lines.Count; i++) { int at = i; lines.Add(MenuFlow.A("line." + i, _game.Lines[i].NameKey, () => ChooseLine(at), true)); }
            lines.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.RouteSelect, lines.ToArray());
            ShapeJoin(false);
            ShapeResults(false);
            ShapeHostLost();
            ShapeShift(false, false);
            ShapeCloud();
        }

        // the buses and upgrades of this edition (K08: a demo has the city bus and sells nothing)
        void ShapeGarage()
        {
            var buses = new List<MenuFlow.Item>();
            for (int i = 0; i < DepotCatalog.Buses.Count; i++) { if (!_game.BusAllowed(i)) continue; int at = i; buses.Add(MenuFlow.A("bus." + i, DepotCatalog.Buses[i].NameKey, () => ChooseBus(at), true)); }
            bool upgradable = _game.DemoAllows(DemoFeature.Upgrades);
            if (_game.ShopOpen && upgradable) buses.Add(MenuFlow.I("upgrades", "menu.garage.upgrades", Screen.Upgrades));
            buses.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Garage, buses.ToArray());
            var upgrades = new List<MenuFlow.Item>();
            foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind))) { if (!upgradable) break; var k = kind; upgrades.Add(MenuFlow.A(UpgradeItem(k), "menu.upgrades." + UpgradeName(k), () => BuyUpgrade(k))); }
            upgrades.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Upgrades, upgrades.ToArray());
        }

        /// <summary>With levels, "play alone" leads to the level page, and lines are chosen by hand only in free mode.</summary>
        void ShapeTitle()
        {
            var s = _game.Settings;
            var items = new List<MenuFlow.Item>();
            if (_game.CloudConflict) items.Add(MenuFlow.A("cloud", "menu.title.cloud", ShowCloudConflict));
            if (_game.CanResumeShift) items.Add(MenuFlow.A("resume_lost", "menu.title.resume_lost", ResumeAlone));
            if (TitleLayout.UsesDays(_game.LevelsOn, _game.DemoMode))
            {
                // days: Continue (day N) when there is a campaign, New game, and the level list as a second way in
                if (_game.HasCampaign) items.Add(MenuFlow.I("continue", "menu.title.continue", Screen.Day));
                items.Add(_game.HasCampaign ? MenuFlow.I("newgame", "menu.title.newgame", Screen.NewGameConfirm)
                    : MenuFlow.A("newgame", "menu.title.newgame", () => { if (_game.NewGame()) Flow.ShowFromSession(Screen.Day); }));
                items.Add(MenuFlow.I("levels", "menu.title.levels", Screen.Levels));
            }
            else items.Add(_game.LevelsOn ? MenuFlow.I("solo", _game.AllLevelsOpen ? "menu.title.play" : "menu.title.solo", Screen.Levels) : MenuFlow.A("solo", "menu.title.solo", PlayAlone));
            items.AddRange(new[]
            {
                MenuFlow.A("host", "menu.title.host", () => _game.Net.Host(HostAddress ?? NetPlay.LocalAddress(), HostPort > 0 ? HostPort : NetPlay.DefaultPort, s.Name)),
                MenuFlow.I("join", "menu.title.join", Screen.Join),
                MenuFlow.I("garage", "menu.title.garage", Screen.Garage),
            });
            if (_game.DemoAllows(DemoFeature.RouteSelect) && (!_game.LevelsOn || _game.Progress.FreeModeUnlocked)) items.Add(MenuFlow.I("routes", "menu.lobby.route", Screen.RouteSelect));
            items.Add(MenuFlow.I("settings", "menu.title.settings", Screen.Settings));
            if (_game.ProfilePages) { items.Add(MenuFlow.I("tutorial", "menu.title.tutorial", Screen.Tutorial)); items.Add(MenuFlow.I("cosmetics", "menu.title.cosmetics", Screen.Cosmetics)); }
            // the yard is skipped on the way to a level, so it has an entry of its own
            if (_game.DirectStart && _game.Depot != null && _game.Depot.Enabled) items.Add(MenuFlow.A("depot", "menu.title.depot", () => { StartAlone(); _game.Depot.EnterSolo(); }));
            items.Add(MenuFlow.I("quit", "menu.title.quit", Screen.Quit));
            // K08: the demo is played alone (a demo and a full game would drive different shifts)
            if (_game.DemoMode) items.RemoveAll(i => i.Id == "host" || i.Id == "join");
            Flow.Define(Screen.Title, items.ToArray());
        }

        // the day card: today's level, start it, or pick another one from the list
        void ShapeDay()
        {
            Flow.Define(Screen.Day,
                MenuFlow.A("day.start", "menu.day.start", () => { if (_game.ContinueDay()) StartChosen(); }),
                MenuFlow.I("day.levels", "menu.day.levels", Screen.Levels),
                MenuFlow.Bk("back", "menu.common.back"));
            // "start over" asks first; afterwards the title is the way back
            Flow.Define(Screen.NewGameConfirm,
                MenuFlow.A("newgame.yes", "menu.newgame.yes", () => { if (_game.NewGame()) Flow.ShowFromSession(Screen.Day); }),
                MenuFlow.Bk("back", "menu.common.back"));
        }

        void StartAlone()
        {
            _game.Restart(); Paused = false; _closedFrame = Time.frameCount; _dirty = true;
            Flow.ShowFromSession(Screen.InShift);
        }

        // DR-0014: a played game starts in the driver's seat; otherwise the depot yard comes first
        void PlayAlone()
        {
            StartAlone();
            if (_game.DirectStart) _game.ShowStartHint(); else _game.Depot.EnterSolo();
        }

        // ------------------------------------------------------------ DR-0009 level select
        const int LevelColumnRows = 5;

        bool _contracts;

        void ShapeLevels()
        {
            _contracts = false;
            var items = new List<MenuFlow.Item>();
            for (int n = 1; n <= _game.LevelCount; n++) { int at = n; items.Add(MenuFlow.A("level." + n, "level.button", () => PickLevel(at))); }
            if (!_game.DemoMode) items.Add(MenuFlow.A("level.free", _game.AllLevelsOpen ? "level.drive" : "level.free", () => PickLevel(0)));
            if (_game.NightShiftOffered) items.Add(MenuFlow.A("level.night", "level.night", PickNight));
            if (_game.ContractsOpen) items.Add(MenuFlow.A("level.contracts", "contract.board", ShapeContracts));
            items.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Levels, items.ToArray());
        }

        /// <summary>K06: the contract board takes the level page's place.</summary>
        void ShapeContracts()
        {
            _contracts = true;
            var items = new List<MenuFlow.Item>();
            for (int i = 0; i < DemoGame.ContractOffers; i++) { int at = i; items.Add(MenuFlow.A("contract." + i, "contract.button", () => PickContract(at))); }
            items.Add(MenuFlow.A("level.free", "level.free", () => PickLevel(0)));
            items.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Levels, items.ToArray());
            _dirty = true;
        }

        void PickContract(int place)
        {
            _dirty = true;
            if (_game.SelectContract(place)) StartChosen();
        }

        /// <summary>The level page over the depot (its route board).</summary>
        public void OpenLevelsOverDepot()
        {
            if (!_game.InDepot) return;
            _depotMenu = true; _dirty = true; _openedFrame = Time.frameCount;
            bool session = _game.Net.Session != null;
            if (!session) Paused = true;
            Flow.ShowFromSession(session ? Screen.Lobby : Screen.InShift);
            string row = session ? "level" : "levels";
            if (Flow.Navigator.SetFocus(row).IsOk) Flow.Handle(UiAction.Confirm);
        }

        // a locked level stays on the page; the text beside it says why
        void PickLevel(int level)
        {
            _dirty = true;
            if (!_game.SelectLevel(level)) return;
            var session = _game.Net.Session;
            if (session != null)
            {
                if (_game.InDepot) _game.Depot.LevelChosen();
                Flow.GoBack(); _depotMenu = false;
                ShapeLobby(session.IsHost);
                return;
            }
            StartChosen();
        }

        void PickNight()
        {
            _dirty = true;
            if (!_game.SelectNightShift()) return;
            var session = _game.Net.Session;
            if (session != null)          // the host's choice for the lobby; the shift starts with the crew, as for a level
            {
                if (_game.InDepot) _game.Depot.LevelChosen();
                Flow.GoBack(); _depotMenu = false;
                ShapeLobby(session.IsHost);
                return;
            }
            StartChosen();
        }

        // a line chosen by hand is free mode; in a lobby the host's night shift stays chosen on the new line
        void ChooseLine(int line)
        {
            bool night = _game.Net.Session != null && _game.NightChosen;
            if (_game.LevelsOn) _game.SelectLevel(0);
            if (night) _game.SelectNightShift();
            Choose(ChosenBus, line);
        }

        // alone: what was picked starts at once (or is what the depot's boards show)
        void StartChosen()
        {
            if (_game.InDepot)
            {
                _game.Depot.LevelChosen();
                Paused = false; _depotMenu = false; _closedFrame = Time.frameCount;
                Flow.ShowFromSession(Screen.InShift);
                return;
            }
            PlayAlone();
        }

        /// <summary>The audio settings page. Made again by Reshape, because the candidate rows depend on the profile pages flag.</summary>
        void ShapeAudio()
        {
            var s = _game.Settings;
            var volumes = new List<MenuFlow.Item>();
            for (int i = 0; i < VolumeKeys.Length - 1; i++)       // no voice chat row until voice exists
            {
                int bus = i;
                volumes.Add(MenuFlow.A("volume." + i, "menu.volume." + VolumeKeys[i], () => Change(() => s.Volumes[bus] = (s.Volumes[bus] + 1) % (GameSettings.VolumeSteps + 1))));
            }
            if (_game.ProfilePages)       // A07: the candidate audio switches (off by default); the pictured page of the automated runs keeps its rows
            {
                volumes.Add(MenuFlow.A("musiccand", "menu.settings.music_cand", () => Change(() => { s.MusicCandidates = !s.MusicCandidates; _game.MusicCandidates = s.MusicCandidates; })));
                volumes.Add(MenuFlow.A("soundcand", "menu.settings.sound_cand", () => Change(() => { s.SoundCandidates = !s.SoundCandidates; _game.SoundCandidates = s.SoundCandidates; })));
            }
            volumes.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.SettingsAudio, volumes.ToArray());
        }

        /// <summary>Pages that depend on the campaign (levels switched on, a level judged) are made again.</summary>
        public void Reshape()
        {
            if (Flow == null) return;
            var session = _game.Net.Session;
            ShapeTitle();
            if (!_contracts) ShapeLevels();
            ShapeDay();
            ShapeAudio();
            ShapeGarage();
            ShapeProfile();
            ShapeShift(session != null, session != null && session.IsHost);
            if (session != null && session.State == SessionState.Lobby) ShapeLobby(session.IsHost);
            _dirty = true;
        }

        string ContractBody(int place)
        {
            var contract = _game.ContractBoard()[place]; var rules = contract.Rules;
            var lines = new List<string>
            {
                T(TerribleTransit.Meta.ContractTiers.NameKey(contract.Tier)),
                string.Format(T("level.info.route"), string.Join(" + ", rules.Legs.Select(l => T(_game.Lines[_game.LineOf(l)].NameKey)))),
                string.Format(T("level.info.time"), DemoGame.Clock(rules.TimeLimitSec)),
                string.Format(T("level.info.angry"), rules.MaxAngry),
                string.Format(T("level.info.missed"), rules.MaxMissedStops),
                string.Format(T("level.info.waiting"), rules.MinWaiting, rules.MaxWaiting),
                string.Format(T("level.info.breakdowns"), rules.Breakdowns),
                string.Format(T("level.info.weather"), T("level.weather." + LevelTable.PresetName(rules.Spec.Sky))),
                string.Format(T("level.info.reward"), contract.Reward),
            };
            foreach (var goal in contract.Goals) lines.Add(string.Format(T("contract.goal.offer"), _game.GoalText(goal), goal.Bonus));
            return string.Join("\n", lines);
        }

        string LevelsBody()
        {
            string focused = Flow.Navigator.FocusedId ?? "";
            if (focused.StartsWith("contract.")) return ContractBody(int.Parse(focused.Substring(9)));
            if (focused == "level.contracts") return T("contract.board.note");
            string progress = string.Format(T("level.info.progress"), _game.Progress.PassedCount, _game.LevelCount, _game.Progress.Cash);
            if (focused == "level.night") return T("level.night.note") + "\n\n" + progress;
            if (focused == "level.free") return T(_game.AllLevelsOpen ? "level.drive.note" : "level.free.note") + "\n\n" + progress;
            if (!focused.StartsWith("level.")) return progress;
            return LevelInfo(int.Parse(focused.Substring(6)), progress);
        }

        // the card of one level: the rules, the reward and where it stands
        string LevelInfo(int n, string progress)
        {
            var rules = _game.RulesFor(n, _game.Net.Session?.PlayerCount ?? 1);
            var route = string.Join(" + ", rules.Legs.Select(l => T(_game.Lines[_game.LineOf(l)].NameKey)));
            var lines = new List<string>
            {
                string.Format(T("level.info.title"), n),
                string.Format(T("level.info.route"), route),
                string.Format(T("level.info.time"), DemoGame.Clock(rules.TimeLimitSec)),
                string.Format(T("level.info.angry"), rules.MaxAngry),
                string.Format(T("level.info.missed"), rules.MaxMissedStops),
                string.Format(T("level.info.waiting"), rules.MinWaiting, rules.MaxWaiting),
                string.Format(T("level.info.breakdowns"), rules.Breakdowns),
                string.Format(T("level.info.weather"), T("level.weather." + LevelTable.PresetName(rules.Spec.Sky))),
                string.Format(T("level.info.reward"), rules.Spec.Reward),
                "",
                LevelState(n),
                progress
            };
            return string.Join("\n", lines);
        }

        string DayBody()
        {
            string progress = string.Format(T("level.info.progress"), _game.Progress.PassedCount, _game.LevelCount, _game.Progress.Cash);
            return _game.Day >= 1 ? LevelInfo(_game.Day, progress) : progress;
        }

        string NewGameBody() => _game.CanStartOver ? T("menu.newgame.warn") : T("menu.newgame.locked");

        // passed with its best attempt, tried, not tried or locked
        string LevelState(int n)
        {
            var progress = _game.Progress;
            if (progress.Passed(n))
            {
                var best = progress.Best[n - 1];
                return best.Passed ? T("level.info.passed") + "\n" + string.Format(T("level.info.best"), DemoGame.Clock(best.TimeSec), best.Angry, best.Stars) : T("level.info.passed");
            }
            if (!progress.CanPlay(n)) return string.Format(T("level.info.locked"), n - 1);
            return T(progress.Tried(n) ? "level.info.tried" : "level.info.open");
        }

        // a tick and the best time on a passed level, a cross on a tried one, a dash on a locked one
        string LevelMark(int n)
        {
            var progress = _game.Progress;
            if (progress.Passed(n)) return " \u221a" + (progress.Best[n - 1].Passed ? "\n" + DemoGame.Clock(progress.Best[n - 1].TimeSec) : "");
            if (!progress.CanPlay(n)) return " -";
            return progress.Tried(n) ? " \u00d7" : "";
        }

        // ------------------------------------------------------------ F02 garage and route select
        /// <summary>The bus and the line the next shift takes: the depot's while standing in it.</summary>
        public int ChosenBus => _game.InDepot ? _game.Depot.State.Bus : _game.ShiftBus;
        public int ChosenRoute => _game.InDepot ? _game.Depot.State.Route : _game.ShiftRoute;

        string _shopSays = "";
        // E05: a bus that is not owned is bought first; a refusal stays on the page
        void ChooseBus(int bus)
        {
            string refused = _game.TryTakeBus(bus);
            _shopSays = refused ?? "";
            if (refused != null) UiSound("sfx.ui.menu.denied");
            if (refused == null) Choose(bus, ChosenRoute); else _dirty = true;
        }

        // DR-0017: the next level of one upgrade; the page stays, a refusal stays on it
        static string UpgradeName(UpgradeKind kind) => kind.ToString().ToLowerInvariant();
        static string UpgradeItem(UpgradeKind kind) => "upgrade." + UpgradeName(kind);
        static UpgradeKind UpgradeOf(string itemId) => (UpgradeKind)Enum.Parse(typeof(UpgradeKind), itemId.Substring("upgrade.".Length), true);

        void BuyUpgrade(UpgradeKind kind)
        {
            string refused = _game.TryBuyUpgrade(kind);
            _shopSays = refused ?? "";
            if (refused != null) UiSound("sfx.ui.menu.denied");
            _dirty = true;
        }

        string UpgradesBody()
        {
            var focused = Flow.Navigator.FocusedId;
            string note = focused != null && focused.StartsWith("upgrade.") ? T("upgrade.note." + focused.Substring("upgrade.".Length)) + "\n\n" : "";
            string shop = _game.GarageSummary();
            return note + T("menu.body.upgrades") + (shop.Length > 0 ? "\n\n" + shop : "") + (_shopSays.Length > 0 ? "\n" + _shopSays : "");
        }

        void Choose(int bus, int route)
        {
            if (_game.InDepot) { var d = _game.Depot; d.State.SelectBus(d.Me, bus); d.State.SelectRoute(d.Me, route); }
            else _game.Select(bus, route);
            _dirty = true;
        }

        // ------------------------------------------------------------ F02 the address, without a keyboard
        bool _keypad;
        void ShapeJoin(bool keypad)
        {
            _keypad = keypad;
            var items = new List<MenuFlow.Item>();
            if (!keypad)
            {
                items.Add(_joinDefaults[0]);      // "connect": the flow's own join command
                items.Add(MenuFlow.A("address", "menu.join.edit_address", () => ShapeJoin(true)));
                items.Add(MenuFlow.A("editname", "menu.join.edit_name", () => ShapeNameKeys(Screen.Join)));
                items.Add(MenuFlow.Bk("back", "menu.common.back"));
            }
            else
            {
                items.Add(MenuFlow.A("done", "menu.join.done", () => ShapeJoin(false)));
                for (int i = 0; i <= 9; i++) { char c = (char)('0' + i); items.Add(MenuFlow.A("digit." + i, "menu.join.digit", () => Type(c))); }
                items.Add(MenuFlow.A("dot", "menu.join.dot", () => Type('.')));
                items.Add(MenuFlow.A("delete", "menu.join.delete", () => { var t = _address.text; if (t.Length > 0) _address.text = t.Substring(0, t.Length - 1); _dirty = true; }));
                items.Add(MenuFlow.Bk("back", "menu.common.back"));
            }
            Flow.Define(Screen.Join, items.ToArray());
            _dirty = true;
        }

        void ShapeSettings(bool nameKeys)
        {
            var s = _game.Settings;
            if (nameKeys) { ShapeNameKeys(Screen.Settings); return; }
            _naming = false;
            Flow.Define(Screen.Settings,
                MenuFlow.A("language", "menu.settings.language", () => Change(() => s.Language = GameSettings.NextLanguage(s.EffectiveLanguage))),
                MenuFlow.A("fullscreen", "menu.settings.fullscreen", () => Change(() => s.Fullscreen = !s.Fullscreen)),
                MenuFlow.A("vsync", "menu.settings.vsync", () => Change(() => s.VSync = !s.VSync)),
                MenuFlow.I("audio", "menu.settings.audio", Screen.SettingsAudio),
                MenuFlow.I("controls", "menu.settings.controls", Screen.SettingsControls),
                MenuFlow.I("access", "menu.settings.accessibility", Screen.SettingsAccessibility),
                MenuFlow.A("name", "menu.settings.name", () => ShapeSettings(true)),
                MenuFlow.Bk("back", "menu.common.back"));
            _dirty = true;
        }

        // ------------------------------------------------------------ F05 the name, without a keyboard
        bool _naming;
        /// <summary>The characters of the on-screen keyboard. A name in another script still needs a real keyboard.</summary>
        public const string NameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        const int NameColumns = 8;

        void ShapeNameKeys(Screen page)
        {
            _naming = true;
            var items = new List<MenuFlow.Item>();
            foreach (char ch in NameCharacters) { char c = ch; items.Add(MenuFlow.A("char." + c, "menu.join.digit", () => TypeName(c))); }
            items.Add(MenuFlow.A("name.space", "menu.name.space", () => TypeName(' ')));
            items.Add(MenuFlow.A("name.delete", "menu.join.delete", () => SetName(_name.text.Length > 0 ? _name.text.Substring(0, _name.text.Length - 1) : "")));
            items.Add(MenuFlow.A("name.done", "menu.join.done", () => { if (page == Screen.Join) ShapeJoin(false); else ShapeSettings(false); _naming = false; }));
            items.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(page, items.ToArray());
            _dirty = true;
        }

        // a capital starts each word, the rest is small
        void TypeName(char c)
        {
            string text = _name.text;
            if (text.Length >= _name.characterLimit) return;
            SetName(text + (text.Length == 0 || text[text.Length - 1] == ' ' ? c : char.ToLowerInvariant(c)));
        }

        void SetName(string name) { _name.text = name; _game.Settings.PlayerName = name; _game.Settings.Save(); _dirty = true; }

        void Type(char c) { if (_address.text.Length < _address.characterLimit) _address.text += c; _dirty = true; }

        // ------------------------------------------------------------ F02 results
        /// <summary>A finished solo shift opens the results page (off in automated runs, which expect the game to go on).</summary>
        public bool ShowResultsAfterShift { get; set; }
        /// <summary>Seconds the HUD's own summary is seen before the page opens (PROVISIONAL).</summary>
        public const float ResultsDelay = 3f;
        float _finishedFor; bool _resultsShown;

        void ShapeResults(bool networked)
        {
            if (networked) { Flow.Define(Screen.Results, MenuFlow.NetworkResults(_resultsDefaults, _game.Net.Session?.IsHost ?? true).ToArray()); return; }
            var run = _game.Run;
            bool passed = run != null && run.Status == LevelStatus.Passed;
            bool contract = _game.ActiveContract != null;
            int next = passed && !contract && run.Rules.Spec.Number < _game.LevelCount ? run.Rules.Spec.Number + 1 : 0;
            var items = new List<MenuFlow.Item>();
            if (contract)
            {
                // a passed contract is gone; a failed one can be driven again
                if (!passed) items.Add(MenuFlow.A("again", "menu.results.retry", PlayOn));
                items.Add(MenuFlow.A("contracts", "contract.board", () => { Flow.ShowFromSession(Screen.Levels); ShapeContracts(); }));
                items.Add(MenuFlow.I("title", "menu.results.title", Screen.Title));
                Flow.Define(Screen.Results, items.ToArray());
                return;
            }
            // with every level open, the next one is on offer after a failure too, behind "try again"
            int onward = _game.AllLevelsOpen && run != null && run.Rules.Spec.Number < _game.LevelCount ? run.Rules.Spec.Number + 1 : next;
            int played = run != null ? run.Rules.Spec.Number : 0;
            var again = MenuFlow.A("again", run == null ? "menu.results.again" : passed ? "menu.results.replay" : "menu.results.retry", () => { if (played > 0) _game.SelectLevel(played); PlayOn(); });
            if (!passed) items.Add(again);
            if (onward > 0) items.Add(MenuFlow.A("next", "menu.results.next", () => { _game.SelectLevel(onward); PlayOn(); }));
            if (passed) items.Add(again);
            if (run != null || _game.AllLevelsOpen && _game.LevelsOn) items.Add(MenuFlow.I("levels", "menu.shift.levels", Screen.Levels));
            if (_game.Depot != null && _game.Depot.Enabled)
                items.Add(MenuFlow.A("depot", "menu.shift.depot", () => { if (next > 0) _game.SelectLevel(next); Paused = false; Flow.ShowFromSession(Screen.InShift); _game.Depot.EnterSolo(); }));
            items.Add(MenuFlow.I("title", "menu.results.title", Screen.Title));
            Flow.Define(Screen.Results, items.ToArray());
        }

        // straight back onto the road (no depot), as "play again" always did
        void PlayOn() { StartAlone(); if (_game.DirectStart) _game.ShowStartHint(); }

        void PollResults()
        {
            if (_game.ShiftStars == 0) { _finishedFor = 0f; _resultsShown = false; return; }
            if (!ShowResultsAfterShift || _resultsShown || _game.Link != null || _game.InDepot || Paused || Flow.Current != Screen.InShift) return;
            _finishedFor += Time.unscaledDeltaTime;
            if (_finishedFor < ResultsDelay) return;
            _resultsShown = true;
            ShapeResults(false);
            Flow.ShowFromSession(Screen.Results);
        }

        /// <summary>Rejoin is offered only when the link was lost, not when the host left.</summary>
        void ShapeHostLost()
        {
            var items = new List<MenuFlow.Item>();
            if (_game.Net.CanRejoin) items.Add(MenuFlow.A("rejoin", "menu.hostlost.rejoin", () => { if (_game.Net.Rejoin()) Bridge?.ExpectJoin(); _dirty = true; }));
            if (_game.CanResumeShift)
            {
                items.Add(MenuFlow.A("resume_host", "menu.hostlost.resume_host", ResumeAsHost));
                items.Add(MenuFlow.A("resume_alone", "menu.hostlost.resume_alone", ResumeAlone));
            }
            items.Add(MenuFlow.Bk("leave", "menu.hostlost.leave"));
            Flow.Define(Screen.HostLost, items.ToArray());
        }

        // A08: finish the lost shift
        void ResumeAlone() { if (_game.ResumeAlone()) StartAlone(); }

        void ResumeAsHost()
        {
            _game.ResumeAsHost(HostAddress ?? NetPlay.LocalAddress(), HostPort > 0 ? HostPort : NetPlay.DefaultPort, _game.Settings.Name);
            _dirty = true;
        }

        /// <summary>A07: the tutorial page (start or replay, skip) and the cosmetics page (one row per slot: confirm wears the next unlocked item).</summary>
        void ShapeProfile()
        {
            var tut = _game.Tutorial;
            var rows = new List<MenuFlow.Item>
            {
                MenuFlow.A("tutorial.start", "menu.tutorial.start", () => { _game.BeginTutorial(); PlayAlone(); }),
            };
            if (tut != null && (tut.State == TerribleTransit.Tutorial.TutorialState.Active || tut.State == TerribleTransit.Tutorial.TutorialState.NotStarted)) rows.Add(MenuFlow.A("tutorial.skip", TerribleTransit.Tutorial.TutorialKeys.Skip, () => { _game.SkipTutorial(); _dirty = true; Reshape(); }));
            rows.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Tutorial, rows.ToArray());
            var slots = new List<MenuFlow.Item>();
            for (int i = 0; i < TerribleTransit.Cosmetics.CosmeticCatalog.SlotCount; i++)
            {
                var slot = (TerribleTransit.Cosmetics.CosmeticSlot)i;
                slots.Add(MenuFlow.A("slot." + i, TerribleTransit.Cosmetics.CosmeticKeys.SlotKey(slot), () => { _game.CycleCosmetic(slot); _dirty = true; }));
            }
            for (int i = 0; i < TerribleTransit.Cosmetics.CosmeticCatalog.WheelSize; i++)
            {
                int place = i;
                slots.Add(MenuFlow.A("wheel." + i, "menu.cosmetics.wheel", () => { _game.CycleEmote(place); _dirty = true; }));
            }
            slots.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Cosmetics, slots.ToArray());
        }

        string CosmeticName(TerribleTransit.Cosmetics.CosmeticItem item) => item == null ? T("menu.cosmetics.none") : T(item.NameKey);

        string CosmeticsBody()
        {
            string focused = Flow.Navigator.FocusedId ?? "slot.0";
            if (focused.StartsWith("wheel.")) return EmoteBody(int.Parse(focused.Substring(6)));
            var lines = new List<string> { T("menu.cosmetics.help"), "" };
            if (!focused.StartsWith("slot.")) return string.Join("\n", lines);
            var slot = (TerribleTransit.Cosmetics.CosmeticSlot)int.Parse(focused.Substring(5));
            var worn = _game.Loadout?.Worn(slot);
            foreach (var item in _game.CosmeticCatalog.InSlot(slot))
            {
                string rarity = T(TerribleTransit.Cosmetics.CosmeticKeys.RarityKey(item.Rarity)), name = T(item.NameKey);
                if (worn != null && worn.Id == item.Id) lines.Add(string.Format(T("menu.cosmetics.item_worn"), name, rarity));
                else if (_game.IsUnlocked(item)) lines.Add(string.Format(T("menu.cosmetics.item_open"), name, rarity));
                else lines.Add(string.Format(T("menu.cosmetics.item_locked"), name, rarity, HowToGet(item.Unlock)));
            }
            return string.Join("\n", lines);
        }

        string HowToGet(TerribleTransit.Cosmetics.UnlockRule rule) =>
            string.Format(T(rule.HintKey), rule.Kind == TerribleTransit.Cosmetics.UnlockKind.Achievement ? T("ach." + rule.AchievementId + ".name") : rule.Amount.ToString());

        string EmoteBody(int place)
        {
            var lines = new List<string> { T("menu.cosmetics.wheel_help"), "" };
            var here = _game.Loadout?.WheelEmote(place);
            foreach (var emote in _game.CosmeticCatalog.Emotes)
            {
                string rarity = T(TerribleTransit.Cosmetics.CosmeticKeys.RarityKey(emote.Rarity)), name = T(emote.NameKey);
                if (here != null && here.Id == emote.Id) lines.Add(string.Format(T("menu.cosmetics.emote_on"), name, rarity));
                else if (_game.IsUnlocked(emote)) lines.Add(string.Format(T("menu.cosmetics.item_open"), name, rarity));
                else lines.Add(string.Format(T("menu.cosmetics.item_locked"), name, rarity, HowToGet(emote.Unlock)));
            }
            return string.Join("\n", lines);
        }

        string TutorialBody()
        {
            var state = _game.Tutorial == null ? TerribleTransit.Tutorial.TutorialState.NotStarted : _game.Tutorial.State;
            return T("menu.tutorial.state." + state.ToString().ToLowerInvariant());
        }

        void ShapeShift(bool networked, bool host)
        {
            var items = new List<MenuFlow.Item> { MenuFlow.A("resume", "menu.shift.resume", () => { Paused = false; _closedFrame = Time.frameCount; _dirty = true; }) };
            // a night shift ends when its driver says so, in a session when the host does: first the results, for everybody
            if ((!networked || host) && _game.Shift?.Night != null && !_game.Shift.Finished)
                items.Add(MenuFlow.A("endnight", "menu.shift.end", () => { _game.EndNightShift(); Paused = false; _closedFrame = Time.frameCount; _dirty = true; }));
            else if (networked && host) items.Add(_endShift);       // the host ends the shift for everybody: results, then the lobby
            if (!networked) items.Add(MenuFlow.A("restart", "menu.shift.restart", () => { _game.Restart(); Paused = false; _closedFrame = Time.frameCount; _dirty = true; }));
            if (!networked && _game.Depot != null) items.Add(MenuFlow.A("depot", "menu.shift.depot", () => { Paused = false; _closedFrame = Time.frameCount; _dirty = true; _game.Depot.EnterSolo(); }));
            if (!networked && _game.LevelsOn) items.Add(MenuFlow.I("levels", "menu.shift.levels", Screen.Levels));
            if (networked && CrewItems(items, () => ShapeShift(true, host))) { Flow.Define(Screen.InShift, items.ToArray()); return; }
            if (_game.HotSeatMenuAvailable) items.Add(MenuFlow.A("hotseat", "menu.shift.hotseat", () => { _game.StartHotSeat(); Paused = false; _closedFrame = Time.frameCount; _dirty = true; }));
            items.Add(MenuFlow.I("settings", "menu.title.settings", Screen.Settings));
            items.Add(MenuFlow.Bk("leave", "menu.shift.leave"));
            Flow.Define(Screen.InShift, items.ToArray());
        }

        void ShapeLobby(bool host)
        {
            var items = new List<MenuFlow.Item>();
            var removing = new List<MenuFlow.Item>();
            if (_removing && CrewItems(removing, () => ShapeLobby(host))) { Flow.Define(Screen.Lobby, removing.ToArray()); return; }
            foreach (var id in ShiftHud.Order) { var station = id; items.Add(MenuFlow.A("station." + (int)id, "hud.role." + ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, id)], () => { _game.Net.Lobby?.Pick(station); })); }
            if (host && _game.LevelsOn) items.Add(MenuFlow.I("level", _game.SelectedLevel > 0 ? "menu.lobby.level" : _game.NightChosen ? "level.night" : "menu.lobby.free", Screen.Levels));
            if (host && (!_game.LevelsOn || _game.SelectedLevel == 0)) items.Add(MenuFlow.I("route", "menu.lobby.route", Screen.RouteSelect));
            if (_game.Depot != null) items.Add(MenuFlow.A("depot", "menu.lobby.depot", () => { _depotMenu = false; _dirty = true; }));
            items.Add(host ? MenuFlow.A("start", "menu.lobby.start", () => _game.Net.StartShift()) : MenuFlow.A("ready", "menu.lobby.ready", ToggleReady));
            CrewItems(items, () => ShapeLobby(host));
            items.Add(MenuFlow.Bk("leave", "menu.lobby.leave"));
            Flow.Define(Screen.Lobby, items.ToArray());
        }

        // ------------------------------------------------------------ removing a player (A12)
        bool _removing;
        readonly Dictionary<ulong, (int Votes, int Needed, float At)> _voted = new Dictionary<ulong, (int, int, float)>();

        /// <summary>
        /// The "remove a player" button, or, once pressed, the page it opens (true: the list is the whole page). The host removes
        /// at once; everybody else casts a vote. Nobody can remove the host or themselves.
        /// </summary>
        bool CrewItems(List<MenuFlow.Item> items, Action reshape)
        {
            var session = _game.Net.Session;
            var others = session == null ? new List<PlayerInfo>() : session.Players.Where(p => p.Connected && !p.IsHost && p.Id != session.LocalPlayer).ToList();
            if (others.Count == 0) { _removing = false; return false; }
            if (!_removing) { items.Add(MenuFlow.A("crew.remove", "menu.crew.remove", () => { _removing = true; reshape(); _dirty = true; })); return false; }
            items.Clear();
            items.Add(MenuFlow.A("crew.back", "menu.common.back", () => { _removing = false; reshape(); _dirty = true; }));       // first, so that a second Enter removes nobody
            foreach (var p in others)
            {
                var id = p.Id;
                items.Add(MenuFlow.A("crew." + id.Value, session.IsHost ? "menu.crew.kick" : "menu.crew.votekick", () =>
                {
                    if (session.IsHost) session.Kick(id, "host"); else session.VoteKick(id);
                    _dirty = true;
                }));
            }
            return true;
        }

        string CrewCaption(string label, ulong player)
        {
            label = string.Format(label, NameOf(player));
            return _voted.TryGetValue(player, out var v) && Time.unscaledTime - v.At < VoteKickTracker.VoteSeconds ? label + "  " + v.Votes + "/" + v.Needed : label;
        }

        void ReshapeCrew(SessionService session)
        {
            if (session != _game.Net.Session) return;
            ShapeShift(true, session.IsHost);
            if (session.State == SessionState.Lobby) ShapeLobby(session.IsHost);
            _dirty = true;
        }

        // said where the player is looking: on the depot's screen, or under the shift HUD
        void Tell(string text) { if (_game.InDepot) _game.Depot.Screen.Say(text); else _game.Notify(text); }

        void WatchSession(SessionService session)
        {
            _removing = false; _voted.Clear();
            session.PlayerJoined += _ => ReshapeCrew(session);
            session.PlayerLeft += (player, why) => { _voted.Remove(player.Value); ReshapeCrew(session); };
            session.VoteKickProgress += (target, votes, needed) =>
            {
                _voted[target.Value] = (votes, needed, Time.unscaledTime); _dirty = true;
                if (votes < needed) Tell(string.Format(T("net.vote_progress"), NameOf(target.Value), votes, needed));
            };
            var lobby = _game.Net.Lobby;
            if (lobby != null) lobby.Denied += station => Tell(string.Format(T("hud.taken"), T("hud.role." + ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, station)])));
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
            WatchSession(session);
            // role and join are only known after the first state change, so the lobby is shaped then
            session.StateChanged += (was, now) =>
            {
                if (now == SessionState.Lobby) { Paused = false; ShapeLevels(); ShapeLobby(session.IsHost); ShapeShift(true, session.IsHost); ShapeResults(true); }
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
            Paused = false; ShapeLevels(); ShapeShift(false, false); ShapeResults(false);
            var at = Flow.Current;
            if (dropped) { ShapeHostLost(); ShapeTitle(); }
            if (dropped && (_game.Net.CanRejoin || _game.CanResumeShift)) Flow.ShowFromSession(Screen.HostLost);     // also after a rejoin attempt that failed
            else if (dropped && at != Screen.ConnectionError && at != Screen.HostLost) Flow.ShowFromSession(Screen.ConnectionError);
            else if (!dropped && (at == Screen.Lobby || at == Screen.InShift)) Flow.ShowFromSession(_unattended ? Screen.InShift : Screen.Title);
            _dirty = true;
        }

        // the day card sounds like the level page, the new game question like the quit question (no sound ids of their own yet)
        static Screen SoundScreen(Screen s) => s == Screen.CloudConflict ? Screen.ConnectionError : s;

        void OnScreen(Screen from, Screen to)
        {
            _dirty = true; _shopSays = "";
            UiSound(TerribleTransit.Audio.AudioActionIds.Screen(SoundScreen(to).ToString()));
            if (to == Screen.InShift && from != Screen.InShift) _closedFrame = Time.frameCount;     // the key that started is not a game key
            if (from == Screen.Join && to != Screen.Join && (_keypad || _naming)) { _naming = false; ShapeJoin(false); }
            if (from == Screen.Settings && to != Screen.Settings && _naming) ShapeSettings(false);
            if (from == Screen.Levels && to != Screen.Levels && _contracts) ShapeLevels();
            if (to == Screen.Levels) Flow.Navigator.SetFocus("level." + Mathf.Max(1, _game.SelectedLevel));
            if (to != Screen.Title || from == Screen.Title) return;
            Paused = false; _depotMenu = false; _game.Depot?.Exit();
            if (_game.Net.Session != null) _game.Net.Leave();
            else if (from == Screen.InShift || from == Screen.Results) _game.Restart();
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
            int on = SwitchesOn(), loud = VolumeSum();
            change(); _game.Settings.Save(); ApplySettings(); _dirty = true;
            if (_game.Audio != null) _game.Audio.SoundCandidates = _game.SoundCandidates;
            if (VolumeSum() != loud) UiSound("sfx.ui.setting.volume_step");
            else if (SwitchesOn() != on) UiSound(SwitchesOn() > on ? "sfx.ui.setting.toggle_on" : "sfx.ui.setting.toggle_off");
        }

        int VolumeSum() => _game.Settings.Volumes.Sum();
        int SwitchesOn()
        {
            var s = _game.Settings; int n = 0;
            foreach (bool b in new[] { s.Captions, s.SteadyCamera, s.SwapSticks, s.ManualGearbox, s.InvertLook, s.ReducedMotion, s.HoldAsToggle, s.ColorVision != 0, s.Fullscreen, s.VSync, s.MusicCandidates, s.SoundCandidates }) if (b) n++;
            return n;
        }

        // H02: while a menu step is being handled, its most specific sound is remembered and replaces the click; otherwise it plays at once
        bool _handling; string _uiSound;
        void UiSound(string actionId) { if (_handling) _uiSound = actionId; else _game.Audio?.PlayAction(actionId); }

        // ------------------------------------------------------------ F05 key rebinding
        string _listening, _bindStatus = ""; int _listenFrame = -1;
        /// <summary>A Controls row is waiting for the player to press the new key.</summary>
        public bool Rebinding => _listening != null;
        static readonly KeyCode[] BindableKeys = ((KeyCode[])Enum.GetValues(typeof(KeyCode)))
            .Where(k => k != KeyCode.None && !(k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6) && k < KeyCode.Joystick1Button0).Distinct().ToArray();
        static string BindLabelKey(string action) => action.StartsWith("station.go") ? "controls.action.station_go" : "controls.action." + action.Replace('.', '_');
        /// <summary>The name of an action on the Controls page.</summary>
        string BindName(string action) => action.StartsWith("station.go")
            ? string.Format(T("controls.action.station_go"), T("hud.role." + ShiftHud.Keys[Array.IndexOf(KeyBindings.GoStations, action)])) : T(BindLabelKey(action));

        /// <summary>While a row listens: Esc cancels, any other key (keyboard or pad button) is bound to the primary or pad slot.</summary>
        void PollRebind()
        {
            if (Flow.Current != Screen.SettingsControls || !Open) { _listening = null; _dirty = true; return; }
            if (Time.frameCount == _listenFrame) return;       // the Confirm key that started listening is not the new key
            // Esc, or a pad's Back or Start, cancels: a player without a keyboard can get out too
            if (GameKeys.Down(KeyCode.Escape) || GameKeys.Down(KeyCode.JoystickButton6) || GameKeys.Down(KeyCode.JoystickButton7)) { _listening = null; _bindStatus = ""; _dirty = true; return; }
            foreach (var k in BindableKeys) if (GameKeys.Down(k)) { Rebind(k); return; }
        }

        void Rebind(KeyCode key)
        {
            var s = _game.Settings; string action = _listening; _listening = null; _dirty = true;
            bool pad = key >= KeyCode.JoystickButton0 && key <= KeyCode.JoystickButton19;
            var result = s.Bindings.TryBind(action, pad, key, out var who);
            string name = KeyBindings.KeyName(key);
            if (result == KeyBindings.BindResult.Ok) { Change(() => KeyBindings.Active = s.Bindings); _bindStatus = ""; }
            else if (who != null) _bindStatus = string.Format(T("controls.conflict"), name, BindName(who));
            else _bindStatus = string.Format(T("controls.reserved"), name);
        }

        string BindCaption(string label, string action)
        {
            if (_listening == action) return label + ": ...";
            string keys = _game.Settings.Bindings.Label(action);
            return label + ": " + (keys.Length > 0 ? keys : T("controls.none"));
        }

        string ControlsBody()
        {
            if (_listening != null) return string.Format(T("controls.press_key"), BindName(_listening));
            return (_bindStatus.Length > 0 ? _bindStatus + "\n\n" : "") + T("controls.hint") + "\n\n" + T("menu.body.controls");
        }

        void ApplySettings()
        {
            var s = _game.Settings;
            _loc.Language = s.EffectiveLanguage;
            UiFonts.Use(s.EffectiveLanguage);
            _game.Audio?.Apply(s);
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            if (!_unattended && !Application.isEditor) UnityEngine.Screen.fullScreenMode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            var size = DriverHudView.Reference / GameSettings.UiScales[s.UiScale];
            var canvases = new List<Canvas> { Canvas, _game.ShiftHud.Canvas, _game.Hud.Canvas, _game.Captions?.Canvas, _game.Depot?.Screen.Canvas };
            canvases.AddRange(_game.HudCanvases());
            foreach (var canvas in canvases)
            {
                if (canvas == null) continue;
                if (canvas.TryGetComponent<CanvasScaler>(out var scaler)) scaler.referenceResolution = size;
                UiFonts.Apply(canvas.transform);
            }
            _game.ShiftHud.Relabel();
        }

        // ------------------------------------------------------------ input
        /// <summary>Open the menu over a running shift, as Esc does.</summary>
        public void Pause()
        {
            if (Flow.Current != Screen.InShift || Paused) return;
            if (_game.Net.Session != null) ShapeShift(true, _game.Net.Session.IsHost);      // whether seats can be traded changes during a shift
            Paused = true; _dirty = true; _openedFrame = Time.frameCount;
            if (_removing) { _removing = false; var s = _game.Net.Session; if (s != null) ReshapeCrew(s); }
            Flow.ShowFromSession(Screen.InShift);       // focus back on Resume
        }

        /// <summary>One navigation step, from keys, pad or a test.</summary>
        public void Handle(UiAction action)
        {
            if (!Open || _listening != null) return;      // F05: a listening Controls row takes the next key itself
            if (action == UiAction.Back && _removing) { _removing = false; var s = _game.Net.Session; if (s != null) ReshapeCrew(s); return; }      // Back closes the list first
            if (action == UiAction.Back && _game.InDepot && Flow.Current == Screen.Lobby) { _depotMenu = false; _dirty = true; return; }      // Back from the crew board returns to the yard; Leave still leaves
            if (action == UiAction.Back && Flow.Current == Screen.InShift) { Paused = false; _closedFrame = Time.frameCount; _dirty = true; UiSound(TerribleTransit.Audio.AudioActionIds.UiNav(action.ToString())); return; }   // Back resumes; it never leaves
            _handling = true; _uiSound = null;
            try { Flow.Handle(action); }
            finally { _handling = false; }
            string sound = _uiSound ?? TerribleTransit.Audio.AudioActionIds.UiNav(action.ToString());
            if (action != UiAction.Back || Flow.Current != Screen.InShift) _game.Audio?.Play(GameSound.UiClick, sound);
            else _game.Audio?.PlayAction(sound);
            _dirty = true;
            if (Flow.QuitRequested) Application.Quit();
        }

        void Update()
        {
            if (Flow == null) return;
            _raw.Typing = _name.isFocused || _address.isFocused;
            bool up = _keys.Pressed(UiAction.Up), down = _keys.Pressed(UiAction.Down), confirm = _keys.Pressed(UiAction.Confirm), back = _keys.Pressed(UiAction.Back);
            if (_depotMenu && Flow.Current == Screen.InShift && !Paused) _depotMenu = false;      // the pause menu over the depot was closed
            bool menuKey = GameKeys.Down(KeyCode.Escape) || !_raw.Typing && KeyBindings.Active.Down(KeyBindings.MenuOpen) || GameKeys.Down(KeyCode.JoystickButton6) || GameKeys.Down(KeyCode.JoystickButton7);
            // the key that opened the menu this frame (the depot reads Esc too, and may run before this Update) must not also close it
            if (Time.frameCount == _openedFrame) { menuKey = false; up = down = confirm = back = false; }
            if (_listening != null) { PollRebind(); menuKey = false; up = down = confirm = back = false; }     // F05: keys go to the rebind, not the menu
            if (!Open) { if (menuKey && !_game.InDepot) Pause(); }
            else
            {
                if (up) Handle(UiAction.Up);
                if (down) Handle(UiAction.Down);
                if (confirm) Handle(UiAction.Confirm);
                else if (back || menuKey && Flow.Current == Screen.InShift) Handle(UiAction.Back);
            }

            // the Controls list is longer than the page: the wheel walks it
            if (Open && _listening == null && Flow.Current == Screen.SettingsControls && Input.mouseScrollDelta.y != 0f) Handle(Input.mouseScrollDelta.y > 0f ? UiAction.Up : UiAction.Down);

            PollResults();
            PollCloud();

            // alone the world waits behind a menu; a network shift never stops
            bool freeze = Open && _game.Link == null;
            if (freeze && !_froze) { Time.timeScale = 0f; _froze = true; }
            else if (!freeze && _froze) { Time.timeScale = 1f; _froze = false; }

            // the world is frozen behind the title, yet its sun keeps walking (the day clock runs on real time here)
            if (OnTitle)
            {
                _drift += Time.unscaledDeltaTime;
                var weather = _game.Weather;
                if (weather != null && weather.CycleOn && !weather.ClockStopped) weather.TimeOfDay = Mathf.Repeat(weather.TimeOfDay + Time.unscaledDeltaTime / TitleDaySeconds, 1f);
            }

            _refresh -= Time.unscaledDeltaTime;
            if (_dirty || _refresh <= 0f || Flow.Navigator.FocusedId != _renderedFocus) { _refresh = 0.1f; Render(); }
        }

        /// <summary>Where the camera hangs behind the title: a slow swing round the bus, the bus held right of centre so the card has room.</summary>
        public static void TitleCameraPose(float seconds, Vector3 bus, Quaternion busRot, out Vector3 position, out Quaternion rotation)
        {
            float a = -0.4f + 0.5f * Mathf.Sin(seconds * 0.11f), lift = 4.4f + 0.9f * Mathf.Sin(seconds * 0.07f + 1f);
            position = bus + busRot * new Vector3(Mathf.Sin(a) * 17f, lift, -Mathf.Cos(a) * 17f);
            rotation = Quaternion.LookRotation(bus + busRot * new Vector3(0f, 1.8f, 1.5f) - position, Vector3.up);
            position -= rotation * Vector3.right * 4.5f;
        }

        void LateUpdate()
        {
            if (!OnTitle || _game == null || _game.Camera == null || _game.BusVisual == null) return;
            TitleCameraPose(_drift, _game.BusVisual.position, _game.BusVisual.rotation, out var pos, out var rot);
            _game.Camera.transform.SetPositionAndRotation(pos, rot);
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
            _shade = shade.GetComponent<Image>();
            _panel = UiStyle.Card(shade, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 640), UiStyle.Panel, UiStyle.RadiusLarge);
            _panelFace = _panel.GetComponent<Image>();
            _panelShadow = UiStyle.SoftShadow(_panel, UiStyle.RadiusLarge, 28, 0.5f, 10f);
            _rule = UiStyle.Card(_panel, "Rule", new Vector2(0, 1), new Vector2(40, -82), new Vector2(120, 5), UiStyle.ButtonFocus, 3);
            _heading = Label(_panel, new Vector2(40, -30), new Vector2(780, 50), 36, UiTokens.Text); _heading.fontStyle = FontStyle.Bold;
            _body = Label(_panel, new Vector2(460, -100), new Vector2(370, 510), 18, UiTokens.TextMuted);
            BuildWordmark();

            _nameLabel = Label(_panel, new Vector2(460, -100), new Vector2(370, 24), 17, UiTokens.Text);
            _name = Field(_panel, new Vector2(460, -128), 12);
            _addressLabel = Label(_panel, new Vector2(460, -184), new Vector2(370, 24), 17, UiTokens.Text);
            _address = Field(_panel, new Vector2(460, -212), 15);
            _name.text = _game.Settings.PlayerName; _address.text = _game.Settings.HostAddress;
            _name.onEndEdit.AddListener(v => { _game.Settings.PlayerName = v; _game.Settings.Save(); });
        }

        /// <summary>The title wordmark: a bus destination sign, "TERRIBLE" over an ink band reading "TRANSIT". Text is the menu.head.title string, split at its space.</summary>
        void BuildWordmark()
        {
            _wordmark = UiStyle.Card(_panel, "Wordmark", new Vector2(0, 1), new Vector2(40, -28), new Vector2(480, 142), 0xFFFAA614, 24, true);
            _markTop = Label(_wordmark, new Vector2(10, -6), new Vector2(460, 68), 62, UiStyle.Ink, TextAnchor.MiddleCenter); _markTop.fontStyle = FontStyle.Bold;
            var band = UiStyle.Card(_wordmark, "Band", new Vector2(0, 1), new Vector2(12, -76), new Vector2(456, 54), UiStyle.Ink, 16);
            _markBottom = Label(band, new Vector2(8, -2), new Vector2(440, 50), 44, UiStyle.Paper, TextAnchor.MiddleCenter); _markBottom.fontStyle = FontStyle.Bold;
            // two little lamps on the sign
            UiStyle.Card(_wordmark, "LampL", new Vector2(0, 1), new Vector2(16, -14), new Vector2(10, 10), UiStyle.Paper, 5);
            UiStyle.Card(_wordmark, "LampR", new Vector2(1, 1), new Vector2(-26, -14), new Vector2(10, 10), UiStyle.Paper, 5);
        }

        /// <summary>Panel size and place for the current page; always fits the canvas, whatever the interface size.</summary>
        void LayoutPanel(bool title)
        {
            var cr = ((RectTransform)Canvas.transform).rect;
            float w = title ? 560f : 860f, h = 640f;
            float fit = Mathf.Min(1f, UiLayout.FitWidth(w, cr.width, 16f) / w, (cr.height - 32f) / h);
            _panel.sizeDelta = new Vector2(w, h); _panel.localScale = Vector3.one * fit;
            _panel.anchoredPosition = title ? new Vector2(-cr.width * 0.5f + 40f + w * fit * 0.5f, 0f) : Vector2.zero;
            _panelShadow.sizeDelta = _panel.sizeDelta + new Vector2(56f, 56f); _panelShadow.localScale = _panel.localScale;
            _panelShadow.anchoredPosition = _panel.anchoredPosition + new Vector2(0f, -10f * fit);
            _panelFace.color = UiStyle.Tok(title ? UiStyle.PanelSoft : UiStyle.Panel);
            _shade.color = title ? new Color(0.03f, 0.07f, 0.09f, 0.12f) : new Color(0.03f, 0.07f, 0.09f, 0.72f);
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
            bool title = at == Screen.Title;
            _top = title ? 190f : 100f; _rowW = title ? 480f : 380f;
            LayoutPanel(title);
            var items = Flow.ItemsOf(at);
            if (_rows.Count != items.Count || _builtRowW != _rowW || _builtTop != _top || !_rows.Select(r => r.Item).SequenceEqual(items)) Rebuild(items);
            if (at == Screen.SettingsControls) Scroll();
            _renderedFocus = Flow.Navigator.FocusedId;
            foreach (var r in _rows)
            {
                bool focused = Flow.Navigator.FocusedId == r.Item.Id;
                r.Back.color = UiStyle.Tok(focused ? UiStyle.ButtonFocus : UiStyle.Button);
                r.Label.color = UiStyle.Tok(focused ? UiStyle.Ink : UiTokens.Text);
                if (r.Label.font != UiFonts.Current) r.Label.font = UiFonts.Current;
                Set(r.Label, Caption(r.Item));
                if (!focused && IsLevelButton(r.Item) && !_game.Progress.CanPlay(int.Parse(r.Item.Id.Substring(6)))) r.Label.color = UiStyle.Tok(UiTokens.TextMuted);
            }
            Set(_heading, at == Screen.Day ? string.Format(T("menu.head.day"), _game.Day) : T(HeadingKey(at)));
            _heading.enabled = !title; _rule.gameObject.SetActive(!title); _wordmark.gameObject.SetActive(title);
            if (title)
            {
                string name = T("menu.head.title"); int space = name.IndexOf(' ');
                Set(_markTop, (space > 0 ? name.Substring(0, space) : name).ToUpperInvariant()); Set(_markBottom, (space > 0 ? name.Substring(space + 1) : "").ToUpperInvariant());
            }
            bool join = at == Screen.Join, settings = at == Screen.Settings;
            _name.gameObject.SetActive(join || settings); _nameLabel.gameObject.SetActive(join || settings);
            _address.gameObject.SetActive(join); _addressLabel.gameObject.SetActive(join);
            Set(_nameLabel, T("menu.join.name")); Set(_addressLabel, T("net.address"));
            if (title)
            {
                float y = _top + items.Count * RowStep(items.Count) + 6f;
                _body.rectTransform.anchoredPosition = new Vector2(40, -y); _body.rectTransform.sizeDelta = new Vector2(480, Mathf.Max(40f, 616f - y));
            }
            else
            {
                float y = join ? 270f : settings ? 184f : 100f;
                _body.rectTransform.anchoredPosition = new Vector2(460, -y); _body.rectTransform.sizeDelta = new Vector2(370, 616f - y);
            }
            Set(_body, BodyText(at));
        }

        // the title keeps room for its blurb under the rows
        float RowStep(int count) => UiLayout.RowStep(count, 640f - _top - (OnTitle ? 100f : 30f), 58f);

        /// <summary>Rows of the Controls page shown at once; the list follows the focus.</summary>
        public const int VisibleRows = 11;
        const float ScrollStep = 46f;
        int _first;
        string _renderedFocus;

        void Scroll()
        {
            int focus = _rows.FindIndex(r => r.Item.Id == Flow.Navigator.FocusedId);
            if (focus >= 0) _first = Mathf.Clamp(_first, focus - VisibleRows + 1, focus);
            _first = Mathf.Clamp(_first, 0, Mathf.Max(0, _rows.Count - VisibleRows));
            for (int i = 0; i < _rows.Count; i++)
            {
                bool shown = i >= _first && i < _first + VisibleRows;
                if (_rows[i].Go.activeSelf != shown) _rows[i].Go.SetActive(shown);
                ((RectTransform)_rows[i].Go.transform).anchoredPosition = new Vector2(40, -_top - (i - _first) * ScrollStep);
            }
        }

        void Rebuild(IReadOnlyList<MenuFlow.Item> items)
        {
            foreach (var r in _rows) { r.Go.SetActive(false); Destroy(r.Go); }
            _rows.Clear(); _builtRowW = _rowW; _builtTop = _top; _first = 0;
            float step = Flow.Current == Screen.SettingsControls ? ScrollStep : RowStep(items.Count);
            bool names = items.Count > 0 && items[0].Id == "char.A";
            bool levels = items.Count > 0 && items[0].Id == "level.1";
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var at = new Vector2(40, -_top - i * step); var cell = new Vector2(_rowW, step - 8f); float high = step;
                if (levels)
                {
                    // the levels stand in a grid, counted down the columns, so that Down walks them in order; free mode and Back below
                    bool number = i < _game.LevelCount;
                    high = number ? 66f : items.Count - _game.LevelCount > 3 ? 52f : 56f;      // four rows below the grid stand closer
                    at = number ? new Vector2(40 + i / LevelColumnRows * 96, -_top - i % LevelColumnRows * high)
                        : new Vector2(40, -_top - LevelColumnRows * 66f - 8f - (i - _game.LevelCount) * high);
                    cell = new Vector2(number ? 90f : _rowW, high - 8f);
                }
                else if (names)
                {
                    // the letters and digits in a grid, counted along the rows; space, delete, done and Back below
                    int count = NameCharacters.Length, rows = (count + NameColumns - 1) / NameColumns;
                    bool letter = i < count;
                    at = letter ? new Vector2(40 + i % NameColumns * 48, -_top - i / NameColumns * 52f)
                        : new Vector2(40, -_top - rows * 52f - 4f - (i - count) * 48f);
                    cell = new Vector2(letter ? 44f : _rowW, letter ? 46f : 42f);
                }
                var rt = UiStyle.Card(_panel, item.Id, new Vector2(0, 1), at, cell, UiStyle.Button, UiStyle.RadiusMedium, true);
                var row = new Row { Item = item, Go = rt.gameObject, Back = rt.GetComponent<Image>() };
                row.Back.raycastTarget = true;
                float indent = names && i < NameCharacters.Length ? 12f : 18f;
                int station = StationOfItem(item);
                if (station >= 0)
                {
                    int n = Array.IndexOf(ShiftHud.Order, (StationId)station);
                    float size = Mathf.Min(40f, step - 14f);
                    var mark = UiStyle.Badge(rt, "Mark", new Vector2(0, 0.5f), new Vector2(8, 0), size, n, ShiftHud.RoleColours[n]);
                    mark.pivot = new Vector2(0, 0.5f);
                    indent = 16f + size;
                }
                row.Label = Label(rt, new Vector2(indent, 0), new Vector2(cell.x - indent - 10, cell.y), 20, UiTokens.Text); row.Label.alignment = TextAnchor.MiddleLeft;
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

        static bool IsLevelButton(MenuFlow.Item item) => item.Id.StartsWith("level.") && item.Id.Length > 6 && char.IsDigit(item.Id[6]);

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
                case string x when x.StartsWith("digit."): return string.Format(label, x.Substring(6));
                case "crew.remove": case "crew.back": return label;
                case string x when x.StartsWith("crew."): return CrewCaption(label, ulong.Parse(x.Substring(5)));
                case "level": return string.Format(label, _game.SelectedLevel);
                case "continue": case "day.start": return string.Format(label, _game.Day);
                case "level.contracts": return label;
                case string x when x.StartsWith("contract."):
                    return string.Format(label, int.Parse(x.Substring(9)) + 1, _game.ContractBoard()[int.Parse(x.Substring(9))].Reward);
                case string x when x.StartsWith("char."): return string.Format(label, x.Substring(5));
                case "name": return label + ": " + s.Name;
                case "level.free": return _game.SelectedLevel == 0 && !_game.NightChosen ? label + "  " + T("depot.chosen") : label;
                case "level.night": return _game.NightShift ? label + "  " + T("depot.chosen") : label;
                case string x when x.StartsWith("level."):
                    int n = int.Parse(x.Substring(6));
                    return string.Format(label, n) + LevelMark(n);
                case string x when x.StartsWith("bus."):
                    int at = int.Parse(x.Substring(4));
                    return at == ChosenBus ? label + "  " + T("depot.chosen") : _game.BusTag(at).Length > 0 ? label + "  ·  " + _game.BusTag(at) : label;
                case string x when x.StartsWith("upgrade."): return label + "  " + _game.UpgradeTag(UpgradeOf(x));
                case string x when x.StartsWith("line."): return int.Parse(x.Substring(5)) == ChosenRoute ? label + "  " + T("depot.chosen") : label;
                case "language": return label + ": " + T("menu.settings.language_name");
                case "fullscreen": return label + ": " + OnOff(s.Fullscreen);
                case "vsync": return label + ": " + OnOff(s.VSync);
                case string v when v.StartsWith("volume."): return label + ": " + s.Volumes[int.Parse(v.Substring(7))] * 10 + " %";
                case "scale": return label + ": " + Mathf.RoundToInt(GameSettings.UiScales[s.UiScale] * 100f) + " %";
                case "camera": return label + ": " + OnOff(s.SteadyCamera);
                case "cameramode": return label + ": " + T(s.ThirdPerson ? "menu.settings.camera_third" : "menu.settings.camera_first");
                case "captions": return label + ": " + OnOff(s.Captions);
                case "swapsticks": return label + ": " + OnOff(s.SwapSticks);
                case "gearbox": return label + ": " + OnOff(s.ManualGearbox);
                case "invertlook": return label + ": " + OnOff(s.InvertLook);
                case "colorvision": return label + ": " + T(s.ColorVision == 1 ? "menu.settings.cv_deuteranopia" : s.ColorVision == 2 ? "menu.settings.cv_protanopia" : s.ColorVision == 3 ? "menu.settings.cv_tritanopia" : "menu.settings.cv_off");
                case "reducedmotion": return label + ": " + OnOff(s.ReducedMotion);
                case "holdtoggle": return label + ": " + OnOff(s.HoldAsToggle);
                case "musiccand": return label + ": " + OnOff(s.MusicCandidates);
                case "soundcand": return label + ": " + OnOff(s.SoundCandidates);
                case string x when x.StartsWith("slot."): return label + ": " + CosmeticName(_game.Loadout?.Worn((TerribleTransit.Cosmetics.CosmeticSlot)int.Parse(x.Substring(5))));
                case string x when x.StartsWith("wheel."):
                    int place = int.Parse(x.Substring(6));
                    var emote = _game.Loadout?.WheelEmote(place);
                    return string.Format(label, place + 1) + ": " + (emote == null ? T("menu.cosmetics.none") : T(emote.NameKey));
                case "tutorial.start": return _game.Tutorial != null && _game.Tutorial.State != TerribleTransit.Tutorial.TutorialState.NotStarted ? T(TerribleTransit.Tutorial.TutorialKeys.Replay) : label;
                case string b when b.StartsWith("bind.") && b != "bind.reset": return BindCaption(BindName(b.Substring(5)), b.Substring(5));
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
                case Screen.Garage: return "menu.title.garage";
                case Screen.Upgrades: return "menu.head.upgrades";
                case Screen.RouteSelect: return "menu.lobby.route";
                case Screen.Results: return "menu.head.results";
                case Screen.Levels: return "menu.head.levels";
                case Screen.NewGameConfirm: return "menu.title.newgame";
                case Screen.Tutorial: return "menu.head.tutorial";
                case Screen.Cosmetics: return "menu.head.cosmetics";
                case Screen.CloudConflict: return "menu.head.cloud";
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
                case Screen.SettingsControls: return ControlsBody();
                case Screen.Garage: return GarageBody();
                case Screen.Upgrades: return UpgradesBody();
                case Screen.RouteSelect: return RouteBody();
                case Screen.Levels: return LevelsBody();
                case Screen.Day: return DayBody();
                case Screen.NewGameConfirm: return NewGameBody();
                case Screen.Tutorial: return TutorialBody();
                case Screen.Cosmetics: return CosmeticsBody();
                case Screen.Results: return ResultsBody();
                case Screen.CloudConflict: return CloudBody();
                case Screen.ConnectionError: case Screen.HostLost:
                    string why = Bridge?.StatusKey != null ? T(Bridge.StatusKey) : "";
                    return why.Length > 0 ? why : _game.Net.Message;
                default: return "";
            }
        }

        int FocusedIndex(string prefix, int otherwise)
        {
            var f = Flow.Navigator.FocusedId;
            return f != null && f.StartsWith(prefix) ? int.Parse(f.Substring(prefix.Length)) : otherwise;
        }

        string GarageBody()
        {
            var bus = DepotCatalog.Buses[FocusedIndex("bus.", ChosenBus)];
            string shop = _game.GarageSummary();
            return T(bus.NoteKey) + (bus.Placeholder ? "\n\n" + T("depot.placeholder.long") : "") + (shop.Length > 0 ? "\n\n" + shop : "") + (_shopSays.Length > 0 ? "\n" + _shopSays : "");
        }

        string RouteBody()
        {
            var line = _game.Lines[FocusedIndex("line.", ChosenRoute)];
            return T(line.NoteKey) + "\n\n" + string.Format(T("depot.route.info"), line.Stops, Mathf.RoundToInt(line.LengthM));
        }

        // the HUD's summary card without its own title line (that one tells the player to press R)
        string ResultsBody()
        {
            var summary = _game.Summary(); int cut = summary.IndexOf('\n');
            return cut < 0 ? "" : summary.Substring(cut + 1);
        }

        string LobbyText()
        {
            var session = _game.Net.Session; var lobby = _game.Net.Lobby;
            if (session == null || lobby == null) return "";
            var lines = new List<string>();
            if (session.IsHost) lines.Add(string.Format(T("net.hosting"), UdpTransport.EndPointOf(session.HostAddress).Address));
            if (session.IsHost && _game.ResumePending) lines.Add(T("net.resume_pending"));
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

        static Text Label(RectTransform parent, Vector2 at, Vector2 size, int font, uint colour, TextAnchor align = TextAnchor.UpperLeft) => UiStyle.Label(parent, at, size, font, colour, align);

        static InputField Field(RectTransform parent, Vector2 at, int limit)
        {
            var rt = UiStyle.Card(parent, "Field", new Vector2(0, 1), at, new Vector2(370, 40), UiStyle.Paper, UiStyle.RadiusSmall);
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
