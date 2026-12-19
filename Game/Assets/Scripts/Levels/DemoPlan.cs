using System;
using System.Collections.Generic;

namespace TerribleTransit.Levels
{
    /// <summary>
    /// K08: the public demo. Stage 1 only: the first five levels, each driven as one long shift over both Stage 1 routes, so
    /// that the five of them come to about an hour (by the clean-run estimate; nobody has timed it). Off unless the player
    /// is started with <see cref="Switch"/> or built with TT_DEMO (BuildScript.BuildWindows64Demo).
    /// </summary>
    public static class DemoPlan
    {
        /// <summary>Not a -tt switch: those mark automated runs.</summary>
        public const string Switch = "-demo";
        public const int Shifts = 5;
        /// <summary>The routes of every demo shift, in driving order.</summary>
        public static IReadOnlyList<LegFacts> Legs { get; } = Array.AsReadOnly(new[] { LevelRoutes.Downtown, LevelRoutes.Hill });

        public static bool Requested(string[] args) =>
#if TT_DEMO
            true;
#else
            args != null && Array.IndexOf(args, Switch) >= 0;
#endif
    }
}
