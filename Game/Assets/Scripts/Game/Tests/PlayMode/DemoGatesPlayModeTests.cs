using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>K08: what a demo does not have is not offered by the menus and cannot be taken through the game either.</summary>
    public class DemoGatesPlayModeTests
    {
        Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("DemoGatesTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        [UnityTest] public IEnumerator A_Demo_Offers_The_City_Bus_Only_And_No_Upgrades_Routes_Or_Multiplayer()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            game.ShopOpen = true;
            game.DemoMode = true;

            var title = menu.Flow.ItemsOf(Screen.Title).Select(i => i.Id).ToArray();
            CollectionAssert.DoesNotContain(title, "routes");
            CollectionAssert.DoesNotContain(title, "host");
            CollectionAssert.DoesNotContain(title, "join");
            int city = DepotCatalog.BusIndexOf(Garage.StarterBus);
            CollectionAssert.AreEqual(new[] { "bus." + city, "back" }, menu.Flow.ItemsOf(Screen.Garage).Select(i => i.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "back" }, menu.Flow.ItemsOf(Screen.Upgrades).Select(i => i.Id).ToArray());

            Assert.IsFalse(game.ContractsOpen);
            Assert.IsFalse(game.SelectContract(0));
            int other = (city + 1) % DepotCatalog.Buses.Count;
            Assert.IsNotNull(game.TryTakeBus(other), "refused");
            game.ApplySelection(other, 0);
            Assert.AreEqual(city, game.ShiftBus);
            string before = game.Shop.Write();
            game.TryBuyUpgrade(default(UpgradeKind));
            Assert.AreEqual(before, game.Shop.Write(), "nothing bought");
        }

        IEnumerator LoadDemoEdition()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.DemoMode = true;
        }

        [UnityTest] public IEnumerator Passing_The_Last_Demo_Shift_Does_Not_Offer_The_Sixth()
        {
            yield return LoadDemoEdition();
            _game.LevelsOn = true; _game.AllLevelsOpen = true;
            Assert.IsTrue(_game.SelectLevel(_game.LevelCount));
            _game.SpawnBus(new Idle());
            yield return new WaitForFixedUpdate();
            typeof(LevelRun).GetProperty(nameof(LevelRun.Status)).SetValue(_game.Run, LevelStatus.Passed);
            typeof(DemoGame).GetMethod("FinishLevel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(_game, null);
            Assert.AreEqual(_game.LevelCount, _game.SelectedLevel, "restart must replay a demo shift, not level " + (_game.LevelCount + 1));
        }

        [UnityTest, Timeout(400000)] public IEnumerator The_Smoke_Run_Also_Passes_On_The_Demo_Edition()
        {
            yield return LoadDemoEdition();
            var folder = System.IO.Path.Combine(Application.temporaryCachePath, "demo_smoke_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                _game.Storage = SmokeRun.Storage(folder);
                _game.LevelsOn = true; _game.AllLevelsOpen = true; _game.DirectStart = true; _game.FreeRoam = true;
                _game.Menu.Reshape();
                var run = _game.gameObject.AddComponent<SmokeRun>();
                run.Game = _game; run.Folder = folder; run.QuitWhenDone = false;
                float end = Time.realtimeSinceStartup + SmokeRun.LimitSeconds + 20f;
                // the person at the PC keeps their mouse: where it rests must not move the run's menu focus
                for (int i = 0; i < 10; i++) yield return null;
                var pointer = UnityEngine.EventSystems.EventSystem.current.GetComponent<UnityEngine.EventSystems.BaseInputModule>();
                Assert.IsFalse(pointer.enabled, "the real pointer is off while the run drives");
                while (!run.Done && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsTrue(run.Succeeded, run.Report);
                yield return null;
                Assert.IsTrue(pointer.enabled, "and back afterwards");
                Assert.AreEqual(_game.LevelCount, _game.ActiveLevel);
            }
            finally
            {
                GameKeys.Reset();
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        [UnityTest] public IEnumerator A_Smoke_Run_That_Is_Closed_Part_Way_Still_Says_So()
        {
            yield return LoadDemoEdition();
            var folder = System.IO.Path.Combine(Application.temporaryCachePath, "smoke_closed_" + System.DateTime.Now.Ticks);
            try
            {
                _game.Storage = SmokeRun.Storage(folder);
                var run = _game.gameObject.AddComponent<SmokeRun>();
                run.Game = _game; run.Folder = folder; run.QuitWhenDone = false;
                yield return null; yield return null;
                run.Closing();                                   // what Application.quitting calls
                Assert.IsTrue(run.Done);
                var report = System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "smoke.json"));
                StringAssert.Contains("closed from outside during step title", report);
            }
            finally
            {
                GameKeys.Reset();
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }
    }
}
