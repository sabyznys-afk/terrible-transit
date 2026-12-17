using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    /// <summary>Integer rectangle in 1280x800 reference pixels, origin top-left, y down.</summary>
    public readonly struct HudRect
    {
        public readonly int X, Y, W, H;
        public HudRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public int Right => X + W;
        public int Bottom => Y + H;
        public bool IsEmpty => W <= 0 || H <= 0;
        public bool Overlaps(HudRect o) => !IsEmpty && !o.IsEmpty && X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
        public bool Contains(HudRect o, int pad = 0) => o.X >= X + pad && o.Y >= Y + pad && o.Right <= Right - pad && o.Bottom <= Bottom - pad;
        public override string ToString() => X + "," + Y + " " + W + "x" + H;
    }

    /// <summary>One text line of a HUD: string-table key, index into UiTokens.FontSizes, colour token, box, optional exclusive group (members may share a box because only one shows at a time).</summary>
    public sealed class HudElementSpec
    {
        public readonly string Id, TextKey, Exclusive; public readonly int FontIndex; public readonly uint Color; public readonly HudRect Rect;
        public HudElementSpec(string id, string textKey, int fontIndex, uint color, HudRect rect, string exclusive = null)
        { Id = id; TextKey = textKey; FontIndex = fontIndex; Color = color; Rect = rect; Exclusive = exclusive; }
        public int FontPx => UiTokens.FontSizes[FontIndex];
    }

    /// <summary>A HUD panel: an opaque plate (W=0 means no plate: text sits straight on the 3D view) and its text lines. External: laid out by older code and only transcribed here.</summary>
    public sealed class HudPanelSpec
    {
        public readonly string Id; public readonly HudRect Plate; public readonly bool External; public readonly IReadOnlyList<HudElementSpec> Elements;
        public HudPanelSpec(string id, HudRect plate, bool external, IReadOnlyList<HudElementSpec> elements) { Id = id; Plate = plate; External = external; Elements = elements; }
        public bool HasPlate => !Plate.IsEmpty;
    }

    /// <summary>WCAG 2.x contrast maths on 0xAARRGGBB tokens (alpha ignored: plates are opaque).</summary>
    public static class UiContrast
    {
        static double Lin(int c8) { double c = c8 / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        public static double Luminance(uint argb) => 0.2126 * Lin((int)((argb >> 16) & 0xFF)) + 0.7152 * Lin((int)((argb >> 8) & 0xFF)) + 0.0722 * Lin((int)(argb & 0xFF));
        public static double Ratio(uint a, uint b)
        {
            double la = Luminance(a), lb = Luminance(b), hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }
    }
}
