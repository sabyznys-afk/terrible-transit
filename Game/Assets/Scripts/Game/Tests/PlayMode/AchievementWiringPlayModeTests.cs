using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using TerribleTransit.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>E08: a booked shift unlocks an achievement once and the unlock is kept in the save; the later facts are off by default. The save is a temporary folder.</summary>
    public class AchievementWiringPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated; DemoGame _game; string _folder;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("AchievementWiringTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            _folder = Path.Combine(Path.GetTempPath(), "tt_e08_game_" + Guid.NewGuid().ToString("N"));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        IEnumerator FinishShift()
        {
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            _game.Shift.EndShift();
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTest] public IEnumerator A_Booked_Shift_Unlocks_Once_And_The_Unlock_Is_Saved()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.Depot.Enabled = false;
            Assert.IsFalse(_game.ExtraAchievementFacts);
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.KeepProgress = true; _game.LoadCompany();

            int fired = 0; _game.Achievements.Unlocked += d => { if (d.Id == "first_shift") fired++; };
            yield return FinishShift();
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_shift"));
            yield return FinishShift();
            Assert.AreEqual(1, fired, "exactly once");

            _game.LoadCompany();
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_shift"), "the unlock is in the save");
        }
    }
}
