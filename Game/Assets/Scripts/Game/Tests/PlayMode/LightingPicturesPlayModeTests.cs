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
    /// Pictures for judging the light, not a check: the same street and the same seat under each weather look, the candidate
    /// changes to the dull one, and the ambient occlusion settings. Run by name; writes to Reports/lighting at the repository root.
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
            _game.Depot.Enabled = false; _game.FreeRoam = true; _game.LevelsOn = true;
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
                ["shadows"] = p => { p.SunIntensity = 0.75f; p.ShadowStrength = 0.6f; p.AmbientSky = Hex(0xAEB8C6); p.AmbientEquator = Hex(0x90959C); p.AmbientGround = Hex(0x66625C); p.Contrast = 8f; p.Saturation = 4f; p.Temperature = -4f; },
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
            var camera = _game.Camera;
            Shot(camera, name + "_seat");
            var at = camera.transform.position; var turn = camera.transform.rotation; float fov = camera.fieldOfView;
            var bus = _game.BusVisual.transform;
            camera.fieldOfView = 45f;
            camera.transform.position = bus.TransformPoint(new Vector3(9f, 3.4f, 13f));
            camera.transform.LookAt(bus.TransformPoint(new Vector3(0f, 1.4f, 0f)));
            Shot(camera, name + "_street");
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
