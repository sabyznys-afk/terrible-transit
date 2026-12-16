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
    /// <summary>B06 in the demo scene, one test per failure: it affects the bus, the HUD says so, the Mechanic repairs it. Plus director and garage wiring.</summary>
    public class LiveShiftSystemsPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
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
            _isolated = SceneManager.CreateScene("LiveShiftSystemsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_game.Menu != null && _game.Menu.Blocking, "a menu would swallow the keys");
        }

        static IEnumerator Settle()
        {
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            yield return new WaitForSecondsRealtime(0.25f);          // the HUD text is rebuilt ten times a second
        }

        IEnumerator Break(BusSystem system)
        {
            yield return Load();
            _game.Shift.Damage.Strain(system, BusDamage.FailAt);
            Assert.IsTrue(_game.Shift.Damage.IsFailed(system));
            yield return Settle();
            StringAssert.Contains(_game.Text("game.break." + ShiftHud.SystemKeys[(int)system]), _game.ShiftHud.AlertText, "the HUD shows the failure");
        }

        IEnumerator Repair(BusSystem system)
        {
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            Assert.AreEqual(StationId.Mechanic, _game.Station);
            yield return new WaitForFixedUpdate();
            _game.StationAction();
            Assert.IsFalse(_game.Shift.Damage.IsFailed(system), "the Mechanic's button repairs it");
            yield return Settle();
        }

        [UnityTest] public IEnumerator Engine_Failure_Halves_Power_And_Is_Repaired()
        {
            yield return Break(BusSystem.Engine);
            Assert.LessOrEqual(_game.Bus.Controller.Power, BusDamage.FailedEnginePowerCap);
            yield return Repair(BusSystem.Engine);
            Assert.Greater(_game.Bus.Controller.Power, BusDamage.FailedEnginePowerCap);
        }

        [UnityTest] public IEnumerator Tyre_Failure_Pulls_The_Steering_And_Is_Repaired()
        {
            yield return Break(BusSystem.Tyres);
            Assert.AreNotEqual(0f, _game.Bus.Controller.SteerBias);
            yield return Repair(BusSystem.Tyres);
            Assert.AreEqual(0f, _game.Bus.Controller.SteerBias);
        }

        [UnityTest] public IEnumerator Brake_Failure_Weakens_The_Brakes_And_Is_Repaired()
        {
            yield return Break(BusSystem.Brakes);
            float full = _game.Bus.Controller.Profile.MaxBrakeMps2;
            Assert.AreEqual(full * BusDamage.FadedBrakeFactor, _game.Bus.Controller.Bus.MaxBrakeMps2, 1e-4f);
            yield return Repair(BusSystem.Brakes);
            Assert.AreEqual(full, _game.Bus.Controller.Bus.MaxBrakeMps2, 1e-4f);
        }

        [UnityTest] public IEnumerator Door_Failure_Jams_The_Door_And_Is_Repaired()
        {
            yield return Break(BusSystem.Door);
            Assert.IsTrue(_game.Shift.Door.Stuck);
            Assert.IsFalse(_game.Shift.DoorAction(0f).IsOk, "a jammed door does not move");
            yield return Repair(BusSystem.Door);
            Assert.IsFalse(_game.Shift.Door.Stuck);
        }

        [UnityTest] public IEnumerator Light_Failure_Puts_The_Lights_Out_And_Is_Repaired()
        {
            yield return Break(BusSystem.Lights);
            Assert.IsTrue(_game.BusArt.LightsOut);
            yield return Repair(BusSystem.Lights);
            Assert.IsFalse(_game.BusArt.LightsOut);
        }

        [UnityTest] public IEnumerator Director_Event_Is_Announced_And_Listed_On_The_Hud()
        {
            yield return Load();
            _game.DirectorEvents = true; _game.RoadEvents = true;
            _game.Restart();
            yield return Settle();
            Assert.IsTrue(_game.Director.ShiftActive);
            var started = _game.Runner.ForceStart("fog_bank");
            Assert.IsNotNull(started);
            yield return new WaitForSecondsRealtime(0.25f);
            StringAssert.Contains(_game.Text("evt.fog_bank.name"), _game.ShiftHud.AlertText);
        }

        [UnityTest] public IEnumerator Open_Shop_Refuses_A_Bus_The_Company_Cannot_Have()
        {
            yield return Load();
            Assert.IsNull(_game.TryTakeBus(0), "with the shop shut every bus is free");
            _game.ShopOpen = true;
            Assert.IsNotEmpty(_game.BusTag(1), "a bus not yet owned shows its price or what unlocks it");
            Assert.IsNotNull(_game.TryTakeBus(1), "a new company cannot afford or has not unlocked it");
        }
    }
}
