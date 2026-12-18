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
    /// <summary>Free driving in the demo scene, with the flag on: off the route and back, walls and the map's edge hold, stops work from any side.</summary>
    public class FreeRoamPlayModeTests
    {
        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : a == DriverActions.Brake ? Brake : a == DriverActions.Steer ? Steer : 0f;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game; Pedals _pedals;
        BusRouteFollower Bus => _game.Bus.Controller.Bus;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("FreeRoamTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            Assert.IsFalse(_game.FreeRoam, "automated runs ask for free driving");
            _game.FreeRoam = true; _game.RoadEvents = false;
            _pedals = new Pedals();
            _game.SpawnBus(_pedals); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.IsTrue(_game.Roaming);
            // Until the first input frame the spawned bus counts as Clunky Auto's, and a test that moves it elsewhere then
            // looks like the autopilot driving past every stop in between: wait until the driver has it.
            float deadline = Time.time + 10f;
            while (!_game.Bus.Controller.PlayerSteering) { Assert.Less(Time.time, deadline, "the driver has the wheel"); yield return new WaitForFixedUpdate(); }
        }

        // game seconds; after every frame the bus must be somewhere it may be
        IEnumerator Run(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
                Assert.IsTrue(_game.RoamWorld.Free(Bus.Box), "the bus is inside something or outside the map at " + Bus.Position.X + ", " + Bus.Position.Z);
            }
        }

        float FromStops(float x, float z)
        {
            float near = float.MaxValue;
            foreach (var s in _game.Shift.StopSpots) near = Mathf.Min(near, Vector2.Distance(new Vector2(x, z), new Vector2(s.X, s.Z)));
            return near;
        }

        // a free, open spot well off the road, facing north
        void GoOffRoad()
        {
            var start = Bus.Position;
            for (float z = 60f; z < 600f; z += 10f)
                foreach (float x in new[] { -25f, 25f, -45f, 45f, -70f, 70f })
                {
                    if (!Bus.PlaceAt(start.X + x, start.Z + z, 0f) || Bus.OffRoadM < 15f || FromStops(start.X + x, start.Z + z) < 25f) continue;
                    var ahead = new RoamBox(start.X + x, start.Z + z + 8f, DemoGame.BusHalfWidthM, _game.CrewWorld.Layout.halfLength + 8f, 0f);
                    if (_game.RoamWorld.Free(ahead)) return;
                }
            Assert.Fail("no open ground off the road");
        }

        [UnityTest] public IEnumerator Drives_Off_The_Route_And_Back_To_The_Road_Puts_It_There_Again()
        {
            yield return Load();
            GoOffRoad();
            var from = Bus.Position; float progress = _game.BusDistance;
            _pedals.Throttle = 0.25f;
            yield return Run(1.5f);
            _pedals.Throttle = 0f;
            Assert.Greater(Bus.Position.Z, from.Z + 1f, "it drove");
            Assert.IsFalse(Bus.OnRoad, "nothing pulled it back to the route");
            Assert.GreaterOrEqual(_game.BusDistance, progress);
            Assert.AreEqual(0, _game.Shift.Missed);
            GameKeys.Press(KeyBindings.Active.Primary(KeyBindings.BackToRoad));
            yield return Run(0.5f);
            Assert.Less(Bus.OffRoadM, 0.5f);
            Assert.AreEqual(1, Bus.Returns);
            Assert.AreEqual(_game.Text("hud.free.returned"), _game.HudNotice);
        }

        [UnityTest] public IEnumerator Cannot_Pass_Through_A_Solid_And_Reverses_Out()
        {
            yield return Load();
            float halfLength = _game.CrewWorld.Layout.halfLength;
            Vector2 centre = default, way = default; bool found = false;
            foreach (var solid in _game.RoamWorld.Solids)
            {
                if (solid.HalfWidth < 4f || solid.HalfLength < 4f || FromStops(solid.X, solid.Z) < 40f) continue;
                for (int k = 0; k < 4 && !found; k++)
                {
                    float yaw = k * 90f;
                    way = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
                    centre = new Vector2(solid.X, solid.Z);
                    var at = centre - way * (solid.Radius + halfLength + 4f);
                    found = Bus.PlaceAt(at.x, at.y, yaw);
                }
                if (found) break;
            }
            Assert.IsTrue(found, "a solid with room in front of it");
            _pedals.Throttle = 0.2f;
            yield return Run(5f);
            _pedals.Throttle = 0f;
            var stopped = new Vector2(Bus.Position.X, Bus.Position.Z);
            Assert.Less(Vector2.Dot(stopped - centre, way), 0f, "it did not get past the middle");
            yield return Run(1f);
            var rest = new Vector2(Bus.Position.X, Bus.Position.Z);
            _pedals.Brake = 1f;
            yield return Run(3f);
            _pedals.Brake = 0f;
            Assert.Less(Vector2.Dot(new Vector2(Bus.Position.X, Bus.Position.Z) - rest, way), -2f, "holding the brake backed it away");
        }

        [UnityTest] public IEnumerator A_Stop_Is_Served_When_Approached_From_The_Opposite_Direction()
        {
            yield return Load();
            var spot = _game.Shift.StopSpots[1];
            // the stretch of road at stop 1, facing back the way the route came, in the other lane
            Assert.IsTrue(Bus.PlaceAt(spot.X, spot.Z, 0f));
            Bus.BackToRoad();
            float yaw = Bus.YawDegrees, rad = yaw * Mathf.Deg2Rad;
            Assert.IsTrue(Bus.PlaceAt(spot.X - Mathf.Cos(rad) * 3.5f, spot.Z + Mathf.Sin(rad) * 3.5f, yaw + 180f));
            float end = Time.time + 30f;
            while (!_game.Shift.Served(1)) { Assert.Less(Time.time, end, "stop 1 served"); yield return null; }
            Assert.IsFalse(_game.Shift.Served(0));
            Assert.AreEqual(0, _game.Shift.Missed, "stop 0 was not missed by being elsewhere");
            Assert.GreaterOrEqual(_game.BusDistance, _game.Shift.StopDistance(1) - 1f);
        }

        [UnityTest] public IEnumerator The_Map_Edge_Holds()
        {
            yield return Load();
            var world = _game.RoamWorld;
            bool found = false;
            for (float z = world.MinZ + 30f; z < world.MaxZ - 30f && !found; z += 25f) found = Bus.PlaceAt(world.MaxX - 20f, z, 90f);
            Assert.IsTrue(found);
            _pedals.Throttle = 0.3f;
            yield return Run(5f);
            Assert.LessOrEqual(Bus.Position.X + _game.CrewWorld.Layout.halfLength, world.MaxX + 0.05f);
        }

        [UnityTest] public IEnumerator Standing_To_Look_Around_Is_Not_Recovered()
        {
            yield return Load();
            GoOffRoad();
            _game.RecoveryOn = true;
            yield return Run(60f);                 // longer than the watchdog's rest stop
            Assert.IsTrue(_game.StandingByChoice);
            Assert.AreEqual(0, _game.RecoveryOrders);
            Assert.AreEqual(StationId.Driver, _game.Station, "still at the wheel");
            Assert.AreEqual(0, Bus.Returns, "and still where the player left the bus");
        }

        [UnityTest] public IEnumerator Left_Without_A_Driver_Off_The_Road_It_Is_Put_Back_With_A_Message()
        {
            yield return Load();
            GoOffRoad();
            _pedals.Throttle = 0.25f;
            yield return Run(1f);
            _game.TakeStation(null);               // the driver gets up while moving: Clunky Auto takes over
            yield return Run(8f);
            Assert.AreEqual(1, Bus.AutoReturns);
            Assert.Less(Bus.OffRoadM, 1f);
        }
    }
}
