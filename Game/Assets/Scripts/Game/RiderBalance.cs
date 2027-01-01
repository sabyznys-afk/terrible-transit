// How a rider keeps their feet: the acceleration of the bus at their own place, and a body that leans against it like an inverted
// pendulum held up by its ankles. Pure maths, no scene objects and no random numbers. DR-0032.
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>The bus as a rigid body moving on the road: acceleration of its origin (bus-local, x right, z forward), yaw rate and
    /// yaw acceleration (+ = turning right).</summary>
    public struct BusMotion
    {
        public float Ax, Az, YawRate, YawAccel;

        /// <summary>A bus going forward at <paramref name="speed"/> (negative in reverse).</summary>
        public static BusMotion FromSpeed(float speed, float speedRate, float yawRate = 0f, float yawAccel = 0f) =>
            new BusMotion { Ax = speed * yawRate, Az = speedRate, YawRate = yawRate, YawAccel = yawAccel };

        /// <summary>The acceleration of the point (x, z) of the bus, as (x = sideways, y = forward). What the rider there feels is the negative.</summary>
        public Vector2 At(float x, float z) =>
            new Vector2(Ax + YawAccel * z - YawRate * YawRate * x, Az - YawAccel * x - YawRate * YawRate * z);
    }

    /// <summary>
    /// Reads <see cref="BusMotion"/> off the drawn pose of the bus, once a frame. Works the same on a host and on a client. The sign is
    /// right in reverse because it comes from the velocity on the ground, not from a speed without direction. Smoothed; a jump of the
    /// pose (restart, back to the road, resync) starts over instead of counting as acceleration.
    /// </summary>
    public sealed class BusMotionTracker
    {
        /// <summary>Smoothing times (s) and the most that is ever reported (assumed).</summary>
        public const float VelocityTau = 0.12f, AccelTau = 0.08f, MaxAccel = 9f, MaxYawRate = 1.5f, MaxYawAccel = 2f;
        /// <summary>A move in one frame beyond this many metres plus this speed (m/s), or a turn beyond this (rad plus rad/s), is a jump.</summary>
        public const float JumpMetres = 0.5f, JumpSpeed = 45f, JumpRadians = 0.35f, JumpTurnRate = 3f;

        Vector3 _pos, _velocity, _accel; float _yaw, _rate, _rateAccel; int _samples;

        public BusMotion Motion { get; private set; }
        /// <summary>Speed along the bus (m/s, negative in reverse).</summary>
        public float ForwardSpeed { get; private set; }

        public void Reset() { _samples = 0; _velocity = _accel = Vector3.zero; _rate = _rateAccel = 0f; Motion = default; ForwardSpeed = 0f; }

        public BusMotion Step(Vector3 position, Quaternion rotation, float dt)
        {
            if (!(dt > 0f)) return Motion;
            var forward = rotation * Vector3.forward;
            float yaw = Mathf.Atan2(forward.x, forward.z);
            position.y = 0f;
            float turned = Mathf.DeltaAngle(_yaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            if (_samples > 0 && ((position - _pos).magnitude > JumpMetres + JumpSpeed * dt || Mathf.Abs(turned) > JumpRadians + JumpTurnRate * dt)) Reset();
            if (_samples == 0) { _pos = position; _yaw = yaw; _samples = 1; return Motion; }
            var velocity = (position - _pos) / dt; float rate = turned / dt;
            _pos = position; _yaw = yaw;
            if (_samples == 1) { _velocity = velocity; _rate = rate; _samples = 2; }     // the first speed is where it starts, not a change
            float keep = 1f - Mathf.Exp(-dt / VelocityTau), keepA = 1f - Mathf.Exp(-dt / AccelTau);
            var next = _velocity + (velocity - _velocity) * keep; float nextRate = _rate + (rate - _rate) * keep;
            _accel += ((next - _velocity) / dt - _accel) * keepA;
            _rateAccel += ((nextRate - _rate) / dt - _rateAccel) * keepA;
            _velocity = next; _rate = nextRate;

            float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw);
            var seen = Vector2.ClampMagnitude(new Vector2(_accel.x * c - _accel.z * s, _accel.x * s + _accel.z * c), MaxAccel);
            ForwardSpeed = _velocity.x * s + _velocity.z * c;
            return Motion = new BusMotion
            {
                Ax = seen.x, Az = seen.y,
                YawRate = Mathf.Clamp(_rate, -MaxYawRate, MaxYawRate), YawAccel = Mathf.Clamp(_rateAccel, -MaxYawAccel, MaxYawAccel)
            };
        }
    }

    /// <summary>What holds a rider up besides their legs.</summary>
    public enum RiderSupport : byte { None, Rail, Pole, Seat }
    public enum RiderPosture : byte { Standing, Walking, Seated }
    public enum BalanceOutcome : byte { Steady, Stumble, Fall }

    /// <summary>One rider's balance. All numbers are assumed, tuned on paper against the handling profiles, not measured.</summary>
    public sealed class RiderBalance
    {
        /// <summary>Acceleration (m/s2) an average rider can stand: free, while walking, holding a rail, holding a pole.
        /// A city bus brakes at 5.0 and its tightest corner is 4.5.</summary>
        public const float FreeLimit = 4.0f, WalkingLimit = 3.6f, RailLimit = 6.2f, PoleLimit = 6.8f;
        /// <summary>Acceleration (m/s2, divided by the rider's brace) from which a rider on their feet catches themselves.</summary>
        public const float StumbleAt = 2.5f;
        /// <summary>The pendulum: natural frequency (rad/s), damping ratio, degrees of lean per m/s2 and the most.</summary>
        public const float Omega = 6f, Damping = 0.65f, StandingDegrees = 1.8f, StandingMax = 11f, HeldShare = 0.55f, SeatedDegrees = 2.2f, SeatedMax = 15f;
        /// <summary>The most speed (m/s) of their own a falling body has gathered against the bus.</summary>
        public const float MaxSlip = 2.2f;
        /// <summary>A push from this much (m/s2) that lasts this long (s) without being violent is one a rider braces against: even the
        /// careless take hold. An emergency stop goes past it too fast for that.</summary>
        public const float BraceFrom = 1.2f, BraceSeconds = 0.6f;
        /// <summary>About three riders in ten do not bother to hold on while nothing happens (the same ones on every machine).</summary>
        public static bool Careless(int id) => ((id * 29 + 7) % 10 + 10) % 10 < 3;

        /// <summary>How long this rider has lain still after a fall (s); kept by the crowd.</summary>
        public float Still;
        float _bracing;
        /// <summary>One frame of the push a rider feels: true while they are bracing against it.</summary>
        public bool Braces(float dt, float felt, float brace)
        {
            _bracing = felt >= BraceFrom && felt < StumbleAt * brace ? _bracing + dt : 0f;
            return _bracing >= BraceSeconds;
        }

        /// <summary>Degrees: x = pitch (positive tips forward), y = roll (positive tips to the left). Seated: of the upper body.</summary>
        public Vector2 Lean { get; private set; }
        /// <summary>Degrees per second.</summary>
        public Vector2 Rate { get; private set; }
        /// <summary>While over the limit: the speed (bus-local x, z) the body has kept while the bus changed its own under it.</summary>
        public Vector2 Slip { get; private set; }
        float _over, _catching;

        /// <summary>The most this rider can stand. Braced people more; somebody in a seat is never thrown out of it.</summary>
        public static float Limit(RiderPosture posture, RiderSupport support, float brace)
        {
            if (posture == RiderPosture.Seated || support == RiderSupport.Seat) return float.PositiveInfinity;
            float limit = posture == RiderPosture.Walking ? WalkingLimit : support == RiderSupport.Pole ? PoleLimit : support == RiderSupport.Rail ? RailLimit : FreeLimit;
            return limit * (0.5f + 0.5f * brace);
        }

        public void Reset() { Lean = Rate = Slip = Vector2.zero; _over = _catching = _bracing = Still = 0f; }

        /// <summary>
        /// One frame. <paramref name="accel"/> is the bus's acceleration at the rider's place (x right, y forward);
        /// <paramref name="delay"/> how long this rider takes to react. Falls and stumbles are reported while they last: the caller rate-limits.
        /// </summary>
        public BalanceOutcome Step(float dt, Vector2 accel, RiderPosture posture, RiderSupport support, float brace, float delay)
        {
            if (!(dt > 0f)) return BalanceOutcome.Steady;
            brace = Mathf.Max(0.1f, brace);
            bool seated = posture == RiderPosture.Seated;
            bool held = support == RiderSupport.Rail || support == RiderSupport.Pole;

            // braking (forward acceleration negative) tips the body forward, a right-hand bend (positive) tips it to the left
            float gain = (seated ? SeatedDegrees : StandingDegrees * (held ? HeldShare : 1f)) / brace, most = seated ? SeatedMax : StandingMax;
            var target = Vector2.ClampMagnitude(new Vector2(-accel.y, accel.x) * gain, most);
            var lean = Lean; var rate = Rate;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(dt, 0.5f) / 0.02f)); float h = Mathf.Min(dt, 0.5f) / steps;
            for (int i = 0; i < steps; i++)
            {
                rate += (Omega * Omega * (target - lean) - 2f * Damping * Omega * rate) * h;
                lean += rate * h;
            }
            Lean = Vector2.ClampMagnitude(lean, most); Rate = rate;

            float felt = accel.magnitude;
            if (seated) { _over = _catching = 0f; Slip = Vector2.zero; return BalanceOutcome.Steady; }
            if (felt > Limit(posture, support, brace))
            {
                _over += dt; Slip = Vector2.ClampMagnitude(Slip - accel * dt, MaxSlip);
                if (_over >= delay) { _over = 0f; return BalanceOutcome.Fall; }
            }
            else { _over = 0f; Slip = Vector2.zero; }
            if (felt / brace >= StumbleAt)
            {
                _catching += dt;
                if (_catching >= delay) return BalanceOutcome.Stumble;
            }
            else _catching = 0f;
            return BalanceOutcome.Steady;
        }
    }
}
