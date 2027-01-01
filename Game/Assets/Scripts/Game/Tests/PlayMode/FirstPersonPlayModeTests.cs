using System.Linq;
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
    /// <summary>First person is the default view of every station: eye heights, own body hidden, the bus stays a roofed interior, third person stays selectable.</summary>
    public class FirstPersonPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated; DemoGame _game;

        [SetUp] public void SetUp()
        {
            PlayerPrefs.DeleteKey("tt.camera.mode");
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("FirstPersonTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            PlayerPrefs.DeleteKey("tt.camera.mode");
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
            _game.SpawnBus(new Idle());
            yield return Sim(0.3f);
            // after a slow loading frame the simulated time above is over at once: the rigs still need their own LateUpdate
            yield return null; yield return null;
        }

        static IEnumerator Sim(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        float EyeError(StationId? station)
        {
            var body = _game.Figures.Of(_game.Me);
            return Vector3.Distance(_game.Camera.transform.position, body.Root.position + _game.BusVisual.up * _game.CrewWorld.Layout.EyeOf(station?.ToString()));
        }

        [Test] public void The_Camera_Mode_Setting_Defaults_To_First_Person_And_Round_Trips()
        {
            var s = new GameSettings();
            Assert.AreEqual(GameSettings.CameraFirst, s.CameraMode); Assert.IsFalse(s.ThirdPerson);
            s.CameraMode = GameSettings.CameraThird; s.Save();
            Assert.IsTrue(GameSettings.Load().ThirdPerson, "third person is remembered");
            PlayerPrefs.DeleteKey("tt.camera.mode");
            Assert.IsFalse(GameSettings.Load().ThirdPerson, "first is the default");
        }

        [UnityTest] public IEnumerator A_Normal_Start_Is_First_Person_With_A_Close_Near_Plane_And_A_Wide_View()
        {
            yield return Load();
            Assert.IsTrue(_game.FirstPerson, "first person by default");
            Assert.AreEqual(0.08f, _game.Camera.nearClipPlane, 1e-4f);
            Assert.AreEqual(75f, _game.Camera.fieldOfView, 1e-3f);
        }

        [UnityTest] public IEnumerator The_Eye_Sits_At_The_Height_The_Layout_Gives_For_Each_Station()
        {
            yield return Load();
            var layout = _game.CrewWorld.Layout;
            Assert.AreEqual(1.22f, _game.EyeHeight(StationId.Driver), 1e-3f, "seated driver");
            Assert.AreEqual(layout.crewEye, _game.EyeHeight(StationId.Conductor), 1e-3f, "standing at the counter");
            Assert.AreEqual(layout.crewEye, _game.EyeHeight(null), 1e-3f, "walking");
            Assert.Less(_game.EyeHeight(StationId.Driver), _game.EyeHeight(null), "the driver sits lower than a walker");
            Assert.AreEqual(StationId.Driver, _game.Station);
            Assert.Less(EyeError(StationId.Driver), 0.05f, "camera at the driver's eyes");

            _game.TakeStation(StationId.Conductor); yield return Sim(0.3f); yield return null;
            Assert.Less(EyeError(StationId.Conductor), 0.05f, "camera at the conductor's eyes");

            _game.TakeStation(null); yield return Sim(0.3f); yield return null;
            Assert.Less(EyeError(null), 0.05f, "camera at walking head height");
            Assert.That(layout.crewEye, Is.InRange(1.55f, 1.75f), "head height of a walker");
        }

        [UnityTest] public IEnumerator Your_Own_Body_Shows_Without_Its_Head_In_First_Person_And_Whole_In_Third()
        {
            yield return Load();
            var body = _game.Figures.Of(_game.Me);
            Assert.IsTrue(body.Figure.gameObject.activeSelf, "own body visible");
            Assert.IsNotNull(body.Rig.Head, "a humanoid rig");
            Assert.AreEqual(0f, body.Rig.Head.localScale.magnitude, 1e-4f, "no own head in the eyes");
            Assert.IsFalse(body.Tag.gameObject.activeSelf, "own number tag hidden");
            // the driver's hands hold the wheel
            Assert.IsTrue(body.Rig.LeftGrip.HasValue && body.Rig.RightGrip.HasValue, "the driver has grips");
            // a culled animator can write its clip pose after the hands were put on the rim (they then hang in the lap)
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, body.Figure.GetComponent<Animator>().cullingMode, "a gripping figure is animated every frame");
            Assert.Less(Vector3.Distance(body.Rig.LeftHand.position, body.Rig.LeftGrip.Value), 0.1f, "left hand at the rim");
            Assert.Less(Vector3.Distance(body.Rig.RightHand.position, body.Rig.RightGrip.Value), 0.1f, "right hand at the rim");
            // and the upper body is cut out of the own mesh, the arms and legs stay
            var skins = body.Figure.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(skins.Any(r => r.sharedMesh.name.EndsWith("_own")), "own-eyes meshes");
            Assert.IsTrue(skins.Where(r => r.sharedMesh.name.EndsWith("_own")).Any(r => r.sharedMesh.triangles.Length > 0), "something is left to see");
            _game.SetFirstPerson(false); yield return null; yield return null;
            Assert.AreEqual(1f, body.Rig.Head.localScale.y, 1e-4f, "the head is back from the chase camera");
            Assert.IsFalse(body.Figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMesh.name.EndsWith("_own")), "the whole body is back");
            Assert.IsTrue(body.Tag.gameObject.activeSelf);
        }

        // the owner's rule: the roof is on every time and nothing takes it off
        [UnityTest] public IEnumerator The_Roof_And_Ceiling_Are_Always_On()
        {
            yield return Load();
            foreach (bool firstPerson in new[] { true, false, true })
            {
                _game.SetFirstPerson(firstPerson); yield return null; yield return null;
                int seen = 0;
                foreach (var r in _game.BusVisual.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r.name.StartsWith("roof_") && !r.name.StartsWith("roof_access_ladder") && !r.name.StartsWith("roof_bag_")) && !r.name.StartsWith("ceiling_") && !r.name.StartsWith("interior_lining")) continue;
                    seen++; Assert.IsTrue(r.enabled, r.name + " is drawn, first person " + firstPerson);
                }
                if (seen == 0) Assert.Inconclusive("the bus art in this scene has no roof parts");
            }
        }

        [UnityTest] public IEnumerator Third_Person_Stays_Selectable_Through_The_Setting_And_The_V_Switch()
        {
            yield return Load();
            _game.Settings.CameraMode = GameSettings.CameraThird; _game.ApplyCameraSetting(); yield return null; yield return null;
            Assert.IsFalse(_game.FirstPerson);
            Assert.AreEqual(0.3f, _game.Camera.nearClipPlane, 1e-4f); Assert.AreEqual(60f, _game.Camera.fieldOfView, 1e-3f);
            Assert.Greater(Vector3.Distance(_game.Camera.transform.position, _game.BusVisual.position), 8f, "behind and above the bus");
            _game.SetFirstPerson(true); yield return null; yield return null;
            Assert.IsTrue(_game.FirstPerson);
            Assert.Less(Vector3.Distance(_game.Camera.transform.position, _game.BusVisual.position), 8f, "inside the bus again");
        }

        // with the roof always on, the chase camera cannot see in: away from the wheel it follows from inside
        [UnityTest] public IEnumerator Third_Person_Away_From_The_Wheel_Watches_From_Inside_The_Bus()
        {
            yield return Load();
            _game.SetFirstPerson(false);
            _game.TakeStation(StationId.Conductor); yield return Sim(0.3f); yield return null;
            var layout = _game.CrewWorld.Layout;
            var eye = _game.BusVisual.InverseTransformPoint(_game.Camera.transform.position);
            Assert.Less(Mathf.Abs(eye.x), layout.halfWidth, "between the walls");
            Assert.Less(Mathf.Abs(eye.z), layout.halfLength, "between the ends");
            Assert.That(eye.y, Is.InRange(layout.floorY + 1f, layout.roofY - 0.25f), "under the ceiling");
            var seen = _game.Camera.WorldToViewportPoint(_game.Figures.Of(_game.Me).Root.position + _game.BusVisual.up * 0.9f);
            Assert.IsTrue(seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f, "your own figure is in view " + seen);
            _game.TakeStation(StationId.Driver); yield return Sim(0.3f); yield return null;
            Assert.Greater(Vector3.Distance(_game.Camera.transform.position, _game.BusVisual.position), 8f, "the driver is followed from outside");
        }

        [UnityTest] public IEnumerator The_Driver_Sees_Two_Hands_On_The_Wheel_And_Nobody_Else_Does()
        {
            yield return Load();
            var hands = _game.BusVisual.Find("FirstPersonHands");
            Assert.IsNotNull(hands, "hands exist");
            Assert.IsTrue(hands.gameObject.activeSelf, "driver in first person");
            Assert.IsNotNull(hands.Find("fp_hand_left")); Assert.IsNotNull(hands.Find("fp_hand_right"));
            Assert.IsNull(hands.Find("placeholder_steering_wheel"), "the model's own wheel is found, so no stand-in disc is drawn over it");
            _game.TakeStation(StationId.Conductor); yield return Sim(0.3f); yield return null;
            Assert.IsFalse(hands.gameObject.activeSelf, "not at the wheel");
            _game.TakeStation(StationId.Driver); yield return Sim(0.3f); yield return null;
            _game.SetFirstPerson(false); yield return null; yield return null;
            Assert.IsFalse(hands.gameObject.activeSelf, "not in third person");
        }
    }
}
