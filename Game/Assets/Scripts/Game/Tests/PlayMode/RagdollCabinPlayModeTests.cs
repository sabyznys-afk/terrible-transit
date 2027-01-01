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

        /// <summary>Riders thrown while the bus corners at the limit of its tyres, the way the ragdoll demonstration drives it:
        /// standing places down the aisle and by the rails, thrown to either side and along the bus.</summary>
        [UnityTest] public IEnumerator Knees_And_Elbows_Stay_Within_Their_Range_While_The_Bus_Corners_Hard()
        {
            const float Dt = 0.02f, Speed = 9.5f;
            var spots = new[] { new Vector2(0f, -1.55f), new Vector2(0f, 0.1f), new Vector2(0.4f, 1.35f), new Vector2(0.78f, 0.75f) };
            var slips = new[] { new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f), new Vector3(2f, 0f, 3f), new Vector3(-2f, 0f, -3f) };
            var report = new System.Text.StringBuilder();
            float worst = 0f; int escapes = 0;
            foreach (var turn in new[] { 30f, -30f })           // degrees a second: about 5 m/s2 sideways at this speed
                for (int s = 0; s < spots.Length; s++)
                    for (int k = 0; k < slips.Length; k++)
                    {
                        float yaw = 0f; var at = Vector3.zero;
                        _bus.SetPositionAndRotation(at, Quaternion.identity); _shell.Snap(at, Quaternion.identity);
                        var doll = Doll(spots[s].y);
                        doll.transform.localPosition = new Vector3(spots[s].x, _layout.floorY, spots[s].y);
                        yield return null;
                        void Drive()
                        {
                            yaw += turn * Dt; var rotation = Quaternion.Euler(0f, yaw, 0f);
                            at += rotation * Vector3.forward * (Speed * Dt);
                            _bus.SetPositionAndRotation(at, rotation);
                        }
                        for (int i = 0; i < 3; i++) { Drive(); Steps(1); yield return new WaitForFixedUpdate(); }
                        var slip = _bus.TransformDirection(slips[k]);
                        Assert.IsTrue(doll.Knock(_world, p => _shell.PointVelocity(p) + slip, Vector3.zero));
                        for (int i = 0; i < 200; i++) { Drive(); Steps(1); yield return new WaitForFixedUpdate(); }
                        report.AppendLine($"turn {turn} spot {spots[s]} slip {slips[k]}: {doll.WorstJointExcess:0.0} deg {doll.WorstJoint} at {doll.WorstJointAt:0.00} s, peak {doll.PeakSpeed:0.0} m/s, escapes {doll.Escapes}");
                        worst = Mathf.Max(worst, doll.WorstJointExcess); escapes += doll.Escapes;
                        Object.Destroy(doll.gameObject);
                        yield return null;
                    }
            Debug.Log("ragdoll corner sweep\n" + report);
            Assert.Less(worst, 35f, "a joint past its range\n" + report);
            Assert.AreEqual(0, escapes, "left the cabin\n" + report);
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
