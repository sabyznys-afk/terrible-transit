using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// F03: every station's HUD with the team layers on, laid out at 1280x800 during a level in the free-driving city: the panels are there,
    /// inside the screen, apart from one another and clear of the middle of the view, and no text is cut or smaller than 14 px.
    /// The free-driving map's two-line key help (13 px, older than F03) is the one text not held to the size floor.
    /// </summary>
    public class StationHudLayoutPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        const int MinPx = 14;
        static readonly Rect Centre = new Rect(440f, 260f, 400f, 180f);
        float _scale; Scene _previous, _isolated; DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("StationHudLayoutTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Start(bool tutorial)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.Depot.Enabled = false;
            _game.StationHuds = true; _game.TutorialOn = tutorial; _game.FreeRoam = true; _game.LevelsOn = true; _game.TidyHud = false;
            Assert.IsTrue(_game.SelectLevel(1));
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            if (tutorial) _game.BeginTutorial();
            yield return new WaitForSeconds(0.3f);
            _game.ShiftHud.ShowHelp(false);
            AtReferenceSize();
        }

        /// <summary>Puts every canvas at exactly 1280x800 units, whatever the test window is.</summary>
        static void AtReferenceSize()
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                var scaler = canvas.GetComponent<CanvasScaler>(); if (scaler == null) continue;
                scaler.enabled = false; canvas.renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)canvas.transform; rt.sizeDelta = new Vector2(1280f, 800f); rt.localScale = Vector3.one; rt.position = Vector3.zero; rt.rotation = Quaternion.identity;
            }
        }

        [UnityTest] public IEnumerator Each_Station_Hud_Is_Readable_At_1280x800(
            [Values(StationId.Driver, StationId.Navigator, StationId.Conductor, StationId.Entertainer, StationId.DoorOperator, StationId.RoofOperator, StationId.Supervisor, StationId.Mechanic)] StationId station)
        {
            yield return Start(false);
            _game.TakeStationFor(_game.Me, station);
            yield return new WaitForSeconds(0.3f);
            AtReferenceSize();                  // views made for this station too
            yield return new WaitForSeconds(0.25f);

            var names = Check(station.ToString());
            if (station == StationId.Driver)
            {
                Assert.IsNull(_game.StationHudShown, "the driver has the driver HUD");
                CollectionAssert.Contains(names, "DriverHud");
            }
            else
            {
                Assert.AreEqual(station, _game.StationHudShown);
                CollectionAssert.Contains(names, "StationHud." + HudCatalogue.PanelIdFor(station));
            }
            CollectionAssert.Contains(names, "NeedsBoard");

            var key = KeyBindings.Active.Primary(KeyBindings.Ping);
            GameKeys.Hold(key); yield return null; yield return null;
            AtReferenceSize(); yield return null;
            Assert.IsTrue(_game.PingModel.IsOpen);
            var problems = new List<string>(); Texts(_game.PingHud.Canvas, problems);
            CollectionAssert.IsEmpty(problems, "ping wheel:\n" + string.Join("\n", problems));
            GameKeys.Release(key); yield return null;
        }

        [UnityTest] public IEnumerator The_Tutorial_Strip_And_The_Needs_Board_Do_Not_Stack()
        {
            yield return Start(true);
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            yield return new WaitForSeconds(0.3f);
            AtReferenceSize(); yield return new WaitForSeconds(0.25f);
            var names = Check("tutorial");
            CollectionAssert.Contains(names, "TutorialHud");
            CollectionAssert.DoesNotContain(names, "NeedsBoard");
        }

        /// <summary>Compares the panels and reads every text; returns the panel names.</summary>
        List<string> Check(string when)
        {
            Canvas.ForceUpdateCanvases();
            var panels = new List<KeyValuePair<string, Rect>>(); var names = new List<string>(); var problems = new List<string>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled || canvas.GetComponent<CanvasScaler>() == null) continue;
                var parts = canvas.transform.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy && !t.name.EndsWith("Shadow") && t.GetComponentInChildren<Graphic>(false) != null
                        && (!t.TryGetComponent<CanvasGroup>(out var faded) || faded.alpha > 0f))      // put away = faded out
                    .Select(t => (RectTransform)t).ToList();
                if (parts.Count == 0) continue;
                Texts(canvas, problems);
                if (canvas.name == "ShiftHud" || canvas.name == "FreeRoamHud")
                    panels.AddRange(parts.Select(p => new KeyValuePair<string, Rect>(p.name, In(canvas, p))));
                else if (canvas.name == "DriverHud")        // bare text on the ShiftHud's cards: each line is its own panel
                {
                    names.Add(canvas.name);
                    panels.AddRange(canvas.GetComponentsInChildren<Text>(false).Where(t => t.enabled && !string.IsNullOrEmpty(t.text))
                        .Select(t => new KeyValuePair<string, Rect>("DriverHud/" + t.name, In(canvas, t.rectTransform))));
                }
                else panels.Add(new KeyValuePair<string, Rect>(canvas.name, parts.Select(p => In(canvas, p)).Aggregate((a, b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax)))));
            }
            names.AddRange(panels.Select(p => p.Key));

            var screen = new Rect(-1f, -1f, 1282f, 802f);
            for (int i = 0; i < panels.Count; i++)
            {
                var a = panels[i];
                if (!screen.Contains(a.Value.min) || !screen.Contains(a.Value.max)) problems.Add(a.Key + " leaves the screen " + a.Value);
                if (a.Value.Overlaps(Centre)) problems.Add(a.Key + " covers the middle of the view " + a.Value);
                for (int j = i + 1; j < panels.Count; j++)
                {
                    var b = panels[j];
                    if (OnItsCard(a.Key, b.Key) || OnItsCard(b.Key, a.Key)) continue;
                    if (a.Value.Overlaps(b.Value)) problems.Add(a.Key + " " + a.Value + " overlaps " + b.Key + " " + b.Value);
                }
            }
            CollectionAssert.IsEmpty(problems, when + ":\n" + string.Join("\n", problems));
            return names;
        }

        // the driver HUD's lines lie on the ShiftHud's cards on purpose
        static bool OnItsCard(string text, string card) => text.StartsWith("DriverHud/") && (card == "SpeedCard" || card == "WarnCard");

        static void Texts(Canvas canvas, List<string> problems)
        {
            foreach (var t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                string at = canvas.name + "/" + t.transform.parent.name + "/" + t.name + " \"" + t.text + "\"";
                // generated afresh at this canvas's scale: the cached generator may still hold the small test window's layout
                var settings = t.GetGenerationSettings(t.rectTransform.rect.size);
                var generator = new TextGenerator(); generator.Populate(t.text, settings);
                int size = t.resizeTextForBestFit ? Mathf.RoundToInt(generator.fontSizeUsedForBestFit / settings.scaleFactor) : t.fontSize;
                if (size < MinPx && canvas.name != "FreeRoamHud") problems.Add(at + ": " + size + " px");
                if (t.text.IndexOf('<') < 0 && generator.characterCountVisible < t.text.TrimEnd().Length) problems.Add(at + ": cut off");
                var r = In(canvas, t.rectTransform);
                if (r.xMin < -1f || r.yMin < -1f || r.xMax > 1281f || r.yMax > 801f) problems.Add(at + ": outside the screen " + r);
            }
        }

        /// <summary>A rectangle in the canvas's own 1280x800, measured from the top left.</summary>
        static Rect In(Canvas canvas, RectTransform t)
        {
            var corners = new Vector3[4]; t.GetWorldCorners(corners);
            Vector3 lo = canvas.transform.InverseTransformPoint(corners[0]), hi = canvas.transform.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(lo.x + 640f, 400f - hi.y, hi.x + 640f, 400f - lo.y);
        }
    }
}
