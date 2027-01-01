using System;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// A key is only up or down; the pedal behind it travels. A tap moves it a little, a held key all the way down, and letting go
    /// brings it up almost at once. Only keys go through this: a stick or a trigger already says how far the pedal is. It sits where
    /// the keys are read, so the host, the predicting client and what goes over the network all see the same pedal.
    /// Times are assumed, tuned by feel.
    /// </summary>
    public sealed class PedalRamp
    {
        /// <summary>Seconds of holding the key for the whole travel.</summary>
        public const float ThrottleSec = 1.2f, BrakeSec = 0.7f;
        /// <summary>Seconds for a released pedal to come back up, the travel any press gives at once, and a silence after which the
        /// pedal is taken to have been let go of (nobody was reading it).</summary>
        public const float ReleaseSec = 0.12f, FirstTouch = 0.03f, ForgetSec = 0.5f;

        readonly float _riseSec, _curve;
        float _travel, _at = float.NaN;

        /// <param name="curve">1 = the pedal travels evenly; above 1 it starts soft and ends quickly.</param>
        public PedalRamp(float riseSec, float curve = 1f) { _riseSec = Math.Max(0.01f, riseSec); _curve = Math.Max(0.1f, curve); }

        public static PedalRamp Throttle() => new PedalRamp(ThrottleSec);
        public static PedalRamp Brake() => new PedalRamp(BrakeSec, 2f);

        /// <summary>How far down the pedal is, 0 to 1.</summary>
        public float Level { get; private set; }

        /// <summary>Read the key at this time (seconds). Reading twice at one time changes nothing.</summary>
        public float Update(bool held, float time)
        {
            float dt = time - _at;
            if (!(dt >= 0f) || dt > ForgetSec) { _travel = 0f; dt = 0f; }
            _at = time;
            _travel = held ? Math.Min(1f, _travel + dt / _riseSec) : Math.Max(0f, _travel - dt / ReleaseSec);
            return Level = !held && _travel <= 0f ? 0f : FirstTouch + (1f - FirstTouch) * (float)Math.Pow(_travel, _curve);
        }

        public void Reset() { _travel = 0f; _at = float.NaN; Level = 0f; }
    }
}
