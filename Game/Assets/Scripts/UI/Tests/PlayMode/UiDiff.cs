using UnityEngine;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// F06 screenshot comparison: both pictures are averaged over small blocks, so that font antialiasing does not count, and a
    /// block differs when a channel is off by more than <see cref="Tolerance"/>. All three numbers are PROVISIONAL.
    /// </summary>
    public static class UiDiff
    {
        public const int Block = 4, Tolerance = 40;
        public const float AllowedShare = 0.002f;

        /// <summary>Share of blocks that differ, 0..1.</summary>
        public static float Share(Color32[] a, Color32[] b, int width, int height)
        {
            if (a.Length != width * height || b.Length != a.Length) return 1f;
            int blocks = 0, differ = 0;
            for (int y = 0; y < height; y += Block)
                for (int x = 0; x < width; x += Block)
                {
                    int r = 0, g = 0, bl = 0, n = 0;
                    for (int j = y; j < y + Block && j < height; j++)
                        for (int i = x; i < x + Block && i < width; i++)
                        {
                            Color32 p = a[j * width + i], q = b[j * width + i];
                            r += p.r - q.r; g += p.g - q.g; bl += p.b - q.b; n++;
                        }
                    blocks++;
                    if (Mathf.Abs(r) > Tolerance * n || Mathf.Abs(g) > Tolerance * n || Mathf.Abs(bl) > Tolerance * n) differ++;
                }
            return blocks == 0 ? 0f : differ / (float)blocks;
        }
    }
}
