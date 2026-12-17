using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TerribleTransit.Contracts;

namespace TerribleTransit.Localization
{
    /// <summary>One language table. File format: one `key = value` per line, '#' comments, `\n` and `\\` escapes in values.</summary>
    public sealed class StringTable
    {
        public string Language { get; }
        readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, string> Entries => _map;
        public StringTable(string language) { Language = language ?? throw new ArgumentNullException(nameof(language)); }

        public static Result<StringTable> Parse(string language, string text)
        {
            if (string.IsNullOrEmpty(language)) return Result<StringTable>.Fail(ErrorCode.InvalidArgument, "language");
            if (text == null) return Result<StringTable>.Fail(ErrorCode.InvalidArgument, "text is null");
            var t = new StringTable(language); int n = 0;
            foreach (var raw in text.Split('\n'))
            {
                n++; var line = raw.TrimEnd('\r'); string trimmed = line.TrimStart();
                if (trimmed.Length == 0 || trimmed[0] == '#') continue;
                int eq = line.IndexOf('='); if (eq <= 0) return Result<StringTable>.Fail(ErrorCode.Malformed, "line " + n + ": expected key = value");
                string key = line.Substring(0, eq).Trim(), val = Unescape(line.Substring(eq + 1).Trim());
                if (t._map.ContainsKey(key)) return Result<StringTable>.Fail(ErrorCode.Duplicate, "line " + n + ": duplicate key " + key);
                t._map[key] = val;
            }
            return Result<StringTable>.Ok(t);
        }

        static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\\\", "\\");
        public bool TryGet(string key, out string value) => _map.TryGetValue(key ?? "", out value);
    }

    /// <summary>ILocalization over loaded tables with fallback language. Unknown key returns "[key]" so gaps are visible, never throws.</summary>
    public sealed class LocalizationService : ILocalization
    {
        readonly Dictionary<string, StringTable> _tables = new Dictionary<string, StringTable>(StringComparer.OrdinalIgnoreCase);
        string _language;
        public string FallbackLanguage { get; }
        public LocalizationService(string fallbackLanguage = "en") { FallbackLanguage = fallbackLanguage; _language = fallbackLanguage; }

        public void Add(StringTable table) { if (table == null) throw new ArgumentNullException(nameof(table)); _tables[table.Language] = table; }
        public string Language { get => _language; set => _language = string.IsNullOrEmpty(value) ? FallbackLanguage : value; }
        /// <summary>Applied to every text found, at the moment it is read (the game fills in the names of the bound keys).</summary>
        public Func<string, string> Expand { get; set; }
        string Out(string value) => Expand == null ? value : Expand(value);

        public string T(string key)
        {
            if (key == null) return "[null]";
            if (_tables.TryGetValue(_language, out var t) && t.TryGet(key, out var v)) return Out(v);
            if (_tables.TryGetValue(FallbackLanguage, out var f) && f.TryGet(key, out var fv)) return Out(fv);
            return "[" + key + "]";
        }
    }

    /// <summary>Key and consistency lint for string tables (run in tests and by Tools/Validation).</summary>
    public static class StringTableLint
    {
        static readonly Regex KeyRx = new Regex(@"^[a-z0-9_]+(\.[a-z0-9_]+)+$", RegexOptions.Compiled);
        static readonly Regex PlaceholderRx = new Regex(@"\{(\d+)\}|\[\[([a-z0-9_.]+)\]\]", RegexOptions.Compiled);

        /// <summary>Checks key shape and empty values in every table, and that every key of the reference table exists in the others with identical placeholders.</summary>
        public static List<string> Check(StringTable reference, IEnumerable<StringTable> others)
        {
            var issues = new List<string>();
            foreach (var kv in reference.Entries) { Shape(reference, kv.Key, kv.Value, issues); }
            foreach (var o in others)
            {
                foreach (var kv in o.Entries) Shape(o, kv.Key, kv.Value, issues);
                foreach (var kv in reference.Entries)
                {
                    if (!o.TryGet(kv.Key, out var ov)) { issues.Add(o.Language + ": missing key " + kv.Key); continue; }
                    if (Placeholders(kv.Value) != Placeholders(ov)) issues.Add(o.Language + ": placeholder mismatch in " + kv.Key);
                }
                foreach (var kv in o.Entries) if (!reference.TryGet(kv.Key, out _)) issues.Add(o.Language + ": extra key " + kv.Key + " not in " + reference.Language);
            }
            return issues;
        }

        static void Shape(StringTable t, string key, string value, List<string> issues)
        {
            if (!KeyRx.IsMatch(key)) issues.Add(t.Language + ": bad key '" + key + "' (use area.name, lowercase)");
            if (string.IsNullOrWhiteSpace(value)) issues.Add(t.Language + ": empty value for " + key);
        }

        static string Placeholders(string s) { var l = new List<string>(); foreach (Match m in PlaceholderRx.Matches(s)) l.Add(m.Value); l.Sort(StringComparer.Ordinal); return string.Join(",", l); }
    }
}