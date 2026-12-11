using System.Collections.Generic;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>One bone of a built rig.</summary>
    public sealed class RagdollBone
    {
        public RagdollBoneSpec Spec; public Transform Transform; public Rigidbody Body; public Collider Collider; public CharacterJoint Joint; public int ParentIndex = -1;
        public string Name => Spec.Name;
    }

    /// <summary>
    /// Builds the procedural humanoid ragdoll: a root GameObject with one flat child GameObject per bone (so bodies do not move with a parent body's transform),
    /// each with a Box/Capsule collider, a Rigidbody and (except the pelvis) a CharacterJoint to its parent. The rig starts in the kinematic animated pose.
    /// Self collision is disabled with Physics.IgnoreCollision between every bone pair, so NO extra physics layer (TagManager edit) is needed.
    /// </summary>
    public static class HumanoidRagdollBuilder
    {
        public const int SolverIterations = 20, SolverVelocityIterations = 10;
        /// <summary>Fastest a bone may spin, rad/s. At the 50 Hz step a bone turns at most this times 0.02 s per step, which is what a joint limit has to catch: 20 rad/s (23 degrees a step)
        /// overshot the limits by 42 degrees in the hard-fall test; 7 rad/s (8 degrees a step) overshoots by 5.7 degrees and also stops feet sinking into a braking floor (MEASURED, Unity PlayMode, PhysX PGS, 2026-12-11).</summary>
        public const float MaxAngularVelocity = 7f, BoneLinearDamping = 0.05f, BoneAngularDamping = 0.4f, MaxDepenetrationVelocity = 3f, ProjectionDistance = 0.05f, ProjectionAngle = 10f;
        /// <summary>Stability floor for every principal inertia (kg*m^2) and as a share of the largest axis. PROVISIONAL, not anatomical: light elongated bones otherwise let the
        /// joint solver blow past its limits (measured in Unity PlayMode at 50 Hz: ~130 deg excess without a floor; 12-21 deg with 0.04; 0.02 gave erratic results between runs).</summary>
        public const float MinBoneInertia = 0.04f, MinInertiaShareOfLargest = 0.5f;
        static PhysicsMaterial _mat;
        static PhysicsMaterial Mat { get { if (_mat == null) _mat = new PhysicsMaterial("RagdollBone") { dynamicFriction = 0.6f, staticFriction = 0.6f, bounciness = 0f, hideFlags = HideFlags.HideAndDontSave }; return _mat; } }

        public static RagdollController Build(string name, Vector3 position, Quaternion rotation, Transform parent = null, IBodyBudget budget = null, int bodyId = int.MinValue)
        {
            var rootGo = new GameObject(name); if (parent != null) rootGo.transform.SetParent(parent, false);
            rootGo.transform.SetPositionAndRotation(position, rotation);
            var ctl = rootGo.AddComponent<RagdollController>();
            var bones = new List<RagdollBone>(); var index = new Dictionary<string, int>();
            foreach (var spec in HumanoidSpec.Bones)
            {
                var go = new GameObject(spec.Name); go.transform.SetParent(rootGo.transform, false); go.transform.localPosition = spec.Center; go.transform.localRotation = Quaternion.identity;
                Collider col;
                if (spec.IsBox) { var b = go.AddComponent<BoxCollider>(); b.size = spec.BoxSize; col = b; }
                else { var c = go.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = spec.Radius; c.height = spec.Height; col = c; }
                col.sharedMaterial = Mat;
                var rb = go.AddComponent<Rigidbody>(); rb.mass = spec.Mass; rb.linearDamping = BoneLinearDamping; rb.angularDamping = BoneAngularDamping;
                rb.maxAngularVelocity = MaxAngularVelocity; rb.maxDepenetrationVelocity = MaxDepenetrationVelocity; rb.solverIterations = SolverIterations; rb.solverVelocityIterations = SolverVelocityIterations;
                rb.interpolation = RigidbodyInterpolation.None; rb.collisionDetectionMode = CollisionDetectionMode.Discrete; rb.isKinematic = true; rb.useGravity = true;
                var t = rb.inertiaTensor; float lo = Mathf.Max(Mathf.Max(t.x, Mathf.Max(t.y, t.z)) * MinInertiaShareOfLargest, MinBoneInertia);
                rb.inertiaTensor = new Vector3(Mathf.Max(t.x, lo), Mathf.Max(t.y, lo), Mathf.Max(t.z, lo));
                var bone = new RagdollBone { Spec = spec, Transform = go.transform, Body = rb, Collider = col };
                if (spec.Parent != null)
                {
                    bone.ParentIndex = index[spec.Parent];
                    var j = go.AddComponent<CharacterJoint>(); j.connectedBody = bones[bone.ParentIndex].Body; j.autoConfigureConnectedAnchor = true;
                    j.anchor = go.transform.InverseTransformPoint(rootGo.transform.TransformPoint(spec.Anchor));
                    j.axis = Vector3.up; j.swingAxis = Vector3.right;
                    j.lowTwistLimit = new SoftJointLimit { limit = spec.LowTwist }; j.highTwistLimit = new SoftJointLimit { limit = spec.HighTwist };
                    j.swing1Limit = new SoftJointLimit { limit = spec.Swing1 }; j.swing2Limit = new SoftJointLimit { limit = spec.Swing2 };
                    j.enableProjection = true; j.projectionDistance = ProjectionDistance; j.projectionAngle = ProjectionAngle; j.enablePreprocessing = false; j.enableCollision = false;
                    bone.Joint = j;
                }
                index[spec.Name] = bones.Count; bones.Add(bone);
            }
            for (int i = 0; i < bones.Count; i++) for (int k = i + 1; k < bones.Count; k++) Physics.IgnoreCollision(bones[i].Collider, bones[k].Collider, true);
            ctl.Initialize(bones, budget, bodyId == int.MinValue ? rootGo.GetInstanceID() : bodyId);
            return ctl;
        }
    }
}
