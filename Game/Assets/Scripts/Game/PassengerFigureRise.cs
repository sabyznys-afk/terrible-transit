// The figure around a ragdoll fall: what is put away while physics has the body, and getting up from face down. The shared get_up
// clip starts on the back, so somebody left on their front is posed here: push up, hands and knees, crouch, stand, turning from the
// way the head pointed to the way the figure is to face. Solved in world space over the idle clip, so it relies on no bone's axes.
// Presentation only; PROVISIONAL, not yet seen in the game.
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class PassengerFigure
    {
        /// <summary>Somebody left on their front gets up from their front. False: the get_up clip for everyone.</summary>
        public static bool FaceDownGetUp = true;
        /// <summary>Getting up from their front.</summary>
        public bool RisingFaceDown => _rising && Pose == PassengerPose.get_up;

        const int Posables = 13;        // hips, the six corrected bones, the six leg bones
        bool _foundProne, _rising, _hipsTurned;
        float _riseFrom, _riseFor, _lyingYaw;
        Quaternion[] _lying; Vector3 _lyingHips;
        Quaternion _hipsTurnClip, _hipsTurnShown;

        Transform Posable(int i) => i == 0 ? _hips : i <= 6 ? _bones[i - 1] : Leg(i - 7);

        // switched off while physics has the body: nothing held or stretched goes with it
        void OnDisable()
        {
            if (_stretched != null) { _stretched.localPosition = _stretched == _handL ? _handLRest : _handRRest; _stretched = null; }
            _reach = 0f; _actWeight = 0f; _acting = IdleAction.None;
            if (Phone != null) Phone.SetActive(false);
            if (Book != null) Book.SetActive(false);
        }

        // on being switched on again the bones are still where the body lay
        void NoticeProne()
        {
            _foundProne = false;
            if (!FaceDownGetUp || _staysSeated || _bones == null || !Legs) return;
            var head = _bones[(int)Bone.Head]; var armL = _bones[(int)Bone.ArmL]; var armR = _bones[(int)Bone.ArmR];
            if (head == null || armL == null || armR == null) return;
            var up = transform.up;
            var trunk = (head.position - _hips.position).normalized;
            if (Vector3.Dot(trunk, up) > 0.6f) return;                                                              // not lying
            if (Vector3.Dot(Vector3.Cross(armR.position - armL.position, trunk).normalized, up) > -0.25f) return;     // on the back or side
            var toHead = Vector3.ProjectOnPlane(trunk, up);
            if (toHead.sqrMagnitude < 0.01f) return;
            _lyingYaw = Vector3.SignedAngle(transform.forward, toHead, up);
            if (_lying == null) _lying = new Quaternion[Posables];
            for (int i = 0; i < Posables; i++) { var t = Posable(i); _lying[i] = t != null ? t.localRotation : Quaternion.identity; }
            _lyingHips = _hips.localPosition;
            _foundProne = true;
        }

        void RiseFromFront()
        {
            if (!Legs) return;
            float elapsed = Time.time - _riseFrom;
            var f = FaceDownRise.At(elapsed / _riseFor);
            Vector3 up = transform.up, root = transform.position;
            var face = Quaternion.AngleAxis(_lyingYaw * (1f - f.Turn), up);
            Vector3 ahead = face * transform.forward, right = face * transform.right;

            // what the idle clip has, which is where this ends
            Vector3 hips = _hips.position - root, footL = _footL.position - _hips.position, footR = _footR.position - _hips.position;
            Quaternion soleL = _footL.rotation, soleR = _footR.rotation;
            float height = Vector3.Dot(hips, up), ankle = Vector3.Dot(_footL.position - root, up);
            float leg = Vector3.Distance(_thighL.position, _shinL.position) + Vector3.Distance(_shinL.position, _footL.position);

            KeepLegs();
            _hipsClip = _hips.localPosition; _hipsTurnClip = _hips.localRotation;
            var under = root + face * Vector3.ProjectOnPlane(hips, up) - ahead * (0.25f * f.Back);
            _hips.rotation = Quaternion.AngleAxis(f.Pitch, right) * face * _hips.rotation;
            _hips.position = under + up * (height * f.Hips);

            void Foot(Transform thigh, Transform shin, Transform foot, Vector3 offset, Quaternion sole)
            {
                var target = under + face * Vector3.ProjectOnPlane(offset, up) - ahead * (leg * f.Back) + up * ankle;
                FigureRig.Solve(thigh, shin, foot, target, ahead - up * (f.Pitch / 60f), right);       // knees to the floor, not through the back
                foot.rotation = Quaternion.AngleAxis(70f * f.Back, right) * face * sole;
            }
            Foot(_thighL, _shinL, _footL, footL, soleL); Foot(_thighR, _shinR, _footR, footR, soleR);

            void Hand(Transform upper, Transform lower, Transform hand, float side)
            {
                if (upper == null || lower == null || hand == null || f.Hands <= 0f) return;
                var floor = upper.position - up * (Vector3.Dot(upper.position - root, up) - 0.05f) + ahead * 0.06f + right * (0.07f * side);
                FigureRig.Solve(upper, lower, hand, Vector3.Lerp(hand.position, floor, f.Hands), right * side - ahead, right);
            }
            Hand(_bones[(int)Bone.ArmL], _bones[(int)Bone.ForeL], _handL, -1f);
            Hand(_bones[(int)Bone.ArmR], _bones[(int)Bone.ForeR], _handR, 1f);
            Turn(Bone.Head, -0.6f * Mathf.Min(f.Pitch, 70f), right);      // looking where they are going, not at the floor

            float into = Mathf.SmoothStep(0f, 1f, elapsed / (_riseFor * FaceDownRise.LyingShare));
            if (into < 1f)
            {
                for (int i = 0; i < Posables; i++) { var t = Posable(i); if (t != null) t.localRotation = Quaternion.Slerp(_lying[i], t.localRotation, into); }
                _hips.localPosition = Vector3.Lerp(_lyingHips, _hips.localPosition, into);
            }
            _hipsShown = _hips.localPosition; _hipsTurnShown = _hips.localRotation; _hipsMoved = _hipsTurned = true;
            LegsDone();
        }
    }
}
