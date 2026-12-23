using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.UI;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// F05 static accessibility proofs (no Unity scene needed): every GameSound is captioned or deliberately silent, every caption
    /// and settings key exists in all 8 tables with the same placeholders, every bindable action has a Controls label, every action
    /// can be rebound and conflicts are detected, and the interface scale never drops below 100 percent. Reads the source and the
    /// tables from disk (Application.dataPath), so it also runs on a plain .NET runner.
    /// </summary>
    public class AccessibilityF05Tests
    {
        static readonly string[] Languages = { "en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        static readonly string[] SilentSounds = { "UiClick", "Footstep" };     // too frequent to caption: documented in SubtitleCaptions.DefaultSoundKeys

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

        static void AssertKeyInAllTables(string key, int maxLength = 0)
        {
            string en = Table("en").TryGetValue(key, out var e) ? e : null;
            Assert.IsFalse(string.IsNullOrWhiteSpace(en), "en is missing " + key);
            foreach (var lang in Languages)
            {
                Assert.IsTrue(Table(lang).TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v), lang + " is missing " + key);
                Assert.AreEqual(Shape(en), Shape(Table(lang)[key]), lang + " " + key + ": placeholders differ from en");
                if (maxLength > 0) Assert.LessOrEqual(Table(lang)[key].Length, maxLength, lang + " " + key + " is too long for the caption strip");
            }
        }

        static List<string> GameSoundNames()
        {
            var m = Regex.Match(Src("Scripts/Game/PlaceholderSounds.cs"), @"enum GameSound\s*\{(?<body>.*?)\}", RegexOptions.Singleline);
            Assert.IsTrue(m.Success, "enum GameSound not found");
            var body = Regex.Replace(m.Groups["body"].Value, @"//[^\n]*", "");
            return body.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }

        [Test] public void A08_Every_GameSound_Is_Captioned_Or_Deliberately_Silent()
        {
            var sounds = GameSoundNames();
            Assert.GreaterOrEqual(sounds.Count, 18, "the enum was parsed");
            foreach (var s in sounds)
                Assert.IsTrue(SubtitleCaptions.DefaultSoundKeys.ContainsKey(s) != SilentSounds.Contains(s), s + " must be captioned xor listed silent");
            foreach (var k in SubtitleCaptions.DefaultSoundKeys.Keys) Assert.Contains(k, sounds, "caption map names a sound that does not exist: " + k);
            foreach (var s in SilentSounds) Assert.Contains(s, sounds);
        }

        [Test] public void A08_Every_Caption_Key_Exists_In_All_Eight_Tables_And_Fits_The_Strip()
        {
            var keys = new HashSet<string>(SubtitleCaptions.DefaultSoundKeys.Values);
            foreach (var f in Directory.GetFiles(Path.Combine(Assets, "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                if (f.Replace('\\', '/').Contains("/Tests/")) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"(caption\\.[a-z0-9_.]+)\"")) keys.Add(m.Groups[1].Value);
            }
            Assert.GreaterOrEqual(keys.Count, 18, "16 sound captions plus the radio and karaoke ones");
            foreach (var k in keys) AssertKeyInAllTables(k, 60);
        }

        [Test] public void A08_Captions_Are_Translated_For_Czech_And_Marked_As_Sound_Descriptions()
        {
            foreach (var k in SubtitleCaptions.DefaultSoundKeys.Values)
            {
                Assert.AreNotEqual(Table("en")[k], Table("cs")[k], "cs caption is still English: " + k);
                Assert.IsTrue(Table("en")[k].StartsWith("[") && Table("en")[k].EndsWith("]"), "captions describe sounds in brackets: " + k);
            }
        }

        [Test] public void A08_Captions_Render_In_Every_Language_For_Every_Mapped_Sound()
        {
            foreach (var lang in Languages)
            {
                var t = Table(lang);
                var c = new SubtitleCaptions(k => t.TryGetValue(k, out var v) ? v : "<<" + k + ">>") { Enabled = true, MaxLines = 99 };
                double now = 0; var expect = new List<string>();
                foreach (var kv in SubtitleCaptions.DefaultSoundKeys) { Assert.IsTrue(c.OnSound(kv.Key, now), lang + " " + kv.Key); expect.Add(t[kv.Value]); }
                var shown = c.Render(now + 0.1);
                StringAssert.DoesNotContain("<<", shown, lang);
                foreach (var e in expect) StringAssert.Contains(e, shown, lang);
            }
        }

        [Test] public void A04_Every_Action_Has_A_Controls_Label_In_All_Eight_Tables()
        {
            foreach (var a in KeyBindings.Actions)
                AssertKeyInAllTables(a.StartsWith("station.go") ? "controls.action.station_go" : "controls.action." + a.Replace('.', '_'));
            foreach (var k in new[] { "controls.reset", "controls.reset_done", "controls.press_key", "controls.conflict", "controls.reserved", "controls.none" }) AssertKeyInAllTables(k);
        }

        [Test] public void A04_A05_Every_Action_Primary_Slot_Is_Rebindable_Or_Refused_Only_For_A_Named_Reason()
        {
            // a key nothing uses: every action must take it, so no action is fixed by accident
            foreach (var a in KeyBindings.Actions)
            {
                var b = KeyBindings.Defaults();
                Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(a, false, KeyCode.F5, out _), a + " cannot be rebound");
                Assert.AreEqual(KeyCode.F5, b.Primary(a));
                // and the pad slot
                var p = KeyBindings.Defaults();
                Assert.AreEqual(KeyBindings.BindResult.Ok, p.TryBind(a, true, KeyCode.JoystickButton15, out _), a + " pad slot cannot be rebound");
            }
        }

        [Test] public void A04_Conflicts_Are_Detected_With_Their_Owner_And_Leave_The_Map_Unchanged()
        {
            var b = KeyBindings.Defaults();
            int checkedPairs = 0;
            foreach (var x in KeyBindings.Actions)
                foreach (var y in KeyBindings.Actions)
                {
                    if (x == y || !KeyBindings.Overlap(x, y)) continue;
                    var key = b.Primary(y); if (key == KeyCode.None || KeyBindings.IsReserved(key) || b.Primary(x) == key) continue;
                    var before = b.Serialize();
                    var r = b.TryBind(x, false, key, out var who);
                    Assert.AreNotEqual(KeyBindings.BindResult.Ok, r, x + " took " + key + " from " + y);
                    Assert.IsNotNull(who, x + " vs " + y);
                    Assert.AreEqual(before, b.Serialize(), "a refused bind changes nothing");
                    checkedPairs++;
                }
            Assert.Greater(checkedPairs, 200, "many overlapping pairs were tried");
        }

        [Test] public void A05_A_Hand_Edited_Save_With_A_Conflict_Falls_Back_To_Defaults()
        {
            var b = KeyBindings.Parse("station.pa=G,None");        // G is the bag grab key
            Assert.IsEmpty(b.Conflicts());
            Assert.AreEqual("", b.Serialize(), "the bad map was dropped");
        }

        [Test] public void A05_No_Default_Action_Is_Unbound_And_Defaults_Have_No_Conflict()
        {
            var b = KeyBindings.Defaults();
            Assert.IsEmpty(b.Conflicts());
            foreach (var a in KeyBindings.Actions) Assert.AreNotEqual("", b.Label(a), a + " has no key at all");
            Assert.AreEqual(KeyBindings.Actions.Length, KeyBindings.Actions.Distinct().Count(), "an action is listed twice");
        }

        [Test] public void A07_Every_Key_Token_In_Every_Table_Is_Known_And_Expands()
        {
            var tokens = new HashSet<string>(KeyBindings.Actions) { "walk", "drive", "stations", "menu.move" };
            int found = 0;
            foreach (var lang in Languages)
                foreach (var kv in Table(lang))
                    foreach (Match m in Regex.Matches(kv.Value, @"\[\[([^\]]*)\]\]"))
                    {
                        found++; Assert.IsTrue(tokens.Contains(m.Groups[1].Value), lang + " " + kv.Key + ": unknown key token " + m.Value);
                        StringAssert.DoesNotContain("[[", KeyText.Expand(m.Value, KeyBindings.Defaults()));
                    }
            Assert.Greater(found, 100);
        }

        [Test] public void A10_Interface_Scale_Never_Goes_Below_Full_Size_And_Is_Offered_In_All_Languages()
        {
            var m = Regex.Match(Src("Scripts/Game/GameSettings.cs"), @"UiScales\s*=\s*\{([^}]*)\}");
            Assert.IsTrue(m.Success);
            var scales = m.Groups[1].Value.Split(',').Select(s => float.Parse(s.Trim().TrimEnd('f'), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.GreaterOrEqual(scales.Length, 3, "at least normal and two larger sizes");
            Assert.AreEqual(1f, scales[0], 1e-6f, "the first entry is the default, 100 percent");
            for (int i = 0; i < scales.Length; i++) { Assert.GreaterOrEqual(scales[i], 1f, "scale below the floor"); if (i > 0) Assert.Greater(scales[i], scales[i - 1]); }
            Assert.LessOrEqual(scales.Last(), 1.5f, "beyond this the layout checks (UiRestyle) were never run");
            AssertKeyInAllTables("menu.settings.text_size");
        }

        [Test] public void A11_A18_Comfort_And_Stick_Settings_Are_Labelled_In_All_Languages_And_Off_By_Default()
        {
            foreach (var k in new[] { "menu.settings.steady_camera", "menu.settings.camera_mode", "menu.settings.camera_first", "menu.settings.camera_third",
                "menu.settings.captions", "menu.settings.swap_sticks", "menu.settings.invert_look", "menu.settings.accessibility" }) AssertKeyInAllTables(k);
            var src = Src("Scripts/Game/GameSettings.cs");
            foreach (var f in new[] { "SteadyCamera", "SwapSticks", "InvertLook", "Captions" })
                Assert.IsTrue(Regex.IsMatch(src, @"public bool " + f + @"\s*;"), f + " must default to false (an unset bool field)");
        }
    }
}
