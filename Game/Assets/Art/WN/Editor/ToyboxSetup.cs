using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// Project rendering settings for Toybox Transit and the assets a weather setup needs. The settings are written by
    /// script so the change is reviewable: run with -executeMethod TerribleTransit.WN.Editor.ToyboxSetup.ConfigurePipeline.
    /// </summary>
    public static class ToyboxSetup
    {
        public const string Folder = "Assets/Art/WN/Weather";
        const string PipelineAsset = "Assets/Settings/UniversalRP.asset";
        const string RendererAsset = "Assets/Settings/UniversalRenderer.asset";

        [MenuItem("Terrible Transit/Toybox/Configure rendering")]
        public static void ConfigurePipeline()
        {
            var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<Object>(PipelineAsset));
            void Int(string name, int value) => (pipeline.FindProperty(name) ?? throw new InvalidOperationException("no URP setting " + name)).intValue = value;
            void Float(string name, float value) => (pipeline.FindProperty(name) ?? throw new InvalidOperationException("no URP setting " + name)).floatValue = value;
            Int("m_MSAA", 4);
            Int("m_SupportsHDR", 1);
            Int("m_MainLightShadowmapResolution", 2048);
            Float("m_ShadowDistance", 70f);
            Int("m_ShadowCascadeCount", 3);
            pipeline.FindProperty("m_Cascade3Split").vector2Value = new Vector2(0.12f, 0.38f);
            Float("m_ShadowDepthBias", 0.8f);
            Float("m_ShadowNormalBias", 0.7f);
            Int("m_SoftShadowsSupported", 1);
            Int("m_SoftShadowQuality", (int)SoftShadowQuality.Medium);
            Int("m_ReflectionProbeBlending", 1);
            Int("m_ReflectionProbeBoxProjection", 1);
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            AddAmbientOcclusion();
            QualitySettings.realtimeReflectionProbes = true;
            AssetDatabase.SaveAssets();
            Debug.Log("Toybox rendering settings written");
        }

        /// <summary>Screen-space ambient occlusion: soft contact shading in corners and under objects.</summary>
        static void AddAmbientOcclusion()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererAsset)
                       ?? throw new InvalidOperationException("no renderer at " + RendererAsset);
            var type = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion")
                       ?? throw new InvalidOperationException("URP has no ScreenSpaceAmbientOcclusion feature");
            var feature = data.rendererFeatures.FirstOrDefault(f => f != null && f.GetType() == type);
            if (feature == null)
            {
                feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                feature.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var settings = new SerializedObject(feature);
            void Set(string name, Action<SerializedProperty> apply)
            {
                var p = settings.FindProperty("m_Settings." + name);
                if (p == null) Debug.LogWarning("SSAO setting not found: " + name);
                else apply(p);
            }
            Set("Intensity", p => p.floatValue = 0.85f);
            // the noise must be the same every frame: URP's default moves it each frame and, with no temporal anti-aliasing,
            // the shade in the cabin crawls. Blue noise also sampled 1.5 times this radius, so the radius says so now.
            Set("AOMethod", p => p.intValue = 1);       // interleaved gradient
            Set("Radius", p => p.floatValue = 0.36f);
            Set("DirectLightingStrength", p => p.floatValue = 0.15f);
            Set("Falloff", p => p.floatValue = 60f);
            Set("Downsample", p => p.boolValue = false);
            Set("BlurQuality", p => p.intValue = 1);
            settings.ApplyModifiedPropertiesWithoutUndo();
            if (data is UniversalRendererData universal && universal.postProcessData == null)        // without it no tone mapping or bloom runs
                universal.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset")
                                            ?? throw new InvalidOperationException("URP post process data not found");
            data.SetDirty();
            EditorUtility.SetDirty(data);
        }

        static Material Material(string name, string shader, Action<Material> setup = null)
        {
            var path = $"{Folder}/{name}.mat";
            var found = Shader.Find(shader) ?? throw new InvalidOperationException("shader not found: " + shader);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(found); AssetDatabase.CreateAsset(material, path); }
            material.shader = found;
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static VolumeProfile Profile()
        {
            var path = Folder + "/TT_Grade.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);       // keeps the off-white from clipping
            var bloom = Add<Bloom>(); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f);
            Add<ColorAdjustments>();
            Add<WhiteBalance>();
            var vignette = Add<Vignette>(); vignette.intensity.Override(0.18f); vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Sun, sky, post volume, reflection probe, rain and the controller that drives them, in the open scene.</summary>
        public static ToyboxWeather CreateWeather(Light sun, Vector3 probeCentre, Vector3 probeSize, float groundHeight,
            Transform[] shelters, Transform[] sprayPoints, float spraySpeed)
        {
            WNProofBuilder.EnsureFolder(Folder);
            var go = new GameObject("Weather");
            go.SetActive(false);                        // wire everything before OnEnable applies a preset
            var weather = go.AddComponent<ToyboxWeather>();
            weather.Sun = sun;
            weather.Sky = Material("TT_Sky", "TerribleTransit/ToyboxSky");
            weather.RainMaterial = Material("TT_Rain", "TerribleTransit/ToyboxRain", m => { m.SetColor("_BaseColor", new Color(0.82f, 0.88f, 0.96f, 0.4f)); m.SetFloat("_Ring", 0f); });
            weather.SplashMaterial = Material("TT_Splash", "TerribleTransit/ToyboxRain", m => { m.SetColor("_BaseColor", new Color(0.88f, 0.93f, 0.98f, 0.55f)); m.SetFloat("_Ring", 1f); });
            weather.GroundHeight = groundHeight;
            weather.Shelters = shelters;
            weather.SprayPoints = sprayPoints;
            weather.SpraySpeed = spraySpeed;

            var post = new GameObject("Post").AddComponent<Volume>();
            post.transform.SetParent(go.transform, false);
            post.isGlobal = true;
            post.sharedProfile = Profile();
            weather.Post = post;

            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(go.transform, false);
            probe.transform.position = probeCentre;
            probe.size = probeSize;
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256;
            probe.hdr = true;
            weather.Probe = probe;

            weather.BuildEffects();
            go.SetActive(true);
            return weather;
        }

        /// <summary>Turns post processing, anti-aliasing and occlusion culling on for a camera.</summary>
        public static void Grade(Camera camera)
        {
            camera.allowMSAA = true;
            camera.useOcclusionCulling = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
