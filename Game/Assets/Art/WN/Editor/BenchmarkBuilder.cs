using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Game;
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
        /// <summary>One model of the toybox kit: its folder, name, glass opacity and LOD switch heights (from its recipe).</summary>
        sealed class Module
        {
            public string Folder, Name; public float Glass, Lod1, Lod2, Cull;
            public string Prefab => $"{Prefabs}/{Name}.prefab";
        }

        static Module Shop(string name) => new Module { Folder = "BM_ShopHouse", Name = name, Glass = 0.38f, Lod1 = 0.40f, Lod2 = 0.12f, Cull = 0.015f };
        static readonly Module[] Modules =
        {
            Shop("BM_ShopHouse"), Shop("BM_ShopHouse_Flowers"), Shop("BM_ShopHouse_Books"),
            new Module { Folder = "BM_BusStop", Name = "BM_BusStop", Glass = 0.15f, Lod1 = 0.25f, Lod2 = 0.09f, Cull = 0.01f },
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
                CityBus14Builder.Build();
                PassengerBuilder.Build();
                foreach (var module in Modules) BuildModule(module);
                AssetDatabase.SaveAssets();
                BuildScene();
                Capture();
            }
            finally { Application.logMessageReceived -= BenchmarkValidation.Record; }
            var prefabs = new Dictionary<string, string> { { "CityBus14", BusPrefab }, { "gertrude", PassengerPrefab } };
            // the variants share the bay's recipe and budgets; the specs list the bay and the stop
            foreach (var module in Modules.Where(m => m.Name == m.Folder)) prefabs.Add(module.Name, module.Prefab);
            var failed = BenchmarkValidation.Validate(prefabs);
            Debug.Log("benchmark validation: " + failed + " failed checks");
            return failed;
        }

        /// <summary>One FBX from the shared toybox kit becomes a prefab with its levels of detail and box colliders.</summary>
        static void BuildModule(Module module)
        {
            var name = module.Name;
            var dir = $"{Folder}/{module.Folder}";
            var atlasPath = $"{dir}/tt_toybox_palette.png";
            var texture = (TextureImporter)AssetImporter.GetAtPath(atlasPath) ?? throw new InvalidOperationException("missing palette: " + atlasPath);
            texture.mipmapEnabled = false; texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            texture.textureCompression = TextureImporterCompression.Uncompressed; texture.maxTextureSize = 512;
            texture.SaveAndReimport();
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);

            var fbx = $"{dir}/{name}.fbx";
            WNProofBuilder.ConfigureModel(fbx);
            // each folder keeps its own materials: the two palettes and glass opacities differ
            WNProofBuilder.RemapMaterials(fbx, dir + "/Materials", m => new WNProofBuilder.MatSpec
            {
                Srgb = m.name == "tt_glass" ? new Color(1f, 1f, 1f, module.Glass) : Color.white,
                Smoothness = m.name == "tt_glass" ? 0.85f : 0.2f,
                BaseMap = atlas,
                Emission = m.name == "tt_glow" ? new Color(0.55f, 0.5f, 0.4f) : Color.black,
                Transparent = m.name == "tt_glass"
            });

            WNProofBuilder.EnsureFolder(Prefabs);
            var root = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.SetParent(root.transform, false);
            var all = model.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var hull in all.Where(r => r.name.StartsWith("UCX_")).ToArray())
            {
                var bounds = hull.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = hull.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center; box.size = bounds.size;
                Object.DestroyImmediate(hull.GetComponent<MeshFilter>());
                Object.DestroyImmediate(hull);
            }
            var visible = model.GetComponentsInChildren<MeshRenderer>(true);
            Renderer[] Level(int level) => visible.Where(r => (r.name.EndsWith("_LOD1") ? 1 : r.name.EndsWith("_LOD2") ? 2 : 0) == level)
                .Cast<Renderer>().ToArray();
            if (Level(0).Length == 0) throw new InvalidOperationException(name + " has no LOD0");
            if (Level(1).Length > 0)
            {
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(module.Lod1, Level(0)), new LOD(module.Lod2, Level(1)), new LOD(module.Cull, Level(2)) }
                    .Where(l => l.renderers.Length > 0).ToArray());
                lod.RecalculateBounds();
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{name}.prefab");
            Object.DestroyImmediate(root);
        }

        static GameObject Spawn(string prefab, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab) ?? throw new InvalidOperationException("missing prefab " + prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return instance;
        }

        static void Slab(string name, Vector3 centre, Vector3 size, Color colour)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name; slab.transform.position = centre; slab.transform.localScale = size;
            if (!AssetDatabase.IsValidFolder(Folder + "/Materials")) AssetDatabase.CreateFolder(Folder, "Materials");
            slab.GetComponent<Renderer>().sharedMaterial = WNProofBuilder.GetOrCreateMaterial(Folder + "/Materials", name,
                new WNProofBuilder.MatSpec { Srgb = colour, Smoothness = 0.1f, Emission = Color.black });
        }

        /// <summary>A short piece of street: road along +Z, pavement and buildings on +X, the stop at the kerb.</summary>
        static void BuildScene()
        {
            WNProofBuilder.EnsureFolder(Root + "/Scenes");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.93f, 0.82f); sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(45f, 40f, 0f);      // from the road side: the shopfronts face -X
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.56f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.30f);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.90f);
            RenderSettings.fogStartDistance = 60f; RenderSettings.fogEndDistance = 220f;

            var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.farClipPlane = 600f; camera.nearClipPlane = 0.05f;

            Slab("bm_road", new Vector3(-2f, -0.1f, 0f), new Vector3(10f, 0.2f, 140f), new Color(0.29f, 0.31f, 0.34f));
            Slab("bm_pavement", new Vector3(7f, -0.025f, 0f), new Vector3(8f, 0.35f, 140f), new Color(0.54f, 0.53f, 0.51f));
            Slab("bm_ground", new Vector3(0f, -0.3f, 0f), new Vector3(140f, 0.2f, 180f), new Color(0.40f, 0.50f, 0.33f));
            for (var z = -66f; z <= 66f; z += 6f)
                Slab("bm_marking", new Vector3(-2f, 0.005f, z), new Vector3(0.18f, 0.01f, 3f), new Color(0.93f, 0.92f, 0.86f));

            const float kerbTop = 0.15f;
            Spawn(BusPrefab, new Vector3(1.55f, 0f, 0f), 0f);
            // Models face +Z; a yaw of -90 turns their front to the road (-X).
            Spawn($"{Prefabs}/BM_BusStop.prefab", new Vector3(5.2f, kerbTop, 6f), -90f);
            for (var i = -2; i <= 2; i++)
                Spawn(Modules[(i + 2) % 3].Prefab, new Vector3(12.4f, kerbTop, i * 9f), -90f);
            var passenger = Spawn(PassengerPrefab, new Vector3(4.1f, kerbTop, 8.4f), -90f);
            var idle = AssetDatabase.LoadAllAssetsAtPath(Root + "/Passengers/passenger_anims.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.EndsWith("idle", StringComparison.Ordinal));
            if (idle != null) idle.SampleAnimation(passenger, 0.4f);
            passenger.name = "BenchmarkPassenger";

            var perf = new GameObject("Performance").AddComponent<BenchmarkPerf>();
            perf.CrowdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PassengerPrefab);
            perf.CrowdOrigin = new Vector3(3.6f, kerbTop, -8f);
            perf.Views = new[]
            {
                new BenchmarkPerf.View { Name = "gameplay_chase", From = new Vector3(1.55f, 7f, -15f), To = new Vector3(1.55f, 1.6f, 4f), Fov = 60f },
                new BenchmarkPerf.View { Name = "cabin_first_person", From = new Vector3(1.65f, 2f, 3.6f), To = new Vector3(1.45f, 1.4f, -3f), Fov = 75f },
                new BenchmarkPerf.View { Name = "stop_with_crowd", From = new Vector3(-3.2f, 2.4f, 2f), To = new Vector3(5.2f, 1.2f, -4f), Fov = 55f },
            };
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene);
        }

        static void Capture()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("screenshots need a graphics device: run without -nographics");
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                EditorSceneManager.OpenScene(Scene);
                var passenger = GameObject.Find("BenchmarkPassenger");
                var p = passenger.transform.position;
                foreach (var skin in passenger.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                var bus = new Vector3(1.55f, 0f, 0f);
                Shot("01_overview", new Vector3(-11f, 7f, 22f), new Vector3(4f, 2f, 3f), 45f);
                Shot("02_gameplay_chase", bus + new Vector3(0f, 7f, -15f), bus + new Vector3(0f, 1.6f, 4f), 60f);
                Shot("03_cabin_first_person", bus + new Vector3(0.1f, 2.0f, 3.6f), bus + new Vector3(-0.1f, 1.4f, -3f), 75f);
                Shot("04_cockpit", bus + new Vector3(0.1f, 2.0f, 3.4f), bus + new Vector3(-0.5f, 1.3f, 7f), 75f);
                Shot("05_passenger_close", p + new Vector3(-2.3f, 1.35f, 0.7f), p + new Vector3(0f, 0.9f, 0f), 35f);
                Shot("06_stop_from_road", new Vector3(-3.2f, 1.9f, 14f), new Vector3(5.2f, 1.5f, 5.5f), 50f);
                Shot("07_stop_at_80m", new Vector3(1.55f, 2.6f, -74f), new Vector3(3f, 2.2f, 6f), 60f);
                Shot("08_building_front", new Vector3(3.6f, 3.2f, -3f), new Vector3(12f, 4.2f, 0f), 65f);
                Shot("09_building_corner", new Vector3(2f, 6f, 32f), new Vector3(12f, 4f, 16f), 50f);
                LodShot();
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>The stop and the building at each level of detail, side by side, seen from one distance.</summary>
        static void LodShot()
        {
            foreach (var module in Modules.Where(m => m.Name == m.Folder))
            {
                var name = module.Name;
                var copies = new List<GameObject>();
                for (var level = 0; level < 3; level++)
                {
                    var copy = Spawn($"{Prefabs}/{name}.prefab", new Vector3(-60f, 0.05f, (level - 1) * 11f), 90f);
                    var group = copy.GetComponentInChildren<LODGroup>();
                    if (group != null) group.ForceLOD(Mathf.Min(level, group.lodCount - 1));
                    copies.Add(copy);
                }
                Shot("10_lod_levels_" + name, new Vector3(-32f, 7f, 0f), new Vector3(-60f, 3f, 0f), 55f);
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
            camera.transform.position = from;
            camera.transform.LookAt(to);
            camera.fieldOfView = fov;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);      // the first request warms up shaders
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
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
