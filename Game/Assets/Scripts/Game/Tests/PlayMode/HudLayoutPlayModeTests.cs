using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// The HUD a player alone at the wheel gets, laid out at 1280x800: the essentials only until the details are asked for,
    /// no team layers, one controls hint, no panel over another.
    /// </summary>
    public class HudLayoutPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        // the middle of the windscreen, in 1280x800 top-left coordinates
        static readonly Rect Centre = new Rect(440f, 260f, 400f, 180f);

        float _scale; Scene _previous, _isolated; DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("HudLayoutTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.Depot.Enabled = false;
        }

        IEnumerator Start(bool played)
        {
            yield return Load();
            _game.StationHuds = true; _game.TutorialOn = true; _game.FreeRoam = true; _game.LevelsOn = true; _game.TidyHud = played;
            Assert.IsTrue(_game.SelectLevel(1));
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTest] public IEnumerator A_Closed_Ping_Wheel_Is_Not_Drawn()
        {
            yield return Start(false);
            Assert.IsNotNull(_game.PingHud);
            Assert.IsFalse(_game.PingHud.Canvas.transform.Find("Wheel").gameObject.activeSelf, "nobody holds the ping key");
        }

        [UnityTest] public IEnumerator The_Drivers_Own_Plate_Is_Put_Away_While_Moving_And_Comes_Back()
        {
            yield return Start(true);
            var hud = _game.ShiftHud; var view = _game.View;
            hud.DeclutterDriver = true;
            hud.Compact = false;          // this is about the moving bus; the tidy HUD also puts the plate away once it has been read
            var plate = hud.Canvas.transform.Find("Station").GetComponent<RectTransform>();
            float Shown(float kph, DoorState door = DoorState.Closed, StationId station = StationId.Driver)
            {
                view.SpeedKph = kph; view.Door = door;
                hud.Render(view, _game.Me, station, null, DemoShift.Capacity, 0f, "");
                var group = plate.GetComponent<CanvasGroup>(); return group == null ? 1f : group.alpha;
            }
            Assert.AreEqual(1f, Shown(0f), "standing");
            Assert.AreEqual(0f, Shown(30f), "under way");
            Assert.AreEqual(0f, Shown(5f), "slowing: it does not flicker back");
            Assert.AreEqual(1f, Shown(1f), "all but stopped");
            Assert.AreEqual(1f, Shown(30f, DoorState.Open), "an open door is worth saying");
            Assert.AreEqual(1f, Shown(30f, station: StationId.Conductor), "other stations keep theirs");
        }

        [UnityTest] public IEnumerator The_Rest_Is_Put_Away_Until_Asked_For_By_Key_Or_Pad()
        {
            yield return Start(true);
            _game.SkipTutorial();
            var hud = _game.ShiftHud;
            hud.PlateSeconds = 0f; hud.PeekSeconds = 0f;                // nothing lingers: what stands now stands for good
            _game.TakeStationFor(_game.Me, StationId.Mechanic); yield return new WaitForSeconds(0.25f);
            Assert.IsFalse(hud.StationQuiet, "a job with something to press keeps its plate");
            _game.TakeStationFor(_game.Me, StationId.Driver); yield return new WaitForSeconds(0.25f);

            Assert.IsFalse(_game.DetailsShown);
            Assert.IsTrue(hud.StationQuiet, "the driver's plate only says what the dial says");
            Assert.IsFalse(hud.CrewShown, "no roster");
            Assert.IsFalse(_game.RoamHud.MapShown, "no map while on the route");
            Assert.IsTrue(_game.Hud.Small, "the small speed instrument");
            StringAssert.Contains("/", hud.CrowdText, "the counts are still written, only not drawn");

            var keys = KeyBindings.Active;
            foreach (var key in new[] { keys.Primary(KeyBindings.Details), keys.Secondary(KeyBindings.Details) })
            {
                GameKeys.Press(key); yield return null; yield return null; yield return new WaitForSeconds(0.25f);
                Assert.IsTrue(_game.DetailsShown, key + " shows the details");
                Assert.IsTrue(hud.CrewShown, "the roster");
                Assert.IsTrue(_game.RoamHud.MapShown, "the map");
                Assert.IsFalse(hud.StationQuiet, "the plate");
                GameKeys.Press(key); yield return null; yield return null; yield return new WaitForSeconds(0.25f);
                Assert.IsFalse(_game.DetailsShown, key + " puts them away again");
                Assert.IsFalse(hud.CrewShown);
            }
        }

        [UnityTest] public IEnumerator Solo_Player_Gets_No_Team_Layers_And_No_Overlapping_Panels()
        {
            yield return Start(true);
            _game.SkipTutorial();                 // day 1 starts the tutorial by itself; this test is about the start hint, the tutorial is begun by hand below
            _game.ShowStartHint();
            yield return new WaitForSeconds(0.3f);

            var ping = KeyBindings.Active.Primary(KeyBindings.Ping); GameKeys.Hold(ping); yield return null; yield return null;
            Assert.IsNull(_game.PingHud, "alone there is nobody to ping");
            GameKeys.Release(ping); yield return null;
            Assert.IsNull(_game.NeedsBoardHud);
            _game.ShiftHud.PlateSeconds = 1000f;           // keep the station plate up, so it is measured with the rest
            _game.TakeStationFor(_game.Me, StationId.Mechanic); yield return new WaitForSeconds(0.25f);
            Assert.IsNull(_game.StationHudShown, "no station plate alone");
            _game.TakeStationFor(_game.Me, StationId.Driver); yield return new WaitForSeconds(0.25f);

            Assert.IsFalse(_game.ShiftHud.HelpShown, "the old key help starts hidden");
            Assert.IsTrue(_game.StartHintShown);
            yield return Check("start hint", "StartHint");

            var help = KeyBindings.Active.Primary(KeyBindings.Help); GameKeys.Press(help); yield return null; yield return null;
            yield return new WaitForSeconds(0.25f);
            Assert.IsTrue(_game.ShiftHud.HelpShown, "H shows the key help");
            Assert.IsFalse(_game.StartHintShown, "one controls hint at a time");
            yield return Check("key help", "Help");

            _game.ShiftHud.ShowHelp(false);
            yield return new WaitForSeconds(0.25f);
            yield return Check("first shift", "TutorialHud");

            _game.BeginTutorial(); _game.ShowStartHint();
            yield return new WaitForSeconds(0.25f);
            Assert.IsFalse(_game.StartHintShown, "the tutorial is the hint");
            _game.ShiftHud.ShowHelp(true);
            yield return new WaitForSeconds(0.25f);
            yield return Check("tutorial and key help", "TutorialHud");

            _game.ToggleDetails();                 // everything at once: the roster, the map, the full route card
            yield return new WaitForSeconds(0.25f);
            yield return Check("details", "TutorialHud");
        }

        /// <summary>Puts every canvas at exactly 1280x800 units, raises three long alerts and compares the panels.</summary>
        IEnumerator Check(string when, string expected)
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                var scaler = canvas.GetComponent<CanvasScaler>(); if (scaler == null) continue;
                scaler.enabled = false; canvas.renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)canvas.transform; rt.sizeDelta = new Vector2(1280f, 800f); rt.localScale = Vector3.one; rt.position = Vector3.zero; rt.rotation = Quaternion.identity;
            }
            yield return null; yield return null;
            var hud = _game.ShiftHud;
            hud.EventLines.Clear();
            for (int i = 0; i < 3; i++) hud.EventLines.Add("Karaoke hijack (40 s): someone grabbed the microphone and will not give it back, switch the sound off before the riders walk out");
            hud.Render(_game.View, _game.Me, _game.Station, null, DemoShift.Capacity, 0f, "Drive: W, A, S, D\nLeave the seat: F\nWalk to a station: 1 to 8\nRestart route: R");
            Canvas.ForceUpdateCanvases();

            var panels = new List<KeyValuePair<string, Rect>>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled || canvas.GetComponent<CanvasScaler>() == null) continue;
                // a panel that is put away (faded out, not switched off) is not on the screen
                var parts = canvas.transform.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy && !t.name.EndsWith("Shadow") && t.GetComponentInChildren<Graphic>(false) != null
                        && (!t.TryGetComponent<CanvasGroup>(out var faded) || faded.alpha > 0f))
                    .Select(t => (RectTransform)t).ToList();
                if (parts.Count == 0) continue;
                if (canvas.name == "ShiftHud")      // its speed and warning cards lie behind the driver HUD's text on purpose
                    panels.AddRange(parts.Select(p => new KeyValuePair<string, Rect>(p.name, In(canvas, p))));
                else if (canvas.name == "FreeRoamHud")
                    panels.AddRange(parts.Select(p => new KeyValuePair<string, Rect>(p.name, In(canvas, p))));
                else if (canvas.name != "DriverHud")
                    panels.Add(new KeyValuePair<string, Rect>(canvas.name, parts.Select(p => In(canvas, p)).Aggregate((a, b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax)))));
            }
            var names = panels.Select(p => p.Key).ToList();
            foreach (var must in new[] { "Route", "Alerts", "Station", "SpeedCard" }) CollectionAssert.Contains(names, must, when);
            foreach (var asked in new[] { "Crew", "Map" })
                if (_game.DetailsShown) CollectionAssert.Contains(names, asked, when);
                else CollectionAssert.DoesNotContain(names, asked, when + ": only on request");
            if (_game.DetailsShown) CollectionAssert.Contains(names, "Arrow", when);
            CollectionAssert.Contains(names, expected, when);
            foreach (var no in new[] { "PingWheel", "NeedsBoard" }) CollectionAssert.DoesNotContain(names, no, when);
            Assert.IsFalse(names.Any(n => n.StartsWith("StationHud.")), when + ": no station plate");

            var screen = new Rect(-1f, -1f, 1282f, 802f);
            var problems = new List<string>();
            for (int i = 0; i < panels.Count; i++)
            {
                var a = panels[i];
                if (!screen.Contains(a.Value.min) || !screen.Contains(a.Value.max)) problems.Add(a.Key + " leaves the screen " + a.Value);
                if (a.Value.Overlaps(Centre)) problems.Add(a.Key + " covers the middle of the windscreen " + a.Value);
                for (int j = i + 1; j < panels.Count; j++)
                    if (a.Value.Overlaps(panels[j].Value)) problems.Add(a.Key + " " + a.Value + " overlaps " + panels[j].Key + " " + panels[j].Value);
            }
            var alerts = hud.Canvas.transform.Find("Alerts").GetComponentInChildren<Text>();
            if (alerts.cachedTextGenerator.characterCountVisible < alerts.text.TrimEnd().Length) problems.Add("the alerts are cut off");
            CollectionAssert.IsEmpty(problems, when + ":\n" + string.Join("\n", problems));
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
