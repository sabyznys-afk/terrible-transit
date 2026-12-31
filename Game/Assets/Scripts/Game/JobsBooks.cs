using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Game
{
    /// <summary>How clean each of the company's buses is, 1 clean .. 0 filthy; a bus never written down is clean.</summary>
    public sealed class JobsBooks
    {
        readonly Dictionary<string, float> _clean = new Dictionary<string, float>(StringComparer.Ordinal);
        public bool Any => _clean.Count > 0;

        public float Cleanliness(string bus) => bus != null && _clean.TryGetValue(bus, out var v) ? v : 1f;

        public void Change(string bus, float by)
        {
            if (string.IsNullOrEmpty(bus) || float.IsNaN(by) || by == 0f) return;
            _clean[bus] = Math.Max(0f, Math.Min(1f, Cleanliness(bus) + by));
        }

        public string Write()
        {
            var sb = new StringBuilder("1|");
            foreach (var kv in _clean) sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("0.###", CultureInfo.InvariantCulture)).Append(';');
            return sb.ToString();
        }

        /// <summary>A missing or unreadable field gives fresh books.</summary>
        public static JobsBooks Parse(string text)
        {
            var books = new JobsBooks();
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return books;
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = item.LastIndexOf('=');
                if (eq > 0 && float.TryParse(item.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0f && v <= 1f)
                    books._clean[item.Substring(0, eq)] = v;
            }
            return books;
        }
    }
}
