using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Audio.Tests
{
    public class AudioActionMapTests
    {
        static string Candidates => Path.Combine(Application.dataPath, "Audio", "Candidates");
        static string Catalogue => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Documentation", "AUDIO_ACTION_CATALOGUE.json"));

        [Test] public void Snake_Matches_The_Catalogue_Rule()
        {
            Assert.AreEqual("too_many_missed_stops", AudioActionIds.Snake("TooManyMissedStops"));
            Assert.AreEqual("brake_hiss", AudioActionIds.Snake("BrakeHiss"));
            Assert.AreEqual("golden_hour", AudioActionIds.Snake("GoldenHour"));
            Assert.AreEqual("sfx.game.ui_click", AudioActionIds.GameSound("UiClick"));
            Assert.AreEqual("loop.game.menu_bed", AudioActionIds.GameLoop("MenuBed"));
            Assert.AreEqual("sfx.road.low_bridge.warn", AudioActionIds.RoadEvent("LowBridge", "warn"));
            Assert.AreEqual("sfx.ui.screen.settings_audio", AudioActionIds.Screen("SettingsAudio"));
            Assert.AreEqual("sfx_evt_fog_bank_tell", AudioActionIds.FileStem(AudioActionIds.EventTell("fog_bank")));
            Assert.AreEqual("bark_ron_and_rhonda_v2", AudioActionIds.BarkFileStem("ron_and_rhonda", 2));
        }

        [Test] public void BarkNameMap_Parses_Names_Case_Insensitively_And_Skips_Bad_Lines()
        {
            var m = BarkNameMap.Parse("# comment\nCarl\tcarl\r\n\nGert\tgertrude\nno tab here\n\tnoname\nRon\t\nKAREN\tkaren\n");
            Assert.AreEqual("carl", m.ArchetypeFor("carl")); Assert.AreEqual("gertrude", m.ArchetypeFor("  GERT ")); Assert.AreEqual("karen", m.ArchetypeFor("Karen"));
            Assert.IsNull(m.ArchetypeFor("Nobody")); Assert.IsNull(m.ArchetypeFor(null)); Assert.IsNull(m.ArchetypeFor("Ron"));
            Assert.AreEqual(3, m.Count); Assert.AreEqual(0, BarkNameMap.Parse(null).Count);
        }

        [Test] public void PickVariant_Is_Stable_InRange_Spread_And_Never_Repeats_Back_To_Back()
        {
            var seen = new bool[BarkNameMap.Variants + 1];
            for (int p = 0; p < 200; p++)
            {
                int prev = 0;
                for (int u = 0; u < 20; u++)
                {
                    int v = BarkNameMap.PickVariant(p, u);
                    Assert.That(v, Is.InRange(1, BarkNameMap.Variants)); Assert.AreEqual(v, BarkNameMap.PickVariant(p, u), "stable");
                    if (u > 0) Assert.AreNotEqual(prev, v, "same variant twice in a row for passenger " + p);
                    prev = v; seen[v] = true;
                }
            }
            Assert.IsTrue(seen[1] && seen[2] && seen[3], "all three variants are used");
        }

        [Test] public void Bank_Resolves_Variants_By_Seed_And_Is_Silent_For_Unknown_Ids()
        {
            var b = new ActionSoundBank(); b.Register("bark.carl", "a", "b", "c"); b.Register("sfx.game.stamp", "s");
            Assert.IsTrue(b.TryResolve("bark.carl", 4, out var c)); Assert.AreEqual("b", c);
            Assert.IsTrue(b.TryResolve("bark.carl", -1, out c)); Assert.That(new[] { "a", "b", "c" }, Does.Contain(c), "a negative seed must not throw");
            Assert.IsTrue(b.TryResolve("sfx.game.stamp", 99, out c)); Assert.AreEqual("s", c);
            Assert.IsFalse(b.TryResolve("sfx.nope", 0, out c)); Assert.IsNull(c); Assert.IsFalse(b.TryResolve(null, 0, out _));
            Assert.Throws<System.ArgumentException>(() => b.Register("x"));
        }

        [Test] public void Catalogue_Barks_Match_The_Name_Map_And_Every_Variant_File_Exists()
        {
            Assume.That(File.Exists(Catalogue), "catalogue file not found (the test runs from a Unity project inside the repo)");
            var map = BarkNameMap.Parse(File.ReadAllText(Path.Combine(Candidates, "bark_name_to_archetype.txt")));
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (Match m in Regex.Matches(File.ReadAllText(Catalogue), "\"id\": \"(bark\\.[a-z_]+)\"")) ids.Add(m.Groups[1].Value);
            Assert.AreEqual(16, ids.Count, "16 archetype bark sets in the catalogue");
            var fromMap = new System.Collections.Generic.HashSet<string>(); foreach (var a in map.Archetypes()) fromMap.Add(AudioActionIds.Bark(a));
            CollectionAssert.AreEquivalent(ids, fromMap, "name map and catalogue name the same 16 archetypes");
            foreach (var id in ids)
                for (int v = 1; v <= BarkNameMap.Variants; v++)
                    Assert.IsTrue(File.Exists(Path.Combine(Candidates, "bark", AudioActionIds.BarkFileStem(id.Substring(5), v) + ".wav")), id + " variant " + v);
        }

        [Test] public void Catalogue_Ids_Each_Have_A_File_On_Disk()
        {
            Assume.That(File.Exists(Catalogue), "catalogue file not found");
            int checkedIds = 0;
            foreach (Match m in Regex.Matches(File.ReadAllText(Catalogue), "\"id\": \"([a-z0-9_.]+)\", *\\s*\"group\": \"([a-z_]+)\""))
            {
                var id = m.Groups[1].Value; var group = m.Groups[2].Value;
                if (id.StartsWith("bark.")) continue;
                Assert.IsTrue(File.Exists(Path.Combine(Candidates, group, AudioActionIds.FileStem(id) + ".wav")), "no sound file for " + id);
                checkedIds++;
            }
            Assert.AreEqual(217, checkedIds, "217 non-bark ids (A07 added the Tutorial and Cosmetics screen sounds; J11 removed 7 that no game action can make, and the bus-destroyed sting came back once the bus could be destroyed; the manual gearbox brought back shift up and down; the day card and new game question have screen sounds; the bus upgrades page added one; the company, fleet and facilities pages added three) (a changed count means the catalogue changed: rerun make_candidates.py)");
        }
    }
}
