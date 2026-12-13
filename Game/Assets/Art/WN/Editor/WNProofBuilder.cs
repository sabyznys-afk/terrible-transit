using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// Builds the WN01 asset proofs: import settings, URP materials, prefabs and the three proof scenes.
    /// Batch: -executeMethod TerribleTransit.WN.Editor.WNProofBuilder.RunAll (without -nographics).
    /// </summary>
    public static class WNProofBuilder
    {
        public const string Root = "Assets/Art/WN";
        public const string BusFbx = Root + "/Bus/TT_CityBus.fbx";
        public const string PassengerFbx = Root + "/Passenger/passenger.fbx";
        public const string BusPrefab = Root + "/Prefabs/TT_CityBus.prefab";
        public const string PassengerPrefab = Root + "/Prefabs/WN_Passenger.prefab";
        public const string StreetPrefabDir = Root + "/Prefabs/Street";
        public const string WalkController = Root + "/Animation/WN_Passenger.controller";
        public const string IdleController = Root + "/Animation/WN_PassengerIdle.controller";
        public const string BusScene = Root + "/Scenes/WN_BusProof.unity";
        public const string PassengerScene = Root + "/Scenes/WN_PassengerProof.unity";
        public const string StreetScene = Root + "/Scenes/WN_StreetProof.unity";

        public static readonly List<string> ConsoleErrors = new List<string>();
        public static readonly List<string> ConsoleWarnings = new List<string>();

        [MenuItem("Terrible Transit/WN Asset Proof/Build, Validate and Screenshot")]
        public static void RunAllMenu() => Run();

        public static void RunAll()
        {
            int code;
            try { code = Run(); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static int Run()
        {
            ConsoleErrors.Clear();
            ConsoleWarnings.Clear();
            Application.logMessageReceived += Capture;
            try
            {
                Build();
                var failures = WNValidation.Validate();
                WNScreenshots.CaptureAll();
                // Written again so that errors raised while rendering are included.
                WNValidation.WriteReport();
                Debug.Log($"WN_PROOF done, {failures} failed checks, {ConsoleErrors.Count} console errors");
                return failures == 0 && ConsoleErrors.Count == 0 ? 0 : 2;
            }
            finally { Application.logMessageReceived -= Capture; }
        }

        static void Capture(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) ConsoleErrors.Add(message);
            else if (type == LogType.Warning) ConsoleWarnings.Add(message);
        }

        [MenuItem("Terrible Transit/WN Asset Proof/Build Only")]
        public static void Build()
        {
            foreach (var dir in new[] { "Materials", "Prefabs", "Prefabs/Street", "Animation", "Scenes" })
                EnsureFolder(Root + "/" + dir);
            AssetDatabase.Refresh();

            BuildBus();
            BuildPassenger();
            BuildStreetModules();
            WNOptional.BuildPrefabs();
            AssetDatabase.SaveAssets();

            BuildBusScene();
            BuildPassengerScene();
            BuildStreetScene();
            AssetDatabase.SaveAssets();
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static JObject ReadJson(string assetPath) => JObject.Parse(File.ReadAllText(assetPath));

        // ---------------------------------------------------------------- import and materials

        public struct MatSpec
        {
            public Color Srgb;
            public float Metallic, Smoothness;
            public Color Emission;
            public bool Transparent;
            public Texture BaseMap, NormalMap;
            /// <summary>Use the Toybox shaders (surface families, weather) instead of URP Lit.</summary>
            public bool Toybox;
        }

        public static void ConfigureModel(string path, Action<ModelImporter> extra = null)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Not a model: " + path);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            extra?.Invoke(importer);
            importer.SaveAndReimport();
        }

        /// <summary>Replaces every embedded FBX material by a URP Lit material asset described by <paramref name="spec"/>.</summary>
        public static void RemapMaterials(string fbx, string folder, Func<Material, MatSpec> spec)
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
            EnsureFolder(folder);
            var remaps = embedded.Select(m => (m.name, mat: GetOrCreateMaterial(folder, m.name, spec(m)))).ToList();
            foreach (var (name, mat) in remaps)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
            AssetDatabase.WriteImportSettingsIfDirty(fbx);
            importer.SaveAndReimport();
        }

        public static MatSpec FromFbx(Material m)
        {
            var color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
            return new MatSpec
            {
                Srgb = color,
                Metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f,
                Smoothness = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.3f,
                BaseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture,
                NormalMap = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null,
                Emission = Color.black,
                Transparent = color.a < 0.99f
            };
        }

        public static Material GetOrCreateMaterial(string folder, string name, MatSpec s)
        {
            var path = $"{folder}/{name}.mat";
            var wanted = !s.Toybox ? "Universal Render Pipeline/Lit" : s.Transparent ? "TerribleTransit/ToyboxGlass" : "TerribleTransit/Toybox";
            var shader = Shader.Find(wanted);
            if (shader == null) throw new InvalidOperationException("shader not found: " + wanted);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (s.Toybox)
            {
                // the Toybox shaders take their surface from the mesh, so only colour, map and emission are set
                mat.shaderKeywords = new string[0];
                mat.renderQueue = -1;
                mat.SetColor("_BaseColor", s.Srgb);
                if (s.BaseMap != null) mat.SetTexture("_BaseMap", s.BaseMap);
                if (!s.Transparent)
                {
                    mat.SetColor("_EmissionColor", s.Emission.maxColorComponent > 0.001f ? s.Emission : Color.black);
                    if (s.BaseMap != null) mat.SetTexture("_EmissionMap", s.BaseMap);
                    mat.enableInstancing = true;
                }
                EditorUtility.SetDirty(mat);
                return mat;
            }
            mat.SetColor("_BaseColor", s.Srgb);
            mat.SetColor("_Color", s.Srgb);
            mat.SetFloat("_Metallic", s.Metallic);
            mat.SetFloat("_Smoothness", s.Smoothness);
            if (s.BaseMap != null) mat.SetTexture("_BaseMap", s.BaseMap);
            if (s.NormalMap != null) { mat.SetTexture("_BumpMap", s.NormalMap); mat.EnableKeyword("_NORMALMAP"); }
            if (s.Emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", s.Emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (s.Transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- bus

        static void BuildBus()
        {
            ConfigureModel(BusFbx);
            var materials = (JObject)ReadJson(Root + "/Bus/manifest.json")["materials"];
            RemapMaterials(BusFbx, Root + "/Materials/Bus", m =>
            {
                var j = materials[m.name];
                if (j == null) { Debug.LogError("Bus material missing from manifest: " + m.name); return FromFbx(m); }
                var c = j["base_color_linear"];
                var e = j["emissive_linear"];
                var alpha = (float)c[3];
                var srgb = new Color((float)c[0], (float)c[1], (float)c[2]).gamma;
                srgb.a = alpha;
                return new MatSpec
                {
                    Srgb = srgb,
                    Metallic = (float)j["metallic"],
                    Smoothness = 1f - (float)j["roughness"],
                    Emission = new Color((float)e[0], (float)e[1], (float)e[2]).gamma,
                    Transparent = (bool)j["transparent"]
                };
            });

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BusFbx));
            AddUcxColliders(instance);
            AddLodGroup(instance);
            PrefabUtility.SaveAsPrefabAsset(instance, BusPrefab);
            Object.DestroyImmediate(instance);
        }

        /// <summary>Turns each UCX_ mesh node into a convex MeshCollider and removes its renderer.</summary>
        public static int AddUcxColliders(GameObject root)
        {
            var count = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("UCX_")) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null) Object.DestroyImmediate(renderer);
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = true;
                count++;
            }
            return count;
        }

        public static string LodBaseName(string name, out int level)
        {
            level = 0;
            for (var i = 1; i <= 2; i++)
            {
                var suffix = "_LOD" + i;
                if (!name.EndsWith(suffix)) continue;
                level = i;
                return name.Substring(0, name.Length - suffix.Length);
            }
            return name;
        }

        static void AddLodGroup(GameObject root)
        {
            var levels = new[] { new Dictionary<string, Renderer>(), new Dictionary<string, Renderer>(), new Dictionary<string, Renderer>() };
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var baseName = LodBaseName(r.name, out var level);
                if (levels[level].ContainsKey(baseName)) Debug.LogError("Duplicate LOD node name: " + r.name);
                levels[level][baseName] = r;
            }
            var used = new List<Renderer[]>();
            for (var i = 0; i < 3; i++)
            {
                // A part without its own lower level keeps the previous one, so nothing disappears.
                if (i > 0)
                    foreach (var kv in levels[i - 1])
                        if (!levels[i].ContainsKey(kv.Key)) levels[i][kv.Key] = kv.Value;
                used.Add(levels[i].Values.ToArray());
            }
            var group = root.GetComponent<LODGroup>();
            if (group == null) group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.35f, used[0]), new LOD(0.12f, used[1]), new LOD(0.01f, used[2]) });
            group.RecalculateBounds();
        }

        // ---------------------------------------------------------------- passenger

        static void BuildPassenger()
        {
            ConfigureModel(PassengerFbx, i =>
            {
                i.animationType = ModelImporterAnimationType.Generic;
                i.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                i.importAnimation = true;
                i.optimizeGameObjects = false;
                i.isReadable = true;
                i.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            });
            var importer = (ModelImporter)AssetImporter.GetAtPath(PassengerFbx);
            var clips = importer.defaultClipAnimations;
            Debug.Log("WN passenger takes: " + string.Join(", ", clips.Select(c => c.takeName)));
            foreach (var clip in clips)
            {
                if (clip.takeName.Contains("walk")) clip.name = "walk";
                else if (clip.takeName.Contains("idle")) clip.name = "idle";
                clip.loopTime = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            RemapMaterials(PassengerFbx, Root + "/Materials/Passenger", m =>
            {
                var spec = FromFbx(m);
                // The FBX carries Blender's linear factors; material colour properties expect sRGB.
                spec.Srgb = spec.Srgb.gamma;
                spec.Metallic = 0f;
                spec.Smoothness = m.name == "eyes" ? 0.6f : 0.2f;
                return spec;
            });

            var walk = Clip(PassengerFbx, "walk");
            var idle = Clip(PassengerFbx, "idle");

            var controller = AnimatorController.CreateAnimatorControllerAtPath(WalkController);
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            var parameters = controller.parameters;
            parameters[0].defaultBool = true;
            controller.parameters = parameters;
            var machine = controller.layers[0].stateMachine;
            var walkState = machine.AddState("walk");
            walkState.motion = walk;
            var idleState = machine.AddState("idle");
            idleState.motion = idle;
            machine.defaultState = walkState;
            var toIdle = walkState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Walking");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.2f;
            var toWalk = idleState.AddTransition(walkState);
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Walking");
            toWalk.hasExitTime = false;
            toWalk.duration = 0.2f;
            EditorUtility.SetDirty(controller);

            AnimatorController.CreateAnimatorControllerAtPathWithClip(IdleController, idle);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PassengerFbx));
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.updateWhenOffscreen = true;
            PrefabUtility.SaveAsPrefabAsset(instance, PassengerPrefab);
            Object.DestroyImmediate(instance);
        }

        public static AnimationClip Clip(string fbx, string name)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview") && c.name == name);
            if (clip == null) throw new InvalidOperationException($"Clip '{name}' not found in {fbx}");
            return clip;
        }

        // ---------------------------------------------------------------- street

        static void BuildStreetModules()
        {
            var manifest = ReadJson(Root + "/Street/manifest.json");
            var materials = manifest["materials"].ToDictionary(m => (string)m["name"]);
            MatSpec Spec(Material m)
            {
                if (!materials.TryGetValue(m.name, out var j)) { Debug.LogError("Street material missing from manifest: " + m.name); return FromFbx(m); }
                var c = j["srgb"];
                var e = j["emissive_srgb"];
                var alpha = (float)j["alpha"];
                return new MatSpec
                {
                    Srgb = new Color((float)c[0], (float)c[1], (float)c[2], alpha),
                    // Without baked reflections a high metallic value renders almost black, so it is capped.
                    Metallic = Mathf.Min((float)j["metallic"], 0.5f),
                    Smoothness = 1f - (float)j["roughness"],
                    Emission = e == null ? Color.black : new Color((float)e[0], (float)e[1], (float)e[2]) * 0.6f,
                    Transparent = alpha < 0.99f
                };
            }

            foreach (var asset in manifest["assets"])
            {
                var file = (string)asset["file"];
                var colliderFile = (string)asset["collider_file"];
                var path = Root + "/Street/" + file;
                ConfigureModel(path);
                RemapMaterials(path, Root + "/Materials/Street", Spec);

                var name = Path.GetFileNameWithoutExtension(file);
                var root = new GameObject(name);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                visual.transform.SetParent(root.transform, false);
                if (!string.IsNullOrEmpty(colliderFile))
                {
                    var colliderPath = Root + "/Street/" + colliderFile;
                    ConfigureModel(colliderPath, i => i.materialImportMode = ModelImporterMaterialImportMode.None);
                    var colliders = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(colliderPath));
                    colliders.name = "Colliders";
                    colliders.transform.SetParent(root.transform, false);
                    AddUcxColliders(colliders);
                    foreach (var r in colliders.GetComponentsInChildren<Renderer>()) r.enabled = false;
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{StreetPrefabDir}/{name}.prefab");
                Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------------------------- scenes

        public static GameObject Spawn(string prefab, Vector3 position, float yaw, Transform parent = null, string name = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            if (asset == null) throw new InvalidOperationException("Missing prefab: " + prefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (name != null) go.name = name;
            return go;
        }

        static void Environment(Vector3 cameraPosition, Vector3 cameraTarget, float fov, float sunYaw)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(46f, sunYaw, 0f);

            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.26f);

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 300f;
            camera.transform.position = cameraPosition;
            camera.transform.LookAt(cameraTarget);
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        static void Ground(float y, float size)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, y, size > 100f ? 30f : 0f);
            ground.transform.localScale = Vector3.one * (size / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial(Root + "/Materials", "wn_ground",
                new MatSpec { Srgb = new Color(0.42f, 0.43f, 0.42f), Smoothness = 0.1f, Emission = Color.black });
        }

        static void BuildBusScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Environment(new Vector3(11f, 3.4f, 12.5f), new Vector3(0f, 1.4f, 0f), 40f, 215f);
            Ground(0f, 80f);
            Spawn(BusPrefab, Vector3.zero, 0f);
            // Cabin fill lights: the emissive ceiling strips do not light anything without baked GI.
            foreach (var z in new[] { -4f, -2f, 0f, 2f, 4f })
            {
                var lamp = new GameObject("CabinLight").AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 3.5f;
                lamp.intensity = 0.4f;
                lamp.color = new Color(1f, 0.95f, 0.85f);
                lamp.transform.position = new Vector3(0f, 2.05f, z);
            }
            EditorSceneManager.SaveScene(scene, BusScene);
        }

        static void BuildPassengerScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Environment(new Vector3(1.2f, 1.5f, 3.6f), new Vector3(0f, 0.9f, 0f), 35f, 215f);
            Ground(0f, 20f);
            Spawn(PassengerPrefab, new Vector3(-0.6f, 0f, 0f), 0f, name: "PassengerWalk");
            var idle = Spawn(PassengerPrefab, new Vector3(0.6f, 0f, 0f), 0f, name: "PassengerIdle");
            idle.GetComponent<Animator>().runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(IdleController);
            EditorSceneManager.SaveScene(scene, PassengerScene);
        }

        static void BuildStreetScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Environment(new Vector3(-3f, 7.5f, 1f), new Vector3(2f, 1f, 30f), 55f, 125f);
            Ground(-0.3f, 200f);

            var layout = ReadJson(Root + "/Street/layout.json");
            var street = new GameObject("Street").transform;
            foreach (var p in layout["placements"])
            {
                var pos = p["position"];
                Spawn($"{StreetPrefabDir}/{Path.GetFileNameWithoutExtension((string)p["asset"])}.prefab",
                    new Vector3((float)pos["x"], (float)pos["y"], (float)pos["z"]), (float)p["yaw"], street);
            }

            // Right-hand traffic: the bus stands in the +x lane, front towards +z, doors at the +x kerb.
            Spawn(BusPrefab, new Vector3(1.95f, 0f, 24.6f), 0f);
            var waiting = Spawn(PassengerPrefab, new Vector3(4.35f, 0.15f, 30.9f), 250f, name: "PassengerWaiting");
            waiting.GetComponent<Animator>().runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(IdleController);
            Spawn(PassengerPrefab, new Vector3(4.7f, 0.15f, 33.5f), 180f, name: "PassengerWalking");

            WNOptional.PopulateStreet(layout);
            EditorSceneManager.SaveScene(scene, StreetScene);
        }
    }
}
