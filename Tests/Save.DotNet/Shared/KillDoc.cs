using System;
using System.Globalization;
using System.Text;
using TerribleTransit.Save;

namespace TerribleTransit.Save.KillTest
{
    /// <summary>
    /// The document the child process writes. Generation g is self-describing: the parent can recompute the exact
    /// expected bytes of generation g, so a half-written or mixed-up file cannot pass as valid.
    /// About 60 fields, roughly 4 KB, so a write is long enough for a kill to land inside it.
    /// </summary>
    public static class KillDoc
    {
        public const int FillerFields = 60;

        public static SaveDocument Make(long gen)
        {
            var d = new SaveDocument(SaveFormat.CurrentVersion);
            d.Set("gen", gen.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < FillerFields; i++) d.Set("filler" + i.ToString("D2", CultureInfo.InvariantCulture), Filler(gen, i));
            return d;
        }

        static string Filler(long gen, int i)
        {
            var sb = new StringBuilder();
            ulong x = (ulong)gen * 0x9E3779B97F4A7C15UL + (ulong)i * 0xBF58476D1CE4E5B9UL + 1UL;
            for (int k = 0; k < 8; k++) { x ^= x >> 29; x *= 0x94D049BB133111EBUL; x ^= x >> 32; sb.Append(x.ToString("x16", CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }

        public static bool TryGetGen(SaveDocument d, out long gen)
        {
            gen = -1;
            return d != null && long.TryParse(d.Get("gen"), NumberStyles.None, CultureInfo.InvariantCulture, out gen);
        }

        /// <summary>True when the document is exactly generation g, every field.</summary>
        public static bool IsExactly(SaveDocument d, long gen) => Equal(SaveFormat.Serialize(d), SaveFormat.Serialize(Make(gen)));

        static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
