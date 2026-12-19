namespace TerribleTransit.Audio
{
    /// <summary>H03: how chaotic the bus is, 0..1, for the adaptive music layers. Pure. PLACEHOLDER weights, the same as DemoGame.ComputeChaos.</summary>
    public static class MusicScore
    {
        public const float PerEvent = 0.25f, PerBrokenSystem = 0.15f, AllAngry = 0.5f;

        public static float Chaos(int runningEvents, int brokenMask, int angry, int aboard)
        {
            float c = PerEvent * System.Math.Max(0, runningEvents);
            for (int i = 0; i < 8; i++) if ((brokenMask & (1 << i)) != 0) c += PerBrokenSystem;
            if (aboard > 0) c += AllAngry * System.Math.Max(0, angry) / aboard;
            return System.Math.Min(1f, c);
        }
    }
}
