using System;
using System.Collections.Generic;

namespace TerribleTransit.Achievements
{
    /// <summary>
    /// The saved set of unlocked achievement ids, one string field in the company save. Format: "1|id,id,..." in catalogue order.
    /// A damaged or unknown-id string is refused as a whole and the result is then an empty set (same rule as LevelProgress).
    /// </summary>
    public sealed class AchievementProgress
    {
        readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.Ordinal);
        public int Count => _unlocked.Count;
        public bool IsUnlocked(string id) => id != null && _unlocked.Contains(id);
        /// <summary>True only the first time.</summary>
        public bool Add(string id) => AchievementCatalog.TryGet(id, out _) && _unlocked.Add(id);

        public string Write()
        {
            var ids = new List<string>();
            foreach (var d in AchievementCatalog.All) if (_unlocked.Contains(d.Id)) ids.Add(d.Id);
            return "1|" + string.Join(",", ids);
        }

        public static bool TryParse(string text, out AchievementProgress progress)
        {
            progress = new AchievementProgress();
            var p = text?.Split('|');
            if (p == null || p.Length != 2 || p[0] != "1") return false;
            var result = new AchievementProgress();
            if (p[1].Length > 0)
                foreach (var id in p[1].Split(','))
                    if (!AchievementCatalog.TryGet(id, out _) || !result._unlocked.Add(id)) return false;   // unknown or duplicate id
            progress = result;
            return true;
        }
    }
}
