using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Game;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// F02 / F05 / F06 on the real menu, by pad buttons and keys only: garage, route select, address keypad, remapping, captions,
    /// and every page in every language without cut-off text. Documentation/ACCESSIBILITY_CHECKLIST.md names these tests.
    /// </summary>
    public class MenuAccessPlayModeTests
    {
        readonly MenuDrive _d = new MenuDrive();
        bool _captions; string _bindings;

        [SetUp] public void Keep() { var s = GameSettings.Load(); _captions = s.Captions; _bindings = s.Bindings.Serialize(); }

        [UnityTearDown] public IEnumerator TearDown()
        {
            yield return _d.Unload();
            var s = GameSettings.Load(); s.Captions = _captions; s.Bindings = KeyBindings.Parse(_bindings); s.Save();
            GameSettings.Load();        // points KeyBindings.Active at the restored map
        }

        [UnityTest] public IEnumerator Garage_And_Route_Select_Work_By_Pad_Alone()
        {
            yield return _d.Load("MenuAccessRoutes");
            var game = _d.Game; var flow = _d.Menu.Flow;
            game.Depot.Enabled = false;      // "play alone" goes straight onto the road, as in a headless run
            yield return _d.ToTitle();

            yield return _d.Pick("garage", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Garage, flow.Current);
            yield return _d.Pick("bus.1", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Title, flow.Current, "choosing goes back");
            Assert.AreEqual(1, game.ShiftBus);

            Assert.AreEqual(14, game.Lines.Count, "three downtown lines, five more roads, three planned routes and three fixed lines");
            for (int i = 0; i < game.Lines.Count; i++)
            {
                yield return _d.Pick("routes", MenuDrive.PadSubmit);
                Assert.AreEqual(Screen.RouteSelect, flow.Current);
                yield return _d.Pick("line." + i, MenuDrive.PadSubmit);
                yield return null;
                Assert.AreEqual(i, game.ShiftRoute);
                Assert.AreEqual(1, game.ShiftBus, "the bus stays chosen");
                Assert.IsNotNull(game.Bus, "a bus stands on line " + game.Lines[i].Id);
            }
            yield return _d.Pick("solo", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.InShift, flow.Current);
            Assert.IsFalse(_d.Menu.Open);
        }

        [UnityTest] public IEnumerator Join_Address_Can_Be_Typed_By_Pad_Alone()
        {
            yield return _d.Load("MenuAccessJoin");
            var flow = _d.Menu.Flow;
            yield return _d.ToTitle();
            yield return _d.Pick("join", MenuDrive.PadSubmit);
            var address = _d.Menu.Canvas.GetComponentsInChildren<InputField>(true).Last();
            string before = address.text;
            yield return _d.Pick("address", MenuDrive.PadSubmit);
            for (int i = 0; i < 20; i++) yield return _d.Pick("delete", MenuDrive.PadSubmit);
            foreach (var id in new[] { "digit.1", "digit.0", "dot", "digit.7" }) yield return _d.Pick(id, MenuDrive.PadSubmit);
            Assert.AreEqual("10.7", address.text);
            yield return _d.Pick("done", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Join, flow.Current);
            Assert.IsTrue(flow.ItemsOf(Screen.Join).Any(i => i.Id == "connect"));
            address.text = before;
        }

        [UnityTest] public IEnumerator Keys_Can_Be_Rebound_And_The_Game_Follows()
        {
            yield return _d.Load("MenuAccessKeys");
            var game = _d.Game; var flow = _d.Menu.Flow;
            game.Depot.Enabled = false;
            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("controls", MenuDrive.PadSubmit);
            yield return _d.Pick("bind.reset", MenuDrive.PadSubmit);
            foreach (var action in KeyBindings.Actions)
                Assert.IsTrue(flow.ItemsOf(Screen.SettingsControls).Any(i => i.Id == "bind." + action), action + " is listed");

            var bound = KeyBindings.Active.Primary(KeyBindings.View);
            yield return _d.Pick("bind." + KeyBindings.View, MenuDrive.PadSubmit);
            yield return MenuDrive.Press(MenuDrive.PadStart);
            Assert.AreEqual(bound, KeyBindings.Active.Primary(KeyBindings.View), "pad Start cancels, nothing changes");

            yield return _d.Pick("bind." + KeyBindings.View, MenuDrive.PadSubmit);
            yield return MenuDrive.Press(KeyCode.I);
            Assert.AreEqual(KeyCode.I, KeyBindings.Active.Primary(KeyBindings.View));

            yield return _d.ToTitle();
            yield return _d.Pick("solo", MenuDrive.PadSubmit);
            yield return null; yield return null;
            bool first = game.FirstPerson;
            yield return MenuDrive.Press(KeyCode.I);
            Assert.AreNotEqual(first, game.FirstPerson, "the new key changes the view");
            yield return MenuDrive.Press(KeyCode.V);
            Assert.AreNotEqual(first, game.FirstPerson, "the old key no longer does");
        }

        [UnityTest] public IEnumerator Captions_Show_Sounds_Only_When_Switched_On()
        {
            yield return _d.Load("MenuAccessCaptions");
            var game = _d.Game;
            game.Settings.Captions = false;
            yield return null; yield return null;
            game.Audio.Play(GameSound.DoorOpen);
            yield return null; yield return null;
            Assert.AreEqual("", game.Captions.Shown);

            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("access", MenuDrive.PadSubmit);
            yield return _d.Pick("captions", MenuDrive.PadSubmit);
            Assert.IsTrue(game.Settings.Captions);
            yield return null; yield return null;
            game.Audio.Play(GameSound.DoorOpen);
            yield return null; yield return null;
            StringAssert.Contains(game.Text("caption.door_open"), game.Captions.Shown);
            foreach (var key in SubtitleCaptions.DefaultSoundKeys.Values) Assert.AreNotEqual(key, game.Text(key), key + " has a text");
        }

        [UnityTest] public IEnumerator Every_Page_In_Every_Language_Has_No_Cut_Off_Text()
        {
            yield return _d.Load("MenuAccessLanguages");
            var game = _d.Game; var flow = _d.Menu.Flow;
            // start from English, through the menu, so that every label is really redrawn
            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("language", MenuDrive.PadSubmit);
            while (game.Settings.EffectiveLanguage != "en") yield return _d.Pick("language", MenuDrive.PadSubmit);
            var pages = new[] { Screen.Title, Screen.Levels, Screen.Garage, Screen.RouteSelect, Screen.Join, Screen.Quit, Screen.ConnectionError, Screen.HostLost,
                Screen.Results, Screen.Settings, Screen.SettingsAudio, Screen.SettingsControls, Screen.SettingsAccessibility };
            var problems = new List<string>(); var seen = new HashSet<string>();

            for (int i = 0; i < GameSettings.Languages.Length; i++)
            {
                string language = game.Settings.EffectiveLanguage;
                Assert.IsTrue(seen.Add(language), "the language row visits each language once");
                Assert.AreNotEqual("menu.title.solo", game.Text("menu.title.solo"));
                if (UiFonts.Wanted(language) != null && UiFonts.Installed(language).Length == 0)
                    Debug.LogWarning("No listed font for " + language + " is installed here; the built-in fallback draws it.");

                foreach (var page in pages)
                {
                    flow.ShowFromSession(page); yield return null; yield return null;
                    Check(problems, language + "/" + page, _d.Menu.Canvas);
                    Shoot(game, language, page.ToString(), _d.Menu.Canvas);
                }

                Assert.IsTrue(game.Net.Host(IPAddress.Loopback, 47861 + i, "Anna"));
                yield return MenuDrive.Until(() => flow.Current == Screen.Lobby, "the host reaches the lobby");
                yield return null; yield return null;
                Check(problems, language + "/Lobby", _d.Menu.Canvas);
                Shoot(game, language, "Lobby", _d.Menu.Canvas);
                game.Net.Leave(); yield return null; yield return null;

                flow.ShowFromSession(Screen.InShift); yield return null; yield return null;
                Check(problems, language + "/InShift", game.ShiftHud.Canvas);

                yield return _d.ToTitle();
                yield return _d.Pick("settings", MenuDrive.PadSubmit);
                yield return _d.Pick("language", MenuDrive.PadSubmit);
                yield return null;
            }
            CollectionAssert.AreEquivalent(GameSettings.Languages, seen);
            CollectionAssert.IsEmpty(problems, string.Join("\n", problems));
        }

        // Every label of the game wraps and truncates, so text that does not fit shows up as characters the generator left out.
        static void Check(List<string> problems, string where, Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.text.IndexOf('<') >= 0 || t.GetComponentInParent<InputField>() != null) continue;
                var gen = t.cachedTextGenerator;
                if (canvas.enabled && gen.characterCountVisible < t.text.TrimEnd().Length)
                    problems.Add(where + " " + t.name + ": " + gen.characterCountVisible + "/" + t.text.TrimEnd().Length + " \"" + t.text + "\"");
            }
        }

        // docs/img/lang/<language>/<page>.png; skipped without a graphics device
        static void Shoot(DemoGame game, string language, string page, Canvas canvas)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var cam = game.Camera; var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = cam.nearClipPlane + 0.02f;   // in front of the hands and the wheel
            Canvas.ForceUpdateCanvases(); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "lang", language));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, page + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
