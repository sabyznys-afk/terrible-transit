using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Loads the committed demo scene, drives it with a scripted input and saves a picture of what the player sees.</summary>
    public class DemoScenePlayModeTests
    {
        sealed class Scripted : IInputService, IAxisInputSource
        {
            public float Throttle, Steer, Brake;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : a == DriverActions.Steer ? Steer : a == DriverActions.Brake ? Brake : 0f;
        }

        float _scale; Scene _previous, _isolated;

        // The demo runs in its own scene with its own PhysX world, so it leaves nothing behind for later physics tests.
        [SetUp] public void SetUp()
        {
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("DemoTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);   // everything the demo spawns lands here
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        static IEnumerator Sim(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        // A bus left behind stands on the origin with its cabin colliders and breaks whatever physics test runs there next.
        [UnityTest] public IEnumerator The_Bus_World_Goes_With_The_Game_Even_When_It_Was_Made_In_Another_Scene()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.SpawnBus(new Scripted());                                  // the active scene is the test's own, not the game's
            var world = game.Bus.transform.root.gameObject;
            Assert.AreNotEqual(game.gameObject.scene, world.scene, "the case under test: the two are in different scenes");
            yield return SceneManager.UnloadSceneAsync(game.gameObject.scene);
            yield return null;
            Assert.IsTrue(world == null, "the bus world went with the game");
        }

        [UnityTest] public IEnumerator Demo_Scene_Loads_Player_Drives_Leaves_The_Wheel_And_A_Picture_Is_Saved()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsNotNull(game, "DemoGame in scene"); Assert.IsNotNull(game.Bus, "bus spawned");
            var input = new Scripted(); game.SpawnBus(input);
            Assert.AreEqual(DemoGame.LocalPlayer, game.Cockpit.Operator, "player starts at the wheel");

            var start = game.Bus.transform.position;
            input.Throttle = 1f; yield return Sim(8f);
            var bus = game.Bus.Controller.Bus;
            Assert.Greater(bus.SpeedKph, 20f, "throttle accelerates"); Assert.Greater(Vector3.Distance(start, game.Bus.transform.position), 30f, "bus travels");
            Assert.Less(Vector3.Distance(game.BusVisual.position, game.Bus.transform.position), 2f, "picture follows the simulation");
            Assert.GreaterOrEqual(game.BusArt.WheelCount, 4, "the model's tyres and rims are found");
            float turned = game.BusArt.WheelAngle; yield return Sim(0.5f); Assert.AreNotEqual(turned, game.BusArt.WheelAngle, "a moving bus turns its wheels");
            input.Steer = 1f; yield return Sim(2f); Assert.Greater(bus.LateralOffsetM, 0.5f, "steering moves right in the lane");
            input.Steer = 0f;
            Assert.IsTrue(game.Hud.gameObject.activeSelf, "HUD visible at the wheel");

            // drive back to the start and stop at the first stop like a player would
            game.SpawnBus(input);
            float stop = game.Shift.StopDistance(0), limit = Time.time + 60f;
            while (Time.time < limit && !(game.Shift.DockedStop == 0))
            {
                float left = stop - game.BusDistance, speed = game.Bus.Controller.Bus.SpeedKph / 3.6f;
                float want = left > 1f ? Mathf.Min(10f, Mathf.Sqrt(2f * 2f * left)) : 0f;
                input.Throttle = speed < want - 0.2f ? 0.7f : 0f; input.Brake = speed > want + 0.2f || want <= 0f ? 0.6f : 0f;
                yield return null;
            }
            Assert.AreEqual(0, game.Shift.DockedStop, "stopped at the first stop (bus at " + game.BusDistance + " m, stop " + stop + " m)");
            // man the doors: the bus is parked, and the open door holds it even with the player back at the wheel
            input.Throttle = 0f; input.Brake = 1f; game.TakeStation(StationId.DoorOperator);
            Assert.IsTrue(game.Parked); Assert.IsTrue(game.Cockpit.Operator.IsNone);
            if (game.Shift.Door.State == DoorState.Closed) game.StationAction();
            yield return Sim(15f);
            Assert.AreEqual(DoorState.Open, game.Shift.Door.State, "a manned door stays open");
            Assert.AreEqual(1f, game.BusArt.Open, "the door leaves are drawn open");
            var street = GameObject.Find("Street");
            Assert.Greater(street.GetComponentsInChildren<MeshRenderer>().Length, 200, "street art along the route");
            Assert.IsEmpty(street.GetComponentsInChildren<Collider>(), "scenery has no colliders");
            Assert.IsEmpty(game.BusVisual.GetComponentsInChildren<Collider>(), "the bus model is picture only");
            Assert.Greater(game.BusVisual.GetComponentsInChildren<SkinnedMeshRenderer>().Length, 0, "passenger models aboard");
            Assert.AreEqual(0f, game.Bus.Controller.Bus.SpeedKph, 0.5f, "parked at the stop for the picture");
            Save(game);
            game.TakeStation(StationId.Driver); input.Brake = 0f; input.Throttle = 1f; float held = game.BusDistance; yield return Sim(2f);
            Assert.AreEqual(held, game.BusDistance, 0.5f, "cannot drive with the doors open");
            input.Throttle = 0f; game.TakeStation(StationId.DoorOperator); game.StationAction(); yield return Sim(3f);
            Assert.AreEqual(DoorState.Closed, game.Shift.Door.State);
            game.TakeStation(StationId.Conductor);
            for (int i = 0; i < 40 && game.Shift.Conductor.Queue.Count > 0; i++) game.StationAction();
            Assert.AreEqual(0, game.Shift.Conductor.Queue.Count);
            game.TakeStation(StationId.Driver); input.Brake = 1f; yield return null; yield return null;
            Assert.Greater(game.Shift.Aboard, 0, "passengers boarded"); Assert.Greater(game.Shift.Fares, 0);
            Assert.IsEmpty(game.BusVisual.GetComponentsInChildren<Collider>(), "passenger figures have no colliders");
            Assert.Greater(game.BusVisual.GetComponentsInChildren<MeshFilter>().Length, 10, "figures are drawn in the bus");
            Assert.AreEqual("", game.Summary(), "route not finished yet");
            game.TakeStation(StationId.Entertainer); var mode = game.Shift.Entertainer.Mode; game.StationAction();
            Assert.AreNotEqual(mode, game.Shift.Entertainer.Mode, "the action button reaches the manned station");
            game.TakeStation(StationId.Mechanic); Assert.AreEqual(StationId.Mechanic, game.Station);
            foreach (var id in new[] { StationId.Navigator, StationId.RoofOperator, StationId.Supervisor })
            {
                game.TakeStation(id); Assert.AreEqual(id, game.Station, "all eight stations can be manned");
                game.StationAction(); game.StationSecondAction(); yield return null;
            }
            game.TakeStation(StationId.Driver); yield return null; yield return null;
            input.Brake = 0f;

            input.Throttle = 1f; yield return Sim(4f);
            game.ToggleSeat(); yield return Sim(10f);
            Assert.IsFalse(game.Parked, "left the wheel while moving");
            Assert.IsTrue(game.Cockpit.Operator.IsNone);
            Assert.AreEqual(game.SpeedLimitMps * 0.6f, game.Bus.Controller.Bus.SpeedKph / 3.6f, 0.3f, "nobody at the wheel: Clunky Auto");
            Assert.IsFalse(game.Hud.gameObject.activeSelf, "HUD hidden when not driving");
        }

        // Overlay canvases never reach a camera's target texture, so they are switched to the camera for this one shot.
        static void Save(DemoGame game)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Debug.Log("Demo screenshot skipped: no graphics device"); return; }
            var canvases = new[] { game.Hud.Canvas, game.HelpCanvas };
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(game.gameObject.scene);   // sky and ambient light of the demo scene
            var rt = new RenderTexture(1280, 800, 24); var cam = game.Camera; cam.targetTexture = rt;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            Canvas.ForceUpdateCanvases(); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; }
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "demo.png"));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            SceneManager.SetActiveScene(active);
            Debug.Log("Demo screenshot written: " + path);
        }
    }
}
