using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// TT_CityBus14R2 may replace TT_CityBus14 only if the game finds the same things in the same places, and its door clips move the leaves
    /// the way the game does. Red until "Terrible Transit/Build the R2 city bus" has run.
    /// </summary>
    public sealed class BusR2Tests
    {
        const string Folder = "Assets/Art/WN/CityBus14R2";
        const string R2Path = "Assets/Art/WN/Prefabs/TT_CityBus14R2.prefab";
        const string FirstPath = "Assets/Art/WN/Prefabs/TT_CityBus14.prefab";
        const string OpenPath = Folder + "/Animation/Doors_Open.anim";
        const string ClosePath = Folder + "/Animation/Doors_Close.anim";

        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown] public void TearDown()
        {
            foreach (var g in _made) if (g != null) Object.DestroyImmediate(g);
            _made.Clear();
        }

        static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            return prefab;
        }

        GameObject Spawn(string path)
        {
            var bus = Object.Instantiate(Load(path), Vector3.zero, Quaternion.identity);
            _made.Add(bus);
            return bus;
        }

        static AnimationClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            Assert.IsNotNull(clip, path);
            return clip;
        }

        static bool IsLeaf(string name) => name.StartsWith("door_") && name.Contains("_leaf_");

        static Transform[] Leaves(GameObject bus) => bus.GetComponentsInChildren<Transform>(true).Where(t => IsLeaf(t.name)).ToArray();

        static string PathIn(GameObject bus, Transform t) => AnimationUtility.CalculateTransformPath(t, bus.transform);

        /// <summary>Puts the clip's curves at a time on the bus.</summary>
        static void Pose(GameObject bus, AnimationClip clip, float time)
        {
            foreach (var group in AnimationUtility.GetCurveBindings(clip).GroupBy(b => b.path))
            {
                var part = bus.transform.Find(group.Key);
                Assert.IsNotNull(part, clip.name + " animates a missing object: " + group.Key);
                var q = part.localRotation;
                foreach (var binding in group)
                {
                    float v = AnimationUtility.GetEditorCurve(clip, binding).Evaluate(time);
                    switch (binding.propertyName)
                    {
                        case "m_LocalRotation.x": q.x = v; break;
                        case "m_LocalRotation.y": q.y = v; break;
                        case "m_LocalRotation.z": q.z = v; break;
                        case "m_LocalRotation.w": q.w = v; break;
                        default: Assert.Fail(clip.name + " animates " + binding.propertyName); break;
                    }
                }
                part.localRotation = q.normalized;
            }
        }

        /// <summary>The leaf rotations the game's own door code gives at a fraction of the way open, and that code's time from closed to open.</summary>
        Dictionary<string, Quaternion> Gameplay(float fraction, out float seconds)
        {
            var template = Spawn(R2Path);
            // DemoBusArt drops its copy's colliders with Object.Destroy, which edit mode refuses
            foreach (var c in template.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var art = new DemoBusArt(template, null); _made.Add(art.Root.gameObject);
            art.SetDoors(true, 0.1f); seconds = 0.1f / art.Open;
            art.SetDoors(false, seconds * 2f);
            art.SetDoors(true, seconds * fraction);
            var root = art.Root.gameObject;
            return Leaves(root).ToDictionary(t => PathIn(root, t), t => t.localRotation);
        }

        DemoBusArt Art(string path)
        {
            var template = Spawn(path);
            foreach (var c in template.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            // the game tells the buses apart by the prefab's name
            template.name = System.IO.Path.GetFileNameWithoutExtension(path);
            var art = new DemoBusArt(template, null); _made.Add(art.Root.gameObject);
            return art;
        }

        [Test] public void The_Speed_Is_Written_On_The_R2_Screen_Where_The_Screen_Is()
        {
            var art = Art(R2Path);
            Assert.IsNotNull(art.Dash, "the R2 bus leaves its screen blank, so the game writes on it");
            Assert.IsNull(Art(FirstPath).Dash, "the first city bus has its number modelled on the screen");
            var readout = art.Dash.Root;
            var mesh = readout.GetComponent<MeshFilter>().sharedMesh;

            art.Dash.Show(0f); Assert.AreEqual(6 * 4, mesh.vertexCount, "0 is six bars");
            art.Dash.Show(-36.6f); Assert.AreEqual(37, art.Dash.Shown, "whole km/h, no sign when reversing");
            Assert.AreEqual((5 + 3) * 4, mesh.vertexCount, "3 is five bars, 7 is three");
            art.Dash.Show(188f);
            Assert.Less(mesh.bounds.size.x, 0.14f, "three digits stay inside the 16 cm screen");

            var renderer = art.Root.GetComponent<LODGroup>().GetLODs()[0].renderers.First(r => r.name == "dashboard");
            var surface = renderer.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            foreach (var at in new[] { Vector3.zero, new Vector3(0.03f, 0f, 0.015f), new Vector3(-0.03f, 0f, -0.015f) })
            {
                var from = readout.TransformPoint(at + Vector3.up * 0.03f);
                Assert.IsTrue(surface.Raycast(new Ray(from, -readout.up), out var hit, 0.1f), "no dashboard under the digits at " + at);
                Assert.That(hit.distance, Is.InRange(0.0305f, 0.036f), "the digits sit just in front of the screen at " + at);
            }
        }

        static Bounds Body(GameObject bus)
        {
            var renderers = bus.GetComponent<LODGroup>().GetLODs()[0].renderers.Where(r => r != null && r.gameObject.activeInHierarchy).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static Dictionary<string, Vector3> Places(GameObject bus, System.Func<Transform, bool> wanted) =>
            bus.GetComponentsInChildren<Transform>(true).Where(wanted).ToDictionary(t => PathIn(bus, t), t => t.position);

        [Test] public void The_R2_Bus_Has_The_Anchors_Doors_And_Wheels_Of_The_First_Bus()
        {
            var r2 = Spawn(R2Path); var first = Spawn(FirstPath);
            bool Wanted(Transform t) => t.name.StartsWith("door_") || t.name.StartsWith("wheel_") || t.parent != null && t.parent.name == "Anchors";
            var want = Places(first, Wanted); var got = Places(r2, Wanted);
            CollectionAssert.AreEquivalent(want.Keys, got.Keys);
            foreach (var kv in want) Assert.Less(Vector3.Distance(kv.Value, got[kv.Key]), 0.01f, kv.Key + " is somewhere else");
        }

        [Test] public void The_R2_Bus_Is_The_Size_Of_The_First_Bus()
        {
            var r2 = Spawn(R2Path); var first = Spawn(FirstPath);
            Assert.Less(Vector3.Distance(first.transform.localScale, r2.transform.localScale), 0.001f, "root scale");
            var want = Body(first); var got = Body(r2);
            Assert.Less(Vector3.Distance(want.min, got.min), 0.05f, "min " + want.min.ToString("F3") + " / " + got.min.ToString("F3"));
            Assert.Less(Vector3.Distance(want.max, got.max), 0.05f, "max " + want.max.ToString("F3") + " / " + got.max.ToString("F3"));
        }

        [Test] public void The_R2_Bus_Misses_No_Material_And_Uses_Its_Own()
        {
            var bus = Load(R2Path);
            var renderers = bus.GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers);
            foreach (var r in renderers)
            {
                var filter = r.GetComponent<MeshFilter>();
                Assert.IsTrue(filter != null && filter.sharedMesh != null, r.name + " has no mesh");
                Assert.IsNotEmpty(r.sharedMaterials, r.name);
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsTrue(m != null, r.name + " misses a material");
                    Assert.IsTrue(m.shader != null && m.shader.name != "Hidden/InternalErrorShader", m.name + " misses its shader");
                    StringAssert.StartsWith(Folder + "/Materials/", AssetDatabase.GetAssetPath(m), r.name);
                }
            }
        }

        [Test] public void The_R2_Panes_Are_Darker_And_Less_Clear_Than_The_First_Bus_Panes()
        {
            Material Glass(string path) => Load(path).GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).First(m => m != null && m.name.StartsWith("tt_glass"));
            var want = Glass(FirstPath).GetColor("_BaseColor"); var got = Glass(R2Path).GetColor("_BaseColor");
            Assert.Greater(got.a, want.a + 0.1f, "opacity");
            Assert.Less(got.grayscale, want.grayscale, "tint");
        }

        [Test] public void Door_Clips_Animate_Only_The_Rotation_Of_Every_Door_Leaf()
        {
            var bus = Spawn(R2Path);
            var leaves = Leaves(bus).Select(t => PathIn(bus, t)).ToArray();
            Assert.GreaterOrEqual(leaves.Length, 4, "two doors with two leaves");
            foreach (var clip in new[] { Clip(OpenPath), Clip(ClosePath) })
            {
                var bindings = AnimationUtility.GetCurveBindings(clip);
                Assert.IsEmpty(AnimationUtility.GetObjectReferenceCurveBindings(clip), clip.name);
                Assert.IsEmpty(AnimationUtility.GetAnimationEvents(clip), clip.name);
                foreach (var b in bindings)
                {
                    Assert.AreEqual(typeof(Transform), b.type, clip.name + " " + b.path);
                    StringAssert.StartsWith("m_LocalRotation.", b.propertyName, clip.name + " " + b.path);
                }
                CollectionAssert.AreEquivalent(leaves, bindings.Select(b => b.path).Distinct().ToArray(), clip.name);
            }
        }

        [TestCase(OpenPath, 0f, 1f)]
        [TestCase(ClosePath, 1f, 0f)]
        public void A_Door_Clip_Moves_The_Leaves_As_The_Game_Does(string path, float from, float to)
        {
            var clip = Clip(path);
            var bus = Spawn(R2Path);
            var closed = Gameplay(0f, out var seconds);
            var open = Gameplay(1f, out _);
            Assert.AreEqual(seconds, clip.length, 0.02f, "the game's door speed");
            foreach (var at in new[] { 0f, 0.5f, 1f })
            {
                var want = Gameplay(Mathf.Lerp(from, to, at), out _);
                Pose(bus, clip, clip.length * at);
                foreach (var t in Leaves(bus))
                {
                    var key = PathIn(bus, t);
                    Assert.Less(Quaternion.Angle(want[key], t.localRotation), 1f, $"{key} at {at:0.0} of {clip.name}");
                }
            }
            foreach (var key in closed.Keys) Assert.AreEqual(90f, Quaternion.Angle(closed[key], open[key]), 1f, key + " swings a quarter turn");
        }

        [Test] public void Open_Leaves_Fold_Into_The_Cabin_And_Clear_The_Doorway()
        {
            var clip = Clip(OpenPath);
            var bus = Spawn(R2Path);
            var body = Body(bus); body.Expand(0.1f);
            var leaves = Leaves(bus).Where(t => !t.name.Contains("_LOD")).ToArray();
            Assert.AreEqual(4, leaves.Length);
            var closed = leaves.ToDictionary(t => t, t => t.GetComponent<Renderer>().bounds);
            Pose(bus, clip, clip.length);
            foreach (var t in leaves)
            {
                var now = t.GetComponent<Renderer>().bounds; var was = closed[t];
                string door = t.name.Split('_')[1];
                float middle = bus.GetComponentsInChildren<Transform>(true).First(a => a.name == "Door_" + door).position.z;
                Assert.Less(now.center.x, was.center.x - 0.2f, t.name + " goes inwards, away from the kerb");
                Assert.Greater(Mathf.Abs(now.center.z - middle), Mathf.Abs(was.center.z - middle) + 0.2f, t.name + " leaves the doorway");
                Assert.IsTrue(body.Contains(now.min) && body.Contains(now.max), t.name + " sticks out of the bus: " + now);
            }
        }
    }
}
