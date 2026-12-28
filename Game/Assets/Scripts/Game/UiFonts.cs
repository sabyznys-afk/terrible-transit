using System;
using TerribleTransit.UI.Runtime;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The game's view of the packaged interface fonts (<see cref="UiFontSet"/>). F06: Chinese and every other language draw with
    /// fonts that ship with the game, so no font installed on the player's PC is needed.
    /// </summary>
    public static class UiFonts
    {
        public static Font Builtin => UiFontSet.Builtin;
        /// <summary>The reading face of the chosen language.</summary>
        public static Font Current => UiFontSet.Get(UiFace.Regular);

        /// <summary>The packaged font files a language is drawn with, reading face first.</summary>
        public static string[] Wanted(string language) => UiFontSet.NamesFor(language);

        /// <summary>The wanted files that are in this build.</summary>
        public static string[] Installed(string language) => Array.FindAll(Wanted(language), name => Resources.Load<Font>("TTFonts/" + name) != null);

        public static Font For(string language) => UiFontSet.For(language, UiFace.Regular);

        public static void Use(string language) => UiFontSet.Use(language);

        /// <summary>Give every text under <paramref name="root"/> the current language's font, keeping its face.</summary>
        public static void Apply(Transform root) => UiFontSet.Apply(root);
    }
}
