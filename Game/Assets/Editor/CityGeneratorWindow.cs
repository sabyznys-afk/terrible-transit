using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Routes;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.EditorTools
{
    /// <summary>Terrible Transit/City generator: try seeds, compare them, save and load manifests, choose the city the game builds.</summary>
    public sealed class CityGeneratorWindow : EditorWindow
    {
        const string Dir = "Assets/Art/WN/City/Resources";
        public const string ManifestPath = Dir + "/city_manifest.json", CatalogPath = Dir + "/city_catalog.txt";

        CityGenerationConfig _config;
        int _other = 20485;
        CityPlan _plan, _compare;
        Texture2D _map, _otherMap;
        string _report = "";

        [MenuItem("Terrible Transit/City generator")]
        public static void Open() => GetWindow<CityGeneratorWindow>("City generator");

        void OnEnable() { if (_config == null) _config = CityWorld.LoadConfig(); }

        public static CityPlan Generate(CityGenerationConfig config)
        {
            var files = Directory.GetFiles("Assets/Routes/Stage1/RouteA_DowntownLoop", "*.yaml").OrderBy(p => p, StringComparer.Ordinal);
            var baked = RouteBaker.BakeSpecs(files.Select(File.ReadAllText));
            if (!baked.IsOk) throw new InvalidOperationException("route: " + baked.Detail);
            var route = new RouteSource("downtown", baked.Value);
            var stops = new List<float>(); float before = 0f;
            for (int c = 0; c < route.ChunkCount; c++)
            {
                float length = route.GetChunk(c).Value.LengthMeters;
                foreach (var t in route.StopPositions(c)) stops.Add(before + t * length);
                before += length;
            }
            stops.Sort();
            var catalog = File.Exists(CatalogPath) ? AssetCatalog.Parse(File.ReadAllText(CatalogPath)) : AssetCatalog.Empty;
            return CityGenerator.Generate(config, CityWorld.RouteLine(route), stops, catalog);
        }

        /// <summary>Measures the street-front prefabs into the catalogue the generator plans with.</summary>
        [MenuItem("Terrible Transit/Write city asset catalogue")]
        public static void WriteCatalog()
        {
            var c = CultureInfo.InvariantCulture;
            var paths = Directory.GetFiles("Assets/Art/WN/Prefabs/Town", "*.prefab")
                .Concat(new[] { "Assets/Art/WN/Prefabs/Benchmarks/BM_ShopHouse.prefab" }).OrderBy(p => p, StringComparer.Ordinal);
            var text = new StringBuilder("# name width depth height pivotX pivotZ (metres, measured from the prefab)\n");
            int count = 0;
            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/'));
                if (prefab == null || AssetCatalog.Describe(prefab.name, 1, 1, 1) == null) continue;
                var instance = Instantiate(prefab, Vector3.zero, Quaternion.identity);
                var renderers = instance.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
                    text.Append(prefab.name).Append(' ').Append(b.size.x.ToString("0.00", c)).Append(' ').Append(b.size.z.ToString("0.00", c)).Append(' ')
                        .Append(b.size.y.ToString("0.00", c)).Append(' ').Append(b.center.x.ToString("0.00", c)).Append(' ').Append(b.center.z.ToString("0.00", c)).Append('\n');
                    count++;
                }
                DestroyImmediate(instance);
            }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(CatalogPath, text.ToString());
            AssetDatabase.ImportAsset(CatalogPath);
            Debug.Log($"city catalogue: {count} prefabs written to {CatalogPath}");
        }

        /// <summary>Batch entry: the catalogue, then the manifest of the seed the game ships with.</summary>
        public static void WriteCatalogAndManifest()
        {
            WriteCatalog();
            var config = File.Exists(ManifestPath) ? CityManifest.FromJson(File.ReadAllText(ManifestPath)).Config : new CityGenerationConfig();
            Save(Generate(config));
        }

        static void Save(CityPlan plan)
        {
            var report = CityValidator.Validate(plan);
            if (!report.Ok) Debug.LogError("city validation: " + string.Join("; ", report.Issues));
            Directory.CreateDirectory(Dir);
            File.WriteAllText(ManifestPath, plan.Manifest.ToJson());
            AssetDatabase.ImportAsset(ManifestPath);
            Debug.Log($"city manifest: seed {plan.Manifest.Config.Seed}, {plan.Buildings.Count} buildings, plan {plan.Manifest.PlanHash}, issues {report.Issues.Count}");
        }

        static Texture2D Map(CityPlan plan)
        {
            var rgb = CityMap.Render(plan, 4.0, out int w, out int h);
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            // Texture rows start at the bottom.
            var flipped = new byte[rgb.Length];
            for (int y = 0; y < h; y++) Array.Copy(rgb, y * w * 3, flipped, (h - 1 - y) * w * 3, w * 3);
            t.LoadRawTextureData(flipped); t.Apply();
            return t;
        }

        static string Describe(CityPlan plan)
        {
            var r = CityValidator.Validate(plan);
            return $"seed {plan.Manifest.Config.Seed}, generator {CityManifest.GeneratorVersion}, masterplan {Masterplan.Version}\n"
                 + $"{plan.Buildings.Count} buildings ({plan.Manifest.PrefabBuildings} prefab, {plan.Manifest.Landmarks} landmarks), {plan.Blocks.Count} blocks, {plan.Roads.Count} streets\n"
                 + $"plan {plan.Manifest.PlanHash}: " + (r.Ok ? "passes validation" : string.Join("; ", r.Issues));
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Generator version", CityManifest.GeneratorVersion + " / masterplan " + Masterplan.Version);
            _config.Seed = EditorGUILayout.IntField("Seed", _config.Seed);
            _config.DetailSeed = EditorGUILayout.IntField("Detail seed (0 = same)", _config.DetailSeed);
            _config.Density = EditorGUILayout.Slider("Density", (float)_config.Density, 0.6f, 1f);
            _config.HeightScale = EditorGUILayout.Slider("Tower height scale", (float)_config.HeightScale, 0.7f, 1.3f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate")) Run();
                if (GUILayout.Button("New random seed")) { _config.Seed = Guid.NewGuid().GetHashCode() & 0x7FFFFFFF; Run(); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                _other = EditorGUILayout.IntField("Compare with seed", _other);
                if (GUILayout.Button("Compare", GUILayout.Width(90)))
                {
                    Run();
                    var other = _config.Clone(); other.Seed = _other;
                    _compare = Generate(other); DestroyImmediate(_otherMap); _otherMap = Map(_compare);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Use in the game") && _plan != null) Save(_plan);
                if (GUILayout.Button("Save manifest as…") && _plan != null)
                {
                    var path = EditorUtility.SaveFilePanel("City manifest", "", "city_" + _config.Seed, "json");
                    if (path.Length > 0) File.WriteAllText(path, _plan.Manifest.ToJson());
                    GUIUtility.ExitGUI();   // the file dialog ends this layout pass
                }
                if (GUILayout.Button("Load manifest…"))
                {
                    var path = EditorUtility.OpenFilePanel("City manifest", "", "json");
                    if (path.Length > 0)
                    {
                        var manifest = CityManifest.FromJson(File.ReadAllText(path));
                        _config = manifest.Config; Run();
                        if (manifest.PlanHash != _plan.Manifest.PlanHash) _report += $"\nDiffers from the file ({manifest.PlanHash}): another generator or asset version.";
                    }
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.HelpBox(_report.Length > 0 ? _report : "Generate a city to see its plan.", MessageType.None);
            var area = GUILayoutUtility.GetRect(position.width, Mathf.Max(200, position.height - 220));
            if (_map != null)
            {
                var left = area; if (_otherMap != null) left.width *= 0.5f;
                GUI.DrawTexture(left, _map, ScaleMode.ScaleToFit);
                if (_otherMap != null) { var right = left; right.x += left.width; GUI.DrawTexture(right, _otherMap, ScaleMode.ScaleToFit); }
            }
        }

        void OnDisable() { DestroyImmediate(_map); DestroyImmediate(_otherMap); }

        void Run()
        {
            DestroyImmediate(_map); DestroyImmediate(_otherMap);
            _plan = Generate(_config.Clone()); _map = Map(_plan); _otherMap = null; _compare = null;
            _report = Describe(_plan);
        }
    }
}
