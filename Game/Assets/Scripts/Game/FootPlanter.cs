using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Puts a standing or walking figure's feet on the ground under each of them: what the clip does above the figure's own
    /// floor, it does above the real one. The hips come down when a foot has to reach lower (one foot off the kerb).
    /// Presentation only, and only for figures that are seen and near: at most <see cref="MaxPerFrame"/> a frame, two ground
    /// queries each.
    /// </summary>
    [DefaultExecutionOrder(60)]          // after the animator, the figure's posture corrections and FigureRig; before worn cosmetics follow
    public sealed class FootPlanter : MonoBehaviour
    {
        public const float RangeM = 25f, MaxDrop = 0.25f, MaxRaise = 0.3f, Ignore = 0.002f;
        public const int MaxPerFrame = 32;
        /// <summary>Plant every figure whether or not a camera sees it (tests).</summary>
        public static bool Everywhere;

        /// <summary>World height of the ground under a point, or null where the feet are to be left as the clip has them.</summary>
        public Func<Vector3, float?> Ground;
        /// <summary>The ground's normal where it is not level; null means level.</summary>
        public Func<Vector3, Vector3> Slope;

        /// <summary>The height of each ankle above the figure's floor as it stood when it was made.</summary>
        public float LeftRest { get; private set; }
        public float RightRest { get; private set; }
        public Transform LeftFoot { get; private set; }
        public Transform RightFoot { get; private set; }

        Animator _animator;
        PassengerFigure _figure;
        Transform _hips, _upperLeft, _lowerLeft, _upperRight, _lowerRight;
        readonly Transform[] _touched = new Transform[7];
        readonly Quaternion[] _was = new Quaternion[7], _set = new Quaternion[7];
        Vector3 _hipsWas, _hipsSet;
        bool _planted;
        static int _frame, _count;

        /// <summary>The planter of a figure, added the first time. Add it as the figure is made, while it still stands in its own pose.</summary>
        public static FootPlanter On(GameObject figure, Func<Vector3, float?> ground)
        {
            if (!figure.TryGetComponent<FootPlanter>(out var planter)) planter = figure.AddComponent<FootPlanter>();
            planter.Ground = ground;
            return planter;
        }

        void Awake()
        {
            _animator = GetComponent<Animator>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _figure = GetComponent<PassengerFigure>();
            if (_animator == null || !_animator.isHuman) return;
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _upperLeft = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _upperRight = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _lowerLeft = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); _lowerRight = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            LeftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot); RightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (LeftFoot == null || RightFoot == null) return;
            LeftRest = Mathf.Clamp(LeftFoot.position.y - transform.position.y, 0.02f, 0.2f);
            RightRest = Mathf.Clamp(RightFoot.position.y - transform.position.y, 0.02f, 0.2f);
            _touched[0] = _upperLeft; _touched[1] = _lowerLeft; _touched[2] = LeftFoot;
            _touched[3] = _upperRight; _touched[4] = _lowerRight; _touched[5] = RightFoot; _touched[6] = _hips;
        }

        static bool OnItsFeet(PassengerPose pose) =>
            pose == PassengerPose.idle || pose == PassengerPose.idle_hold_rail || pose == PassengerPose.walk || pose == PassengerPose.angry_idle
            || pose == PassengerPose.react_lurch || pose == PassengerPose.react_complain || pose == PassengerPose.react_cheer;

        bool Wanted()
        {
            if (Ground == null || _hips == null || LeftFoot == null || RightFoot == null) return false;
            if (_animator == null || !_animator.isActiveAndEnabled) return false;       // the ragdoll has the body
            if (_figure != null && (_figure.Sitting || !OnItsFeet(_figure.Pose))) return false;
            if (Everywhere) return true;
            var camera = Camera.main;
            if (camera != null && (camera.transform.position - transform.position).sqrMagnitude > RangeM * RangeM) return false;
            if (_figure == null || _figure.Body == null) return true;
            foreach (var r in _figure.Body) if (r != null && r.isVisible) return true;
            return false;
        }

        void LateUpdate()
        {
            Restore();
            if (!Wanted()) return;
            Vector3 left = LeftFoot.position, right = RightFoot.position;
            float? underLeft = Ground(left), underRight = Ground(right);
            if (!underLeft.HasValue || !underRight.HasValue) return;      // somebody aboard costs nothing of the frame's share
            if (_frame != Time.frameCount) { _frame = Time.frameCount; _count = 0; }
            if (!Everywhere && ++_count > MaxPerFrame) return;
            Plant(left, right, underLeft.Value, underRight.Value);
        }

        // back to what the clip wrote: a bone the animator skipped this frame still carries last frame's correction
        void Restore()
        {
            if (!_planted) return;
            _planted = false;
            for (int i = 0; i < _touched.Length; i++)
                if (_touched[i] != null && _touched[i].localRotation == _set[i]) _touched[i].localRotation = _was[i];
            if (_hips != null && _hips.localPosition == _hipsSet) _hips.localPosition = _hipsWas;
        }

        void Plant(Vector3 left, Vector3 right, float underLeft, float underRight)
        {
            float floor = transform.position.y;
            // as high above the ground as the clip has it above the figure's floor, and never under its own sole
            float dl = Mathf.Clamp(underLeft + Mathf.Max(left.y - floor, LeftRest) - left.y, -MaxDrop, MaxRaise);
            float dr = Mathf.Clamp(underRight + Mathf.Max(right.y - floor, RightRest) - right.y, -MaxDrop, MaxRaise);
            if (Mathf.Abs(dl) < Ignore && Mathf.Abs(dr) < Ignore) return;

            for (int i = 0; i < _touched.Length; i++) if (_touched[i] != null) _was[i] = _touched[i].localRotation;
            _hipsWas = _hips.localPosition;
            _hips.position += new Vector3(0f, Mathf.Min(0f, Mathf.Min(dl, dr)), 0f);
            Bend(_upperLeft, _lowerLeft, LeftFoot, left + new Vector3(0f, dl, 0f));
            Bend(_upperRight, _lowerRight, RightFoot, right + new Vector3(0f, dr, 0f));
            for (int i = 0; i < _touched.Length; i++) if (_touched[i] != null) _set[i] = _touched[i].localRotation;
            _hipsSet = _hips.localPosition;
            _planted = true;
        }

        void Bend(Transform upper, Transform lower, Transform foot, Vector3 target)
        {
            if (upper == null || lower == null) return;
            var sole = foot.rotation;           // the foot keeps the angle the clip gave it, whatever the leg does above it
            var knee = transform.forward;
            FigureRig.Solve(upper, lower, foot, target, knee, Vector3.Cross(foot.position - upper.position, knee).normalized, 0.05f);
            foot.rotation = Slope != null ? Quaternion.FromToRotation(Vector3.up, Slope(target)) * sole : sole;
        }
    }
}
