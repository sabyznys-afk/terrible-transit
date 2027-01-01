using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>Which way joints bend, and who holds on: the pure part of the ragdoll and balance changes.</summary>
    public class RagdollLimitsTests
    {
        static readonly Vector3 Right = Vector3.right, Down = Vector3.down, Up = Vector3.up, Ahead = Vector3.forward;

        [Test] public void A_Knee_Folds_The_Shin_Back_And_An_Elbow_The_Forearm_Forward()
        {
            var knee = RagdollLimits.Hinge(RagdollJoint.Knee, Down, Down, Right);
            Assert.Less(Vector3.Dot(Vector3.Cross(knee, Down), Ahead), -0.99f);
            var elbow = RagdollLimits.Hinge(RagdollJoint.Elbow, Down, Down, Right);
            Assert.Greater(Vector3.Dot(Vector3.Cross(elbow, Down), Ahead), 0.99f);
            var hip = RagdollLimits.Hinge(RagdollJoint.Hip, Down, Down, Right);
            Assert.Greater(Vector3.Dot(Vector3.Cross(hip, Down), Ahead), 0.99f, "a thigh lifts forward");
            var spine = RagdollLimits.Hinge(RagdollJoint.Spine, Up, Up, Right);
            Assert.Greater(Vector3.Dot(Vector3.Cross(spine, Up), Ahead), 0.99f, "a back bends forward");
        }

        [Test] public void Flexion_Is_Measured_The_Way_The_Joint_Bends_Also_When_It_Is_Already_Bent()
        {
            var bent = new Vector3(0f, -0.5f, -0.866f);       // a shin 60 degrees back
            var knee = RagdollLimits.Hinge(RagdollJoint.Knee, Down, bent, Right);
            Assert.AreEqual(60f, RagdollLimits.Flexion(Down, bent, knee), 0.1f);
            var raised = new Vector3(0f, 0.5f, 0.866f);       // a forearm lifted 120 degrees
            var elbow = RagdollLimits.Hinge(RagdollJoint.Elbow, Down, raised, Right);
            Assert.AreEqual(120f, RagdollLimits.Flexion(Down, raised, elbow), 0.1f);
        }

        [Test] public void The_Limits_Count_From_The_Pose_The_Joint_Is_Made_In()
        {
            var knee = RagdollLimits.Of(RagdollJoint.Knee);
            RagdollLimits.Twist(knee, 0f, out float low, out float high);
            Assert.AreEqual(-knee.Max, low, 0.01f); Assert.AreEqual(-knee.Min, high, 0.01f);
            RagdollLimits.Twist(knee, 90f, out low, out high);
            Assert.AreEqual(-(knee.Max - 90f), low, 0.01f, "less room to fold further");
            Assert.AreEqual(90f - knee.Min, high, 0.01f, "and all the way back to straight");
            RagdollLimits.Twist(knee, 160f, out low, out high);
            Assert.Less(low, 0f); Assert.Greater(high, 0f);
            Assert.AreEqual(0f, RagdollLimits.Excess(knee, 70f));
            Assert.AreEqual(17f, RagdollLimits.Excess(knee, -20f), 0.01f);
        }

        [Test] public void Some_Riders_Do_Not_Bother_To_Hold_On_But_All_Brace_Against_A_Gentle_Long_Push()
        {
            int careless = 0;
            for (int id = 0; id < 100; id++) if (RiderBalance.Careless(id)) careless++;
            Assert.AreEqual(30, careless);
            Assert.IsFalse(RiderBalance.Careless(700)); Assert.IsTrue(RiderBalance.Careless(705));

            var gentle = new RiderBalance(); bool braced = false;
            for (int i = 0; i < 50; i++) braced |= gentle.Braces(0.02f, 2f, 1f);
            Assert.IsTrue(braced, "a second of gentle braking");
            var hard = new RiderBalance(); braced = false;
            for (int i = 0; i < 100; i++) braced |= hard.Braces(0.02f, Mathf.Min(5f, i * 0.4f), 1f);      // a full pedal ramps in a quarter of a second
            Assert.IsFalse(braced, "no time to take hold in an emergency stop");
        }
    }
}
