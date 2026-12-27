using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>G03/G07: the collider every character prefab has to carry (Documentation/ASSET_ACCEPTANCE_CRITERIA.md).</summary>
    public class CharacterPrefabTests
    {
        static readonly string[] Passengers = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron", "tina", "ian", "sid" };
        static readonly string[] Crew = { "crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof", "crew_entertainer", "crew_supervisor" };

        static CapsuleCollider OnlyCapsule(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            var colliders = prefab.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, colliders.Length, path + " carries one collider");
            var capsule = colliders[0] as CapsuleCollider;
            Assert.IsNotNull(capsule, path + " collider is a capsule");
            Assert.AreSame(prefab, capsule.gameObject, path + " capsule sits on the root");
            Assert.IsTrue(capsule.isTrigger, path + " capsule must not push the bus or the ragdoll: movement is kinematic");
            Assert.AreEqual(1, capsule.direction, path + " capsule stands upright");
            Assert.AreEqual(capsule.height * 0.5f, capsule.center.y, 0.02f, path + " capsule stands on the floor");
            return capsule;
        }

        static IEnumerable Characters()
        {
            foreach (var n in Passengers) yield return "Passengers/" + n;
            foreach (var n in Crew) yield return "Crew/" + n;
        }

        /// <summary>What only Unity can say about the import: the Humanoid avatar really is valid, and the drawn feet meet the floor.</summary>
        [TestCaseSource(nameof(Characters))]
        public void Has_A_Valid_Humanoid_Avatar_And_Stands_On_The_Floor(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/Prefabs/{name}.prefab");
            Assert.IsNotNull(prefab, name);
            var body = Object.Instantiate(prefab); var mesh = new Mesh();
            try
            {
                var animator = body.GetComponent<Animator>();
                Assert.IsNotNull(animator, name); Assert.IsNotNull(animator.avatar, name + " has an avatar");
                Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, name + " avatar is a valid Humanoid");
                var skin = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(k => k.name == "body");
                skin.BakeMesh(mesh, true);
                float low = mesh.vertices.Min(v => (skin.transform.position + skin.transform.rotation * v).y) - body.transform.position.y;
                Assert.That(low, Is.InRange(-0.03f, 0.03f), name + " lowest point of the body above the root");
            }
            finally { Object.DestroyImmediate(body); Object.DestroyImmediate(mesh); }
        }

        [TestCaseSource(nameof(Passengers))]
        public void Passenger_Has_A_Capsule_Around_Its_Body(string name)
        {
            var capsule = OnlyCapsule($"Assets/Art/WN/Prefabs/Passengers/{name}.prefab");
            var prefab = capsule.gameObject;
            float top = 0f;
            foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                top = Mathf.Max(top, skin.bounds.max.y - prefab.transform.position.y);
            Assert.AreEqual(top, capsule.height, 0.08f, name + " capsule is as tall as the body");
            Assert.That(capsule.radius, Is.InRange(0.2f, 0.4f), name);
        }

        [TestCaseSource(nameof(Crew))]
        public void Crew_Has_The_Capsule_From_The_Acceptance_Table(string name)
        {
            var capsule = OnlyCapsule($"Assets/Art/WN/Prefabs/Crew/{name}.prefab");
            Assert.AreEqual(1.8f, capsule.height, 0.001f, name);
            Assert.AreEqual(0.3f, capsule.radius, 0.001f, name);
        }
    }
}
