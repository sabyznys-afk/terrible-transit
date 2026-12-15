using System.Collections;
using System.IO;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>G07: the Toybox Transit interface on the real demo scene. Checks that every screen sits inside the canvas at both
    /// test sizes and at the larger interface sizes, and writes the screenshots in docs/img/ui (candidate art until the owner approves).</summary>
    public class UiRestylePlayModeTests
    {
        sealed class Cruise : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? 0.6f : 0f;
        }

        static readonly Vector2Int[] Sizes = { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) };
        Scene _previous, _isolated; string _language; int _scale;

        IEnumerator Load()
        {
            var saved = GameSettings.Load(); _language = saved.Language; _scale = saved.UiScale;
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("UiRestyleTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_isolated.IsValid()) yield break;
            var settings = GameSettings.Load(); settings.Language = _language; settings.UiScale = _scale; settings.Save();
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default; Time.timeScale = 1f;
        }

        /// <summary>Every graphic of the canvas lies inside it (the scaler shrinks the panel, rows and text never poke out).</summary>
        static void AssertInside(Canvas canvas, string what)
        {
            var area = ((RectTransform)canvas.transform).rect; var corners = new Vector3[4];
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.gameObject.activeInHierarchy || g.color.a < 0.01f || g.name.EndsWith("Shadow") || g.name == "Shade") continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    var p = canvas.transform.InverseTransformPoint(c);
                    Assert.That(p.x, Is.InRange(area.xMin - 2f, area.xMax + 2f), what + ": " + g.name + " leaves the canvas sideways");
                    Assert.That(p.y, Is.InRange(area.yMin - 2f, area.yMax + 2f), what + ": " + g.name + " leaves the canvas vertically");
                }
            }
        }

        static void Shoot(DemoGame game, string name, Vector2Int size, params Canvas[] canvases)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var cam = game.Camera; var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(game.gameObject.scene);
            var rt = new RenderTexture(size.x, size.y, 24); cam.targetTexture = rt;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            Canvas.ForceUpdateCanvases(); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "ui")); Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + "_" + size.y + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt); SceneManager.SetActiveScene(active);
        }

        [UnityTest] public IEnumerator Title_Has_A_Wordmark_The_Sun_Moves_And_The_Camera_Drifts()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            game.Weather.StartDay(720f, 0.30f);
            menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.IsTrue(menu.OnTitle);
            float time = game.Weather.TimeOfDay; var from = game.Camera.transform.position;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.Greater(game.Weather.TimeOfDay, time, "the sun walks on while the world waits behind the title");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.Greater(Vector3.Distance(from, game.Camera.transform.position), 0.01f, "the camera drifts");
            Assert.AreEqual("TERRIBLE", game.Menu.Canvas.transform.Find("Shade/Panel/Wordmark").GetComponentInChildren<Text>().text);

            foreach (var size in Sizes) Shoot(game, "title", size, menu.Canvas);
            Choose(game, "settings"); yield return null; yield return null;
            Assert.IsFalse(menu.OnTitle);
            Choose(game, "back"); yield return null;
            Assert.IsTrue(menu.OnTitle);
        }

        [UnityTest] public IEnumerator Every_Menu_Page_Fits_At_Every_Interface_Size()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            var screens = new[] { Screen.Title, Screen.Settings, Screen.SettingsAudio, Screen.SettingsAccessibility, Screen.Join };
            for (int scale = 0; scale < GameSettings.UiScales.Length; scale++)
            {
                game.Settings.UiScale = scale; game.Settings.Language = scale == 1 ? "cs" : "en"; game.Settings.Save();
                foreach (var screen in screens)
                {
                    menu.Flow.ShowFromSession(screen);
                    menu.Canvas.GetComponent<CanvasScaler>().referenceResolution = DriverHudView.Reference / GameSettings.UiScales[scale];
                    yield return null; yield return null; Canvas.ForceUpdateCanvases();
                    AssertInside(menu.Canvas, screen + " at interface size " + scale);
                }
            }
            game.Settings.Language = "en"; game.Settings.UiScale = 2; game.Settings.Save();
            menu.Flow.ShowFromSession(Screen.SettingsAccessibility); yield return null; yield return null;
            Shoot(game, "settings_large", Sizes[0], menu.Canvas);
        }

        [UnityTest] public IEnumerator Crew_Room_Shows_A_Glyph_For_Each_Station()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            Assert.IsTrue(game.Net.Host(IPAddress.Loopback, 47831, "Anna"));
            yield return null; yield return null;
            Assert.AreEqual(Screen.Lobby, menu.Flow.Current);
            Choose(game, "station." + (int)StationId.Mechanic); yield return null; yield return null; yield return new WaitForSecondsRealtime(0.3f);
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < ShiftHud.Order.Length; i++)
            {
                var row = menu.Canvas.transform.Find("Shade/Panel/station." + (int)ShiftHud.Order[i]);
                Assert.IsNotNull(row, "row for station " + i);
                Assert.AreSame(UiStyle.RoleGlyph(i), row.Find("Mark/Glyph").GetComponent<Image>().sprite, "station " + i + " shows its own glyph");
            }
            AssertInside(menu.Canvas, "crew room");
            foreach (var size in Sizes) Shoot(game, "lobby", size, menu.Canvas);
        }

        [UnityTest] public IEnumerator Shift_Hud_Fits_And_Shows_The_Station_Glyph()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Weather.StartDay(720f, 0.38f);
            game.SpawnBus(new Cruise());
            float end = Time.time + 8f; while (Time.time < end) yield return null;
            Canvas.ForceUpdateCanvases();
            AssertInside(game.ShiftHud.Canvas, "shift hud");
            var plate = game.ShiftHud.Canvas.transform.Find("Station/Plate/Glyph").GetComponent<Image>();
            Assert.IsTrue(plate.enabled); Assert.AreSame(UiStyle.RoleGlyph(0), plate.sprite);
            foreach (var size in Sizes) Shoot(game, "hud", size, game.Hud.Canvas, game.ShiftHud.Canvas);

            game.Settings.UiScale = 2; game.Settings.Save();
            game.Menu.Flow.ShowFromSession(Screen.InShift); yield return null;
            game.Menu.Canvas.GetComponent<CanvasScaler>().referenceResolution = DriverHudView.Reference / GameSettings.UiScales[2];
            game.ShiftHud.Canvas.GetComponent<CanvasScaler>().referenceResolution = DriverHudView.Reference / GameSettings.UiScales[2];
            yield return null; Canvas.ForceUpdateCanvases();
            AssertInside(game.ShiftHud.Canvas, "shift hud at the largest interface size");
            Shoot(game, "hud_large", Sizes[0], game.Hud.Canvas, game.ShiftHud.Canvas);
        }

        static void Choose(DemoGame game, string item)
        {
            Assert.IsTrue(game.Menu.Flow.Navigator.SetFocus(item).IsOk, "no button '" + item + "' on " + game.Menu.Flow.Current);
            game.Menu.Handle(UiAction.Confirm);
        }
    }
}
