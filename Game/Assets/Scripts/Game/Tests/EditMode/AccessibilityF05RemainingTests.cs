using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// F05 remaining accessibility (colour-blind mode, reduced motion, hold-or-toggle) and F04 tutorial translations. Pure logic and static checks of the
    /// source and the tables; runs on a plain .NET runner (Tests/Access.DotNet). The colour palette itself is tested in TerribleTransit.UI.Tests.ColorVisionPaletteTests.
    /// </summary>
    public class AccessibilityF05RemainingTests
    {
        static readonly string[] Languages = { "en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        static readonly string[] Drafts = { "de", "es", "fr", "pt-BR", "ru", "zh-Hans" };
        static string Assets => Application.dataPath;
        static string Src(string rel) => File.ReadAllText(Path.Combine(Assets, rel));

        static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>();
        static Dictionary<string, string> Table(string lang)
        {
            if (Tables.TryGetValue(lang, out var t)) return t;
            t = new Dictionary<string, string>();
            foreach (var raw in File.ReadAllLines(Path.Combine(Assets, "UI/Localization/Tables/" + lang + ".txt")))
            {
                var line = raw.TrimEnd('\r'); if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('='); if (eq <= 0) continue;
                t[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return Tables[lang] = t;
        }
        static string Shape(string text) => string.Join("|", Regex.Matches(text, @"\{\d+\}|\[\[[^\]]*\]\]").Cast<Match>().Select(m => m.Value).OrderBy(x => x, System.StringComparer.Ordinal));

        // ------------------------------------------------------------ hold or toggle
        [Test] public void HoldToggle_Off_Follows_The_Key_Exactly()
        {
            var h = new HoldToggle(); int f = 0;
            Assert.IsFalse(h.Update(false, ++f, false));
            Assert.IsTrue(h.Update(true, ++f, false));
            Assert.IsTrue(h.Update(true, ++f, false));
            Assert.IsFalse(h.Update(false, ++f, false));
        }

        [Test] public void HoldToggle_On_One_Press_Switches_On_The_Next_Press_Switches_Off()
        {
            var h = new HoldToggle(); int f = 0;
            Assert.IsFalse(h.Update(false, ++f, true));
            Assert.IsTrue(h.Update(true, ++f, true), "first press: on");
            Assert.IsTrue(h.Update(true, ++f, true), "holding does not flip it back");
            Assert.IsTrue(h.Update(false, ++f, true), "releasing keeps it on");
            Assert.IsTrue(h.Update(false, ++f, true));
            Assert.IsFalse(h.Update(true, ++f, true), "second press: off");
            Assert.IsFalse(h.Update(false, ++f, true));
        }

        [Test] public void HoldToggle_Reads_Several_Times_In_One_Frame_As_One_Press()
        {
            var h = new HoldToggle();
            Assert.IsTrue(h.Update(true, 10, true)); Assert.IsTrue(h.Update(true, 10, true)); Assert.IsTrue(h.Update(true, 10, true));
            Assert.IsTrue(h.On);
            Assert.IsTrue(h.Update(false, 11, true));
            Assert.IsFalse(h.Update(true, 12, true)); Assert.IsFalse(h.Update(true, 12, true));
        }

        [Test] public void HoldToggle_Reset_Clears_State_And_Switching_The_Mode_Off_Releases()
        {
            var h = new HoldToggle();
            h.Update(true, 1, true); Assert.IsTrue(h.On);
            h.Reset(); Assert.IsFalse(h.On);
            Assert.IsFalse(h.Update(false, 2, true));
            h.Update(true, 3, true); Assert.IsTrue(h.On);
            Assert.IsFalse(h.Update(false, 4, false), "setting turned off: the key state wins again");
        }

        [Test] public void HoldToggle_Static_Setting_Is_Off_By_Default()
        {
            Assert.IsFalse(HoldToggle.Enabled);
            var h = new HoldToggle();
            Assert.IsTrue(h.Update(true, 1)); Assert.IsFalse(h.Update(false, 2));      // default overload follows the setting (off): plain hold
        }

        // ------------------------------------------------------------ settings: defaults, persistence, wiring (static checks of the source)
        [Test] public void New_Settings_Default_Off_And_Persist_Through_PlayerPrefs()
        {
            var src = Src("Scripts/Game/GameSettings.cs");
            Assert.IsTrue(Regex.IsMatch(src, @"public int ColorVision\s*;"), "colour-blind mode defaults to 0 = Off");
            foreach (var f in new[] { "ReducedMotion", "HoldAsToggle" }) Assert.IsTrue(Regex.IsMatch(src, @"public bool " + f + @"\s*;"), f + " must default to false");
            foreach (var k in new[] { "colorVision", "reducedMotion", "holdToggle" })
            {
                StringAssert.Contains("GetInt(Prefix + \"" + k + "\", 0)", src, k + " load default");
                StringAssert.Contains("SetInt(Prefix + \"" + k + "\"", src, k + " save");
            }
            StringAssert.Contains("ColorVisionPalette.Mode", src);
            StringAssert.Contains("HoldToggle.Enabled", src);
        }

        [Test] public void Settings_Rows_Are_On_The_Accessibility_Page_With_Labels_In_All_Tables()
        {
            var menu = Src("Scripts/Game/MenuController.cs");
            foreach (var key in new[] { "menu.settings.color_vision", "menu.settings.reduced_motion", "menu.settings.hold_toggle" }) StringAssert.Contains("\"" + key + "\"", menu);
            foreach (var key in new[] { "menu.settings.color_vision", "menu.settings.reduced_motion", "menu.settings.hold_toggle",
                "menu.settings.cv_off", "menu.settings.cv_deuteranopia", "menu.settings.cv_protanopia", "menu.settings.cv_tritanopia" })
            {
                string en = Table("en")[key];
                foreach (var lang in Languages)
                {
                    Assert.IsTrue(Table(lang).TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v), lang + " is missing " + key);
                    Assert.AreEqual(Shape(en), Shape(v), lang + " " + key);
                    Assert.LessOrEqual(v.Length, 40, lang + " " + key + " is long for a menu row");
                }
                Assert.AreNotEqual(Table("en")[key], Table("cs")[key], "cs " + key + " is a real Czech string");
            }
        }

        [Test] public void Reduced_Motion_Stops_Tilt_And_Shake_And_Camera_Lag_But_Not_Physics()
        {
            var game = Src("Scripts/Game/DemoGame.cs");
            StringAssert.Contains("s.ReducedMotion ? 0f", game);
            StringAssert.Contains("Suspension.Scale = MotionScale(Settings);", game);
            StringAssert.Contains("Settings.SteadyCamera || Settings.ReducedMotion ? want", game);
            // BusSuspension.Scale 0 gives a flat tilt and no idle shudder; the suspension only drives the visual BusVisual rotation (Lurch/physics are not read back from it)
            var sus = Src("Scripts/Game/BusSuspension.cs");
            StringAssert.Contains("* Scale;", sus); StringAssert.Contains("IdleAmount => Mathf.Clamp01(1f - Speed / 3f) * Scale", sus);
            Assert.IsFalse(Regex.IsMatch(game, @"(Bus\.Controller|Lurch\s*=)[^;\n]*Suspension\.(Pitch|Roll|Tilt)"), "physics must not read the suspension angles");
        }

        [Test] public void Colour_Mode_Is_Applied_In_One_Central_Place_Tok()
        {
            StringAssert.Contains("ColorVisionPalette.Apply(argb)", Src("Scripts/UI/Runtime/HudUi.cs"));
            StringAssert.Contains("ColorVisionPalette.Apply(c)", Src("Scripts/Game/UiStyle.cs"));
            StringAssert.Contains("ColorVisionPalette.Good", Src("Scripts/Game/UiStyle.cs"));
            StringAssert.Contains("UrgentMark", Src("Scripts/UI/Runtime/NeedsBoardView.cs"));
        }

        // ------------------------------------------------------------ F04 tutorial translations (unreviewed machine drafts)
        static IEnumerable<string> TutorialKeys() => Table("en").Keys.Where(k => k.StartsWith("tutorial.") || k.StartsWith("menu.tutorial.") || k == "menu.title.tutorial" || k == "menu.head.tutorial");

        [Test] public void Tutorial_Strings_Are_Translated_With_The_Same_Placeholders_And_Sane_Length()
        {
            var keys = TutorialKeys().ToList();
            Assert.GreaterOrEqual(keys.Count, 37);
            foreach (var lang in Drafts.Concat(new[] { "cs" }))
                foreach (var k in keys)
                {
                    string en = Table("en")[k], v = Table(lang)[k];
                    Assert.AreEqual(Shape(en), Shape(v), lang + " " + k + ": [[tokens]] and {n} must be identical to en");
                    if (k != "menu.title.tutorial" && k != "menu.head.tutorial") Assert.AreNotEqual(en, v, lang + " " + k + " is still the English placeholder");
                    Assert.LessOrEqual(v.Length, System.Math.Max(en.Length * 2, 40), lang + " " + k + " is far longer than en");
                    Assert.IsFalse(v.Contains("  "), lang + " " + k + ": double space");
                }
        }

        [Test] public void Tutorial_Skip_Hint_Keeps_The_F1_Key_And_Role_Words_Match_The_Station_Names()
        {
            foreach (var lang in Languages) StringAssert.Contains("F1", Table(lang)["tutorial.skip.hint"], lang);
            // the prompt that names a role uses the same word as the game.station.* name of that role in that language (de, es, fr, pt-BR, zh-Hans: stem check on the first 4 letters)
            var pairs = new[] { ("tutorial.step.nav_seat", "game.station.navigator"), ("tutorial.step.cond_seat", "game.station.conductor"), ("tutorial.step.mech_seat", "game.station.mechanic"), ("tutorial.step.sup_seat", "game.station.supervisor") };
            foreach (var lang in new[] { "de", "es", "fr", "pt-BR" })
                foreach (var (step, station) in pairs)
                {
                    string role = Table(lang)[station]; role = role.Substring(role.IndexOf(':') + 1).Trim().ToLowerInvariant();
                    string stem = role.Substring(0, System.Math.Min(5, role.Length));
                    StringAssert.Contains(stem, Table(lang)[step].ToLowerInvariant(), lang + " " + step + " should name the role like " + station);
                }
        }

        [Test] public void Machine_Translation_Header_Is_Still_There()
        {
            foreach (var lang in Drafts)
            {
                string first = File.ReadLines(Path.Combine(Assets, "UI/Localization/Tables/" + lang + ".txt")).First();
                StringAssert.Contains("machine translation, not reviewed by a native speaker", first, lang);
            }
        }
    }
}
