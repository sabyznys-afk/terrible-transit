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
    /// <summary>Measures the imported assets and writes Reports/asset_pipeline/unity/validation.json.</summary>
    public static class WNValidation
    {
        static JObject _report;
        static JArray _checks;

        public static string ReportDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/asset_pipeline/unity"));

        static void Check(string name, bool ok, string detail)
        {
            _checks.Add(new JObject { ["name"] = name, ["ok"] = ok, ["detail"] = detail });
            if (!ok) Debug.LogWarning($"WN check failed: {name} ({detail})");
        }

        static double R(float v) => Math.Round(v, 4);
        static JArray V(Vector3 v) => new JArray(R(v.x), R(v.y), R(v.z));

        public static int Validate()
        {
            _checks = new JArray();
            _report = new JObject
            {
                ["unity"] = Application.unityVersion,
                ["renderPipeline"] = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().Name,
                ["colorSpace"] = QualitySettings.activeColorSpace.ToString(),
                ["checks"] = _checks
            };
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ValidateBus();
            ValidatePassenger();
            ValidateStreet();
            WNOptional.Validate(_report, Check);
            ValidateScenes();
            WriteReport();
            return _checks.Count(c => !(bool)c["ok"]);
        }

        public static void WriteReport()
        {
            _report["failedChecks"] = _checks.Count(c => !(bool)c["ok"]);
            _report["consoleErrors"] = new JArray(WNProofBuilder.ConsoleErrors.Distinct());
            _report["consoleWarnings"] = new JArray(WNProofBuilder.ConsoleWarnings.Distinct()
                .Where(w => !w.StartsWith("WN check failed")));
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "validation.json"), _report.ToString(Formatting.Indented) + "\n");
        }

        // ---------------------------------------------------------------- measuring

        public static IEnumerable<Vector3> WorldVertices(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr)
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var matrix = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                var result = baked.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                Object.DestroyImmediate(baked);
                return result;
            }
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            return mesh.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
        }

        public static Bounds TightBounds(IEnumerable<Renderer> renderers)
        {
            var first = true;
            var bounds = new Bounds();
            foreach (var r in renderers)
            foreach (var v in WorldVertices(r))
            {
                if (first) { bounds = new Bounds(v, Vector3.zero); first = false; }
                else bounds.Encapsulate(v);
            }
            return bounds;
        }

        static Mesh MeshOf(Renderer r) =>
            r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;

        static long Triangles(Mesh m)
        {
            long n = 0;
            for (var i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return n;
        }

        static bool BadMaterial(Material m) =>
            m == null || m.shader == null || !m.shader.isSupported || m.shader.name != "Universal Render Pipeline/Lit";

        public static JObject Measure(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            var lod0 = renderers.Where(r => { WNProofBuilder.LodBaseName(r.name, out var l); return l == 0; }).ToArray();
            var triangles = new long[3];
            foreach (var r in renderers)
            {
                WNProofBuilder.LodBaseName(r.name, out var level);
                triangles[level] += Triangles(MeshOf(r));
            }
            var colliders = go.GetComponentsInChildren<MeshCollider>(true);
            var materials = renderers.SelectMany(r => r.sharedMaterials).ToArray();
            var bounds = TightBounds(lod0);
            var result = new JObject
            {
                ["renderers"] = renderers.Length,
                ["uniqueMeshes"] = renderers.Select(MeshOf).Distinct().Count(),
                ["trianglesLod0"] = triangles[0],
                ["boundsMin"] = V(bounds.min),
                ["boundsSize"] = V(bounds.size),
                ["convexMeshColliders"] = colliders.Count(c => c.convex && c.sharedMesh != null),
                ["colliderTriangles"] = colliders.Sum(c => Triangles(c.sharedMesh)),
                ["lodGroups"] = go.GetComponentsInChildren<LODGroup>(true).Length,
                ["materials"] = new JArray(materials.Where(m => m != null).Select(m => m.name).Distinct().OrderBy(n => n)),
                ["badMaterials"] = materials.Count(BadMaterial)
            };
            if (triangles[1] > 0) { result["trianglesLod1"] = triangles[1]; result["trianglesLod2"] = triangles[2]; }
            return result;
        }

        static void CheckSize(string name, JObject measured, Vector3 expected, float tolerance)
        {
            var s = measured["boundsSize"];
            var actual = new Vector3((float)s[0], (float)s[1], (float)s[2]);
            measured["expectedSize"] = V(expected);
            var d = actual - expected;
            var worst = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
            Check(name + " size", worst <= tolerance, $"measured {actual:F3}, expected {expected:F3}, worst delta {worst:F4} m");
        }

        static GameObject Instantiate(string path) =>
            (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));

        // ---------------------------------------------------------------- bus

        static void ValidateBus()
        {
            var manifest = WNProofBuilder.ReadJson(WNProofBuilder.Root + "/Bus/manifest.json");
            var bus = Instantiate(WNProofBuilder.BusPrefab);
            var m = Measure(bus);
            _report["bus"] = m;

            var size = manifest["bounds_m_zup"]["size"];
            CheckSize("bus", m, new Vector3((float)size[0], (float)size[2], (float)size[1]), 0.02f);
            var tris = manifest["triangles"];
            foreach (var (key, field) in new[] { ("LOD0", "trianglesLod0"), ("LOD1", "trianglesLod1"), ("LOD2", "trianglesLod2") })
            {
                var expected = (long)tris[key];
                var actual = (long?)m[field] ?? 0;
                // LOD levels in the LODGroup count only nodes carrying that suffix.
                Check("bus triangles " + key, Math.Abs(actual - expected) <= Math.Max(20, expected / 200), $"{actual} vs {expected}");
            }
            var ucx = ((JArray)manifest["ucx_nodes"]).Count;
            Check("bus convex colliders", (int)m["convexMeshColliders"] == ucx, $"{m["convexMeshColliders"]} vs {ucx} UCX nodes");
            Check("bus colliders have no renderer", bus.GetComponentsInChildren<MeshCollider>().All(c => c.GetComponent<Renderer>() == null), "");
            Check("bus materials URP Lit", (int)m["badMaterials"] == 0, $"{m["badMaterials"]} bad");

            var group = bus.GetComponent<LODGroup>();
            var lods = group != null ? group.GetLODs() : new LOD[0];
            m["lodLevelRenderers"] = new JArray(lods.Select(l => l.renderers.Count(r => r != null)));
            m["lodTransitionHeights"] = new JArray(lods.Select(l => R(l.screenRelativeTransitionHeight)));
            Check("bus LODGroup", lods.Length == 3 && lods.All(l => l.renderers.Length == lods[0].renderers.Length),
                string.Join("/", lods.Select(l => l.renderers.Length)));

            Vector3 Centre(string prefix)
            {
                var rs = bus.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith(prefix) && !r.name.Contains("_LOD")).ToArray();
                return rs.Length == 0 ? Vector3.zero : TightBounds(rs).center;
            }
            var front = Centre("bumper_front");
            var rear = Centre("bumper_rear");
            var door = Centre("door_front");
            var wheel = Centre("steering_wheel");
            m["axisProbe"] = new JObject { ["bumperFront"] = V(front), ["bumperRear"] = V(rear), ["doorFront"] = V(door), ["steeringWheel"] = V(wheel) };
            Check("bus front is +Z", front.z > 5f && rear.z < -5f, $"front z {front.z:F2}, rear z {rear.z:F2}");
            Check("bus doors on +X (right-hand traffic kerb)", door.x > 1f, $"door x {door.x:F2}");
            Check("bus driver on -X", wheel.x < -0.2f, $"steering wheel x {wheel.x:F2}");
            Object.DestroyImmediate(bus);
        }

        // ---------------------------------------------------------------- passenger

        static void ValidatePassenger()
        {
            var expected = WNProofBuilder.ReadJson(WNProofBuilder.Root + "/Passenger/manifest.json")["expected"];
            var go = Instantiate(WNProofBuilder.PassengerPrefab);
            var m = Measure(go);
            _report["passenger"] = m;

            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator = go.GetComponent<Animator>();
            var mesh = smr.sharedMesh;
            var weights = mesh.boneWeights;
            var unweighted = weights.Count(w => w.weight0 + w.weight1 + w.weight2 + w.weight3 < 0.99f);
            var bones = go.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            var height = (float)m["boundsSize"][1];

            m["skinnedMesh"] = smr.name;
            m["vertices"] = mesh.vertexCount;
            m["materialSlots"] = new JArray(smr.sharedMaterials.Select(x => x.name));
            m["skinBones"] = smr.bones.Length;
            m["rootBone"] = smr.rootBone != null ? smr.rootBone.name : null;
            m["bindPoses"] = mesh.bindposes.Length;
            m["underweightedVertices"] = unweighted;
            m["avatar"] = new JObject
            {
                ["present"] = animator.avatar != null,
                ["valid"] = animator.avatar != null && animator.avatar.isValid,
                ["human"] = animator.avatar != null && animator.avatar.isHuman
            };

            Check("passenger triangles", (long)m["trianglesLod0"] == (long)expected["triangles"], $"{m["trianglesLod0"]} vs {expected["triangles"]}");
            Check("passenger height", Mathf.Abs(height - (float)expected["height_m"]) < 0.02f, $"{height:F3} vs {expected["height_m"]}");
            Check("passenger feet on ground", Mathf.Abs((float)m["boundsMin"][1]) < 0.02f, $"min y {m["boundsMin"][1]}");
            Check("passenger skinned mesh name", smr.name == (string)expected["skinned_mesh"], smr.name);
            Check("passenger avatar valid (Generic)", animator.avatar != null && animator.avatar.isValid, "");
            Check("passenger all vertices weighted", unweighted == 0, $"{unweighted} underweighted");
            Check("passenger bone transforms", smr.bones.All(b => b != null), $"{smr.bones.Length} skin bones, manifest bone_count {expected["bone_count"]}");
            Check("passenger root bone present", bones.Contains((string)expected["root_bone"]), (string)expected["root_bone"]);
            Check("passenger materials URP Lit", (int)m["badMaterials"] == 0, $"{m["badMaterials"]} bad");

            var eyes = Array.FindIndex(smr.sharedMaterials, x => x.name == "eyes");
            var backpack = Array.FindIndex(smr.sharedMaterials, x => x.name == "backpack");
            var vertices = WorldVertices(smr).ToArray();
            float MeanZ(int submesh) => mesh.GetIndices(submesh).Average(i => vertices[i].z);
            var facing = eyes >= 0 && backpack >= 0 && MeanZ(eyes) > 0.03f && MeanZ(backpack) < -0.03f;
            Check("passenger faces +Z", facing, eyes >= 0 && backpack >= 0 ? $"eyes z {MeanZ(eyes):F3}, backpack z {MeanZ(backpack):F3}" : "slots missing");

            var clips = AssetDatabase.LoadAllAssetsAtPath(WNProofBuilder.PassengerFbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).ToArray();
            m["clips"] = new JArray(clips.Select(c => new JObject
            {
                ["name"] = c.name, ["length_s"] = R(c.length), ["fps"] = R(c.frameRate), ["loop"] = c.isLooping,
                ["curveBindings"] = AnimationUtility.GetCurveBindings(c).Length
            }));
            foreach (var name in new[] { "walk", "idle" })
            {
                var clip = clips.FirstOrDefault(c => c.name == name);
                var length = (float)expected["clips"][name]["length_s"];
                Check("passenger clip " + name, clip != null && Mathf.Abs(clip.length - length) < 0.05f && clip.isLooping,
                    clip == null ? "missing" : $"{clip.length:F4} s vs {length} s, loop {clip.isLooping}");
            }
            Object.DestroyImmediate(go);
            m["humanoidTrial"] = TryHumanoid();
        }

        /// <summary>Informational only: imports a temporary copy as Humanoid with Unity's automatic mapping.</summary>
        static JObject TryHumanoid()
        {
            const string temp = WNProofBuilder.Root + "/_HumanoidTrial";
            var logs = new List<string>();
            void Log(string message, string stack, LogType type) { if (type != LogType.Log) logs.Add(type + ": " + message); }
            // These messages belong to the trial, not to the delivered asset.
            var errors = WNProofBuilder.ConsoleErrors.Count;
            var warnings = WNProofBuilder.ConsoleWarnings.Count;
            Application.logMessageReceived += Log;
            try
            {
                WNProofBuilder.EnsureFolder(temp);
                var path = temp + "/passenger_humanoid.fbx";
                AssetDatabase.CopyAsset(WNProofBuilder.PassengerFbx, path);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                return new JObject
                {
                    ["avatarCreated"] = avatar != null,
                    ["valid"] = avatar != null && avatar.isValid,
                    ["human"] = avatar != null && avatar.isHuman,
                    ["messages"] = new JArray(logs.Distinct()),
                    ["note"] = "automatic mapping only; retargeting quality not tested"
                };
            }
            finally
            {
                AssetDatabase.DeleteAsset(temp);
                Application.logMessageReceived -= Log;
                Trim(WNProofBuilder.ConsoleErrors, errors);
                Trim(WNProofBuilder.ConsoleWarnings, warnings);
            }
        }

        static void Trim(List<string> list, int count)
        {
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
        }

        // ---------------------------------------------------------------- street

        static void ValidateStreet()
        {
            var manifest = WNProofBuilder.ReadJson(WNProofBuilder.Root + "/Street/manifest.json");
            var modules = new JObject();
            _report["streetModules"] = modules;
            foreach (var asset in manifest["assets"])
            {
                var name = Path.GetFileNameWithoutExtension((string)asset["file"]);
                var go = Instantiate($"{WNProofBuilder.StreetPrefabDir}/{name}.prefab");
                var m = Measure(go);
                modules[name] = m;
                var s = asset["size_unity_xyz_m"];
                CheckSize(name, m, new Vector3((float)s[0], (float)s[1], (float)s[2]), 0.02f);
                Check(name + " triangles", (long)m["trianglesLod0"] == (long)asset["tris"], $"{m["trianglesLod0"]} vs {asset["tris"]}");
                Check(name + " colliders", (int)m["convexMeshColliders"] == (int)asset["ucx_hulls"], $"{m["convexMeshColliders"]} vs {asset["ucx_hulls"]}");
                Check(name + " materials URP Lit", (int)m["badMaterials"] == 0, $"{m["badMaterials"]} bad");
                Object.DestroyImmediate(go);
            }
            ValidateStreetAxes(modules);
        }

        /// <summary>Checks the layout.json axis mapping on single placed modules.</summary>
        static void ValidateStreetAxes(JObject modules)
        {
            var layout = WNProofBuilder.ReadJson(WNProofBuilder.Root + "/Street/layout.json");
            var probes = new JObject();
            _report["streetAxisProbes"] = probes;

            // For the first placement of a module on the +x side, compare where one material sits against another.
            void Probe(string module, string material, string reference, Func<Vector3, bool> ok, string meaning)
            {
                var p = layout["placements"].First(x => (string)x["asset"] == module + ".fbx" && (float)x["position"]["x"] > 0);
                var pos = p["position"];
                var go = WNProofBuilder.Spawn($"{WNProofBuilder.StreetPrefabDir}/{module}.prefab",
                    new Vector3((float)pos["x"], (float)pos["y"], (float)pos["z"]), (float)p["yaw"]);
                var target = MaterialCentre(go, material);
                var other = reference == null ? TightBounds(go.GetComponentsInChildren<Renderer>().Where(r => r.enabled)).center
                    : MaterialCentre(go, reference);
                var delta = target - other;
                probes[module] = new JObject { ["material"] = material, ["relativeTo"] = reference ?? "module centre", ["delta"] = V(delta) };
                Check($"street axis: {meaning}", ok(delta), $"{module} {material} delta {delta:F3}");
                Object.DestroyImmediate(go);
            }

            Probe("pavement_kerb", "tt_kerbstone", "tt_paving", d => d.x < -0.5f, "kerb stone is on the road side");
            ProbeStopFlag(layout, probes);
            Probe("road_sign", "tt_paint_red", "tt_metal_grey", d => d.z < -0.005f, "road sign face looks at oncoming traffic (-Z)");
            Probe("bus_shelter", "tt_shelter_glass", null, d => d.x > 0.05f, "shelter back wall is away from the road");
            Probe("street_lamp", "tt_lamp_lens", "tt_metal_dark", d => d.x < -0.3f, "lamp head reaches over the road");
            Probe("building_shop", "tt_window_glass", null, d => d.x < -1f, "shop front faces the road");
        }

        /// <summary>The BUS flag is lettered on both sides, so its faces must look up and down the street (+-Z).</summary>
        static void ProbeStopFlag(JObject layout, JObject probes)
        {
            var p = layout["placements"].First(x => (string)x["asset"] == "bus_stop_sign.fbx");
            var go = WNProofBuilder.Spawn($"{WNProofBuilder.StreetPrefabDir}/bus_stop_sign.prefab", Vector3.zero, (float)p["yaw"]);
            var flag = MaterialPoints(go, "tt_paint_red");
            var letters = MaterialPoints(go, "tt_paint_white").Where(v => v.y > 2.7f).ToArray();
            var ok = flag.Length > 0 && letters.Length > 0;
            var detail = "materials missing";
            if (ok)
            {
                float width = flag.Max(v => v.x) - flag.Min(v => v.x), depth = flag.Max(v => v.z) - flag.Min(v => v.z);
                float front = flag.Min(v => v.z) - letters.Min(v => v.z), back = letters.Max(v => v.z) - flag.Max(v => v.z);
                ok = width > 5f * depth && front > 0.003f && back > 0.003f;
                detail = $"flag width {width:F3} depth {depth:F3}, lettering proud {front:F4} on -Z and {back:F4} on +Z";
            }
            probes["bus_stop_sign"] = detail;
            Check("street axis: stop flag lettered towards both traffic directions (+-Z)", ok, detail);
            Object.DestroyImmediate(go);
        }

        static Vector3[] MaterialPoints(GameObject go, string material)
        {
            var points = new List<Vector3>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled))
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var world = WorldVertices(r).ToArray();
                for (var i = 0; i < mesh.subMeshCount && i < r.sharedMaterials.Length; i++)
                    if (r.sharedMaterials[i].name == material)
                        points.AddRange(mesh.GetIndices(i).Select(index => world[index]));
            }
            return points.ToArray();
        }

        static Vector3 MaterialCentre(GameObject go, string material)
        {
            var points = MaterialPoints(go, material);
            if (points.Length == 0) Debug.LogWarning($"WN probe: no '{material}' on {go.name}");
            return points.Length == 0 ? Vector3.zero : points.Aggregate(Vector3.zero, (sum, v) => sum + v) / points.Length;
        }

        // ---------------------------------------------------------------- scenes

        static void ValidateScenes()
        {
            var scenes = new JObject();
            _report["scenes"] = scenes;
            foreach (var path in new[] { WNProofBuilder.BusScene, WNProofBuilder.PassengerScene, WNProofBuilder.StreetScene })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).ToArray();
                var renderers = all.SelectMany(t => t.GetComponents<Renderer>()).ToArray();
                var missing = all.Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                var bad = renderers.Where(r => r.enabled).SelectMany(r => r.sharedMaterials).Count(BadMaterial);
                var name = Path.GetFileNameWithoutExtension(path);
                scenes[name] = new JObject
                {
                    ["gameObjects"] = all.Length,
                    ["renderers"] = renderers.Count(r => r.enabled),
                    ["colliders"] = all.Sum(t => t.GetComponents<Collider>().Length),
                    ["lodGroups"] = all.Count(t => t.GetComponent<LODGroup>() != null),
                    ["animators"] = all.Count(t => t.GetComponent<Animator>() != null),
                    ["missingScripts"] = missing,
                    ["badMaterials"] = bad
                };
                Check(name + " no missing scripts or bad materials", missing == 0 && bad == 0, $"missing {missing}, bad {bad}");

                if (path != WNProofBuilder.StreetScene) continue;
                var corner = GameObject.Find("PotemkinCorner");
                if (corner != null)
                {
                    var b = TightBounds(corner.GetComponentsInChildren<Renderer>());
                    scenes[name]["potemkinSize"] = V(b.size);
                    Check("potemkin stands upright in the street scene", b.size.y > 5f && b.min.z > 60f, $"size {b.size:F2}, min z {b.min.z:F2}");
                }
                var bus = scene.GetRootGameObjects().First(o => o.GetComponent<LODGroup>() != null);
                var busBounds = TightBounds(bus.GetComponentsInChildren<Renderer>().Where(r => !r.name.Contains("_LOD")));
                var road = renderers.Where(r => r.transform.root.name == "Street" && r.sharedMaterials.Any(x => x.name == "tt_asphalt")).ToArray();
                var roadTop = TightBounds(road.Take(1)).max.y;
                scenes[name]["busBoundsMin"] = V(busBounds.min);
                scenes[name]["busBoundsMax"] = V(busBounds.max);
                scenes[name]["roadMeshTop"] = R(roadTop);
                Check("street bus tyres at road height", Mathf.Abs(busBounds.min.y) < 0.02f && roadTop < 0.02f,
                    $"bus min y {busBounds.min.y:F3}, road mesh top {roadTop:F3}");
                Check("street bus inside the carriageway", busBounds.max.x < 3.5f, $"bus max x {busBounds.max.x:F3}, kerb at 3.5");
            }
        }
    }
}
