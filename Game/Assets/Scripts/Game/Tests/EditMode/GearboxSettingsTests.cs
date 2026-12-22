using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The manual gearbox option: off by default (the bus shifts itself) and kept in the player prefs.</summary>
    public class GearboxSettingsTests
    {
        const string Key = "tt.manualGearbox";

        [Test] public void Manual_Gearbox_Is_Off_By_Default() { Assert.IsFalse(new GameSettings().ManualGearbox); }

        [Test] public void Manual_Gearbox_Loads_Off_Without_A_Saved_Value_And_On_When_Saved()
        {
            bool had = PlayerPrefs.HasKey(Key); int old = PlayerPrefs.GetInt(Key, 0); var keys = KeyBindings.Active;
            try
            {
                PlayerPrefs.DeleteKey(Key); Assert.IsFalse(GameSettings.Load().ManualGearbox, "a fresh install keeps the automatic gearbox");
                PlayerPrefs.SetInt(Key, 1); Assert.IsTrue(GameSettings.Load().ManualGearbox);
                PlayerPrefs.SetInt(Key, 0); Assert.IsFalse(GameSettings.Load().ManualGearbox);
            }
            finally { if (had) PlayerPrefs.SetInt(Key, old); else PlayerPrefs.DeleteKey(Key); KeyBindings.Active = keys; new GameSettings().ApplyControls(); }
        }

        [Test] public void The_Gearbox_Strings_Exist_In_Every_Language_With_The_Same_Placeholders()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "UI/Localization/Tables");
            foreach (var lang in GameSettings.Languages)
            {
                var lines = System.IO.File.ReadAllLines(System.IO.Path.Combine(dir, lang + ".txt"), System.Text.Encoding.UTF8); var got = new System.Collections.Generic.Dictionary<string, string>();
                foreach (var l in lines) { int i = l.IndexOf(" = ", System.StringComparison.Ordinal); if (i > 0 && !l.StartsWith("#")) got[l.Substring(0, i)] = l.Substring(i + 3); }
                foreach (var k in new[] { "menu.settings.manual_gearbox", "hud.gear", "hud.gear.neutral", "hud.gear.stalled" }) Assert.IsTrue(got.ContainsKey(k) && got[k].Length > 0, lang + " lacks " + k);
                Assert.IsTrue(got["hud.gear"].Contains("{0}"), lang + ": hud.gear shows the gear number"); Assert.IsFalse(got["hud.gear.neutral"].Contains("{0}") || got["hud.gear.stalled"].Contains("{0}") || got["menu.settings.manual_gearbox"].Contains("{0}"), lang);
            }
        }
    }
}
