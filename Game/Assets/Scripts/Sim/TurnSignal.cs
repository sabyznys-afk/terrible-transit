using System;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// The indicators, worked from the front wheels: they start when the wheels are turned well over, as for a junction or for
    /// pulling in or out, and stop a moment after the wheels are straight again. The gentle steering of a road bend does not set
    /// them off. No key: a bus driver's indicators are one thing less to do. Angles and times are assumed, tuned by feel.
    /// </summary>
    public sealed class TurnSignal
    {
        /// <summary>Front-wheel angles (degrees) that start and stop a signal, and how long the wheels stay straight before it stops.</summary>
        public const float OnDeg = 11f, OffDeg = 4f, HoldSec = 0.9f;
        /// <summary>Flashes a second.</summary>
        public const float BlinkHz = 1.5f;

        float _straight, _clock;

        /// <summary>-1 left, 0 none, 1 right.</summary>
        public int Side { get; private set; }
        /// <summary>The lamp is in the lit half of its flash.</summary>
        public bool Lit => Side != 0 && (_clock * BlinkHz) % 1f < 0.5f;

        public void Step(float dt, float wheelDeg)
        {
            if (!(dt > 0f) || float.IsNaN(wheelDeg)) return;
            int asked = wheelDeg >= OnDeg ? 1 : wheelDeg <= -OnDeg ? -1 : 0;
            if (asked != 0 && asked != Side) { Side = asked; _clock = 0f; _straight = 0f; return; }
            if (Side == 0) return;
            _clock += dt;
            _straight = wheelDeg * Side < OffDeg ? _straight + dt : 0f;
            if (_straight >= HoldSec) { Side = 0; _straight = 0f; }
        }

        public void Reset() { Side = 0; _straight = _clock = 0f; }
    }

    /// <summary>
    /// The windscreen wipers: they sweep while it rains, faster in heavy rain, and finish their stroke to park when it stops.
    /// </summary>
    public sealed class WiperMotion
    {
        /// <summary>Rain (0 to 1) from which they start; seconds for one sweep out and back in light and in heavy rain; how far the
        /// arms turn from parked, degrees (assumed).</summary>
        public const float StartRain = 0.05f, LightPeriodSec = 1.7f, HeavyPeriodSec = 1f, SweepDeg = 95f;

        float _phase, _period = LightPeriodSec;

        /// <summary>The arms are away from their parked place or about to leave it.</summary>
        public bool Moving { get; private set; }
        /// <summary>How far the arms have turned from parked, degrees.</summary>
        public float AngleDeg => SweepDeg * 0.5f * (1f - (float)Math.Cos(_phase * 2.0 * Math.PI));

        public void Step(float dt, float rain)
        {
            if (!(dt > 0f)) return;
            bool raining = rain >= StartRain;
            if (raining) { Moving = true; _period = LightPeriodSec + (HeavyPeriodSec - LightPeriodSec) * Math.Min(1f, rain); }
            if (!Moving) return;
            _phase += Math.Min(dt, 0.1f) / _period;
            if (_phase < 1f) return;
            _phase = raining ? _phase - 1f : 0f;
            if (!raining) Moving = false;
        }
    }
}
