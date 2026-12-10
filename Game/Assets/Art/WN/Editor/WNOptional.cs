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
    /// <summary>Rocks and Potemkin slices. Each is included only when its manifest.json exists.</summary>
    public static class WNOptional
    {
        const string RockDir = WNProofBuilder.Root + "/Rocks";
        const string PotemkinDir = WNProofBuilder.Root + "/Potemkin";
        const string PotemkinPrefab = WNProofBuilder.Root + "/Prefabs/WN_PotemkinCorner.prefab";
        static readonly Vector3 PotemkinPosition = new Vector3(0f, 0f, 72f);

        static JObject Manifest(string dir) =>
            File.Exists(dir + "/manifest.json") ? WNProofBuilder.ReadJson(dir + "/manifest.json") : null;

        static string RockPrefab(string name) => $"{WNProofBuilder.Root}/Prefabs/Rocks/{name}.prefab";

        // ---------------------------------------------------------------- textures

        static Texture2D ImportTexture(string path, TextureImporterType type, bool srgb)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing texture: " + path);
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Repacks an ORM map into the URP Lit layout: R metallic, G occlusion, A smoothness.</summary>
        static Texture2D UrpMask(string ormPath, string outPath, bool hasOcclusion)
        {
            var orm = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            orm.LoadImage(File.ReadAllBytes(ormPath));
            var pixels = orm.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                pixels[i] = new Color32(p.b, hasOcclusion ? p.r : (byte)255, 0, (byte)(255 - p.g));
            }
            var mask = new Texture2D(orm.width, orm.height, TextureFormat.RGBA32, false, true);
            mask.SetPixels32(pixels);
            File.WriteAllBytes(outPath, mask.EncodeToPNG());
            Object.DestroyImmediate(orm);
            Object.DestroyImmediate(mask);
            AssetDatabase.ImportAsset(outPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outPath);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static Material TexturedMaterial(string folder, string name, Texture2D baseMap, Texture2D normal, Texture2D mask)
        {
            var mat = WNProofBuilder.GetOrCreateMaterial(folder, name, new WNProofBuilder.MatSpec
            {
                Srgb = Color.white, Smoothness = 1f, BaseMap = baseMap, NormalMap = normal, Emission = Color.black
            });
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_OcclusionMap", mask);
            mat.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- prefabs

        public static void BuildPrefabs()
        {
            var rocks = Manifest(RockDir);
            if (rocks != null)
            {
                WNProofBuilder.EnsureFolder(WNProofBuilder.Root + "/Prefabs/Rocks");
                var folder = WNProofBuilder.Root + "/Materials/Rocks";
                WNProofBuilder.EnsureFolder(folder);
                foreach (var variant in rocks["variants"])
                {
                    var name = (string)variant["name"];
                    var materials = new Dictionary<string, Material>();
                    foreach (var lod in variant["lods"])
                    {
                        var material = (string)lod["material"];
                        var t = lod["textures"];
                        materials[material] = TexturedMaterial(folder, material,
                            ImportTexture($"{RockDir}/{(string)t["baseColour"]}", TextureImporterType.Default, true),
                            ImportTexture($"{RockDir}/{(string)t["normal"]}", TextureImporterType.NormalMap, false),
                            UrpMask($"{RockDir}/{(string)t["orm"]}", $"{folder}/{material}_Mask.png", true));
                    }
                    var fbx = $"{RockDir}/{(string)variant["fbx"]}";
                    WNProofBuilder.ConfigureModel(fbx);
                    Remap(fbx, materials);

                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                    var renderers = instance.GetComponentsInChildren<MeshRenderer>().OrderBy(r => r.name).ToArray();
                    // Decimation can lift a lower level off the ground (boulder LOD2: about 6.7 cm).
                    // Drop each level to the LOD0 base so nothing floats when the LOD switches.
                    var baseY = WNValidation.TightBounds(renderers.Take(1)).min.y;
                    foreach (var r in renderers.Skip(1))
                    {
                        var lift = WNValidation.TightBounds(new Renderer[] { r }).min.y - baseY;
                        if (Mathf.Abs(lift) > 0.005f) r.transform.position += Vector3.down * lift;
                    }
                    var group = instance.GetComponent<LODGroup>();
                    if (group == null) group = instance.AddComponent<LODGroup>();
                    var heights = new[] { 0.3f, 0.1f, 0.01f };
                    group.SetLODs(renderers.Select((r, i) => new LOD(heights[Mathf.Min(i, 2)], new Renderer[] { r })).ToArray());
                    group.RecalculateBounds();
                    var hull = renderers.Last().GetComponent<MeshFilter>();
                    var collider = hull.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = hull.sharedMesh;
                    collider.convex = true;
                    PrefabUtility.SaveAsPrefabAsset(instance, RockPrefab(name));
                    Object.DestroyImmediate(instance);
                }
            }

            var potemkin = Manifest(PotemkinDir);
            if (potemkin != null)
            {
                var folder = WNProofBuilder.Root + "/Materials/Potemkin";
                WNProofBuilder.EnsureFolder(folder);
                var mesh = $"{PotemkinDir}/{(string)potemkin["mesh"]}";
                var mat = TexturedMaterial(folder, "M_PotemkinCorner",
                    ImportTexture($"{PotemkinDir}/{(string)potemkin["base_color"]}", TextureImporterType.Default, true),
                    ImportTexture($"{PotemkinDir}/{(string)potemkin["normal"]}", TextureImporterType.NormalMap, false),
                    UrpMask($"{PotemkinDir}/{(string)potemkin["orm"]}", folder + "/M_PotemkinCorner_Mask.png",
                        (string)potemkin["orm_channels"]?["r"] == "ambient occlusion"));
                WNProofBuilder.ConfigureModel(mesh);
                var names = AssetDatabase.LoadAllAssetsAtPath(mesh).OfType<Material>().Select(m => m.name)
                    .Concat(((ModelImporter)AssetImporter.GetAtPath(mesh)).GetExternalObjectMap().Keys.Select(k => k.name));
                Remap(mesh, names.Distinct().ToDictionary(n => n, n => mat));
                // A single-node FBX keeps its axis rotation on its root, so it needs a wrapper to be placed by position.
                var root = new GameObject("WN_PotemkinCorner");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(mesh));
                instance.transform.SetParent(root.transform, false);
                PrefabUtility.SaveAsPrefabAsset(root, PotemkinPrefab);
                Object.DestroyImmediate(root);
            }
        }

        static void Remap(string fbx, Dictionary<string, Material> materials)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            foreach (var kv in materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            AssetDatabase.WriteImportSettingsIfDirty(fbx);
            importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- street scene

        public static void PopulateStreet(JObject layout)
        {
            var rocks = Manifest(RockDir);
            if (rocks != null && layout["rockZones"] != null)
            {
                var parent = new GameObject("Rocks").transform;
                var variants = rocks["variants"].ToArray();
                var random = new System.Random(30);
                float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
                var index = 0;
                foreach (var zone in layout["rockZones"])
                {
                    float xMin = (float)zone["xMin"], xMax = (float)zone["xMax"], zMin = (float)zone["zMin"], zMax = (float)zone["zMax"];
                    const int count = 10;
                    for (var i = 0; i < count; i++)
                    {
                        var variant = variants[index++ % variants.Length];
                        var size = variant["sizeMetres"];
                        var radius = 0.5f * Mathf.Max((float)size["width"], (float)size["depth"]);
                        var margin = Mathf.Min(radius, 0.45f * (xMax - xMin));
                        var z = zMin + (i + Next(0.2f, 0.8f)) * (zMax - zMin) / count;
                        WNProofBuilder.Spawn(RockPrefab((string)variant["name"]),
                            new Vector3(Next(xMin + margin, xMax - margin), (float)zone["y"], z), Next(0f, 360f), parent);
                    }
                }
            }
            if (Manifest(PotemkinDir) != null)
                WNProofBuilder.Spawn(PotemkinPrefab, PotemkinPosition, 0f, name: "PotemkinCorner");
        }

        // ---------------------------------------------------------------- validation and screenshots

        public static void Validate(JObject report, Action<string, bool, string> check)
        {
            var rocks = Manifest(RockDir);
            if (rocks == null) report["rocks"] = "not present (no manifest.json): not validated";
            else
            {
                var result = new JObject();
                report["rocks"] = result;
                foreach (var variant in rocks["variants"])
                {
                    var name = (string)variant["name"];
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RockPrefab(name)));
                    var renderers = go.GetComponentsInChildren<MeshRenderer>().OrderBy(r => r.name).ToArray();
                    var triangles = renderers.Select(r => (long)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3).ToArray();
                    var bounds = WNValidation.TightBounds(renderers.Take(1));
                    var size = variant["sizeMetres"];
                    var expected = new Vector3((float)size["width"], (float)size["height"], (float)size["depth"]);
                    var materials = renderers.SelectMany(r => r.sharedMaterials).ToArray();
                    var textured = materials.All(m => m != null && m.shader.name == "Universal Render Pipeline/Lit" &&
                        m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null);
                    result[name] = new JObject
                    {
                        ["renderers"] = renderers.Length,
                        ["triangles"] = new JArray(triangles),
                        ["boundsSize"] = new JArray(bounds.size.x, bounds.size.y, bounds.size.z),
                        ["expectedSize"] = new JArray(expected.x, expected.y, expected.z),
                        ["boundsMinY"] = bounds.min.y,
                        ["lodBaseYAfterFix"] = new JArray(renderers.Select(r => WNValidation.TightBounds(new Renderer[] { r }).min.y)),
                        ["lodGroups"] = go.GetComponentsInChildren<LODGroup>().Length,
                        ["convexMeshColliders"] = go.GetComponentsInChildren<MeshCollider>().Count(c => c.convex),
                        ["texturedUrpMaterials"] = textured
                    };
                    var expectedTris = variant["lods"].Select(l => (long)l["triangles"]).ToArray();
                    check(name + " triangles", triangles.SequenceEqual(expectedTris), $"{string.Join("/", triangles)} vs {string.Join("/", expectedTris)}");
                    var d = bounds.size - expected;
                    check(name + " size", Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)) < 0.02f, $"{bounds.size:F3} vs {expected:F3}");
                    check(name + " pivot at base", Mathf.Abs(bounds.min.y) < 0.02f, $"min y {bounds.min.y:F3}");
                    check(name + " textured URP Lit", textured, "");
                    check(name + " every LOD on the ground", renderers.All(r => Mathf.Abs(WNValidation.TightBounds(new Renderer[] { r }).min.y) < 0.02f), "");
                    check(name + " LODGroup and convex collider", go.GetComponentsInChildren<LODGroup>().Length == 1 &&
                        go.GetComponentsInChildren<MeshCollider>().Count(c => c.convex) == 1, "");
                    Object.DestroyImmediate(go);
                }
            }

            var potemkin = Manifest(PotemkinDir);
            if (potemkin == null) report["potemkin"] = "not present (no manifest.json): not validated";
            else
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PotemkinPrefab));
                var m = WNValidation.Measure(go);
                report["potemkin"] = m;
                check("potemkin materials URP Lit", (int)m["badMaterials"] == 0, $"{m["badMaterials"]} bad");
                var uv = go.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh.uv.Length == f.sharedMesh.vertexCount);
                check("potemkin meshes have UVs", uv, "");
                var source = Path.Combine(WNValidation.ReportDir, "../potemkin/validation.json");
                if (File.Exists(source))
                {
                    var geometry = JObject.Parse(File.ReadAllText(source))["geometry"];
                    var s = geometry["fbx_bounds_m_zup"]["size"];
                    var expected = new Vector3((float)s[0], (float)s[2], (float)s[1]);
                    var actual = new Vector3((float)m["boundsSize"][0], (float)m["boundsSize"][1], (float)m["boundsSize"][2]);
                    var d = actual - expected;
                    m["expectedSize"] = new JArray(expected.x, expected.y, expected.z);
                    check("potemkin size", Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)) < 0.02f, $"{actual:F3} vs {expected:F3}");
                    check("potemkin triangles", (long)m["trianglesLod0"] == (long)geometry["fbx_triangles"], $"{m["trianglesLod0"]} vs {geometry["fbx_triangles"]}");
                }
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Called after the street screenshots, with the street scene still open.</summary>
        public static void Screenshots()
        {
            var rock = GameObject.Find("Rocks");
            if (rock != null && rock.transform.childCount > 0)
            {
                var p = rock.transform.GetChild(1).position;
                WNScreenshots.Shot("street_rocks", p + new Vector3(-2.6f, 1.7f, -3.2f), p + new Vector3(0f, 0.2f, 0.6f), 50f);
            }
            var corner = GameObject.Find("PotemkinCorner");
            if (corner == null) return;
            var bounds = WNValidation.TightBounds(corner.GetComponentsInChildren<Renderer>());
            var distance = bounds.size.magnitude * 1.1f;
            WNScreenshots.Shot("potemkin_corner",
                bounds.center + new Vector3(-0.7f, 0.55f, -0.75f).normalized * distance, bounds.center, 45f);
        }
    }
}
