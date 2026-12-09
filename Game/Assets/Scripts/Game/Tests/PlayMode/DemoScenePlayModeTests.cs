using System.Collections;
using System.Collections.Generic;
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
            public float Throttle, Steer;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : a == DriverActions.Steer ? Steer : 0f;
        }

        float _scale; HashSet<GameObject> _before;
        [SetUp] public void SetUp() { _scale = Time.timeScale; Time.timeScale = 4f; _before = new HashSet<GameObject>(Roots()); }

        // The demo spawns root objects (bus with a collider, street, camera, canvases): remove all of them so later physics tests start clean.
        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = _scale;
            foreach (var go in Roots()) if (go != null && !_before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        static IEnumerable<GameObject> Roots()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) { var sc = SceneManager.GetSceneAt(i); if (sc.isLoaded) foreach (var go in sc.GetRootGameObjects()) yield return go; }
        }

        static IEnumerator Sim(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        [UnityTest] public IEnumerator Demo_Scene_Loads_Player_Drives_Leaves_The_Wheel_And_A_Picture_Is_Saved()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive));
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
            input.Steer = 1f; yield return Sim(2f); Assert.Greater(bus.LateralOffsetM, 0.5f, "steering moves right in the lane");
            input.Steer = 0f;
            Assert.IsTrue(game.Hud.gameObject.activeSelf, "HUD visible at the wheel");

            yield return null;
            Save(game);

            game.ToggleSeat(); input.Throttle = 1f; yield return Sim(10f);
            Assert.IsTrue(game.Cockpit.Operator.IsNone);
            Assert.AreEqual(game.SpeedLimitMps * 0.6f, game.Bus.Controller.Bus.SpeedKph / 3.6f, 0.3f, "nobody at the wheel: Clunky Auto");
            Assert.IsFalse(game.Hud.gameObject.activeSelf, "HUD hidden when not driving");
        }

        // Overlay canvases never reach a camera's target texture, so they are switched to the camera for this one shot.
        static void Save(DemoGame game)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Debug.Log("Demo screenshot skipped: no graphics device"); return; }
            var canvases = new[] { game.Hud.Canvas, game.HelpCanvas };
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
            Debug.Log("Demo screenshot written: " + path);
        }
    }
}
