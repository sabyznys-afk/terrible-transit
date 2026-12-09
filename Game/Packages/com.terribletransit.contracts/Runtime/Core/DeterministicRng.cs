using System;

namespace TerribleTransit.Contracts
{
    /// <summary>
    /// SplitMix64 PRNG. Platform- and runtime-independent (no System.Random, no UnityEngine.Random) so
    /// shiftSeed => identical event stream on every machine (F-070, determinism test x1000 seeds).
    /// </summary>
    public sealed class DeterministicRng
    {
        private ulong _s;
        public DeterministicRng(ulong seed) { _s = seed; }
        public static DeterministicRng FromShiftSeed(int shiftSeed, string stream)
        {
            // FNV-1a over the stream name so independent systems (events, passengers, loot) never share a sequence.
            ulong h = 14695981039346656037UL;
            foreach (char c in stream ?? "") { h ^= c; h *= 1099511628211UL; }
            return new DeterministicRng(h ^ (ulong)(uint)shiftSeed * 0x9E3779B97F4A7C15UL);
        }
        public DeterministicRng Clone() => new DeterministicRng(_s);
        public ulong NextUInt64()
        {
            unchecked
            {
                _s += 0x9E3779B97F4A7C15UL;
                ulong z = _s;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
        /// <summary>Uniform in [0,1) with 24 bits of precision (identical across platforms).</summary>
        public float NextFloat() => (NextUInt64() >> 40) * (1f / (1 << 24));
        /// <summary>Uniform int in [0, maxExclusive). Uses rejection-free multiply-shift; bias &lt; 2^-32 for small ranges.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)(((NextUInt64() >> 32) * (ulong)maxExclusive) >> 32);
        }
    }

    /// <summary>CRC-32 (IEEE 802.3). Used for save integrity and desync position hashes. Not cryptographic.</summary>
    public static class Crc32
    {
        private static readonly uint[] Table = Build();
        private static uint[] Build()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[i] = c;
            }
            return t;
        }
        public static uint Compute(byte[] data, int offset, int count)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = offset; i < offset + count; i++) c = Table[(c ^ data[i]) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }
    }
}
