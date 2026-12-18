using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>DR-0014 in the demo scene: the whole smoke run, which goes through the menu to level 15 and drives off the route.</summary>
    public class PlayableEnglishPlayModeTests
    {
        float _scale; Scene _previous, _isolated; string _folder;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("PlayableTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            _folder = Path.Combine(Application.temporaryCachePath, "smoke_" + System.Guid.NewGuid().ToString("N"));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            TerribleTransit.CityGen.CityText.English = false;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest, Timeout(400000)] public IEnumerator The_Smoke_Run_Plays_Level_15_Off_The_Route_And_Back()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsFalse(game.AllLevelsOpen, "automated runs keep the levels in order");
            Assert.IsFalse(game.DirectStart);
            game.Storage = SmokeRun.Storage(_folder);
            game.LevelsOn = true; game.AllLevelsOpen = true; game.DirectStart = true; game.FreeRoam = true;
            game.Menu.Reshape();

            var run = game.gameObject.AddComponent<SmokeRun>();
            run.Game = game; run.Folder = _folder; run.QuitWhenDone = false;
            float end = Time.realtimeSinceStartup + SmokeRun.LimitSeconds + 20f;
            while (!run.Done && Time.realtimeSinceStartup < end) yield return null;

            Assert.IsTrue(run.Succeeded, run.Report);
            Assert.AreEqual(SmokeRun.Level, game.ActiveLevel);
            Assert.AreEqual(StationId.Driver, game.Station);
            Assert.IsTrue(File.Exists(Path.Combine(_folder, "smoke.json")));
        }

        [Test] public void The_Smoke_Switch_Takes_A_Folder_And_Is_Not_An_Automated_Run()
        {
            Assert.AreEqual("out", SmokeRun.FolderFrom(new[] { "game.exe", "-ttSmoke", "out" }));
            Assert.IsNull(SmokeRun.FolderFrom(new[] { "game.exe", "-ttSmoke" }));
            Assert.IsNull(SmokeRun.FolderFrom(new[] { "game.exe" }));
            Assert.IsFalse(DemoGame.IsAutomatedArg("-ttSmoke"));
            Assert.IsTrue(DemoGame.IsAutomatedArg("-ttPerf"));
        }
    }
}
