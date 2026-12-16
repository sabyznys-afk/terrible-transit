using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// F06 font fallback. Latin languages keep the built-in font; Chinese and Russian get a dynamic font made from the fonts
    /// installed on this PC (first names are preferred). No font asset is shipped. When none of the listed fonts is installed
    /// the built-in font stays, and Unity's own operating system fallback is what draws the missing glyphs.
    /// </summary>
    public static class UiFonts
    {
        static readonly string[] Chinese = { "Microsoft YaHei", "SimHei", "SimSun", "Noto Sans CJK SC", "Noto Sans SC", "PingFang SC", "WenQuanYi Micro Hei" };
        static readonly string[] Cyrillic = { "Segoe UI", "Arial", "Noto Sans", "DejaVu Sans", "Liberation Sans" };
        static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>(StringComparer.Ordinal);
        static Font _builtin, _current;

        public static Font Builtin => _builtin != null ? _builtin : (_builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        /// <summary>The font of the chosen language; every text builder of the game reads it.</summary>
        public static Font Current => _current != null ? _current : Builtin;

        /// <summary>The fonts wanted for a language, best first; null when the built-in font is enough.</summary>
        public static string[] Wanted(string language) => language == "zh-Hans" ? Chinese : language == "ru" ? Cyrillic : null;

        /// <summary>The wanted fonts that are installed here; empty when none is (or none is wanted).</summary>
        public static string[] Installed(string language)
        {
            var wanted = Wanted(language);
            if (wanted == null) return new string[0];
            var have = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            return Array.FindAll(wanted, have.Contains);
        }

        public static Font For(string language)
        {
            if (Wanted(language) == null) return Builtin;
            if (Cache.TryGetValue(language, out var cached) && cached != null) return cached;
            var names = Installed(language);
            return Cache[language] = names.Length == 0 ? Builtin : Font.CreateDynamicFontFromOSFont(names, 16);
        }

        public static void Use(string language) => _current = For(language);

        /// <summary>Give every text under <paramref name="root"/> the current font (texts made before the language changed).</summary>
        public static void Apply(Transform root)
        {
            if (root == null) return;
            var font = Current;
            foreach (var t in root.GetComponentsInChildren<Text>(true)) if (t.font != font) t.font = font;
            foreach (var t in root.GetComponentsInChildren<TextMesh>(true))
                if (t.font != font) { t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        }
    }
}
