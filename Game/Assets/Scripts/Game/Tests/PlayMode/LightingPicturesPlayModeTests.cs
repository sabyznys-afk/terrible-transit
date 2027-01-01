using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using TerribleTransit.WN;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// Pictures for judging the light, not a check: the same street and the same seat under each weather look, other values
    /// for the dull one, and the ambient occlusion settings. Run by name; writes to Reports/lighting at the repository root.
    /// </summary>
    [Explicit, Category("Pictures")]
    public class LightingPicturesPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        Scene _previous; DemoGame _game;

        [UnitySetUp] public IEnumerator SetUp()
        {
            _previous = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            // the test runner's own scene may bring a sun with it, which would light the street a second time
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional && light.gameObject.scene != _game.gameObject.scene && light != _game.Weather.Sun)
                { Debug.Log("pictures: a second sun is switched off: " + light.name + " in " + light.gameObject.scene.name); light.enabled = false; }
            _game.Depot.Enabled = false; _game.FreeRoam = true; _game.LevelsOn = true; _game.AllLevelsOpen = true;
            Assert.IsTrue(_game.SelectLevel(15));
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(1.5f);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            SceneManager.SetActiveScene(_previous);
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
        }

        [UnityTest, Timeout(600000)] public IEnumerator Each_Look_From_The_Seat_And_The_Street()
        {
            Assert.IsNotNull(_game.Weather);
            foreach (var name in new[] { "sunny", "overcast", "rain", "golden_hour", "night" })
            {
                _game.Weather.Apply(name);
                yield return new WaitForSeconds(0.5f);
                Both(name);
            }
        }

        [UnityTest, Timeout(600000)] public IEnumerator Candidates_For_The_Overcast_Look()
        {
            int index = System.Array.FindIndex(_game.Weather.Presets, p => p.Name == "overcast");
            var candidates = new Dictionary<string, System.Action<WeatherPreset>>
            {
                ["now"] = p => { },
                ["flatter"] = p => { p.SunIntensity = 0.5f; p.ShadowStrength = 0.42f; p.AmbientSky = Hex(0xC2CCD8); p.AmbientEquator = Hex(0xA0A5AB); p.AmbientGround = Hex(0x77726C); p.Contrast = 4f; p.Saturation = -2f; p.Temperature = -8f; },     // the look until 2026-12-31
                ["bright"] = p => { p.SunIntensity = 0.9f; p.SunAngle = new Vector2(42f, 30f); p.ShadowStrength = 0.65f; p.SunColour = Hex(0xF2EDE4); p.Contrast = 8f; p.Saturation = 6f; p.Temperature = 0f; p.Clouds = 0.82f; },
            };
            foreach (var candidate in candidates)
            {
                var look = WeatherPreset.Defaults()[index]; candidate.Value(look);
                _game.Weather.Presets[index] = look; _game.Weather.Apply(index);
                yield return new WaitForSeconds(0.5f);
                Both("overcast_" + candidate.Key);
            }
        }

        [UnityTest, Timeout(600000)] public IEnumerator Every_Bus_From_Outside_And_Down_The_Aisle()
        {
            for (int bus = 0; bus < DepotCatalog.Buses.Count; bus++)
            {
                _game.Select(bus, 0);
                _game.Weather.Apply("sunny");
                yield return new WaitForSeconds(1.5f);
                var id = "bus_" + DepotCatalog.Buses[bus].Id;
                var b = _game.BusVisual.transform; var shape = _game.BusShape;
                float half = shape.halfLength, eye = shape.floorY + 1.65f;
                From(b, id + "_front", new Vector3(half + 2f, 2.6f, half + 6f), new Vector3(0f, 1.5f, 0f), 45f);
                From(b, id + "_rear", new Vector3(-half - 2f, 3.2f, -half - 6f), new Vector3(0f, 1.5f, 0f), 45f);
                From(b, id + "_side", new Vector3(half * 2f + 3f, 1.7f, 0f), new Vector3(0f, 1.5f, 0f), 45f);
                From(b, id + "_aisle_back", new Vector3(0f, eye, half - 2.2f), new Vector3(0f, shape.floorY + 1f, -half), 70f);
                From(b, id + "_aisle_front", new Vector3(0f, eye, -half + 1f), new Vector3(0f, shape.floorY + 1f, half), 70f);
            }
        }

        [UnityTest, Timeout(600000)] public IEnumerator The_Street_Along_The_Line()
        {
            var bus = _game.BusVisual.transform;
            foreach (var name in new[] { "sunny", "night" })
            {
                _game.Weather.Apply(name);
                yield return new WaitForSeconds(0.5f);
                From(bus, "street_" + name + "_pavement", new Vector3(7.5f, 1.7f, -4f), new Vector3(3f, 2.2f, 30f), 65f);
                From(bus, "street_" + name + "_across", new Vector3(-9f, 1.7f, 0f), new Vector3(12f, 3f, 8f), 65f);
                From(bus, "street_" + name + "_above", new Vector3(4f, 22f, -30f), new Vector3(0f, 0f, 30f), 55f);
            }
        }

#if UNITY_EDITOR
        /// <summary>The renderer asset is changed in memory only and put back.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator Ambient_Occlusion_Settings()
        {
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/UniversalRenderer.asset");
            var features = (IEnumerable)data.GetType().GetProperty("rendererFeatures").GetValue(data);
            var ssao = features.Cast<ScriptableObject>().First(f => f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            string before = UnityEditor.EditorJsonUtility.ToJson(ssao);
            try
            {
                Both("ssao_now");
                foreach (var (name, field, value) in new[] { ("noise", "m_Settings.AOMethod", 1), ("blur_high", "m_Settings.BlurQuality", 0), ("samples_high", "m_Settings.Samples", 0) })
                {
                    UnityEditor.EditorJsonUtility.FromJsonOverwrite(before, ssao);
                    var so = new UnityEditor.SerializedObject(ssao);
                    var property = so.FindProperty(field); Assert.IsNotNull(property, field);
                    property.intValue = value; so.ApplyModifiedPropertiesWithoutUndo();
                    ssao.GetType().GetMethod("Create").Invoke(ssao, null);
                    yield return new WaitForSeconds(0.3f);
                    Both("ssao_" + name);
                }
            }
            finally
            {
                UnityEditor.EditorJsonUtility.FromJsonOverwrite(before, ssao);
                ssao.GetType().GetMethod("Create").Invoke(ssao, null);
                UnityEditor.EditorUtility.ClearDirty(ssao);
            }
        }
#endif

        static Color Hex(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        // the player's own view as it stands, then the bus from the pavement side; the camera is put back the same frame
        void Both(string name)
        {
            Shot(_game.Camera, name + "_seat");
            From(_game.BusVisual.transform, name + "_street", new Vector3(9f, 3.4f, 13f), new Vector3(0f, 1.4f, 0f), 45f);
        }

        // one picture from a place beside or inside the bus, both points measured in the bus's own space; the camera is put back
        void From(Transform bus, string name, Vector3 eye, Vector3 target, float view)
        {
            var camera = _game.Camera;
            var at = camera.transform.position; var turn = camera.transform.rotation; float fov = camera.fieldOfView;
            camera.fieldOfView = view;
            camera.transform.position = bus.TransformPoint(eye);
            camera.transform.LookAt(bus.TransformPoint(target));
            Shot(camera, name);
            camera.transform.SetPositionAndRotation(at, turn); camera.fieldOfView = fov;
        }

        static void Shot(Camera camera, string name)
        {
            var target = camera.targetTexture;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; camera.targetTexture = rt; camera.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = old; camera.targetTexture = target;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports", "lighting"));
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
