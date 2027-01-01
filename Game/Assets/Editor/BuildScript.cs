using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Build
{
    /// <summary>Headless entry points. CreateDemoScene writes the first playable scene; BuildWindows64 is what run_unity.ps1 -Mode build calls.</summary>
    public static class BuildScript
    {
        public const string ScenePath = "Assets/Scenes/Demo.unity";
        const string RouteDir = "Assets/Routes/Stage1/RouteA_DowntownLoop";
        const string ArtDir = "Assets/Art/WN";

        [MenuItem("Terrible Transit/Create demo scene")]
        public static void CreateDemoScene()
        {
            Directory.CreateDirectory("Assets/Scenes/Materials");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("DemoGame").AddComponent<DemoGame>();
            game.RouteChunks = Directory.GetFiles(RouteDir, "*.yaml").OrderBy(p => p, System.StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<TextAsset>(p.Replace('\\', '/'))).ToArray();
            game.StringsEn = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/Localization/Tables/en.txt");
            game.StringsCs = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/Localization/Tables/cs.txt");
            game.StringsMore = new[] { "fr", "de", "es", "pt-BR", "zh-Hans", "ru" }.Select(l => AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/Localization/Tables/" + l + ".txt")).ToArray();
            game.ExtraRoutes = TerribleTransit.Routes.RouteIndex.All.Where(e => "Assets/Routes/" + e.Folder != RouteDir)
                .Select(e => new DemoGame.RouteSet { Folder = e.Folder, Chunks = Directory.GetFiles("Assets/Routes/" + e.Folder, "*.yaml").OrderBy(p => p, System.StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<TextAsset>(p.Replace('\\', '/'))).ToArray() }).ToArray();
            game.RoadMaterial = Mat("Road", new Color(0.16f, 0.16f, 0.18f));
            game.GroundMaterial = Mat("Ground", new Color(0.30f, 0.42f, 0.26f));
            game.BusPrefab = Prefab(ArtDir + "/Prefabs/TT_CityBus14R2.prefab");
            game.PassengerPrefabs = new[] { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid" }.Select(n => Prefab(ArtDir + "/Prefabs/Passengers/" + n + ".prefab")).ToArray();
            game.CrewPrefabs = new[] { "driver", "navigator", "conductor", "door", "mechanic", "roof", "entertainer", "supervisor" }.Select(n => Prefab(ArtDir + "/Prefabs/Crew/crew_" + n + ".prefab")).ToArray();
            game.StreetModules = Directory.GetFiles(ArtDir + "/Prefabs/Street", "*.prefab").OrderBy(p => p, System.StringComparer.Ordinal).Select(p => Prefab(p.Replace('\\', '/'))).ToArray();
            game.BusLayoutData = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Layout/city_bus_layout.json") ?? throw new System.Exception("demo scene: missing bus layout data");
            // the buses with their own body; their prefabs come from "Terrible Transit/Build the bus prefabs" (CityBus14Builder)
            game.Bodies = new[] { (BusType.Minibus, "Minibus", "minibus"), (BusType.RegionalCoach, "RegionalCoach", "regional_coach"), (BusType.HighwayCoach, "HighwayCoach", "highway_coach"), (BusType.PartyBus, "PartyBus", "party_bus") }
                .Select(b => new BusBody
                {
                    Type = b.Item1,
                    Prefab = Prefab(ArtDir + "/Prefabs/TT_" + b.Item2 + ".prefab"),
                    Layout = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Layout/" + b.Item3 + "_layout.json") ?? throw new System.Exception("demo scene: missing " + b.Item3 + " layout data"),
                }).ToArray();
            game.StreetLayout = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtDir + "/Street/layout.json");
            game.TownPrefabs = Directory.GetFiles(ArtDir + "/Prefabs/Town", "*.prefab")
                .Concat(new[] { ArtDir + "/Prefabs/Benchmarks/BM_ShopHouse.prefab", ArtDir + "/Prefabs/Benchmarks/BM_ShopHouse_Books.prefab", ArtDir + "/Prefabs/Benchmarks/BM_ShopHouse_Flowers.prefab" })
                .OrderBy(p => p, System.StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'))).Where(p => p != null).ToArray();
            game.BusStopPrefab = Prefab(ArtDir + "/Prefabs/Benchmarks/BM_BusStop.prefab");
            // A07: the generated VFX tell prefabs (candidates). Absent until Tools/Build/build_vfx.ps1 has run: the game then plays without them, silently.
            game.VfxPrefabs = Directory.Exists("Assets/Art/Vfx/Prefabs")
                ? Directory.GetFiles("Assets/Art/Vfx/Prefabs", "vfx_evt_*_tell.prefab")
                    .Concat(TerribleTransit.Events.EventCatalog.All().SelectMany(s => new[] { TerribleTransit.Events.EventEffects.Active(s.Id),
                            TerribleTransit.Events.EventEffects.End(s, TerribleTransit.Events.EventResult.Resolved) })
                        .Concat(new[] { TerribleTransit.Events.EventEffects.FailedEffect, TerribleTransit.Events.EventEffects.FailedJoltEffect })
                        .Distinct().Select(id => "Assets/Art/Vfx/Prefabs/" + id.Replace('.', '_') + ".prefab"))
                    .OrderBy(p => p, System.StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'))).Where(p => p != null).ToArray()
                : new GameObject[0];
            game.ToyboxSkyMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Weather/TT_Sky.mat");
            // referenced by the scene so a player build keeps the rain shader and the post-processing variants
            game.ToyboxRainMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Weather/TT_Rain.mat");
            game.ToyboxSplashMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/Weather/TT_Splash.mat");
            game.ToyboxGradeProfile = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ArtDir + "/Weather/TT_Grade.asset");
            if (game.ToyboxSkyMaterial == null || game.ToyboxRainMaterial == null || game.ToyboxSplashMaterial == null || game.ToyboxGradeProfile == null) throw new System.Exception("demo scene: missing weather assets");
            // the scene itself has fog on, so the player keeps the linear fog variants
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            if (game.StreetLayout == null || game.StreetModules.Length == 0) throw new System.Exception("demo scene: missing street art");
            if (game.RouteChunks.Length == 0 || game.RouteChunks.Any(c => c == null) || game.StringsEn == null || game.StringsCs == null
                || game.StringsMore.Any(t => t == null) || game.ExtraRoutes.Any(r => r.Chunks.Length == 0 || r.Chunks.Any(c => c == null))) throw new System.Exception("demo scene: missing route or string assets");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Demo scene written: " + ScenePath + " with " + game.RouteChunks.Length + " route chunks");
        }

        /// <summary>Writes the eight-station interior greybox scene (a design prototype, not part of the player build).</summary>
        [MenuItem("Terrible Transit/Create bus layout greybox scene")]
        public static void CreateLayoutScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var camera = Camera.main; camera.transform.position = new Vector3(8f, 7f, 9f); camera.transform.LookAt(new Vector3(0f, 1f, 0f));
            var box = new GameObject("BusGreybox").AddComponent<BusGreybox>();
            box.Layout = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Layout/city_bus_layout.json") ?? throw new System.Exception("greybox: missing layout data");
            box.PassengerPrefab = Prefab(ArtDir + "/Prefabs/WN_Passenger.prefab");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/BusLayoutGreybox.unity");
            Debug.Log("Greybox scene written");
        }

        static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new System.Exception("demo scene: missing " + path);

        static Material Mat(string name, Color color)
        {
            var path = "Assets/Scenes/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader); AssetDatabase.CreateAsset(m, path); }
            m.color = color; EditorUtility.SetDirty(m);
            return m;
        }

        public static void BuildWindows64() => Player("Build/TerribleTransit.exe", BuildOptions.None);

        /// <summary>A development player: only it exposes the rendering counters the performance report needs.</summary>
        public static void BuildWindows64Development() => Player("Build/Dev/TerribleTransit.exe", BuildOptions.Development);

        /// <summary>K08: the public demo player (the TT_DEMO define turns the demo on without the -demo switch).</summary>
        public static void BuildWindows64Demo() => Player("Build/Demo/TerribleTransit.exe", BuildOptions.None, "TT_DEMO");

        static void Player(string path, BuildOptions options, params string[] defines)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = path, target = BuildTarget.StandaloneWindows64, extraScriptingDefines = defines,
                // a build that reuses earlier content reports no packed assets, and the licence gate needs them
                options = options | BuildOptions.CleanBuildCache
            });
            Debug.Log($"Build result: {report.summary.result}, errors {report.summary.totalErrors}, size {report.summary.totalSize} bytes");
            if (report.summary.result != BuildResult.Succeeded || !LicencesClear(report)) EditorApplication.Exit(1);
        }

        const string LicenceLog = "../Documentation/ASSET_LICENCE_LOG.json";      // the editor runs in the project folder

        // held-back and blocked assets must not ship: the report says what was really packed
        static bool LicencesClear(BuildReport report)
        {
            var problems = LicenceGate.Check(File.Exists(LicenceLog) ? File.ReadAllText(LicenceLog) : "",
                report.packedAssets.SelectMany(file => file.contents).Select(asset => asset.sourceAssetPath));
            foreach (var problem in problems) Debug.LogError("Licence gate: " + problem);
            if (problems.Count > 0) Debug.LogError("Licence gate: the build in " + report.summary.outputPath + " must not be shipped");
            return problems.Count == 0;
        }
    }
}
