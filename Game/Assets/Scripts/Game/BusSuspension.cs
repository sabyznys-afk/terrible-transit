using System;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The body of the bus on its springs: pitch (nose dives under braking, squats under acceleration) and roll (leans outward in a
    /// corner) from the accelerations the bus actually has. A damped spring per axis, so a hard brake rocks the bus once and settles.
    /// This is presentation of the real motion, not a second simulation: the bus itself follows its route kinematically (no wheel
    /// colliders), so the same accelerations that push the crew and slide the cases drive this tilt.
    /// Pure maths, no engine objects (the engine's rotation is in BusSuspensionTilt).
    /// </summary>
    public sealed partial class BusSuspension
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

        /// <summary>How well the dampers still work, 0 to 1 (<see cref="TerribleTransit.Sim.BusHandling.Damping"/>). Worn ones let the body
        /// go on rocking after a brake or a corner, and pick up the road while the bus moves.</summary>
        public float Damper = 1f;
        /// <summary>Damping ratio with no damper left, how far a loose body rocks on the road (degrees) and the speed from which it does so
        /// in full (assumed, tuned by eye).</summary>
        public const float LooseDamping = 0.08f, LooseRockDegrees = 0.9f, LooseRockAtMps = 8f, RockHzPitch = 1.1f, RockHzRoll = 0.85f;

        /// <summary>Advance by dt. <paramref name="longAccel"/>: forward acceleration m/s2 (braking is negative). <paramref name="lateralAccel"/>: sideways acceleration, positive toward the right (a right-hand turn).</summary>
        public void Step(float dt, float longAccel, float lateralAccel)
        {
            if (!(dt > 0f)) return;
            if (float.IsNaN(longAccel) || float.IsInfinity(longAccel)) longAccel = 0f;
            if (float.IsNaN(lateralAccel) || float.IsInfinity(lateralAccel)) lateralAccel = 0f;
            float damper = float.IsNaN(Damper) ? 1f : Clamp(Damper, 0f, 1f), ratio = LooseDamping + (Damping - LooseDamping) * damper;
            float rock = (1f - damper) * LooseRockDegrees * Clamp(Math.Abs(Speed) / LooseRockAtMps, 0f, 1f) * Scale;
            float pitchTo = Clamp(-longAccel * PitchPerAccel, -MaxPitch, MaxPitch) * Scale + rock * Wave(RockHzPitch, 0f);
            // the body leans to the OUTSIDE of the corner: a right turn throws the weight left and lifts the right side. Positive roll is a turn about +z, which lifts +x.
            float rollTo = Clamp(lateralAccel * RollPerAccel, -MaxRoll, MaxRoll) * Scale + rock * 0.7f * Wave(RockHzRoll, 1.7f);
            int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.01f)); float h = dt / steps;     // small steps keep the spring stable at any frame rate
            for (int i = 0; i < steps; i++)
            {
                PitchRate += (Omega * Omega * (pitchTo - Pitch) - 2f * ratio * Omega * PitchRate) * h; Pitch += PitchRate * h;
                RollRate += (Omega * Omega * (rollTo - Roll) - 2f * ratio * Omega * RollRate) * h; Roll += RollRate * h;
            }
        }

        public void Reset() { Pitch = Roll = PitchRate = RollRate = 0f; _clock = 0f; }

        /// <summary>Engine shudder at a standstill: degrees, and its two beat rates in Hz (a four-stroke idle near 11 Hz, assumed). Fades out above walking pace.</summary>
        public const float IdleShakeDegrees = 0.035f, IdleHzA = 11.3f, IdleHzB = 7.9f;
        float _clock;
        /// <summary>Speed in m/s for the idle shudder.</summary>
        public float Speed;
        public float IdleAmount => Clamp(1f - Speed / 3f, 0f, 1f) * Scale;

        /// <summary>Call every frame with the frame time so the shudder keeps running.</summary>
        public void Tick(float dt) { _clock += dt; }

        /// <summary>Body angles with the idle shudder on top, degrees.</summary>
        public float ShownPitch => Pitch + IdleAmount * IdleShakeDegrees * (Wave(IdleHzA, 0f) + 0.5f * Wave(IdleHzB, 1.3f));
        public float ShownRoll => Roll + IdleAmount * IdleShakeDegrees * 0.6f * Wave(IdleHzB, 0f);

        float Wave(float hz, float phase) => (float)Math.Sin(_clock * hz * 2f * Math.PI + phase);
        static float Clamp(float v, float lo, float hi) => Math.Min(hi, Math.Max(lo, v));
    }
}
