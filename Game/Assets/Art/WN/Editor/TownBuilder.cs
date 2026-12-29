using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// Turns every folder of the toybox kit into a prefab: pooled GPU-instanced materials, box colliders and levels of
    /// detail, all read from the folder's manifest.json, so a new asset needs no C#.
    /// </summary>
    public static class TownBuilder
    {
        public const string Town = WNProofBuilder.Root + "/Town";
        public const string Prefabs = WNProofBuilder.Root + "/Prefabs/Town";
        const string SharedMaterials = Town + "/SharedMaterials";
        static readonly Dictionary<string, Texture2D> SharedAtlases = new Dictionary<string, Texture2D>();

        /// <summary>One model: the folder holding its FBX and palette, glass opacity and LOD switch heights.</summary>
        public sealed class Module
        {
            public string Dir, Name, Category = "prop";
            public float Glass = 0.38f, Lod1 = 0.25f, Lod2 = 0.09f, Cull = 0.01f;
            public string PrefabDir = Prefabs;
            public string Prefab => $"{PrefabDir}/{Name}.prefab";
        }

        /// <summary>All folders under Town that hold a model of their own name.</summary>
        public static List<Module> Discover()
        {
            var found = new List<Module>();
            if (!AssetDatabase.IsValidFolder(Town)) return found;
            foreach (var dir in AssetDatabase.GetSubFolders(Town).OrderBy(d => d, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(dir);
                if (!File.Exists($"{dir}/{name}.fbx")) continue;
                var module = new Module { Dir = dir, Name = name };
                var manifest = JObject.Parse(File.ReadAllText($"{dir}/manifest.json"));
                module.Category = (string)manifest["category"] ?? module.Category;
                module.Glass = (float?)manifest["glass_alpha"] ?? module.Glass;
                if (manifest["lod_screen_heights"] is JArray h && h.Count == 3)
                {
                    module.Lod1 = (float)h[0]; module.Lod2 = (float)h[1]; module.Cull = (float)h[2];
                }
                found.Add(module);
            }
            return found;
        }

        static string HashPrefix(string filePath)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(File.ReadAllBytes(filePath));
            return BitConverter.ToString(bytes, 0, 4).Replace("-", "").ToLowerInvariant();
        }

        static Texture2D PooledAtlas(string atlasPath, out string hash)
        {
            hash = HashPrefix(atlasPath);
            if (!SharedAtlases.TryGetValue(hash, out var atlas) || atlas == null)
            {
                WNProofBuilder.EnsureFolder(SharedMaterials);
                var pooledPath = $"{SharedMaterials}/tt_palette_{hash}.png";
                if (!File.Exists(pooledPath))
                {
                    File.Copy(atlasPath, pooledPath, true);
                    AssetDatabase.ImportAsset(pooledPath, ImportAssetOptions.ForceSynchronousImport);
                }
                var texture = (TextureImporter)AssetImporter.GetAtPath(pooledPath)
                              ?? throw new InvalidOperationException("missing pooled palette: " + pooledPath);
                texture.mipmapEnabled = false;
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.textureCompression = TextureImporterCompression.Uncompressed;
                texture.maxTextureSize = 512;
                texture.SaveAndReimport();
                atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(pooledPath);
                SharedAtlases[hash] = atlas;
            }
            return atlas;
        }

        static Material PooledMaterial(string atlasHash, Texture2D atlas, string slotName, float glassAlpha)
        {
            WNProofBuilder.EnsureFolder(SharedMaterials);
            var isGlass = slotName == "tt_glass";
            var isGlow = slotName == "tt_glow";
            var key = isGlass
                ? $"tt_glass_{atlasHash}_{Mathf.RoundToInt(glassAlpha * 100f)}"
                : $"{slotName}_{atlasHash}";
            return WNProofBuilder.GetOrCreateMaterial(SharedMaterials, key, new WNProofBuilder.MatSpec
            {
                Toybox = true,
                Srgb = isGlass ? new Color(1f, 1f, 1f, glassAlpha) : Color.white,
                BaseMap = atlas,
                Emission = isGlow ? new Color(1.25f, 1.1f, 0.85f) : Color.black,
                Transparent = isGlass
            });
        }

        static void RemapPooled(string fbx, string atlasHash, Texture2D atlas, float glassAlpha)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var old = importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).ToList();
            if (old.Count > 0)
            {
                foreach (var key in old) importer.RemoveRemap(key);
                importer.SaveAndReimport();
            }
            var embedded = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToList();
            if (embedded.Count == 0) return;
            foreach (var m in embedded)
            {
                var mat = PooledMaterial(atlasHash, atlas, m.name, glassAlpha);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            }
            AssetDatabase.WriteImportSettingsIfDirty(fbx);
            importer.SaveAndReimport();
        }

        static bool IsFlatGroundPiece(string assetName) =>
            assetName == "Street_Road" || assetName == "Street_Crossing" || assetName == "Street_Intersection" ||
            assetName == "Street_TJunction" || assetName == "Street_Sidewalk" || assetName == "Street_SidewalkCorner" ||
            assetName == "Street_ParkingBay" || assetName == "Street_Manhole" || assetName == "Street_Drain";

        public static void Build(Module module)
        {
            var name = module.Name;
            var dir = module.Dir;
            var atlasPath = $"{dir}/tt_toybox_palette.png";
            var atlas = PooledAtlas(atlasPath, out var atlasHash);

            var fbx = $"{dir}/{name}.fbx";
            WNProofBuilder.ConfigureModel(fbx);
            if (module.PrefabDir == Prefabs)
            {
                RemapPooled(fbx, atlasHash, atlas, module.Glass);
            }
            else
            {
                // Benchmark modules keep their dedicated folder materials for standalone inspection
                var texture = (TextureImporter)AssetImporter.GetAtPath(atlasPath)
                              ?? throw new InvalidOperationException("missing palette: " + atlasPath);
                texture.mipmapEnabled = false; texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
                texture.textureCompression = TextureImporterCompression.Uncompressed; texture.maxTextureSize = 512;
                texture.SaveAndReimport();
                var localAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
                WNProofBuilder.RemapMaterials(fbx, dir + "/Materials", m => new WNProofBuilder.MatSpec
                {
                    Toybox = true,
                    Srgb = m.name == "tt_glass" ? new Color(1f, 1f, 1f, module.Glass) : Color.white,
                    BaseMap = localAtlas,
                    Emission = m.name == "tt_glow" ? new Color(1.25f, 1.1f, 0.85f) : Color.black,
                    Transparent = m.name == "tt_glass"
                });
            }

            WNProofBuilder.EnsureFolder(module.PrefabDir);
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
            var flatGround = IsFlatGroundPiece(name);
            foreach (var r in visible)
                if (flatGround || r.name.EndsWith("_LOD2")) r.shadowCastingMode = ShadowCastingMode.Off;

            Renderer[] Level(int level) => visible.Where(r => (r.name.EndsWith("_LOD1") ? 1 : r.name.EndsWith("_LOD2") ? 2 : 0) == level)
                .Cast<Renderer>().ToArray();
            if (Level(0).Length == 0) throw new InvalidOperationException(name + " has no LOD0");
            if (Level(1).Length > 0)
            {
                var lod = root.AddComponent<LODGroup>();
                // Slightly tighter LOD thresholds for Town modules keep distant city triangle counts low
                var lod1H = module.Category == "building" && module.PrefabDir == Prefabs ? Mathf.Min(module.Lod1, 0.34f) : module.Lod1;
                var lod2H = module.Category == "building" && module.PrefabDir == Prefabs ? Mathf.Min(module.Lod2, 0.11f) : module.Lod2;
                // Props used to be culled below 1.8 % of the screen, which took benches and planters away in plain view;
                // CityWorld holds the prefabs built that way to the same 0.5 % at run time.
                var cullH = module.PrefabDir == Prefabs && module.Category == "prop" ? Mathf.Min(module.Cull, 0.005f) : module.Cull;
                var levels = new List<LOD> { new LOD(lod1H, Level(0)) };
                if (Level(2).Length > 0) { levels.Add(new LOD(lod2H, Level(1))); levels.Add(new LOD(cullH, Level(2))); }
                else levels.Add(new LOD(cullH, Level(1)));
                lod.SetLODs(levels.ToArray());
                lod.RecalculateBounds();
            }
            PrefabUtility.SaveAsPrefabAsset(root, module.Prefab);
            Object.DestroyImmediate(root);
        }
    }
}
