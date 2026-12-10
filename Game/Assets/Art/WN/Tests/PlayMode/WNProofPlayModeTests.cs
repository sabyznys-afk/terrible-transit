#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.WN.Tests
{
    /// <summary>
    /// Plays the generated WN01 proof scenes. Editor only: the scenes are not in the build settings.
    /// Any error or exception log fails a test through the test framework.
    /// </summary>
    public class WNProofPlayModeTests
    {
        const string Scenes = "Assets/Art/WN/Scenes/";
        const float Step = 1f / 48f;

        [SetUp]
        public void FixedFrameTime() => Time.captureDeltaTime = Step;

        [TearDown]
        public void RestoreFrameTime() => Time.captureDeltaTime = 0f;

        static IEnumerator Load(string name)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scenes + name + ".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
        }

        static void AssertSceneRenders()
        {
            Assert.IsNotNull(Camera.main, "no main camera");
            var renderers = Object.FindObjectsByType<Renderer>().Where(r => r.enabled).ToArray();
            Assert.IsNotEmpty(renderers);
            foreach (var r in renderers)
            foreach (var m in r.sharedMaterials)
            {
                Assert.IsNotNull(m, "missing material on " + r.name);
                Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name, r.name);
            }
        }

        [UnityTest]
        public IEnumerator BusSceneLoads()
        {
            yield return Load("WN_BusProof");
            AssertSceneRenders();
            var lods = Object.FindObjectsByType<LODGroup>();
            Assert.AreEqual(1, lods.Length);
            Assert.AreEqual(3, lods[0].GetLODs().Length);
            var colliders = lods[0].GetComponentsInChildren<MeshCollider>();
            Assert.Greater(colliders.Length, 0);
            Assert.IsTrue(colliders.All(c => c.convex && c.sharedMesh != null));
            // The colliders exist for physics too: a ray from above hits the bus.
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(0f, 10f, 0f), Vector3.down, out var hit, 20f));
            Assert.IsTrue(hit.collider.name.StartsWith("UCX_"), hit.collider.name);
        }

        [UnityTest]
        public IEnumerator PassengerSceneLoads()
        {
            yield return Load("WN_PassengerProof");
            AssertSceneRenders();
            Assert.AreEqual(2, Object.FindObjectsByType<Animator>().Length);
        }

        [UnityTest]
        public IEnumerator StreetSceneLoads()
        {
            yield return Load("WN_StreetProof");
            AssertSceneRenders();
            var street = GameObject.Find("Street");
            Assert.IsNotNull(street);
            Assert.Greater(street.transform.childCount, 50);
            Assert.AreEqual(1, Object.FindObjectsByType<LODGroup>().Count(g => g.name.StartsWith("TT_CityBus")), "bus in the street");
            Assert.AreEqual(2, Object.FindObjectsByType<Animator>().Length, "passengers in the street");
        }

        sealed class Motion
        {
            public readonly Dictionary<string, float> BoneTravel = new Dictionary<string, float>();
            public float MaxVertexMove;
            public int MovedVertices;
            public int Vertices;
            public float NormalizedAdvance;
        }

        /// <summary>Lets the Animator run on its own and measures bone travel (peak to peak) and baked vertex motion.</summary>
        static IEnumerator Record(Animator animator, string state, float seconds, Motion motion)
        {
            var smr = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = animator.GetComponentsInChildren<Transform>()
                .Where(t => new[] { "pelvis", "chest", "head", "foot_L", "foot_R", "forearm_L", "forearm_R" }.Contains(t.name))
                .ToDictionary(t => t.name);
            var info = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(info.IsName(state), "expected state " + state);
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            Assert.AreEqual(1, clips.Length);
            StringAssert.Contains(state, clips[0].clip.name);

            var seen = bones.ToDictionary(b => b.Key, b => new List<Vector3> { animator.transform.InverseTransformPoint(b.Value.position) });
            var baked = new Mesh();
            smr.BakeMesh(baked);
            var first = baked.vertices;
            var most = new float[first.Length];
            foreach (var name in bones.Keys) motion.BoneTravel[name] = 0f;

            for (var t = 0f; t < seconds; t += Step)
            {
                yield return null;
                foreach (var bone in bones)
                {
                    // Largest distance between any two samples: independent of the phase the recording starts in.
                    var position = animator.transform.InverseTransformPoint(bone.Value.position);
                    foreach (var earlier in seen[bone.Key])
                        motion.BoneTravel[bone.Key] = Mathf.Max(motion.BoneTravel[bone.Key], Vector3.Distance(position, earlier));
                    seen[bone.Key].Add(position);
                }
                smr.BakeMesh(baked);
                var now = baked.vertices;
                for (var i = 0; i < now.Length; i++) most[i] = Mathf.Max(most[i], Vector3.Distance(now[i], first[i]));
            }
            motion.Vertices = first.Length;
            motion.MaxVertexMove = most.Max();
            motion.MovedVertices = most.Count(d => d > 0.001f);
            motion.NormalizedAdvance = animator.GetCurrentAnimatorStateInfo(0).normalizedTime - info.normalizedTime;
            Object.Destroy(baked);

            TestContext.WriteLine($"{state}: advanced {motion.NormalizedAdvance:F2} loops, max vertex move {motion.MaxVertexMove:F4} m, " +
                                  $"{motion.MovedVertices}/{motion.Vertices} vertices moved over 1 mm, bones " +
                                  string.Join(", ", motion.BoneTravel.Select(b => $"{b.Key}={b.Value:F4}")));
        }

        static Animator Find(string name)
        {
            var go = GameObject.Find(name);
            Assert.IsNotNull(go, name);
            return go.GetComponent<Animator>();
        }

        [UnityTest]
        public IEnumerator WalkClipMovesBonesAndSkin()
        {
            yield return Load("WN_PassengerProof");
            var animator = Find("PassengerWalk");
            yield return null;
            var motion = new Motion();
            yield return Record(animator, "walk", 1.25f, motion);

            Assert.Greater(motion.NormalizedAdvance, 1f, "walk did not loop");
            // Manifest: foot_L travels at least 0.42 m.
            Assert.Greater(motion.BoneTravel["foot_L"], 0.42f);
            Assert.Greater(motion.BoneTravel["foot_R"], 0.42f);
            Assert.Greater(motion.BoneTravel["forearm_L"], 0.03f);
            Assert.Greater(motion.BoneTravel["forearm_R"], 0.03f);
            Assert.Greater(motion.MaxVertexMove, 0.2f);
            Assert.Greater(motion.MovedVertices, motion.Vertices * 9 / 10);
        }

        [UnityTest]
        public IEnumerator IdleClipMovesSkinSlightly()
        {
            yield return Load("WN_PassengerProof");
            var animator = Find("PassengerWalk");
            animator.SetBool("Walking", false);
            // Let the 0.2 s transition finish.
            for (var i = 0; i < 24; i++) yield return null;
            var motion = new Motion();
            yield return Record(animator, "idle", 4.1f, motion);

            Assert.Greater(motion.NormalizedAdvance, 1f, "idle did not loop");
            Assert.Greater(motion.BoneTravel["chest"], 0.001f);
            Assert.Greater(motion.MaxVertexMove, 0.01f);
            Assert.Less(motion.MaxVertexMove, 0.1f, "idle should stay small");
            Assert.Less(motion.BoneTravel["foot_L"], 0.02f, "feet should stay planted");
            Assert.Greater(motion.MovedVertices, 100);
        }
    }
}
#endif
