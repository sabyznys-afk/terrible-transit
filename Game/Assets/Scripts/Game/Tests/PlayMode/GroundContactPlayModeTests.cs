using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>People's feet and the ground: the planter on a bare figure, then walkers and crew in the demo scene.</summary>
    public class GroundContactPlayModeTests
    {
        /// <summary>A sole this far under the ground counts as sunk; the lower sole this far over it as floating (metres).</summary>
        const float Sunk = 0.03f, Floating = 0.08f;

        Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            FootPlanter.Everywhere = true;          // a test run may draw nothing
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("GroundContactTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            FootPlanter.Everywhere = false;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        static FootPlanter Figure(System.Func<Vector3, float?> ground)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WN/Prefabs/Crew/crew_driver.prefab");
            var figure = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, null);
            var planter = FootPlanter.On(figure, ground);
            figure.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return planter;
        }

        static float Gap(FootPlanter p, Transform foot, float rest, System.Func<Vector3, float?> ground) => foot.position.y - ground(foot.position).Value - rest;
        static float Left(FootPlanter p) => Gap(p, p.LeftFoot, p.LeftRest, p.Ground);
        static float Right(FootPlanter p) => Gap(p, p.RightFoot, p.RightRest, p.Ground);

        static void AssertOnGround(FootPlanter p, string who)
        {
            float l = Left(p), r = Right(p);
            Assert.Greater(Mathf.Min(l, r), -Sunk, who + ": a foot sinks into the ground");
            Assert.Less(Mathf.Min(l, r), Floating, who + ": both feet hang above the ground");
        }

        [UnityTest] public IEnumerator A_Figure_Below_A_Floor_Is_Lifted_By_Bending_Its_Knees_Forward()
        {
            var p = Figure(at => 0.12f);                       // the depot hall's floor, under a figure whose root is at 0
            for (int i = 0; i < 5; i++) yield return null;
            AssertOnGround(p, "on the hall floor");
            Assert.Greater(Mathf.Min(Left(p), Right(p)), -Sunk);
            var animator = p.GetComponent<Animator>();
            var hip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
            var knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position;
            var onLine = hip + Vector3.Project(knee - hip, p.LeftFoot.position - hip);
            Assert.Greater(Vector3.Dot(knee - onLine, p.transform.forward), 0f, "the knee goes forward");
        }

        [UnityTest] public IEnumerator One_Foot_Off_A_Kerb_Reaches_Down_And_The_Other_Stays()
        {
            var p = Figure(at => at.x < 0f ? -0.12f : 0f);      // the road on the left, the pavement on the right
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0f, Left(p), Sunk, "left, down on the road");
            Assert.AreEqual(0f, Right(p), Sunk, "right, on the pavement");
        }

        IEnumerator Load()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
        }

        [UnityTest] public IEnumerator Walkers_Keep_Their_Feet_On_The_Drawn_Street()
        {
            yield return Load();
            _game.CityLifeOn = true;
            yield return null; yield return null;
            var ground = _game.Ground;
            var walkers = _game.Life.Walkers.ToList();
            Assert.Greater(walkers.Count, 5);
            foreach (var w in walkers) w.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            for (int i = 0; i < 10; i++) yield return null;
            float end = Time.time + 2f;
            while (Time.time < end)
            {
                yield return null;
                foreach (var w in walkers)
                {
                    if (!w.gameObject.activeSelf) continue;
                    var at = w.position;
                    float under = ground.Height(at.x, at.z);
                    Assert.AreEqual(under, at.y, 0.14f, "never more than a kerb off");
                    if (Mathf.Abs(under - at.y) < 0.005f) AssertOnGround(w.GetComponent<FootPlanter>(), w.name);
                }
            }
        }

        [UnityTest] public IEnumerator Crew_Off_The_Bus_Stand_On_The_Street()
        {
            yield return Load();
            _game.BoardFromDepot();
            float end = Time.time + 1.5f;
            while (Time.time < end) yield return null;
            var ground = _game.Ground;
            var outside = new List<CrewFigures.Body>();
            foreach (var s in _game.View.Crew)
                if (_game.Figures.Of(new PlayerId(s.Player)) is CrewFigures.Body body && body.Outside) outside.Add(body);
            Assert.Greater(outside.Count, 0, "a shift from the depot starts beside the bus");
            foreach (var body in outside) body.Figure.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            for (int i = 0; i < 20; i++) yield return null;
            foreach (var body in outside)
            {
                var at = body.Root.position;
                Assert.AreEqual(ground.Height(at.x, at.z), at.y, 0.02f, "root on the street");
                AssertOnGround(body.Figure.GetComponent<FootPlanter>(), body.Root.name);
            }
        }
    }
#endif
}
