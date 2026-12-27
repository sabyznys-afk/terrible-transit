using TerribleTransit.Game;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.WN.Editor
{
    /// <summary>The one capsule each character prefab carries (the asset criteria ask for it). A trigger: characters are moved by code. The
    /// demo spawns figures as picture only and removes it (RouteScenery.Spawn); the ragdoll adds its own bone colliders.</summary>
    public static class CharacterColliders
    {
        const float CrewHeight = 1.8f, CrewRadius = 0.3f, PassengerRadius = 0.28f;

        public static void Fit(GameObject root, bool crew)
        {
            var capsule = root.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = root.AddComponent<CapsuleCollider>();
            float height = crew ? CrewHeight : BodyHeight(root);
            capsule.isTrigger = true; capsule.direction = 1;
            capsule.radius = crew ? CrewRadius : PassengerRadius;
            capsule.height = height; capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }

        static float BodyHeight(GameObject root)
        {
            float top = 0f;
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                top = Mathf.Max(top, skin.bounds.max.y - root.transform.position.y);
            return top;
        }

        /// <summary>Adds the capsule to the prefabs that are already built, without rebuilding them or their controller.</summary>
        [MenuItem("Terrible Transit/Fit the character colliders")]
        public static void FitAll()
        {
            foreach (var name in PassengerBuilder.Names) FitPrefab($"{PassengerBuilder.Prefabs}/{name}.prefab", false);
            foreach (var name in PassengerBuilder.CrewNames) FitPrefab($"{PassengerBuilder.CrewPrefabs}/{name}.prefab", true);
        }

        static void FitPrefab(string path, bool crew)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { Fit(root, crew); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
