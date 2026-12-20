using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// G07: the twelve launch archetypes each have a model of their own with its own silhouette, and the clips import as they should.
    /// Needs the prefabs written by TerribleTransit.WN.Editor.PassengerBuilder.Build.
    /// </summary>
    public class PassengerArchetypeModelTests
    {
        static readonly string[] Launch = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron_and_rhonda", "tina", "ian", "sid" };
        static readonly string[] Looping = { "idle", "idle_hold_rail", "walk", "sit_idle", "sleep", "angry_idle" };
        const string Prefabs = "Assets/Art/WN/Prefabs/Passengers/", Art = "Assets/Art/WN/Passengers/";

        // Difference = (pixels in one outline only) / (pixels in either), front and side together, 1 cm pixels, idle pose.
        // Measured on the generator's meshes: closest pair at true size brad-chad 0.18; at equal height carl-karen 0.15.
        // The same figure scaled by 2 % measures 0.09-0.11 and an identical one 0, so the limits sit between the two.
        const float MinAtTrueSize = 0.15f, MinAtEqualHeight = 0.11f;
        const float Pixel = 0.01f;
        const int Wide = 200, High = 260;

        static string ModelOf(string archetype) => PassengerCostume.For(archetype).Model;

        static GameObject Prefab(string model)
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + model + ".prefab");
            Assert.IsNotNull(g, "no prefab for " + model + ": run PassengerBuilder.Build");
            return g;
        }

        static Dictionary<string, AnimationClip> Clips() => AssetDatabase.LoadAllAssetsAtPath(Art + "passenger_anims.fbx")
            .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);

        [Test] public void Every_Launch_Archetype_Has_Its_Own_Model()
        {
            foreach (var id in Launch)
            {
                Assert.IsNotNull(PassengerCostume.For(id), id);
                var model = ModelOf(id);
                Assert.AreEqual(id == "ron_and_rhonda" ? "ron" : id, model, id + " borrows a model");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(Art + model + ".fbx"), model + ".fbx");
                Assert.AreEqual(model, Prefab(model).GetComponent<PassengerFigure>().Archetype);
            }
            Assert.AreEqual(Launch.Length, Launch.Select(ModelOf).Distinct().Count());
        }

        [Test] public void No_Two_Launch_Models_Have_Nearly_The_Same_Silhouette()
        {
            var idle = Clips()["idle"];
            var shapes = Launch.ToDictionary(id => id, id => Posed(id, idle));
            foreach (var equalHeight in new[] { false, true })
            {
                var masks = shapes.ToDictionary(p => p.Key, p => Outline(p.Value, equalHeight));
                var pairs = new List<(float d, string pair)>();
                for (int a = 0; a < Launch.Length; a++)
                    for (int b = a + 1; b < Launch.Length; b++)
                        pairs.Add((Difference(masks[Launch[a]], masks[Launch[b]]), Launch[a] + "-" + Launch[b]));
                pairs.Sort((x, y) => x.d.CompareTo(y.d));
                var closest = string.Join(", ", pairs.Take(5).Select(p => $"{p.pair} {p.d:F3}"));
                Debug.Log((equalHeight ? "closest silhouettes at equal height: " : "closest silhouettes at true size: ") + closest);
                Assert.Greater(pairs[0].d, equalHeight ? MinAtEqualHeight : MinAtTrueSize, closest);
            }
        }

        /// <summary>Triangle corners of the level 0 meshes in the figure's own space, skinned by hand in the idle pose.</summary>
        static List<Vector3> Posed(string id, AnimationClip idle)
        {
            var look = PassengerCostume.For(id);
            var g = Object.Instantiate(Prefab(look.Model), Vector3.zero, Quaternion.identity);
            try
            {
                idle.SampleAnimation(g, 0f);
                var animator = g.GetComponent<Animator>();
                if (look.Head != 1f) animator.GetBoneTransform(HumanBodyBones.Head).localScale *= look.Head;
                if (look.Arms != 1f)
                    foreach (var bone in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }) animator.GetBoneTransform(bone).localScale *= look.Arms;
                var corners = new List<Vector3>();
                var toRoot = g.transform.worldToLocalMatrix;
                foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.name != "body" && r.name != "hair_a" && r.name != "prop" && r.name != "glasses" && r.name != "face_calm") continue;
                    var mesh = r.sharedMesh; var vertices = mesh.vertices; var weights = mesh.boneWeights; var bind = mesh.bindposes; var bones = r.bones;
                    var skin = new Matrix4x4[bones.Length];
                    for (int i = 0; i < bones.Length; i++) skin[i] = toRoot * bones[i].localToWorldMatrix * bind[i];
                    var posed = new Vector3[vertices.Length];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var w = weights[i]; var v = vertices[i];
                        posed[i] = skin[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + skin[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                                 + skin[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + skin[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    }
                    foreach (var index in mesh.triangles) corners.Add(posed[index] * look.Scale);
                }
                Assert.Greater(corners.Count, 300, id + " has no meshes");
                return corners;
            }
            finally { Object.DestroyImmediate(g); }
        }

        /// <summary>Front view and side view, feet on the same line.</summary>
        static bool[] Outline(List<Vector3> corners, bool equalHeight)
        {
            float floor = corners.Min(v => v.y), scale = equalHeight ? 1.75f / (corners.Max(v => v.y) - floor) : 1f;
            var mask = new bool[2 * Wide * High];
            for (int view = 0; view < 2; view++)
                for (int i = 0; i < corners.Count; i += 3)
                {
                    Vector2 P(Vector3 v) => new Vector2((view == 0 ? v.x : v.z) * scale / Pixel + Wide * 0.5f, (v.y - floor) * scale / Pixel + 2f);
                    Vector2 a = P(corners[i]), b = P(corners[i + 1]), c = P(corners[i + 2]);
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), x1 = Mathf.Min(Wide - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), y1 = Mathf.Min(High - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var p = new Vector2(x + 0.5f, y + 0.5f);
                            float Edge(Vector2 from, Vector2 to) => (to.x - from.x) * (p.y - from.y) - (to.y - from.y) * (p.x - from.x);
                            float e0 = Edge(a, b), e1 = Edge(b, c), e2 = Edge(c, a);
                            if ((e0 >= 0f && e1 >= 0f && e2 >= 0f) || (e0 <= 0f && e1 <= 0f && e2 <= 0f)) mask[view * Wide * High + y * Wide + x] = true;
                        }
                }
            return mask;
        }

        static float Difference(bool[] a, bool[] b)
        {
            int either = 0, one = 0;
            for (int i = 0; i < a.Length; i++) { if (a[i] || b[i]) either++; if (a[i] != b[i]) one++; }
            return one / (float)either;
        }

        [Test] public void Every_Launch_Model_Has_Three_Levels_Of_Detail_Inside_The_Triangle_Budget()
        {
            var budget = new[] { 4000, 2000, 700 };
            foreach (var id in Launch)
            {
                var lods = Prefab(ModelOf(id)).GetComponent<LODGroup>().GetLODs();
                Assert.AreEqual(3, lods.Length, id);
                for (int level = 0; level < 3; level++)
                {
                    // one face and one hairstyle are shown at a time
                    var shown = lods[level].renderers.Where(r => (!r.name.StartsWith("face_") || r.name.StartsWith("face_calm")) && !r.name.StartsWith("hair_b"));
                    Assert.LessOrEqual(shown.Sum(r => (long)((SkinnedMeshRenderer)r).sharedMesh.GetIndexCount(0) / 3), budget[level], id + " LOD" + level);
                }
            }
        }

        [Test] public void The_Clips_Are_Humanoid_With_The_Right_Loop_Flags()
        {
            var clips = Clips();
            foreach (PassengerPose pose in Enum.GetValues(typeof(PassengerPose)))
            {
                Assert.IsTrue(clips.TryGetValue(pose.ToString(), out var clip), "missing clip " + pose);
                Assert.IsTrue(clip.isHumanMotion, pose + " is not humanoid");
                Assert.Greater(clip.length, 0.1f, pose.ToString());
                Assert.AreEqual(Looping.Contains(pose.ToString()), AnimationUtility.GetAnimationClipSettings(clip).loopTime, pose + " loop flag");
            }
        }

        [Test] public void Every_Launch_Model_Is_Humanoid_And_Plays_Every_Clip()
        {
            foreach (var id in Launch)
            {
                var animator = Prefab(ModelOf(id)).GetComponent<Animator>();
                Assert.IsNotNull(animator.avatar, id);
                Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, id + " avatar");
                var controller = animator.runtimeAnimatorController as AnimatorController;
                Assert.IsNotNull(controller, id + " controller");
                var states = controller.layers[0].stateMachine.states.Where(s => s.state.motion != null).Select(s => s.state.name).ToList();
                foreach (PassengerPose pose in Enum.GetValues(typeof(PassengerPose))) CollectionAssert.Contains(states, pose.ToString(), id);
            }
        }
    }
}
