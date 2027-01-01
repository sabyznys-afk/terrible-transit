// Which way a passenger's joints bend and how far (assumed human ranges, not measured). Pure vector maths, so it can be tested
// without a scene. Directions are world space at the moment of the knock; positive flexion is the way the joint really bends.
using UnityEngine;

namespace TerribleTransit.Game
{
    public enum RagdollJoint : byte { None, Spine, Chest, Neck, Shoulder, Elbow, Hip, Knee }

    /// <summary>One joint's range round its hinge (degrees of flexion, from the straight limb) and its play in the other two ways.</summary>
    public readonly struct JointRange
    {
        public readonly float Min, Max, Side, Turn;
        public JointRange(float min, float max, float side, float turn) { Min = min; Max = max; Side = side; Turn = turn; }
    }

    public static class RagdollLimits
    {
        /// <summary>Beyond this bend (degrees) a limb says itself which way its joint folds.</summary>
        public const float ClearBend = 25f;

        public static JointRange Of(RagdollJoint joint)
        {
            switch (joint)
            {
                case RagdollJoint.Spine: return new JointRange(-15f, 40f, 18f, 15f);
                case RagdollJoint.Chest: return new JointRange(-10f, 25f, 15f, 15f);
                case RagdollJoint.Neck: return new JointRange(-35f, 45f, 30f, 35f);
                case RagdollJoint.Shoulder: return new JointRange(-60f, 130f, 75f, 40f);
                case RagdollJoint.Elbow: return new JointRange(-3f, 140f, 4f, 25f);
                case RagdollJoint.Hip: return new JointRange(-20f, 110f, 35f, 20f);
                case RagdollJoint.Knee: return new JointRange(-3f, 140f, 3f, 6f);
                default: return new JointRange(0f, 0f, 0f, 0f);
            }
        }

        /// <summary>The axis about which a positive turn folds the joint. <paramref name="upper"/> and <paramref name="lower"/> run along
        /// the two limbs away from the body's middle (the trunk: upwards), <paramref name="right"/> is the figure's right.</summary>
        public static Vector3 Hinge(RagdollJoint joint, Vector3 upper, Vector3 lower, Vector3 right)
        {
            // knees fold the shin back, spine and head bend forward: positive about the right. Hips, elbows and shoulders fold forward and up.
            float way = joint == RagdollJoint.Knee || joint == RagdollJoint.Spine || joint == RagdollJoint.Chest || joint == RagdollJoint.Neck ? 1f : -1f;
            if (joint == RagdollJoint.Elbow || joint == RagdollJoint.Knee)
            {
                var cross = Vector3.Cross(upper.normalized, lower.normalized);
                if (cross.magnitude > Mathf.Sin(ClearBend * Mathf.Deg2Rad) && (joint == RagdollJoint.Elbow || Vector3.Dot(cross.normalized, right) > 0.5f)) return cross.normalized;
            }
            var flat = Vector3.ProjectOnPlane(right * way, upper.normalized);
            if (flat.sqrMagnitude < 0.04f) flat = Vector3.ProjectOnPlane(Vector3.Cross(upper, Vector3.up), upper.normalized);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(Vector3.forward, upper.normalized);
            return flat.normalized;
        }

        /// <summary>How far the joint is folded now (degrees): the angle between the two limbs in the plane of the hinge.</summary>
        public static float Flexion(Vector3 upper, Vector3 lower, Vector3 hinge)
        {
            var a = Vector3.ProjectOnPlane(upper, hinge); var b = Vector3.ProjectOnPlane(lower, hinge);
            return a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f ? 0f : Vector3.SignedAngle(a, b, hinge);
        }

        /// <summary>
        /// The twist limits of a CharacterJoint whose axis is the hinge, made while the joint is folded by <paramref name="now"/> degrees.
        /// The limits count from the pose at creation, and Unity counts them the other way round from the turn about the axis (the knee of
        /// its own ragdoll wizard is -80..0 about the right). A pose already outside the range keeps a little slack instead of being snapped.
        /// </summary>
        public static void Twist(in JointRange range, float now, out float low, out float high)
        {
            low = Mathf.Clamp(-(range.Max - now), -170f, -2f);
            high = Mathf.Clamp(now - range.Min, 2f, 170f);
        }

        /// <summary>Degrees by which a fold of <paramref name="flexion"/> is past the range; 0 inside it.</summary>
        public static float Excess(in JointRange range, float flexion) => Mathf.Max(0f, range.Min - flexion, flexion - range.Max);
    }
}
