using System;
using System.Collections;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The gear selector (DR-0023) in a played game: Q opens it, a click changes the box, solo and over the network.</summary>
    public class PlayedGearboxPlayModeTests
    {
        const string Pref = "tt.manualGearbox";

        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle, Brake;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == "drive.throttle" ? Throttle : a == "drive.brake" ? Brake : 0f;
        }
        readonly Pedals _pedals = new Pedals();

        float _scale; Scene _previous, _isolated; bool _had; int _saved;
        DemoGame _game, _client;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset(); _pedals.Throttle = _pedals.Brake = 0f; _scale = Time.timeScale;
            _had = PlayerPrefs.HasKey(Pref); _saved = PlayerPrefs.GetInt(Pref, 0); PlayerPrefs.SetInt(Pref, 0);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset(); Time.timeScale = _scale;
            if (_had) PlayerPrefs.SetInt(Pref, _saved); else PlayerPrefs.DeleteKey(Pref);
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
        }

        IEnumerator Load(int count)
        {
            Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("PlayedGearboxTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < count; i++)
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            Assert.AreEqual(count, games.Length);
            _game = games[0]; _client = count > 1 ? games[1] : null;
            foreach (var game in games) { game.FreeRoam = true; game.RoadEvents = false; game.WalkControls = () => default(CrewInput); game.Settings.ManualGearbox = false; }
        }

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!done()) { Assert.Less(Time.time, end, "timed out: " + what); yield return null; }
        }

        float Speed => _game.Bus.Controller.Bus.SignedSpeedMps;

        static IEnumerator Click(DemoGame game, int gear)
        {
            if (!game.GearSelectorOpen) game.ToggleGearSelector();
            yield return null;
            var button = game.GearSelector.ButtonFor(gear);
            Assert.IsNotNull(button, "a key for gear " + gear);
            button.onClick.Invoke();
            yield return Wait(0.6f);
        }

        IEnumerator Stop()
        {
            _pedals.Throttle = 0f; _pedals.Brake = 1f;
            yield return Until(() => Mathf.Abs(Speed) < 0.05f, 20f, "the brake stops the bus");
            _pedals.Brake = 0f;
        }

        [UnityTest] public IEnumerator Q_Opens_The_Selector_And_The_Bus_Goes_The_Way_The_Gear_Says()
        {
            yield return Load(1);
            _game.RecoveryOn = false; _game.DriverlessStops = true; _game.SpawnBus(_pedals);
            yield return Wait(1f);

            GameKeys.Press(KeyCode.Q);
            yield return null; yield return null;
            Assert.IsTrue(_game.GearSelectorOpen, "Q opens it");
            Assert.IsFalse(_game.WantsCursorLock, "the mouse is free to click a gear");
            foreach (int gear in new[] { DemoGame.GearAuto, -1, 0, 1, 2, 3, 4, 5 }) Assert.IsNotNull(_game.GearSelector.ButtonFor(gear), "gear " + gear);
            GameKeys.Press(KeyCode.Q);
            yield return null; yield return null;
            Assert.IsFalse(_game.GearSelectorOpen, "Q closes it");

            yield return Click(_game, 1);
            Assert.IsFalse(_game.GearSelectorOpen, "a click closes it");
            Assert.AreEqual(1, _game.GearShown);
            _pedals.Throttle = 1f; yield return Wait(3f);
            Assert.Greater(Speed, 2f, "first gear goes forward");
            Assert.Less(Speed, 6.5f, "and no faster than first can turn");
            yield return Click(_game, -1);
            Assert.AreEqual(1, _game.GearShown, "no reverse while rolling");
            Assert.AreEqual(_game.Text("hud.fail.gear_moving"), _game.Notice);
            yield return Stop();

            yield return Click(_game, -1);
            Assert.AreEqual(-1, _game.GearShown);
            float from = _game.Bus.Controller.Bus.RouteDistanceM;      // where it stands: BusDistance is the furthest it has been
            _pedals.Throttle = 1f; yield return Wait(2f);
            Assert.Less(Speed, -1f, "reverse backs up");
            Assert.Less(_game.Bus.Controller.Bus.RouteDistanceM, from - 1f);
            yield return Stop();

            yield return Click(_game, 0);
            _pedals.Throttle = 1f; yield return Wait(1.5f);
            Assert.AreEqual(0f, Speed, 0.05f, "neutral goes nowhere");
            _pedals.Throttle = 0f;

            yield return Click(_game, DemoGame.GearAuto);
            Assert.AreEqual(DemoGame.GearAuto, _game.GearShown);
            _pedals.Throttle = 1f; yield return Wait(3f);
            Assert.Greater(Speed, 3f, "the automatic drives as before");
        }

        [UnityTest] public IEnumerator A_Client_At_The_Wheel_Changes_Gear_On_The_Hosts_Bus()
        {
            yield return Load(2);
            const int port = 47831;
            Assert.IsTrue(_game.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(_client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _game.Net.Session.PlayerCount == 2 && _client.Net.Session.State == SessionState.Lobby, 60f, "client joins");
            Assert.IsTrue(_client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => _game.Net.Session.Players.All(p => p.IsHost || p.Ready), 60f, "client is ready");
            Assert.IsTrue(_game.Net.StartShift());
            yield return Until(() => _client.Link != null && _game.Link != null && !_client.View.AwaitingHost && _game.Roster.Has(_client.Me), 60f, "the client is aboard");

            _game.TakeStationFor(_game.Me, null);
            _game.TakeStationFor(_client.Me, StationId.Driver);
            yield return Until(() => _client.Station == StationId.Driver, 60f, "the client has the wheel");

            yield return Click(_client, 2);
            yield return Until(() => _game.GearShown == 2, 20f, "the host's box is in second");
            yield return Until(() => _client.GearShown == 2, 20f, "and the client is told");
            Assert.IsFalse(_game.Settings.ManualGearbox, "the host's own setting is not the client's to change");

            yield return Click(_client, DemoGame.GearAuto);
            yield return Until(() => _game.GearShown == DemoGame.GearAuto && _client.GearShown == DemoGame.GearAuto, 20f, "back to the automatic");
        }
    }
}
