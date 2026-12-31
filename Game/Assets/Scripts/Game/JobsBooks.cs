using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Game
{
    /// <summary>
    /// How clean each of the company's buses is, 1 clean .. 0 filthy (a bus never written down is clean), and the jobs already
    /// paid since the last finished shift (JobLimits).
    /// </summary>
    public sealed class JobsBooks
    {
        readonly Dictionary<string, float> _clean = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly HashSet<string> _done = new HashSet<string>(StringComparer.Ordinal);
        bool _cleared;
        /// <summary>There is something to write, also the news that the done list is empty again.</summary>
        public bool Any => _clean.Count > 0 || _done.Count > 0 || _cleared;

        public bool Done(string key) => key != null && _done.Contains(key);
        public void MarkDone(string key) { if (!string.IsNullOrEmpty(key) && key.IndexOf(';') < 0) _done.Add(key); }
        /// <summary>A shift was finished: every job is on offer again.</summary>
        public void ClearDone() { if (_done.Count == 0) return; _done.Clear(); _cleared = true; }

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
            foreach (var key in _done) sb.Append('#').Append(key).Append(';');
            return sb.ToString();
        }

        /// <summary>A missing or unreadable field gives fresh books.</summary>
        public static JobsBooks Parse(string text)
        {
            var books = new JobsBooks();
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return books;
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (item[0] == '#') { books.MarkDone(item.Substring(1)); continue; }
                int eq = item.LastIndexOf('=');
                if (eq > 0 && float.TryParse(item.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0f && v <= 1f)
                    books._clean[item.Substring(0, eq)] = v;
            }
            return books;
        }
    }
}
