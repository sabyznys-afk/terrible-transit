using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// F-003 lurch: a body of mass m in the bus frame feels F = -m * k * a_local (k default 1.6). Pure math, clamped, runtime-tunable.
    /// Apply the returned force (bus-local axes) to loose objects/passengers each physics step.
    /// </summary>
    public sealed class LurchForce
    {
        public const float DefaultK = 1.6f, MinK = 0f, MaxK = 4f, MaxAccelClamp = 25f;      // clamp guards against teleport spikes (m/s^2)
        float _k = DefaultK;
        public float K { get => _k; set => _k = float.IsNaN(value) ? DefaultK : Math.Min(MaxK, Math.Max(MinK, value)); }

        public Float3 ForceOn(float massKg, Float3 localAcceleration)
        {
            if (!(massKg > 0f)) return Float3.Zero;
            var a = Clamp(localAcceleration);
            return a * (-massKg * _k);
        }

        /// <summary>Weight shift: the same inertial push expressed as an acceleration to add to a body (m cancels).</summary>
        public Float3 AccelerationOn(Float3 localAcceleration) => Clamp(localAcceleration) * (-_k);

        static Float3 Clamp(Float3 a)
        {
            if (float.IsNaN(a.X + a.Y + a.Z) || float.IsInfinity(a.X + a.Y + a.Z)) return Float3.Zero;
            float m2 = a.SqrMagnitude, max2 = MaxAccelClamp * MaxAccelClamp;
            return m2 > max2 ? a * (MaxAccelClamp / (float)Math.Sqrt(m2)) : a;
        }
    }
}