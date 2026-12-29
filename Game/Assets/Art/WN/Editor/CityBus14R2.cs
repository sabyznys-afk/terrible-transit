using System.IO;
using TerribleTransit.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// The second revision of the 14.5 m city bus, built beside the first one: its own prefab, its own materials and the two door clips.
    /// Nothing of TT_CityBus14 is written. Batch: -executeMethod TerribleTransit.WN.Editor.CityBus14R2.Build
    /// </summary>
    public static class CityBus14R2
    {
        public const string Folder = "Assets/Art/WN/CityBus14R2";
        public const string Asset = "TT_CityBus14R2";
        public const string Prefab = "Assets/Art/WN/Prefabs/TT_CityBus14R2.prefab";
        public const string OpenClip = Folder + "/Animation/Doors_Open.anim";
        public const string CloseClip = Folder + "/Animation/Doors_Close.anim";

        /// <summary>Darker and less clear than the first bus's panes (alpha 0.22), so a window does not read as a hole (chosen by eye).</summary>
        static readonly Color Glass = new Color(0.30f, 0.43f, 0.52f, 0.42f);
        const float ClipFrameRate = 30f;

        [MenuItem("Terrible Transit/Build the R2 city bus")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            CityBus14Builder.Build(Folder, Asset, Prefab, "Assets/Layout/city_bus_layout.json", Glass, seatFabric: true);
            BuildDoorClips();
        }

        /// <summary>
        /// The clips are recorded from <see cref="DemoBusArt.SetDoors"/>, the code that moves the doors in the game, so the angles, direction
        /// and speed are the game's. The game itself keeps driving the doors in code and does not play these clips.
        /// </summary>
        static void BuildDoorClips()
        {
            var template = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            DemoBusArt art = null;
            try
            {
                // DemoBusArt drops its copy's colliders with Object.Destroy, which edit mode refuses: there must be none left to drop
                foreach (var collider in template.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                art = new DemoBusArt(template, null);

                art.SetDoors(true, 0.1f);
                float seconds = 0.1f / art.Open;                      // closed to fully open, at the game's speed
                art.SetDoors(false, seconds * 2f);

                var leaves = System.Array.FindAll(art.Root.GetComponentsInChildren<Transform>(true), t => t.name.StartsWith("door_") && t.name.Contains("_leaf_"));
                if (leaves.Length == 0) throw new System.InvalidOperationException("no door leaves in " + Prefab);

                int frames = Mathf.CeilToInt(seconds * ClipFrameRate - 0.001f);
                var poses = new Quaternion[leaves.Length][];
                for (int i = 0; i < leaves.Length; i++) poses[i] = new Quaternion[frames + 1];
                for (int f = 0; f <= frames; f++)
                {
                    if (f > 0) art.SetDoors(true, seconds / frames);
                    else art.SetDoors(false, 0f);
                    for (int i = 0; i < leaves.Length; i++)
                    {
                        var q = leaves[i].localRotation;
                        if (f > 0 && Quaternion.Dot(q, poses[i][f - 1]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);      // the short way between keys
                        poses[i][f] = q;
                    }
                }

                WNProofBuilder.EnsureFolder(Folder + "/Animation");
                WriteClip(OpenClip, art.Root, leaves, poses, seconds, false);
                WriteClip(CloseClip, art.Root, leaves, poses, seconds, true);
                AssetDatabase.SaveAssets();
                Debug.Log($"{Asset} door clips: {leaves.Length} leaves, {seconds:0.000} s");
            }
            finally
            {
                if (art != null) Object.DestroyImmediate(art.Root.gameObject);
                Object.DestroyImmediate(template);
            }
        }

        static void WriteClip(string path, Transform root, Transform[] leaves, Quaternion[][] poses, float seconds, bool reversed)
        {
            // an existing clip is refilled, so whatever refers to it keeps its reference
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool fresh = clip == null;
            if (fresh) clip = new AnimationClip();
            else clip.ClearCurves();
            clip.name = Path.GetFileNameWithoutExtension(path);
            clip.frameRate = ClipFrameRate;

            for (int i = 0; i < leaves.Length; i++)
            {
                string part = AnimationUtility.CalculateTransformPath(leaves[i], root);
                int last = poses[i].Length - 1;
                for (int c = 0; c < 4; c++)
                {
                    var keys = new Keyframe[last + 1];
                    for (int f = 0; f <= last; f++) keys[f] = new Keyframe(seconds * f / last, poses[i][reversed ? last - f : f][c]);
                    var curve = new AnimationCurve(keys);
                    for (int f = 0; f <= last; f++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, f, AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(curve, f, AnimationUtility.TangentMode.Linear);
                    }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(part, typeof(Transform), "m_LocalRotation." + "xyzw"[c]), curve);
                }
            }

            if (fresh) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
        }
    }
}
