using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TerribleTransit.Economy
{
    // Two named fields of the company save of their own (DR-0033). The wallet's and the garage's blobs have strict readers and stay as they are.

    /// <summary>How full each bus's tank is, in percent, by the bus's id.</summary>
    public sealed class FuelTanks
    {
        const int MostBuses = 32;
        readonly SortedDictionary<string, float> _percent = new SortedDictionary<string, float>(StringComparer.Ordinal);

        public float Get(string bus, float fallback) => bus != null && _percent.TryGetValue(bus, out var v) ? v : fallback;

        public void Set(string bus, float percent)
        {
            if (!ValidId(bus) || float.IsNaN(percent)) return;
            _percent[bus] = Math.Max(0f, Math.Min(100f, percent));
        }

        static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.IndexOfAny(new[] { ':', ';', '|', '\n', '\r' }) < 0;

        public string Write() => "1|" + string.Join(";", _percent.Select(p => p.Key + ":" + p.Value.ToString("0.###", CultureInfo.InvariantCulture)));

        /// <summary>A damaged field is refused as a whole.</summary>
        public static bool TryParse(string text, out FuelTanks tanks)
        {
            tanks = null;
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return false;
            var result = new FuelTanks();
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Split(':');
                if (p.Length != 2 || !ValidId(p[0]) || result._percent.Count >= MostBuses) return false;
                if (!float.TryParse(p[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float v) || v < 0f || v > 100f) return false;
                result._percent[p[0]] = v;
            }
            tanks = result;
            return true;
        }
    }

    public enum LedgerKind : byte { Fare = 1, Level = 2, Fuel = 3, Delivery = 4, Shop = 5, Fine = 6, Maintenance = 7 }

    public struct LedgerEntry
    {
        public LedgerKind Kind;
        /// <summary>Money in (positive) or out (negative), whole units.</summary>
        public int Amount;
        /// <summary>Lines with the same key that follow each other are one line (one visit to the pump).</summary>
        public string Key;
    }

    /// <summary>The last <see cref="Most"/> lines of what the company earned and spent, oldest first.</summary>
    public sealed class CompanyLedger
    {
        public const int Most = 30, MostKey = 24, MostAmount = 100000000;
        readonly List<LedgerEntry> _entries = new List<LedgerEntry>();
        public IReadOnlyList<LedgerEntry> Entries => _entries;

        public void Add(LedgerKind kind, int amount, string key = "")
        {
            if (amount == 0 || Math.Abs((long)amount) > MostAmount) return;
            key = key == null || key.Length > MostKey || key.IndexOfAny(new[] { ':', ';', '|', '\n', '\r' }) >= 0 ? "" : key;
            int last = _entries.Count - 1;
            if (key.Length > 0 && last >= 0 && _entries[last].Kind == kind && _entries[last].Key == key)
            {
                var e = _entries[last]; e.Amount = (int)Math.Max(-MostAmount, Math.Min(MostAmount, (long)e.Amount + amount)); _entries[last] = e;
                return;
            }
            _entries.Add(new LedgerEntry { Kind = kind, Amount = amount, Key = key });
            while (_entries.Count > Most) _entries.RemoveAt(0);
        }

        public string Write() => "1|" + string.Join(";", _entries.Select(e =>
            ((int)e.Kind).ToString(CultureInfo.InvariantCulture) + ":" + e.Amount.ToString(CultureInfo.InvariantCulture) + ":" + e.Key));

        public static bool TryParse(string text, out CompanyLedger ledger)
        {
            ledger = null;
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return false;
            var result = new CompanyLedger();
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Split(':');
                if (p.Length != 3 || p[2].Length > MostKey || result._entries.Count >= Most) return false;
                if (!int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int kind) || kind < (int)LedgerKind.Fare || kind > (int)LedgerKind.Maintenance) return false;
                if (!int.TryParse(p[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int amount) || amount < -MostAmount || amount > MostAmount) return false;
                result._entries.Add(new LedgerEntry { Kind = (LedgerKind)kind, Amount = amount, Key = p[2] });
            }
            ledger = result;
            return true;
        }
    }
}
