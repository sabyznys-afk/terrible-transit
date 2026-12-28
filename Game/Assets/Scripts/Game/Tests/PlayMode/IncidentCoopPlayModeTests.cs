using System.Collections;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Two games over loopback: what goes wrong on the host's bus is on the client's screen, and the client can deal with it.</summary>
    public class IncidentCoopPlayModeTests
    {
        Scene _previous, _isolated;
        float _scale;
        DemoGame _host, _client;

        [SetUp] public void SetUp() { GameKeys.Reset(); _scale = Time.timeScale; }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
        }

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 20f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        IEnumerator StartShift(int port)
        {
            Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("IncidentCoop", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            _host = games[0]; _client = games[1];
            foreach (var game in games) { game.FreeRoam = true; game.RoadEvents = false; game.WalkControls = () => default; }
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(_client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _host.Net.Session.PlayerCount == 2 && _client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(_client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => _host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(_host.Net.StartShift());
            yield return Until(() => _client.Link != null && _host.Link != null && !_client.View.AwaitingHost && _host.Roster.Has(_client.Me), "the client is aboard");
        }

        [UnityTest] public IEnumerator The_Client_Sees_It_And_Settles_It()
        {
            yield return StartShift(47831);
            _host.IncidentHazard = 0f;
            Assert.IsTrue(_host.Shift.Sim.Add(new PassengerAgent(901, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            _host.PassengerPlace = id => _host.Roster.TryGet(_client.Me, out var body) ? (true, body.X, body.Z + 0.6f) : (false, 0f, 0f);
            yield return Until(() => _host.IncidentBoard != null, "the host has a board");
            Assert.IsTrue(_host.IncidentBoard.Start(IncidentKind.Sick, 901));

            yield return Until(() => _client.Incidents.Count == 1, "the client hears of it");
            Assert.AreEqual("incident.name.sick", _client.Incidents[0].NameKey);
            Assert.AreEqual(StationId.Mechanic, _client.Incidents[0].Who);
            StringAssert.Contains(_client.Text("incident.name.sick"), _client.Notice, "and is told");

            _client.StationAction();
            yield return Until(() => _host.IncidentsSettled == 1, "the client's work counts on the host", 30f);
            yield return Until(() => _client.Incidents.Count == 0, "and it is gone from the client's screen");
        }
    }
}
