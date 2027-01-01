using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Corrections on top of a crew figure's animation. Seen through its own eyes the figure loses its head, neck and chest
    /// (the toy proportions put them right under the eyes), leaving arms, belly and legs; and the driver's hands are put on the grips of
    /// the turning steering wheel, skin included (see the mesh variants below).
    /// </summary>
    [DefaultExecutionOrder(50)]          // after the animator, before the worn cosmetics follow their bones
    public sealed class FigureRig : MonoBehaviour
    {
        /// <summary>How far behind the camera the own body stands, so the eyes are not inside the collar.</summary>
        public const float EyesBack = 0.14f;
        /// <summary>The seated driver sits a little forward of the camera instead: the toy arms must still reach the wheel.</summary>
        public const float SeatedEyesBack = -0.08f;
        /// <summary>The driver's own body also sits this much lower, so the arms run below the view instead of across it.</summary>
        public const float SeatedEyesDrop = 0.14f;
        /// <summary>From the wrist bone to the middle of the palm.</summary>
        const float Palm = 0.06f;
        public const float MaxStretch = 0.22f;

        public bool HeadHidden;
        /// <summary>World positions the hands hold, or null to leave the arms to the animation.</summary>
        public Vector3? LeftGrip, RightGrip;
        /// <summary>Metres each ankle is raised above where the clip has it; 0 leaves the legs alone. The driver's own body is sunk
        /// below the eyes (<see cref="SeatedEyesDrop"/>), which put its feet through the floor.</summary>
        public float FootLift;

        Transform _head, _leftUpper, _leftLower, _leftHand, _rightUpper, _rightLower, _rightHand;
        bool _found, _kept, _lifted;
        // thigh, shin and foot of the left leg, then of the right, as the clip wrote them and as the lift left them
        readonly Transform[] _legs = new Transform[6];
        readonly Quaternion[] _legWas = new Quaternion[6], _legSet = new Quaternion[6];
        Animator _animator;
        AnimatorCullingMode _culling;         // what the animator did before the arms were held
        Vector3 _leftRest, _rightRest;        // where the hands hang on their forearms before any stretch

        public Transform Head { get { Find(); return _head; } }
        public Transform LeftHand { get { Find(); return _leftHand; } }
        public Transform RightHand { get { Find(); return _rightHand; } }

        void Find()
        {
            if (_found) return;
            var animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            _found = true;
            _animator = animator;
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); _rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); _rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand); _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_leftHand != null) _leftRest = _leftHand.localPosition;
            if (_rightHand != null) _rightRest = _rightHand.localPosition;
            var bones = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
            for (int i = 0; i < bones.Length; i++) _legs[i] = animator.GetBoneTransform(bones[i]);
        }

        public void Apply()
        {
            Find();
            if (_head != null) _head.localScale = HeadHidden ? Vector3.zero : Vector3.one;
            bool gripping = LeftGrip.HasValue || RightGrip.HasValue;
            if (HeadHidden != _own || gripping != _gripping) Swap(HeadHidden, gripping);
            KeepAnimated(gripping);
            if (_leftHand != null) _leftHand.localPosition = _leftRest;        // the clips may not write it, so undo the last stretch
            if (_rightHand != null) _rightHand.localPosition = _rightRest;
            if (LeftGrip.HasValue) Reach(_leftUpper, _leftLower, _leftHand, LeftGrip.Value);
            if (RightGrip.HasValue) Reach(_rightUpper, _rightLower, _rightHand, RightGrip.Value);
            LiftFeet();
        }

        void LiftFeet()
        {
            // back to the clip's legs first: a bone the animator skipped this frame still carries the last lift
            if (_lifted)
                for (int i = 0; i < _legs.Length; i++)
                    if (_legs[i] != null && _legs[i].localRotation == _legSet[i]) _legs[i].localRotation = _legWas[i];
            _lifted = false;
            if (FootLift <= 0f) return;
            foreach (var bone in _legs) if (bone == null) return;
            for (int i = 0; i < _legs.Length; i++) _legWas[i] = _legs[i].localRotation;
            var up = transform.parent != null ? transform.parent.up : Vector3.up;
            Raise(_legs[0], _legs[1], _legs[2], up * FootLift);
            Raise(_legs[3], _legs[4], _legs[5], up * FootLift);
            for (int i = 0; i < _legs.Length; i++) _legSet[i] = _legs[i].localRotation;
            _lifted = true;
        }

        // the knee stays on the side the clip has it, and the sole keeps its angle
        void Raise(Transform thigh, Transform shin, Transform foot, Vector3 by)
        {
            var sole = foot.rotation;
            var knee = shin.position - thigh.position;
            Solve(thigh, shin, foot, foot.position + by, knee, Vector3.Cross(foot.position - thigh.position, transform.forward).normalized, 0.05f);
            foot.rotation = sole;
        }

        void LateUpdate() => Apply();

        // A culled animator writes its clip pose again when the figure comes back into view, which can be after the reach
        // below: the hands then hang in the lap. The few figures that hold something are animated every frame instead.
        void KeepAnimated(bool gripping)
        {
            if (_animator == null) return;
            if (gripping && _animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            {
                _culling = _animator.cullingMode; _kept = true;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else if (!gripping && _kept) { _animator.cullingMode = _culling; _kept = false; }
        }

        // ---- mesh variants of the same skin. "_own" (seen through its own eyes) lacks the triangles that hang on the upper body.
        // "_grip" (arms reaching for something) has no "pose_*" movement on the arms: those shapes are made for the sitting clip's
        // arm pose and would draw the hands in the lap while the bones hold the wheel.
        static readonly Dictionary<(Mesh, bool, bool), Mesh> Variants = new Dictionary<(Mesh, bool, bool), Mesh>();
        readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
        readonly List<Mesh> _whole = new List<Mesh>();
        bool _own, _gripping;

        void Swap(bool own, bool gripping)
        {
            _own = own; _gripping = gripping;
            var animator = GetComponent<Animator>();
            if (_skins.Count == 0) foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { _skins.Add(r); _whole.Add(r.sharedMesh); }
            for (int i = 0; i < _skins.Count; i++)
                if (_skins[i] != null) _skins[i].sharedMesh = own || gripping ? Variant(_whole[i], _skins[i].bones, animator, own, gripping) : _whole[i];
        }

        static Mesh Variant(Mesh whole, Transform[] bones, Animator animator, bool own, bool gripping)
        {
            if (whole == null) return null;
            if (Variants.TryGetValue((whole, own, gripping), out var made) && made != null) return made;
            if (!whole.isReadable || animator == null || !animator.isHuman) return whole;       // passenger stand-ins keep their mesh
            made = Instantiate(whole); made.name = whole.name + (gripping ? "_grip" : "") + (own ? "_own" : "");
            if (gripping) FreeArms(made, whole, bones, animator);
            if (own) Trim(made, whole, bones, animator);
            Variants[(whole, own, gripping)] = made;
            return made;
        }

        static HashSet<Transform> Under(Animator animator, params HumanBodyBones[] tops)
        {
            var set = new HashSet<Transform>();
            foreach (var b in tops)
                if (animator.GetBoneTransform(b) is Transform t) foreach (var child in t.GetComponentsInChildren<Transform>(true)) set.Add(child);
            return set;
        }

        static void Trim(Mesh made, Mesh whole, Transform[] bones, Animator animator)
        {
            var gone = Under(animator, HumanBodyBones.Head);
            foreach (var b in new[] { HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck })
                if (animator.GetBoneTransform(b) is Transform t) gone.Add(t);
            var weights = whole.boneWeights;
            var kept = new List<int>();
            for (int s = 0; s < whole.subMeshCount; s++)
            {
                var tris = whole.GetTriangles(s); kept.Clear();
                for (int k = 0; k + 2 < tris.Length; k += 3)
                {
                    int upper = 0;
                    for (int c = 0; c < 3; c++) if (weights.Length > 0 && gone.Contains(bones[weights[tris[k + c]].boneIndex0])) upper++;
                    if (upper < 2) { kept.Add(tris[k]); kept.Add(tris[k + 1]); kept.Add(tris[k + 2]); }
                }
                made.SetTriangles(kept, s);
            }
        }

        /// <summary>Take the arm vertices out of every "pose_*" shape, in proportion to how much they hang on the arm bones.
        /// Shape order is kept, so weights set by index still mean the same shape.</summary>
        static void FreeArms(Mesh made, Mesh whole, Transform[] bones, Animator animator)
        {
            var weights = whole.boneWeights;
            if (whole.blendShapeCount == 0 || weights.Length == 0) return;
            var arms = Under(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            float On(int bone, float w) => arms.Contains(bones[bone]) ? w : 0f;
            var keep = new float[weights.Length];
            for (int v = 0; v < weights.Length; v++)
            {
                var w = weights[v];
                keep[v] = Mathf.Clamp01(1f - On(w.boneIndex0, w.weight0) - On(w.boneIndex1, w.weight1) - On(w.boneIndex2, w.weight2) - On(w.boneIndex3, w.weight3));
            }
            var move = new Vector3[weights.Length]; var normal = new Vector3[weights.Length]; var tangent = new Vector3[weights.Length];
            made.ClearBlendShapes();
            for (int s = 0; s < whole.blendShapeCount; s++)
            {
                var name = whole.GetBlendShapeName(s); bool pose = name.Contains("pose_");
                for (int f = 0; f < whole.GetBlendShapeFrameCount(s); f++)
                {
                    whole.GetBlendShapeFrameVertices(s, f, move, normal, tangent);
                    if (pose) for (int v = 0; v < keep.Length; v++) { move[v] *= keep[v]; normal[v] *= keep[v]; tangent[v] *= keep[v]; }
                    made.AddBlendShapeFrame(name, whole.GetBlendShapeFrameWeight(s, f), move, normal, tangent);
                }
            }
        }

        /// <summary>The arm: the palm on the grip, the elbow hanging down.</summary>
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 grip)
        {
            if (upper == null || lower == null || hand == null) return;
            var target = grip - (grip - upper.position).normalized * Palm;
            if (!Solve(upper, lower, hand, target, -Vector3.up, upper.right)) return;
            // toy arms are short: a little short of the rim, the forearm stretches the rest of the way (the animator restores it next frame)
            var rest = target - hand.position;
            if (rest.magnitude < MaxStretch) hand.position = target;
        }

        /// <summary>
        /// Two-bone reach, for an arm or a leg: bend the middle joint to the right distance, swing the whole limb onto the target,
        /// then turn it about the line from root to end until the middle joint points along <paramref name="pole"/> (world).
        /// <paramref name="flatAxis"/> is the axis to bend about when the limb is straight and has no plane of its own: bent by less
        /// than <paramref name="minSine"/> (the sine of the angle at the middle joint) it counts as straight.
        /// </summary>
        public static bool Solve(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, Vector3 flatAxis, float minSine = 0f)
        {
            Vector3 a = upper.position, b = lower.position, c = end.position;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            if (ab < 1e-4f || bc < 1e-4f) return false;
            float at = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-3f);
            float want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            var axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude < Mathf.Max(1e-8f, minSine * minSine * ab * ab * bc * bc)) axis = flatAxis;
            lower.rotation = Quaternion.AngleAxis(want - Vector3.Angle(a - b, c - b), axis.normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(end.position - a, target - a) * upper.rotation;
            var line = (target - a).normalized;
            var joint = Vector3.ProjectOnPlane(lower.position - a, line);
            var toward = Vector3.ProjectOnPlane(pole, line);
            if (joint.sqrMagnitude > 1e-6f && toward.sqrMagnitude > 1e-6f)
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(joint, toward, line), line) * upper.rotation;
            return true;
        }
    }
}
