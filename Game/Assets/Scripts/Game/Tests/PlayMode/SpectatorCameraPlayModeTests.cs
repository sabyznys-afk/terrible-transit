using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The developer's fly camera (F11) on the demo scene: what it takes over, and that it gives all of it back.</summary>
    public class SpectatorCameraPlayModeTests
    {
        Scene _previous, _isolated;
        SpectatorCamera _spectator;
        float _scale;

        [SetUp]
        public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f;
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("SpectatorTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // it outlives the scene: left flying, it would keep the keys from every later test
            if (_spectator != null && _spectator.Flying) _spectator.Toggle();
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        static Canvas[] Screens() => Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();

        [UnityTest]
        public IEnumerator Fly_Camera_Takes_The_Camera_And_The_Keys_And_Gives_Them_Back()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            _spectator = Object.FindFirstObjectByType<SpectatorCamera>();
            Assert.IsNotNull(_spectator, "installed by itself");
            var camera = game.Camera;
            float fov = camera.fieldOfView, near = camera.nearClipPlane, far = camera.farClipPlane;
            Assert.IsNotEmpty(Screens());
            Assert.IsTrue(Screens().All(c => c.targetDisplay == 0), "the game's screens are on the first display");

            _spectator.Toggle();
            yield return null;
            Assert.IsTrue(_spectator.Flying);
            Assert.IsTrue(game.HandsOff, "no mouse look for the player's figure");
            GameKeys.Press(KeyCode.N);
            yield return null;
            Assert.IsFalse(GameKeys.Down(KeyCode.N), "the game reads no key");
            Assert.IsTrue(Screens().All(c => c.targetDisplay != 0), "the game's screens are hidden");

            // free: put far from the bus it stays there, and the city is built around it
            var there = new Vector3(0f, 40f, 1700f);
            Assert.AreNotEqual(0, game.City.TileLevelAt(there), "nothing near up there yet");
            _spectator.LookFrom(there, 0f, 30f);
            float end = Time.realtimeSinceStartup + 20f;
            while (game.City.TileLevelAt(there) != 0) { Assert.Less(Time.realtimeSinceStartup, end, "the city follows the fly camera"); yield return null; }
            Assert.Less(Vector3.Distance(there, camera.transform.position), 0.01f, "nothing else places the camera");
            _spectator.Freeze(true);
            Assert.AreEqual(0f, Time.timeScale);

            _spectator.Toggle();
            Assert.IsFalse(_spectator.Flying);
            Assert.IsFalse(GameKeys.Captured);
            Assert.IsFalse(game.HandsOff);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(fov, camera.fieldOfView);
            Assert.AreEqual(near, camera.nearClipPlane);
            Assert.AreEqual(far, camera.farClipPlane);
            Assert.IsTrue(Screens().All(c => c.targetDisplay == 0), "the game's screens are back");
            yield return null; yield return null;
            Assert.Less(Vector3.Distance(game.BusVisual.position, camera.transform.position), 40f, "back with the bus");

            // the depot hides the city and places the camera itself: flying shows the city, leaving puts the depot back
            game.Depot.Enabled = true;
            game.Depot.EnterSolo();
            yield return null; yield return null;
            Assert.IsTrue(game.InDepot);
            Assert.IsFalse(game.City.gameObject.activeSelf, "the depot hides the city");
            float indoor = camera.farClipPlane;

            _spectator.Toggle();
            yield return null; yield return null;
            Assert.IsTrue(game.City.gameObject.activeSelf, "the city shows while flying");
            Assert.AreEqual(DemoGame.FarPlaneM, camera.farClipPlane);

            _spectator.Toggle();
            Assert.IsFalse(game.City.gameObject.activeSelf);
            Assert.IsTrue(game.Depot.Hall.Inside);
            Assert.IsFalse(game.Depot.FreeCamera);
            Assert.AreEqual(indoor, camera.farClipPlane);
        }
    }
}
