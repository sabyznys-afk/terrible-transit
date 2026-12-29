using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>A played game on foot: E takes only the station you stand at, and the bus waits for everybody outside (DR-0024).</summary>
    public class PlayedWalkingPlayModeTests
    {
        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle, Brake;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == "drive.throttle" ? Throttle : a == "drive.brake" ? Brake : 0f;
        }
        readonly Pedals _pedals = new Pedals();

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset(); _pedals.Throttle = _pedals.Brake = 0f;
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("PlayedWalkingTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Load()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.RecoveryOn = false; _game.RoadEvents = false; _game.DriverlessStops = true;     // as a played game has it
            _game.SpawnBus(_pedals); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate();
        }

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!done()) { Assert.Less(Time.time, end, "timed out: " + what); yield return null; }
        }

        IEnumerator DriveToTheFirstStop()
        {
            float stop = _game.Shift.StopDistance(0), end = Time.time + 90f;
            while (_game.Shift.DockedStop != 0)
            {
                Assert.Less(Time.time, end, "timed out: the first stop (bus at " + _game.BusDistance + " m, stop " + stop + " m)");
                float left = stop - _game.BusDistance, speed = _game.Bus.Controller.Bus.SpeedKph / 3.6f;
                float want = left > 1f ? Mathf.Min(10f, Mathf.Sqrt(2f * 2f * left)) : 0f;
                _pedals.Throttle = speed < want - 0.2f ? 0.7f : 0f; _pedals.Brake = speed > want + 0.2f || want <= 0f ? 0.6f : 0f;
                yield return null;
            }
            _pedals.Throttle = 0f; _pedals.Brake = 0f;
        }

        [UnityTest] public IEnumerator E_Away_From_Every_Station_Leaves_You_Where_You_Are()
        {
            yield return Load();
            _game.ToggleSeat();
            yield return Until(() => !_game.Station.HasValue, 5f, "left the wheel");
            var finder = new CrewPathfinder(_game.CrewWorld);
            yield return Walk(_game.Me, finder, 0f, -4f);
            var before = Where(_game.Me);
            foreach (var id in ShiftHud.Order) Assert.IsFalse(_game.CrewWorld.CanUseStation(before, id), "set-up: no station within reach, " + id);

            _game.ToggleSeat();
            Assert.AreEqual(_game.Text("hud.no_seat_here"), _game.Notice);
            yield return Wait(4f);
            var after = Where(_game.Me);
            Assert.IsNull(_game.Station, "nobody is carried to the wheel");
            Assert.AreEqual(before.Z, after.Z, 0.05f, "and nobody starts walking there");
        }

        [UnityTest] public IEnumerator The_Bus_Stays_While_Somebody_Is_Outside()
        {
            yield return Load();
            yield return DriveToTheFirstStop();
            var mate = new PlayerId(99);
            Assert.IsTrue(_game.Roster.Add(mate)); _game.Roster.Place(mate, StationId.DoorOperator);
            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk, "open");
            yield return Until(() => _game.Shift.Door.State == DoorState.Open, 10f, "doors open");

            var finder = new CrewPathfinder(_game.CrewWorld);
            float outside = _game.CrewWorld.Layout.halfWidth + 0.8f, door = _game.CrewWorld.Layout.doors[1].z;
            yield return Walk(mate, finder, outside, door);
            Assert.IsTrue(_game.CrewWorld.IsOutside(Where(mate)), "set-up: on the pavement");
            yield return Shut();

            float from = _game.BusDistance;
            _pedals.Throttle = 1f;
            yield return Wait(4f);
            Assert.AreEqual(from, _game.BusDistance, 0.05f, "the bus does not leave them behind");
            Assert.AreEqual(0f, _game.Bus.Controller.Bus.SpeedKph, 0.1f);
            Assert.AreEqual(_game.Text("hud.crew_outside"), _game.Notice);
            Assert.IsTrue(_game.CrewWorld.IsOutside(Where(mate)), "and they are still outside, not put back in");

            _pedals.Throttle = 0f;
            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk, "open again");
            yield return Until(() => _game.Shift.Door.State == DoorState.Open, 10f, "doors open");
            yield return Walk(mate, finder, 0f, door);
            yield return Shut();
            _pedals.Throttle = 1f;
            yield return Until(() => _game.BusDistance > from + 3f, 15f, "with everybody aboard the bus leaves");
        }

        /// <summary>The driver waits for the last passenger and shuts the doors (pressing earlier jams them).</summary>
        IEnumerator Shut()
        {
            yield return Until(() => _game.Shift.Door.State == DoorState.Open && _game.Shift.Pending.Count == 0 && !_game.Crowd.DoorwayOccupied, 60f, "the passengers are through");
            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk, "shut");
            yield return Until(() => _game.Shift.Door.State == DoorState.Closed, 10f, "doors shut");
        }

        CrewState Where(PlayerId player) { Assert.IsTrue(_game.Roster.TryGet(player, out var s)); return s; }

        /// <summary>Walks one of the crew through the game's own crew simulation along a route, by their controls.</summary>
        IEnumerator Walk(PlayerId player, CrewPathfinder finder, float x, float z)
        {
            var path = new List<CrewWaypoint>();
            var all = new CrewState[1] { Where(player) };
            var doors = CrewDoors.Stopped(_game.Shift.Door.State == DoorState.Open, _game.Shift.Door.State == DoorState.Open);
            Assert.IsTrue(finder.TryFindPath(all, 1, 0, CrewLevel.Cabin, x, z, 0.2f, doors, false, path), "a way to " + x + ", " + z);
            var follower = new CrewPathFollower(); float end = Time.time + 30f;
            var input = default(CrewInput);
            if (player == _game.Me) _game.WalkControls = () => input;
            while (follower.TryGetInput(_game.CrewWorld, Where(player), path, Time.fixedDeltaTime, out input))
            {
                Assert.Less(Time.time, end, "timed out walking to " + x + ", " + z + " from " + Where(player).X + ", " + Where(player).Z);
                if (player != _game.Me) _game.Roster.Wish(player, input);
                yield return new WaitForFixedUpdate();
            }
            input = default;
            if (player != _game.Me) _game.Roster.Wish(player, default);
        }
    }
}
