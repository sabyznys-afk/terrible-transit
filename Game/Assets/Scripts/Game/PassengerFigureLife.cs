// The person in the figure: what goes on top of the shared clips so that two of them never move alike. Weight from foot to foot, a walk
// of their own, a head that looks at things, arms and knees against the bus, a way of sitting, and short movements of their own.
// All of it is off until Live is called, and none of it moves the figure's root. Presentation only; every number is PROVISIONAL.
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class PassengerFigure
    {
        /// <summary>Seconds of one walk cycle of the shared clip (32 frames at 30 per second).</summary>
        const float WalkCycleSeconds = 32f / 30f;
        /// <summary>The most the head turns off the way the body faces, up, and down (degrees).</summary>
        public const float HeadYawMost = 70f, HeadUpMost = 18f, HeadDownMost = 26f;

        bool _alive;
        PassengerManner _manner; WeightShift _weight;
        public bool Alive => _alive;
        public PassengerManner Manner => _manner;
        /// <summary>False leaves the body as the clip has it, apart from the free arm: the player's own body seen through its eyes.</summary>
        [System.NonSerialized] public bool Posed = true;

        /// <summary>
        /// Give this figure its person. <paramref name="ofTheCrew"/> is for somebody without a <see cref="PassengerLook"/>: it sets where in
        /// the looping clips they are, keeps the common step length and leaves the way they sit to the clip (a driver has a wheel to hold).
        /// </summary>
        public void Live(in PassengerManner manner, int id, bool ofTheCrew = false)
        {
            _alive = true; _manner = manner; _weight = new WeightShift(id, manner.ShiftEvery);
            _ofTheCrew = ofTheCrew;
            if (ofTheCrew) { _clipPhase = manner.WalkPhase; _clipSpeed = manner.Tempo; Keep(); }
        }

        bool _ofTheCrew;
        float StepLength => _alive && !_ofTheCrew ? _manner.Stride : 1f;

        // ---- where the head goes
        float _yawGoal, _pitchGoal, _yaw, _pitch, _yawRate, _pitchRate;

        /// <summary>Degrees off the way the body faces: right and down are positive. Set every frame by whoever draws them.</summary>
        public void LookToward(float yaw, float pitch)
        {
            _yawGoal = Mathf.Clamp(yaw, -HeadYawMost, HeadYawMost);
            _pitchGoal = Mathf.Clamp(pitch, -HeadUpMost, HeadDownMost);
        }

        /// <summary>Turn the head to a point of the world; something behind them they leave alone.</summary>
        public void LookAt(Vector3 point)
        {
            var from = _bones != null && _bones[(int)Bone.Head] != null ? _bones[(int)Bone.Head].position : transform.position + Vector3.up * 1.4f;
            var to = transform.InverseTransformDirection(point - from);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) > 125f) { LookToward(0f, 0f); return; }
            LookToward(yaw, -Mathf.Atan2(to.y, Mathf.Sqrt(to.x * to.x + to.z * to.z)) * Mathf.Rad2Deg);
        }

        /// <summary>Where the head is turned to now (degrees), after its own easing.</summary>
        public Vector2 HeadTurn => new Vector2(_yaw, _pitch);

        // ---- what the bus does to them
        Vector2 _feltGoal, _felt;

        /// <summary>The bus's acceleration where they are, as the figure sees it: x to their right, y forward (m/s2).</summary>
        public void Feel(Vector2 acceleration) => _feltGoal = acceleration;

        // ---- making room
        float _aside, _asideGoal;

        /// <summary>-1..1: turn the shoulders out of somebody's way, to the right of the figure when positive.</summary>
        public void GiveWay(float side) => _asideGoal = Mathf.Clamp(side, -1f, 1f);

        // ---- short movements of their own
        Flourish _flourish; float _flourishIn, _flourishFor, _flourishAt;

        public Flourish Flourishing => _flourishAt < _flourishFor ? _flourish : Flourish.None;

        /// <summary>After <paramref name="delay"/> seconds, for <paramref name="seconds"/>. With something in the left hand only the right arm and the head are used.</summary>
        public void Perform(Flourish flourish, float delay, float seconds)
        {
            if (HandsFull && (flourish == Flourish.RubHead || flourish == Flourish.BrushDown || flourish == Flourish.Wave)) flourish = Flourish.ShakeHead;
            _flourish = flourish; _flourishIn = delay; _flourishFor = seconds; _flourishAt = 0f;
        }

        // ---- legs and hips, which only this file touches
        Transform _thighL, _thighR, _shinL, _shinR, _footL, _footR;
        readonly Quaternion[] _legClip = new Quaternion[6], _legShown = new Quaternion[6];
        Vector3 _hipsClip, _hipsShown;
        bool _legsMoved, _hipsMoved;
        float _walkWeight, _standWeight, _freeArm, _lifeTime;

        void FindLegs()
        {
            _thighL = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); _thighR = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _shinL = Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); _shinR = Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _footL = Animator.GetBoneTransform(HumanBodyBones.LeftFoot); _footR = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
        }

        Transform Leg(int i) => i == 0 ? _thighL : i == 1 ? _shinL : i == 2 ? _footL : i == 3 ? _thighR : i == 4 ? _shinR : _footR;

        void UncorrectLegs()
        {
            if (_legsMoved)
                for (int i = 0; i < 6; i++) if (Leg(i).localRotation == _legShown[i]) Leg(i).localRotation = _legClip[i];
            if (_hipsMoved && _hips.localPosition == _hipsShown) _hips.localPosition = _hipsClip;
            if (_hipsTurned && _hips.localRotation == _hipsTurnShown) _hips.localRotation = _hipsTurnClip;
            _legsMoved = _hipsMoved = _hipsTurned = false;
        }

        bool Legs => _hips != null && _thighL != null && _thighR != null && _shinL != null && _shinR != null && _footL != null && _footR != null;
        void KeepLegs() { for (int i = 0; i < 6; i++) _legClip[i] = Leg(i).localRotation; }
        void LegsDone() { for (int i = 0; i < 6; i++) _legShown[i] = Leg(i).localRotation; _legsMoved = true; }

        // eases what has to ease, also while nothing of it shows
        void TickLife(float dt, bool animated)
        {
            if (!(dt > 0f)) return;
            _lifeTime += dt;
            bool standing = Pose == PassengerPose.idle || Pose == PassengerPose.idle_hold_rail || Pose == PassengerPose.angry_idle;
            _walkWeight = Mathf.MoveTowards(_walkWeight, animated && Pose == PassengerPose.walk && !_staysSeated ? 1f : 0f, dt * 5f);
            _standWeight = Mathf.MoveTowards(_standWeight, animated && standing && !_staysSeated ? 1f : 0f, dt * 2.5f);
            _freeArm = Mathf.MoveTowards(_freeArm, Pose == PassengerPose.idle_hold_rail && !_staysSeated ? 1f : 0f, dt * 3.5f);
            if (!_alive) return;
            _felt = Vector2.Lerp(_felt, _feltGoal, 1f - Mathf.Exp(-dt / _manner.Reaction));
            _aside = Mathf.MoveTowards(_aside, _asideGoal, dt * 3f);
            bool busy = _actWeight > 0f || Pose == PassengerPose.sleep;       // a pastime or sleep has the head
            _yaw = Mathf.SmoothDampAngle(_yaw, busy ? 0f : _yawGoal, ref _yawRate, 0.22f, _manner.HeadSpeed, dt);
            _pitch = Mathf.SmoothDampAngle(_pitch, busy ? 0f : _pitchGoal, ref _pitchRate, 0.22f, _manner.HeadSpeed, dt);
            _weight.Tick(dt);
            if (_flourishIn > 0f) _flourishIn -= dt; else if (_flourishAt < _flourishFor) _flourishAt += dt;
        }

        // the arm the clip has up on the rail hangs by their side until they take hold
        void RelaxRailArm()
        {
            if (_freeArm <= 0f) return;
            var upper = _bones[(int)Bone.ArmR]; var lower = _bones[(int)Bone.ForeR]; var hand = _handR;
            if (upper == null || lower == null || hand == null) return;
            Quaternion was = upper.rotation, bent = lower.localRotation;
            var down = -transform.up + transform.right * 0.2f + transform.forward * (0.06f + Gait.Lean * 0.01f);
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            if (!FigureRig.Solve(upper, lower, hand, upper.position + down.normalized * (length * 0.97f), -transform.forward, upper.right)) return;
            if (_freeArm >= 1f) return;
            var now = lower.localRotation;
            upper.rotation = Quaternion.Slerp(was, upper.rotation, _freeArm);
            lower.localRotation = Quaternion.Slerp(bent, now, _freeArm);
        }

        static bool FacingForwardPose(PassengerPose p) => p != PassengerPose.board_step && p != PassengerPose.exit_step && p != PassengerPose.sit_down && p != PassengerPose.stand_up;

        void LiveBody()
        {
            if (!_alive || !Posed) return;
            if (Legs) KeepLegs();
            Walking();
            SeatHabits();
            AgainstTheBus();
            if (_aside != 0f) { Turn(Bone.Spine, 16f * _aside, transform.up); Turn(Bone.Head, -10f * _aside, transform.up); Turn(Bone.Spine, 4f * _aside, -transform.forward); }
            Standing();
        }

        // a step of their own length, their own arm swing, shoulders and hips that answer the legs
        void Walking()
        {
            float w = _walkWeight; if (w <= 0f || !Legs) return;
            Vector3 right = transform.right, up = transform.up, ahead = transform.forward;
            float SwingOf(Transform from, Transform to) => Vector3.SignedAngle(-up, Vector3.ProjectOnPlane(to.position - from.position, right), right);
            float step = StepLength - 1f;
            float left = SwingOf(_thighL, _shinL);
            if (step != 0f)
            {
                void Longer(Transform thigh, Transform shin, Transform foot)
                {
                    var sole = foot.rotation;
                    thigh.rotation = Quaternion.AngleAxis(SwingOf(thigh, shin) * step * w, right) * thigh.rotation;
                    foot.rotation = sole;
                }
                Longer(_thighL, _shinL, _footL); Longer(_thighR, _shinR, _footR);
                LegsDone();
            }
            float arms = (_manner.ArmSwing - 1f) * w;
            Transform armL = _bones[(int)Bone.ArmL], foreL = _bones[(int)Bone.ForeL], armR = _bones[(int)Bone.ArmR], foreR = _bones[(int)Bone.ForeR];
            if (armL != null && foreL != null) Turn(Bone.ArmL, SwingOf(armL, foreL) * (HandsFull ? -0.5f * w : arms), right);
            if (armR != null && foreR != null) Turn(Bone.ArmR, SwingOf(armR, foreR) * arms, right);
            float phase = Mathf.Clamp(-left / 30f, -1f, 1f) * w;      // 1: left foot forward
            Turn(Bone.Spine, -_manner.ShoulderTurn * phase, up);
            Turn(Bone.Head, _manner.ShoulderTurn * phase, up);
            Turn(Bone.Spine, _manner.HipSway * phase, ahead);
            Turn(Bone.Head, -_manner.HipSway * phase, ahead);
        }

        void SeatHabits()
        {
            // somebody being thrown about stops slouching or leaning forward of their own accord
            float w = _seated * (1f - 0.7f * Mathf.Clamp01((_felt.magnitude - 1.2f) / 2f)); if (w <= 0f || _ofTheCrew) return;
            Vector3 right = transform.right, up = transform.up, ahead = transform.forward;
            bool asleep = Pose == PassengerPose.sleep;
            Turn(Bone.Spine, _manner.SitRoll * w, ahead);
            Turn(Bone.Head, -_manner.SitRoll * 0.5f * w, ahead);
            if (asleep) return;
            // arm turns stay small: the seated corrective shapes were made for the clip's arms
            switch (_manner.Sits)
            {
                case SitStyle.Slouched: Turn(Bone.Spine, -9f * w, right); Turn(Bone.Head, 9f * w, right); Turn(Bone.ForeL, 10f * w, right); break;
                case SitStyle.LeaningForward:
                    Turn(Bone.Spine, 10f * w, right); Turn(Bone.Head, -8f * w, right);
                    Turn(Bone.ForeL, -16f * w, right); Turn(Bone.ForeR, -16f * w, right);
                    break;
                case SitStyle.TowardWindow:
                {
                    float side = transform.localPosition.x < 0f ? -1f : 1f;       // the window nearest their seat (bus-local)
                    Turn(Bone.Spine, 9f * side * w, up); Turn(Bone.Spine, -4f * side * w, ahead);
                    break;
                }
                case SitStyle.ArmsIn:
                    Turn(Bone.ArmL, -10f * w, right); Turn(Bone.ForeL, -12f * w, right); Turn(Bone.ForeL, 22f * w, up);
                    Turn(Bone.ArmR, -8f * w, right); Turn(Bone.ForeR, -16f * w, right); Turn(Bone.ForeR, -22f * w, up);
                    break;
                default: Turn(Bone.Spine, -2f * w, right); break;
            }
        }

        // the head goes where the body went a moment ago, and free arms come out to catch themselves
        void AgainstTheBus()
        {
            float felt = _felt.magnitude; if (felt < 0.15f) return;
            Vector3 right = transform.right, ahead = transform.forward;
            // small: the balance lean (RiderBalance) is the large movement, this is only the head and chest arriving late
            Turn(Bone.Head, Mathf.Clamp(-_felt.y * 1.5f, -8f, 8f), right);
            Turn(Bone.Head, Mathf.Clamp(_felt.x * 1.2f, -7f, 7f), ahead);
            Turn(Bone.Spine, Mathf.Clamp(-_felt.y * 0.5f, -3f, 3f), right);
            float much = Mathf.Clamp01((felt - 1.4f) / 3.2f) * _manner.Brace;
            if (much <= 0f) return;
            if (_seated > 0f)
            {
                // a hand out to the seat in front
                if (!HandsFull) Turn(Bone.ForeL, -22f * much * _seated, right);
                Turn(Bone.ForeR, -22f * much * _seated, right);
                if (_seated >= 1f) return;
            }
            float standing = 1f - _seated;
            bool holdsRight = HandsFull || _gripLocal.x >= -0.05f;
            float freeL = HandsFull ? 0f : 1f - (holdsRight ? 0f : _reach), freeR = 1f - (holdsRight ? _reach : 0f);
            Turn(Bone.ArmL, -34f * much * freeL * standing, ahead); Turn(Bone.ArmL, -22f * much * freeL * standing, right);
            Turn(Bone.ArmR, 34f * much * freeR * standing, ahead); Turn(Bone.ArmR, -22f * much * freeR * standing, right);
        }

        // weight onto one foot and then the other, and knees that give when the bus pulls; the feet stay where the clip put them
        void Standing()
        {
            float w = _standWeight; if (w <= 0f || !Legs) return;
            Vector3 right = transform.right, up = transform.up, ahead = transform.forward;
            float give = Mathf.Clamp01((_felt.magnitude - 1.2f) / 3.5f) * _manner.Brace;
            float over = _weight.Value * (1f - Mathf.Clamp01((_felt.magnitude - 0.8f) / 1.5f));      // braced: both feet
            float aside = over * _manner.ShiftMetres * w, down = (Mathf.Abs(over) * 0.012f + 0.06f * give) * w;
            Vector3 footL = _footL.position, footR = _footR.position;
            Quaternion soleL = _footL.rotation, soleR = _footR.rotation;
            _hipsClip = _hips.localPosition;
            _hips.position += right * aside - up * down;
            _hipsShown = _hips.localPosition; _hipsMoved = true;
            FigureRig.Solve(_thighL, _shinL, _footL, footL, ahead, right, 0.05f); _footL.rotation = soleL;
            FigureRig.Solve(_thighR, _shinR, _footR, footR, ahead, right, 0.05f); _footR.rotation = soleR;
            LegsDone();
            Turn(Bone.Spine, 3f * over * w, ahead);
            Turn(Bone.Head, -2f * over * w, ahead);
            // breathing, each at their own rate
            Turn(Bone.Spine, 0.9f * w * Mathf.Sin(_lifeTime * 1.7f * _manner.Tempo + _manner.WalkPhase * 6.28f), right);
        }

        // the head last, over whatever the body is doing
        void LiveHead()
        {
            if (!_alive || !Posed) return;
            if (FacingForwardPose(Pose))
            {
                Turn(Bone.Spine, _yaw * 0.18f, transform.up);
                Turn(Bone.Head, _yaw * 0.82f, transform.up);
                Turn(Bone.Head, _pitch, transform.right);
            }
            Flourishes();
        }

        void Flourishes()
        {
            if (_flourishIn > 0f || _flourishAt >= _flourishFor || _flourish == Flourish.None) return;
            float w = Mathf.Clamp01(Mathf.Min(_flourishAt, _flourishFor - _flourishAt) / 0.3f), t = _flourishAt * _manner.Tempo;
            Vector3 right = transform.right, up = transform.up, ahead = transform.forward;
            switch (_flourish)
            {
                case Flourish.Hail:
                    Turn(Bone.ArmR, -95f * w, right); Turn(Bone.ArmR, 15f * w, ahead); Turn(Bone.ForeR, -(20f + 14f * Mathf.Sin(t * 9f)) * w, right);
                    break;
                case Flourish.Wave:
                    Turn(Bone.ArmL, -70f * w, ahead); Turn(Bone.ArmL, -20f * w, right); Turn(Bone.ForeL, -(55f + 22f * Mathf.Sin(t * 10f)) * w, ahead);
                    break;
                case Flourish.RubHead:
                    Turn(Bone.ArmL, -75f * w, right); Turn(Bone.ForeL, -(115f + 10f * Mathf.Sin(t * 8f)) * w, right);
                    Turn(Bone.Head, 14f * w, right); Turn(Bone.Head, 9f * w * Mathf.Sin(t * 2.6f), ahead);
                    break;
                case Flourish.BrushDown:
                    Turn(Bone.Spine, 14f * w, right); Turn(Bone.Head, 12f * w, right);
                    Turn(Bone.ArmL, -14f * w, right); Turn(Bone.ForeL, -(40f + 26f * Mathf.Sin(t * 12f)) * w, right);
                    break;
                case Flourish.ShakeHead: Turn(Bone.Head, 19f * w * Mathf.Sin(t * 7.5f), up); break;
                case Flourish.Nod: Turn(Bone.Head, 17f * w * Mathf.Abs(Mathf.Sin(t * 4.5f)), right); break;
            }
        }
    }
}
