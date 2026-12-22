using System.IO;
using NUnit.Framework;

namespace TerribleTransit.Localization.Tests
{
    /// <summary>The day-based New Game flow: its keys exist in all eight tables and carry the placeholders the menu formats with.</summary>
    public class DayKeysTests
    {
        static readonly string[] Languages = { "en", "cs", "de", "es", "fr", "pt-BR", "ru", "zh-Hans" };
        static readonly string[] WithDay = { "menu.title.continue", "menu.head.day", "menu.day.start" };
        static readonly string[] Plain = { "menu.title.newgame", "menu.day.levels", "menu.newgame.warn", "menu.newgame.yes", "menu.newgame.locked", "menu.title.levels" };
        static string Dir => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "UI", "Localization", "Tables"));

        static StringTable Load(string lang)
        {
            var r = StringTable.Parse(lang, File.ReadAllText(Path.Combine(Dir, lang + ".txt"))); Assert.IsTrue(r.IsOk, lang + ": " + r.Detail); return r.Value;
        }

        [Test] public void Every_Language_Has_Every_Day_Key([ValueSource(nameof(Languages))] string lang)
        {
            var t = Load(lang);
            foreach (var k in WithDay) { Assert.IsTrue(t.TryGet(k, out var v) && v.Trim().Length > 0, lang + " " + k); }
            foreach (var k in Plain) { Assert.IsTrue(t.TryGet(k, out var v) && v.Trim().Length > 0, lang + " " + k); }
        }

        [Test] public void The_Day_Number_Is_A_Placeholder_Where_The_Menu_Formats_It([ValueSource(nameof(Languages))] string lang)
        {
            var t = Load(lang);
            foreach (var k in WithDay) { t.TryGet(k, out var v); StringAssert.Contains("{0}", v, lang + " " + k); StringAssert.DoesNotContain("{1}", v, lang + " " + k); }
        }

        [Test] public void The_Other_Keys_Have_No_Placeholder([ValueSource(nameof(Languages))] string lang)
        {
            var t = Load(lang);
            foreach (var k in Plain) { t.TryGet(k, out var v); StringAssert.DoesNotContain("{", v, lang + " " + k); }
        }

        [Test] public void The_Czech_Day_Texts_Are_Czech_Not_English()
        {
            var cs = Load("cs"); var en = Load("en");
            foreach (var k in new[] { "menu.title.continue", "menu.title.newgame", "menu.head.day", "menu.day.start", "menu.day.levels", "menu.newgame.warn", "menu.newgame.yes", "menu.newgame.locked" })
            { cs.TryGet(k, out var c); en.TryGet(k, out var e); Assert.AreNotEqual(e, c, k); }
        }
    }
}
