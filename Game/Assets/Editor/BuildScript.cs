using System.IO;
using System.Linq;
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

        [MenuItem("Terrible Transit/Create demo scene")]
        public static void CreateDemoScene()
        {
            Directory.CreateDirectory("Assets/Scenes/Materials");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("DemoGame").AddComponent<DemoGame>();
            game.RouteChunks = Directory.GetFiles(RouteDir, "*.yaml").OrderBy(p => p, System.StringComparer.Ordinal).Select(p => AssetDatabase.LoadAssetAtPath<TextAsset>(p.Replace('\\', '/'))).ToArray();
            game.StringsEn = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/Localization/Tables/en.txt");
            game.StringsCs = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/Localization/Tables/cs.txt");
            game.RoadMaterial = Mat("Road", new Color(0.16f, 0.16f, 0.18f));
            game.BlockMaterial = Mat("Block", new Color(0.62f, 0.60f, 0.55f));
            game.StopMaterial = Mat("Stop", new Color(0.95f, 0.75f, 0.10f));
            game.GroundMaterial = Mat("Ground", new Color(0.30f, 0.42f, 0.26f));
            game.BusMaterial = Mat("Bus", new Color(0.85f, 0.30f, 0.12f));
            game.GlassMaterial = Mat("Glass", new Color(0.20f, 0.32f, 0.45f));
            game.WheelMaterial = Mat("Wheel", new Color(0.06f, 0.06f, 0.06f));
            game.PassengerMaterial = Mat("Passenger", new Color(0.20f, 0.70f, 0.75f));
            game.AngryMaterial = Mat("Angry", new Color(0.90f, 0.08f, 0.08f));
            if (game.RouteChunks.Length == 0 || game.RouteChunks.Any(c => c == null) || game.StringsEn == null || game.StringsCs == null) throw new System.Exception("demo scene: missing route or string assets");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Demo scene written: " + ScenePath + " with " + game.RouteChunks.Length + " route chunks");
        }

        static Material Mat(string name, Color color)
        {
            var path = "Assets/Scenes/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader); AssetDatabase.CreateAsset(m, path); }
            m.color = color; EditorUtility.SetDirty(m);
            return m;
        }

        public static void BuildWindows64()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = "Build/TerribleTransit.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            });
            Debug.Log($"Build result: {report.summary.result}, errors {report.summary.totalErrors}, size {report.summary.totalSize} bytes");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
