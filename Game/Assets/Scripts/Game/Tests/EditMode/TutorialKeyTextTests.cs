using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>F04: every key a tutorial prompt names resolves to a real binding name (KeyText), so no raw [[...]] or "-" reaches the player.</summary>
    public class TutorialKeyTextTests
    {
        static string[] Lines(string lang) => File.ReadAllLines(Path.Combine(Application.dataPath, "UI", "Localization", "Tables", lang + ".txt"));

        [Test] public void Every_Key_Named_In_A_Tutorial_Prompt_Expands_To_A_Key_Name_In_Every_Language()
        {
            var keys = KeyBindings.Defaults(); int seen = 0;
            foreach (var lang in new[] { "en", "cs", "de", "es", "fr", "pt-BR", "ru", "zh-Hans" })
                foreach (var line in Lines(lang))
                {
                    if (!line.StartsWith("tutorial.step.") && !line.StartsWith("tutorial.next")) continue;
                    foreach (Match m in Regex.Matches(line, @"\[\[([a-z0-9_.]+)\]\]"))
                    {
                        string one = KeyText.Expand(m.Value, keys); seen++;
                        Assert.IsFalse(one.Contains("[["), lang + ": " + m.Value + " was not expanded");
                        Assert.AreNotEqual("-", one, lang + ": " + m.Value + " has no key bound by default");
                    }
                }
            Assert.Greater(seen, 40, "the prompts name keys");
        }

        [Test] public void The_Gear_Prompt_Names_The_Default_Shift_Keys()
        {
            string line = System.Array.Find(Lines("en"), l => l.StartsWith("tutorial.step.drive_gears = "));
            Assert.IsNotNull(line);
            string text = KeyText.Expand(line, KeyBindings.Defaults());
            StringAssert.Contains("X", text); StringAssert.Contains("Z", text);
        }
    }
}
