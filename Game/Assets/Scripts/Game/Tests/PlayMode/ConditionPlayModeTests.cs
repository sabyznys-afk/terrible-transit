using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Economy;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Making the real bus ready by hand before a shift: litter and inspection (DR-0035).</summary>
    public class ConditionPlayModeTests
    {
        sealed class Pedals : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("ConditionTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.path == "Assets/Scenes/Demo.unity" && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        static IEnumerator LoadDemo()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
        }

        IEnumerator Load(int cash)
        {
            yield return LoadDemo();
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.RecoveryOn = false; _game.RoadEvents = false; _game.DriverlessStops = true;
            _game.SpawnBus(new Pedals()); _game.WalkControls = () => default(CrewInput);
            if (cash > 0) _game.Economy.Award("test-cash", Currency.Cash, cash);
            yield return new WaitForFixedUpdate();
        }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!done()) { Assert.Less(Time.time, end, "timed out: " + what); yield return null; }
        }

        BusCondition Books => _game.Conditions.Of(DepotCatalog.Buses[_game.ShiftBus].Id);
        CrewState Where() { Assert.IsTrue(_game.Roster.TryGet(_game.Me, out var s)); return s; }
        int Cash => (int)_game.Economy.Get(Currency.Cash);

        IEnumerator Board()
        {
            _game.BoardFromDepot();
            yield return Until(() => _game.Shift.Door.State == DoorState.Open, 10f, "the door is open");
        }

        IEnumerator Walk(Vector3 to)
        {
            var path = new List<CrewWaypoint>();
            var all = new CrewState[1] { Where() };
            bool open = _game.Shift.Door.State == DoorState.Open;
            Assert.IsTrue(new CrewPathfinder(_game.CrewWorld).TryFindPath(all, 1, 0, CrewLevel.Cabin, to.x, to.z, 0.3f, CrewDoors.Stopped(open, open), false, path), "a way to " + to);
            var follower = new CrewPathFollower(); float end = Time.time + 40f;
            var input = default(CrewInput);
            _game.WalkControls = () => input;
            while (follower.TryGetInput(_game.CrewWorld, Where(), path, Time.fixedDeltaTime, out input))
            {
                Assert.Less(Time.time, end, "timed out walking to " + to + " from " + Where().X + ", " + Where().Z);
                yield return new WaitForFixedUpdate();
            }
            input = default;
            yield return new WaitForFixedUpdate();
        }

        // the use key, then stand there until the job is done
        IEnumerator Use(Func<bool> done, string what)
        {
            _game.ToggleSeat();
            yield return Until(done, 8f, what);
        }

        [UnityTest] public IEnumerator A_Dirty_And_Worn_Bus_Is_Made_Ready_By_Hand()
        {
            yield return Load(500);
            Books.SetWear((int)BusSystem.Brakes, 40f);
            Books.LeaveLitter(12);
            yield return Board();
            var state = _game.Condition;
            Assert.IsTrue(state.Active);
            Assert.AreEqual(2, BusCondition.CountBits(state.Litter));
            Assert.AreEqual(40f, _game.Shift.Damage.Wear(BusSystem.Brakes), 0.01f, "the wear left behind is on the bus");
            Assert.AreEqual(2, _game.Shift.Litter);
            Assert.IsFalse(state.Ready);

            for (int spot = 0; spot < BusCondition.LitterSpots; spot++)
            {
                if ((state.Litter & (1 << spot)) == 0) continue;
                int bit = 1 << spot;
                yield return Walk(_game.LitterLocal(spot));
                yield return Use(() => (_game.Condition.Litter & bit) == 0, "litter " + spot + " picked up");
            }
            Assert.AreEqual(0, _game.Shift.Litter);

            foreach (var system in new[] { BusSystem.Brakes, BusSystem.Door, BusSystem.Tyres, BusSystem.Lights, BusSystem.Engine })
            {
                int i = (int)system;
                yield return Walk(_game.CheckLocal(system));
                yield return Use(() => _game.Condition.IsChecked(i), system + " checked");
                if (system != BusSystem.Brakes) continue;
                Assert.AreEqual(ConditionEvent.FoundFault, state.Event);
                int before = Cash, cost = BusCondition.CostFor(40);
                yield return Use(() => _game.Condition.Wear[i] == 0, "brakes repaired");
                Assert.AreEqual(before - cost, Cash);
                Assert.AreEqual(0f, _game.Shift.Damage.Wear(BusSystem.Brakes));
                Assert.AreEqual(LedgerKind.Maintenance, _game.Ledger.Entries[_game.Ledger.Entries.Count - 1].Kind);
            }
            Assert.IsTrue(state.Ready);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(_game.Text("service.panel.ready"), _game.ShiftHud.Readiness, "the results ticket says so");
        }

        [UnityTest] public IEnumerator Without_Money_The_Fault_Stays_And_Is_Still_There_Next_Time()
        {
            yield return Load(0);
            Books.SetWear((int)BusSystem.Door, 30f);
            yield return Board();
            int door = (int)BusSystem.Door;
            yield return Walk(_game.CheckLocal(BusSystem.Door));
            yield return Use(() => _game.Condition.IsChecked(door), "door checked");
            yield return Use(() => _game.Condition.Event == ConditionEvent.NoMoney, "repair refused");
            Assert.AreEqual(30, _game.Condition.Wear[door]);
            Assert.AreEqual(0, Cash, "nothing is taken");

            _game.LeaveConditionRun();
            Assert.GreaterOrEqual(Books.Wear(door), 30f);
        }

        [UnityTest] public IEnumerator A_Shift_That_Skips_The_Depot_Has_Nothing_To_Look_After()
        {
            yield return Load(0);
            Books.SetWear((int)BusSystem.Brakes, 40f); Books.LeaveLitter(30);
            _game.SpawnBus(new Pedals());
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(_game.Condition.Active);
            Assert.AreEqual(0f, _game.Shift.Damage.Wear(BusSystem.Brakes));
            Assert.AreEqual(0, _game.Shift.Litter);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual("", _game.ShiftHud.Readiness, "a borrowed bus gets no line");
        }

        [UnityTest] public IEnumerator A_Client_Sees_The_Condition_The_Host_Holds()
        {
            yield return LoadDemo();
            yield return LoadDemo();
            yield return null; yield return null;
            var games = UnityEngine.Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            Assert.AreEqual(2, games.Length);
            var host = games[0]; var client = games[1];
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, 47831, "Anna"));
            Assert.IsTrue(client.Net.Join("127.0.0.1", 47831, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, 40f, "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), 40f, "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            yield return Until(() => client.Link != null && client.Link.StatesReceived > 3, 40f, "shift state reaches the client");

            host.Conditions.Of(DepotCatalog.Buses[host.ShiftBus].Id).LeaveLitter(18);
            host.BoardFromDepot();
            yield return Until(() => client.Condition.Active, 40f, "the client hears of the bus's condition");
            Assert.AreEqual(host.Condition.Litter, client.Condition.Litter);
            Assert.AreEqual(3, BusCondition.CountBits(client.Condition.Litter));
        }
    }
}
