namespace TerribleTransit.Levels.Simulation
{
    /// <summary>
    /// The pass-rate bands the gate holds the average crew to, per level: the aims of DR-0009 with a small tolerance (PROVISIONAL).
    /// Fixed before the first run. Accept text of E01: about 90-70 % for levels 1-5, 5 % or less for levels 16-20.
    /// </summary>
    public static class Bands
    {
        /// <summary>A single crew size may sit this far (percentage points) outside the band; the mean over all sizes may not.</summary>
        public const float CrewSlack = 15f;
        /// <summary>Sampling noise allowed when checking that a higher level is never easier.</summary>
        public const float MonotoneSlack = 5f;
        /// <summary>Every level must be passable: at least this pass rate for the skilled crew, at every crew size.</summary>
        public const float SkilledFloor = 2f;

        /// <summary>A bus other than the city bus: its mean pass rate (average crew) may sit this far (percentage points) from the city bus's, per level.</summary>
        public const float BusSlack = 12f;
        /// <summary>A bus other than the city bus: the pass-weighted mean stars of a group of five levels may be this far below the city bus's.</summary>
        public const float BusStarsSlack = 0.5f;

        public static (float Min, float Max) For(int level)
        {
            if (level <= 5) return (65f, 95f);
            if (level <= 8) return (35f, 65f);
            if (level <= 10) return (15f, 35f);
            if (level <= 15) return (2f, 20f);
            return (0f, 5f);
        }
    }
}
