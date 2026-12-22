using System;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Pure layout of the gear lever's gate (no engine types): where the lever stands, as tilt angles in degrees, for each gear. Neutral is upright.
    /// Odd gears sit on one side and even gears on the other (the two gears of a pair share a row), rows run from the front to the back of the gate.
    /// Used by <see cref="GearLeverView"/>; greybox look, final art pending owner approval.
    /// </summary>
    public static class GearGate
    {
        /// <summary>Sideways tilt of a gear's column and the whole fore/aft span of the rows (degrees). All angles stay within +-<see cref="MaxDeg"/>.</summary>
        public const float SideDeg = 9f, RowSpanDeg = 24f, MaxDeg = 14f;
        /// <summary>How fast the knob moves between gears (degrees per second).</summary>
        public const float SpeedDegPerSec = 60f;

        /// <summary>(fore/aft tilt about X, sideways tilt about Z) for the gear; gear 0 or less is neutral, gear above <paramref name="gearCount"/> is clamped to the top gear.</summary>
        public static (float xDeg, float zDeg) Angles(int gear, int gearCount)
        {
            if (gearCount < 1 || gear < 1) return (0f, 0f);
            if (gear > gearCount) gear = gearCount;
            int rows = (gearCount + 1) / 2, row = (gear - 1) / 2;
            float x = rows <= 1 ? 0f : (row / (float)(rows - 1) - 0.5f) * RowSpanDeg;
            float z = gear % 2 == 1 ? -SideDeg : SideDeg;
            return (x, z);
        }

        /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxStep"/> (never overshoots; NaN-safe).</summary>
        public static float Approach(float current, float target, float maxStep)
        {
            if (float.IsNaN(current) || float.IsNaN(target)) return 0f;
            if (!(maxStep > 0f)) return current;
            return current < target ? Math.Min(target, current + maxStep) : Math.Max(target, current - maxStep);
        }
    }
}
