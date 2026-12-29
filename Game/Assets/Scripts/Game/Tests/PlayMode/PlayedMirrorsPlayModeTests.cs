using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The driver's two mirrors and the look over the shoulder (DR-0026), on the demo scene.</summary>
    public class PlayedMirrorsPlayModeTests
    {
        Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("PlayedMirrorsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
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
            _game.SetFirstPerson(true);
            yield return null; yield return null;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        int Drawing() { int n = 0; for (int i = 0; i < 2; i++) if (_game.Mirrors.CameraOf(i).enabled) n++; return n; }

        [UnityTest] public IEnumerator The_Seated_Driver_Has_Two_Mirrors_Drawn_One_A_Frame()
        {
            yield return Load();
            Assert.AreEqual(StationId.Driver, _game.Station, "set-up: at the wheel");
            Assert.IsTrue(_game.Mirrors.Showing);
            var layout = _game.CrewWorld.Layout;
            bool left = false, right = false;
            for (int f = 0; f < 4; f++)
            {
                yield return null;
                Assert.AreEqual(1, Drawing(), "one mirror a frame");
                left |= _game.Mirrors.CameraOf(0).enabled; right |= _game.Mirrors.CameraOf(1).enabled;
            }
            Assert.IsTrue(left && right, "they take turns");
            for (int i = 0; i < 2; i++)
            {
                var camera = _game.Mirrors.CameraOf(i);
                Assert.IsNotNull(camera.targetTexture, "it draws into the glass, not onto the screen");
                Assert.AreEqual(DriverMirrors.FarM, camera.farClipPlane, 0.01f);
                var at = _game.BusVisual.InverseTransformPoint(camera.transform.position);
                Assert.Greater(Mathf.Abs(at.x), layout.halfWidth, "outside the body");
                Assert.Greater(at.z, layout.halfLength - 0.5f, "at the front corner");
                Assert.Less(Vector3.Dot(camera.transform.forward, _game.BusVisual.forward), -0.9f, "it looks back");
                // the driver can see the glass: within a turn of the head that the look allows
                var eye = _game.BusVisual.InverseTransformPoint(_game.Camera.transform.position);
                var to = at - eye;
                Assert.Less(Mathf.Abs(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), 75f);
            }
        }

        [UnityTest] public IEnumerator Nothing_Is_Drawn_Away_From_The_Wheel_Or_In_The_Outside_View()
        {
            yield return Load();
            _game.SetFirstPerson(false);
            yield return Frames(3);
            Assert.IsFalse(_game.Mirrors.Showing, "third person"); Assert.AreEqual(0, Drawing());
            _game.SetFirstPerson(true);
            yield return Frames(3);
            Assert.IsTrue(_game.Mirrors.Showing);
            _game.ToggleSeat();
            float end = Time.realtimeSinceStartup + 5f;
            while (_game.Station.HasValue) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: left the wheel"); yield return null; }
            yield return Frames(3);
            Assert.IsFalse(_game.Mirrors.Showing, "on foot"); Assert.AreEqual(0, Drawing());
        }

        [UnityTest] public IEnumerator Holding_Look_Back_Shows_The_Cabin_Behind_And_Letting_Go_Returns()
        {
            yield return Load();
            var forward = _game.BusVisual.forward;
            Assert.Greater(Vector3.Dot(_game.Camera.transform.forward, forward), 0.9f, "set-up: looking ahead");
            var seat = _game.BusVisual.InverseTransformPoint(_game.Camera.transform.position);

            bool held = true; _game.LookBackControl = () => held;
            yield return Frames(3);
            Assert.IsTrue(_game.LookingBack);
            Assert.Less(Vector3.Dot(_game.Camera.transform.forward, _game.BusVisual.forward), -0.9f, "looking back");
            var lean = _game.BusVisual.InverseTransformPoint(_game.Camera.transform.position);
            Assert.Less(Mathf.Abs(lean.x), Mathf.Abs(seat.x) - 0.2f, "leaning into the aisle");

            held = false;
            yield return Frames(3);
            Assert.IsFalse(_game.LookingBack);
            Assert.Greater(Vector3.Dot(_game.Camera.transform.forward, _game.BusVisual.forward), 0.9f, "eyes on the road again");
        }
    }
}
