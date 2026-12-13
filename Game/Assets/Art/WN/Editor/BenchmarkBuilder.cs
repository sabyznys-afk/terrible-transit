using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// The four visual benchmark assets (bus, passenger, building bay, bus stop): import, prefabs, a showcase scene
    /// and screenshots from the gameplay camera angles. Run with a graphics device:
    /// -executeMethod TerribleTransit.WN.Editor.BenchmarkBuilder.RunAll
    /// </summary>
    public static class BenchmarkBuilder
    {
        const string Root = WNProofBuilder.Root;
        const string Folder = Root + "/Benchmarks";
        const string Prefabs = Root + "/Prefabs/Benchmarks";
        const string Scene = Root + "/Scenes/TT_Benchmarks.unity";
        const string BusPrefab = Root + "/Prefabs/TT_CityBus14.prefab";
        const string PassengerPrefab = Root + "/Prefabs/Passengers/gertrude.prefab";
        static TownBuilder.Module Shop(string name) => new TownBuilder.Module
            { Dir = Folder + "/BM_ShopHouse", Name = name, Category = "building", Glass = 0.38f, Lod1 = 0.40f, Lod2 = 0.12f, Cull = 0.015f, PrefabDir = Prefabs };
        static readonly TownBuilder.Module[] Modules =
        {
            Shop("BM_ShopHouse"), Shop("BM_ShopHouse_Flowers"), Shop("BM_ShopHouse_Books"),
            new TownBuilder.Module { Dir = Folder + "/BM_BusStop", Name = "BM_BusStop", Glass = 0.15f, Lod1 = 0.25f, Lod2 = 0.09f, Cull = 0.01f, PrefabDir = Prefabs },
        };
        static readonly string Shots = Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs/img/benchmarks"));

        [MenuItem("Terrible Transit/Benchmarks/Build scene and screenshots")]
        public static void RunAllMenu() => Run();

        public static void RunAll()
        {
            var code = 0;
            // a run that dies must not leave an older pass behind for validate_assets.py to read
            File.Delete(Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/asset_pipeline/benchmarks/unity_validation.json")));
            try { if (Run() > 0) code = 1; }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Number of failed checks.</summary>
        static int Run()
        {
            BenchmarkValidation.Errors.Clear();
            Application.logMessageReceived += BenchmarkValidation.Record;
            try
            {
                ToyboxSetup.ConfigurePipeline();
                CityBus14Builder.Build();
                PassengerBuilder.Build();
                PassengerBuilder.BuildCrew();
                foreach (var module in Modules.Concat(TownBuilder.Discover())) TownBuilder.Build(module);
                AssetDatabase.SaveAssets();
                ShowcaseScene.Build();
                ShowcaseScene.Capture();
                EditorSceneManager.OpenScene(Scene);
                LodShot();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            finally { Application.logMessageReceived -= BenchmarkValidation.Record; }
            var prefabs = new Dictionary<string, string> { { "CityBus14", BusPrefab }, { "gertrude", PassengerPrefab } };
            // the variants share the bay's recipe and budgets; the specs list the bay and the stop
            foreach (var module in Modules.Where(m => m.Dir.EndsWith("/" + m.Name))) prefabs.Add(module.Name, module.Prefab);
            var failed = BenchmarkValidation.Validate(prefabs) + BenchmarkValidation.ValidateTownAndCrew();
            Debug.Log("benchmark validation: " + failed + " failed checks");
            return failed;
        }

        static GameObject Spawn(string prefab, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab) ?? throw new InvalidOperationException("missing prefab " + prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return instance;
        }

        /// <summary>The stop and the building at each level of detail, side by side, seen from one distance.</summary>
        static void LodShot()
        {
            var weather = Object.FindFirstObjectByType<ToyboxWeather>();
            if (weather != null) { weather.Apply("sunny"); weather.PushGlobals(); }
            foreach (var module in Modules.Where(m => m.Dir.EndsWith("/" + m.Name)))
            {
                var name = module.Name;
                var copies = new List<GameObject>();
                for (var level = 0; level < 3; level++)
                {
                    var copy = Spawn(module.Prefab, new Vector3(-90f, 0.05f, (level - 1) * 11f), 90f);
                    var group = copy.GetComponentInChildren<LODGroup>();
                    if (group != null) group.ForceLOD(Mathf.Min(level, group.lodCount - 1));
                    copies.Add(copy);
                }
                Shot("10_lod_levels_" + name, new Vector3(-62f, 7f, 0f), new Vector3(-90f, 3f, 0f), 55f);
                foreach (var copy in copies) Object.DestroyImmediate(copy);
            }
        }

        /// <summary>A development player with only the showcase scene, for frame times (run it with -ttPerf out.json).</summary>
        public static void BuildPerfPlayer()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = "Build/Benchmarks/TTBenchmarks.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            var ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            Debug.Log("benchmark player: " + report.summary.result);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Shot(string name, Vector3 from, Vector3 to, float fov)
        {
            var camera = Camera.main;
            ToyboxSetup.Grade(camera);
            camera.transform.position = from;
            camera.transform.LookAt(to);
            camera.fieldOfView = fov;
            VolumeManager.instance.Update(camera.transform, camera.cullingMask);
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);      // the first request warms up shaders
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory(Shots);
            File.WriteAllBytes(Path.Combine(Shots, name + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
