using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>F02: a finished solo shift opens the results page, and Play again starts a clean shift.</summary>
    public class SoloResultsMenuPlayModeTests
    {
        sealed class Throttle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? 1f : 0f;
        }

        float _scale; Scene _previous, _isolated;

        [SetUp] public void SetUp()
        {
            _scale = Time.timeScale; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("SoloResultsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        [UnityTest] public IEnumerator Results_Page_Opens_After_A_Solo_Shift_And_Plays_Again()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            menu.ShowResultsAfterShift = true;
            menu.Flow.ShowFromSession(Screen.InShift);
            game.SpawnBus(new Throttle());

            Time.timeScale = 10f;
            float end = Time.time + 600f;
            while (menu.Flow.Current != Screen.Results) { Assert.Less(Time.time, end, "results page (bus at " + game.BusDistance + " m)"); yield return null; }
            yield return null; yield return null;
            Assert.IsTrue(menu.Open);
            StringAssert.Contains(game.Text("game.result.cash").Replace("{0}", game.ShiftCash.ToString()), menu.Body);
            var items = menu.Flow.ItemsOf(Screen.Results);
            CollectionAssert.IsSubsetOf(new[] { "again", "title" }, items.Select(i => i.Id).ToArray());

            menu.Flow.Navigator.SetFocus("again");
            menu.Handle(TerribleTransit.UI.UiAction.Confirm);
            yield return null; yield return null;
            Assert.AreEqual(Screen.InShift, menu.Flow.Current);
            Assert.AreEqual(0, game.ShiftStars);
            Assert.AreEqual(1, game.Company.Shifts, "booked once");
        }
    }
}
