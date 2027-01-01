using System.Collections;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Meta;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// The night shift with a host and a client demo in one process, over real loopback UDP sockets: the replica and the
    /// booking, not two machines.
    /// </summary>
    public class NightShiftCoopPlayModeTests
    {
        Scene _previous, _isolated;
        float _scale;
        string _seatFolder;
        DemoGame _host, _client, _again;
        int _served;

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
            if (_seatFolder != null && System.IO.Directory.Exists(_seatFolder)) System.IO.Directory.Delete(_seatFolder, true);
            _seatFolder = null;
        }

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 20f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        static string[] Rows(DemoGame game, Screen screen) => game.Menu.Flow.ItemsOf(screen).Select(i => i.Id).ToArray();

        IEnumerator Load(string name, int count = 2)
        {
            Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene(name, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < count; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            Assert.AreEqual(count, games.Length);
            _host = games[0]; _client = count > 1 ? games[1] : null; _again = count > 2 ? games[2] : null;
            foreach (var game in games) { game.FreeRoam = true; game.RoadEvents = false; game.WalkControls = () => default; }
            _host.LevelsOn = true; _host.AllLevelsOpen = true; _host.Menu.Reshape();
        }

        IEnumerator HostAndJoin(int port)
        {
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(_client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _host.Net.Session.PlayerCount == 2 && _client.Net.Session.State == SessionState.Lobby, "client joins");
        }

        IEnumerator StartShift()
        {
            Assert.IsTrue(_client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => _host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(_host.Net.StartShift());
            yield return Until(() => _client.Link != null && _host.Link != null && !_client.View.AwaitingHost && _host.Roster.Has(_client.Me), "the client is aboard");
        }

        IEnumerator StartNight(int port)
        {
            yield return HostAndJoin(port);
            Assert.IsTrue(_host.SelectNightShift(), "offered to the host of a session");
            yield return StartShift();
        }

        // stand the host's bus at the first stop with somebody waiting until they are all aboard
        IEnumerator Serve()
        {
            var shift = _host.Shift;
            _served = Enumerable.Range(0, shift.StopCount - 1).First(i => shift.Waiting(i).Count > 0);
            var spot = shift.StopSpots[_served];
            var bus = _host.Bus.Controller.Bus;
            Assert.IsTrue(bus.PlaceAt(spot.X, spot.Z, bus.YawDegrees), "the bus fits at the stop");
            yield return Until(() => shift.Calls > 0 && shift.Served(_served) && shift.Pending.Count == 0, "somebody got on", 40f);
        }

        [UnityTest] public IEnumerator The_Host_Chooses_It_In_The_Lobby_And_A_Client_Cannot()
        {
            yield return Load("NightCoopLobby");
            yield return HostAndJoin(47911);
            Assert.IsFalse(_client.NightShiftOffered);
            Assert.IsFalse(_client.SelectNightShift());
            var menu = _host.Menu;
            yield return Until(() => menu.Flow.Current == Screen.Lobby, "the lobby page");
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("level").IsOk); menu.Handle(UiAction.Confirm);
            Assert.AreEqual(Screen.Levels, menu.Flow.Current);
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("level.night").IsOk); menu.Handle(UiAction.Confirm);
            Assert.AreEqual(Screen.Lobby, menu.Flow.Current, "back to the crew, nothing starts yet");
            Assert.IsNull(_host.Link);
            Assert.IsTrue(_host.NightShift);
            Assert.AreEqual("level.night", menu.Flow.ItemsOf(Screen.Lobby).First(i => i.Id == "level").LabelKey);
            // picking a line afterwards is still a night shift
            menu.Flow.ItemsOf(Screen.RouteSelect).First(i => i.Id == "line.0").Do();
            Assert.IsTrue(_host.NightShift);
        }

        [UnityTest] public IEnumerator Choosing_It_In_The_Depot_Takes_The_Level_Off_The_Boards()
        {
            yield return Load("NightCoopDepot");
            _host.Depot.Enabled = true;
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, 47921, "Anna"));
            yield return Until(() => _host.InDepot, "the lobby is the depot");
            // the boards are written once the depot knows who is in it and who hosts
            yield return Until(() => _host.Depot.State.Count == 1 && _host.Depot.State.IsHost(_host.Net.Session.LocalPlayer.Value), "the depot knows its host");
            // start from the boards of free mode, so choosing the level visibly rewrites one
            Assert.IsTrue(_host.SelectLevel(0)); _host.Depot.LevelChosen();
            yield return null; yield return null;
            var boards = Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None);
            var before = boards.ToDictionary(t => t, t => t.text);
            Assert.IsTrue(_host.SelectLevel(1)); _host.Depot.LevelChosen();
            yield return Until(() => boards.Any(t => t.text != before[t]), "a board shows the level, of " + boards.Length + " signs");
            var board = boards.First(t => t.text != before[t]);
            var withLevel = board.text;

            var menu = _host.Menu;
            menu.OpenLevelsOverDepot();
            yield return null;
            if (menu.Flow.Current == Screen.Lobby) { Assert.IsTrue(menu.Flow.Navigator.SetFocus("level").IsOk); menu.Handle(UiAction.Confirm); }
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("level.night").IsOk); menu.Handle(UiAction.Confirm);
            Assert.IsTrue(_host.NightShift);
            yield return null; yield return null;
            Assert.AreNotEqual(withLevel, board.text, "the board still announces the level");
        }

        [UnityTest] public IEnumerator A_Client_Sees_The_Same_Night()
        {
            yield return Load("NightCoopSee");
            yield return StartNight(47912);
            Assert.AreEqual(DemoGame.NightStage, _client.Net.Session.LastShift.Stage);
            Assert.IsNotNull(_host.Shift.Night);
            Assert.IsNotNull(_client.Shift.Night);
            Assert.Greater(_client.Weather.Look.Night, 0.5f);
            Assert.AreEqual(0f, _client.Weather.DayLengthSeconds, "the sun does not move");
            CollectionAssert.Contains(Rows(_host, Screen.InShift), "endnight");
            CollectionAssert.DoesNotContain(Rows(_host, Screen.InShift), "end", "one End shift row, not two");
            CollectionAssert.DoesNotContain(Rows(_client, Screen.InShift), "endnight");
            yield return Until(() => _client.View.Passengers.Count == _host.View.Passengers.Count && _client.View.NextStop == _host.View.NextStop, "the same people and the same next stop");
            _client.EndNightShift();
            Assert.IsFalse(_client.Shift.Finished, "only the host ends it");
            Assert.AreEqual(0, _client.ShiftStars);
        }

        [UnityTest] public IEnumerator A_Served_Stop_Loses_Its_Marker_And_Gets_It_Back_On_The_Client()
        {
            yield return Load("NightCoopStops");
            yield return StartNight(47913);
            var night = _host.Shift.Night;
            night.QuietMinSec = night.QuietMaxSec = 8f; night.Density = 1f;          // so that somebody is there when it opens again
            var bus = _host.Bus.Controller.Bus;
            var home = bus.Position; float yaw = bus.YawDegrees;
            yield return Serve();
            yield return Until(() => !_client.StopMarkerShown(_served), "no marker over the served stop");
            Assert.IsFalse(_host.StopMarkerShown(_served));
            Assert.IsTrue(bus.PlaceAt(home.X, home.Z, yaw), "drive off");
            yield return Until(() => !_host.Shift.Served(_served), "the stop opens again", 40f);
            yield return Until(() => _client.StopMarkerShown(_served) && _host.Shift.Waiting(_served).Count > 0
                && _client.View.Passengers.Count(p => p.Stop == _served) == _host.Shift.Waiting(_served).Count, "the client marks it again, with its people");
            yield return Until(() => Enumerable.Range(0, _host.Shift.StopCount).All(i => _client.StopMarkerShown(i) == _host.StopMarkerShown(i)), "both screens mark the same stops");
        }

        [UnityTest] public IEnumerator The_Host_Ending_It_Ends_It_For_Everyone_And_Pays_Each_Once()
        {
            yield return Load("NightCoopEnd");
            yield return StartNight(47914);
            yield return Serve();
            int shifts = _client.Company.Shifts;
            double wallet = _client.Economy.Get(Currency.Cash), reputation = _client.Economy.Get(Currency.Reputation);
            _host.EndNightShift();
            Assert.Greater(_host.ShiftCash, 0);
            yield return Until(() => _client.View.Finished && _client.View.Stars == _host.ShiftStars && _client.View.CashEarned == _host.ShiftCash, "the client sees the results");
            yield return Until(() => _client.Economy.Get(Currency.Cash) > wallet, "the client is paid");
            double paid = _client.Economy.Get(Currency.Cash);
            CollectionAssert.Contains(Rows(_host, Screen.InShift), "end", "now the host can take everybody to the lobby");
            CollectionAssert.DoesNotContain(Rows(_host, Screen.InShift), "endnight");
            yield return new WaitForSecondsRealtime(4.5f);        // the host says the receipt again every two seconds
            Assert.AreEqual(paid, _client.Economy.Get(Currency.Cash), "paid once");
            Assert.AreEqual(shifts, _client.Company.Shifts, "one call is not a shift, for a client neither");
            Assert.AreEqual(reputation, _client.Economy.Get(Currency.Reputation));
            Assert.IsTrue(_host.Net.Session.EndShift().IsOk);
            yield return Until(() => _client.Net.Session.State == SessionState.Results, "the client is out of the shift");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.AreEqual(paid, _client.Economy.Get(Currency.Cash));
        }

        [UnityTest] public IEnumerator Ending_The_Session_Shift_Books_The_Night_First()
        {
            yield return Load("NightCoopSessionEnd");
            yield return StartNight(47915);
            yield return Serve();
            double wallet = _client.Economy.Get(Currency.Cash), own = _host.Economy.Get(Currency.Cash);
            Assert.IsTrue(_host.Net.Session.EndShift().IsOk);
            Assert.Greater(_host.ShiftCash, 0);
            Assert.Greater(_host.Economy.Get(Currency.Cash), own);
            yield return Until(() => _client.Economy.Get(Currency.Cash) > wallet, "the client is paid");
        }

        sealed class Stopped : IBusState
        {
            public Float3 Position { get; set; }
            public Float3 Velocity => default; public Float3 LocalAcceleration => default; public Float3 LocalVelocity => default;
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        [UnityTest] public IEnumerator A_Routes_Worth_Of_Calls_Books_A_Shift_For_Each()
        {
            yield return Load("NightCoopFull");
            yield return StartNight(47916);
            var shift = _host.Shift;
            shift.Night.QuietMinSec = shift.Night.QuietMaxSec = 5f;
            // the shift alone is stepped here, stop after stop: driving there is not what is under test
            var bus = new Stopped();
            for (int visit = 0; visit < 200 && shift.Calls < shift.StopCount; visit++)
            {
                bus.Position = shift.StopSpots[visit % shift.StopCount];
                for (float t = 0f; t < 30f; t += 0.02f) shift.Tick(0.02f, 0f, 0f, bus);
            }
            Assert.GreaterOrEqual(shift.Calls, shift.StopCount);
            int own = _host.Company.Shifts, theirs = _client.Company.Shifts;
            _host.EndNightShift();
            Assert.AreEqual(own + 1, _host.Company.Shifts);
            yield return Until(() => _client.Company.Shifts == theirs + 1, "the client's company has the shift too");
            Assert.Greater(_client.Economy.Get(Currency.Reputation), 0d);
        }

        [UnityTest] public IEnumerator A_Late_Joiner_Walks_Into_The_Night_And_Leaves_It_Behind()
        {
            yield return Load("NightCoopLate");
            const int port = 47917;
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(_host.SelectNightShift());
            Assert.IsTrue(_host.Net.StartShift());
            yield return Until(() => _host.Link != null, "the host drives alone");
            _host.Shift.Night.QuietMinSec = _host.Shift.Night.QuietMaxSec = 600f;
            yield return Serve();
            Assert.IsTrue(_client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _client.Link != null && !_client.View.AwaitingHost && _host.Roster.Has(_client.Me), "into the running shift", 30f);
            Assert.IsNotNull(_client.Shift.Night);
            Assert.Greater(_client.Weather.Look.Night, 0.5f);
            yield return Until(() => !_client.StopMarkerShown(_served), "the stop served before they came is not marked");
            _client.Net.Leave();
            yield return Until(() => _host.Net.Session.PlayerCount == 1, "leaves");
            Assert.IsNull(_client.Shift.Night, "back in their own game");
        }

        [UnityTest] public IEnumerator A_Rejoined_Client_Is_In_The_Night_And_Is_Paid_Once()
        {
            yield return Load("NightCoopRejoin", 3);
            _seatFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tt-seat-" + System.Guid.NewGuid().ToString("N"));
            _client.Net.Seats = new TerribleTransit.Net.SavedSeatStore(_seatFolder);
            const int port = 47918;
            yield return StartNight(port);
            yield return Serve();
            var me = _client.Me;
            // killed: nothing more is sent or written, and no goodbye
            _client.Net.SimulateLink(1f); _client.Net.Seats.Dispose(); _client.Net.enabled = false;
            _again.Net.Seats = new TerribleTransit.Net.SavedSeatStore(_seatFolder);
            Assert.IsTrue(_again.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => _again.Link != null && _again.Replica && !_again.View.AwaitingHost, "the new game is in the running shift");
            Assert.AreEqual(me, _again.Me);
            Assert.IsNotNull(_again.Shift.Night);
            double wallet = _again.Economy.Get(Currency.Cash);
            _host.EndNightShift();
            yield return Until(() => _again.Economy.Get(Currency.Cash) > wallet, "paid");
            double paid = _again.Economy.Get(Currency.Cash);
            yield return new WaitForSecondsRealtime(4.5f);
            Assert.AreEqual(paid, _again.Economy.Get(Currency.Cash), "once");
        }

        [UnityTest] public IEnumerator A_Lost_Hosts_Night_Is_Resumed_By_A_Client()
        {
            yield return Load("NightCoopLost");
            yield return StartNight(47919);
            _host.BodyDamage.Add(TerribleTransit.Sim.BusZone.SideLeft, 60f);
            yield return Serve();
            yield return new WaitForSecondsRealtime(1f);         // long enough for the checkpoint after the stop
            _host.Net.Leave();
            yield return Until(() => _client.Net.Session == null && _client.CanResumeShift, "the host is gone and the night is kept");
            Assert.IsTrue(_client.ResumeAlone());
            _client.Restart();
            yield return Until(() => _client.Shift.Night != null && _client.Shift.Calls == 1, "the night goes on");
            Assert.IsTrue(_client.Shift.Served(_served), "the served stop is still closed");
            Assert.IsFalse(_client.Replica);
            double wallet = _client.Economy.Get(Currency.Cash);
            _client.EndNightShift();
            Assert.Greater(_client.ShiftCash, 0);
            Assert.AreEqual(wallet + _client.ShiftCash, _client.Economy.Get(Currency.Cash), 1e-9, "booked once, to whoever finished it");
            Assert.Greater(_client.BodyDamage.Points(TerribleTransit.Sim.BusZone.SideLeft), 0f, "the bus came back as dented as it was");
            _client.LeaveBodyRun();
            Assert.AreEqual(0, _client.BodyOf(_client.ShiftBus).Price, "the host's dents are not in the resumer's books");
        }

        [UnityTest] public IEnumerator A_Lost_Hosts_Serious_Incident_Goes_On_For_Whoever_Resumes()
        {
            yield return Load("NightCoopTrouble");
            yield return StartNight(47922);
            yield return Serve();
            const int rider = 901;
            Assert.IsTrue(_host.Shift.Sim.Add(new PassengerAgent(rider, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            Assert.IsTrue(_host.StartNightIncident(NightKind.Aggressive, NightScenario.None, rider));
            yield return new WaitForSecondsRealtime(1f);         // the start of an incident sends a checkpoint
            _host.Net.Leave();
            yield return Until(() => _client.Net.Session == null && _client.CanResumeShift, "the host is gone and the night is kept");
            Assert.IsTrue(_client.ResumeAlone());
            _client.Restart();
            yield return Until(() => _client.Shift.Night != null && _client.Shift.Calls == 1, "the night goes on");
            Assert.IsNotNull(_client.NightIncident, "what was going on still is");
            Assert.AreEqual(NightKind.Aggressive, _client.NightIncident.Kind);
            Assert.AreEqual(rider, _client.NightIncident.PassengerId);
        }

        [UnityTest] public IEnumerator A_Build_From_Before_This_Protocol_Is_Refused()
        {
            yield return Load("NightCoopOld", 1);
            const int port = 47922;
            Assert.IsTrue(_host.Net.Host(IPAddress.Loopback, port, "Anna"));
            var transport = new TerribleTransit.Net.UdpTransport(0, IPAddress.Loopback);
            try
            {
                var old = new TerribleTransit.Net.SessionService(transport, "Old", () => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 1UL);
                old.SetBuildId("tt-demo-" + Application.version + "-w7");
                Assert.IsTrue(old.Join(TerribleTransit.Net.UdpTransport.Address(IPAddress.Loopback, port).ToString()).IsOk);
                float until = Time.realtimeSinceStartup + 10f;
                while (old.LastLeaveReason != LeaveReason.VersionMismatch && old.State != SessionState.Lobby && Time.realtimeSinceStartup < until) { transport.Poll(); yield return null; }
                Assert.AreEqual(LeaveReason.VersionMismatch, old.LastLeaveReason, "a wire 7 build is turned away");
                Assert.AreEqual(1, _host.Net.Session.PlayerCount);
            }
            finally { transport.Shutdown(); }
        }

        [UnityTest] public IEnumerator A_Day_Shift_Chosen_After_All_Is_As_It_Was()
        {
            yield return Load("NightCoopDay");
            yield return HostAndJoin(47920);
            Assert.IsTrue(_host.SelectNightShift());
            Assert.IsTrue(_host.SelectLevel(0));
            yield return StartShift();
            Assert.AreEqual(0, _client.Net.Session.LastShift.Stage);
            Assert.IsNull(_host.Shift.Night);
            Assert.IsNull(_client.Shift.Night);
            Assert.Less(_client.Weather.Look.Night, 0.5f);
            CollectionAssert.Contains(Rows(_host, Screen.InShift), "end");
            CollectionAssert.DoesNotContain(Rows(_host, Screen.InShift), "endnight");
            for (int i = 0; i < _client.Shift.StopCount; i++) Assert.IsTrue(_client.StopMarkerShown(i), "a day shift's markers on a client are left alone");
        }
    }
}
