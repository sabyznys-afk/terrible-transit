using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// Checks the imported benchmark prefabs against Tools/AssetPipeline/asset_specs.json and writes
    /// Reports/asset_pipeline/benchmarks/unity_validation.json. These checks are about the import; they are not an
    /// art approval.
    /// </summary>
    public static class BenchmarkValidation
    {
        public static readonly List<string> Errors = new List<string>();

        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        public static void Record(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Errors.Add(message);
        }

        /// <summary>Number of failed checks.</summary>
        public static int Validate(IReadOnlyDictionary<string, string> prefabs)
        {
            var specs = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(Repo, "Tools/AssetPipeline/asset_specs.json")))["assets"];
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var assets = new JArray();
            var failed = 0;
            foreach (var pair in prefabs)
            {
                var checks = new JArray();
                void Check(string name, bool ok, string detail)
                {
                    checks.Add(new JObject { ["check"] = name, ["ok"] = ok, ["detail"] = detail });
                    if (!ok) { failed++; Debug.LogWarning($"benchmark check failed: {pair.Key} {name} ({detail})"); }
                }
                try { One(pair.Key, pair.Value, (JObject)specs[pair.Key], Check); }
                catch (Exception e) { Check("validation ran", false, e.GetType().Name + ": " + e.Message); }
                // ties the result to the exact file that was imported
                var source = File.ReadAllBytes(Path.Combine(Repo, (string)specs[pair.Key]["source"]));
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    assets.Add(new JObject { ["asset"] = pair.Key, ["prefab"] = pair.Value,
                        ["sourceSha256"] = BitConverter.ToString(sha.ComputeHash(source)).Replace("-", "").ToLowerInvariant(), ["checks"] = checks });
            }
            var errors = Errors.Distinct().ToArray();
            if (errors.Length > 0) failed++;
            var report = new JObject
            {
                ["unity"] = Application.unityVersion,
                ["renderPipeline"] = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().Name,
                ["colorSpace"] = QualitySettings.activeColorSpace.ToString(),
                ["consoleErrorsDuringImport"] = new JArray(errors),
                ["failedChecks"] = failed,
                ["assets"] = assets
            };
            var dir = Path.Combine(Repo, "Reports/asset_pipeline/benchmarks");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "unity_validation.json"), report.ToString(Formatting.Indented) + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            return failed;
        }

        static long Triangles(Renderer r)
        {
            var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh;
            long n = 0;
            for (var i = 0; i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(i) / 3;
            return n;
        }

        static string[] Names(JToken list) => list == null ? new string[0] : list.Select(t => (string)t).ToArray();

        static void One(string name, string path, JObject spec, Action<string, bool, string> check)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            check("prefab imported", asset != null, path);
            if (asset == null || spec == null) { check("has a spec", spec != null, name); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                var all = go.GetComponentsInChildren<Renderer>(true);
                var lod0Names = Names(spec["lod0"]);
                var lod0 = (lod0Names.Length > 0
                    ? all.Where(r => lod0Names.Contains(r.name))
                    : all.Where(r => { WNProofBuilder.LodBaseName(r.name, out var level); return level == 0 && !r.name.StartsWith("UCX_"); })).ToArray();
                check("LOD0 objects found", lod0.Length > 0 && (lod0Names.Length == 0 || lod0.Length >= lod0Names.Length),
                    $"{lod0.Length} renderers" + (lod0Names.Length > 0 ? " for " + string.Join(",", lod0Names) : ""));
                if (lod0.Length == 0) return;

                var scaled = go.GetComponentsInChildren<Transform>(true)
                    .Where(t => (t.localScale - Vector3.one).magnitude > 0.001f).Select(t => t.name + " " + t.localScale.ToString("F3")).ToArray();
                check("transform scale 1", scaled.Length == 0, scaled.Length == 0 ? "all transforms" : string.Join("; ", scaled.Take(5)));

                var bounds = WNValidation.TightBounds(lod0);
                var size = (JObject)spec["size_m"];
                var tolerance = (float?)spec["size_tolerance"] ?? 0.01f;
                if (size != null && size.HasValues)
                {
                    // Blender x, y (depth), z (up) arrive in Unity as x, z, y
                    var wanted = new Vector3((float?)size["x"] ?? bounds.size.x, (float?)size["z"] ?? bounds.size.y, (float?)size["y"] ?? bounds.size.z);
                    var off = bounds.size - wanted;
                    check("size in metres", Mathf.Max(Mathf.Abs(off.x), Mathf.Max(Mathf.Abs(off.y), Mathf.Abs(off.z))) <= tolerance,
                        $"measured {bounds.size.ToString("F3")} expected {wanted.ToString("F3")} +-{tolerance}");
                }
                var ground = (float?)spec["ground_z"] ?? 0f;
                var groundTolerance = (float?)spec["ground_tolerance"] ?? 0.03f;
                check("stands on its pivot", Mathf.Abs(bounds.min.y - ground) <= groundTolerance, $"lowest point {bounds.min.y:F3}, expected {ground:F3}");
                check("pivot inside footprint", bounds.min.x <= 0f && bounds.max.x >= 0f && bounds.min.z <= 0f && bounds.max.z >= 0f,
                    $"x {bounds.min.x:F2}..{bounds.max.x:F2}, z {bounds.min.z:F2}..{bounds.max.z:F2}");

                Facing(name, go, bounds, check);

                var materials = lod0.SelectMany(r => r.sharedMaterials).ToArray();
                var bad = materials.Count(m => m == null || m.shader == null || !m.shader.isSupported || (m.shader.name != "Universal Render Pipeline/Lit" && !m.shader.name.StartsWith("TerribleTransit/Toybox")));
                var distinct = materials.Where(m => m != null).Distinct().Count();
                check("materials are URP Lit", bad == 0, $"{materials.Length} slots, {bad} missing or wrong");
                var maxMaterials = (int?)spec["max_materials"];
                if (maxMaterials.HasValue) check("material budget", distinct <= maxMaterials.Value, $"{distinct} of {maxMaterials}");

                Lods(go, all, lod0, spec, check);
                Colliders(go, spec, check);

                var animator = go.GetComponentInChildren<Animator>(true);
                if (name == "gertrude")
                    check("humanoid rig", animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman,
                        animator == null || animator.avatar == null ? "no avatar" : animator.avatar.name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Each asset has one thing that shows which way it faces.</summary>
        static void Facing(string name, GameObject go, Bounds bounds, Action<string, bool, string> check)
        {
            Transform Find(string child) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == child);
            if (name == "CityBus14")
            {
                var driver = Find("Station_Driver");
                var door = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Door_"));
                check("faces +Z, doors on +X", driver != null && door != null && driver.position.z > 0f && door.position.x > 0f,
                    driver == null || door == null ? "anchors missing" : $"driver z {driver.position.z:F2}, door x {door.position.x:F2}");
            }
            else if (name == "gertrude")
            {
                var face = Find("face_calm");
                var renderer = face == null ? null : face.GetComponent<Renderer>();
                var z = renderer == null ? 0f : WNValidation.TightBounds(new[] { renderer }).center.z;
                check("faces +Z", renderer != null && z > 0.02f, $"face centre z {z:F3}");
            }
            else if (name == "BM_BusStop")
            {
                var wall = go.GetComponentsInChildren<BoxCollider>(true).OrderByDescending(c => c.bounds.size.x).FirstOrDefault();
                check("open side faces +Z", wall != null && wall.bounds.center.z < 0f, wall == null ? "no colliders" : $"back wall z {wall.bounds.center.z:F2}");
            }
            else check("front details on +Z", bounds.max.z > -bounds.min.z, $"z {bounds.min.z:F2}..{bounds.max.z:F2}");
        }

        static void Lods(GameObject go, Renderer[] all, Renderer[] lod0, JObject spec, Action<string, bool, string> check)
        {
            var budgets = (JObject)spec["max_triangles"];
            var lower = spec["lower_levels"] == null ? new string[0][] : spec["lower_levels"].Select(Names).ToArray();
            var measured = new List<long> { lod0.Sum(Triangles) };
            foreach (var names in lower) measured.Add(all.Where(r => names.Contains(r.name)).Sum(Triangles));
            var group = go.GetComponentInChildren<LODGroup>(true);
            var levels = group == null ? new LOD[0] : group.GetLODs();
            for (var i = 0; i < measured.Count; i++)
            {
                var budget = (long?)budgets?["LOD" + i];
                if (budget.HasValue) check($"LOD{i} triangle budget", measured[i] > 0 && measured[i] <= budget.Value, $"{measured[i]} of {budget}");
            }
            if (lower.Length == 0) return;
            var ordered = levels.Length > 1 && levels.All(l => l.renderers.Length > 0 && l.renderers.All(r => r != null)) &&
                          Enumerable.Range(1, levels.Length - 1).All(i => levels[i].screenRelativeTransitionHeight < levels[i - 1].screenRelativeTransitionHeight);
            check("LOD transitions", ordered, levels.Length == 0 ? "no LODGroup" : string.Join(" > ",
                levels.Select(l => $"{l.screenRelativeTransitionHeight:F2} ({l.renderers.Length})")));
        }

        static void Colliders(GameObject go, JObject spec, Action<string, bool, string> check)
        {
            var wanted = (int?)spec["min_colliders"] ?? 0;
            var colliders = go.GetComponentsInChildren<Collider>(true);
            check("colliders present", colliders.Length >= wanted, $"{colliders.Length}, at least {wanted}");
            if (colliders.Length == 0) return;
            Physics.SyncTransforms();
            var hit = colliders.Count(c => c.Raycast(new Ray(c.bounds.center + Vector3.up * 20f, Vector3.down), out _, 40f));
            check("colliders can be hit", hit == colliders.Length, $"{hit} of {colliders.Length} by a ray from above");
        }

        /// <summary>Validates all discovered Town prefabs against their manifests and all 8 Crew prefabs.</summary>
        public static int ValidateTownAndCrew()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var townArray = new JArray();
            var crewArray = new JArray();
            var failed = 0;

            foreach (var m in TownBuilder.Discover())
            {
                var checks = new JArray();
                void Check(string name, bool ok, string detail)
                {
                    checks.Add(new JObject { ["check"] = name, ["ok"] = ok, ["detail"] = detail });
                    if (!ok) { failed++; Debug.LogWarning($"town check failed: {m.Name} {name} ({detail})"); }
                }

                try
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(m.Prefab);
                    Check("prefab imported", asset != null, m.Prefab);
                    if (asset != null)
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        try
                        {
                            var manifest = JObject.Parse(File.ReadAllText($"{m.Dir}/manifest.json"));
                            var all = go.GetComponentsInChildren<Renderer>(true);
                            var lod0 = all.Where(r => { WNProofBuilder.LodBaseName(r.name, out var lvl); return lvl == 0 && !r.name.StartsWith("UCX_"); }).ToArray();
                            Check("LOD0 found", lod0.Length > 0, $"{lod0.Length} renderers");
                            if (lod0.Length > 0)
                            {
                                var scaled = go.GetComponentsInChildren<Transform>(true)
                                    .Where(t => (t.localScale - Vector3.one).magnitude > 0.001f).ToArray();
                                Check("transform scale 1", scaled.Length == 0, $"{scaled.Length} non-unit");

                                var bounds = WNValidation.TightBounds(lod0);
                                var expectedGround = (float?)manifest["bounds_zup_m"]?["min"]?[2] ?? 0f;
                                Check("stands on pivot", Mathf.Abs(bounds.min.y - expectedGround) <= 0.05f, $"min.y {bounds.min.y:F3} vs {expectedGround:F3}");

                                var mats = lod0.SelectMany(r => r.sharedMaterials).ToArray();
                                var badMats = mats.Count(mat => mat == null || mat.shader == null || !mat.shader.isSupported ||
                                    (mat.shader.name != "Universal Render Pipeline/Lit" && !mat.shader.name.StartsWith("TerribleTransit/Toybox")));
                                Check("materials valid", badMats == 0, $"{mats.Length} slots, {badMats} invalid");

                                var tris = lod0.Sum(Triangles);
                                var maxTris = (long?)manifest["triangles"]?["LOD0"];
                                if (maxTris.HasValue)
                                    Check("LOD0 triangles match", tris > 0 && tris <= maxTris.Value + 4, $"{tris} vs manifest {maxTris.Value}");

                                var lodGroup = go.GetComponentInChildren<LODGroup>(true);
                                var levels = lodGroup == null ? new LOD[0] : lodGroup.GetLODs();
                                var hasLod1 = manifest["triangles"]?["LOD1"] != null;
                                if (hasLod1)
                                {
                                    var ordered = levels.Length > 1 && levels.All(l => l.renderers.Length > 0 && l.renderers.All(r => r != null)) &&
                                                  Enumerable.Range(1, levels.Length - 1).All(i => levels[i].screenRelativeTransitionHeight < levels[i - 1].screenRelativeTransitionHeight);
                                    Check("LOD transitions", ordered, levels.Length == 0 ? "no LODGroup" : $"{levels.Length} levels");
                                }

                                var minColliders = (int?)manifest["colliders"] ?? 0;
                                var colliders = go.GetComponentsInChildren<Collider>(true);
                                Check("colliders present", colliders.Length >= minColliders, $"{colliders.Length} >= {minColliders}");
                            }
                        }
                        finally { Object.DestroyImmediate(go); }
                    }
                }
                catch (Exception e) { Check("validation ran", false, e.GetType().Name + ": " + e.Message); }
                townArray.Add(new JObject { ["asset"] = m.Name, ["prefab"] = m.Prefab, ["checks"] = checks });
            }

            foreach (var name in PassengerBuilder.CrewNames)
            {
                var prefab = $"{PassengerBuilder.CrewPrefabs}/{name}.prefab";
                var checks = new JArray();
                void Check(string cName, bool ok, string detail)
                {
                    checks.Add(new JObject { ["check"] = cName, ["ok"] = ok, ["detail"] = detail });
                    if (!ok) { failed++; Debug.LogWarning($"crew check failed: {name} {cName} ({detail})"); }
                }

                try
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
                    Check("prefab imported", asset != null, prefab);
                    if (asset != null)
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        try
                        {
                            var anim = go.GetComponentInChildren<Animator>(true);
                            Check("humanoid rig", anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman,
                                anim?.avatar != null ? anim.avatar.name : "no avatar");
                            var all = go.GetComponentsInChildren<Renderer>(true);
                            var lod0 = all.Where(r => { WNProofBuilder.LodBaseName(r.name, out var lvl); return lvl == 0; }).ToArray();
                            Check("LOD0 found", lod0.Length > 0, $"{lod0.Length} renderers");
                            if (lod0.Length > 0)
                            {
                                var bounds = WNValidation.TightBounds(lod0);
                                Check("stands on pivot", Mathf.Abs(bounds.min.y) <= 0.04f, $"min.y {bounds.min.y:F3}");
                                Check("height realistic", bounds.size.y >= 1.2f && bounds.size.y <= 2.2f, $"height {bounds.size.y:F2} m");
                                var mats = lod0.SelectMany(r => r.sharedMaterials).ToArray();
                                var badMats = mats.Count(mat => mat == null || mat.shader == null || !mat.shader.isSupported ||
                                    (mat.shader.name != "Universal Render Pipeline/Lit" && !mat.shader.name.StartsWith("TerribleTransit/Toybox")));
                                Check("materials valid", badMats == 0, $"{mats.Length} slots, {badMats} invalid");
                            }
                        }
                        finally { Object.DestroyImmediate(go); }
                    }
                }
                catch (Exception e) { Check("validation ran", false, e.GetType().Name + ": " + e.Message); }
                crewArray.Add(new JObject { ["asset"] = name, ["prefab"] = prefab, ["checks"] = checks });
            }

            var report = new JObject
            {
                ["unity"] = Application.unityVersion,
                ["townCount"] = townArray.Count,
                ["crewCount"] = crewArray.Count,
                ["failedChecks"] = failed,
                ["town"] = townArray,
                ["crew"] = crewArray
            };
            var dir = Path.Combine(Repo, "Reports/asset_pipeline/benchmarks");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "town_crew_validation.json"), report.ToString(Formatting.Indented) + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            return failed;
        }
    }
}
