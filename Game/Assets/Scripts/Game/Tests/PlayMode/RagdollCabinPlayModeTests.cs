using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Crew;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>A loose body in the cabin: joints that bend the right way, going with the bus when it is moved, running into people.</summary>
    public class RagdollCabinPlayModeTests
    {
        Scene _scene; Transform _bus, _world; CrewLayout _layout; RagdollWorld _shell; GameObject _model;

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("RagdollCabin", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = new GameObject("Bus").transform; _world = new GameObject("World").transform;
            SceneManager.SetActiveScene(previous);
            _model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WN/Prefabs/Passengers/stan.prefab");
            _layout = CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json"));
            _shell = new RagdollWorld(_layout, _world); _shell.Snap(Vector3.zero, Quaternion.identity);
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        SkeletonRagdoll Doll(float z)
        {
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            var g = RouteScenery.Spawn(_model, new Vector3(0f, _layout.floorY, z), Quaternion.identity, _bus);
            SceneManager.SetActiveScene(previous);
            var doll = g.AddComponent<SkeletonRagdoll>(); doll.Cabin = _shell;
            return doll;
        }

        void Steps(int n) { var ps = _scene.GetPhysicsScene(); for (int i = 0; i < n; i++) { _shell.Follow(_bus.position, _bus.rotation, 0.02f); ps.Simulate(0.02f); } }

        [UnityTest] public IEnumerator Knees_And_Elbows_Stay_Within_Their_Range_Through_Hard_Falls()
        {
            var dolls = new List<SkeletonRagdoll> { Doll(-1f), Doll(1.5f) };
            yield return null;
            Assert.IsTrue(dolls[0].Knock(_world, new Vector3(0f, 0f, 4f), Vector3.zero));
            Assert.IsTrue(dolls[1].Knock(_world, new Vector3(3f, 0f, -3f), Vector3.zero));
            for (int frame = 0; frame < 120; frame++) { Steps(1); yield return new WaitForFixedUpdate(); }
            foreach (var d in dolls)
            {
                // a knee that bends the wrong way reads near its whole range here
                Assert.Less(d.WorstJointExcess, 35f, "joint past its range by " + d.WorstJointExcess);
                Assert.AreEqual(0, d.Escapes, "left the cabin");
            }
        }

        [UnityTest] public IEnumerator A_Loose_Body_Goes_With_The_Bus_When_It_Is_Put_Somewhere_Else()
        {
            var doll = Doll(0f); yield return null;
            Assert.IsTrue(doll.Knock(_world, Vector3.zero, Vector3.zero));
            Steps(50);
            var before = _shell.ToLocal(doll.Pelvis.position);
            _bus.SetPositionAndRotation(new Vector3(200f, 0f, -40f), Quaternion.Euler(0f, 130f, 0f));
            _shell.Snap(_bus.position, _bus.rotation);
            Assert.Less(Vector3.Distance(before, _shell.ToLocal(doll.Pelvis.position)), 0.05f);
            Assert.IsFalse(_shell.Outside(_shell.ToLocal(doll.Pelvis.position)));
        }

        [UnityTest] public IEnumerator A_Falling_Body_Runs_Into_A_Standing_Person_Instead_Of_Through_Them()
        {
            var doll = Doll(-1f); yield return null;
            _shell.BeginPeople();
            for (int i = -1; i <= 1; i++) _shell.Person(i, new Vector3(i * 0.3f, _layout.floorY, 0f), 0.1f, 1.5f);      // across the whole aisle
            _shell.EndPeople();
            Assert.AreEqual(3, _shell.PeopleNow);
            Assert.IsTrue(doll.Knock(_world, new Vector3(0f, 0f, 3f), Vector3.zero));
            for (int i = 0; i < 100; i++)
            {
                Steps(1);
                Assert.Less(_shell.ToLocal(doll.Pelvis.position).z, 0f, "went through the person");
            }
            _shell.BeginPeople(); _shell.EndPeople();
            Assert.AreEqual(0, _shell.PeopleNow);
        }
    }
#endif
}
