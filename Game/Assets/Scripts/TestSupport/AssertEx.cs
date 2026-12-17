using System;
using NUnit.Framework;

namespace TerribleTransit.TestSupport
{
    /// <summary>J02: shared assertion helpers. They only add checks; none of them relaxes a comparison.</summary>
    public static class AssertEx
    {
        /// <summary>Byte for byte equality with the first differing offset in the message.</summary>
        public static void BytesEqual(byte[] expected, byte[] actual, string context = "")
        {
            Assert.IsNotNull(actual, context + " actual is null");
            Assert.AreEqual(expected.Length, actual.Length, context + " length");
            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual[i]) Assert.Fail(context + " first difference at byte " + i);
        }

        /// <summary>Runs the same seeded scenario twice and requires identical results; returns the result.</summary>
        public static T Deterministic<T>(Func<int, T> play, int seed, string context = "")
        {
            var first = play(seed);
            var second = play(seed);
            Assert.AreEqual(first, second, context + " same seed must give the same result");
            return first;
        }
    }
}
