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
    /// (<see cref="RagdollLimits"/>) are PROVISIONAL (assumed human proportions). Presentation only: the shift simulation never sees a ragdoll.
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
            public HumanBodyBones Id, Child; public Transform Bone; public float Radius, Mass; public RagdollJoint Kind;
            public Rigidbody Body; public CharacterJoint Joint; public Collider Col;
            public Part Parent; public Vector3 Dir, ParentDir, Hinge;      // Dir in this bone's frame; ParentDir and Hinge in the parent's
            public Quaternion Saved; public Vector3 SavedPos;
        }
        // radius (m) and mass (kg): about the shares of a 70 kg person
        static readonly (HumanBodyBones id, HumanBodyBones child, float radius, float mass, RagdollJoint joint)[] Spec =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Spine, 0.12f, 11f, RagdollJoint.None),
            (HumanBodyBones.Spine, HumanBodyBones.Chest, 0.115f, 9f, RagdollJoint.Spine),
            (HumanBodyBones.Chest, HumanBodyBones.Head, 0.125f, 14f, RagdollJoint.Chest),
            (HumanBodyBones.Head, HumanBodyBones.LastBone, 0.13f, 5f, RagdollJoint.Neck),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.045f, 2.2f, RagdollJoint.Shoulder),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.04f, 1.8f, RagdollJoint.Elbow),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.045f, 2.2f, RagdollJoint.Shoulder),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.04f, 1.8f, RagdollJoint.Elbow),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.075f, 8.5f, RagdollJoint.Hip),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.058f, 4.5f, RagdollJoint.Knee),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.075f, 8.5f, RagdollJoint.Hip),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.058f, 4.5f, RagdollJoint.Knee),
        };
        /// <summary>The head, which has no child bone: how far the capsule goes up (m). The hand has no body: the forearm reaches into it.</summary>
        const float HeadLength = 0.28f, HandShare = 0.3f;
        /// <summary>Speeds (m/s) a falling body starts with on top of the bus's: the knees give, the arms reach out.</summary>
        public const float BuckleKnee = 0.7f, BuckleDrop = 0.45f, ReachOut = 0.6f;
        /// <summary>A part slower than this against the floor (m/s) after the first second is damped hard, so a body does not twitch.</summary>
        const float StillSpeed = 0.35f, StillDamping = 4f;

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

        /// <summary>The cabin the body is loose in (set before the knock); null: no people, no limits on where it goes.</summary>
        public RagdollWorld Cabin;
        /// <summary>Of the last fall: the fastest any part moved against the bus (m/s), how often the body had to be put back inside,
        /// and the worst a knee or an elbow was bent past its range (degrees).</summary>
        public float PeakSpeed { get; private set; }
        public int Escapes { get; private set; }
        public float WorstJointExcess { get; private set; }
        /// <summary>Which limb that was (its lower bone) and how long after the knock (s).</summary>
        public HumanBodyBones WorstJoint { get; private set; }
        public float WorstJointAt { get; private set; }

        PassengerFigure _figure; LODGroup _lod;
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
                _parts.Add(new Part { Id = s.id, Child = s.child, Bone = bone, Radius = s.radius, Mass = s.mass, Kind = s.joint });
            }
            if (Budget != null)
            {
                if (!Budget.TryAcquire(BodyKind.LooseObject, RootId, 0, out _)) { _parts.Clear(); return false; }      // full: the caller plays the animated fall
                _held = Budget;
            }
            _cull = _animator.cullingMode; _animator.enabled = false;
            // the figure's own corrections would write bones over the physics
            _figure = GetComponent<PassengerFigure>(); if (_figure != null) _figure.enabled = false;
            // the root stays behind while the bus drives on: its distance must not choose the level of detail
            _lod = GetComponent<LODGroup>(); if (_lod != null) _lod.ForceLOD(0);
            PeakSpeed = 0f; Escapes = 0; WorstJointExcess = 0f; WorstJoint = HumanBodyBones.LastBone; WorstJointAt = 0f; JointCorrections = 0;
            var ahead = transform.forward; var down = -transform.up;
            transform.SetParent(world, true);
            _skins = GetComponentsInChildren<SkinnedMeshRenderer>(true); _skinOffscreen = new bool[_skins.Length];
            for (int i = 0; i < _skins.Length; i++) { _skinOffscreen[i] = _skins[i].updateWhenOffscreen; _skins[i].updateWhenOffscreen = true; }
            BuildBodies();
            float total = 0f; foreach (var p in _parts) total += p.Mass;
            foreach (var p in _parts)
            {
                var velocity = velocityAt(p.Body.worldCenterOfMass);
                if (p.Id == HumanBodyBones.Hips) velocity += down * BuckleDrop;
                else if (p.Kind == RagdollJoint.Hip) velocity += ahead * BuckleKnee;
                else if (p.Kind == RagdollJoint.Elbow) velocity += ahead * ReachOut;
                p.Body.linearVelocity = IsFinite(velocity) ? velocity : Vector3.zero; p.Body.AddForce(impulse * (p.Mass / total), ForceMode.Impulse);
            }
            if (Cabin != null) { Cabin.Enter(this); Cabin.IgnorePeopleTouching(this); }
            Current = Phase.Ragdoll; Elapsed = 0f; return true;
        }

        /// <summary>
        /// Knocks a copy of <paramref name="prefab"/> down far below the world and removes it in the same frame, so the first fall
        /// of the game does not also pay for first-time code and physics set-up. Takes nothing from the body budget.
        /// </summary>
        public static void Prewarm(GameObject prefab, UnityEngine.SceneManagement.Scene scene)
        {
            if (prefab == null) return;
            var world = new GameObject("RagdollPrewarm");
            if (scene.IsValid() && scene.isLoaded) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(world, scene);
            world.transform.position = new Vector3(0f, -500f, 0f);
            var figure = Instantiate(prefab, world.transform);
            var doll = figure.AddComponent<SkeletonRagdoll>();
            if (doll.Knock(world.transform, Vector3.zero, Vector3.zero)) { doll.TearDown(); doll.Current = Phase.Animated; }
            DestroyImmediate(world);
        }

        static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        void BuildBodies()
        {
            Part Ancestor(Part p) { for (var t = p.Bone.parent; t != null; t = t.parent) foreach (var q in _parts) if (q.Bone == t) return q; return null; }
            float size = Mathf.Abs(transform.lossyScale.y); if (!(size > 0.01f)) size = 1f;
            var right = transform.right;
            var dirs = new Vector3[_parts.Count];
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i];
                // the capsule runs from this bone to its child bone (the head, which has none, gets a short one upward)
                var childT = p.Child == HumanBodyBones.LastBone ? null : _animator.GetBoneTransform(p.Child);
                Vector3 v = childT != null ? p.Bone.InverseTransformPoint(childT.position) : p.Bone.InverseTransformVector(Vector3.up * HeadLength * size);
                if (p.Kind == RagdollJoint.Elbow) v *= 1f + HandShare;
                dirs[i] = p.Bone.TransformVector(v).normalized; p.Dir = p.Bone.InverseTransformDirection(dirs[i]);
                int axis = Mathf.Abs(v.x) >= Mathf.Abs(v.y) && Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? 0 : Mathf.Abs(v.y) >= Mathf.Abs(v.z) ? 1 : 2;
                float scale = Mathf.Max(0.0001f, Mathf.Abs(p.Bone.lossyScale.x));
                var c = p.Bone.gameObject.AddComponent<CapsuleCollider>(); c.direction = axis; c.center = v * 0.5f;
                c.radius = p.Radius * size / scale; c.height = Mathf.Max(v.magnitude, 2f * c.radius + 0.01f / scale); c.sharedMaterial = Mat; p.Col = c;
                var rb = p.Bone.gameObject.AddComponent<Rigidbody>(); rb.mass = p.Mass; rb.linearDamping = HumanoidRagdollBuilder.BoneLinearDamping; rb.angularDamping = HumanoidRagdollBuilder.BoneAngularDamping;
                rb.maxAngularVelocity = HumanoidRagdollBuilder.MaxAngularVelocity; rb.maxDepenetrationVelocity = HumanoidRagdollBuilder.MaxDepenetrationVelocity;
                rb.solverIterations = HumanoidRagdollBuilder.SolverIterations; rb.solverVelocityIterations = HumanoidRagdollBuilder.SolverVelocityIterations;
                rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var t = rb.inertiaTensor; float lo = Mathf.Max(Mathf.Max(t.x, Mathf.Max(t.y, t.z)) * HumanoidRagdollBuilder.MinInertiaShareOfLargest, HumanoidRagdollBuilder.MinBoneInertia);
                rb.inertiaTensor = new Vector3(Mathf.Max(t.x, lo), Mathf.Max(t.y, lo), Mathf.Max(t.z, lo));
                p.Body = rb;
            }
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i];
                var parent = Ancestor(p); p.Parent = parent; if (parent == null) continue;
                var along = dirs[i]; var above = dirs[_parts.IndexOf(parent)];
                // a leg is measured against the trunk turned downwards, an arm against straight down (the arm's rest)
                var from = p.Kind == RagdollJoint.Hip ? -above : p.Kind == RagdollJoint.Shoulder ? -transform.up : above;
                var hinge = RagdollLimits.Hinge(p.Kind, p.Kind == RagdollJoint.Shoulder ? along : from, along, right);
                var range = RagdollLimits.Of(p.Kind);
                RagdollLimits.Twist(range, RagdollLimits.Flexion(from, along, hinge), out float low, out float high);
                var j = p.Bone.gameObject.AddComponent<CharacterJoint>(); j.connectedBody = parent.Body; j.autoConfigureConnectedAnchor = true; j.anchor = Vector3.zero;
                var swing = Vector3.Cross(hinge, along);
                if (swing.sqrMagnitude < 0.01f) swing = Vector3.Cross(hinge, transform.forward);
                j.axis = p.Bone.InverseTransformDirection(hinge); j.swingAxis = p.Bone.InverseTransformDirection(swing.normalized);
                j.lowTwistLimit = new SoftJointLimit { limit = low }; j.highTwistLimit = new SoftJointLimit { limit = high };
                j.swing1Limit = new SoftJointLimit { limit = range.Side }; j.swing2Limit = new SoftJointLimit { limit = range.Turn };
                j.enableProjection = true; j.projectionDistance = HumanoidRagdollBuilder.ProjectionDistance; j.projectionAngle = HumanoidRagdollBuilder.ProjectionAngle;
                j.enablePreprocessing = false; j.enableCollision = false; p.Joint = j;
                p.Hinge = parent.Bone.InverseTransformDirection(hinge); p.ParentDir = parent.Bone.InverseTransformDirection(from);
            }
            // jointed parts and parts already touching pass through each other; the rest (an arm and the other side's leg) collide
            for (int i = 0; i < _parts.Count; i++)
                for (int k = i + 1; k < _parts.Count; k++)
                {
                    var a = _parts[i]; var b = _parts[k];
                    if (a.Parent == b || b.Parent == a || Overlap(a.Col, b.Col)) Physics.IgnoreCollision(a.Col, b.Col, true);
                }
        }

        static bool Overlap(Collider a, Collider b) =>
            Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out _);

        /// <summary>No collision with <paramref name="other"/> for this fall when a part already touches it.</summary>
        internal void IgnoreOverlap(Collider other)
        {
            if (Current != Phase.Ragdoll && _parts.Count == 0) return;
            foreach (var p in _parts) if (p.Col != null && Overlap(p.Col, other)) Physics.IgnoreCollision(p.Col, other, true);
        }

        /// <summary>The bus was put somewhere else: the body goes with it, standing still against it.</summary>
        internal void Carry(Matrix4x4 move, Quaternion turn)
        {
            if (Current != Phase.Ragdoll) return;
            var at = new Vector3[_parts.Count]; var to = new Quaternion[_parts.Count];
            for (int i = 0; i < _parts.Count; i++) { at[i] = move.MultiplyPoint3x4(_parts[i].Bone.position); to[i] = turn * _parts[i].Bone.rotation; }
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i]; p.Bone.SetPositionAndRotation(at[i], to[i]);
                p.Body.position = at[i]; p.Body.rotation = to[i]; p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero;
            }
        }

        // A knee or elbow that the solver let go this far past its range is turned back (a pile of people can pinch a limb
        // and fold it the wrong way). Both are the last body of their limb and turn about their own joint, so nothing else moves.
        const float BackstopPast = 12f;
        /// <summary>How often this fall needed <see cref="BackstopPast"/>: the excess is measured before the correction.</summary>
        public int JointCorrections { get; private set; }

        // keeps a loose body believable: inside the cabin, never faster than a fall can be, quiet once it lies
        void FixedUpdate()
        {
            if (Current != Phase.Ragdoll || _parts.Count == 0) return;
            foreach (var p in _parts)
            {
                if (p.Body == null) return;
                if (p.Kind != RagdollJoint.Knee && p.Kind != RagdollJoint.Elbow) continue;
                var range = RagdollLimits.Of(p.Kind);
                var q = p.Parent.Body.rotation; var hinge = (q * p.Hinge).normalized;
                float bend = RagdollLimits.Flexion(q * p.ParentDir, p.Body.rotation * p.Dir, hinge);
                float seen = RagdollLimits.Flexion(p.Parent.Bone.TransformDirection(p.ParentDir), p.Bone.TransformDirection(p.Dir), p.Parent.Bone.TransformDirection(p.Hinge));
                float now = RagdollLimits.Excess(range, bend);
                float past = Mathf.Max(now, RagdollLimits.Excess(range, seen));          // the drawn bones or the bodies, whichever is worse
                if (past > WorstJointExcess) { WorstJointExcess = past; WorstJoint = p.Id; WorstJointAt = Elapsed; }
                if (now <= BackstopPast) continue;
                float turn = Mathf.Clamp(bend, range.Min - BackstopPast, range.Max + BackstopPast) - bend;
                p.Body.rotation = Quaternion.AngleAxis(turn, hinge) * p.Body.rotation;
                float rate = Vector3.Dot(p.Body.angularVelocity - p.Parent.Body.angularVelocity, hinge);
                if (rate * turn < 0f) p.Body.angularVelocity -= hinge * rate;            // stop it going further out
                JointCorrections++;
            }
            if (Cabin == null) return;
            foreach (var p in _parts)
            {
                var floor = Cabin.PointVelocity(p.Body.worldCenterOfMass);
                var own = p.Body.linearVelocity - floor; float speed = own.magnitude;
                PeakSpeed = Mathf.Max(PeakSpeed, speed);
                if (speed > RagdollWorld.MaxSlipSpeed) p.Body.linearVelocity = floor + own * (RagdollWorld.MaxSlipSpeed / speed);
                p.Body.angularDamping = Elapsed > 1f && speed < StillSpeed ? StillDamping : HumanoidRagdollBuilder.BoneAngularDamping;
            }
            var pelvis = _parts[0].Body.position;
            var local = Cabin.ToLocal(pelvis); bool out_ = false;
            foreach (var p in _parts) if (Cabin.Outside(Cabin.ToLocal(p.Body.worldCenterOfMass))) { out_ = true; break; }
            if (!out_) return;
            // something got through: the whole body is put back over the floor, where the pelvis was nearest to
            var inside = new Vector3(Mathf.Clamp(local.x, -Cabin.HalfWidth + 0.45f, Cabin.HalfWidth - 0.45f), Cabin.FloorY + 0.6f,
                Mathf.Clamp(local.z, -Cabin.HalfLength + 0.9f, Cabin.HalfLength - 0.9f));
            var shift = Cabin.ToWorld(inside) - pelvis;
            Escapes++;
            foreach (var p in _parts)
            {
                var at = p.Body.position + shift; p.Body.position = at; p.Bone.position = at;
                p.Body.linearVelocity = Cabin.PointVelocity(at);
            }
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
            _animator.enabled = true; if (_figure != null) _figure.enabled = true;
            playGetUp?.Invoke(_animator);
            Current = Phase.Blending; Elapsed = 0f;
        }

        void TearDown()
        {
            if (Cabin != null) Cabin.Leave(this);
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
            if (Elapsed >= BlendFor) { Current = Phase.Animated; _parts.Clear(); _animator.cullingMode = _cull; if (_lod != null) _lod.ForceLOD(-1); }
        }

        void OnDestroy() { if (Current == Phase.Ragdoll) TearDown(); }
    }
}
