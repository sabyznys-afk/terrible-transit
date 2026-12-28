using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// What the interface costs, measured in the editor: graphics and mesh vertices on screen and managed bytes allocated per
    /// frame on the title, a settings page and in a running shift. It writes numbers and judges nothing. Ignored unless
    /// TT_UI_COST names a file. Editor numbers are not player numbers; compare two runs on the same machine only.
    /// </summary>
    public class UiCostPlayModeTests
    {
        sealed class Pad : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? 0.3f : 0f;
        }

        static readonly string Out = Environment.GetEnvironmentVariable("TT_UI_COST");
        Scene _previous, _isolated;
        DemoGame _game;
        GameSettings _saved;
        float _scale;

        [SetUp] public void SetUp()
        {
            if (string.IsNullOrEmpty(Out)) Assert.Ignore("set TT_UI_COST to a file to measure the interface");
            GameKeys.Reset(); _scale = Time.timeScale; _saved = GameSettings.Load();
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_isolated.IsValid()) yield break;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default; Time.timeScale = _scale; _saved.Save(); GameSettings.Load();
        }

        [UnityTest, Timeout(900000)] public IEnumerator Interface_Cost()
        {
            var s = GameSettings.Load(); s.Language = "en"; s.UiScale = 0; s.Captions = false; s.ReducedMotion = false; s.Save();
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("UiCost", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.RoadEvents = false; _game.Depot.Enabled = false; _game.LevelsOn = true; _game.StationHuds = true; _game.TutorialOn = false;

            var report = new StringBuilder("state;graphics;texts;vertices;gc_bytes_per_frame_median;gc_bytes_per_frame_mean\n");
            _game.Menu.Flow.ShowFromSession(Screen.Title);
            yield return Measure("title", report);
            _game.Menu.Flow.ShowFromSession(Screen.SettingsAccessibility);
            yield return Measure("settings_accessibility", report);
            _game.SpawnBus(new Pad()); _game.WalkControls = () => default;
            _game.Menu.Flow.ShowFromSession(Screen.InShift);
            yield return null;
            _game.ShiftHud.ShowHelp(false);
            _game.TakeStationFor(_game.Me, StationId.Driver);
            yield return Measure("hud_driver", report);
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            yield return Measure("hud_mechanic", report);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Out)));
            File.WriteAllText(Out, report.ToString());
        }

        IEnumerator Measure(string state, StringBuilder report)
        {
            for (int i = 0; i < 90; i++) yield return null;
            var samples = new List<long>(600);
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                for (int i = 0; i < 600; i++) { yield return null; samples.Add(recorder.LastValue); }
            var graphics = Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None)
                .Where(g => g.isActiveAndEnabled && g.canvas != null && g.canvas.enabled).ToList();
            long vertices = 0;
            foreach (var g in graphics)
            {
                var mesh = g.canvasRenderer.GetMesh();
                if (mesh != null) vertices += mesh.vertexCount;
            }
            var sorted = samples.OrderBy(v => v).ToList();
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2};{3};{4};{5:0}",
                state, graphics.Count, graphics.Count(g => g is Text), vertices, sorted[sorted.Count / 2], samples.Average()));
        }
    }
}
