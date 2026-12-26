using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace TerribleTransit.Build
{
    /// <summary>
    /// Whether a player build may ship, by Documentation/ASSET_LICENCE_LOG.json: none of the assets it packed may match a
    /// 'held_back' or 'blocked' row. Fails closed: an unreadable log or a report that lists no project asset is a problem too.
    /// The globs mean what they mean in Tools/Validation/check_asset_licence_log.py. It is not a legal review, and it does not
    /// look for unlogged assets (the lint does).
    /// </summary>
    public static class LicenceGate
    {
        const string Root = "Assets/";
        static readonly string[] Statuses = { "ok_not_legally_reviewed", "held_back", "blocked" };

        /// <summary>Why the build must fail; empty when it may ship.</summary>
        /// <param name="logJson">The text of the licence log.</param>
        /// <param name="packedAssetPaths">The source asset path of everything the build report says was packed.</param>
        public static IReadOnlyList<string> Check(string logJson, IEnumerable<string> packedAssetPaths)
        {
            var barred = new List<(string Id, string Status, Regex Glob)>();
            try
            {
                var rows = (JArray)JObject.Parse(logJson)["rows"];
                if (rows.Count == 0) throw new FormatException("it has no rows");
                foreach (var row in rows)
                {
                    string id = (string)row["id"], status = (string)row["status"];
                    if (Array.IndexOf(Statuses, status) < 0) throw new FormatException("row " + id + " has the unknown status '" + status + "'");
                    var globs = (JArray)row["path_globs"];
                    if (globs == null || globs.Count == 0) throw new FormatException("row " + id + " has no path_globs");
                    if (status != Statuses[0]) barred.AddRange(globs.Select(g => (id, status, Glob((string)g))));
                }
            }
            catch (Exception e) { return new[] { "the licence log cannot be read: " + e.Message }; }

            var paths = packedAssetPaths.Where(p => p != null && p.StartsWith(Root, StringComparison.Ordinal)).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            if (paths.Count == 0) return new[] { "the build report lists no project asset, so what was packed cannot be checked" };
            var found = new List<string>();
            foreach (var path in paths)
            {
                var row = barred.FirstOrDefault(r => r.Glob.IsMatch(path.Substring(Root.Length)));
                if (row.Glob != null) found.Add(row.Status + " asset in the build (row " + row.Id + "): " + path);
            }
            return found;
        }

        // "**/" any folders or none, "**" anything, "*" and "?" within one name; letter case does not count
        static Regex Glob(string glob)
        {
            string pattern = Regex.Escape(glob).Replace(@"\*\*/", "(?:.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*").Replace(@"\?", "[^/]");
            return new Regex("^" + pattern + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
