using System;
using System.Collections.Generic;
using System.Text;

namespace TerribleTransit.Audio
{
    /// <summary>
    /// H02/H04: engine-free naming and lookup for sound action ids. The ids are the ones in Documentation/AUDIO_ACTION_CATALOGUE.json
    /// (generated from the game code by Tools/Audio/build_catalogue.py); nothing here plays anything. A clip is a file name
    /// such as "sfx_game_stamp"; the game maps it to an AudioClip. Every file is a CANDIDATE awaiting owner approval.
    /// </summary>
    public static class AudioActionIds
    {
        /// <summary>"TooManyMissedStops" -> "too_many_missed_stops". Same rule as snake() in build_catalogue.py (an underscore before every capital except the first).</summary>
        public static string Snake(string pascal)
        {
            if (pascal == null) throw new ArgumentNullException(nameof(pascal));
            var sb = new StringBuilder(pascal.Length + 4);
            for (int i = 0; i < pascal.Length; i++)
            {
                char c = pascal[i];
                if (char.IsUpper(c)) { if (i > 0) sb.Append('_'); sb.Append(char.ToLowerInvariant(c)); }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string GameSound(string enumName) => "sfx.game." + Snake(enumName);
        public static string GameLoop(string enumName) => "loop.game." + Snake(enumName);
        public static string EventTell(string eventId) => "sfx.evt." + eventId + ".tell";
        public static string EventActive(string eventId) => "sfx.evt." + eventId + ".active";
        public static string EventResult(bool resolved) => resolved ? "sfx.evt.resolved" : "sfx.evt.failed";
        public static string RoadEvent(string kindEnumName, string phase) => "sfx.road." + Snake(kindEnumName) + "." + phase;   // phase: warn | hit | avoid
        public static string Screen(string screenEnumName) => "sfx.ui.screen." + Snake(screenEnumName);
        public static string LevelFail(string reasonEnumName) => "sfx.level.fail." + Snake(reasonEnumName);
        public static string Recovery(string stepEnumName) => "sfx.recovery." + Snake(stepEnumName);
        public static string Sky(string skyEnumName) => "loop.sky." + Snake(skyEnumName);
        public static string Bark(string archetypeId) => "bark." + archetypeId;
        public static string UiNav(string actionEnumName) => "sfx.ui.nav." + Snake(actionEnumName);
        public static string BusFail(string systemEnumName) => "sfx.bus.fail." + Snake(systemEnumName);

        /// <summary>The Candidates folder an id's file lives in (the catalogue's group).</summary>
        public static string Folder(string actionId)
        {
            if (actionId.StartsWith("bark.", StringComparison.Ordinal)) return "bark";
            if (actionId.StartsWith("loop.sky.", StringComparison.Ordinal)) return "level";
            var parts = actionId.Split('.');
            return parts.Length < 2 ? "" : parts[1] == "evt" ? "event" : parts[1];
        }

        /// <summary>File name (no extension) a generated sound is saved under: the id with dots turned into underscores.</summary>
        public static string FileStem(string actionId) => actionId.Replace('.', '_');
        /// <summary>Bark variant file stem, variant is 1-based: bark_carl_v1.</summary>
        public static string BarkFileStem(string archetypeId, int variant) => "bark_" + archetypeId + "_v" + variant;
    }

    /// <summary>
    /// Display name to archetype id for passenger barks, from Game/Assets/Audio/Candidates/bark_name_to_archetype.txt
    /// (lines "name TAB archetype", '#' starts a comment). Names match case-insensitively; an unknown name returns null.
    /// </summary>
    public sealed class BarkNameMap
    {
        public const int Variants = 3;
        readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public int Count => _map.Count;

        public static BarkNameMap Parse(string text)
        {
            var m = new BarkNameMap();
            if (string.IsNullOrEmpty(text)) return m;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim('\r', ' ');
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length - 1) continue;      // malformed lines are skipped, never thrown on
                m._map[line.Substring(0, tab).Trim()] = line.Substring(tab + 1).Trim();
            }
            return m;
        }

        public string ArchetypeFor(string name) => name != null && _map.TryGetValue(name.Trim(), out var a) ? a : null;

        public IEnumerable<string> Archetypes()
        {
            var seen = new HashSet<string>();
            foreach (var a in _map.Values) if (seen.Add(a)) yield return a;
        }

        /// <summary>
        /// Which of the 3 variants one passenger says next. Stable for (passenger, utterance), different passengers of one archetype
        /// spread over the variants, and the same utterance index never repeats the previous variant of that passenger.
        /// </summary>
        public static int PickVariant(int passengerId, int utterance)
        {
            if (utterance < 0) utterance = 0;
            int v = (int)(Hash(passengerId, 0) % Variants);
            for (int u = 1; u <= utterance; u++) v = (v + 1 + (int)(Hash(passengerId, u) & 1u)) % Variants;   // always moves by 1 or 2 of 3: never the same twice in a row
            return v + 1;
        }

        static uint Hash(int passengerId, int utterance)
        {
            unchecked
            {
                uint h = (uint)passengerId * 2654435761u + (uint)utterance * 40503u + 12345u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }
        }
    }

    /// <summary>action id to the clips registered for it (several = variants). Pure lookup, no engine.</summary>
    public sealed class ActionSoundBank
    {
        readonly Dictionary<string, string[]> _clips = new Dictionary<string, string[]>(StringComparer.Ordinal);
        public int Count => _clips.Count;

        public void Register(string actionId, params string[] clipStems)
        {
            if (string.IsNullOrEmpty(actionId)) throw new ArgumentException("action id", nameof(actionId));
            if (clipStems == null || clipStems.Length == 0) throw new ArgumentException("at least one clip", nameof(clipStems));
            _clips[actionId] = (string[])clipStems.Clone();
        }

        public bool Has(string actionId) => actionId != null && _clips.ContainsKey(actionId);

        /// <summary>The clip for an id; with variants, the variant chosen by seed. False (never a throw) for an id with no sound, so a missing sound is silent and countable.</summary>
        public bool TryResolve(string actionId, int seed, out string clipStem)
        {
            clipStem = null;
            if (actionId == null || !_clips.TryGetValue(actionId, out var list)) return false;
            clipStem = list[(int)((uint)seed % (uint)list.Length)];
            return true;
        }
    }
}
