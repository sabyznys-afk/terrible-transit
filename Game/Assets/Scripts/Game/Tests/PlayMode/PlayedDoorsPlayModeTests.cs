using System;
using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>A played game: the driver presses for the doors, and they never shut with a passenger on the way through.</summary>
    public class PlayedDoorsPlayModeTests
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
            _isolated = SceneManager.CreateScene("PlayedDoorsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        [UnityTest] public IEnumerator The_Door_Waits_For_The_Driver_And_Never_Shuts_On_A_Passenger()
        {
            yield return Load();
            yield return DriveToTheFirstStop();
            yield return Wait(8f);
            Assert.AreEqual(0, _game.Shift.DockedStop, "set-up: standing at the stop");
            Assert.AreEqual(DoorState.Closed, _game.Shift.Door.State, "nothing opens it by itself");

            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk, "the driver has a door button");
            yield return Until(() => _game.Crowd.DoorwayOccupied, 20f, "somebody starts getting on");
            Assert.IsFalse(_game.DoorButtonFor(_game.Me).Value.IsOk, "not with somebody in the doorway");
            Assert.AreEqual(DoorState.Open, _game.Shift.Door.State);

            Assert.IsFalse(_game.ClockHeld, "while the sim is still taking people on, the time counts");
            yield return Until(() => _game.Shift.Pending.Count == 0, 90f, "the sim has them all");
            Assert.IsTrue(_game.Crowd.DoorwayOccupied, "set-up: the last figure is still walking in");
            Assert.IsTrue(_game.ClockHeld, "waiting for them does not eat the shift's time");
            yield return Until(() => !_game.Crowd.DoorwayOccupied && _game.Shift.Pending.Count == 0, 90f, "everybody is in");
            Assert.Greater(_game.Shift.Aboard, 0);
            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk);
            yield return Until(() => _game.Shift.Door.State == DoorState.Closed, 20f, "it shuts");
            Assert.IsFalse(_game.ClockHeld);
        }
    }
}
