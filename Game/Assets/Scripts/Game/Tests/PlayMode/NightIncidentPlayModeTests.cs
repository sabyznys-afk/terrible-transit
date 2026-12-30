using System.Collections;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Events;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// DR-0034 over loopback: director events and the serious night incident are the same on the host's and the client's screen, the
    /// client can answer, and money is booked once. Plus the fine of an ignored smoker.
    /// </summary>
    public class NightIncidentPlayModeTests
    {
        const int Rider = 901;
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

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 30f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        IEnumerator Scenes(int games)
        {
            Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NightIncident", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < games; i++)
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
            yield return null; yield return null;
        }

        IEnumerator StartShift(int port)
        {
            yield return Scenes(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            _host = games[0]; _client = games[1];
            foreach (var game in games) { game.FreeRoam = true; game.RoadEvents = true; game.DirectorEvents = true; game.WalkControls = () => default; }
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(_client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _host.Net.Session.PlayerCount == 2 && _client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(_client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => _host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(_host.Net.StartShift());
            yield return Until(() => _client.Link != null && _host.Link != null && !_client.View.AwaitingHost && _host.Roster.Has(_client.Me), "the client is aboard");
            _host.IncidentHazard = 0f;
        }

        [UnityTest] public IEnumerator A_Director_Event_Runs_In_A_Network_Shift_And_Ends_The_Same_For_Both()
        {
            yield return StartShift(47841);
            yield return Until(() => _host.Director.ShiftActive, "the director runs on a network host");
            Assert.AreEqual(2, _host.Director.Params.PlayerCount);
            Assert.AreEqual(CrewScaling.FriendlyForce(2), _host.Director.Params.FriendlyForce, 1e-4f);
            var started = _host.Runner.ForceStart("fog_bank");
            Assert.IsNotNull(started);
            int instance = started.InstanceId;

            yield return Until(() => _client.EventsShown.Any(e => e.Instance == instance), "the client hears of it");
            Assert.AreEqual(started.Spec.Number, _client.EventsShown.First(e => e.Instance == instance).Number);
            yield return Until(() => _client.ShiftHud.AlertText.Contains(_client.Text(started.Spec.NameKey)), "and it is on the client's HUD");

            yield return Until(() => _host.EventsDone.Any(e => e.Instance == instance), "it ends on the host", 60f);
            yield return Until(() => _client.EventsDone.Any(e => e.Instance == instance), "and on the client");
            Assert.AreEqual(_host.EventsDone.First(e => e.Instance == instance).Result, _client.EventsDone.First(e => e.Instance == instance).Result);
            Assert.AreEqual(1, _client.EventsDone.Count(e => e.Instance == instance), "told once, however often it is sent");
        }

        [UnityTest] public IEnumerator The_Client_Answers_A_Demand_For_Money_And_It_Is_Paid_Once()
        {
            yield return StartShift(47842);
            Assert.IsTrue(_host.Shift.Sim.Add(new PassengerAgent(Rider, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            _host.PassengerPlace = id => _host.Roster.TryGet(_client.Me, out var body) ? (true, body.X, body.Z + 0.6f) : (false, 0f, 0f);
            _client.PassengerPlace = id => _client.View.TryCrew(_client.Me.Value, out var me) ? (true, me.X, me.Z + 0.6f) : (false, 0f, 0f);
            Assert.IsTrue(_host.Economy.Award("test:night", Currency.Cash, 200).IsOk);
            double cash = _host.Economy.Get(Currency.Cash), clientCash = _client.Economy.Get(Currency.Cash);

            // the bus moves off nowhere: it stands, so a paid robber leaves at once
            Assert.IsTrue(_host.StartNightIncident(NightKind.Robbery, NightScenario.None, Rider));
            yield return Until(() => _client.NightShown.HasValue, "the client sees it");
            Assert.AreEqual(NightKind.Robbery, _client.NightShown.Value.Kind);
            yield return Until(() => _client.IncidentCard.Contains(_client.Text("night.name.robbery")), "on the card");
            yield return Until(() => _client.MyNightActions().Contains(NightAction.Pay), "the client is close enough to pay");
            CollectionAssert.DoesNotContain(_client.MyNightActions(), NightAction.Secure, "only the driver secures the bus");

            for (int i = 0; i < 8 && _client.ChosenNightAction != NightAction.Pay; i++) _client.ChooseNextNightAction();
            Assert.AreEqual(NightAction.Pay, _client.ChosenNightAction);
            _client.DoChosenNightAction();

            yield return Until(() => _host.NightReports.Count == 1, "the host concludes it");
            yield return Until(() => _client.NightReports.Count == 1 && !_client.NightShown.HasValue, "and the client is told");
            Assert.AreEqual(NightEnding.Paid, _host.NightReports[0].Ending);
            Assert.AreEqual(_host.NightReports[0], _client.NightReports[0]);
            yield return new WaitForSeconds(2f);        // the report is sent again and again: nothing more is booked
            Assert.AreEqual(cash - NightIncident.RobberyCash, _host.Economy.Get(Currency.Cash), 1e-6);
            Assert.AreEqual(clientCash, _client.Economy.Get(Currency.Cash), 1e-6, "the money is the host's");
            Assert.AreEqual(1, _host.NightReports.Count);
            StringAssert.Contains(_client.Text("night.report.title"), _client.ShiftHud.Report);
        }

        [UnityTest] public IEnumerator Alone_The_Player_Sees_What_Can_Be_Done_And_A_Smoker_Left_Alone_Is_Fined_Once()
        {
            yield return Scenes(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.SpawnBus(new Idle()); game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.3f);
            game.IncidentHazard = 0f;
            Assert.IsTrue(game.Shift.Sim.Add(new PassengerAgent(Rider, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            game.PassengerPlace = id => game.Roster.TryGet(game.Me, out var me) ? (true, me.X, me.Z + 0.6f) : (false, 0f, 0f);

            game.TakeStationFor(game.Me, StationId.Mechanic);          // out of the driver's seat, beside them
            Assert.IsTrue(game.StartNightIncident(NightKind.Aggressive, NightScenario.None, Rider));
            yield return Until(() => game.IncidentCard.Contains(game.Text("night.act.calm")), "the card lists the answers");
            Assert.AreEqual(NightAction.Calm, game.ChosenNightAction);
            StringAssert.Contains("D-pad Down", game.IncidentCard);
            GameKeys.Press(GameKeys.PadDown); yield return null; yield return null;     // a pad player on foot answers with the D-pad
            Assert.Greater(game.NightIncident.TalkLeft, 0f);
            Assert.IsFalse(game.StartNightIncident(NightKind.Medical, NightScenario.None, Rider), "one serious thing at a time");

            Assert.IsTrue(game.Economy.Award("test:fine", Currency.Cash, 100).IsOk);
            double cash = game.Economy.Get(Currency.Cash);
            int fine = IncidentRules.For(IncidentKind.Smoking).Fine;
            Assert.IsTrue(game.Shift.Sim.Add(new PassengerAgent(902, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            game.PassengerPlace = id => (false, 0f, 0f);       // nobody can reach them
            Assert.IsTrue(game.IncidentBoard.Start(IncidentKind.Smoking, 902));
            yield return Until(() => game.Economy.Get(Currency.Cash) < cash, "the fine is charged", 60f);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(cash - fine, game.Economy.Get(Currency.Cash), 1e-6);
        }

        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }
    }
}
