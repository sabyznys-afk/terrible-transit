using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// A chunky capitals-only stroke font drawn as quads into <see cref="MeshData"/>: A-Z, 0-9, Czech capitals,
    /// punctuation and arrows. No textures. Text is laid out on a <see cref="Face"/>: u runs to the viewer's right and v
    /// up, so it reads correctly whichever way the face looks (make faces with <see cref="FaceToward"/>).
    /// The cap height is measured over the ink; accents stand above it, up to <see cref="AscentOverCap"/>.
    /// </summary>
    public static class StrokeFont
    {
        /// <summary>Highest accent and lowest tail, as shares of the cap height, measured from the baseline.</summary>
        public const float AscentOverCap = 1.36f, DescentOverCap = 0.15f;

        const float Unit = 1f / 7f;          // stroke width; glyphs are 7 units high
        const float Gap = 1.5f;              // between letters, in units: wider than a stroke, so they stay apart far off
        const float SpaceUnits = 2.9f;

        sealed class Glyph
        {
            public float Width;              // ink width in units
            public float[] Segments;         // x0, y0, x1, y1 per stroke, in units, stroke centres
        }

        static readonly Dictionary<char, Glyph> Glyphs = Build();

        /// <summary>The face a viewer sees when it looks toward <paramref name="facing"/> (a horizontal unit vector):
        /// u is zero at <paramref name="origin"/> and grows to the viewer's right.</summary>
        public static Face FaceToward(P3 origin, P3 facing) => new Face(origin, new P3(-facing.Z, 0f, facing.X), facing, 0f);

        public static bool Has(char c) => c == ' ' || Glyphs.ContainsKey(char.ToUpperInvariant(c));

        static Glyph Of(char c) => Glyphs.TryGetValue(char.ToUpperInvariant(c), out var g) ? g : Glyphs['?'];

        /// <summary>Ink width of one line in metres.</summary>
        public static float Width(string text, float capHeight)
        {
            text = CityText.Show(text);
            if (string.IsNullOrEmpty(text)) return 0f;
            float units = 0f;
            for (int i = 0; i < text.Length; i++) units += (text[i] == ' ' ? SpaceUnits : Of(text[i]).Width) + (i + 1 < text.Length ? Gap : 0f);
            return units * Unit * capHeight;
        }

        /// <summary>The cap height at which <paramref name="text"/> fits both limits.</summary>
        public static float Fit(string text, float capHeight, float maxWidth)
        {
            float w = Width(text, capHeight);
            return w > maxWidth && w > 0f ? capHeight * maxWidth / w : capHeight;
        }

        /// <summary>Draws one line from u (left end of the ink) with its baseline at v.</summary>
        public static void Draw(MeshData m, string text, in Face f, float u, float v, float capHeight, int color,
                                float proud, int surface = Surface.Plastic)
        {
            text = CityText.Show(text);
            if (string.IsNullOrEmpty(text)) return;
            float s = capHeight * Unit, h = s * 0.5f, x = u;
            foreach (char c in text)
            {
                if (c == ' ') { x += (SpaceUnits + Gap) * s; continue; }
                var g = Of(c);
                var k = g.Segments;
                for (int i = 0; i < k.Length; i += 4)
                    Stroke(m, f, x + (k[i] + 0.5f) * s, v + (k[i + 1] + 0.5f) * s, x + (k[i + 2] + 0.5f) * s, v + (k[i + 3] + 0.5f) * s, h, color, proud, surface);
                x += (g.Width + Gap) * s;
            }
        }

        /// <summary>One line centred on (uc, vMiddle of the capitals), shrunk to fit maxWidth. Returns the cap height used.</summary>
        public static float DrawCentred(MeshData m, string text, in Face f, float uc, float vMiddle, float capHeight, float maxWidth,
                                        int color, float proud)
        {
            float cap = Fit(text, capHeight, maxWidth);
            Draw(m, text, f, uc - Width(text, cap) * 0.5f, vMiddle - cap * 0.5f, cap, color, proud);
            return cap;
        }

        /// <summary>How a line of lettering is set; the zero value is the plain face.</summary>
        public struct LetterStyle
        {
            /// <summary>Extra stroke width as a share of the normal one (0.5 bolder, -0.3 lighter).</summary>
            public float Bold;
            /// <summary>Lean to the right per metre of height.</summary>
            public float Slant;
            /// <summary>Extra space between letters, in stroke units.</summary>
            public float Tracking;
            /// <summary>Letters standing this far off the face, with their sides.</summary>
            public float Depth;
        }

        /// <summary>Widest reach of a styled line, ink and lean included.</summary>
        public static float Width(string text, float capHeight, in LetterStyle style)
        {
            text = CityText.Show(text);
            if (string.IsNullOrEmpty(text)) return 0f;
            float unit = capHeight * Unit;
            return Width(text, capHeight) + (text.Length - 1) * style.Tracking * unit + style.Bold * unit
                 + Math.Abs(style.Slant) * capHeight * AscentOverCap;
        }

        /// <summary>A styled line centred on (uc, vMiddle of the capitals), shrunk to fit maxWidth.</summary>
        public static void DrawCentred(MeshData m, string text, in Face f, float uc, float vMiddle, float capHeight, float maxWidth,
                                       int color, float proud, in LetterStyle style)
        {
            text = CityText.Show(text);
            if (string.IsNullOrEmpty(text)) return;
            float wide = Width(text, capHeight, style);
            if (wide > maxWidth) { capHeight *= maxWidth / wide; wide = maxWidth; }
            float s = capHeight * Unit, h = s * 0.5f * (1f + style.Bold), v = vMiddle - capHeight * 0.5f;
            float x = uc - wide * 0.5f + style.Bold * s * 0.5f;
            foreach (char c in text)
            {
                if (c == ' ') { x += (SpaceUnits + Gap + style.Tracking) * s; continue; }
                var g = Of(c);
                var k = g.Segments;
                for (int i = 0; i < k.Length; i += 4)
                {
                    float y0 = (k[i + 1] + 0.5f) * s, y1 = (k[i + 3] + 0.5f) * s;
                    float u0 = x + (k[i] + 0.5f) * s + y0 * style.Slant, u1 = x + (k[i + 2] + 0.5f) * s + y1 * style.Slant;
                    if (style.Depth > 0f) Raised(m, f, u0, v + y0, u1, v + y1, h, color, proud, style.Depth);
                    else Stroke(m, f, u0, v + y0, u1, v + y1, h, color, proud);
                }
                x += (g.Width + Gap + style.Tracking) * s;
            }
        }

        /// <summary>A stroke with thickness: its front and the four sides down to the face.</summary>
        static void Raised(MeshData m, in Face f, float u0, float v0, float u1, float v1, float halfWidth, int color, float from, float depth)
        {
            float du = u1 - u0, dv = v1 - v0, l = (float)Math.Sqrt(du * du + dv * dv);
            float dx = l < 1e-5f ? 1f : du / l, dy = l < 1e-5f ? 0f : dv / l;
            u0 -= dx * halfWidth; v0 -= dy * halfWidth; u1 += dx * halfWidth; v1 += dy * halfWidth;
            float nu = -dy * halfWidth, nv = dx * halfWidth, to = from + depth;
            // Corners clockwise as the viewer sees them.
            float au = u0 - nu, av = v0 - nv, bu = u0 + nu, bv = v0 + nv, cu = u1 + nu, cv = v1 + nv, eu = u1 - nu, ev = v1 - nv;
            m.Quad(f.At(au, av, to), f.At(bu, bv, to), f.At(cu, cv, to), f.At(eu, ev, to), color, Surface.Plastic);
            m.Quad(f.At(au, av, from), f.At(bu, bv, from), f.At(bu, bv, to), f.At(au, av, to), color, Surface.Plastic);
            m.Quad(f.At(bu, bv, from), f.At(cu, cv, from), f.At(cu, cv, to), f.At(bu, bv, to), color, Surface.Plastic);
            m.Quad(f.At(cu, cv, from), f.At(eu, ev, from), f.At(eu, ev, to), f.At(cu, cv, to), color, Surface.Plastic);
            m.Quad(f.At(eu, ev, from), f.At(au, av, from), f.At(au, av, to), f.At(eu, ev, to), color, Surface.Plastic);
        }

        /// <summary>A thick segment with square ends; a zero-length one is a square dot.</summary>
        public static void Stroke(MeshData m, in Face f, float u0, float v0, float u1, float v1, float halfWidth, int color, float proud,
                                  int surface = Surface.Plastic)
        {
            float du = u1 - u0, dv = v1 - v0, l = (float)Math.Sqrt(du * du + dv * dv);
            float dx = l < 1e-5f ? 1f : du / l, dy = l < 1e-5f ? 0f : dv / l;
            u0 -= dx * halfWidth; v0 -= dy * halfWidth; u1 += dx * halfWidth; v1 += dy * halfWidth;
            float nu = -dy * halfWidth, nv = dx * halfWidth;
            m.Quad(f.At(u0 - nu, v0 - nv, proud), f.At(u0 + nu, v0 + nv, proud), f.At(u1 + nu, v1 + nv, proud), f.At(u1 - nu, v1 - nv, proud), color, surface);
        }

        // ------------------------------------------------------------ the alphabet

        // Polylines on a grid x 0..4, y 0..6: two digits per point, ';' starts a new line.
        static Dictionary<char, Glyph> Build()
        {
            var d = new Dictionary<char, Glyph>();
            void G(char c, string lines) => d[c] = Parse(lines);

            G('A', "0004264440;0242");
            G('B', "00063645443303;3342413000");
            G('C', "4536160501103041");
            G('D', "00062644422000");
            G('E', "46060040;0333");
            G('F', "460600;0333");
            G('G', "45361605011030414323");
            G('H', "0006;4046;0343");
            G('I', "0020;1016;0626");
            G('J', "4641301001");
            G('K', "0006;4602;1340");
            G('L', "060040");
            G('M', "0006234640");
            G('N', "00064046");
            G('O', "103041453616050110");
            G('P', "00063645443303");
            G('Q', "103041453616050110;2240");
            G('R', "00063645443303;2340");
            G('S', "453616050413334241301001");
            G('T', "0646;2620");
            G('U', "060110304146");
            G('V', "062046");
            G('W', "0610233046");
            G('X', "0046;0640");
            G('Y', "062346;2320");
            G('Z', "06460040");

            G('0', "103041453616050110;1234");
            G('1', "041610;0020");
            G('2', "05163645440040");
            G('3', "0516364544332313;334241301001");
            G('4', "30360242");
            G('5', "460603334241301001");
            G('6', "4536160501103041423303");
            G('7', "064610");
            G('8', "133344453616050413;1302011030414233");
            G('9', "4313040516364541301001");

            G('.', "0000");
            G(',', "0100");
            G(':', "0101;0404");
            G(';', "0100;0404");
            G('!', "0602;0000");
            G('?', "0516364544332322;2020");
            G('-', "0333");
            G('–', "0343");
            G('+', "0343;2125");
            G('\'', "0604");
            G('"', "0604;2624");
            G('(', "16040210");
            G(')', "06141200");
            G('/', "0046");
            G('&', "4003051625240201102042");
            G('%', "0046;0516;3040");
            G('#', "1016;3036;0242;0444");
            G('*', "2125;0143;0341");
            G('=', "0242;0444");
            G('<', "350331");
            G('>', "053301");
            G('→', "0343;254321");
            G('←', "0343;210325");
            G('↑', "2026;042644");

            // Czech capitals: the plain letter plus a mark above the cap height (y above 6).
            void Mark(char c, char plain, params float[] marks)
            {
                var b = d[plain];
                var all = new float[b.Segments.Length + marks.Length];
                b.Segments.CopyTo(all, 0);
                float centre = (b.Width - 1f) * 0.5f;
                for (int i = 0; i < marks.Length; i += 4)
                {
                    all[b.Segments.Length + i] = centre + marks[i]; all[b.Segments.Length + i + 1] = marks[i + 1];
                    all[b.Segments.Length + i + 2] = centre + marks[i + 2]; all[b.Segments.Length + i + 3] = marks[i + 3];
                }
                d[c] = new Glyph { Width = b.Width, Segments = all };
            }
            float[] acute = { -0.3f, 7.4f, 0.7f, 8.4f };
            float[] caron = { -1f, 8.4f, 0f, 7.4f, 0f, 7.4f, 1f, 8.4f };
            float[] ring = { 0f, 7.2f, -0.8f, 7.9f, -0.8f, 7.9f, 0f, 8.6f, 0f, 8.6f, 0.8f, 7.9f, 0.8f, 7.9f, 0f, 7.2f };
            Mark('Á', 'A', acute); Mark('É', 'E', acute); Mark('Í', 'I', acute); Mark('Ó', 'O', acute); Mark('Ú', 'U', acute); Mark('Ý', 'Y', acute);
            Mark('Č', 'C', caron); Mark('Ď', 'D', caron); Mark('Ě', 'E', caron); Mark('Ň', 'N', caron); Mark('Ř', 'R', caron);
            Mark('Š', 'S', caron); Mark('Ť', 'T', caron); Mark('Ž', 'Z', caron);
            Mark('Ů', 'U', ring);
            return d;
        }

        static Glyph Parse(string lines)
        {
            var segments = new List<float>();
            int widest = 0;
            foreach (var line in lines.Split(';'))
            {
                int n = line.Length / 2;
                for (int i = 0; i < n; i++)
                {
                    widest = Math.Max(widest, line[i * 2] - '0');
                    if (i == 0) continue;
                    segments.Add(line[i * 2 - 2] - '0'); segments.Add(line[i * 2 - 1] - '0');
                    segments.Add(line[i * 2] - '0'); segments.Add(line[i * 2 + 1] - '0');
                }
            }
            return new Glyph { Width = widest + 1, Segments = segments.ToArray() };
        }
    }
}
