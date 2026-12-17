using System;

namespace TerribleTransit.TestSupport
{
    /// <summary>
    /// J02: the one place a test gets a random source. Always seeded, so a failure reproduces; never time based.
    /// Returns a plain System.Random so the sequence for a given seed is exactly what <c>new Random(seed)</c> gave.
    /// </summary>
    public static class SeededRng
    {
        public static Random Create(int seed) { return new Random(seed); }

        /// <summary>A second, independent stream for the same test seed (stable: same seed and salt, same sequence).</summary>
        public static Random Derive(int seed, int salt) { return new Random(unchecked(seed * 31 + salt)); }
    }
}
