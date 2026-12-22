using System;

namespace TerribleTransit.Levels
{
    /// <summary>
    /// The campaign as days: day N is level N. Pure and derived from the saved <see cref="LevelProgress"/>, so the save format is unchanged.
    /// The day follows the levels passed without a gap; a level passed out of order from the level list does not move it.
    /// </summary>
    public static class DayPlan
    {
        /// <summary>The day to play next: the levels passed in a row plus one, kept between 1 and the last level.</summary>
        public static int DayOf(LevelProgress p, int levelCount)
        {
            int passed = p == null ? 0 : p.HighestPassed;
            return Math.Max(1, Math.Min(Math.Max(1, levelCount), passed + 1));
        }

        public static int DayOf(LevelProgress p) => DayOf(p, LevelTable.Count);

        /// <summary>True when there is anything to continue: a level passed (in order or not) or any attempt made.</summary>
        public static bool HasCampaign(LevelProgress p)
        {
            if (p == null) return false;
            if (p.HighestPassed > 0) return true;
            for (int i = 0; i < p.Attempts.Length; i++) if (p.Attempts[i] > 0) return true;
            for (int i = 0; i < p.Best.Length; i++) if (p.Best[i].Passed) return true;
            return false;
        }

        /// <summary>All days done.</summary>
        public static bool Finished(LevelProgress p, int levelCount) => p != null && p.HighestPassed >= levelCount;

        /// <summary>A new campaign: levels, best times and attempts erased, cash too (it is part of the saved campaign text). The AllOpen rule carries over.</summary>
        public static LevelProgress Fresh(LevelProgress old) => new LevelProgress { AllOpen = old != null && old.AllOpen };
    }
}
