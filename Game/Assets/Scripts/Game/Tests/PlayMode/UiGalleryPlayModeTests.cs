using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;
using TerribleTransit.Net;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// The review gallery: every screen of the running game, the 3D view with the interface on top exactly as an overlay
    /// canvas would draw it, at the sizes and languages asked for. It takes pictures and judges nothing; a person has to look.
    /// Ignored unless TT_UI_GALLERY names a folder. TT_UI_GALLERY_SIZES ("1920x1080,1280x800"), TT_UI_GALLERY_LANG ("en,cs")
    /// and TT_UI_GALLERY_ONLY (comma separated picture names) narrow or widen the run.
    /// </summary>
    public class UiGalleryPlayModeTests
    {
        sealed class Pad : IInputService, IAxisInputSource
        {
            public float Throttle;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : 0f;
        }

        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        const int FirstPort = 47930;
        static readonly string Folder = Environment.GetEnvironmentVariable("TT_UI_GALLERY");

        Scene _previous, _isolated;
        DemoGame _game;
        GameSettings _saved;
        float _scale;
        List<Vector2Int> _sizes;
        HashSet<string> _only;
        string _language;
        Camera _ui;
        readonly List<SessionService> _guests = new List<SessionService>();
        readonly List<UdpTransport> _wires = new List<UdpTransport>();
        readonly List<LobbyCrew> _picks = new List<LobbyCrew>();

        static string Env(string name, string otherwise) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? otherwise : v; }

        [SetUp] public void SetUp()
        {
            if (string.IsNullOrEmpty(Folder) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("set TT_UI_GALLERY to a folder (and run with a graphics device) to take the pictures");
            GameKeys.Reset();
            _scale = Time.timeScale; _saved = GameSettings.Load();
            _sizes = Env("TT_UI_GALLERY_SIZES", "1920x1080").Split(',').Select(s => s.Split('x')).Select(p => new Vector2Int(int.Parse(p[0]), int.Parse(p[1]))).ToList();
            var only = Env("TT_UI_GALLERY_ONLY", "");
            _only = only.Length == 0 ? null : new HashSet<string>(only.Split(','));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_isolated.IsValid()) yield break;
            GameKeys.Reset();
            DropGuests();
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
            if (_ui != null) Object.DestroyImmediate(_ui.gameObject);
            Time.timeScale = _scale; _saved.Save(); GameSettings.Load();
        }

        // ------------------------------------------------------------ setting the scene

        IEnumerator Load(string language)
        {
            _language = language;
            var s = GameSettings.Load();
            s.Language = language; s.PlayerName = "Anna"; s.HostAddress = "192.168.0.24"; s.UiScale = int.Parse(Env("TT_UI_GALLERY_SCALE", "0")); s.ColorVision = int.Parse(Env("TT_UI_GALLERY_CV", "0")); s.VSync = true; s.Fullscreen = true;
            s.Captions = false; s.SteadyCamera = false; s.ReducedMotion = Env("TT_UI_GALLERY_RM", "0") == "1"; s.CameraMode = GameSettings.CameraFirst; s.Volumes = new[] { 8, 6, 10, 7, 9, 10 };
            s.Bindings = KeyBindings.Defaults();
            s.ApplyControls(); s.Save();
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("UiGallery" + language, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.RoadEvents = false;
            Weather();
        }

        void Weather()      // the same late morning in every picture, with the clock held still
        {
            if (_game.Weather == null) return;
            _game.Weather.StartDay(720f, 0.36f); _game.Weather.ClockStopped = true;
        }

        void Campaign(int passed)
        {
            _game.LevelsOn = true;
            _game.Progress.HighestPassed = passed; _game.Progress.Cash = 1840;
            var best = "1;1:221:0:3;2:305:2:2;3:287:1:3;4:402:3:1";
            _game.Progress.ReadBest(string.Join(";", best.Split(';').Take(passed + 1)));
            if (_game.Progress.Attempts.Length > passed) _game.Progress.Attempts[passed] = 2;
        }

        IEnumerator Menu(Screen screen, string focus = null)
        {
            _game.Menu.Flow.ShowFromSession(screen);
            yield return null;
            if (focus != null) _game.Menu.Flow.Navigator.SetFocus(focus);
            yield return null; yield return null;
        }

        static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        /// <summary>Press the named row as a player would.</summary>
        IEnumerator Press(string row)
        {
            Assert.IsTrue(_game.Menu.Flow.Navigator.SetFocus(row).IsOk, row);
            _game.Menu.Handle(UiAction.Confirm);
            yield return null; yield return null; yield return null;
        }

        // ------------------------------------------------------------ crew mates for the lobby

        void Guest(int port, string name, StationId? station, bool ready)
        {
            var wire = new UdpTransport(0, IPAddress.Loopback);
            var session = new SessionService(wire, name, () => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), (ulong)(1000 + _guests.Count));
            session.SetBuildId(_game.Net.Session.BuildId);
            var lobby = new LobbyCrew(session);
            bool picked = false;
            session.StateChanged += (was, now) =>
            {
                if (now != SessionState.Lobby || picked) return;
                picked = true;
                if (station.HasValue) lobby.Pick(station.Value);
                if (ready) session.SetReady(true);
            };
            var joined = session.Join(UdpTransport.Address(IPAddress.Loopback, port).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.IsTrue(joined.IsOk, joined.Detail);
            _guests.Add(session); _wires.Add(wire); _picks.Add(lobby);
        }

        IEnumerator Pump(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { foreach (var w in _wires) w.Poll(); yield return null; }
        }

        void DropGuests()
        {
            foreach (var p in _picks) p.Dispose();
            foreach (var s in _guests) s.Leave(LeaveReason.Local);
            foreach (var w in _wires) w.Shutdown();
            _picks.Clear(); _guests.Clear(); _wires.Clear();
        }

        // ------------------------------------------------------------ the pictures

        /// <summary>One picture per size: the game camera's view, then every screen canvas composited over it.</summary>
        IEnumerator Shoot(string name)
        {
            if (_only != null && !_only.Contains(name)) yield break;
            if (_ui == null)
            {
                _ui = new GameObject("GalleryUiCamera").AddComponent<Camera>();
                _ui.enabled = false; _ui.orthographic = true; _ui.clearFlags = CameraClearFlags.SolidColor; _ui.cullingMask = 1 << 5;
                _ui.transform.position = new Vector3(0f, -4000f, 0f);
                Object.DontDestroyOnLoad(_ui.gameObject);
            }
            foreach (var size in _sizes)
            {
                var world = new RenderTexture(size.x, size.y, 24);
                var front = new RenderTexture(size.x, size.y, 24);
                _ui.targetTexture = front;
                var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                    .Where(c => c.isRootCanvas && c.enabled && c.gameObject.activeInHierarchy && c.renderMode == RenderMode.ScreenSpaceOverlay)
                    .OrderBy(c => c.sortingOrder).ToList();
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = _ui; c.planeDistance = 1f; }
                var cam = _game.Camera;
                cam.targetTexture = world;
                yield return null; yield return Wait(0.35f);

                var layers = new List<KeyValuePair<GameObject, int>>();
                foreach (var c in canvases)
                    foreach (var t in c.GetComponentsInChildren<Transform>(true)) { layers.Add(new KeyValuePair<GameObject, int>(t.gameObject, t.gameObject.layer)); t.gameObject.layer = 5; }
                Canvas.ForceUpdateCanvases();
                ListCut(canvases, name, size);
                cam.Render();
                var back = Read(world);
                _ui.backgroundColor = Color.black; _ui.Render(); var onBlack = Read(front);
                _ui.backgroundColor = Color.white; _ui.Render(); var onWhite = Read(front);
                for (int i = 0; i < back.Length; i++)
                {
                    var b = onBlack[i]; var w = onWhite[i]; var g = back[i];
                    back[i] = new Color32(Over(b.r, w.r, g.r), Over(b.g, w.g, g.g), Over(b.b, w.b, g.b), 255);
                }

                foreach (var pair in layers) if (pair.Key != null) pair.Key.layer = pair.Value;
                foreach (var c in canvases) if (c != null) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                cam.targetTexture = null; _ui.targetTexture = null;
                var picture = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                picture.SetPixels32(back); picture.Apply();
                var scale = Env("TT_UI_GALLERY_SCALE", "0"); var vision = Env("TT_UI_GALLERY_CV", "0");
                var folder = Path.Combine(Folder, _language, size.x + "x" + size.y + (scale == "0" ? "" : "_scale" + scale) + (vision == "0" ? "" : "_cv" + vision));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                Object.Destroy(picture); world.Release(); front.Release(); Object.Destroy(world); Object.Destroy(front);
            }
        }

        // a help for whoever looks: every text that does not show all of itself, listed in cut.txt beside the pictures
        void ListCut(List<Canvas> canvases, string name, Vector2Int size)
        {
            foreach (var c in canvases)
                foreach (var t in c.GetComponentsInChildren<UnityEngine.UI.Text>(false))
                    if (t.enabled && t.text.IndexOf('<') < 0 && t.cachedTextGenerator.characterCountVisible < t.text.TrimEnd().Length)
                    {
                        Directory.CreateDirectory(Folder);
                        File.AppendAllText(Path.Combine(Folder, "cut.txt"), _language + " " + size.x + "x" + size.y + " scale" + Env("TT_UI_GALLERY_SCALE", "0") + " " + name
                            + " " + c.name + "/" + t.transform.parent.name + "/" + t.name + " " + t.cachedTextGenerator.characterCountVisible + ": " + t.text.Replace("\n", " / ") + "\n");
                    }
        }

        // straight alpha over: what the canvas puts on black, plus what shows through of the world
        static byte Over(byte black, byte white, byte world) => (byte)Mathf.Min(255, black + world * Mathf.Max(0, white - black) / 255);

        static Color32[] Read(RenderTexture rt)
        {
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = old;
            var pixels = tex.GetPixels32(); Object.DestroyImmediate(tex);
            return pixels;
        }

        static string[] Languages() => Env("TT_UI_GALLERY_LANG", "en").Split(',');

        // ------------------------------------------------------------ menus

        [UnityTest, Timeout(1800000)] public IEnumerator Menu_Pages([ValueSource(nameof(Languages))] string language)
        {
            yield return Load(language);
            var flow = _game.Menu.Flow;
            _game.Depot.Enabled = false;
            Campaign(4); _game.ShopOpen = true; _game.ProfilePages = true; _game.Menu.Reshape();
            yield return Menu(Screen.Title); yield return Wait(0.8f); yield return Shoot("title");
            yield return Menu(Screen.Day); yield return Shoot("day");
            yield return Menu(Screen.Levels, "level.5"); yield return Shoot("levels");
            yield return Menu(Screen.Levels, "level.9"); yield return Shoot("levels_locked");
            yield return Menu(Screen.NewGameConfirm); yield return Shoot("newgame");
            yield return Menu(Screen.Garage, "bus.0"); yield return Shoot("garage");
            yield return Menu(Screen.Garage, "bus.2"); yield return Shoot("garage_other");
            yield return Menu(Screen.Upgrades); yield return Shoot("upgrades");
            yield return Menu(Screen.RouteSelect, "line.1"); yield return Shoot("routes");
            yield return Menu(Screen.Join); yield return Shoot("join");
            yield return Menu(Screen.Settings); yield return Shoot("settings");
            yield return Menu(Screen.SettingsAudio); yield return Shoot("settings_audio");
            yield return Menu(Screen.SettingsControls); yield return Shoot("settings_controls");
            yield return Menu(Screen.SettingsAccessibility); yield return Shoot("settings_accessibility");
            yield return Menu(Screen.Tutorial); yield return Shoot("tutorial_page");
            yield return Menu(Screen.Cosmetics); yield return Shoot("cosmetics");
            yield return Menu(Screen.Quit); yield return Shoot("quit");
            yield return Menu(Screen.ConnectionError); yield return Shoot("connection_error");
            yield return Menu(Screen.HostLost); yield return Shoot("host_lost");
            yield return Menu(Screen.Reconnecting); yield return Shoot("reconnecting");
            yield return Menu(Screen.CloudConflict); yield return Shoot("cloud_conflict");

            // the on-screen keyboards, and the shop saying no
            yield return Menu(Screen.Settings); yield return Press("name");
            _game.Menu.Flow.Navigator.SetFocus("char.K"); yield return null; yield return Shoot("name_keys");
            yield return Press("name.done");
            yield return Menu(Screen.Join); yield return Press("address");
            _game.Menu.Flow.Navigator.SetFocus("digit.5"); yield return null; yield return Shoot("keypad");
            yield return Press("done");
            yield return Menu(Screen.Garage); yield return Press("bus.2"); yield return Shoot("garage_refusal");
            yield return Menu(Screen.Upgrades); yield return Press("upgrade.tyres"); yield return Shoot("upgrades_refusal");

            Campaign(LevelTableCount()); _game.Menu.Reshape();
            yield return Menu(Screen.Levels, "level.contracts");
            yield return Shoot("levels_contracts");
            _game.Menu.Handle(UiAction.Confirm); yield return null; yield return null; yield return Shoot("contracts");

            _game.ProfilePages = false; _game.LevelsOn = false; _game.Menu.Reshape();
            int port = FirstPort + Array.IndexOf(GameSettings.Languages, language);
            Assert.IsTrue(_game.Net.Host(IPAddress.Loopback, port, "Anna"));
            yield return null; yield return null;
            Guest(port, "Marek", StationId.Driver, true);
            Guest(port, "Jule", StationId.Conductor, true);
            Guest(port, "Pavel", StationId.Mechanic, false);
            Guest(port, "Inès", StationId.Navigator, true);
            Guest(port, "Sam", null, false);
            yield return Pump(2f);
            _game.Net.Lobby.Pick(StationId.DoorOperator);
            yield return Pump(1f);
            yield return Menu(Screen.Lobby, "station." + (int)StationId.Entertainer); yield return Pump(0.3f);
            yield return Shoot("lobby");
            yield return Menu(Screen.Lobby, "start"); yield return Pump(0.3f); yield return Shoot("lobby_start");
            yield return Press("crew.remove"); yield return Pump(0.3f); yield return Shoot("lobby_remove");
        }

        static int LevelTableCount() => TerribleTransit.Levels.LevelTable.Count;

        // ------------------------------------------------------------ the shift

        [UnityTest, Timeout(1800000)] public IEnumerator Shift_Screens([ValueSource(nameof(Languages))] string language)
        {
            yield return Load(language);
            var pad = new Pad { Throttle = 0.55f };
            _game.Depot.Enabled = false;
            _game.StationHuds = true; _game.TutorialOn = true; _game.FreeRoam = true; Campaign(4); _game.TidyHud = false;
            Assert.IsTrue(_game.SelectLevel(5));
            _game.SpawnBus(pad); _game.WalkControls = () => default;
            yield return Menu(Screen.InShift);
            _game.ShiftHud.ShowHelp(false);
            _game.TakeStationFor(_game.Me, StationId.Driver);
            Weather();
            yield return Wait(6f);
            pad.Throttle = 0.25f;
            yield return Shoot("hud_driving");

            _game.ShiftHud.EventLines.Clear();
            _game.ShiftHud.Notice = _game.Text("recovery.tow").Replace("{0}", "100");
            typeof(DemoGame).GetField("_noticeFor", Hidden)?.SetValue(_game, 30f);
            SetNotice(_game.ShiftHud.Notice);
            yield return Wait(0.3f); yield return Shoot("hud_alert");
            SetNotice("");

            foreach (var station in new[] { StationId.Conductor, StationId.Mechanic, StationId.Navigator, StationId.Entertainer })
            {
                _game.TakeStationFor(_game.Me, station);
                yield return Wait(0.6f);
                yield return Shoot("hud_" + station.ToString().ToLowerInvariant());
            }
            if (_game.PingModel != null)
            {
                _game.PingAim = () => new Vector2(1f, 0f);
                var key = KeyBindings.Active.Primary(KeyBindings.Ping);
                GameKeys.Hold(key); yield return Wait(0.3f);
                yield return Shoot("ping_wheel");
                _game.PingModel.Cancel(); GameKeys.Release(key); _game.PingAim = null; yield return null;
            }
            _game.TakeStationFor(_game.Me, StationId.Driver);
            _game.ShiftHud.ShowHelp(true); yield return Wait(0.3f); yield return Shoot("hud_help"); _game.ShiftHud.ShowHelp(false);
            _game.BeginTutorial(); yield return Wait(0.6f); yield return Shoot("hud_tutorial"); _game.SkipTutorial();

            _game.Menu.Pause(); yield return Wait(0.3f); yield return Shoot("pause");
            _game.Menu.Handle(UiAction.Back); yield return null;

            // a passed level: every stop served
            var done = (bool[])typeof(DemoShift).GetField("_done", Hidden).GetValue(_game.Shift);
            for (int i = 0; i < done.Length; i++) done[i] = true;
            yield return Wait(1f); yield return Shoot("result_card_passed");
            yield return Menu(Screen.Results); yield return Shoot("results_passed");

            // a failed one: the clock runs out
            Assert.IsTrue(_game.SelectLevel(5));
            _game.SpawnBus(new Pad()); yield return Menu(Screen.InShift); yield return Wait(0.5f);
            _game.Run.Step(new TerribleTransit.Levels.LevelInput { Dt = _game.Run.Rules.TimeLimitSec, BusHealth01 = 1f });
            yield return Wait(1f); yield return Shoot("result_card_failed");
            yield return Menu(Screen.Results); yield return Shoot("results_failed");

            // the night shift
            _game.AllLevelsOpen = true; _game.Menu.Reshape();
            yield return Menu(Screen.Levels, "level.night"); yield return Shoot("night_entry");
            if (_game.SelectNightShift())
            {
                _game.SpawnBus(new Pad { Throttle = 0.4f }); _game.WalkControls = () => default;
                yield return Menu(Screen.InShift);
                _game.ShiftHud.ShowHelp(false);
                _game.TakeStationFor(_game.Me, StationId.Driver);
                yield return Wait(4f); yield return Shoot("hud_night");
                _game.EndNightShift(); yield return Wait(1f); yield return Shoot("result_card_night");
                yield return Menu(Screen.Results); yield return Shoot("results_night");
            }
        }

        void SetNotice(string message)
        {
            var type = typeof(DemoGame);
            var property = type.GetProperty("Notice", BindingFlags.Public | Hidden);
            if (property != null) property.SetValue(_game, message);
            else type.GetField("Notice", BindingFlags.Public | Hidden)?.SetValue(_game, message);
        }

        // ------------------------------------------------------------ the depot

        [UnityTest, Timeout(1800000)] public IEnumerator Depot_Screens([ValueSource(nameof(Languages))] string language)
        {
            yield return Load(language);
            _game.Depot.Enabled = true; _game.LevelsOn = false;
            _game.Depot.EnterSolo();
            yield return Menu(Screen.InShift);
            yield return Wait(0.6f);
            _game.Depot.StandAt(DepotSpotKind.BusBay); yield return Wait(0.6f); yield return Shoot("depot_prompt");
            _game.Depot.Open(DepotSpotKind.BusBay); yield return Wait(0.4f); yield return Shoot("depot_buses");
            _game.Depot.Screen.Close();
            _game.Depot.StandAt(DepotSpotKind.RouteBoard); yield return Wait(0.3f);
            _game.Depot.Open(DepotSpotKind.RouteBoard); yield return Wait(0.4f); yield return Shoot("depot_routes");
            _game.Depot.Screen.Close();

            // with the shop open: prices and locks in the bus list, and its refusal in the list's foot
            _game.ShopOpen = true;
            _game.Depot.StandAt(DepotSpotKind.BusBay); yield return Wait(0.3f);
            _game.Depot.Open(DepotSpotKind.BusBay); yield return Wait(0.3f);
            _game.Depot.Screen.Move(2 - _game.Depot.Screen.Focus); yield return null; yield return Shoot("depot_buses_shop");
            _game.Depot.Screen.Confirm(); yield return Wait(0.3f); yield return Shoot("depot_buses_refused");
            _game.Depot.Screen.Close();
            _game.Depot.StandAt(DepotSpotKind.Dispatch); yield return Wait(0.3f);
            _game.Depot.Open(DepotSpotKind.Dispatch); yield return Wait(0.4f); yield return Shoot("depot_dispatch");
        }
    }
}
