using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What a passenger is visibly doing. Names match the animator states.</summary>
    public enum PassengerPose { idle, idle_hold_rail, walk, board_step, sit_down, sit_idle, stand_up, sleep, angry_idle, react_lurch, react_complain, react_cheer, fall, get_up, exit_step }
    public enum PassengerFace { Calm, Angry, Asleep, Delighted, Scared }

    /// <summary>The look and pose of one passenger model: which clothes, which face, which animation.</summary>
    public sealed class PassengerFigure : MonoBehaviour
    {
        public string Archetype;
        public Animator Animator;
        public GameObject FaceCalm, FaceAngry, FaceAsleep, FaceDelighted, FaceScared;   // the last two are null on unfinished figures
        public GameObject[] HairA, HairB;          // one per level of detail
        public Renderer[] Body;
        public Material PaletteA, PaletteB, PaletteUpset;

        /// <summary>Posture on top of the shared clips; all zero leaves the clips as they are.</summary>
        [System.NonSerialized] public PassengerGait Gait;

        public PassengerPose Pose { get; private set; }
        public PassengerFace Face { get; private set; }
        public int Variant { get; private set; }

        float _hold;
        bool _staysSeated;
        /// <summary>A rider in a wheelchair: the pose still says what they are doing, but the body is shown sitting (falling and getting up stay as they are).</summary>
        public void StaySeated()
        {
            _staysSeated = true;
            if (Animator != null && Animator.isActiveAndEnabled) Animator.Play(Clip(Pose), 0);
        }
        /// <summary>The animator state that shows a pose on this figure.</summary>
        public string Clip(PassengerPose pose) =>
            !_staysSeated || pose == PassengerPose.fall || pose == PassengerPose.get_up || pose == PassengerPose.sleep ? pose.ToString() : nameof(PassengerPose.sit_idle);
        /// <summary>A one-off gesture or step is still playing.</summary>
        public bool Busy => _hold > 0f;

        /// <summary>Clothes and hair follow the passenger id, so the same person looks the same every time.</summary>
        public void Dress(int id)
        {
            Variant = id & 3;
            if (HairA != null) foreach (var g in HairA) g.SetActive((Variant & 1) == 0);
            if (HairB != null) foreach (var g in HairB) g.SetActive((Variant & 1) == 1);
            SetFace(PassengerFace.Calm);
        }

        public void SetFace(PassengerFace face)
        {
            Face = face;
            var shown = face == PassengerFace.Angry ? FaceAngry : face == PassengerFace.Asleep ? FaceAsleep
                : face == PassengerFace.Delighted ? FaceDelighted : face == PassengerFace.Scared ? FaceScared : FaceCalm;
            if (shown == null) shown = FaceCalm;
            foreach (var g in new[] { FaceCalm, FaceAngry, FaceAsleep, FaceDelighted, FaceScared })
                if (g != null) g.SetActive(g == shown);
            var palette = face == PassengerFace.Angry ? PaletteUpset : (Variant & 2) == 0 ? PaletteA : PaletteB;
            if (Body != null) foreach (var r in Body) if (r != null) r.sharedMaterial = palette;
        }

        /// <summary>Change the looping or transitional pose. Ignored while a gesture holds the figure.</summary>
        public void Set(PassengerPose pose)
        {
            if (Busy || pose == Pose) return;
            Pose = pose;
            if (Animator != null && Animator.isActiveAndEnabled) { Animator.speed = 1f; Animator.CrossFadeInFixedTime(Clip(pose), 0.15f, 0); }
        }

        /// <summary>Play a gesture that must finish before anything else.</summary>
        public void Play(PassengerPose pose, float seconds)
        {
            Pose = pose; _hold = seconds;
            if (Animator != null && Animator.isActiveAndEnabled) { Animator.speed = 1f; Animator.CrossFadeInFixedTime(Clip(pose), 0.1f, 0, 0f); }
        }

        public void Tick(float dt) { if (_hold > 0f) _hold -= dt; }

        /// <summary>While walking: play the walk at the pace that keeps the feet from skating at this ground speed (m/s).</summary>
        public void Stride(float groundSpeed)
        {
            if (Pose == PassengerPose.walk && Animator != null) Animator.speed = groundSpeed / (PassengerGait.ClipGroundSpeed(Animator) * Mathf.Max(0.01f, transform.localScale.y));
        }

        // ---- corrective shapes: figures whose meshes carry blend shapes named "pose_*" (so far only gertrude)
        /// <summary>Height of the Hips bone above the figure's root on a seat, the height the seated shapes are made for.</summary>
        const float SeatedHipHeight = 0.575f;

        struct Shape { public SkinnedMeshRenderer Renderer; public int Index; public string Name; }
        Shape[] _shapes = new Shape[0];
        Transform _hips;
        float _seated; bool _hidden;
        /// <summary>Off-screen figures stop animating bones and skinning (the animator's own state machine still runs). Turn off to measure the cost.</summary>
        public static bool CullOffscreen = true;

        void Awake()
        {
            var found = new List<Shape>();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                {
                    var name = r.sharedMesh.GetBlendShapeName(i);
                    var at = name.IndexOf("pose_", System.StringComparison.Ordinal);
                    if (at >= 0) found.Add(new Shape { Renderer = r, Index = i, Name = name.Substring(at) });
                }
            _shapes = found.ToArray();
            // the prefab animates always; nobody needs the bones of a figure the camera cannot see
            if (CullOffscreen && Animator != null && Animator.cullingMode == AnimatorCullingMode.AlwaysAnimate) Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (Animator != null && Animator.isHuman) FindBones();
        }

        static string ShapeFor(PassengerPose pose)
        {
            switch (pose)
            {
                case PassengerPose.sit_idle: return "pose_sit";
                case PassengerPose.sleep: return "pose_sleep";
                case PassengerPose.angry_idle: return "pose_angry";
                case PassengerPose.react_complain: return "pose_complain";
                case PassengerPose.react_cheer: return "pose_cheer";
                default: return null;
            }
        }

        // ---- corrections on top of the clips: posture, and feet that reach the floor from a seat
        enum Bone { Spine, Head, ArmL, ArmR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }
        static readonly HumanBodyBones[] Human =
        {
            HumanBodyBones.Spine, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };
        Transform[] _bones; Quaternion[] _clip, _shown; bool _corrected;
        /// <summary>Height of the ankle above the root when standing, from the bind pose.</summary>
        float _ankle;

        void FindBones()
        {
            _hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
            _bones = new Transform[Human.Length]; _clip = new Quaternion[Human.Length]; _shown = new Quaternion[Human.Length];
            for (int i = 0; i < Human.Length; i++) _bones[i] = Animator.GetBoneTransform(Human[i]);
            var foot = _bones[(int)Bone.FootL];
            _ankle = foot != null ? transform.InverseTransformPoint(foot.position).y : 0.1f;
        }

        /// <summary>Back to what the clip wrote: a bone the animator skipped this frame still carries last frame's correction.</summary>
        void Uncorrect()
        {
            if (!_corrected) return;
            _corrected = false;
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null && _bones[i].localRotation == _shown[i]) _bones[i].localRotation = _clip[i];
        }

        void Turn(Bone b, float degrees, Vector3 axis)
        {
            var t = _bones[(int)b];
            if (t != null && degrees != 0f) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        void Correct()
        {
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _clip[i] = _bones[i].localRotation;
            bool upright = Pose != PassengerPose.fall && Pose != PassengerPose.get_up;
            if (upright)
            {
                float weight = 1f - 0.6f * _seated;
                Turn(Bone.Spine, Gait.Lean * weight, transform.right);
                Turn(Bone.Head, Gait.HeadTilt - Gait.Lean * 0.5f * weight, transform.right);      // the eyes stay forward
                Turn(Bone.ArmL, -Gait.ArmsOut * weight, transform.forward);
                Turn(Bone.ArmR, Gait.ArmsOut * weight, transform.forward);
            }
            if (_seated > 0f && !_staysSeated) { Plant(Bone.ThighL, Bone.ShinL, Bone.FootL); Plant(Bone.ThighR, Bone.ShinR, Bone.FootR); }
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _shown[i] = _bones[i].localRotation;
            _corrected = true;
        }

        /// <summary>Two-bone reach: the toy clips leave the feet in the air from a seat, so open the knee until the ankle is at floor height.</summary>
        void Plant(Bone upper, Bone lower, Bone end)
        {
            Transform thigh = _bones[(int)upper], shin = _bones[(int)lower], foot = _bones[(int)end];
            if (thigh == null || shin == null || foot == null) return;
            var local = transform.InverseTransformPoint(foot.position);
            if (local.y <= _ankle) return;
            local.y = Mathf.Lerp(local.y, _ankle, _seated);
            Vector3 target = transform.TransformPoint(local), a = thigh.position, b = shin.position, c = foot.position;
            var flat = foot.rotation;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            if (ab < 1e-4f || bc < 1e-4f) return;
            float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-3f);
            float knee = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - reach * reach) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            var axis = Vector3.Cross(a - b, c - b);
            axis = axis.sqrMagnitude < 1e-8f ? transform.right : axis.normalized;
            shin.rotation = Quaternion.AngleAxis(knee - Vector3.Angle(a - b, c - b), axis) * shin.rotation;
            thigh.rotation = Quaternion.FromToRotation(foot.position - a, target - a) * thigh.rotation;
            foot.rotation = flat;
        }

        void LateUpdate()
        {
            if (_bones == null) return;
            bool animated = Animator != null && Animator.isActiveAndEnabled;        // off while the ragdoll has the body
            bool sitting = animated && (Pose == PassengerPose.sit_idle || Pose == PassengerPose.sleep);
            // nobody sees the figure: no work; the moment it is seen again everything jumps to where it would be
            bool hidden = CullOffscreen && Body != null && Body.Length > 0 && Body[0] != null && !Seen();
            if (hidden) { _hidden = true; return; }
            bool snap = _hidden; _hidden = false;
            var wanted = animated ? ShapeFor(Pose) : null;
            float step = snap ? 100f : 400f * Time.deltaTime;
            foreach (var s in _shapes)
            {
                var now = s.Renderer.GetBlendShapeWeight(s.Index);
                var next = Mathf.MoveTowards(now, s.Name == wanted ? 100f : 0f, step);
                if (next != now) s.Renderer.SetBlendShapeWeight(s.Index, next);
            }
            _seated = Mathf.MoveTowards(_seated, sitting ? 1f : 0f, snap ? 1f : 4f * Time.deltaTime);
            Uncorrect();
            if (!animated) return;
            // Humanoid retargeting scales the clip's hip height by body size; the seat does not, so figures with seated shapes have the
            // hips put where the shapes expect them. An absolute target, so it cannot drift when the animator skips a frame.
            if (_shapes.Length > 0 && _seated > 0f && _hips != null)
            {
                var height = transform.InverseTransformPoint(_hips.position).y;
                _hips.position += transform.TransformVector(new Vector3(0f, (SeatedHipHeight / transform.localScale.y - height) * _seated, 0f));
            }
            Correct();
        }

        bool Seen()
        {
            foreach (var r in Body) if (r != null && r.isVisible) return true;
            return false;
        }

        void OnEnable() { if (Animator != null) Animator.Play(Clip(Pose), 0); }
    }
}
