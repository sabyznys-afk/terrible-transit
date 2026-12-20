using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Corrections on top of a crew figure's animation. Seen through its own eyes the figure loses its head, neck and chest
    /// (the toy proportions put them right under the eyes), leaving arms, belly and legs; and the driver's hands are put on the grips of
    /// the turning steering wheel.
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
        /// <summary>How fast the walk clip carries the feet (measured on the shared animation set): faster walkers play it faster.</summary>
        public const float WalkClipSpeed = 1.35f;
        /// <summary>From the wrist bone to the middle of the palm.</summary>
        const float Palm = 0.06f;
        public const float MaxStretch = 0.22f;

        public bool HeadHidden;
        /// <summary>World positions the hands hold, or null to leave the arms to the animation.</summary>
        public Vector3? LeftGrip, RightGrip;

        Transform _head, _leftUpper, _leftLower, _leftHand, _rightUpper, _rightLower, _rightHand;
        bool _found;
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
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); _rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); _rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand); _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_leftHand != null) _leftRest = _leftHand.localPosition;
            if (_rightHand != null) _rightRest = _rightHand.localPosition;
        }

        public void Apply()
        {
            Find();
            if (_head != null) _head.localScale = HeadHidden ? Vector3.zero : Vector3.one;
            if (HeadHidden != _cut) Cut(HeadHidden);
            if (_leftHand != null) _leftHand.localPosition = _leftRest;        // the clips may not write it, so undo the last stretch
            if (_rightHand != null) _rightHand.localPosition = _rightRest;
            if (LeftGrip.HasValue) Reach(_leftUpper, _leftLower, _leftHand, LeftGrip.Value);
            if (RightGrip.HasValue) Reach(_rightUpper, _rightLower, _rightHand, RightGrip.Value);
        }

        void LateUpdate() => Apply();

        // ---- the own-eyes mesh: the same skinned mesh without the triangles that hang on the upper body
        static readonly Dictionary<Mesh, Mesh> OwnEyes = new Dictionary<Mesh, Mesh>();
        readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
        readonly List<Mesh> _whole = new List<Mesh>();
        bool _cut;

        void Cut(bool on)
        {
            _cut = on;
            var animator = GetComponent<Animator>();
            if (_skins.Count == 0) foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { _skins.Add(r); _whole.Add(r.sharedMesh); }
            for (int i = 0; i < _skins.Count; i++)
                if (_skins[i] != null) _skins[i].sharedMesh = on ? Trimmed(_whole[i], _skins[i].bones, animator) : _whole[i];
        }

        static Mesh Trimmed(Mesh whole, Transform[] bones, Animator animator)
        {
            if (whole == null) return null;
            if (OwnEyes.TryGetValue(whole, out var made) && made != null) return made;
            if (!whole.isReadable || animator == null || !animator.isHuman) return whole;       // passenger stand-ins keep their mesh
            var gone = new HashSet<Transform>();
            foreach (var b in new[] { HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck })
                if (animator.GetBoneTransform(b) is Transform t) gone.Add(t);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) foreach (var t in head.GetComponentsInChildren<Transform>(true)) gone.Add(t);
            var weights = whole.boneWeights;
            made = Instantiate(whole); made.name = whole.name + "_own";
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
            OwnEyes[whole] = made;
            return made;
        }

        /// <summary>Two-bone reach: bend the elbow to the right distance, then swing the whole arm onto the target.</summary>
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 grip)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            var target = grip - (grip - a).normalized * Palm;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            if (ab < 1e-4f || bc < 1e-4f) return;
            float at = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-3f);
            float want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            var axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude < 1e-8f) axis = upper.right;
            lower.rotation = Quaternion.AngleAxis(want - Vector3.Angle(a - b, c - b), axis.normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(hand.position - a, target - a) * upper.rotation;
            // swing the elbow round the shoulder-hand line until it hangs down
            var line = (target - a).normalized;
            var elbow = Vector3.ProjectOnPlane(lower.position - a, line);
            var down = Vector3.ProjectOnPlane(-Vector3.up, line);
            if (elbow.sqrMagnitude > 1e-6f && down.sqrMagnitude > 1e-6f)
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, down, line), line) * upper.rotation;
            // toy arms are short: a little short of the rim, the forearm stretches the rest of the way (the animator restores it next frame)
            var rest = target - hand.position;
            if (rest.magnitude < MaxStretch) hand.position = target;
        }
    }
}
