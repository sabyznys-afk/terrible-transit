using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What a passenger is visibly doing. Names match the animator states.</summary>
    public enum PassengerPose { idle, idle_hold_rail, walk, board_step, sit_down, sit_idle, stand_up, sleep, angry_idle, react_lurch, react_complain, react_cheer, fall, get_up, exit_step }
    public enum PassengerFace { Calm, Angry, Asleep }

    /// <summary>The look and pose of one passenger model: which clothes, which face, which animation.</summary>
    public sealed class PassengerFigure : MonoBehaviour
    {
        public string Archetype;
        public Animator Animator;
        public GameObject FaceCalm, FaceAngry, FaceAsleep;
        public GameObject[] HairA, HairB;          // one per level of detail
        public Renderer[] Body;
        public Material PaletteA, PaletteB, PaletteUpset;

        public PassengerPose Pose { get; private set; }
        public PassengerFace Face { get; private set; }
        public int Variant { get; private set; }

        float _hold;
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
            if (FaceCalm != null) FaceCalm.SetActive(face == PassengerFace.Calm);
            if (FaceAngry != null) FaceAngry.SetActive(face == PassengerFace.Angry);
            if (FaceAsleep != null) FaceAsleep.SetActive(face == PassengerFace.Asleep);
            var palette = face == PassengerFace.Angry ? PaletteUpset : (Variant & 2) == 0 ? PaletteA : PaletteB;
            if (Body != null) foreach (var r in Body) if (r != null) r.sharedMaterial = palette;
        }

        /// <summary>Change the looping or transitional pose. Ignored while a gesture holds the figure.</summary>
        public void Set(PassengerPose pose)
        {
            if (Busy || pose == Pose) return;
            Pose = pose;
            if (Animator != null && Animator.isActiveAndEnabled) Animator.CrossFadeInFixedTime(pose.ToString(), 0.15f, 0);
        }

        /// <summary>Play a gesture that must finish before anything else.</summary>
        public void Play(PassengerPose pose, float seconds)
        {
            _hold = 0f; Pose = pose; _hold = seconds;
            if (Animator != null && Animator.isActiveAndEnabled) Animator.CrossFadeInFixedTime(pose.ToString(), 0.1f, 0, 0f);
        }

        public void Tick(float dt) { if (_hold > 0f) _hold -= dt; }

        void OnEnable() { if (Animator != null) Animator.Play(Pose.ToString(), 0); }
    }
}
