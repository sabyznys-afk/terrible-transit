using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The body of the bus on its springs: pitch (nose dives under braking, squats under acceleration) and roll (leans outward in a
    /// corner) from the accelerations the bus actually has. A damped spring per axis, so a hard brake rocks the bus once and settles.
    /// This is presentation of the real motion, not a second simulation: the bus itself follows its route kinematically (no wheel
    /// colliders), so the same accelerations that push the crew and slide the cases drive this tilt.
    /// Pure maths, no engine objects.
    /// </summary>
    public sealed class BusSuspension
    {
        /// <summary>Degrees of body angle per m/s2 of acceleration (assumed, tuned by eye).</summary>
        public const float PitchPerAccel = 0.45f, RollPerAccel = 0.5f;
        /// <summary>Angle limits of the spring target, degrees (comfort: the camera rides on this).</summary>
        public const float MaxPitch = 2.2f, MaxRoll = 2.8f;
        /// <summary>Spring: natural frequency rad/s and damping ratio (0.6 settles with one small overshoot).</summary>
        public const float Omega = 7f, Damping = 0.6f;

        /// <summary>Body angles, degrees: positive pitch = nose down, positive roll = right side UP (a right turn gives positive roll).</summary>
        public float Pitch, Roll, PitchRate, RollRate;
        /// <summary>1 = full motion; less for players who asked for a steadier picture.</summary>
        public float Scale = 1f;
        /// <summary>How well the springs still damp, 0 to 1 (damage).</summary>
        public float DampingShare = 1f;

        /// <summary>Advance by dt. <paramref name="longAccel"/>: forward acceleration m/s2 (braking is negative). <paramref name="lateralAccel"/>: sideways acceleration, positive toward the right (a right-hand turn).</summary>
        public void Step(float dt, float longAccel, float lateralAccel)
        {
            if (!(dt > 0f)) return;
            if (float.IsNaN(longAccel) || float.IsInfinity(longAccel)) longAccel = 0f;
            if (float.IsNaN(lateralAccel) || float.IsInfinity(lateralAccel)) lateralAccel = 0f;
            float pitchTo = Mathf.Clamp(-longAccel * PitchPerAccel, -MaxPitch, MaxPitch) * Scale;
            // the body leans to the OUTSIDE of the corner: a right turn throws the weight left and lifts the right side. Positive roll is a turn about +z, which lifts +x.
            float rollTo = Mathf.Clamp(lateralAccel * RollPerAccel, -MaxRoll, MaxRoll) * Scale;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.01f)); float h = dt / steps;     // small steps keep the spring stable at any frame rate
            float damping = Damping * Mathf.Clamp(DampingShare, 0.1f, 1f);
            for (int i = 0; i < steps; i++)
            {
                PitchRate += (Omega * Omega * (pitchTo - Pitch) - 2f * damping * Omega * PitchRate) * h; Pitch += PitchRate * h;
                RollRate += (Omega * Omega * (rollTo - Roll) - 2f * damping * Omega * RollRate) * h; Roll += RollRate * h;
            }
        }

        public void Reset() { Pitch = Roll = PitchRate = RollRate = 0f; _clock = 0f; }

        /// <summary>Engine shudder at a standstill: degrees, and its two beat rates in Hz (a four-stroke idle near 11 Hz, assumed). Fades out above walking pace.</summary>
        public const float IdleShakeDegrees = 0.035f, IdleHzA = 11.3f, IdleHzB = 7.9f;
        float _clock;
        /// <summary>Speed in m/s for the idle shudder.</summary>
        public float Speed;
        public float IdleAmount => Mathf.Clamp01(1f - Speed / 3f) * Scale;

        /// <summary>Call every frame with the frame time so the shudder keeps running.</summary>
        public void Tick(float dt) { _clock += dt; }

        /// <summary>The tilt to put on top of the bus's pose.</summary>
        public Quaternion Tilt
        {
            get
            {
                float k = IdleAmount * IdleShakeDegrees;
                float p = k * (Mathf.Sin(_clock * IdleHzA * 2f * Mathf.PI) + 0.5f * Mathf.Sin(_clock * IdleHzB * 2f * Mathf.PI + 1.3f));
                float r = k * 0.6f * Mathf.Sin(_clock * IdleHzB * 2f * Mathf.PI);
                return Quaternion.Euler(Pitch + p, 0f, Roll + r);
            }
        }
    }
}
