using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// How the smoke run (<see cref="SmokeRun"/>) chooses a building off the route and steers to it with the keys a player has:
    /// left, right or neither. Pure C#, so the same choices can be tried against a generated city without Unity.
    /// </summary>
    public static class SmokeDriver
    {
        /// <summary>Buildings ahead and to one side, off the road, nearest first. Headings are atan2(x, z), radians.</summary>
        public static List<(float X, float Z)> Targets(RoamWorld world, float x, float z, float headingRad, int max)
        {
            return world.Solids
                .Where(s => s.HalfWidth >= 2.5f && s.HalfLength >= 2.5f)
                .Select(s => (s.X, s.Z, D: (float)Math.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)), A: Math.Abs(Bearing(x, z, headingRad, s.X, s.Z))))
                .Where(t => t.D >= 18f && t.D <= 120f && t.A >= 0.3f && t.A <= 1.5f && !world.NearRoad(t.X, t.Z, 16f))
                .OrderBy(t => t.D).Take(max).Select(t => (t.X, t.Z)).ToList();
        }

        /// <summary>Angle from the heading to the point, right positive, in -pi..pi.</summary>
        public static float Bearing(float x, float z, float headingRad, float tx, float tz)
        {
            double a = Math.Atan2(tx - x, tz - z) - headingRad;
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return (float)a;
        }

        /// <summary>-1 steer left, +1 steer right, 0 straight on.</summary>
        public static int Steer(float x, float z, float headingRad, float tx, float tz)
        {
            float a = Bearing(x, z, headingRad, tx, tz);
            return a > 0.08f ? 1 : a < -0.08f ? -1 : 0;
        }
    }
}
