using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI.Tests
{
    /// <summary>F03: station HUD layout legibility at 1280x800, Needs Board and ping wheel view-models. Layout numbers are PROVISIONAL; the checks are static (no pixels rendered).</summary>
    public class HudTests
    {
        // ---- string tables: the game's English/Czech tables plus the proposed F03 strings file ----
        static string AssetsDir()
        {
#if UNITY_EDITOR
            return UnityEngine.Application.dataPath;
#else
            var d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Game", "Assets"))) d = d.Parent;
            return Path.Combine(d.FullName, "Game", "Assets");
#endif
        }

        static Dictionary<string, string> ReadTable(string path, string block = null)
        {
            var map = new Dictionary<string, string>(); bool on = block == null;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("# ----")) { on = block == null || line.Substring(6).Trim() == block; continue; }
                if (!on || line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf(" = "); if (eq > 0) map[line.Substring(0, eq)] = line.Substring(eq + 3);
            }
            return map;
        }

        static Func<string, string> Lang(string lang)
        {
            var table = ReadTable(Path.Combine(AssetsDir(), "UI", "Localization", "Tables", lang + ".txt"));
            var proposed = ReadTable(Path.Combine(AssetsDir(), "Scripts", "UI", "Hud", "hud_strings.en-cs.txt"), lang);
            foreach (var kv in proposed) table[kv.Key] = kv.Value;
            return k => table.TryGetValue(k, out var v) ? v : null;
        }

        static IEnumerable<string> AllKeys() => HudCatalogue.Panels.SelectMany(p => p.Elements).Select(e => e.TextKey).Distinct();

        // ---- the catalogue ----
        [Test] public void Catalogue_HasAllEightStations_NeedsBoardAndPingWheel()
        {
            foreach (StationId s in Enum.GetValues(typeof(StationId))) Assert.IsNotNull(HudCatalogue.PanelFor(s), s.ToString());
            Assert.IsNotNull(HudCatalogue.NeedsBoard); Assert.IsNotNull(HudCatalogue.PingWheel);
            Assert.AreEqual(8 + 2, HudCatalogue.Panels.Count);
            Assert.AreEqual(HudCatalogue.Panels.Count, HudCatalogue.Panels.Select(p => p.Id).Distinct().Count());
            var ids = HudCatalogue.Panels.SelectMany(p => p.Elements).Select(e => e.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "element ids are unique");
            Assert.IsTrue(HudCatalogue.PanelFor(StationId.Driver).External, "the driver HUD is the older DriverHudView, transcribed");
            Assert.AreEqual(PingWheelModel.Sectors, HudCatalogue.PingWheel.Elements.Count);
        }

        [TestCase("en")] [TestCase("cs")]
        public void StationHuds_AreLegibleAt1280x800(string lang)
        {
            var rep = HudLegibility.CheckAll(HudCatalogue.Panels, HudCatalogue.KeepOut, Lang(lang), lang);
            Assert.IsEmpty(rep.Issues, string.Join("\n", rep.Issues));
            Assert.Greater(rep.ElementsChecked, 50);
            Assert.IsTrue(rep.Unverified.Any(u => u.StartsWith("driver")), "the plate-less driver HUD is reported as unverified, not passed");
            Assert.IsTrue(rep.Unverified.Any(u => u.Contains("ESTIMATED OVERFLOW") == (lang == "cs") && u.Contains("driver.")) || lang == "en", "the Czech driver speed line is estimated to overflow its box and is reported, not hidden");
        }

        [Test] public void EveryKeyHasEnglishAndCzech_WithMatchingPlaceholders()
        {
            var en = Lang("en"); var cs = Lang("cs");
            foreach (var k in AllKeys())
            {
                Assert.IsNotNull(en(k), "en " + k); Assert.IsNotNull(cs(k), "cs " + k);
                CollectionAssert.AreEquivalent(Holes(en(k)), Holes(cs(k)), "placeholders of " + k);
            }
            foreach (PingKind p in Enum.GetValues(typeof(PingKind))) Assert.IsNotNull(en(PingWheelModel.LabelKey(p)), p.ToString());
            foreach (StationId s in Enum.GetValues(typeof(StationId))) Assert.IsNotNull(en(NeedsBoardModel.RoleKey(s)), s.ToString());
        }

        static IEnumerable<string> Holes(string s) { var l = new List<string>(); for (int i = 0; i < s.Length; i++) if (s[i] == '{') { int j = s.IndexOf('}', i); l.Add(s.Substring(i, j - i + 1)); i = j; } return l; }

        // ---- the checker must be able to fail ----
        static HudLegibility.Report Check(HudElementSpec e, HudRect plate, Func<string, string> t = null, bool external = false)
        {
            var r = new HudLegibility.Report();
            HudLegibility.CheckPanel(new HudPanelSpec("t", plate, external, new[] { e }), t ?? (k => "Hello"), "en", UiTokens.Surface, r); return r;
        }
        static readonly HudRect Plate = new HudRect(64, 168, 336, 196);
        static HudElementSpec El(int font, uint colour, HudRect r) => new HudElementSpec("t.x", "k", font, colour, r);

        [Test] public void Checker_Passes_AGoodLine() => Assert.IsEmpty(Check(El(2, UiTokens.Text, new HudRect(80, 184, 304, 28)), Plate).Issues);
        [Test] public void Checker_Fails_TooSmallFont() => Assert.IsTrue(Check(El(0, UiTokens.Text, new HudRect(80, 184, 304, 28)), Plate).Issues.Any(i => i.Contains("font 12")));
        [Test] public void Checker_Fails_LowContrast() => Assert.IsTrue(Check(El(2, 0xFF3A3A55, new HudRect(80, 184, 304, 28)), Plate).Issues.Any(i => i.Contains("contrast")));
        [Test] public void Checker_Fails_LineLeavingThePlate() => Assert.IsTrue(Check(El(2, UiTokens.Text, new HudRect(80, 184, 400, 28)), Plate).Issues.Any(i => i.Contains("leaves the plate")));
        [Test] public void Checker_Fails_TextThatDoesNotFit() => Assert.IsTrue(Check(El(4, UiTokens.Text, new HudRect(80, 184, 304, 36)), Plate, k => "A very long line that cannot fit in one row").Issues.Any(i => i.Contains("line(s)")));
        [Test] public void Checker_Fails_MissingText() => Assert.IsTrue(Check(El(2, UiTokens.Text, new HudRect(80, 184, 304, 28)), Plate, k => null).Issues.Any(i => i.Contains("no text")));
        [Test] public void Checker_Fails_OutsideSafeArea() => Assert.IsTrue(Check(El(2, UiTokens.Text, new HudRect(8, 184, 200, 28)), new HudRect(0, 168, 336, 196)).Issues.Any(i => i.Contains("safe area")));
        [Test] public void Checker_Fails_OverlappingLines()
        {
            var r = new HudLegibility.Report();
            HudLegibility.CheckPanel(new HudPanelSpec("t", Plate, false, new[] { El(2, UiTokens.Text, new HudRect(80, 184, 304, 28)), new HudElementSpec("t.y", "k", 2, UiTokens.Text, new HudRect(80, 200, 304, 28)) }), k => "Hello", "en", UiTokens.Surface, r);
            Assert.IsTrue(r.Issues.Any(i => i.Contains("overlaps")));
        }
        [Test] public void Checker_Allows_ExclusiveLinesToShareABox()
        {
            var r = new HudLegibility.Report();
            HudLegibility.CheckPanel(new HudPanelSpec("t", Plate, false, new[] { new HudElementSpec("a", "k", 2, UiTokens.Text, new HudRect(80, 184, 304, 28), "g"), new HudElementSpec("b", "k", 2, UiTokens.Text, new HudRect(80, 184, 304, 28), "g") }), k => "Hello", "en", UiTokens.Surface, r);
            Assert.IsEmpty(r.Issues);
        }
        [Test] public void Checker_Fails_PlateOnShiftHudArea()
        {
            var bad = new HudPanelSpec("navigator", new HudRect(64, 40, 336, 196), false, new[] { El(2, UiTokens.Text, new HudRect(80, 60, 304, 28)) });
            var rep = HudLegibility.CheckAll(new[] { bad }, HudCatalogue.KeepOut, k => "Hello", "en");
            Assert.IsTrue(rep.Issues.Any(i => i.Contains("overlaps the shift HUD")));
        }
        [Test] public void Checker_ReportsPlateLessText_AsUnverified_NotPassed()
        {
            var r = Check(El(2, UiTokens.Text, new HudRect(80, 184, 304, 28)), new HudRect(0, 0, 0, 0), external: true);
            Assert.IsEmpty(r.Issues); Assert.AreEqual(1, r.Unverified.Count);
        }
        [Test] public void Contrast_KnownValues()
        {
            Assert.AreEqual(21.0, UiContrast.Ratio(0xFFFFFFFF, 0xFF000000), 1e-6);
            Assert.AreEqual(1.0, UiContrast.Ratio(UiTokens.Text, UiTokens.Text), 1e-9);
            Assert.Greater(UiContrast.Ratio(UiTokens.Text, UiTokens.Surface), 10.0);
            Assert.GreaterOrEqual(UiContrast.Ratio(UiTokens.Danger, UiTokens.Surface), 3.0, "warning colour passes the large-text rule on the plate");
        }
        [Test] public void Sample_ReplacesPlaceholders() => Assert.AreEqual("Stop in 100 m", HudLegibility.Sample("Stop in {0} m"));

        // ---- StationHudModel ----
        [Test] public void StationHudModel_ShowsTitleAndHint_ThenLinesOnDemand()
        {
            var m = new StationHudModel(HudCatalogue.PanelFor(StationId.Conductor));
            Assert.IsFalse(m.Line("conductor.title").IsEmpty); Assert.IsFalse(m.Line("conductor.hint").IsEmpty);
            Assert.IsTrue(m.Line("conductor.primary").IsEmpty);
            int v = m.Version; m.Show("conductor.primary", 3);
            Assert.AreEqual("hud.st.conductor.fares", m.Line("conductor.primary").Key); Assert.AreEqual(3, m.Line("conductor.primary").Args[0]); Assert.Greater(m.Version, v);
            m.Hide("conductor.primary"); Assert.IsTrue(m.Line("conductor.primary").IsEmpty);
            Assert.Throws<ArgumentException>(() => m.Show("conductor.nope"));
            Assert.Throws<ArgumentNullException>(() => new StationHudModel(null));
        }

        // ---- ping wheel ----
        [TestCase(0f, 1f, 0)] [TestCase(1f, 1f, 1)] [TestCase(1f, 0f, 2)] [TestCase(1f, -1f, 3)] [TestCase(0f, -1f, 4)] [TestCase(-1f, -1f, 5)] [TestCase(-1f, 0f, 6)] [TestCase(-1f, 1f, 7)]
        public void PingWheel_SectorsRunClockwiseFromTheTop(float x, float y, int sector) => Assert.AreEqual(sector, PingWheelModel.SectorOf(x, y));

        [Test] public void PingWheel_DeadZoneAndBadInput_SelectNothing()
        {
            Assert.AreEqual(-1, PingWheelModel.SectorOf(0f, 0f)); Assert.AreEqual(-1, PingWheelModel.SectorOf(0.2f, 0.2f));
            Assert.AreEqual(-1, PingWheelModel.SectorOf(float.NaN, 1f)); Assert.AreEqual(-1, PingWheelModel.SectorOf(float.PositiveInfinity, 0f));
            Assert.AreEqual(0, PingWheelModel.SectorOf(0.2f, 0.9f), "22 degrees off the top is still the top sector");
            Assert.AreEqual(1, PingWheelModel.SectorOf(0.46f, 0.9f));
        }

        [Test] public void PingWheel_AimKeepsSelectionThroughTheCentre_StepWraps()
        {
            var w = new PingWheelModel(new PlayerId(1)); w.Aim(1f, 0f); Assert.AreEqual(-1, w.Selected, "closed wheel ignores input");
            w.Open(); w.Aim(1f, 0f); Assert.AreEqual(PingKind.Stop - 2, w.SelectedKind.Value);
            w.Aim(0f, 0f); Assert.AreEqual(2, w.Selected);
            w.Open(); w.Step(-1); Assert.AreEqual(0, w.Selected); w.Step(-1); Assert.AreEqual(7, w.Selected); w.Step(1); Assert.AreEqual(0, w.Selected);
        }

        [Test] public void PingWheel_Confirm_SendsOnce_RateLimits_AndFailsCleanly()
        {
            var w = new PingWheelModel(new PlayerId(7)); var got = new List<PingRequest>(); w.Requested += got.Add;
            Assert.AreEqual(ErrorCode.InvalidState, w.Confirm(0).Code);
            w.Open(); Assert.AreEqual(ErrorCode.InvalidArgument, w.Confirm(0).Code, "nothing selected"); Assert.IsFalse(w.IsOpen);
            w.Open(); w.Aim(0f, -1f); Assert.IsTrue(w.Confirm(10.0).IsOk); Assert.IsFalse(w.IsOpen);
            Assert.AreEqual(1, got.Count); Assert.AreEqual(PingKind.Stop, got[0].Kind); Assert.AreEqual(new PlayerId(7), got[0].Player); Assert.AreEqual(1, got[0].Sequence);
            w.Open(); w.Aim(0f, 1f); Assert.AreEqual(ErrorCode.RateLimited, w.Confirm(10.5).Code); Assert.AreEqual(1, got.Count);
            w.Open(); w.Aim(0f, 1f); Assert.IsTrue(w.Confirm(11.0).IsOk); Assert.AreEqual(2, got[1].Sequence);
            w.Open(); w.Aim(0f, 1f); w.Cancel(); Assert.IsFalse(w.IsOpen); Assert.AreEqual(-1, w.Selected);
            Assert.AreEqual("hud.ping.go", PingWheelModel.LabelKey(PingKind.Go)); Assert.AreEqual(8, Enum.GetValues(typeof(PingKind)).Length);
        }

        // ---- needs board ----
        static NeedsBoardItem It(int id, StationId h, float u) => new NeedsBoardItem(id, "need.x", h, u);

        [Test] public void NeedsBoard_KeepsMaxRows_CountsOverflow_AndFloatsMyStation()
        {
            var b = new NeedsBoardModel(); Assert.IsTrue(b.IsEmpty);
            var items = new[] { It(1, StationId.Driver, 2f), It(2, StationId.Mechanic, 1f), It(3, StationId.DoorOperator, 0.9f), It(4, StationId.Mechanic, 0.1f), It(5, StationId.Conductor, 0.5f) };
            b.Update(items, new[] { StationId.Mechanic });
            Assert.AreEqual(NeedsBoardModel.MaxRows, b.Rows.Count); Assert.AreEqual(2, b.Overflow);
            Assert.AreEqual(new[] { 2, 4, 1 }, b.Rows.Select(r => r.PassengerId).ToArray(), "my station's rows first, then ranked order");
            Assert.IsTrue(b.Rows[0].ForMyStation && b.Rows[1].ForMyStation && !b.Rows[2].ForMyStation);
            Assert.AreEqual("hud.role.mechanic", b.Rows[0].HelperRoleKey);
            b.Update(null, null); Assert.IsTrue(b.IsEmpty); Assert.AreEqual(0, b.Overflow);
        }

        [Test] public void NeedsBoard_WithoutMyStations_KeepsTheRankedOrder_AndBands()
        {
            var b = new NeedsBoardModel(); b.Update(new[] { It(9, StationId.Driver, 1.6f), It(8, StationId.Navigator, 1f), It(7, StationId.Supervisor, 0.2f) }, new List<StationId>());
            Assert.AreEqual(new[] { 9, 8, 7 }, b.Rows.Select(r => r.PassengerId).ToArray());
            Assert.AreEqual(new[] { NeedsUrgency.High, NeedsUrgency.Medium, NeedsUrgency.Low }, b.Rows.Select(r => r.Urgency).ToArray());
            Assert.AreEqual(NeedsUrgency.Low, NeedsBoardModel.BandOf(float.NaN));
            int v = b.Version; b.Update(null, null); Assert.Greater(b.Version, v);
        }
    }
}
