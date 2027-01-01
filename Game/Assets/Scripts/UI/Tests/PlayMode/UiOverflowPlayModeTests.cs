using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Levels;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>F06: no cut-off text on any page or HUD in any language, and the menu pages compared with committed screenshots.</summary>
    public class UiOverflowPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        const int Width = 640, Height = 400;
        const string RecordSwitch = "TT_WRITE_UI_BASELINES";
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly MenuDrive _d = new MenuDrive();
        readonly List<string> _problems = new List<string>();
        GameSettings _saved;

        // the settings a page shows are set to fixed values, so that the pictures do not depend on this machine
        static void Fixed(string language)
        {
            var s = GameSettings.Load();
            s.Language = language; s.PlayerName = "Anna"; s.HostAddress = "10.0.0.1"; s.UiScale = 0; s.VSync = true; s.Fullscreen = true;
            s.Captions = false; s.SteadyCamera = false; s.CameraMode = GameSettings.CameraFirst; s.Volumes = new[] { 10, 10, 10, 10, 10, 10 };
            s.Bindings = KeyBindings.Defaults();
            s.Save();
        }

        [SetUp] public void Keep() { _saved = GameSettings.Load(); _problems.Clear(); }

        [UnityTearDown] public IEnumerator TearDown()
        {
            yield return _d.Unload();
            _saved.Save();
            GameSettings.Load();
        }

        IEnumerator Load(string language)
        {
            Fixed(language);
            yield return _d.Load("UiOverflow" + language);
            _d.Game.RoadEvents = false;
            Assert.AreEqual(language, _d.Game.Settings.EffectiveLanguage);
        }

        // ------------------------------------------------------------ overflow

        void Check(string where, params Canvas[] canvases)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var canvas in canvases)
            {
                if (canvas == null || !canvas.enabled) continue;
                var area = ((RectTransform)canvas.transform).rect; var corners = new Vector3[4];
                foreach (var t in canvas.GetComponentsInChildren<Text>(false))
                {
                    if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.GetComponentInParent<InputField>() != null) continue;
                    string at = where + " " + t.transform.parent.name + "/" + t.name + " \"" + t.text + "\"";
                    if (t.text.Contains("[[")) _problems.Add(at + ": a key name was not filled in");
                    if (t.text.IndexOf('<') < 0 && t.cachedTextGenerator.characterCountVisible < t.text.TrimEnd().Length)
                        _problems.Add(at + ": cut after " + t.cachedTextGenerator.characterCountVisible + " characters");
                    var size = t.rectTransform.rect.size;
                    if (t.horizontalOverflow == HorizontalWrapMode.Overflow && t.preferredWidth > size.x + 1f) _problems.Add(at + ": wider than its box");
                    if (t.verticalOverflow == VerticalWrapMode.Overflow && t.preferredHeight > size.y + 1f) _problems.Add(at + ": taller than its box");
                    t.rectTransform.GetWorldCorners(corners);
                    foreach (var c in corners)
                    {
                        var p = canvas.transform.InverseTransformPoint(c);
                        if (p.x < area.xMin - 2f || p.x > area.xMax + 2f || p.y < area.yMin - 2f || p.y > area.yMax + 2f) { _problems.Add(at + ": outside the screen"); break; }
                    }
                }
            }
        }

        // every row of the page focused in turn: the text beside the rows changes with the focus, and long lists scroll
        IEnumerator CheckPage(string where, Screen page)
        {
            var menu = _d.Menu;
            foreach (var id in menu.Flow.ItemsOf(page).Select(i => i.Id).ToArray())
            {
                if (!menu.Flow.Navigator.SetFocus(id).IsOk) continue;     // a locked level cannot be focused
                yield return null; yield return null;
                Check(where + "/" + id, menu.Canvas);
            }
        }

        static readonly Screen[] Pages = { Screen.Title, Screen.Levels, Screen.Garage, Screen.RouteSelect, Screen.Join, Screen.Quit, Screen.ConnectionError,
            Screen.HostLost, Screen.Reconnecting, Screen.Results, Screen.Settings, Screen.SettingsAudio, Screen.SettingsControls, Screen.SettingsAccessibility,
            Screen.Tutorial, Screen.Cosmetics, Screen.Day, Screen.NewGameConfirm, Screen.Upgrades };

        [UnityTest] public IEnumerator Menu_Pages_Keypads_Contracts_And_Lobby_Fit([ValueSource(typeof(GameSettings), nameof(GameSettings.Languages))] string language)
        {
            yield return Load(language);
            var game = _d.Game; var flow = _d.Menu.Flow;
            yield return _d.ToTitle();
            foreach (var page in Pages)
            {
                flow.ShowFromSession(page); yield return null; yield return null;
                Check(language + "/" + page, _d.Menu.Canvas);
                yield return CheckPage(language + "/" + page, page);
            }

            // A07: the title with its two profile rows and the audio page with the candidate switches (only a played game has them)
            game.ProfilePages = true; game.Menu.Reshape(); yield return null;
            foreach (var page in new[] { Screen.Title, Screen.SettingsAudio, Screen.Tutorial, Screen.Cosmetics })
            {
                flow.ShowFromSession(page); yield return null; yield return null;
                yield return CheckPage(language + "/profile/" + page, page);
            }
            game.ProfilePages = false; game.Menu.Reshape(); yield return null;

            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("name", MenuDrive.PadSubmit);
            yield return CheckPage(language + "/name keys", Screen.Settings);
            yield return _d.ToTitle();
            yield return _d.Pick("join", MenuDrive.PadSubmit);
            yield return _d.Pick("address", MenuDrive.PadSubmit);
            yield return CheckPage(language + "/address keys", Screen.Join);

            yield return _d.ToTitle();
            game.LevelsOn = true; game.Progress.HighestPassed = LevelTable.Count;
            game.Menu.Reshape(); yield return null;
            flow.ShowFromSession(Screen.Levels); yield return null; yield return null;
            yield return CheckPage(language + "/levels", Screen.Levels);
            // DR-0014: every level open, one with a best result, and the free drive row
            game.AllLevelsOpen = true; game.Progress.ReadBest("1;15:3599:99:5"); game.Menu.Reshape(); yield return null;
            flow.ShowFromSession(Screen.Levels); yield return null; yield return null;
            yield return CheckPage(language + "/levels open", Screen.Levels);
            game.AllLevelsOpen = false; game.Menu.Reshape(); yield return null;
            flow.ShowFromSession(Screen.Levels); yield return null; yield return null;
            Assert.IsTrue(flow.Navigator.SetFocus("level.contracts").IsOk);
            yield return MenuDrive.Press(MenuDrive.PadSubmit);
            yield return null;
            Assert.IsTrue(flow.ItemsOf(Screen.Levels).Any(i => i.Id == "contract.0"), "the contract board");
            yield return CheckPage(language + "/contracts", Screen.Levels);

            game.LevelsOn = false;
            yield return _d.ToTitle();
            Assert.IsTrue(game.Net.Host(IPAddress.Loopback, 47881 + Array.IndexOf(GameSettings.Languages, language), "Anna"));
            yield return MenuDrive.Until(() => flow.Current == Screen.Lobby, "the host reaches the lobby");
            yield return null; yield return null;
            yield return CheckPage(language + "/lobby", Screen.Lobby);
            game.Net.Leave(); yield return null;
            CollectionAssert.IsEmpty(_problems, string.Join("\n", _problems));
        }

        static IEnumerator Settle()
        {
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            yield return new WaitForSecondsRealtime(0.25f);          // the HUD text is rebuilt ten times a second
        }

        static void FinishStops(DemoGame game)
        {
            var done = (bool[])typeof(DemoShift).GetField("_done", Hidden).GetValue(game.Shift);
            for (int i = 0; i < done.Length; i++) done[i] = true;
        }

        [UnityTest] public IEnumerator Shift_Huds_Level_Contract_Recovery_And_Captions_Fit([ValueSource(typeof(GameSettings), nameof(GameSettings.Languages))] string language)
        {
            yield return Load(language);
            var game = _d.Game; var flow = _d.Menu.Flow;
            game.Depot.Enabled = false;
            game.LevelsOn = true;
            game.StationHuds = true; game.TutorialOn = true; game.BeginTutorial();      // A07: the station plates, the needs board, the ping wheel and the tutorial strip

            // each station's HUD (prompt, key help, needs board, map), the failed card and the result menu
            foreach (var mode in new[] { "level", "contract" })
            {
                game.Progress.HighestPassed = LevelTable.Count;
                if (mode == "contract") Assert.IsTrue(game.SelectContract(0)); else Assert.IsTrue(game.SelectLevel(LevelTable.Count));
                game.SpawnBus(new Idle());
                flow.ShowFromSession(Screen.InShift);
                game.ShowStartHint();                                                   // DR-0014: checked with the other HUD canvases
                foreach (var station in ShiftHud.Order)
                {
                    game.TakeStationFor(game.Me, station);
                    yield return Settle();
                    Check(language + "/" + mode + "/" + station, game.ShiftHud.Canvas);
                    foreach (var hud in game.HudCanvases()) Check(language + "/" + mode + "/" + station + "/" + hud.name, hud);
                    var board = game.NeedsBoardHud;
                    if (board != null && !board.Canvas.enabled)       // the tutorial strip stands in its place: its texts must fit all the same
                    {
                        board.Canvas.enabled = true; Check(language + "/" + mode + "/" + station + "/covered needs board", board.Canvas); board.Canvas.enabled = false;
                    }
                    if (station == ShiftHud.Order[0] && game.PingModel != null)
                    {
                        game.PingModel.Open(); game.PingModel.Aim(1f, 0f); game.PingHud.Refresh(); Canvas.ForceUpdateCanvases();
                        Check(language + "/" + mode + "/ping wheel", game.PingHud.Canvas);
                        game.PingModel.Cancel();
                    }
                }
                game.TakeStationFor(game.Me, null);
                yield return Settle();
                Check(language + "/" + mode + "/walking", game.ShiftHud.Canvas);
                game.Run.Step(new LevelInput { Dt = game.Run.Rules.TimeLimitSec, BusHealth01 = 1f });
                yield return Settle(); yield return Settle();
                Check(language + "/" + mode + "/failed", game.ShiftHud.Canvas);
                flow.ShowFromSession(Screen.Results); yield return null; yield return null;
                Check(language + "/" + mode + "/result menu", _d.Menu.Canvas);
            }

            // a passed level's card
            Assert.IsTrue(game.SelectLevel(1));
            game.SpawnBus(new Idle()); flow.ShowFromSession(Screen.InShift);
            yield return Settle();
            FinishStops(game);
            yield return Settle(); yield return Settle();
            Check(language + "/passed", game.ShiftHud.Canvas);

            // the longest messages: recovery orders (with a fine), the restart question, the bags and the captions
            game.LevelsOn = false;
            game.SpawnBus(new Idle()); flow.ShowFromSession(Screen.InShift);
            yield return Settle();
            foreach (var key in new[] { "recovery.scooter", "recovery.rest_stop", "recovery.rest_tired", "recovery.tow", "recovery.depot", "recovery.night_quiet", "hud.restart_confirm", "hud.bag_grabbed", "hud.bag_none" })
            {
                string message = string.Format(game.Text(key), 100);
                game.ShiftHud.Notice = message;
                typeof(DemoGame).GetField("_noticeFor", Hidden).SetValue(game, 30f);
                SetNotice(game, message);
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(game.ShiftHud.Canvas.GetComponentsInChildren<Text>(false).Any(t => t.text.Contains(message)), key + " is on the screen being checked");
                Check(language + "/" + key, game.ShiftHud.Canvas);
            }
            game.Settings.Captions = true; yield return null;
            var keys = SubtitleCaptions.DefaultSoundKeys.Values.Distinct().ToArray();
            for (int i = 0; i < keys.Length; i += 3)
            {
                game.Captions.Captions.Clear();
                for (int k = i; k < Mathf.Min(i + 3, keys.Length); k++) game.Captions.Captions.Push(keys[k], Time.unscaledTimeAsDouble, null);
                yield return null; yield return null;
                Check(language + "/captions " + i, game.Captions.Canvas);
            }
            CollectionAssert.IsEmpty(_problems, string.Join("\n", _problems));
        }

        static void SetNotice(DemoGame game, string message)
        {
            var type = typeof(DemoGame);
            var property = type.GetProperty("Notice", BindingFlags.Public | Hidden);
            if (property != null) property.SetValue(game, message);
            else type.GetField("Notice", BindingFlags.Public | Hidden).SetValue(game, message);
        }

        [UnityTest] public IEnumerator Depot_Lists_Panels_And_Prompts_Fit([ValueSource(typeof(GameSettings), nameof(GameSettings.Languages))] string language)
        {
            yield return Load(language);
            var game = _d.Game;
            game.Depot.Enabled = true;      // automated runs skip the yard; this test is about the yard
            game.LevelsOn = false;          // "play alone" then enters the yard at once instead of opening the level page
            yield return _d.ToTitle();
            yield return _d.Pick("solo", MenuDrive.PadSubmit);
            yield return Settle();
            Assert.IsTrue(game.InDepot, "solo enters the depot (screen " + _d.Menu.Flow.Current + ", depot enabled " + game.Depot.Enabled + ")");
            foreach (DepotSpotKind kind in Enum.GetValues(typeof(DepotSpotKind)))
            {
                game.Depot.StandAt(kind);
                yield return Settle();
                Check(language + "/depot at " + kind, game.Depot.Screen.Canvas, _d.Menu.Canvas);
                game.Depot.Open(kind);
                yield return Settle();
                Check(language + "/depot list " + kind, game.Depot.Screen.Canvas, _d.Menu.Canvas);
                for (int i = 0; game.Depot.Screen.Modal && i < game.Depot.Screen.Items.Count; i++)
                {
                    game.Depot.Screen.Move(1); yield return null;
                    Check(language + "/depot list " + kind + " row " + i, game.Depot.Screen.Canvas);
                }
                game.Depot.Screen.Close();
            }
            CollectionAssert.IsEmpty(_problems, string.Join("\n", _problems));
        }

        // ------------------------------------------------------------ screenshot diff

        static Color32[] Picture(int width, int height, int boxX, byte noise)
        {
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    bool box = x >= boxX && x < boxX + 120 && y >= 40 && y < 80;
                    byte v = (byte)((box ? 220 : 40) + ((x + y) % 2 == 0 ? noise : 0));
                    pixels[y * width + x] = new Color32(v, v, v, 255);
                }
            return pixels;
        }

        [Test] public void The_Diff_Passes_Noise_And_Fails_Moved_Content()
        {
            var baseline = Picture(Width, Height, 100, 0);
            Assert.AreEqual(0f, UiDiff.Share(baseline, Picture(Width, Height, 100, 0), Width, Height));
            Assert.Less(UiDiff.Share(baseline, Picture(Width, Height, 100, 30), Width, Height), UiDiff.AllowedShare, "antialiasing noise");
            Assert.Greater(UiDiff.Share(baseline, Picture(Width, Height, 112, 0), Width, Height), UiDiff.AllowedShare, "a box moved 12 pixels");
            Assert.AreEqual(1f, UiDiff.Share(baseline, new Color32[4], 2, 2), "another size");
        }

        // pages whose text does not depend on the machine, the clock or chance
        static readonly Screen[] Pictured = { Screen.Title, Screen.Levels, Screen.Garage, Screen.RouteSelect, Screen.Quit, Screen.ConnectionError,
            Screen.HostLost, Screen.Settings, Screen.SettingsAudio, Screen.SettingsControls, Screen.SettingsAccessibility };

        /// <summary>The menu canvas alone, on a flat background.</summary>
        static Color32[] Render(Canvas canvas, out byte[] png)
        {
            var go = new GameObject("UiShot"); var cam = go.AddComponent<Camera>();
            cam.enabled = false; cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.25f, 0.3f, 1f);
            cam.cullingMask = 1 << 5;
            var rt = new RenderTexture(Width, Height, 24); cam.targetTexture = rt;
            var all = canvas.GetComponentsInChildren<Transform>(true);
            var layers = all.Select(t => t.gameObject.layer).ToArray();
            foreach (var t in all) t.gameObject.layer = 5;
            var mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();                                                       // the canvas takes the picture's scale
            foreach (var text in canvas.GetComponentsInChildren<Text>(false)) text.SetAllDirty();   // and every text its letters at that scale
            Canvas.ForceUpdateCanvases(); cam.Render();
            // Sometimes the canvas was still where the screen had it, and the page came out pushed into a corner of the picture.
            // A first render moves it in front of this camera; the second one is the picture.
            Canvas.ForceUpdateCanvases(); cam.Render();
            var rect = (RectTransform)canvas.transform;
            Vector2 middle = cam.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            Assert.Less(Vector2.Distance(middle, new Vector2(Width * 0.5f, Height * 0.5f)), 2f, "the canvas stands in the middle of the picture");
            var old = RenderTexture.active; RenderTexture.active = rt;
            var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); shot.Apply();
            RenderTexture.active = old;
            canvas.renderMode = mode; canvas.worldCamera = null;
            for (int i = 0; i < all.Length; i++) all[i].gameObject.layer = layers[i];
            var pixels = shot.GetPixels32(); png = shot.EncodeToPNG();
            cam.targetTexture = null; rt.Release(); Object.Destroy(rt); Object.Destroy(shot); Object.DestroyImmediate(go);
            return pixels;
        }

        /// <summary>A text keeps the letters it was last built with, so the same page could give two pictures: which letters a picture
        /// showed hung on whether the shared font map happened to be rebuilt, and that hung on the tests run before.</summary>
        [UnityTest] public IEnumerator A_Picture_Does_Not_Depend_On_The_Scale_Its_Text_Was_Last_Built_At()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device, no pictures");
            yield return Load("de");
            yield return _d.ToTitle();
            _d.Menu.Flow.ShowFromSession(Screen.SettingsControls); yield return null; yield return null; yield return null;
            yield return new WaitForSecondsRealtime(UiMetrics.MotionFast * 3f);
            var canvas = _d.Menu.Canvas; var scaler = canvas.GetComponent<CanvasScaler>();
            var first = Render(canvas, out var firstPng);

            var reference = scaler.referenceResolution;
            scaler.referenceResolution = reference * 2f; yield return null;                      // as in a window of another size
            foreach (var t in canvas.GetComponentsInChildren<Text>(false)) t.SetAllDirty();
            yield return null;
            scaler.referenceResolution = reference; yield return null; yield return null;
            var second = Render(canvas, out var secondPng);

            float share = UiDiff.Share(first, second, Width, Height);
            if (share >= UiDiff.AllowedShare)      // it has failed only now and then: keep both pictures, or nobody can tell what differed
            {
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports", "ui_picture_mismatch"));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "first.png"), firstPng); File.WriteAllBytes(Path.Combine(folder, "second.png"), secondPng);
            }
            Assert.Less(share, UiDiff.AllowedShare, "one page, one picture");
        }

        static string Baseline(string language, string page) =>
            Path.Combine(Application.dataPath, "Scripts", "UI", "Tests", "PlayMode", "Baselines~", language, page + ".png");

        [UnityTest] public IEnumerator Menu_Pages_Look_Like_Their_Baselines([ValueSource(typeof(GameSettings), nameof(GameSettings.Languages))] string language)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device, no pictures");
            bool record = Environment.GetEnvironmentVariable(RecordSwitch) == "1";
            yield return Load(language);
            var flow = _d.Menu.Flow;
            yield return _d.ToTitle();
            var missing = new List<string>();
            foreach (var page in Pictured)
            {
                flow.ShowFromSession(page); yield return null; yield return null; yield return null;
                // a page fades in as it arrives: the picture is of the page as it stays, however fast the frames come
                yield return new WaitForSecondsRealtime(UiMetrics.MotionFast * 3f);
                var shot = Render(_d.Menu.Canvas, out var png);
                // a picture of nothing would make any baseline pass
                Assert.Greater(UiDiff.Share(shot, Enumerable.Repeat(shot[0], shot.Length).ToArray(), Width, Height), 0.02f, page + ": the menu is in the picture");
                string path = Baseline(language, page.ToString());
                if (record) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, png); }
                else if (!File.Exists(path)) missing.Add(page.ToString());
                else
                {
                    var saved = new Texture2D(2, 2); saved.LoadImage(File.ReadAllBytes(path));
                    float share = saved.width == Width && saved.height == Height ? UiDiff.Share(saved.GetPixels32(), shot, Width, Height) : 1f;
                    if (share > UiDiff.AllowedShare)
                    {
                        var actual = Path.Combine(Application.temporaryCachePath, "ui_diff_" + language + "_" + page + ".png");
                        File.WriteAllBytes(actual, png);
                        _problems.Add(language + "/" + page + ": " + (share * 100f).ToString("0.0") + " % of the picture changed, see " + actual);
                    }
                    Object.Destroy(saved);
                }
            }
            CollectionAssert.IsEmpty(_problems, string.Join("\n", _problems));
            if (missing.Count > 0) Assert.Inconclusive("no committed baseline for " + string.Join(", ", missing) + " in " + language
                + "; run once with " + RecordSwitch + "=1, look at the pictures and commit them");
        }
    }
}
