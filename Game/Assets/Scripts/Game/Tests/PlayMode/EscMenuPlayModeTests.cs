using System.Collections;
using NUnit.Framework;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Esc through the key seam (GameKeys), the way a player's key arrives: over the depot yard and over a running shift.</summary>
    public class EscMenuPlayModeTests
    {
        Scene _previous, _isolated;

        IEnumerator Load()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("EscTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
        }

        static void Choose(DemoGame game, string item)
        {
            Assert.IsTrue(game.Menu.Flow.Navigator.SetFocus(item).IsOk, "no button '" + item + "' on " + game.Menu.Flow.Current);
            game.Menu.Handle(UiAction.Confirm);
        }

        static IEnumerator Esc() { GameKeys.Press(KeyCode.Escape); yield return null; }

        static IEnumerator Cycle(DemoGame game, bool depot)
        {
            var menu = game.Menu;
            Assert.IsFalse(menu.Open, "the game is on screen, no menu");
            Assert.AreEqual(depot, game.InDepot);

            yield return Esc();
            Assert.IsTrue(menu.Open, "Esc opens the menu and it stays open"); Assert.AreEqual(Screen.InShift, menu.Flow.Current);
            yield return null;
            Assert.IsTrue(menu.Open, "still open one frame later");

            yield return Esc();
            Assert.IsFalse(menu.Open, "Esc again resumes");
            yield return null; yield return null;
            Assert.IsFalse(menu.Open);
            Assert.AreEqual(1f, Time.timeScale);

            yield return Esc();
            Assert.IsTrue(menu.Open, "and opens again");
            Choose(game, "settings"); yield return null;
            Assert.AreEqual(Screen.Settings, menu.Flow.Current);
            yield return Esc();
            Assert.AreEqual(Screen.InShift, menu.Flow.Current, "Esc in the settings goes back to the pause menu");
            Assert.IsTrue(menu.Open);

            Choose(game, "leave"); yield return null; yield return null;
            Assert.AreEqual(Screen.Title, menu.Flow.Current, "Leave reaches the title");
            Assert.IsFalse(game.InDepot);
        }

        [UnityTest] public IEnumerator Esc_Over_A_Shift_Pauses_Resumes_Opens_Settings_And_Leaves()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            yield return Cycle(game, false);
        }

        [UnityTest] public IEnumerator Esc_Over_The_Depot_Pauses_Resumes_Opens_Settings_And_Leaves()
        {
            yield return Load();
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true;      // automated runs skip the yard; the player does not
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            yield return Cycle(game, true);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
            Time.timeScale = 1f;
        }
    }
}
