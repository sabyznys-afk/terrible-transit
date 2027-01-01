using System.Collections;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// A host and a client demo in one process, talking over real loopback UDP sockets. This checks the protocol and the replica,
    /// not two machines: the multi-process run is Tools/Validation/net_smoke.py.
    /// </summary>
    public class NetworkPlayModeTests
    {
        sealed class Scripted : IInputService, IAxisInputSource
        {
            public float Throttle;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : 0f;
        }

        [Test] public void The_Shift_View_Survives_The_Wire_And_Rejects_Damage()
        {
            var shift = new DemoShift(new[] { 100f, 300f });
            var a = new ShiftView(); a.Read(shift, 42f); a.SpeedKph = 31f; a.Operators[(int)StationId.Mechanic] = 7; a.BusPosition = new Vector3(1f, 2f, 3f);
            a.PartServed = 81; a.PartKept = 100; a.PartCare = 75; a.PartQuality = 88; a.Stars = 4; a.CashEarned = 250; a.BagKnocks = 3; a.LastKnockId = 17; a.CompanyStage = 1; a.CompanyShifts = 3; a.CompanyCash = 900; a.GoodShifts = 2; a.Promoted = true;
            var scalars = a.EncodeScalars(); var people = a.EncodePassengers();
            Assert.LessOrEqual(scalars.Length, ShiftView.ScalarLimit); Assert.LessOrEqual(people.Length, ShiftView.PassengerLimit);
            var b = new ShiftView();
            Assert.IsTrue(b.DecodeScalars(scalars)); Assert.IsTrue(b.DecodePassengers(people));
            Assert.AreEqual(42f, b.BusDistance); Assert.AreEqual(31f, b.SpeedKph); Assert.AreEqual(7ul, b.Operators[(int)StationId.Mechanic]); Assert.AreEqual(a.BusPosition, b.BusPosition);
            Assert.AreEqual(a.Passengers.Count, b.Passengers.Count);
            Assert.AreEqual(81, b.PartServed); Assert.AreEqual(100, b.PartKept); Assert.AreEqual(75, b.PartCare); Assert.AreEqual(88, b.PartQuality); Assert.AreEqual(4, b.Stars); Assert.AreEqual(250, b.CashEarned); Assert.AreEqual(3, b.BagKnocks); Assert.AreEqual(17, b.LastKnockId); Assert.AreEqual(1, b.CompanyStage); Assert.AreEqual(3, b.CompanyShifts); Assert.AreEqual(900, b.CompanyCash); Assert.AreEqual(2, b.GoodShifts); Assert.IsTrue(b.Promoted);
            Assert.IsTrue(a.Passengers.Zip(b.Passengers, (x, y) => x.Id == y.Id && x.Stop == y.Stop && x.Archetype == y.Archetype && x.State == y.State).All(same => same));
            Assert.IsFalse(b.DecodeScalars(scalars.Take(scalars.Length - 1).ToArray()));
            Assert.IsFalse(b.DecodePassengers(new byte[] { 3, 1, 2 }));
            Assert.AreEqual(a.Passengers.Count, b.Passengers.Count, "a damaged message changes nothing");
        }

        Scene _previous, _isolated;

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        [UnityTest] public IEnumerator Host_And_Client_Share_One_Shift_Over_Udp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NetTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            Assert.AreEqual(2, games.Length);
            var host = games[0]; var client = games[1];

            const int port = 47813;
            host.Net.JitterMs = 40;                             // packets overtake each other, none is lost
            host.Net.DelayMs = client.Net.DelayMs = 150;        // a long way apart: 0.3 s there and back
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsFalse(host.Net.StartShift(), "no start before everyone is ready");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3 && client.Link.PassengerStatesReceived > 1, "shift state reaches the client");
            Assert.IsTrue(client.Replica); Assert.IsFalse(host.Replica);
            Assert.AreNotEqual(host.Me, client.Me);
            Assert.AreEqual(StationId.Driver, host.Station);
            Assert.AreEqual(host.View.Passengers.Count, client.View.Passengers.Count);
            Assert.Greater(client.Crowd.Riders.Count(), 0, "the client draws the passengers");

            yield return Until(() => client.View.Crew.Count == 2 && client.Figures.Count == 2, "the client draws both crew");
            Assert.IsTrue(client.View.TryCrew(client.Me.Value, out var before));

            client.TakeStation(StationId.DoorOperator);
            yield return Until(() => client.Station == StationId.DoorOperator && host.StationOf(client.Me) == StationId.DoorOperator, "client mans the doors");
            yield return new WaitForSecondsRealtime(0.3f);       // the HUD refreshes ten times a second
            Assert.AreEqual("Ben", host.ShiftHud.CrewText(StationId.DoorOperator));
            Assert.AreEqual("Anna", client.ShiftHud.CrewText(StationId.Driver));

            yield return Until(() => client.View.TryCrew(client.Me.Value, out var c) && Vector2.Distance(new Vector2(c.X, c.Z), new Vector2(before.X, before.Z)) > 0.3f, "the client sees itself walk there");
            Assert.IsTrue(host.Roster.TryGet(client.Me, out var there) && host.CrewWorld.CanUseStation(there, StationId.DoorOperator), "the host put them at the doors");

            // walking with the keys travels to the host and back (away from the station, which leaves it)
            yield return new WaitForSecondsRealtime(1f);                // standing still, both sides agree
            Vector2 Own() { Assert.IsTrue(client.View.TryCrew(client.Me.Value, out var c)); return new Vector2(c.X, c.Z); }
            var stood = Own();
            client.WalkControls = () => new TerribleTransit.Crew.CrewInput { MoveZ = -1f };
            // "at once" = before a round trip (2 x 150 ms): polled per frame up to 0.25 s, so a slow frame under load cannot fail it
            float stepEnd = Time.realtimeSinceStartup + 0.25f;
            while (Vector2.Distance(Own(), stood) <= 0.08f && Time.realtimeSinceStartup < stepEnd) yield return null;
            Assert.Greater(Vector2.Distance(Own(), stood), 0.08f, "your own step shows at once, not a round trip later");
            yield return Until(() => !host.StationOf(client.Me).HasValue, "the client walks away from the doors");
            client.WalkControls = () => default;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.IsTrue(host.Roster.TryGet(client.Me, out var stopped));
            Assert.Less(Vector2.Distance(Own(), new Vector2(stopped.X, stopped.Z)), 0.1f, "and afterwards both agree where you ended up");
            client.TakeStation(StationId.DoorOperator);
            yield return Until(() => host.StationOf(client.Me) == StationId.DoorOperator && client.Station == StationId.DoorOperator, "and walks back");

            client.TakeStation(StationId.Driver);                       // taken by the host: refused
            int accepted = host.Link.CommandsAccepted;
            yield return Until(() => host.Link.CommandsAccepted > accepted, "request arrives");
            Assert.AreEqual(StationId.DoorOperator, host.StationOf(client.Me)); Assert.AreEqual(StationId.Driver, host.Station);

            client.StationAction();
            yield return Until(() => host.Shift.Door.State != DoorState.Closed && client.View.Door != DoorState.Closed, "client opens the doors");
            client.StationAction();
            yield return Until(() => host.Shift.Door.State == DoorState.Closed, "client closes the doors", 20f);

            host.TakeStation(StationId.Conductor);
            client.TakeStation(StationId.Driver);
            yield return Until(() => client.Station == StationId.Driver, "client takes the wheel");
            var drive = new Scripted { Throttle = 1f }; client.LocalInput = drive;
            float start = host.BusDistance;
            yield return Until(() => host.BusDistance > start + 8f && client.View.BusDistance > start + 5f, "the client drives the host's bus", 20f);
            int bus = client.Link.StatesReceived, crew = client.Link.CrewStatesReceived, people = client.Link.PassengerStatesReceived;
            yield return Until(() => client.Link.PassengerStatesReceived >= people + 20, "two seconds of shift");
            people = client.Link.PassengerStatesReceived - people;     // half the rate of the other two, never discarded
            Assert.Greater(client.Link.StatesReceived - bus, 1.5f * people, "the bus state is not thrown away because the crew message overtook it");
            Assert.Greater(client.Link.CrewStatesReceived - crew, 1.5f * people, "and the other way round");

            yield return null;
            // the test itself delays every packet by 150 ms (+40 ms jitter), and the picture eases after it: allow that much travel
            Assert.Less(Vector3.Distance(client.BusVisual.position, host.BusVisual.position), 1f + host.View.SpeedKph / 3.6f * 0.45f, "both pictures show the bus in the same place");

            var leaver = client.Me;
            client.Net.Leave();
            yield return Until(() => host.Net.Session.PlayerCount == 1 && host.Cockpit.Operator.IsNone && !host.Roster.Has(leaver), "a leaver frees the station and takes their body along");
            Assert.IsFalse(client.Replica); Assert.AreEqual(StationId.Driver, client.Station, "back to an offline game");

            // and may come back while the shift runs
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => client.Link != null && client.Replica && client.Link.StatesReceived > 3, "joins the running shift");
            yield return Until(() => host.Roster.Has(client.Me) && client.View.TryCrew(client.Me.Value, out _), "climbs aboard, at a stop or after a few seconds", 30f);
            client.Net.Leave();
            yield return Until(() => host.Net.Session.PlayerCount == 1, "leaves again");

            host.Net.Leave();
        }

        [UnityTest] public IEnumerator A_Client_Hears_Of_Road_Events_The_Host_Plans()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NetTestRoad", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            // each game read the language from the machine's preferences when it loaded, and another editor on this PC can
            // change those between the two loads: the words are compared below, so both players read the same language
            client.UiLanguage = host.UiLanguage;
            const int port = 47814;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3, "shift state reaches the client");
            Assert.Greater(host.Events.All.Count, 0, "this route has road events; stops at " + string.Join(", ", Enumerable.Range(0, host.Shift.StopCount).Select(i => host.Shift.StopDistance(i).ToString("F0"))) + " seed " + host.ShiftSeed);
            host.RoadEvents = false;                                    // drive them by hand instead of by the bus
            var first = host.Events.All[0];
            host.Events.Tick(first.At - 1f, 10f, host.Shift, true);     // warned, not landed
            Assert.GreaterOrEqual(host.View.RoadWarnings, 1, "the host counted the warning itself");          // a second event can be inside the same warning distance
            yield return Until(() => client.View.RoadWarnings == host.View.RoadWarnings, "the client is told of the warnings");
            Assert.AreEqual(host.View.LastWarnKind, client.View.LastWarnKind);
            yield return Until(() => client.Notice.Length > 0, "and shows it");
            Assert.AreEqual(host.Notice, client.Notice, "the same words as on the host");
            host.Events.Tick(first.At + 1f, 10f, host.Shift, true);
            Assert.GreaterOrEqual(host.View.RoadHits + host.View.RoadAvoids, 1);
            yield return Until(() => client.View.RoadHits == host.View.RoadHits && client.View.RoadAvoids == host.View.RoadAvoids, "then of what came of it");
            Assert.AreEqual(host.View.LastHitKind, client.View.LastHitKind);
        }

        [UnityTest] public IEnumerator A_Client_Picks_Up_And_Throws_A_Suitcase_Through_The_Host()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NetTestBags", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            const int port = 47815;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3 && client.View.TryCrew(client.Me.Value, out _) && host.Roster.Has(client.Me), "the client is aboard");
            Assert.IsFalse(client.Station.HasValue, "walking, not at a station");
            yield return Until(() => client.Link.BagStatesReceived > 2, "the bag list reaches the client");
            Assert.AreEqual(host.Bags.All.Count, client.Bags.All.Count, "the client sees the host's bags");

            Assert.IsTrue(host.Roster.TryGet(client.Me, out var at)); host.Bags.Clear(); var bag = host.Bags.Spawn(at.X, at.Z);
            yield return Until(() => client.Bags.All.Count == 1, "the new bag shows on the client");
            client.GrabOrDropBag();
            yield return Until(() => host.Bags.Carrying(client.Me.Value) != null, "the host lets the client pick it up");
            yield return Until(() => client.Bags.Carrying(client.Me.Value) != null, "and the client sees it in its hands");
            Assert.AreEqual(host.Bags.All[0].Id, client.Bags.All[0].Id);
            yield return Until(() => client.Notice.Length > 0, "and says so");
            client.ThrowBag();
            yield return Until(() => host.Bags.Carrying(client.Me.Value) == null && (bag.Airborne || bag.Y < LooseBags.CarryHeight - 0.05f || bag.VX != 0f || bag.VZ != 0f), "the host throws it");
            yield return Until(() => client.Bags.Carrying(client.Me.Value) == null, "the client's hands are empty again");
            Assert.AreEqual(1, host.View.BagThrows);
        }

        [UnityTest] public IEnumerator A_Client_Who_Loses_The_Link_Rejoins_As_The_Same_Player_At_The_Same_Station()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NetTestRejoin", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            const int port = 47816;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3 && client.View.TryCrew(client.Me.Value, out _) && host.Roster.Has(client.Me), "the client is aboard");
            client.TakeStation(StationId.DoorOperator);
            yield return Until(() => client.Station == StationId.DoorOperator, "client mans the doors");
            var me = client.Me;
            Assert.IsFalse(client.Net.CanRejoin, "nothing to come back to while connected");

            client.Net.SimulateLink(1f);                               // the cable is out: ten seconds until the host gives up, ten more until the client does
            yield return Until(() => host.Net.Session.PlayerCount == 1 && !host.Roster.Has(me), "the host drops the silent player", 20f);
            Assert.IsFalse(host.StationOf(me).HasValue, "the station is free meanwhile");
            yield return Until(() => client.Net.CanRejoin && client.Net.Session == null, "the client notices and keeps its ticket", 20f);

            Assert.IsTrue(client.Net.Rejoin());
            yield return Until(() => client.Link != null && client.Replica && client.Link.StatesReceived > 3, "back in the running shift");
            Assert.AreEqual(me, client.Me, "the same player");
            yield return Until(() => host.StationOf(me) == StationId.DoorOperator && client.Station == StationId.DoorOperator, "and back at the doors", 30f);
            Assert.IsFalse(client.Net.CanRejoin);

            host.Net.Leave();
            yield return Until(() => client.Net.Session == null, "the host leaves");
            Assert.IsFalse(client.Net.CanRejoin, "nothing to come back to when the host left on purpose");
        }

        string _seatFolder;
        static string TempSeatFolder() => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tt-seat-" + System.Guid.NewGuid().ToString("N"));

        IEnumerator LoadGames(string scene, int count)
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene(scene, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
        }

        [UnityTest] public IEnumerator A_Client_Whose_Game_Was_Killed_Joins_Back_As_The_Same_Player()
        {
            yield return LoadGames("NetTestKilled", 3);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1]; var again = games[2];
            _seatFolder = TempSeatFolder();
            client.Net.Seats = new TerribleTransit.Net.SavedSeatStore(_seatFolder);
            const int port = 47818;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && client.Link.StatesReceived > 3 && host.Roster.Has(client.Me), "the client is aboard");
            client.TakeStation(StationId.DoorOperator);
            yield return Until(() => client.Station == StationId.DoorOperator, "client mans the doors");
            var me = client.Me;

            // killed: nothing more is sent or written, and no goodbye
            client.Net.SimulateLink(1f); client.Net.Seats.Dispose(); client.Net.enabled = false;

            again.Net.Seats = new TerribleTransit.Net.SavedSeatStore(_seatFolder);
            Assert.IsTrue(again.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => again.Link != null && again.Replica && again.Link.StatesReceived > 3, "the new game is in the running shift");
            Assert.AreEqual(me, again.Me, "the same player");
            Assert.AreEqual(2, host.Net.Session.PlayerCount);
            yield return Until(() => host.StationOf(me) == StationId.DoorOperator && again.Station == StationId.DoorOperator, "and back at the doors", 30f);
        }

        [UnityTest] public IEnumerator A_Seat_The_Host_No_Longer_Knows_Does_Not_Stop_A_Join()
        {
            yield return LoadGames("NetTestStaleSeat", 2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            _seatFolder = TempSeatFolder();
            client.Net.Seats = new TerribleTransit.Net.SavedSeatStore(_seatFolder);
            const int port = 47819;
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            const string stale = "00000000000000000000000000000000";
            client.Net.Seats.Keep(new RejoinToken(stale, now, now, new PlayerId(5)), "127.0.0.1", port, "Ben", now);
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session != null && client.Net.Session.State == SessionState.Lobby, "joins as a new player");
            Assert.IsTrue(client.Net.Seats.TryGet(now, out var seat));
            Assert.AreNotEqual(stale, seat.Token.Value, "the new seat replaced the stale one");
        }

        [UnityTest] public IEnumerator A_Late_Joiner_Is_Not_Told_Of_Old_Road_Events()
        {
            yield return LoadGames("NetTestLateQuiet", 2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            const int port = 47820;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => host.Link != null, "the host drives alone");
            // things that happened before anybody else was there
            host.View.RoadWarnings = 2; host.View.RoadHits = 1; host.View.BagKnocks = 1;
            host.View.LastWarnKind = host.View.LastHitKind = (byte)ShiftEventKind.Pothole;

            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => client.Link != null && client.Link.StatesReceived > 3 && client.Link.PassengerStatesReceived > 1, "the newcomer sees the shift");
            yield return null;
            Assert.IsFalse(client.View.AwaitingHost);
            Assert.AreEqual(2, client.View.RoadWarnings, "it knows the count");
            Assert.AreEqual(0, client.Audio.Played(GameSound.RoadWarn), "but hears no old warning");
            Assert.AreEqual(0, client.Audio.Played(GameSound.RoadHit));
            Assert.AreNotEqual(client.Text("event.pothole.warn"), client.Notice);
            Assert.AreNotEqual(client.Text("event.pothole.hit"), client.Notice);
        }

        static string Seen(PassengerCrowd.Rider c) => c == null || c.Root == null ? "no figure" : "aboard " + c.Aboard + ", leaving " + c.Leaving + ", walking " + c.Walking + ", seat " + c.Seat + ", pose " + c.Figure.Pose + ", at " + c.Root.localPosition.ToString("F2");

        static readonly bool[] MidStep = { false, true };

        /// <summary>midStep: the client's own figure is half way down a step when it hears of the hit, and cannot fall that instant.</summary>
        [UnityTest] public IEnumerator A_Thrown_Case_Knocks_A_Passenger_Over_On_Host_And_Client([ValueSource(nameof(MidStep))] bool midStep)
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NetTestKnock", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < 2; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            const int port = 47817;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3, "shift state reaches the client");
            host.Bags.Clear();
            for (int i = 0; i < 300 && host.Shift.Aboard == 0; i++) host.Shift.Tick(0.1f, host.Shift.StopDistance(0), 0f, null);      // somebody gets on, without driving there
            Assert.Greater(host.Shift.Aboard, 0);
            int id = host.Shift.Sim.Agents[0].Id;
            yield return Until(() => host.Crowd.Of(id)?.Aboard == true && client.Crowd.Of(id)?.Aboard == true, "both screens have them aboard");
            var rider = host.Crowd.Of(id);
            float mood = host.Shift.Sim.Agents[0].Mood; int hostFalls = host.Crowd.Falls, clientFalls = client.Crowd.Falls;
            if (midStep)
            {
                var figure = client.Crowd.Of(id);
                yield return Until(() => figure.Walking && figure.Figure.Pose == PassengerPose.walk, "their figure on the client is walking");
                figure.Root.localPosition += Vector3.up * (PassengerCrowd.StepHeight * 2f);        // the next point is now a step down
                yield return null;
                Assert.AreEqual(PassengerPose.exit_step, figure.Figure.Pose, "and is now stepping down to it");
            }
            rider.Root.localPosition = new Vector3(0f, rider.Root.localPosition.y, 1.5f);        // stand them in the aisle
            var bag = host.Bags.Spawn(0f, 1.2f); bag.Y = 1f; bag.VZ = LooseBags.ThrowSpeed; bag.VY = LooseBags.ThrowLift; bag.Airborne = true;
            yield return Until(() => host.View.BagKnocks == 1, "the host counts the hit", 2f);
            Assert.AreEqual(id, host.View.LastKnockId);
            Assert.AreEqual(hostFalls + 1, host.Crowd.Falls, "the passenger goes down");
            Assert.Less(host.Shift.Sim.Agents[0].Mood, mood - DemoGame.BagHitUpset * 0.5f, "and is not happy about it");
            string told = null;                                             // the client's rider on the frame the client heard of the hit
            for (float end = Time.realtimeSinceStartup + 10f; !(client.View.BagKnocks == 1 && client.Crowd.Falls > clientFalls); )
            {
                var c = client.Crowd.Of(id);
                if (told == null && client.View.BagKnocks == 1) told = Seen(c);
                Assert.Less(Time.realtimeSinceStartup, end, "timed out: the client sees the same passenger go down (knocks " + client.View.BagKnocks + ", falls " + client.Crowd.Falls + " from " + clientFalls
                    + ", now " + Seen(c) + "; when told " + (told ?? "never") + ")");
                yield return null;
            }
            yield return Until(() => client.Notice.Length > 0, "and says so");
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(1, host.View.BagKnocks, "one throw, one hit");
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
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
    }
}
