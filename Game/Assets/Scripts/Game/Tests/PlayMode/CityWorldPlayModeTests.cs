using System.Collections;
using NUnit.Framework;
using TerribleTransit.CityGen;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Verifies Demo.unity CityWorld determinism, structural validity, collider-free scenery, and streaming across restarts.</summary>
    public class CityWorldPlayModeTests
    {
        Scene _previous, _isolated;

        [SetUp]
        public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("CityWorldTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        [UnityTest]
        public IEnumerator Demo_CityWorld_Matches_Committed_Manifest_Streams_By_Camera_And_Survives_Restart()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Demo.unity",
                new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null;
            yield return null;

            var game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsNotNull(game, "DemoGame loaded");

            var street = GameObject.Find("Street");
            Assert.IsNotNull(street, "Street root exists");
            Assert.IsEmpty(street.GetComponentsInChildren<Collider>(), "city scenery has no colliders");

            var world = street.GetComponent<CityWorld>();
            Assert.IsNotNull(world, "CityWorld attached to Street");
            Assert.IsNotNull(world.Plan, "CityPlan generated");

            var committed = CityWorld.LoadConfig();
            Assert.AreEqual(committed.Seed, world.Plan.Manifest.Config.Seed, "seed matches committed manifest");
            var manifestText = Resources.Load<TextAsset>("city_manifest");
            Assert.IsNotNull(manifestText, "Resources/city_manifest exists");
            Assert.AreEqual(CityManifest.FromJson(manifestText.text).PlanHash, world.Plan.Manifest.PlanHash, "Unity runtime planHash matches .NET manifest");
            var report = CityValidator.Validate(world.Plan);
            Assert.IsEmpty(report.Issues, string.Join("; ", report.Issues));

            Assert.AreSame(game.Camera, world.Target, "CityWorld targets DemoGame ChaseCamera");
            Assert.Greater(world.TotalTiles, 40, "tiled city generated");
            Assert.Greater(world.ActiveNearTiles, 0, "near tiles active around start");
            Assert.Greater(world.ActiveFarTiles, 0, "far tiles kept low-detail outside radius");
            Assert.AreEqual(0, world.TileLevelAt(new Vector3(0f, 0f, 0f)), "route start tile is Near (level 0)");

            // Move viewpoint north to Z=1700 and step streaming: northern tiles become Near while route start turns Far.
            world.Refresh(new Vector3(0f, 8f, 1700f), int.MaxValue);
            Assert.AreEqual(2, world.TileLevelAt(new Vector3(0f, 0f, 0f)), "route start deactivates to Far when camera is 1.7 km north");
            Assert.AreEqual(0, world.TileLevelAt(new Vector3(0f, 0f, 1700f)), "northern route end activates to Near");

            // Restarting the bus preserves Camera targeting and immediately brings route start back to Near.
            game.Restart();
            yield return null;
            Assert.AreSame(game.Camera, world.Target, "Restart preserves CityWorld camera target");
            Assert.AreEqual(0, world.TileLevelAt(new Vector3(0f, 0f, 0f)), "Restart refreshes route start tile to Near immediately");
        }
    }
}
