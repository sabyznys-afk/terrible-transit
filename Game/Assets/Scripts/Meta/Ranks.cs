using System;

namespace TerribleTransit.Meta
{
    /// <summary>
    /// Company ranks 1 to 10 (F-093), earned with Reputation. Both the thresholds and the Reputation a shift gives are
    /// PROVISIONAL: the design does not define them. Nothing may be priced in Reputation, or a purchase would lower the rank.
    /// </summary>
    public static class Ranks
    {
        public const int Lowest = 1, Highest = 10;
        /// <summary>PROVISIONAL.</summary>
        public const int ReputationPerStar = 10;

        // PROVISIONAL: Reputation needed for rank 1, 2, ... 10.
        private static readonly double[] Needed = { 0, 40, 100, 200, 320, 460, 620, 800, 1000, 1250 };

        public static double ReputationNeeded(int rank) => Needed[Clamp(rank) - 1];

        public static int For(double reputation)
        {
            int rank = Lowest;
            while (rank < Highest && reputation >= Needed[rank]) rank++;
            return rank;
        }

        /// <summary>Reputation for one finished shift of 1 to 5 stars; 0 for anything else.</summary>
        public static int ReputationForShift(int stars) => stars >= 1 && stars <= 5 ? stars * ReputationPerStar : 0;

        /// <summary>Localisation key of a rank's name.</summary>
        public static string NameKey(int rank) => "economy.rank." + Clamp(rank);

        private static int Clamp(int rank) => Math.Max(Lowest, Math.Min(Highest, rank));
    }
}
