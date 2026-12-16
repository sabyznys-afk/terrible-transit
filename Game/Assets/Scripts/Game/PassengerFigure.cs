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
            if (Animator != null && Animator.isActiveAndEnabled) Animator.CrossFadeInFixedTime(Clip(pose), 0.15f, 0);
        }

        /// <summary>Play a gesture that must finish before anything else.</summary>
        public void Play(PassengerPose pose, float seconds)
        {
            _hold = 0f; Pose = pose; _hold = seconds;
            if (Animator != null && Animator.isActiveAndEnabled) Animator.CrossFadeInFixedTime(Clip(pose), 0.1f, 0, 0f);
        }

        public void Tick(float dt) { if (_hold > 0f) _hold -= dt; }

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
            if (_shapes.Length > 0 && Animator != null && Animator.isHuman) _hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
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

        void LateUpdate()
        {
            if (_shapes.Length == 0) return;
            bool animated = Animator != null && Animator.isActiveAndEnabled;        // off while the ragdoll has the body
            bool sitting = animated && (Pose == PassengerPose.sit_idle || Pose == PassengerPose.sleep);
            // nobody sees the figure: no shape or hips work; the moment it is seen again the shapes jump to where they would be
            bool hidden = CullOffscreen && !_shapes[0].Renderer.isVisible;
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
            if (!animated || _seated <= 0f || _hips == null) return;
            // Humanoid retargeting scales the clip's hip height by body size; the seat does not, so the hips are put where the shapes expect them.
            // An absolute target, so it cannot drift when the animator skips a frame.
            var height = transform.InverseTransformPoint(_hips.position).y;
            _hips.position += transform.TransformVector(new Vector3(0f, (SeatedHipHeight / transform.localScale.y - height) * _seated, 0f));
        }

        void OnEnable() { if (Animator != null) Animator.Play(Clip(Pose), 0); }
    }
}
