using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// K08: a bot plays the five demo shifts in the demo scene, solo: it only drives, through the driver input, and Clunky Auto does the
    /// rest, as for a solo player who never leaves the wheel. Road events, breakdowns and passenger cards are on as in a played demo.
    /// Frames have a fixed length, so the run does not depend on the machine. The measured time is the shift clocks only: no menus,
    /// result pages or retries, and a bot drives more evenly than a person.
    /// </summary>
    public class DemoPlaythroughBotPlayModeTests
    {
        const float Frame = 0.2f;
        const float MinMinutes = 50f, MaxMinutes = 70f;          // "about 60 minutes"

        /// <summary>Slows to every next stop and drives on once the doors have shut.</summary>
        sealed class Driver : IInputService, IAxisInputSource
        {
            public DemoGame Game;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p)
            {
                if (Game.Shift == null) return 0f;
                int next = Game.Shift.NextStop;
                float target = 0f;
                if (next >= 0)
                {
                    float ahead = Mathf.Max(0f, Game.Shift.StopDistance(next) - Game.BusDistance - 2f);
                    target = Mathf.Min(13f, Mathf.Sqrt(2f * 1.2f * ahead) + (ahead > 0f ? 0.3f : 0f));
                }
                float speed = Game.Bus.Controller.Bus.SpeedKph / 3.6f;
                // the driver input ignores the first part of an axis (dead zone), so ask for that much more
                float dead = new DriverInputSettings().Deadzone;
                // pedals are progressive (a light foot also pulls away gently): like a driver, press right down until nearly there
                if (a == DriverActions.Throttle) return target <= 0f ? 0f : speed < target - 1.5f ? 1f : dead + (1f - dead) * target / DriverLogic.MaxSpeedMps;
                if (a == DriverActions.Brake) return speed > target + 1f || target <= 0f ? 1f : 0f;
                return 0f;
            }
        }

        float _capture, _scale; Scene _previous, _isolated; DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _capture = Time.captureDeltaTime; _scale = Time.timeScale; _previous = SceneManager.GetActiveScene();
            Time.captureDeltaTime = Frame; Time.timeScale = 1f;
            _isolated = SceneManager.CreateScene("DemoBotTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.captureDeltaTime = _capture; Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        [UnityTest, Timeout(1800000)] public IEnumerator A_Bot_Passes_The_Five_Demo_Shifts_In_About_An_Hour()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsFalse(_game.KeepProgress, "tests must not touch the player's save");
            _game.LevelsOn = true; _game.DemoMode = true;
            _game.BreakdownsOn = _game.DirectorEvents = _game.ArchetypeCards = _game.RecoveryOn = true;
            _game.Camera.enabled = false;          // nobody is looking; the logic does not need the picture
            // outside batch mode the title screen and the results page would stop the clock: go straight to the road and stay there
            _game.Menu.ShowResultsAfterShift = false;
            _game.Menu.Flow.ShowFromSession(TerribleTransit.UI.Screen.InShift);
            yield return null;
            Assert.AreEqual(DemoPlan.Shifts, _game.LevelCount);

            var driver = new Driver { Game = _game };
            var report = new List<string>(); float total = 0f;
            for (int n = 1; n <= DemoPlan.Shifts; n++)
            {
                Assert.IsTrue(_game.SelectLevel(n), "shift " + n + " is open after the one before; " + string.Join("; ", report));
                _game.SpawnBus(driver);
                var run = _game.Run;
                Assert.IsNotNull(run);
                Assert.AreEqual(DemoPlan.Legs.Count, run.Rules.Legs.Count);
                var legs = new HashSet<int>();
                int frames = 0, most = Mathf.CeilToInt((run.Rules.TimeLimitSec + 60f) / Frame);
                while (!_game.LevelOver)
                {
                    Assert.Less(frames++, most, "shift " + n + " never ended (leg " + run.Leg + ", " + _game.BusDistance + " m)");
                    if (legs.Add(run.Leg)) Assert.AreEqual(_game.LineOf(run.Rules.Legs[run.Leg]), _game.ShiftRoute, "shift " + n + " leg " + run.Leg);
                    yield return null;
                }
                report.Add($"shift {n}: {run.Status} {run.Reason} {run.ElapsedSec / 60f:0.0} min (limit {run.Rules.TimeLimitSec / 60f:0.0}), missed {run.MissedStops}, angry {run.Angry}/{run.Rules.MaxAngry}");
                Debug.Log("[K08] " + report[report.Count - 1]);
                Assert.AreEqual(LevelStatus.Passed, run.Status, report[report.Count - 1]);
                Assert.AreEqual(DemoPlan.Legs.Count, legs.Count, "both routes were driven");
                total += run.ElapsedSec;
                yield return null;
            }
            Debug.Log($"[K08] demo playthrough: {total / 60f:0.0} simulated minutes");
            Assert.AreEqual(DemoPlan.Shifts, _game.Progress.PassedCount);
            Assert.That(total / 60f, Is.InRange(MinMinutes, MaxMinutes), string.Join("; ", report));
        }
    }
}
