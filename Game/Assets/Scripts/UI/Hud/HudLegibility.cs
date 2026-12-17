using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    /// <summary>
    /// F03 legibility rules for the station HUDs at the 1280x800 reference resolution (scale 1 with the 0.5 match canvas scalers in use).
    /// Static, engine-free: it checks the layout DATA (HudCatalogue), not rendered pixels. All limits are PROVISIONAL.
    /// What it cannot see: real glyph widths, fallback fonts for cs/ru/zh, anything drawn behind a plate-less HUD, how it looks.
    /// </summary>
    public static class HudLegibility
    {
        public const int ScreenW = 1280, ScreenH = 800, SafeX = 64, SafeY = 40;     // 5 percent safe area, same as ShiftHud
        public const int MinBodyPx = 14;                                           // smallest HUD text; the repo-wide floor (check_font_sizes) is 9
        public const double MinContrastNormal = 4.5, MinContrastLarge = 3.0; public const int LargeTextPx = 24;
        public const double GlyphWidthEm = 0.55, LineHeightEm = 1.2;                // average glyph width and line height used for the fit estimate
        public const int PlatePad = 8;
        public const string SampleNumber = "100";                                   // every {n} placeholder is replaced by this worst-ish case

        public sealed class Report
        {
            public readonly List<string> Issues = new List<string>();      // rule broken
            public readonly List<string> Unverified = new List<string>();  // cannot be decided from data (plate-less text, external layout)
            public int ElementsChecked;
        }

        public static int LinesNeeded(string text, int px, int widthPx)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            double perLine = Math.Max(1.0, widthPx / (px * GlyphWidthEm));
            return (int)Math.Ceiling(text.Length / perLine);
        }

        public static string Sample(string text)
        {
            if (text == null) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') { int j = text.IndexOf('}', i); if (j > i) { sb.Append(SampleNumber); i = j; continue; } }
                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        /// <summary>Checks one panel. translate maps a string-table key to a string for one language; missing keys are an issue.</summary>
        public static void CheckPanel(HudPanelSpec p, Func<string, string> translate, string language, uint plateColour, Report r)
        {
            string at = p.Id + "/" + language;
            foreach (var e in p.Elements)
            {
                r.ElementsChecked++;
                string who = at + " " + e.Id;
                if (e.FontPx < MinBodyPx) r.Issues.Add(who + ": font " + e.FontPx + " px is below " + MinBodyPx);
                if (p.HasPlate)
                {
                    double need = e.FontPx >= LargeTextPx ? MinContrastLarge : MinContrastNormal, got = UiContrast.Ratio(e.Color, plateColour);
                    if (got < need) r.Issues.Add(who + ": contrast " + got.ToString("0.00") + " is below " + need.ToString("0.0"));
                    if (!p.Plate.Contains(e.Rect, PlatePad)) r.Issues.Add(who + ": box " + e.Rect + " leaves the plate " + p.Plate);
                }
                else r.Unverified.Add(who + ": no plate, contrast against the 3D view cannot be computed");
                if (!p.External && !new HudRect(SafeX, SafeY, ScreenW - 2 * SafeX, ScreenH - 2 * SafeY).Contains(e.Rect)) r.Issues.Add(who + ": box " + e.Rect + " is outside the safe area");
                if (e.Rect.Right > ScreenW || e.Rect.Bottom > ScreenH || e.Rect.X < 0 || e.Rect.Y < 0) r.Issues.Add(who + ": box " + e.Rect + " is outside the screen");
                string raw = translate(e.TextKey);
                if (string.IsNullOrEmpty(raw)) { r.Issues.Add(who + ": no text for key " + e.TextKey); continue; }
                int lines = LinesNeeded(Sample(raw), e.FontPx, e.Rect.W), room = (int)Math.Floor(e.Rect.H / (e.FontPx * LineHeightEm));
                if (lines > room)
                {
                    string msg = who + ": '" + Sample(raw) + "' needs " + lines + " line(s), box holds " + room;
                    if (p.External) r.Unverified.Add("ESTIMATED OVERFLOW (layout is older code, not changed here) " + msg); else r.Issues.Add(msg);
                }
            }
            for (int i = 0; i < p.Elements.Count; i++)
                for (int j = i + 1; j < p.Elements.Count; j++)
                {
                    var a = p.Elements[i]; var b = p.Elements[j];
                    if (a.Exclusive != null && a.Exclusive == b.Exclusive) continue;
                    if (a.Rect.Overlaps(b.Rect)) r.Issues.Add(at + ": " + a.Id + " overlaps " + b.Id);
                }
        }

        /// <summary>Checks every panel against the language and the panel-vs-panel overlap rules.</summary>
        public static Report CheckAll(IReadOnlyList<HudPanelSpec> panels, IReadOnlyList<HudRect> keepOut, Func<string, string> translate, string language)
        {
            var r = new Report();
            foreach (var p in panels) CheckPanel(p, translate, language, UiTokens.Surface, r);
            for (int i = 0; i < panels.Count; i++)
            {
                var a = panels[i];
                if (!a.HasPlate) continue;
                if (a.External) { r.Unverified.Add(a.Id + ": laid out by older code, overlaps with other layers are not checked"); continue; }
                foreach (var k in keepOut) if (a.Plate.Overlaps(k)) r.Issues.Add(a.Id + ": plate " + a.Plate + " overlaps the shift HUD or captions area " + k);
                for (int j = i + 1; j < panels.Count; j++)
                    if (!panels[j].External && panels[j].HasPlate && !(HudCatalogue.IsStation(a.Id) && HudCatalogue.IsStation(panels[j].Id)) && a.Plate.Overlaps(panels[j].Plate))
                        r.Issues.Add(a.Id + " overlaps " + panels[j].Id);
            }
            return r;
        }
    }
}
