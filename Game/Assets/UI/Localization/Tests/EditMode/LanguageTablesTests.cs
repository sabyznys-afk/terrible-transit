using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Localization.Tests
{
    /// <summary>F06: every language table has exactly the keys of en.txt with the same placeholder sets; machine translations say so.</summary>
    public class LanguageTablesTests
    {
        static readonly string[] Expected = { "en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        static readonly string[] Machine = { "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        static string Dir => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "UI", "Localization", "Tables"));

        static StringTable Load(string lang)
        {
            var r = StringTable.Parse(lang, File.ReadAllText(Path.Combine(Dir, lang + ".txt"))); Assert.IsTrue(r.IsOk, lang + ": " + r.Detail); return r.Value;
        }

        [Test] public void AllExpectedLanguageFilesExist()
        {
            foreach (var l in Expected) Assert.IsTrue(File.Exists(Path.Combine(Dir, l + ".txt")), l);
        }

        [Test] public void EveryTable_HasExactlyEnKeys_WithMatchingPlaceholders()
        {
            var en = Load("en");
            var others = Directory.GetFiles(Dir, "*.txt").Select(Path.GetFileNameWithoutExtension).Where(l => l != "en").Select(Load).ToList();
            Assert.GreaterOrEqual(others.Count, Expected.Length - 1);
            var issues = StringTableLint.Check(en, others);
            Assert.IsEmpty(issues, string.Join("; ", issues.Take(40)));
            foreach (var t in others) Assert.AreEqual(en.Entries.Count, t.Entries.Count, t.Language);
        }

        [Test] public void MachineTranslations_AreMarked()
        {
            foreach (var l in Machine)
            {
                string first = File.ReadLines(Path.Combine(Dir, l + ".txt")).First();
                StringAssert.StartsWith("#", first, l); StringAssert.Contains("machine translation, not reviewed by a native speaker", first, l);
            }
        }
    }
}
