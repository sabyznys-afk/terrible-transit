using System.Collections.Generic;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What a passenger is visibly doing. Names match the animator states.</summary>
    public enum PassengerPose { idle, idle_hold_rail, walk, board_step, sit_down, sit_idle, stand_up, sleep, angry_idle, react_lurch, react_complain, react_cheer, fall, get_up, exit_step }
    public enum PassengerFace { Calm, Angry, Asleep, Delighted, Scared }

    /// <summary>The look and pose of one passenger model: which clothes, which face, which animation.</summary>
    public sealed partial class PassengerFigure : MonoBehaviour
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
        /// <summary>Shown sitting whatever they are doing: a wheelchair.</summary>
        public bool Sitting => _staysSeated;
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
            palette = PassengerWardrobe.Dressed(palette, face == PassengerFace.Angry ? 0 : _top, _legs);        // an angry top is red
            if (Body != null) foreach (var r in Body) if (r != null) r.sharedMaterial = palette;
        }

        /// <summary>Change the looping or transitional pose. Ignored while a gesture holds the figure.</summary>
        public void Set(PassengerPose pose)
        {
            if (Busy || pose == Pose) return;
            Pose = pose;
            if (Animator != null && Animator.isActiveAndEnabled)
            {
                // two people in one loop neither start it together nor keep step
                bool loops = Loops(pose);
                Animator.speed = loops ? _clipSpeed : 1f;
                // nor do two walkers set off on the same foot
                float from = loops ? _clipPhase * 2f : pose == PassengerPose.walk && _alive ? _manner.WalkPhase * WalkCycleSeconds : 0f;
                Animator.CrossFadeInFixedTime(Clip(pose), 0.15f, 0, from);
            }
        }

        /// <summary>Play a gesture that must finish before anything else.</summary>
        public void Play(PassengerPose pose, float seconds)
        {
            Pose = pose; _hold = seconds;
            // a gesture is made at the person's own speed; steps, falls and seats keep the common time, things move along with them
            bool own = _alive && (pose == PassengerPose.react_lurch || pose == PassengerPose.react_complain || pose == PassengerPose.react_cheer);
            // somebody on their front is posed by hand over the idle clip (PassengerFigureRise)
            _rising = pose == PassengerPose.get_up && _foundProne; _foundProne = false;
            if (_rising) { _riseFrom = Time.time; _riseFor = Mathf.Max(0.1f, seconds); }
            if (Animator != null && Animator.isActiveAndEnabled) { Animator.speed = own ? _manner.Tempo : 1f; Animator.CrossFadeInFixedTime(Clip(_rising ? PassengerPose.idle : pose), 0.1f, 0, 0f); }
        }

        public void Tick(float dt) { if (_hold > 0f) _hold -= dt; }

        byte _top, _legs; float _clipPhase, _clipSpeed = 1f;
        static bool Loops(PassengerPose p) =>
            p == PassengerPose.idle || p == PassengerPose.idle_hold_rail || p == PassengerPose.sit_idle || p == PassengerPose.sleep || p == PassengerPose.angry_idle;

        /// <summary>This person's clothes and timing (<see cref="PassengerLook"/>).</summary>
        public void Individual(in PassengerLook look)
        {
            _top = look.Top; _legs = look.Legs; _clipPhase = look.ClipPhase; _clipSpeed = look.ClipSpeed;
            SetFace(Face);
            Keep();
        }

        /// <summary>Has what <see cref="PassengerCostume.Extras"/> gave them.</summary>
        [System.NonSerialized] public bool Accessorised;
        [System.NonSerialized] public GameObject Phone, Book;
        /// <summary>Carries something in the left hand, which is the one gestures use (the right one holds the rail).</summary>
        [System.NonSerialized] public bool HandsFull;

        // ---- something of one's own to do (IdleSchedule): bone poses over the clip, eased in and out
        const float ActEase = 0.35f;
        IdleAction _wanted, _acting; float _actFor, _actOf, _actSide, _actWeight;
        public IdleAction Acting => _acting;

        /// <summary>Say every frame what the person is doing; side is -1 or 1, where the window or the neighbour is.</summary>
        public void Act(IdleAction action, float elapsed, float duration, float side)
        {
            // full hands cannot hold a phone or a book, and would lift their bag to their face
            if (HandsFull && (action == IdleAction.Phone || action == IdleAction.Read || action == IdleAction.Watch || action == IdleAction.AdjustClothes)) action = IdleAction.LookAround;
            _wanted = action;
            if (action == IdleAction.None) return;       // what is being put down keeps its own timing
            _actFor = elapsed; _actOf = duration; _actSide = side < 0f ? -1f : 1f;
        }

        void Ease(bool allowed)
        {
            float goal = 0f;
            if (_wanted == _acting && _acting != IdleAction.None && allowed) goal = Mathf.Clamp01(Mathf.Min(_actFor, _actOf - _actFor) / ActEase);
            _actWeight = Mathf.MoveTowards(_actWeight, goal, Time.deltaTime / ActEase);
            if (_actWeight <= 0f && _wanted != _acting) _acting = _wanted;
            bool phone = _actWeight > 0.4f && _acting == IdleAction.Phone, book = _actWeight > 0.4f && _acting == IdleAction.Read;
            if (Phone != null && Phone.activeSelf != phone) Phone.SetActive(phone);
            if (Book != null && Book.activeSelf != book) Book.SetActive(book);
        }

        // degrees about the figure's own axes; a negative pitch brings a hanging arm forward and up. One-handed gestures use the left
        // arm: on the rail the right one is up on it.
        void Gesture()
        {
            float w = _actWeight; if (w <= 0f) return;
            Vector3 right = transform.right, up = transform.up, ahead = transform.forward;
            float t = _actFor;
            switch (_acting)
            {
                case IdleAction.LookAround: Turn(Bone.Head, 50f * w * Mathf.Sin(t * 1.9f), up); break;
                case IdleAction.LookOutWindow: Turn(Bone.Spine, 12f * w * _actSide, up); Turn(Bone.Head, 55f * w * _actSide, up); break;
                case IdleAction.Phone: Turn(Bone.ArmL, -20f * w, right); Turn(Bone.ForeL, -85f * w, right); Turn(Bone.Head, 18f * w, right); break;
                case IdleAction.Watch: Turn(Bone.ArmL, -25f * w, right); Turn(Bone.ForeL, -80f * w, right); Turn(Bone.Head, 20f * w, right); Turn(Bone.Head, -12f * w, up); break;
                case IdleAction.Read:
                    Turn(Bone.ArmL, -25f * w, right); Turn(Bone.ForeL, -75f * w, right);
                    if (Pose != PassengerPose.idle_hold_rail) { Turn(Bone.ArmR, -25f * w, right); Turn(Bone.ForeR, -75f * w, right); }
                    Turn(Bone.Head, 22f * w, right);
                    break;
                case IdleAction.Talk:
                    Turn(Bone.Head, 35f * w * _actSide, up); Turn(Bone.Head, 5f * w * Mathf.Sin(t * 4.3f), right);
                    if (!HandsFull) Turn(Bone.ForeL, -(45f + 18f * Mathf.Sin(t * 5.7f)) * w, right);
                    break;
                case IdleAction.AdjustClothes: Turn(Bone.ArmL, -38f * w, right); Turn(Bone.ForeL, -(112f + 8f * Mathf.Sin(t * 9f)) * w, right); Turn(Bone.Head, 10f * w, right); break;
                case IdleAction.ShiftWeight: Turn(Bone.Spine, 6f * w * Mathf.Sin(t * 2.4f), ahead); Turn(Bone.Head, -4f * w * Mathf.Sin(t * 2.4f), ahead); break;
            }
        }

        /// <summary>While walking: play the walk at the pace that keeps the feet from skating at this ground speed (m/s).</summary>
        public void Stride(float groundSpeed)
        {
            if (Pose == PassengerPose.walk && Animator != null) Animator.speed = groundSpeed / (PassengerGait.ClipGroundSpeed(Animator) * Mathf.Max(0.01f, transform.localScale.y) * StepLength);
        }

        // ---- corrective shapes: figures whose meshes carry blend shapes named "pose_*"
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

        // ---- corrections on top of the clips: posture. Seated legs are left to the meshes' own "pose_*" shapes, which put the feet down
        enum Bone { Spine, Head, ArmL, ArmR, ForeL, ForeR }
        static readonly HumanBodyBones[] Human =
        {
            HumanBodyBones.Spine, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
        };
        Transform[] _bones; Quaternion[] _clip, _shown; bool _corrected;

        // ---- balance (RiderBalance): set by the crowd every frame
        /// <summary>Where the hand that holds on goes (world: a pole or a rail), or null.</summary>
        [System.NonSerialized] public Vector3? HoldGrip;
        /// <summary>Lean of the upper body and head on top of the clip (a world rotation), for somebody in a seat.</summary>
        [System.NonSerialized] public Quaternion UpperLean = Quaternion.identity;
        /// <summary>How far the arm has gone to the pole or rail, 0..1.</summary>
        public float Reached => _reach;
        const float ReachEase = 0.25f;
        float _reach; Vector3 _gripLocal; Transform _handL, _handR, _stretched; Vector3 _handLRest, _handRRest;

        void HoldOn()
        {
            if (HoldGrip.HasValue) _gripLocal = transform.InverseTransformPoint(HoldGrip.Value);
            _reach = Mathf.MoveTowards(_reach, HoldGrip.HasValue ? 1f : 0f, Time.deltaTime / ReachEase);
            if (_reach <= 0f) return;
            bool right = HandsFull || _gripLocal.x >= -0.05f;       // what somebody carries is in the left hand
            var upper = _bones[(int)(right ? Bone.ArmR : Bone.ArmL)]; var lower = _bones[(int)(right ? Bone.ForeR : Bone.ForeL)]; var hand = right ? _handR : _handL;
            if (upper == null || lower == null || hand == null) return;
            var target = Vector3.Lerp(hand.position, transform.TransformPoint(_gripLocal), _reach);
            if (!FigureRig.Solve(upper, lower, hand, target, -transform.up, upper.right)) return;
            // toy arms are short: a little short of the grip, the forearm stretches the rest of the way
            if ((target - hand.position).magnitude < FigureRig.MaxStretch) { hand.position = target; _stretched = hand; }
        }

        void FindBones()
        {
            _hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
            _bones = new Transform[Human.Length]; _clip = new Quaternion[Human.Length]; _shown = new Quaternion[Human.Length];
            for (int i = 0; i < Human.Length; i++) _bones[i] = Animator.GetBoneTransform(Human[i]);
            _handL = Animator.GetBoneTransform(HumanBodyBones.LeftHand); _handR = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            FindLegs();
            if (_handL != null) _handLRest = _handL.localPosition;
            if (_handR != null) _handRRest = _handR.localPosition;
        }

        /// <summary>Back to what the clip wrote: a bone the animator skipped this frame still carries last frame's correction.</summary>
        void Uncorrect()
        {
            if (!_corrected) return;
            _corrected = false;
            if (_stretched != null) { _stretched.localPosition = _stretched == _handL ? _handLRest : _handRRest; _stretched = null; }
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
                if (_alive) RelaxRailArm();
                LiveBody();
                Gesture();
                var spine = _bones[(int)Bone.Spine]; var head = _bones[(int)Bone.Head];
                if (UpperLean != Quaternion.identity)
                {
                    if (spine != null) spine.rotation = UpperLean * spine.rotation;
                    if (head != null) head.rotation = Quaternion.Slerp(Quaternion.identity, UpperLean, 0.5f) * head.rotation;      // the head goes further than the back
                }
                LiveHead();
                HoldOn();      // last: the hand stays on the rail whatever the back and shoulders do
            }
            else
            {
                _reach = 0f;
                if (RisingFaceDown) RiseFromFront();
            }
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _shown[i] = _bones[i].localRotation;
            _corrected = true;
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
            if (animated) UncorrectLegs(); else _legsMoved = _hipsMoved = _hipsTurned = false;      // a ragdoll keeps the pose it was given
            TickLife(Time.deltaTime, animated);
            Ease(animated && (Pose == PassengerPose.idle || Pose == PassengerPose.idle_hold_rail || Pose == PassengerPose.sit_idle));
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

        /// <summary>Some camera draws them now.</summary>
        internal bool Seen()
        {
            foreach (var r in Body) if (r != null && r.isVisible) return true;
            return false;
        }

        void OnEnable()
        {
            if (Animator == null) return;
            NoticeProne();
            Animator.Play(Clip(Pose), 0);
            Keep();
        }

        // Somebody who has only ever stood idle never goes through Set (idle is where a figure starts), so their own place in
        // the loop and their own speed are given here, or everyone at a stop would breathe and turn their head together
        void Keep()
        {
            if (Animator == null || !Animator.isActiveAndEnabled || Busy || !Loops(Pose)) return;
            Animator.speed = _clipSpeed;
            Animator.Play(Clip(Pose), 0, _clipPhase);
        }
    }
}
