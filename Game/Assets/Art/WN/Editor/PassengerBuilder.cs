using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>Imports the twelve G01 passengers as humanoids, builds one shared animator controller and one prefab each.</summary>
    public static class PassengerBuilder
    {
        public const string Folder = "Assets/Art/WN/Passengers";
        public const string Prefabs = "Assets/Art/WN/Prefabs/Passengers";
        public const string CrewFolder = "Assets/Art/WN/Crew";
        public const string CrewPrefabs = "Assets/Art/WN/Prefabs/Crew";
        public static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid" };
        public static readonly string[] CrewNames = { "crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof", "crew_entertainer", "crew_supervisor" };
        static readonly string[] Loops = { "idle", "idle_hold_rail", "walk", "sit_idle", "sleep", "angry_idle" };

        static readonly Dictionary<string, string> Human = Map();
        static Dictionary<string, string> Map()
        {
            var map = new Dictionary<string, string> { { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Chest" }, { "Neck", "Neck" }, { "Head", "Head" } };
            foreach (var (s, side) in new[] { ("L", "Left"), ("R", "Right") })
                foreach (var bone in new[] { "Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot" })
                    map[bone + s] = side + bone;
            return map;
        }

        [MenuItem("Terrible Transit/Build the passenger prefabs")]
        public static void Build() => BuildSet(Folder, Prefabs, Names, "passenger");

        [MenuItem("Terrible Transit/Build the crew prefabs")]
        public static void BuildCrew() => BuildSet(CrewFolder, CrewPrefabs, CrewNames, "crew");

        static void BuildSet(string folder, string prefabs, string[] names, string prefix)
        {
            var palettes = new[] { "a", "b", "upset" }.Select(n => Palette(folder, prefix, n)).ToArray();
            foreach (var name in names) Import($"{folder}/{name}.fbx", false);
            Import($"{Folder}/passenger_anims.fbx", true);
            var controller = Controller();
            WNProofBuilder.EnsureFolder(prefabs);
            foreach (var name in names)
            {
                var path = $"{folder}/{name}.fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var g = (GameObject)PrefabUtility.InstantiatePrefab(model);
                var animator = g.GetComponent<Animator>(); if (animator == null) animator = g.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().First();
                if (!animator.avatar.isValid || !animator.avatar.isHuman) throw new InvalidOperationException("not a valid humanoid: " + name);
                animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                var figure = g.AddComponent<PassengerFigure>();
                figure.Archetype = name; figure.Animator = animator;
                figure.PaletteA = palettes[0]; figure.PaletteB = palettes[1]; figure.PaletteUpset = palettes[2];
                var parts = g.GetComponentsInChildren<Renderer>(true).ToDictionary(r => r.name, r => r.gameObject);
                GameObject Child(string n) => parts.TryGetValue(n, out var c) ? c : throw new InvalidOperationException(name + " misses " + n);
                figure.FaceCalm = Child("face_calm"); figure.FaceAngry = Child("face_angry"); figure.FaceAsleep = Child("face_asleep");
                figure.FaceDelighted = parts.TryGetValue("face_delighted", out var delighted) ? delighted : null;
                figure.FaceScared = parts.TryGetValue("face_scared", out var scared) ? scared : null;
                figure.HairA = new[] { Child("hair_a"), Child("hair_a_LOD1"), Child("hair_a_LOD2") };
                figure.HairB = new[] { Child("hair_b"), Child("hair_b_LOD1"), Child("hair_b_LOD2") };
                var renderers = g.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers) r.sharedMaterial = palettes[0];
                figure.Body = renderers;
                // shadows of glasses and face shapes read as scratches on the cheeks
                foreach (var r in renderers)
                    if (r.name.StartsWith("face_") || r.name.StartsWith("glasses")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lod = g.AddComponent<LODGroup>();
                int Level(Renderer r) => r.name.EndsWith("_LOD1") ? 1 : r.name.EndsWith("_LOD2") ? 2 : 0;
                var faces = renderers.Where(r => r.name.StartsWith("face_")).ToArray();
                lod.SetLODs(new[] {
                    new LOD(0.18f, renderers.Where(r => Level(r) == 0).ToArray()),
                    new LOD(name == "gertrude" ? 0.045f : 0.06f, renderers.Where(r => Level(r) == 1).Concat(faces).ToArray()),
                    new LOD(0.008f, renderers.Where(r => Level(r) == 2).ToArray()) });
                lod.RecalculateBounds();
                figure.Dress(0);
                CharacterColliders.Fit(g, prefix == "crew");
                PrefabUtility.SaveAsPrefabAsset(g, $"{prefabs}/{name}.prefab");
                Object.DestroyImmediate(g);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"{prefix} prefabs written: {names.Length}");
        }

        static Material Palette(string folder, string prefix, string name)
        {
            var path = $"{folder}/{prefix}_palette_{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            WNProofBuilder.EnsureFolder(folder + "/Materials");
            return WNProofBuilder.GetOrCreateMaterial(folder + "/Materials", $"{prefix}_{name}",
                new WNProofBuilder.MatSpec { Toybox = true, Srgb = Color.white, BaseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(path), Emission = Color.black });
        }

        static void Import(string path, bool animations)
        {
            WNProofBuilder.ConfigureModel(path, i =>
            {
                i.materialImportMode = ModelImporterMaterialImportMode.None;
                i.animationType = ModelImporterAnimationType.Human;
                // Unity shows an animated file in its first frame (arms down), so the clips borrow the avatar of a character in the T-pose
                i.avatarSetup = animations ? ModelImporterAvatarSetup.CopyFromOther : ModelImporterAvatarSetup.CreateFromThisModel;
                if (animations) i.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath($"{Folder}/{Names[0]}.fbx").OfType<Avatar>().First();
                i.optimizeGameObjects = false;
                i.importAnimation = animations;
                i.importBlendShapes = true;
                i.isReadable = path.StartsWith(CrewFolder);        // FigureRig cuts an own-eyes copy of the crew meshes
            });
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!animations) DescribeSkeleton(path, importer); else SetUpClips(importer);
            importer.SaveAndReimport();
        }

        static void DescribeSkeleton(string path, ModelImporter importer)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            // the mapping is spelled out: guessing bone names is not something to rely on
            var bones = model.GetComponentsInChildren<Transform>(true);
            Vector3 At(string n) => bones.First(t => t.name == n).position;
            if (Mathf.Abs(At("HandL").y - At("UpperArmL").y) > 0.05f || Mathf.Abs(At("HandR").y - At("UpperArmR").y) > 0.05f)
                throw new InvalidOperationException(path + " is not exported in the T-pose; the humanoid avatar would be wrong");
            var description = importer.humanDescription;
            description.human = Human.Select(kv => new HumanBone { boneName = kv.Key, humanName = kv.Value, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            description.skeleton = model.GetComponentsInChildren<Transform>(true)
                .Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            description.armStretch = 0.05f; description.legStretch = 0.05f; description.hasTranslationDoF = false;
            importer.humanDescription = description;
        }

        static void SetUpClips(ModelImporter importer)
        {
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.takeName.Split('|').Last();
                c.loopTime = Loops.Contains(c.name);
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        static AnimatorController Controller()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath($"{Folder}/passenger_anims.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            var path = Folder + "/Passenger.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            foreach (PassengerPose pose in Enum.GetValues(typeof(PassengerPose)))
            {
                if (!clips.TryGetValue(pose.ToString(), out var clip)) throw new InvalidOperationException("missing clip " + pose + "; have " + string.Join(", ", clips.Keys));
                var state = machine.AddState(pose.ToString()); state.motion = clip;
                if (pose == PassengerPose.idle) machine.defaultState = state;
            }
            return controller;
        }
    }
}
