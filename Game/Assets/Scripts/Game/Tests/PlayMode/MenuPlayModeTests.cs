using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The real menu on the demo scene: pause, settings, and a lobby of two games over loopback UDP.</summary>
    public class MenuPlayModeTests
    {
        Scene _previous, _isolated;
        string _language; int _scale;

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        IEnumerator Load(int copies)
        {
            var saved = GameSettings.Load(); _language = saved.Language; _scale = saved.UiScale;
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("MenuTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < copies; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
        }

        static void Choose(DemoGame game, string item)
        {
            Assert.IsTrue(game.Menu.Flow.Navigator.SetFocus(item).IsOk, "no button '" + item + "' on " + game.Menu.Flow.Current);
            game.Menu.Handle(UiAction.Confirm);
        }

        [UnityTest] public IEnumerator Title_Solo_Pause_Settings_And_Back_To_Title()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            var menu = game.Menu;
            Assert.IsFalse(menu.Open, "an unattended run starts in the game");
            menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.IsTrue(menu.Open); Assert.AreEqual(0f, Time.timeScale, "the world waits behind the title");
            Assert.IsEmpty(menu.Flow.Validate(), "no dead buttons in the shaped menu");
            Picture(game, "title");

            Choose(game, "solo"); yield return null; yield return null;
            Assert.IsFalse(menu.Open); Assert.AreEqual(1f, Time.timeScale);

            menu.Pause(); yield return null; yield return null;
            Assert.IsTrue(menu.Open); Assert.AreEqual(0f, Time.timeScale);
            menu.Handle(UiAction.Back); yield return null; yield return null;
            Assert.IsFalse(menu.Open, "Back resumes, it does not leave"); Assert.AreEqual(1f, Time.timeScale);

            menu.Pause(); yield return null;
            Choose(game, "settings"); yield return null;
            game.Settings.Language = "en";
            Choose(game, "language"); yield return null; yield return null;
            Assert.AreEqual("cs", game.Settings.Language); Assert.AreEqual("cs", GameSettings.Load().Language, "the choice is kept");
            Assert.AreEqual("Nastavení", menu.Heading);
            Choose(game, "access"); yield return null;
            int scale = game.Settings.UiScale;
            Choose(game, "scale"); yield return null;
            Assert.AreNotEqual(scale, game.Settings.UiScale);
            Picture(game, "settings");
            menu.Handle(UiAction.Back); menu.Handle(UiAction.Back); yield return null;
            Assert.AreEqual(Screen.InShift, menu.Flow.Current); Assert.IsTrue(menu.Open, "back in the pause menu");

            Choose(game, "leave"); yield return null; yield return null;
            Assert.AreEqual(Screen.Title, menu.Flow.Current); Assert.AreEqual(0f, Time.timeScale);
        }

        [UnityTest] public IEnumerator Lobby_Role_Choice_Ready_And_Start()
        {
            yield return Load(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            var host = games[0]; var client = games[1];
            const int port = 47814;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            yield return null; yield return null;
            Assert.AreEqual(Screen.Lobby, host.Menu.Flow.Current);
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben")); client.Menu.Bridge.ExpectJoin();
            yield return Until(() => client.Menu.Flow.Current == Screen.Lobby && host.Net.Session.PlayerCount == 2, "client reaches the lobby");

            Choose(client, "station." + (int)StationId.Driver);
            yield return Until(() => host.Net.Lobby.Of(client.Net.Session.LocalPlayer) == StationId.Driver && client.Net.Lobby.Of(client.Net.Session.LocalPlayer) == StationId.Driver, "client's choice is confirmed");
            Choose(host, "station." + (int)StationId.Driver); yield return null;
            Assert.IsNull(host.Net.Lobby.Of(host.Net.Session.LocalPlayer), "a taken station is refused");
            Choose(host, "station." + (int)StationId.Conductor);
            yield return Until(() => client.Net.Lobby.Picks[(int)StationId.Conductor] != 0, "the client sees the host's choice");

            Choose(host, "start"); yield return null;
            Assert.AreEqual(SessionState.Lobby, host.Net.Session.State, "no start before everyone is ready");
            Choose(client, "ready");
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            yield return new WaitForSecondsRealtime(0.3f);
            StringAssert.Contains("Ben", host.Menu.Body);
            Picture(host, "lobby");

            Choose(host, "start");
            yield return Until(() => client.Link != null && !client.Menu.Open && !host.Menu.Open, "the shift begins and the menus close");
            yield return Until(() => client.Station == StationId.Driver && host.Station == StationId.Conductor, "everybody sits where they chose");

            // torn down in the middle of a shift, as when the program quits: no exception may be logged
            Object.DestroyImmediate(client.Camera.gameObject);
            Object.DestroyImmediate(client.gameObject);
            yield return Until(() => host.Net.Session.PlayerCount == 1, "client left");
            host.Net.Leave();
        }

        static IEnumerator Tap(KeyCode key) { GameKeys.Press(key); yield return null; yield return null; }

        [UnityTest] public IEnumerator Left_And_Right_Set_The_Focused_Setting()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            var menu = game.Menu; var s = game.Settings;
            int volume = s.Volumes[0]; bool captions = s.Captions;
            menu.Flow.ShowFromSession(Screen.SettingsAudio); yield return null; yield return null;
            s.Volumes[0] = 5;
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("volume.0").IsOk); yield return null;
            yield return Tap(KeyCode.RightArrow); Assert.AreEqual(6, s.Volumes[0]);
            yield return Tap(KeyCode.LeftArrow); yield return Tap(KeyCode.LeftArrow); Assert.AreEqual(4, s.Volumes[0]);
            Assert.AreEqual(4, GameSettings.Load().Volumes[0], "the change is kept");
            Assert.AreEqual("volume.0", menu.Flow.Navigator.FocusedId, "the focus stays on the row");

            menu.Flow.ShowFromSession(Screen.SettingsAccessibility); yield return null; yield return null;
            s = game.Settings;
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("captions").IsOk); yield return null;
            yield return Tap(KeyCode.RightArrow); Assert.IsTrue(s.Captions, "right is on");
            yield return Tap(KeyCode.RightArrow); Assert.IsTrue(s.Captions, "right again stays on");
            yield return Tap(KeyCode.LeftArrow); Assert.IsFalse(s.Captions, "left is off");

            s = GameSettings.Load(); s.Volumes[0] = volume; s.Captions = captions; s.Save();
        }

        [UnityTest] public IEnumerator Joining_Nobody_Ends_On_The_Error_Screen()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Menu.Flow.ShowFromSession(Screen.Title);
            Assert.IsTrue(game.Net.Join("127.0.0.1", 47899, "Ben")); game.Menu.Bridge.ExpectJoin();
            yield return Until(() => game.Net.Session == null, "the attempt is given up", 30f);
            yield return null;
            Assert.AreEqual(Screen.ConnectionError, game.Menu.Flow.Current);
            Assert.IsNotEmpty(game.Menu.Body);
            game.Menu.Handle(UiAction.Confirm);
            Assert.AreEqual(Screen.Title, game.Menu.Flow.Current);
        }

        // overlay canvases are drawn by the camera for the shot, like the demo scene test does
        static void Picture(DemoGame game, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var canvas = game.Menu.Canvas; var cam = game.Camera;
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(game.gameObject.scene);
            var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases(); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "menu"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            SceneManager.SetActiveScene(active);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_isolated.IsValid()) yield break;
            var settings = GameSettings.Load(); settings.Language = _language; settings.UiScale = _scale; settings.Save();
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
