using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The shared passenger palettes with other clothes painted in: a shade of the type's own top and another pair of trousers.
    /// One material per outfit, shared by whoever wears it. Presentation only. The colours are design choices and await the owner's eye.
    /// </summary>
    public static class PassengerWardrobe
    {
        const int Grid = 16;
        const string Painted = "_BaseMap";
        // Cells of the generated palette (ASSET_PIPELINE_RECIPES/passengers_g01), counted from the bottom left as the UVs are.
        // Tops are the cells that differ between palette A and B; trousers are the cells skinned to the leg bones: main, then its shade.
        static readonly int[] TopCells = { 0, 26, 34, 55, 56, 57, 72, 78, 93, 100, 110, 121, 135, 142, 152, 162, 172, 177, 187, 190, 199, 203, 213, 214, 228 };
        static readonly int[][] TrouserCells =
        {
            new[] { 19, 20 }, new[] { 48 }, new[] { 70, 77 }, new[] { 91, 92 }, new[] { 108, 109 }, new[] { 133, 134 }, new[] { 150, 151 },
            new[] { 170 }, new[] { 185, 186 }, new[] { 197 }, new[] { 211, 212 }, new[] { 226, 227 },
        };
        // 0 is as painted
        static readonly Color[] Trousers =
        {
            default, new Color(0.24f, 0.36f, 0.52f), new Color(0.22f, 0.23f, 0.27f), new Color(0.62f, 0.55f, 0.40f),
            new Color(0.37f, 0.27f, 0.20f), new Color(0.35f, 0.39f, 0.23f),
        };

        static readonly Dictionary<(Material, int, int), Material> Outfits = new Dictionary<(Material, int, int), Material>();

        /// <summary>The palette material with this top and these trousers; the palette itself for 0, 0 or when it cannot be read.</summary>
        public static Material Dressed(Material palette, int top, int legs)
        {
            if (palette == null || (top == 0 && legs == 0)) return palette;
            var key = (palette, top, legs);
            if (Outfits.TryGetValue(key, out var made) && made != null && made.GetTexture(Painted) != null) return made;
            var source = palette.GetTexture(Painted) as Texture2D;       // not mainTexture: the shader has no _MainTex, and a build keeps none
            if (source == null || !source.isReadable) return palette;

            var pixels = source.GetPixels32(); int width = source.width, cell = width / Grid;
            if (top != 0) foreach (var c in TopCells) Fill(pixels, width, cell, c, Shade(Centre(pixels, width, cell, c), top));
            if (legs != 0 && legs < Trousers.Length)
                foreach (var pair in TrouserCells)
                {
                    float main = Mathf.Max(0.05f, ((Color)Centre(pixels, width, cell, pair[0])).grayscale);
                    var shades = new float[pair.Length];
                    for (int i = 0; i < pair.Length; i++) shades[i] = ((Color)Centre(pixels, width, cell, pair[i])).grayscale / main;
                    for (int i = 0; i < pair.Length; i++) Fill(pixels, width, cell, pair[i], Trousers[legs] * shades[i]);
                }
            var texture = new Texture2D(width, source.height, TextureFormat.RGBA32, false)
            { name = source.name + "_" + top + legs, filterMode = source.filterMode, wrapMode = source.wrapMode, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels); texture.Apply();
            made = new Material(palette) { name = palette.name + "_" + top + legs, hideFlags = HideFlags.HideAndDontSave };
            made.SetTexture(Painted, texture);
            return Outfits[key] = made;
        }

        // darker, paler, or a neighbouring hue: it has to stay recognisably the type's own colour
        static Color Shade(Color painted, int top)
        {
            if (top == 1) return painted * 0.7f;
            if (top == 2) return Color.Lerp(painted, Color.white, 0.3f);
            Color.RGBToHSV(painted, out float h, out float s, out float v);
            return Color.HSVToRGB(Mathf.Repeat(h - 0.05f, 1f), s * 0.8f, v * 0.9f);     // towards warmer and duller, never neon
        }

        static Color32 Centre(Color32[] pixels, int width, int cell, int c) => pixels[(c / Grid * cell + cell / 2) * width + c % Grid * cell + cell / 2];

        static void Fill(Color32[] pixels, int width, int cell, int c, Color colour)
        {
            colour.a = 1f; Color32 paint = colour;
            for (int y = c / Grid * cell; y < (c / Grid + 1) * cell; y++)
                for (int x = c % Grid * cell; x < (c % Grid + 1) * cell; x++) pixels[y * width + x] = paint;
        }
    }
}
