using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>A played game: a bus nobody is driving does not move by itself, however long it waits.</summary>
    public class AbandonedBusPlayModeTests
    {
        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == "drive.throttle" ? Throttle : 0f;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game;
        readonly Pedals _pedals = new Pedals();

        [SetUp] public void SetUp()
        {
            GameKeys.Reset(); _pedals.Throttle = 0f;
            _scale = Time.timeScale; Time.timeScale = 20f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("AbandonedBusTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.RecoveryOn = true; _game.RoadEvents = false; _game.DriverlessStops = true;     // as a played game has it
            _game.SpawnBus(_pedals); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate();
        }

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        [UnityTest] public IEnumerator An_Empty_Seat_Leaves_The_Bus_Standing_And_Nobody_Is_Sent_To_Drive_It()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, null);
            float from = _game.BusDistance;
            yield return Wait(120f);
            Assert.AreEqual(from, _game.BusDistance, 0.5f, "it stands where it was left");
            Assert.AreEqual(0, _game.RecoveryOrders, "and nothing is ordered");
        }

        [UnityTest] public IEnumerator Leaving_The_Wheel_Of_A_Moving_Bus_Brings_It_To_A_Stand()
        {
            yield return Load();
            _pedals.Throttle = 1f;
            yield return Wait(6f);
            Assert.Greater(_game.Bus.Controller.Bus.SpeedKph, 20f, "set-up: under way");
            _pedals.Throttle = 0f;
            _game.TakeStationFor(_game.Me, null);
            yield return Wait(15f);
            float stood = _game.BusDistance;
            Assert.Less(_game.Bus.Controller.Bus.SpeedKph, 0.5f);
            yield return Wait(60f);
            Assert.AreEqual(stood, _game.BusDistance, 0.5f, "and stays there");
        }
    }
}
