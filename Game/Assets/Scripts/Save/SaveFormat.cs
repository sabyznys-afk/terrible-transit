using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Save
{
    /// <summary>
    /// One save file: a format version plus ordered key/value fields. Fields the current game does not know are kept
    /// as they are and written back (forward compatibility, J09). Values are single-line text.
    /// </summary>
    public sealed class SaveDocument
    {
        readonly List<KeyValuePair<string, string>> _fields = new List<KeyValuePair<string, string>>();
        // key -> position in _fields. Without it a file with very many fields took quadratic time to parse (J10 tamper test).
        readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);

        public int Version { get; set; }

        public SaveDocument(int version) { Version = version; }

        public IReadOnlyList<KeyValuePair<string, string>> Fields => _fields;

        public string Get(string key)
        {
            return key != null && _index.TryGetValue(key, out int i) ? _fields[i].Value : null;
        }

        public void Set(string key, string value)
        {
            if (!SaveFormat.IsValidKey(key)) throw new ArgumentException("Invalid save key: " + key, nameof(key));
            if (value == null || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0) throw new ArgumentException("Save values must be single-line text.", nameof(value));
            if (_index.TryGetValue(key, out int at)) { _fields[at] = new KeyValuePair<string, string>(key, value); return; }
            _index[key] = _fields.Count;
            _fields.Add(new KeyValuePair<string, string>(key, value));
        }

        public bool Remove(string key)
        {
            if (key == null || !_index.TryGetValue(key, out int at)) return false;
            _fields.RemoveAt(at);
            _index.Clear();
            for (int i = 0; i < _fields.Count; i++) _index[_fields[i].Key] = i;
            return true;
        }
    }

    /// <summary>
    /// Company save format. Text, UTF-8, LF line ends:
    /// <code>
    /// TTSAVE 1
    /// key=value
    /// ...
    /// crc32=XXXXXXXX
    /// </code>
    /// The CRC-32 (IEEE, as zlib) covers every byte before the crc32 line, with CR characters removed first.
    /// </summary>
    public static class SaveFormat
    {
        public const string Magic = "TTSAVE";
        public const int CurrentVersion = 1;
        const string CrcKey = "crc32";

        /// <summary>Largest file and field count the parser accepts (J10). A real company save is a few kilobytes and a few dozen fields.</summary>
        public const int MaxFileBytes = 8 * 1024 * 1024;
        public const int MaxFields = 20000;

        public enum ParseResult { Ok, Empty, BadHeader, BadChecksum, BadLine, TooLarge }

        public static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 64 || key == CrcKey) return false;
            foreach (char c in key)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.')) return false;
            return true;
        }

        public static byte[] Serialize(SaveDocument doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            var sb = new StringBuilder();
            sb.Append(Magic).Append(' ').Append(doc.Version.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var f in doc.Fields) sb.Append(f.Key).Append('=').Append(f.Value).Append('\n');
            var body = Encoding.UTF8.GetBytes(sb.ToString());
            var crc = Crc32.Compute(body, 0, body.Length);
            var tail = Encoding.UTF8.GetBytes(CrcKey + "=" + crc.ToString("X8", CultureInfo.InvariantCulture) + "\n");
            var all = new byte[body.Length + tail.Length];
            Buffer.BlockCopy(body, 0, all, 0, body.Length);
            Buffer.BlockCopy(tail, 0, all, body.Length, tail.Length);
            return all;
        }

        /// <summary>
        /// The version number of the header line alone, without reading the rest. It lets a build recognise a newer file whose
        /// fields it cannot parse, so that such a file is not taken for a damaged one and overwritten.
        /// </summary>
        public static bool TryPeekVersion(byte[] bytes, out int version)
        {
            version = 0;
            if (bytes == null) return false;
            int end = Array.IndexOf(bytes, (byte)'\n');
            if (end <= Magic.Length + 1) return false;
            var header = Encoding.UTF8.GetString(bytes, 0, end).TrimEnd('\r');
            return header.StartsWith(Magic + " ", StringComparison.Ordinal) &&
                   int.TryParse(header.Substring(Magic.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out version);
        }

        public static ParseResult TryParse(byte[] bytes, out SaveDocument doc)
        {
            doc = null;
            if (bytes == null || bytes.Length == 0) return ParseResult.Empty;
            if (bytes.Length > MaxFileBytes) return ParseResult.TooLarge;
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (ArgumentException) { return ParseResult.BadLine; }
            text = text.Replace("\r", "");
            if (!text.EndsWith("\n", StringComparison.Ordinal)) return ParseResult.BadChecksum; // truncated
            int crcLine = text.LastIndexOf("\n" + CrcKey + "=", StringComparison.Ordinal);
            if (crcLine < 0) return ParseResult.BadChecksum;
            string body = text.Substring(0, crcLine + 1);
            string crcText = text.Substring(crcLine + 1 + CrcKey.Length + 1);
            if (crcText.Length != 9 || crcText[8] != '\n') return ParseResult.BadChecksum;   // exactly one checksum line, nothing after it (J10)
            crcText = crcText.Substring(0, 8);
            if (crcText.Length != 8 || !uint.TryParse(crcText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint stored))
                return ParseResult.BadChecksum;
            var bodyBytes = Encoding.UTF8.GetBytes(body);
            if (Crc32.Compute(bodyBytes, 0, bodyBytes.Length) != stored) return ParseResult.BadChecksum;

            var lines = body.Split('\n');
            var header = lines[0];
            if (!header.StartsWith(Magic + " ", StringComparison.Ordinal)) return ParseResult.BadHeader;
            if (!int.TryParse(header.Substring(Magic.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int version) || version < 0)
                return ParseResult.BadHeader;
            var result = new SaveDocument(version);
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) return ParseResult.BadLine;
                var key = line.Substring(0, eq);
                if (!IsValidKey(key) || result.Get(key) != null || result.Fields.Count >= MaxFields) return ParseResult.BadLine;
                result.Set(key, line.Substring(eq + 1));
            }
            doc = result;
            return ParseResult.Ok;
        }
    }

    /// <summary>
    /// Migration entry point. Step i turns a version-i document into version i+1. Format v1 is the first released
    /// version, so the default chain has no steps yet; tests inject their own chain to exercise the pipeline.
    /// </summary>
    public static class SaveMigrations
    {
        public static readonly IReadOnlyDictionary<int, Action<SaveDocument>> Default = new Dictionary<int, Action<SaveDocument>>();

        public enum Outcome { AlreadyCurrent, Migrated, FutureVersion, NoPath }

        public static Outcome Migrate(SaveDocument doc, int targetVersion = SaveFormat.CurrentVersion, IReadOnlyDictionary<int, Action<SaveDocument>> steps = null)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            steps = steps ?? Default;
            if (doc.Version == targetVersion) return Outcome.AlreadyCurrent;
            if (doc.Version > targetVersion) return Outcome.FutureVersion;
            while (doc.Version < targetVersion)
            {
                if (!steps.TryGetValue(doc.Version, out var step)) return Outcome.NoPath;
                int from = doc.Version;
                step(doc);
                doc.Version = from + 1;
            }
            return Outcome.Migrated;
        }
    }

    /// <summary>CRC-32, IEEE 802.3 polynomial (reflected 0xEDB88320), same values as zlib.crc32.</summary>
    public static class Crc32
    {
        static readonly uint[] Table = Build();

        static uint[] Build()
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
