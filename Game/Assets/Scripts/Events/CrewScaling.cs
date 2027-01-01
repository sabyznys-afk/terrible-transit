using System;

namespace TerribleTransit.Events
{
    /// <summary>DR-0034: what the director is told about a crew of 1 to 8. PROVISIONAL, not tuned by play.</summary>
    public static class CrewScaling
    {
        public const int LeastPlayers = 2, MostPlayers = 8;

        /// <summary>The crew the director plans for: events need two, so one player counts as two.</summary>
        public static int Players(int crew) => Math.Max(LeastPlayers, Math.Min(MostPlayers, crew));

        /// <summary>The help a short crew gets: all of it alone, none from five players up.</summary>
        public static float FriendlyForce(int crew) => Math.Max(0f, Math.Min(1f, 1f - (Math.Max(1, crew) - 1) * 0.25f));
    }
}
