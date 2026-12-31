using System.Collections;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>The layer on top of the clips: the free arm, the head, and two walkers who are not on the same foot.</summary>
    public class PassengerMannerPlayModeTests
    {
        Scene _scene; bool _cull;

        [SetUp] public void SetUp() { _cull = PassengerFigure.CullOffscreen; PassengerFigure.CullOffscreen = false; _scene = SceneManager.CreateScene("PassengerManner", new CreateSceneParameters(LocalPhysicsMode.Physics3D)); }
        [UnityTearDown] public IEnumerator TearDown() { PassengerFigure.CullOffscreen = _cull; yield return SceneManager.UnloadSceneAsync(_scene); }

        PassengerFigure Spawn(int id, float x = 0f)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WN/Prefabs/Passengers/carl.prefab");
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            var figure = Object.Instantiate(prefab, new Vector3(x, 0f, 0f), Quaternion.identity).GetComponent<PassengerFigure>();
            figure.Dress(0);
            figure.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            figure.Live(PassengerManner.For(id, "carl"), id);
            SceneManager.SetActiveScene(previous);
            return figure;
        }

        [UnityTest] public IEnumerator The_Rail_Arm_Hangs_Until_There_Is_Something_To_Hold()
        {
            var f = Spawn(1);
            f.Set(PassengerPose.idle_hold_rail);
            yield return new WaitForSeconds(0.8f);
            var shoulder = f.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var hand = f.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            Assert.Less(hand.position.y, shoulder.position.y - 0.25f, "not up in the air");
            var grip = shoulder.position + new Vector3(0.08f, 0.28f, 0.18f);
            f.HoldGrip = grip;
            yield return new WaitForSeconds(0.8f);
            Assert.Less(Vector3.Distance(hand.position, grip), 0.1f, "and on the rail when they take hold");
        }

        [UnityTest] public IEnumerator The_Head_Turns_To_Where_They_Look_In_Its_Own_Time()
        {
            var f = Spawn(1);
            yield return new WaitForSeconds(0.5f);
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            var before = head.rotation;
            f.LookAt(head.position + new Vector3(2f, 0f, 1.5f));
            yield return null;
            Assert.Less(Mathf.Abs(f.HeadTurn.x), 40f, "no snap");
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(f.HeadTurn.x, 40f);
            Assert.Greater(Quaternion.Angle(before, head.rotation), 20f);
        }

        [UnityTest] public IEnumerator Two_Who_Set_Off_Together_Do_Not_Keep_Step()
        {
            var a = Spawn(1); var b = Spawn(2, 1f);
            yield return null;
            a.Set(PassengerPose.walk); b.Set(PassengerPose.walk);
            yield return new WaitForSeconds(0.5f);
            float apart = Mathf.Abs(a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f - b.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f);
            Assert.Greater(Mathf.Min(apart, 1f - apart), 0.2f);
        }

        // what SkeletonRagdoll does around a fall: figure and animator off, bones moved, both on again, then the get-up
        static void Lay(PassengerFigure f, float pitch)
        {
            f.enabled = false; f.Animator.enabled = false;
            var hips = f.Animator.GetBoneTransform(HumanBodyBones.Hips);
            hips.rotation = Quaternion.AngleAxis(pitch, f.transform.right) * hips.rotation;
            hips.position = f.transform.position + Vector3.up * 0.15f;
            f.Animator.enabled = true; f.enabled = true;
        }

        [UnityTest] public IEnumerator Somebody_Left_On_Their_Front_Gets_Up_From_Their_Front()
        {
            var f = Spawn(3);
            yield return new WaitForSeconds(0.5f);
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            float standing = head.position.y;
            var manner = f.Manner; var face = f.Face;
            Lay(f, 90f);
            Assert.AreEqual(PassengerPose.idle, f.Pose, "being switched off and on forgets nothing");
            Assert.AreEqual(face, f.Face); Assert.AreEqual(manner.WalkPhase, f.Manner.WalkPhase); Assert.IsTrue(f.Alive);
            f.Play(PassengerPose.get_up, 1.33f);
            Assert.IsTrue(f.RisingFaceDown);
            yield return null;
            Assert.Less(head.position.y, standing * 0.75f, "starts near the floor");
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(head.position.y, standing * 0.9f, "and ends standing");
        }

        [UnityTest] public IEnumerator Somebody_On_Their_Back_Gets_The_Clip()
        {
            var f = Spawn(3);
            yield return new WaitForSeconds(0.5f);
            Lay(f, -90f);
            f.Play(PassengerPose.get_up, 1.33f);
            Assert.IsFalse(f.RisingFaceDown);
        }
    }
#endif
}
