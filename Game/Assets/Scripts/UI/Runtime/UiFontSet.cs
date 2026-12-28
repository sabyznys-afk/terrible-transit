using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>The five faces of the interface. Regular/Bold/Black are the reading face (Rubik); Sign/SignHeavy are the condensed
    /// signage face (Sofia Sans Extra Condensed) for destination boards, line numbers and large readouts only.</summary>
    public enum UiFace { Regular, Bold, Black, Sign, SignHeavy }

    /// <summary>Remembers which face a text was built with, so that a language change can swap the font and keep the face.</summary>
    public sealed class UiFaceTag : MonoBehaviour { public UiFace Face; }

    /// <summary>
    /// The packaged fonts (Assets/UI/Fonts/Resources/TTFonts, SIL Open Font License 1.1). Chinese is drawn by Noto Sans SC in every face;
    /// every other language by Rubik and Sofia Sans. No font installed on the player's PC is needed.
    /// </summary>
    public static class UiFontSet
    {
        static readonly string[] Latin = { "TTRubik-Regular", "TTRubik-Bold", "TTRubik-Black", "TTSign-SemiBold", "TTSign-Black" };
        static readonly string[] Chinese = { "TTNotoSC-Regular", "TTNotoSC-Bold", "TTNotoSC-Bold", "TTNotoSC-Bold", "TTNotoSC-Bold" };
        static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();
        static Font _builtin;

        public static string Language { get; private set; } = "en";
        public static void Use(string language) => Language = string.IsNullOrEmpty(language) ? "en" : language;

        /// <summary>Resource names of the fonts a language is drawn with, in <see cref="UiFace"/> order.</summary>
        public static string[] NamesFor(string language) => language == "zh-Hans" ? Chinese : Latin;

        public static Font Builtin => _builtin != null ? _builtin : (_builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>A packaged font by resource name; the built-in font when the file is missing.</summary>
        public static Font Load(string name)
        {
            if (Cache.TryGetValue(name, out var font) && font != null) return font;
            font = Resources.Load<Font>("TTFonts/" + name);
            if (font == null) Debug.LogError("UI font missing: TTFonts/" + name);
            return Cache[name] = font != null ? font : Builtin;
        }

        public static Font Get(UiFace face) => Load(NamesFor(Language)[(int)face]);
        public static Font For(string language, UiFace face) => Load(NamesFor(language)[(int)face]);

        /// <summary>Set the face of a text and remember it.</summary>
        public static void Set(Text text, UiFace face)
        {
            var tag = text.GetComponent<UiFaceTag>();
            if (tag == null) tag = text.gameObject.AddComponent<UiFaceTag>();
            tag.Face = face;
            var font = Get(face);
            if (text.font != font) text.font = font;
        }

        /// <summary>Give every text under <paramref name="root"/> the font of the current language, keeping its face.</summary>
        public static void Apply(Transform root)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                var tag = t.GetComponent<UiFaceTag>();
                var font = Get(tag != null ? tag.Face : UiFace.Regular);
                if (t.font != font) t.font = font;
            }
            var regular = Get(UiFace.Regular);
            foreach (var t in root.GetComponentsInChildren<TextMesh>(true))
                if (t.font != regular) { t.font = regular; t.GetComponent<MeshRenderer>().sharedMaterial = regular.material; }
        }
    }
}
