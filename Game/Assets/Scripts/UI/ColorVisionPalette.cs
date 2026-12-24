using System;

namespace TerribleTransit.UI
{
    /// <summary>F05 colour-blind mode. Off is the default and changes nothing.</summary>
    public enum ColorVisionMode { Off = 0, Deuteranopia = 1, Protanopia = 2, Tritanopia = 3 }

    /// <summary>
    /// F05 A15: pure-C# colour-vision palette. The two semantic status colours that rely on red against green (<see cref="UiTokens.Danger"/>,
    /// <see cref="Good"/>) are swapped for a pair that stays apart for the chosen kind of colour blindness; every other colour passes through.
    /// ONE central place: <c>HudUi.Tok</c> and <c>UiStyle.Tok</c> both call <see cref="Apply"/>, so every HUD colour built from a token follows the mode.
    /// <see cref="Simulate"/> (Machado, Oliveira and Fernandes 2009, severity 1.0, linear RGB) is how the pairs were chosen and how the tests check them.
    /// Colours already created keep their colour until the widget sets it again (rows redrawn every refresh follow at once, the rest on the next screen build).
    /// </summary>
    public static class ColorVisionPalette
    {
        /// <summary>The "good / ok" green of the Toybox style (UiStyle.Good takes its value from here).</summary>
        public const uint Good = 0xFF5FD38A;

        /// <summary>The mode in force (set from the setting). Off by default.</summary>
        public static ColorVisionMode Mode = ColorVisionMode.Off;

        /// <summary>Replacement for <see cref="UiTokens.Danger"/> in <paramref name="mode"/>.</summary>
        public static uint DangerFor(ColorVisionMode mode) =>
            mode == ColorVisionMode.Off ? UiTokens.Danger : mode == ColorVisionMode.Tritanopia ? 0xFFFF3B30u : 0xFFD55E00u;   // vermillion (Okabe-Ito) / pure red

        /// <summary>Replacement for <see cref="Good"/> in <paramref name="mode"/>.</summary>
        public static uint GoodFor(ColorVisionMode mode) =>
            mode == ColorVisionMode.Off ? Good : mode == ColorVisionMode.Tritanopia ? 0xFF40E0D0u : 0xFF4FC3F7u;               // turquoise / sky blue

        /// <summary>True when the HUD should add non-colour cues (a mark in front of urgent rows) because the player asked for a colour-blind mode.</summary>
        public static bool WantsNonColourCues => Mode != ColorVisionMode.Off;

        public static uint Apply(uint argb) => Apply(argb, Mode);

        public static uint Apply(uint argb, ColorVisionMode mode)
        {
            if (mode == ColorVisionMode.Off) return argb;
            uint rgb = argb & 0x00FFFFFFu, a = argb & 0xFF000000u;
            if (rgb == (UiTokens.Danger & 0x00FFFFFFu)) return a | (DangerFor(mode) & 0x00FFFFFFu);
            if (rgb == (Good & 0x00FFFFFFu)) return a | (GoodFor(mode) & 0x00FFFFFFu);
            return argb;
        }

        // Machado 2009, severity 1.0, applied to linear RGB (row = output channel).
        static readonly double[][] Protan = { new[] { 0.152286, 1.052583, -0.204868 }, new[] { 0.114503, 0.786281, 0.099216 }, new[] { -0.003882, -0.048116, 1.051998 } };
        static readonly double[][] Deutan = { new[] { 0.367322, 0.860646, -0.227968 }, new[] { 0.280085, 0.672501, 0.047413 }, new[] { -0.011820, 0.042940, 0.968881 } };
        static readonly double[][] Tritan = { new[] { 1.255528, -0.076749, -0.178779 }, new[] { -0.078411, 0.930809, 0.147602 }, new[] { 0.004733, 0.691367, 0.303900 } };

        static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static double ToSrgb(double l) { l = l < 0 ? 0 : l > 1 ? 1 : l; return l <= 0.0031308 ? l * 12.92 : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055; }

        /// <summary>How a person with this kind of colour blindness sees <paramref name="argb"/> (alpha kept). Off returns the colour unchanged.</summary>
        public static uint Simulate(uint argb, ColorVisionMode mode)
        {
            if (mode == ColorVisionMode.Off) return argb;
            var m = mode == ColorVisionMode.Protanopia ? Protan : mode == ColorVisionMode.Deuteranopia ? Deutan : Tritan;
            double[] c = { ToLinear(((argb >> 16) & 255) / 255.0), ToLinear(((argb >> 8) & 255) / 255.0), ToLinear((argb & 255) / 255.0) };
            uint o = argb & 0xFF000000u;
            for (int i = 0; i < 3; i++)
            {
                double v = m[i][0] * c[0] + m[i][1] * c[1] + m[i][2] * c[2];
                o |= (uint)Math.Round(ToSrgb(v) * 255.0) << (16 - 8 * i);
            }
            return o;
        }

        /// <summary>Euclidean distance of two colours' RGB in 0..255 units (a plain measure, not a perceptual one).</summary>
        public static double Distance(uint a, uint b)
        {
            double dr = (int)((a >> 16) & 255) - (int)((b >> 16) & 255), dg = (int)((a >> 8) & 255) - (int)((b >> 8) & 255), db = (int)(a & 255) - (int)(b & 255);
            return Math.Sqrt(dr * dr + dg * dg + db * db);
        }

        /// <summary>The mark that goes in front of an urgent line when <see cref="WantsNonColourCues"/> (so urgency is not colour alone).</summary>
        public const string UrgentMark = "! ";
    }
}
