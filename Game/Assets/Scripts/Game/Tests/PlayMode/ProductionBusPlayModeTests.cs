using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>The 14.5 m bus model, both revisions, checked against the approved layout: its colliders, its visible geometry,
    /// anchors and budgets, and that the game drives with it.</summary>
    [TestFixture("TT_CityBus14", "bus14")]
    [TestFixture("TT_CityBus14R2", "bus14r2")]
    public class ProductionBusPlayModeTests
    {
        Scene _scene; GameObject _bus, _prefab; BusLayout _layout; BusGeometry _geometry;
        readonly string _asset, _pictures;

        public ProductionBusPlayModeTests(string asset, string pictures) { _asset = asset; _pictures = pictures; }

        [UnitySetUp] public IEnumerator SetUp()
        {
            _scene = SceneManager.CreateScene("Bus14Check", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/Prefabs/{_asset}.prefab");
            Assert.IsNotNull(_prefab, "build the bus prefabs from the Terrible Transit menu: " + _asset);
            _bus = Object.Instantiate(_prefab); SceneManager.MoveGameObjectToScene(_bus, _scene);
            _layout = BusLayout.Parse(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Layout/city_bus_layout.json").text);
            _geometry = new BusGeometry(_bus.transform, _layout, _scene.GetPhysicsScene());
            yield return null; Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        Transform Part(string name) => _bus.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        Dictionary<string, CapsuleCollider> Crew()
        {
            var crew = new Dictionary<string, CapsuleCollider>();
            foreach (var s in _layout.stations)
            {
                var c = new GameObject("Crew_" + s.id).AddComponent<CapsuleCollider>(); c.transform.SetParent(_bus.transform, false);
                c.transform.localPosition = new Vector3(s.x, s.y + s.height / 2f, s.z); c.radius = _layout.crewRadius; c.height = s.height; crew[s.id] = c;
            }
            Physics.SyncTransforms();
            return crew;
        }

        [Test] public void Crew_Walk_The_Model_Colliders_And_Every_Seat_Is_Reachable()
        {
            var crew = Crew();
            foreach (var s in _layout.stations)
            {
                CollectionAssert.IsEmpty(_geometry.Touching(s.x, s.z, s.y, _layout.crewRadius, s.height, crew[s.id]), s.id + " overlaps");
                Assert.IsTrue(_geometry.Walk(_geometry.Entry(_layout.doors[0]), new Vector2(s.x, s.z), _layout.floorY, _layout.crewRadius, 1.80f, crew[s.id]), s.id + " unreachable");
            }
            foreach (var door in _layout.doors)
                foreach (var seat in _layout.seats)
                    Assert.IsTrue(_geometry.Walk(_geometry.Entry(door), new Vector2(_geometry.AisleX(seat), seat.z), _layout.floorY, _layout.passengerRadius, 1.75f), $"seat {seat.x},{seat.z}");
        }

        [Test] public void Nothing_Visible_Pokes_Into_A_Standing_Crew_Member()
        {
            foreach (var c in _bus.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var f in _bus.GetComponentsInChildren<MeshFilter>(true))
                if (f.GetComponent<Renderer>() != null && !f.name.EndsWith("_LOD1") && !f.name.EndsWith("_LOD2"))
                    f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            Physics.SyncTransforms();
            var found = new List<string>();
            foreach (var s in _layout.stations)
            {
                // a 5 cm slimmer body, ignoring the control being operated and, for the driver, the seat and wheel
                var hits = _geometry.Touching(s.x, s.z, s.y, _layout.crewRadius - 0.025f, s.height)
                    .Where(n => n != "control_" + s.id && !(s.id == "Driver" && (n == "driver_seat" || n == "control_Driver" || n == "steering_column")));
                foreach (var n in hits.Distinct()) found.Add(s.id + ": " + n);
            }
            CollectionAssert.IsEmpty(found, string.Join("; ", found));
        }

        [Test] public void Anchors_Match_The_Layout_And_Moving_Parts_Have_Hinge_Pivots()
        {
            var anchors = Part("Anchors").Cast<Transform>().ToArray();
            Assert.AreEqual(24, anchors.Count(a => a.name.StartsWith("Seat_")));
            Assert.AreEqual(8, anchors.Count(a => a.name.StartsWith("Station_")));
            Assert.AreEqual(8, anchors.Count(a => a.name.StartsWith("Control_")));
            foreach (var s in _layout.stations)
                Assert.Less(Vector3.Distance(Part("Control_" + s.id).position, s.Control), 0.01f, s.id);
            foreach (var door in _layout.doors)
                foreach (var leaf in new[] { "a", "b" })
                {
                    var t = Part($"door_{door.id}_leaf_{leaf}"); var b = t.GetComponent<Renderer>().bounds;
                    Assert.AreEqual(door.width / 4f, Mathf.Abs(b.center.z - t.position.z), 0.08f, t.name + " hinge on its outer edge");
                    Assert.Greater(t.position.x, 1.1f, t.name + " on the kerb side");
                }
            foreach (var axle in new[] { "f", "m", "r" })
                foreach (var side in new[] { "l", "r" })
                {
                    var w = Part($"wheel_{axle}{side}_tyre");
                    Assert.Less(Vector3.Distance(w.GetComponent<Renderer>().bounds.center, w.position), 0.02f, w.name + " turns about its axle");
                }
            Assert.IsNotNull(Part("roof_hatch_lid")); Assert.IsNotNull(Part("ramp_middle"));
        }

        [Test] public void The_Model_Stays_Inside_The_City_Bus_Budgets()
        {
            var lods = _bus.GetComponent<LODGroup>().GetLODs();
            var limits = new[] { 60000, 30000, 12000 };
            for (int i = 0; i < 3; i++)
            {
                long tris = 0;
                foreach (var r in lods[i].renderers) { var m = r.GetComponent<MeshFilter>().sharedMesh; for (int s = 0; s < m.subMeshCount; s++) tris += m.GetIndexCount(s) / 3; }
                Assert.LessOrEqual(tris, limits[i], "LOD" + i + " triangles");
                Debug.Log($"city bus LOD{i}: {tris} triangles");
            }
            var materials = _bus.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToArray();
            Assert.LessOrEqual(materials.Length, 12, "material slots");
        }

        [UnityTest] public IEnumerator Pictures_Of_The_Model_Are_Saved()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(45f, -40f, 0f);
            var ambient = RenderSettings.ambientLight; var mode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.70f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.76f, 0.90f);
            yield return null;
            cam.fieldOfView = 38f; cam.transform.position = new Vector3(13f, 5.5f, 15f); cam.transform.LookAt(new Vector3(0f, 1.6f, 0f));
            Shot(cam, "exterior");
            cam.fieldOfView = 75f; cam.transform.position = new Vector3(0.05f, 2.3f, 5.1f); cam.transform.LookAt(new Vector3(0f, 1.0f, -2f));
            Shot(cam, "interior");
            // the review views, the same camera places as the Blender renders (render.py)
            View(cam, "front34", new Vector3(10.2f, 3.7f, 15.2f), new Vector3(0f, 1.55f, 1.2f), 33f);
            View(cam, "rear34", new Vector3(9.6f, 4.6f, -15.4f), new Vector3(0f, 1.55f, -1.2f), 33f);
            View(cam, "side", new Vector3(18f, 2f, 0f), new Vector3(0f, 1.7f, 0f), 27f);
            View(cam, "driver", new Vector3(-0.68f, 1.62f, 5.93f), new Vector3(-0.45f, 0.95f, 7.2f), 75f);
            View(cam, "doors_closed", new Vector3(4.6f, 1.8f, 8.4f), new Vector3(1.2f, 1.4f, 6f), 38f);
            // the R2 bus's clip fits both: the leaves carry the same names
            var open = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Art/WN/CityBus14R2/Animation/Doors_Open.anim");
            var leaf = Part("door_front_leaf_a"); var shut = leaf.localRotation;
            open.SampleAnimation(_bus, open.length);
            Assert.AreEqual(90f, Quaternion.Angle(shut, leaf.localRotation), 1f, "the clip swings the leaf");
            View(cam, "doors_open", new Vector3(4.6f, 1.8f, 8.4f), new Vector3(1.2f, 1.4f, 6f), 38f);
            var hidden = _bus.GetComponentsInChildren<Renderer>(true).Where(r => !r.name.StartsWith("roof_access_ladder") && (r.name.StartsWith("body_upper") || r.name.StartsWith("body_window_band") || r.name.StartsWith("interior_lining") || r.name.StartsWith("roof_") || r.name.StartsWith("ceiling_") || r.name.StartsWith("glass_") || r.name.StartsWith("destination_sign_front") || r.name.StartsWith("route_number_rear") || r.name.StartsWith("mirror_"))).ToArray();
            foreach (var r in hidden) r.enabled = false;
            cam.fieldOfView = 50f; cam.transform.position = new Vector3(9f, 10f, 6f); cam.transform.LookAt(new Vector3(0f, 0.6f, -0.5f));
            Shot(cam, "cutaway");
            RenderSettings.ambientMode = mode; RenderSettings.ambientLight = ambient; SceneManager.SetActiveScene(active);
        }

        sealed class Throttle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? 1f : 0f;
        }

        [UnityTest] public IEnumerator The_Game_Drives_With_This_Bus()
        {
            _bus.SetActive(false);
            var previous = SceneManager.GetActiveScene();
            var isolated = SceneManager.CreateScene("Bus14Game", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(isolated);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.BusPrefab = _prefab;
            game.Menu.Flow.ShowFromSession(TerribleTransit.UI.Screen.InShift);
            game.SpawnBus(new Throttle());
            yield return new WaitForSeconds(5f);

            Assert.IsTrue(game.BusVisual.GetComponentsInChildren<MeshFilter>(true).Any(f => UnityEditor.AssetDatabase.GetAssetPath(f.sharedMesh).EndsWith($"/{_asset}.fbx")), "the game draws " + _asset);
            Assert.Greater(game.BusDistance, 5f, "the bus drives");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Shot(game.Camera, "in_game");
                // the bus as it is seen from the street, under the city's own sky
                var outside = new GameObject("Outside").AddComponent<Camera>(); outside.CopyFrom(game.Camera);
                var bus = game.BusVisual; outside.fieldOfView = 40f;
                outside.transform.position = bus.TransformPoint(9f, 2.2f, 12f); outside.transform.LookAt(bus.TransformPoint(0f, 1.4f, 1f));
                Shot(outside, "in_game_outside");
                Object.Destroy(outside.gameObject);
            }

            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity"));
            yield return SceneManager.UnloadSceneAsync(isolated);
        }

        void View(Camera cam, string name, Vector3 from, Vector3 at, float fov)
        {
            cam.fieldOfView = fov; cam.transform.position = from; cam.transform.LookAt(at); Shot(cam, name);
        }

        void Shot(Camera cam, string name)
        {
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", _pictures));
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, $"{_pictures}_{name}.png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
#endif
}
