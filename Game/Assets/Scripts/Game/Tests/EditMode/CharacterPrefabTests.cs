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
