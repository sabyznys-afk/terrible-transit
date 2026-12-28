namespace TerribleTransit.UI
{
    /// <summary>
    /// The colours of "Toybox Transit" (ART_STYLE_BIBLE section 9): ink navy, bus teal, amber, warm cream and a blue-grey.
    /// Red (<see cref="UiTokens.Danger"/>) is only for warnings and danger. Packed ARGB; draw them through the Tok functions,
    /// which apply the colour-blind mode.
    /// </summary>
    public static class UiPalette
    {
        public const uint Ink = 0xFF15222B;          // the dark ground of every dashboard surface
        public const uint InkRaised = 0xFF1F333F;    // rows, keys and wells that stand on ink
        public const uint InkSunken = 0xFF0F1920;    // tracks, fields and the edge under a raised part
        public const uint Line = 0xFF33505E;         // route lines, dividers and outlines on ink
        public const uint Teal = 0xFF05757F;         // the bus: headers, route lines, the current thing
        public const uint TealDeep = 0xFF045860;
        public const uint Amber = 0xFFFAA614;        // focus and the primary action
        public const uint Cream = 0xFFF5F1E6;        // text on ink, and the paper of tickets and signs
        public const uint CreamDim = 0xFFE4DDCB;     // paper shading, perforations
        public const uint Muted = 0xFFB7C3CB;        // secondary text on ink
        public const uint MutedOnCream = 0xFF55666F; // secondary text on paper
        public const uint Attention = 0xFFFFB21F;    // "look here": highlighted values and near-limit warnings
    }

    /// <summary>Type sizes in reference units (canvas 1280x800). Nothing is set below <see cref="Caption"/>.</summary>
    public static class UiTypeScale
    {
        public const int Caption = 14, Label = 16, Body = 18, Title = 22, Heading = 30, Display = 48, Hero = 84;
    }

    public static class UiMetrics
    {
        public const int RadiusSmall = 4, RadiusMedium = 8, RadiusLarge = 12;
        public const float MotionFast = 0.12f, MotionBase = 0.18f, MotionSlow = 0.24f;     // seconds
    }
}
