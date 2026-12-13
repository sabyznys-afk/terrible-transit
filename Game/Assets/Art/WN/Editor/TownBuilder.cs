using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// Turns every folder of the toybox kit into a prefab: materials, box colliders and levels of detail, all read
    /// from the folder's manifest.json, so a new asset needs no C#.
    /// </summary>
    public static class TownBuilder
    {
        public const string Town = WNProofBuilder.Root + "/Town";
        public const string Prefabs = WNProofBuilder.Root + "/Prefabs/Town";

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

        public static void Build(Module module)
        {
            var name = module.Name;
            var dir = module.Dir;
            var atlasPath = $"{dir}/tt_toybox_palette.png";
            var texture = (TextureImporter)AssetImporter.GetAtPath(atlasPath) ?? throw new InvalidOperationException("missing palette: " + atlasPath);
            texture.mipmapEnabled = false; texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            texture.textureCompression = TextureImporterCompression.Uncompressed; texture.maxTextureSize = 512;
            texture.SaveAndReimport();
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);

            var fbx = $"{dir}/{name}.fbx";
            WNProofBuilder.ConfigureModel(fbx);
            // each folder keeps its own materials: the palettes and glass opacities differ
            WNProofBuilder.RemapMaterials(fbx, dir + "/Materials", m => new WNProofBuilder.MatSpec
            {
                Toybox = true,
                Srgb = m.name == "tt_glass" ? new Color(1f, 1f, 1f, module.Glass) : Color.white,
                BaseMap = atlas,
                Emission = m.name == "tt_glow" ? new Color(1.25f, 1.1f, 0.85f) : Color.black,
                Transparent = m.name == "tt_glass"
            });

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
            Renderer[] Level(int level) => visible.Where(r => (r.name.EndsWith("_LOD1") ? 1 : r.name.EndsWith("_LOD2") ? 2 : 0) == level)
                .Cast<Renderer>().ToArray();
            if (Level(0).Length == 0) throw new InvalidOperationException(name + " has no LOD0");
            if (Level(1).Length > 0)
            {
                var lod = root.AddComponent<LODGroup>();
                var levels = new List<LOD> { new LOD(module.Lod1, Level(0)) };
                if (Level(2).Length > 0) { levels.Add(new LOD(module.Lod2, Level(1))); levels.Add(new LOD(module.Cull, Level(2))); }
                else levels.Add(new LOD(module.Cull, Level(1)));
                lod.SetLODs(levels.ToArray());
                lod.RecalculateBounds();
            }
            PrefabUtility.SaveAsPrefabAsset(root, module.Prefab);
            Object.DestroyImmediate(root);
        }
    }
}
