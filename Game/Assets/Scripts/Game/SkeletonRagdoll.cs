using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Physics for the skeleton of a VISIBLE passenger (the animated, skinned humanoid): when it is knocked the animator stops, the twelve main bones
    /// get capsule colliders, rigid bodies and joints, and the very mesh the player sees tumbles on the bus floor. After a moment the physics parts are
    /// removed again, the animator plays the get-up and the pose is blended from the lying pose into the animation. Built on demand and torn down afterwards,
    /// so a standing passenger carries no physics cost.
    /// This is the same idea as <see cref="HumanoidRagdollBuilder"/> (the tested standalone rig) but drives the real bones; the masses, radii and joint limits
    /// are PROVISIONAL (assumed, tuned by eye, not anatomical). Presentation only: the shift simulation never sees a ragdoll.
    /// </summary>
    public sealed class SkeletonRagdoll : MonoBehaviour
    {
        public enum Phase { Animated, Ragdoll, Blending }

        public const float MinSeconds = 0.9f, SettledSpeed = 0.5f, BlendSeconds = 0.45f;
        /// <summary>Longest a figure stays down (s), and after a hard fall when nobody helps (assumed).</summary>
        public const float MaxSeconds = 6f, HardSeconds = 10f;
        /// <summary>The blend into the get-up moves the body to where it stands at no more than about this (m/s), taking at most MaxBlendSeconds.</summary>
        public const float BlendSpeed = 1.2f, MaxBlendSeconds = 1.5f;

        sealed class Part
        {
            public HumanBodyBones Id, Child; public Transform Bone; public float Radius, Mass, Swing, Twist; public Rigidbody Body; public CharacterJoint Joint; public Collider Col;
            public Quaternion Saved; public Vector3 SavedPos;
        }
        static readonly (HumanBodyBones id, HumanBodyBones child, float radius, float mass, float swing, float twist)[] Spec =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Spine, 0.12f, 10f, 0f, 0f),
            (HumanBodyBones.Spine, HumanBodyBones.Chest, 0.11f, 8f, 25f, 15f),
            (HumanBodyBones.Chest, HumanBodyBones.Head, 0.12f, 12f, 25f, 15f),
            (HumanBodyBones.Head, HumanBodyBones.LastBone, 0.09f, 5f, 40f, 30f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.045f, 2f, 70f, 30f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.04f, 1.5f, 70f, 10f),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.045f, 2f, 70f, 30f),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.04f, 1.5f, 70f, 10f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.07f, 8f, 60f, 20f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.055f, 4f, 70f, 5f),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.07f, 8f, 60f, 20f),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.055f, 4f, 70f, 5f),
        };

        /// <summary>B04: a tumbling figure is one dynamic root. Kind LooseObject, so it never takes one of the simulation's 12 active passengers.</summary>
        public IBodyBudget Budget;
        public int RootId;
        IBodyBudget _held;
        public Phase Current { get; private set; } = Phase.Animated;
        /// <summary>Seconds in the current phase.</summary>
        public float Elapsed { get; private set; }
        public int BodyCount => _parts.Count;
        /// <summary>How long this figure's blend into the get-up takes.</summary>
        public float BlendFor { get; private set; } = BlendSeconds;
        /// <summary>True when the bones cannot be found (not a humanoid): nothing happens, the caller keeps its animated fall.</summary>
        public bool Usable => _animator != null && _animator.isHuman && _animator.avatar != null && _animator.avatar.isValid;
        public Transform Pelvis => _animator != null ? _animator.GetBoneTransform(HumanBodyBones.Hips) : null;

        Animator _animator; AnimatorCullingMode _cull; Transform _home; float _homeY; readonly List<Part> _parts = new List<Part>();
        SkinnedMeshRenderer[] _skins; bool[] _skinOffscreen; static PhysicsMaterial _mat;

        void Awake() { _animator = GetComponent<Animator>(); if (_animator == null) _animator = GetComponentInChildren<Animator>(); }

        static PhysicsMaterial Mat => _mat != null ? _mat : _mat = new PhysicsMaterial("PassengerBone") { dynamicFriction = 0.7f, staticFriction = 0.7f, bounciness = 0f, hideFlags = HideFlags.HideAndDontSave };

        /// <summary>Stop animating and let the bones fall. <paramref name="world"/> is where the figure lives while it tumbles (not a child of the moving bus).
        /// <paramref name="velocity"/> is what the bus was doing (m/s) and the passenger inherits; <paramref name="impulse"/> is the extra shove (N*s).</summary>
        public bool Knock(Transform world, Vector3 velocity, Vector3 impulse) => IsFinite(velocity) && Knock(world, _ => velocity, impulse);

        /// <summary>The same with a starting velocity for each body part: <paramref name="velocityAt"/> is asked for the velocity at the part's centre of mass.</summary>
        public bool Knock(Transform world, System.Func<Vector3, Vector3> velocityAt, Vector3 impulse)
        {
            if (Current != Phase.Animated || !Usable) return false;
            if (velocityAt == null || !IsFinite(impulse)) return false;
            _home = transform.parent; _homeY = transform.localPosition.y;
            _parts.Clear();
            foreach (var s in Spec)
            {
                var bone = _animator.GetBoneTransform(s.id); if (bone == null) { _parts.Clear(); return false; }
                _parts.Add(new Part { Id = s.id, Child = s.child, Bone = bone, Radius = s.radius, Mass = s.mass, Swing = s.swing, Twist = s.twist });
            }
            if (Budget != null)
            {
                if (!Budget.TryAcquire(BodyKind.LooseObject, RootId, 0, out _)) { _parts.Clear(); return false; }      // full: the caller plays the animated fall
                _held = Budget;
            }
            _cull = _animator.cullingMode; _animator.enabled = false;
            transform.SetParent(world, true);
            _skins = GetComponentsInChildren<SkinnedMeshRenderer>(true); _skinOffscreen = new bool[_skins.Length];
            for (int i = 0; i < _skins.Length; i++) { _skinOffscreen[i] = _skins[i].updateWhenOffscreen; _skins[i].updateWhenOffscreen = true; }
            BuildBodies();
            float total = 0f; foreach (var p in _parts) total += p.Mass;
            foreach (var p in _parts)
            {
                var velocity = velocityAt(p.Body.worldCenterOfMass);
                p.Body.linearVelocity = IsFinite(velocity) ? velocity : Vector3.zero; p.Body.AddForce(impulse * (p.Mass / total), ForceMode.Impulse);
            }
            Current = Phase.Ragdoll; Elapsed = 0f; return true;
        }

        static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        void BuildBodies()
        {
            Part Ancestor(Part p) { for (var t = p.Bone.parent; t != null; t = t.parent) foreach (var q in _parts) if (q.Bone == t) return q; return null; }
            foreach (var p in _parts)
            {
                // the capsule runs from this bone to its child bone (the head, which has none, gets a short one upward)
                var childT = p.Child == HumanBodyBones.LastBone ? null : _animator.GetBoneTransform(p.Child);
                Vector3 v = childT != null ? p.Bone.InverseTransformPoint(childT.position) : p.Bone.InverseTransformDirection(Vector3.up) * 0.2f;
                int axis = Mathf.Abs(v.x) >= Mathf.Abs(v.y) && Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? 0 : Mathf.Abs(v.y) >= Mathf.Abs(v.z) ? 1 : 2;
                float scale = Mathf.Max(0.0001f, p.Bone.lossyScale.x);
                var c = p.Bone.gameObject.AddComponent<CapsuleCollider>(); c.direction = axis; c.center = v * 0.5f;
                c.radius = p.Radius / scale; c.height = Mathf.Max(v.magnitude, 2f * c.radius + 0.01f / scale); c.sharedMaterial = Mat; p.Col = c;
                var rb = p.Bone.gameObject.AddComponent<Rigidbody>(); rb.mass = p.Mass; rb.linearDamping = HumanoidRagdollBuilder.BoneLinearDamping; rb.angularDamping = HumanoidRagdollBuilder.BoneAngularDamping;
                rb.maxAngularVelocity = HumanoidRagdollBuilder.MaxAngularVelocity; rb.maxDepenetrationVelocity = HumanoidRagdollBuilder.MaxDepenetrationVelocity;
                rb.solverIterations = HumanoidRagdollBuilder.SolverIterations; rb.solverVelocityIterations = HumanoidRagdollBuilder.SolverVelocityIterations;
                rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var t = rb.inertiaTensor; float lo = Mathf.Max(Mathf.Max(t.x, Mathf.Max(t.y, t.z)) * HumanoidRagdollBuilder.MinInertiaShareOfLargest, HumanoidRagdollBuilder.MinBoneInertia);
                rb.inertiaTensor = new Vector3(Mathf.Max(t.x, lo), Mathf.Max(t.y, lo), Mathf.Max(t.z, lo));
                p.Body = rb;
            }
            foreach (var p in _parts)
            {
                var parent = Ancestor(p); if (parent == null) continue;
                var j = p.Bone.gameObject.AddComponent<CharacterJoint>(); j.connectedBody = parent.Body; j.autoConfigureConnectedAnchor = true; j.anchor = Vector3.zero;
                var cap = (CapsuleCollider)p.Col; var dir = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
                if (Vector3.Dot(dir, cap.center) < 0f) dir = -dir;
                j.axis = dir; j.swingAxis = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                j.lowTwistLimit = new SoftJointLimit { limit = -p.Twist }; j.highTwistLimit = new SoftJointLimit { limit = p.Twist };
                j.swing1Limit = new SoftJointLimit { limit = p.Swing }; j.swing2Limit = new SoftJointLimit { limit = p.Swing * 0.7f };
                j.enableProjection = true; j.projectionDistance = HumanoidRagdollBuilder.ProjectionDistance; j.projectionAngle = HumanoidRagdollBuilder.ProjectionAngle;
                j.enablePreprocessing = false; j.enableCollision = false; p.Joint = j;
            }
            for (int i = 0; i < _parts.Count; i++) for (int k = i + 1; k < _parts.Count; k++) Physics.IgnoreCollision(_parts[i].Col, _parts[k].Col, true);
        }

        /// <summary>The rig lay still long enough (or long enough at all) to get up.</summary>
        public bool ReadyToRecover => IsReadyToRecover(Vector3.zero);

        /// <summary>Same, but "lying still" is measured against the floor: pass the velocity of the bus (the shell) so a body at rest on a moving bus counts as settled.</summary>
        public bool IsReadyToRecover(Vector3 floorVelocity)
        {
            if (Current != Phase.Ragdoll) return false;
            if (Elapsed >= MaxSeconds) return true;
            if (Elapsed < MinSeconds) return false;
            return Settled(_ => floorVelocity);
        }

        /// <summary>Every body part lies still against the floor under it (the bus's velocity at that point).</summary>
        public bool Settled(System.Func<Vector3, Vector3> floorVelocityAt)
        {
            foreach (var p in _parts) if (p.Body != null && (p.Body.linearVelocity - floorVelocityAt(p.Body.worldCenterOfMass)).sqrMagnitude > SettledSpeed * SettledSpeed) return false;
            return true;
        }

        /// <summary>Remove the physics, stand the figure up where the pelvis lies (inside the cabin), play the get-up and blend into it.</summary>
        public void Recover(Transform bus, float halfWidth, float halfLength, System.Action<Animator> playGetUp)
        {
            if (Current != Phase.Ragdoll) return;
            var parent = bus != null ? bus : _home != null ? _home : transform;
            var pelvis = parent.InverseTransformPoint(_parts[0].Bone.position);
            Recover(bus, new Vector3(Mathf.Clamp(pelvis.x, -halfWidth + 0.3f, halfWidth - 0.3f), _homeY, Mathf.Clamp(pelvis.z, -halfLength + 0.5f, halfLength - 0.5f)), playGetUp);
        }

        /// <summary>The same, standing up at <paramref name="spot"/> (bus-local, the feet): the bones start where they lie and are carried there
        /// over the blend into the get-up.</summary>
        public void Recover(Transform bus, Vector3 spot, System.Action<Animator> playGetUp)
        {
            if (Current != Phase.Ragdoll) return;
            var wp = new Vector3[_parts.Count]; var wr = new Quaternion[_parts.Count];
            for (int i = 0; i < _parts.Count; i++) { wp[i] = _parts[i].Bone.position; wr[i] = _parts[i].Bone.rotation; }
            if (bus == null) bus = _home;
            if (bus == null) bus = transform;                                  // nothing to stand in: stay where the pelvis lies
            var away = bus.InverseTransformPoint(_parts[0].Bone.position) - spot; away.y = 0f;
            BlendFor = Mathf.Clamp(away.magnitude / BlendSpeed, BlendSeconds, MaxBlendSeconds);
            TearDown();
            transform.SetParent(bus != null ? bus : _home, false);
            transform.localPosition = spot; transform.localRotation = Quaternion.identity;
            for (int i = 0; i < _parts.Count; i++) { _parts[i].Bone.SetPositionAndRotation(wp[i], wr[i]); }
            // where the bones lay, in the new parent space: the start of the blend (the root moved, so the rotation is read after putting the bones back)
            foreach (var p in _parts) { p.Saved = p.Bone.localRotation; p.SavedPos = p.Bone.localPosition; }
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;       // the blend must run even while nobody is looking, or the pose would jump later
            _animator.enabled = true; playGetUp?.Invoke(_animator);
            Current = Phase.Blending; Elapsed = 0f;
        }

        void TearDown()
        {
            if (_held != null) { _held.Release(RootId); _held = null; }
            foreach (var p in _parts) { if (p.Joint != null) DestroyImmediate(p.Joint); }       // joints first: a body cannot go while a joint still points at it
            foreach (var p in _parts) { if (p.Body != null) DestroyImmediate(p.Body); }
            foreach (var p in _parts) { if (p.Col != null) DestroyImmediate(p.Col); }
            if (_skins != null) for (int i = 0; i < _skins.Length; i++) if (_skins[i] != null) _skins[i].updateWhenOffscreen = _skinOffscreen[i];
        }

        void LateUpdate()
        {
            if (Current == Phase.Ragdoll) { Elapsed += Time.deltaTime; return; }
            if (Current != Phase.Blending) return;
            Elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(Elapsed / BlendFor); t = t * t * (3f - 2f * t);
            foreach (var p in _parts)
            {
                if (p.Bone == null) continue;
                p.Bone.localRotation = Quaternion.Slerp(p.Saved, p.Bone.localRotation, t);
                if (p.Id == HumanBodyBones.Hips) p.Bone.localPosition = Vector3.Lerp(p.SavedPos, p.Bone.localPosition, t);
            }
            if (Elapsed >= BlendFor) { Current = Phase.Animated; _parts.Clear(); _animator.cullingMode = _cull; }
        }

        void OnDestroy() { if (Current == Phase.Ragdoll) TearDown(); }
    }
}
