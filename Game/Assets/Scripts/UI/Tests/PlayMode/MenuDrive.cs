using System.Collections;
using NUnit.Framework;
using TerribleTransit.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// Boots the real demo scene (as the Game PlayMode tests do) and drives the real MenuController with keys pressed through the
    /// GameKeys seam, the path a player's keyboard and pad buttons take (the project uses the legacy Input Manager, not the Input System).
    /// </summary>
    public sealed class MenuDrive
    {
        public const KeyCode PadSubmit = KeyCode.JoystickButton0, PadCancel = KeyCode.JoystickButton1, PadStart = KeyCode.JoystickButton7;
        Scene _previous, _isolated; string _language, _cameraMode; int _scale; bool _steady;
        public DemoGame Game { get; private set; }
        public MenuController Menu => Game.Menu;

        public IEnumerator Load(string sceneName)
        {
            var saved = GameSettings.Load(); _language = saved.Language; _scale = saved.UiScale; _cameraMode = saved.CameraMode; _steady = saved.SteadyCamera;
            GameKeys.Reset();
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene(sceneName, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            Game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsNotNull(Game, "the demo scene has a DemoGame");
        }

        public IEnumerator Unload()
        {
            GameKeys.Reset();
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            var settings = GameSettings.Load(); settings.Language = _language; settings.UiScale = _scale; settings.CameraMode = _cameraMode; settings.SteadyCamera = _steady; settings.Save();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default; Time.timeScale = 1f;
        }

        /// <summary>One key press: down in the next frame, up the frame after (UiInput reacts to the edge only).</summary>
        public static IEnumerator Press(KeyCode key) { GameKeys.Press(key); yield return null; yield return null; }

        public string Focused => Menu.Flow.Navigator.FocusedId;

        /// <summary>Moves focus with Down (keyboard arrow) until the item is focused; fails if it never gets there.</summary>
        public IEnumerator FocusWith(string id, KeyCode down = KeyCode.DownArrow)
        {
            int count = Menu.Flow.ItemsOf(Menu.Flow.Current).Count;
            for (int i = 0; i <= count && Focused != id; i++) yield return Press(down);
            Assert.AreEqual(id, Focused, "could not reach '" + id + "' on " + Menu.Flow.Current + " with " + down);
        }

        /// <summary>Focus the item by keys, then confirm it with the given key.</summary>
        public IEnumerator Pick(string id, KeyCode confirm = KeyCode.Return)
        {
            yield return FocusWith(id);
            yield return Press(confirm);
        }

        public static IEnumerator Until(System.Func<bool> done, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        /// <summary>The drawn row of an item on the current page.</summary>
        public GameObject Row(string id)
        {
            var row = Menu.Canvas.transform.Find("Shade/Panel/" + id);
            Assert.IsNotNull(row, "no row '" + id + "' drawn on " + Menu.Flow.Current);
            return row.gameObject;
        }

        public static PointerEventData Pointer()
        {
            var system = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
            Assert.IsNotNull(system, "the menu needs an EventSystem for the mouse");
            return new PointerEventData(system) { button = PointerEventData.InputButton.Left };
        }

        /// <summary>The mouse moves over a row (what the GraphicRaycaster sends on hover).</summary>
        public void Hover(string id) => ExecuteEvents.Execute(Row(id), Pointer(), ExecuteEvents.pointerEnterHandler);

        /// <summary>The mouse clicks a row: the row's real Button receives the click.</summary>
        public void Click(string id)
        {
            var row = Row(id);
            Assert.IsNotNull(row.GetComponent<Button>(), "row '" + id + "' is a button");
            ExecuteEvents.Execute(row, Pointer(), ExecuteEvents.pointerClickHandler);
        }

        public IEnumerator ToTitle()
        {
            Menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.AreEqual(Screen.Title, Menu.Flow.Current);
            Assert.IsTrue(Menu.Open);
        }
    }
}
