using System;

namespace TerribleTransit.CityGen
{
    /// <summary>The independent random streams. Adding a draw to one never shifts another.</summary>
    public enum CityStream { District = 1, Road = 2, Parcel = 3, Variation = 4, Landmark = 5, Vegetation = 6, Detail = 7 }

    /// <summary>
    /// SplitMix64. Every user derives its own generator from (city seed, stream, owner id), so a result depends only on
    /// those three things and never on the order in which other objects were generated. No global state.
    /// </summary>
    public struct CityRandom
    {
        ulong _state;

        public CityRandom(int citySeed, CityStream stream, ulong owner = 0)
        {
            _state = Mix(Mix(unchecked((ulong)(long)citySeed) * 0x9E3779B97F4A7C15UL ^ ((ulong)stream << 56)) ^ owner);
        }

        static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public ulong Next() { unchecked { _state += 0x9E3779B97F4A7C15UL; return Mix(_state); } }
        public double Value() => (Next() >> 11) * (1.0 / (1UL << 53));
        public double Range(double min, double max) => min + (max - min) * Value();
        /// <summary>Integer in [min, max], both inclusive.</summary>
        public int Int(int min, int max) => min + (int)(Next() % (ulong)(max - min + 1));
        public bool Chance(double p) => Value() < p;
        public T Pick<T>(T[] items) => items[(int)(Next() % (ulong)items.Length)];

        /// <summary>A stable id for something at a place: the same spot gives the same id whatever else exists.</summary>
        public static ulong Id(P2 at, int salt = 0)
        {
            long x = (long)Math.Round(at.X * 2.0), z = (long)Math.Round(at.Z * 2.0);
            return Mix(unchecked((ulong)x * 0x8CB92BA72F3D8DD7UL ^ (ulong)z * 0xC2B2AE3D27D4EB4FUL ^ (ulong)salt));
        }

        public static ulong Id(string text)
        {
            ulong h = 14695981039346656037UL;
            foreach (var c in text) { unchecked { h = (h ^ c) * 1099511628211UL; } }
            return h;
        }
    }
}
