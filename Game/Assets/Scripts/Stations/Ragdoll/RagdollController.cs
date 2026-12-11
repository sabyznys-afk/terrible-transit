using System.Collections.Generic;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    public enum RagdollPhase { Animated, Ragdoll, Recovering }

    /// <summary>
    /// Drives the humanoid rig between "kinematic animated pose" and "dynamic ragdoll".
    ///   Animated   : all 16 rigidbodies kinematic, bones sit on the stored animated pose (CaptureAnimatedPose).
    ///   Ragdoll    : Knock(impulse) makes all bones dynamic (ContinuousDynamic unless Ccd is off) and applies the impulse mass-proportionally (whole-body delta-v = impulse / total mass).
    ///   Recovering : Recover() relocates the root under the pelvis (ground raycast, yaw from the pelvis), freezes bodies kinematic and blends bone poses from the ragdoll snapshot
    ///                to the animated pose with weight (1 - RagdollBlend.Weight) over RagdollBlend.BlendBackSeconds (1.5 s), then snaps exactly onto the pose and returns to Animated.
    /// BODY BUDGET: a ragdoll is ONE dynamic root in IBodyBudget (kind ActivePassenger by default, key BodyId), not 16: the 16 bones are an articulated unit that is acquired on Knock
    /// and released as soon as the bones are kinematic again (Recover) or the object is destroyed. If the budget refuses, Knock returns false and nothing changes (caller keeps the passenger animated).
    /// A 75 kg ragdoll can never be a CarryProxy (GrabState.MaxCarryMassKg = 25), so ActivePassenger is the only sensible kind.
    /// CLEANUP: bones are children of this GameObject, so Destroy removes every body/joint; OnDestroy releases the budget entry.
    /// </summary>
    public sealed class RagdollController : MonoBehaviour
    {
        IReadOnlyList<RagdollBone> _bones; RagdollBone[] _arr;
        Vector3[] _poseP, _snapP; Quaternion[] _poseR, _snapR;
        readonly RagdollBlend _blend = new RagdollBlend();
        public IBodyBudget Budget { get; set; }
        public int BodyId { get; set; }
        public BodyKind BudgetKind { get; set; } = BodyKind.ActivePassenger;
        public int BudgetPriority { get; set; }
        /// <summary>Use continuous collision for the dynamic bones (no tunnelling of thin walls). Default true.</summary>
        public bool Ccd { get; set; } = true;
        /// <summary>When true the owner calls Tick(dt) (tests / fixed-step sims); otherwise Update ticks with Time.deltaTime.</summary>
        public bool ExternalTick { get; set; }
        public RagdollPhase Phase { get; private set; } = RagdollPhase.Animated;
        public IReadOnlyList<RagdollBone> Bones => _bones;
        public RagdollBlend Blend => _blend;
        public bool HoldsBudget { get; private set; }
        public float TotalMass { get { float m = 0; foreach (var b in _arr) m += b.Body.mass; return m; } }
        public RagdollBone Pelvis => _arr[0];
        public RagdollBone Find(string boneName) { foreach (var b in _arr) if (b.Name == boneName) return b; return null; }

        internal void Initialize(List<RagdollBone> bones, IBodyBudget budget, int bodyId)
        {
            _arr = bones.ToArray(); _bones = _arr; Budget = budget; BodyId = bodyId;
            int n = _arr.Length; _poseP = new Vector3[n]; _poseR = new Quaternion[n]; _snapP = new Vector3[n]; _snapR = new Quaternion[n];
            CaptureAnimatedPose();
        }

        /// <summary>Get-up / animated pose capture: stores the current bone poses (root space) as the pose that recovery blends back to. Initially the standing pose from the builder.</summary>
        public void CaptureAnimatedPose()
        {
            for (int i = 0; i < _arr.Length; i++) { _poseP[i] = _arr[i].Transform.localPosition; _poseR[i] = _arr[i].Transform.localRotation; }
        }

        /// <summary>Largest bone distance (root space, metres) between the current pose and the stored animated pose.</summary>
        public float PoseError()
        {
            float e = 0f; for (int i = 0; i < _arr.Length; i++) e = Mathf.Max(e, Vector3.Distance(_arr[i].Transform.localPosition, _poseP[i]));
            return e;
        }

        /// <summary>Largest rotation difference in degrees between current and stored animated pose.</summary>
        public float PoseAngleError()
        {
            float e = 0f; for (int i = 0; i < _arr.Length; i++) e = Mathf.Max(e, Quaternion.Angle(_arr[i].Transform.localRotation, _poseR[i]));
            return e;
        }

        /// <summary>Switch every bone dynamic. impulse is a world-space N*s; inheritedVelocity (e.g. the platform velocity) is added to every bone. Returns false (no state change) when the body budget refuses or input is not finite.</summary>
        public bool Knock(Vector3 impulse, Vector3 inheritedVelocity = default)
        {
            if (!IsFinite(impulse) || !IsFinite(inheritedVelocity)) return false;
            if (Phase == RagdollPhase.Ragdoll) { ApplyImpulse(impulse); return true; }
            if (!HoldsBudget && Budget != null)
            {
                if (!Budget.TryAcquire(BudgetKind, BodyId, BudgetPriority, out _)) return false;
                HoldsBudget = true;
            }
            _blend.Knock();
            foreach (var b in _arr)
            {
                var rb = b.Body; rb.isKinematic = false; rb.collisionDetectionMode = Ccd ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
                rb.linearVelocity = inheritedVelocity; rb.angularVelocity = Vector3.zero; rb.WakeUp();
            }
            ApplyImpulse(impulse); Phase = RagdollPhase.Ragdoll; return true;
        }

        void ApplyImpulse(Vector3 impulse)
        {
            float total = TotalMass; foreach (var b in _arr) b.Body.AddForce(impulse * (b.Body.mass / total), ForceMode.Impulse);
        }

        /// <summary>Start the blend back to the animated pose. No-op unless in Ragdoll phase. Takes RagdollBlend.BlendBackSeconds (1.5 s, under the 2 s acceptance limit).</summary>
        public void Recover()
        {
            if (Phase != RagdollPhase.Ragdoll) return;
            var pel = _arr[0].Transform; Vector3 pp = pel.position;
            var wp = new Vector3[_arr.Length]; var wr = new Quaternion[_arr.Length];
            for (int i = 0; i < _arr.Length; i++) { wp[i] = _arr[i].Transform.position; wr[i] = _arr[i].Transform.rotation; }
            Vector3 fwd = Vector3.ProjectOnPlane(pel.forward, Vector3.up); if (fwd.sqrMagnitude < 0.05f) fwd = Vector3.ProjectOnPlane(pel.up, Vector3.up); if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward;
            float groundY = FindGroundY(pp, transform.position.y);
            foreach (var b in _arr) { var rb = b.Body; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.collisionDetectionMode = CollisionDetectionMode.Discrete; rb.isKinematic = true; }
            transform.SetPositionAndRotation(new Vector3(pp.x, groundY, pp.z), Quaternion.LookRotation(fwd.normalized, Vector3.up));
            for (int i = 0; i < _arr.Length; i++) { _snapP[i] = transform.InverseTransformPoint(wp[i]); _snapR[i] = Quaternion.Inverse(transform.rotation) * wr[i]; }
            ApplyPose(0f);
            ReleaseBudget(); _blend.Knock(); Phase = RagdollPhase.Recovering;
        }

        float FindGroundY(Vector3 from, float fallback)
        {
            var hits = Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                bool own = false; foreach (var b in _arr) if (h.collider == b.Collider) { own = true; break; }
                if (!own && h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        void ApplyPose(float t)
        {
            for (int i = 0; i < _arr.Length; i++)
            {
                var tr = _arr[i].Transform; tr.localPosition = Vector3.Lerp(_snapP[i], _poseP[i], t); tr.localRotation = Quaternion.Slerp(_snapR[i], _poseR[i], t);
                _arr[i].Body.position = tr.position; _arr[i].Body.rotation = tr.rotation;
            }
        }

        /// <summary>Advance the recovery blend by dt seconds (no-op outside Recovering).</summary>
        public void Tick(float dt)
        {
            if (Phase != RagdollPhase.Recovering) return;
            _blend.Update(dt);
            if (_blend.IsRagdoll) ApplyPose(Smooth(1f - _blend.Weight)); else { ApplyPose(1f); Phase = RagdollPhase.Animated; }
        }
        static float Smooth(float t) => t * t * (3f - 2f * t);

        void Update() { if (!ExternalTick) Tick(Time.deltaTime); }

        void ReleaseBudget() { if (HoldsBudget) { Budget?.Release(BodyId); HoldsBudget = false; } }
        void OnDestroy() { ReleaseBudget(); }
        static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
