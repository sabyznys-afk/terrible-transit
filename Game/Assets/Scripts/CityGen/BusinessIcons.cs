using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Raised pictograms for shop signs, drawn on a <see cref="Face"/> in a unit square (x right, y up, -0.5..0.5).
    /// Every piece is a low solid: a front and the walls down to its base, so it casts a real edge. Small goods in a
    /// window may be drawn flat (fronts only) to save triangles.
    /// </summary>
    internal static class BusinessArt
    {
        /// <summary>A convex polygon (u, v pairs, either order) standing from <paramref name="from"/> to <paramref name="to"/> off the face.</summary>
        public static void Slab(MeshData m, in Face f, float from, float to, int color, int surface, params float[] uv) =>
            Slab(m, f, from, to, color, surface, true, uv);

        static void Slab(MeshData m, in Face f, float from, float to, int color, int surface, bool walls, float[] uv)
        {
            int n = uv.Length / 2;
            float area = 0f;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += uv[i * 2] * uv[j * 2 + 1] - uv[j * 2] * uv[i * 2 + 1]; }
            // Walk the outline clockwise as the viewer sees it.
            bool reverse = area > 0f;
            int At(int i) => reverse ? (n - i) % n : i;
            for (int i = 1; i + 1 < n; i++)
            {
                int a = At(0), b = At(i), c = At(i + 1);
                m.Tri(f.At(uv[a * 2], uv[a * 2 + 1], to), f.At(uv[b * 2], uv[b * 2 + 1], to), f.At(uv[c * 2], uv[c * 2 + 1], to), color, surface);
            }
            for (int i = 0; walls && i < n; i++)
            {
                int p = At(i), q = At((i + 1) % n);
                m.Quad(f.At(uv[p * 2], uv[p * 2 + 1], from), f.At(uv[q * 2], uv[q * 2 + 1], from),
                       f.At(uv[q * 2], uv[q * 2 + 1], to), f.At(uv[p * 2], uv[p * 2 + 1], to), color, surface);
            }
        }

        /// <summary>A box with all six faces, for things seen from below too.</summary>
        public static void Solid(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int color, int surface)
        {
            P3 a = new P3(x0, y0, z0), b = new P3(x1, y0, z0), c = new P3(x1, y0, z1), d = new P3(x0, y0, z1);
            P3 e = new P3(x0, y1, z0), f = new P3(x1, y1, z0), g = new P3(x1, y1, z1), h = new P3(x0, y1, z1);
            m.Quad(a, e, f, b, color, surface);     // -z
            m.Quad(c, g, h, d, color, surface);     // +z
            m.Quad(d, h, e, a, color, surface);     // -x
            m.Quad(b, f, g, c, color, surface);     // +x
            m.Quad(e, h, g, f, color, surface);     // top
            m.Quad(a, b, c, d, color, surface);     // bottom
        }

        struct Pen
        {
            public MeshData M; public Face F;
            public float U, V, S, Base, Proud;
            public int Ink, Alt;
            public bool Flat;

            float X(float x) => U + x * S;
            float Y(float y) => V + y * S;

            /// <summary>A convex polygon; a higher layer stands a little further out, over the ones below.</summary>
            public void P(int color, int layer, params float[] xy)
            {
                var uv = new float[xy.Length];
                for (int i = 0; i < xy.Length; i += 2) { uv[i] = X(xy[i]); uv[i + 1] = Y(xy[i + 1]); }
                Slab(M, F, Base, Base + Proud * (1f + 0.45f * layer), color, Surface.Plastic, !Flat, uv);
            }

            public void Box(int color, int layer, float x0, float y0, float x1, float y1) => P(color, layer, x0, y0, x0, y1, x1, y1, x1, y0);

            /// <summary>A thick polyline.</summary>
            public void L(int color, int layer, float width, params float[] xy)
            {
                float h = width * 0.5f;
                for (int i = 0; i + 3 < xy.Length; i += 2)
                {
                    float x0 = xy[i], y0 = xy[i + 1], x1 = xy[i + 2], y1 = xy[i + 3];
                    float dx = x1 - x0, dy = y1 - y0, l = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (l < 1e-5f) continue;
                    dx /= l; dy /= l;
                    x0 -= dx * h * 0.6f; y0 -= dy * h * 0.6f; x1 += dx * h * 0.6f; y1 += dy * h * 0.6f;
                    float nx = -dy * h, ny = dx * h;
                    P(color, layer, x0 - nx, y0 - ny, x0 + nx, y0 + ny, x1 + nx, y1 + ny, x1 - nx, y1 - ny);
                }
            }

            public void D(int color, int layer, float x, float y, float r, int sides)
            {
                var xy = new float[sides * 2];
                for (int i = 0; i < sides; i++)
                {
                    double a = (i + 0.5) * Math.PI * 2 / sides;
                    xy[i * 2] = x + r * (float)Math.Sin(a); xy[i * 2 + 1] = y + r * (float)Math.Cos(a);
                }
                P(color, layer, xy);
            }

            /// <summary>An arc, angles in degrees anticlockwise from the x axis.</summary>
            public void A(int color, int layer, float x, float y, float r, float width, int steps, float from, float to)
            {
                var xy = new float[(steps + 1) * 2];
                for (int i = 0; i <= steps; i++)
                {
                    double a = (from + (to - from) * i / steps) * Math.PI / 180.0;
                    xy[i * 2] = x + r * (float)Math.Cos(a); xy[i * 2 + 1] = y + r * (float)Math.Sin(a);
                }
                L(color, layer, width, xy);
            }
        }

        /// <summary>
        /// Draws an icon centred on (u, v) of the face, <paramref name="size"/> metres across, standing on
        /// <paramref name="from"/> by <paramref name="proud"/> (up to 1.9 x that for details).
        /// </summary>
        public static void Icon(MeshData m, in Face f, BusinessIcon icon, float u, float v, float size, float from, float proud, int ink, int alt,
                                bool flat = false)
        {
            var p = new Pen { M = m, F = f, U = u, V = v, S = size, Base = from, Proud = proud, Ink = ink, Alt = alt, Flat = flat };
            switch (icon)
            {
                case BusinessIcon.Pretzel:
                    p.A(ink, 0, -0.14f, 0.08f, 0.22f, 0.11f, 7, 20, 290);
                    p.A(ink, 0, 0.14f, 0.08f, 0.22f, 0.11f, 7, -110, 160);
                    p.L(ink, 1, 0.1f, -0.18f, -0.34f, 0.06f, -0.04f);
                    p.L(ink, 1, 0.1f, 0.18f, -0.34f, -0.06f, -0.04f);
                    break;
                case BusinessIcon.Loaf:
                    p.P(ink, 0, -0.44f, -0.22f, -0.46f, 0.04f, -0.26f, 0.24f, 0.26f, 0.24f, 0.46f, 0.04f, 0.44f, -0.22f);
                    for (int i = -1; i <= 1; i++) p.L(alt, 1, 0.07f, i * 0.22f - 0.07f, -0.02f, i * 0.22f + 0.07f, 0.18f);
                    break;
                case BusinessIcon.Cup:
                    p.P(ink, 0, -0.3f, 0.12f, 0.22f, 0.12f, 0.14f, -0.3f, -0.22f, -0.3f);
                    p.A(ink, 0, 0.22f, -0.05f, 0.13f, 0.07f, 5, -90, 90);
                    p.Box(ink, 0, -0.42f, -0.42f, 0.34f, -0.34f);
                    for (int i = -1; i <= 1; i += 2) p.L(alt, 1, 0.055f, i * 0.12f - 0.04f, 0.18f, i * 0.12f + 0.04f, 0.3f, i * 0.12f - 0.04f, 0.44f);
                    break;
                case BusinessIcon.Teapot:
                    p.D(ink, 0, 0f, -0.08f, 0.26f, 9);
                    p.L(ink, 0, 0.1f, 0.2f, -0.08f, 0.42f, 0.16f);
                    p.A(ink, 0, -0.24f, -0.06f, 0.15f, 0.07f, 5, 90, 270);
                    p.Box(ink, 0, -0.14f, 0.17f, 0.14f, 0.24f);
                    p.D(alt, 1, 0f, 0.3f, 0.07f, 6);
                    p.Box(ink, 0, -0.2f, -0.4f, 0.2f, -0.33f);
                    break;
                case BusinessIcon.Cutlery:
                    for (int i = -1; i <= 1; i++) p.Box(ink, 0, -0.22f + i * 0.09f - 0.025f, 0.1f, -0.22f + i * 0.09f + 0.025f, 0.42f);
                    p.Box(ink, 0, -0.33f, 0.04f, -0.11f, 0.13f);
                    p.Box(ink, 0, -0.26f, -0.42f, -0.18f, 0.06f);
                    p.P(ink, 0, 0.16f, -0.02f, 0.16f, 0.42f, 0.32f, 0.3f, 0.3f, -0.02f);
                    p.Box(ink, 0, 0.18f, -0.42f, 0.27f, -0.02f);
                    break;
                case BusinessIcon.Wineglass:
                    p.P(ink, 0, -0.24f, 0.42f, 0.24f, 0.42f, 0.17f, 0.08f, 0f, -0.02f, -0.17f, 0.08f);
                    p.Box(ink, 0, -0.04f, -0.34f, 0.04f, 0f);
                    p.Box(ink, 0, -0.2f, -0.42f, 0.2f, -0.34f);
                    p.P(alt, 1, -0.19f, 0.27f, 0.19f, 0.27f, 0.13f, 0.11f, 0f, 0.04f, -0.13f, 0.11f);
                    break;
                case BusinessIcon.Cart:
                    p.P(ink, 0, -0.26f, 0.2f, 0.42f, 0.2f, 0.32f, -0.14f, -0.18f, -0.14f);
                    p.L(ink, 0, 0.07f, -0.44f, 0.36f, -0.3f, 0.34f, -0.18f, -0.24f, 0.32f, -0.24f);
                    p.D(ink, 0, -0.1f, -0.37f, 0.08f, 7);
                    p.D(ink, 0, 0.24f, -0.37f, 0.08f, 7);
                    p.L(alt, 1, 0.05f, -0.16f, 0.04f, 0.34f, 0.04f);
                    break;
                case BusinessIcon.Apple:
                    p.D(ink, 0, -0.1f, -0.08f, 0.26f, 9);
                    p.D(ink, 0, 0.1f, -0.08f, 0.26f, 9);
                    p.L(ink, 1, 0.06f, 0f, 0.12f, 0.05f, 0.36f);
                    p.P(alt, 1, 0.07f, 0.26f, 0.2f, 0.4f, 0.34f, 0.36f, 0.22f, 0.25f);
                    break;
                case BusinessIcon.Cross:
                    p.Box(Palette.HedgeGreen, 0, -0.14f, -0.42f, 0.14f, 0.42f);
                    p.Box(Palette.HedgeGreen, 0, -0.42f, -0.14f, -0.14f, 0.14f);
                    p.Box(Palette.HedgeGreen, 0, 0.14f, -0.14f, 0.42f, 0.14f);
                    p.Box(Palette.Cream, 1, -0.06f, -0.3f, 0.06f, 0.3f);
                    p.Box(Palette.Cream, 1, -0.3f, -0.06f, 0.3f, 0.06f);
                    break;
                case BusinessIcon.Leaf:
                    p.P(ink, 0, -0.34f, -0.3f, -0.36f, 0.08f, -0.08f, 0.36f, 0.38f, 0.4f, 0.34f, -0.04f, 0.04f, -0.3f);
                    p.L(alt, 1, 0.055f, -0.42f, -0.4f, 0.2f, 0.22f);
                    break;
                case BusinessIcon.Book:
                    p.P(ink, 0, -0.44f, 0.24f, -0.04f, 0.16f, -0.04f, -0.34f, -0.44f, -0.24f);
                    p.P(ink, 0, 0.44f, 0.24f, 0.44f, -0.24f, 0.04f, -0.34f, 0.04f, 0.16f);
                    for (int i = 0; i < 3; i++)
                    {
                        p.L(alt, 1, 0.04f, -0.36f, 0.1f - i * 0.12f, -0.12f, 0.055f - i * 0.12f);
                        p.L(alt, 1, 0.04f, 0.12f, 0.055f - i * 0.12f, 0.36f, 0.1f - i * 0.12f);
                    }
                    break;
                case BusinessIcon.Glasses:
                    p.A(ink, 0, -0.23f, -0.04f, 0.17f, 0.07f, 8, 0, 360);
                    p.A(ink, 0, 0.23f, -0.04f, 0.17f, 0.07f, 8, 0, 360);
                    p.L(ink, 0, 0.06f, -0.08f, 0.02f, 0f, 0.08f, 0.08f, 0.02f);
                    p.L(ink, 0, 0.06f, -0.4f, 0.04f, -0.46f, 0.2f);
                    p.L(ink, 0, 0.06f, 0.4f, 0.04f, 0.46f, 0.2f);
                    break;
                case BusinessIcon.Shirt:
                    p.Box(ink, 0, -0.22f, -0.4f, 0.22f, 0.26f);
                    p.P(ink, 0, -0.22f, 0.3f, -0.46f, 0.1f, -0.36f, -0.04f, -0.22f, 0.08f);
                    p.P(ink, 0, 0.22f, 0.3f, 0.22f, 0.08f, 0.36f, -0.04f, 0.46f, 0.1f);
                    p.P(ink, 0, -0.22f, 0.26f, -0.22f, 0.3f, -0.1f, 0.38f, -0.06f, 0.26f);
                    p.P(ink, 0, 0.22f, 0.26f, 0.06f, 0.26f, 0.1f, 0.38f, 0.22f, 0.3f);
                    for (int i = 0; i < 3; i++) p.D(alt, 1, 0f, 0.12f - i * 0.18f, 0.035f, 5);
                    break;
                case BusinessIcon.Hanger:
                    p.L(ink, 0, 0.08f, -0.44f, -0.22f, 0f, 0.08f, 0.44f, -0.22f, -0.44f, -0.22f);
                    p.L(ink, 0, 0.065f, 0f, 0.08f, 0f, 0.2f);
                    p.A(ink, 0, 0f, 0.3f, 0.1f, 0.065f, 5, -90, 180);
                    break;
                case BusinessIcon.Shoe:
                    p.P(ink, 0, -0.42f, -0.14f, -0.42f, 0.24f, -0.18f, 0.24f, -0.06f, -0.14f);
                    p.P(ink, 0, -0.1f, -0.14f, -0.16f, 0.1f, 0.06f, 0.06f, 0.42f, -0.06f, 0.44f, -0.14f);
                    p.Box(alt, 1, -0.44f, -0.26f, 0.46f, -0.16f);
                    break;
                case BusinessIcon.Screen:
                    p.Box(ink, 0, -0.44f, -0.16f, 0.44f, 0.38f);
                    p.Box(alt, 1, -0.36f, -0.08f, 0.36f, 0.3f);
                    p.Box(ink, 0, -0.07f, -0.3f, 0.07f, -0.16f);
                    p.Box(ink, 0, -0.24f, -0.38f, 0.24f, -0.3f);
                    break;
                case BusinessIcon.Plug:
                    p.P(ink, 0, 0.14f, 0.44f, -0.26f, -0.06f, -0.02f, -0.04f);
                    p.P(ink, 0, -0.14f, -0.44f, 0.26f, 0.06f, 0.02f, 0.04f);
                    break;
                case BusinessIcon.Blocks:
                    p.Box(ink, 0, -0.4f, -0.4f, -0.02f, -0.02f);
                    p.Box(alt, 0, 0.02f, -0.4f, 0.4f, -0.02f);
                    p.Box(Palette.BrickRed, 1, -0.2f, 0.02f, 0.18f, 0.4f);
                    break;
                case BusinessIcon.Balloon:
                    p.D(ink, 0, -0.08f, 0.14f, 0.26f, 9);
                    p.D(alt, 1, 0.2f, 0.06f, 0.17f, 8);
                    p.L(ink, 0, 0.035f, -0.08f, -0.12f, -0.02f, -0.26f, -0.1f, -0.44f);
                    p.L(ink, 0, 0.035f, 0.2f, -0.11f, -0.02f, -0.26f);
                    break;
                case BusinessIcon.Scissors:
                    p.L(ink, 0, 0.08f, -0.2f, -0.18f, 0.34f, 0.4f);
                    p.L(ink, 1, 0.08f, 0.2f, -0.18f, -0.34f, 0.4f);
                    p.A(ink, 0, -0.27f, -0.29f, 0.13f, 0.075f, 7, 0, 360);
                    p.A(ink, 0, 0.27f, -0.29f, 0.13f, 0.075f, 7, 0, 360);
                    break;
                case BusinessIcon.Comb:
                    p.Box(ink, 0, -0.44f, 0.04f, 0.44f, 0.24f);
                    for (int i = 0; i < 6; i++) p.Box(ink, 0, -0.42f + i * 0.16f, -0.28f, -0.36f + i * 0.16f, 0.04f);
                    break;
                case BusinessIcon.Bed:
                    p.Box(ink, 0, -0.44f, -0.36f, -0.34f, 0.24f);
                    p.Box(ink, 0, -0.34f, -0.18f, 0.44f, 0.02f);
                    p.Box(ink, 0, 0.36f, -0.36f, 0.44f, -0.18f);
                    p.Box(alt, 1, -0.3f, 0.02f, -0.08f, 0.16f);
                    p.P(ink, 0, -0.04f, 0.02f, -0.04f, 0.16f, 0.36f, 0.12f, 0.44f, 0.02f);
                    break;
                case BusinessIcon.Moon:
                    p.A(ink, 0, 0.04f, 0f, 0.3f, 0.14f, 6, 70, 290);
                    p.D(alt, 1, 0.3f, 0.26f, 0.06f, 5);
                    p.D(alt, 1, 0.22f, -0.04f, 0.04f, 5);
                    break;
                case BusinessIcon.Film:
                    p.D(ink, 0, -0.06f, 0.04f, 0.34f, 10);
                    for (int i = 0; i < 5; i++)
                    {
                        double a = i * Math.PI * 2 / 5;
                        p.D(alt, 1, -0.06f + 0.19f * (float)Math.Sin(a), 0.04f + 0.19f * (float)Math.Cos(a), 0.08f, 6);
                    }
                    p.L(ink, 0, 0.08f, -0.06f, -0.34f, 0.44f, -0.34f);
                    break;
                case BusinessIcon.Note:
                    p.D(ink, 0, -0.22f, -0.28f, 0.13f, 8);
                    p.D(ink, 0, 0.24f, -0.2f, 0.13f, 8);
                    p.Box(ink, 0, -0.15f, -0.28f, -0.09f, 0.3f);
                    p.Box(ink, 0, 0.31f, -0.2f, 0.37f, 0.38f);
                    p.P(ink, 1, -0.15f, 0.2f, -0.15f, 0.34f, 0.37f, 0.42f, 0.37f, 0.28f);
                    break;
                case BusinessIcon.Record:
                    p.D(ink, 0, 0f, 0f, 0.42f, 12);
                    p.D(alt, 1, 0f, 0f, 0.17f, 9);
                    p.D(ink, 2, 0f, 0f, 0.05f, 4);
                    break;
                case BusinessIcon.Chair:
                    p.Box(ink, 0, -0.26f, -0.42f, -0.17f, 0.42f);
                    p.Box(ink, 0, -0.17f, -0.1f, 0.3f, 0.01f);
                    p.Box(ink, 0, 0.2f, -0.42f, 0.29f, -0.1f);
                    p.Box(ink, 0, -0.17f, 0.18f, 0.02f, 0.27f);
                    break;
                case BusinessIcon.Lamp:
                    p.P(ink, 0, -0.14f, 0.4f, 0.14f, 0.4f, 0.34f, 0.02f, -0.34f, 0.02f);
                    p.Box(ink, 0, -0.035f, -0.34f, 0.035f, 0.02f);
                    p.Box(ink, 0, -0.2f, -0.43f, 0.2f, -0.34f);
                    p.D(alt, 1, 0f, -0.08f, 0.07f, 6);
                    break;
                case BusinessIcon.Flower:
                    for (int i = 0; i < 5; i++)
                    {
                        double a = i * Math.PI * 2 / 5;
                        p.D(ink, 0, 0.17f * (float)Math.Sin(a), 0.12f + 0.17f * (float)Math.Cos(a), 0.12f, 6);
                    }
                    p.D(alt, 1, 0f, 0.12f, 0.1f, 7);
                    p.L(ink, 0, 0.06f, 0f, -0.14f, 0f, -0.44f);
                    p.P(ink, 0, 0.02f, -0.34f, 0.12f, -0.2f, 0.26f, -0.22f, 0.16f, -0.33f);
                    break;
                case BusinessIcon.Key:
                    p.A(ink, 0, -0.22f, 0f, 0.16f, 0.1f, 8, 0, 360);
                    p.Box(ink, 0, -0.08f, -0.05f, 0.44f, 0.05f);
                    p.Box(ink, 0, 0.26f, -0.22f, 0.32f, -0.05f);
                    p.Box(ink, 0, 0.37f, -0.18f, 0.44f, -0.05f);
                    break;
                case BusinessIcon.Envelope:
                    p.Box(ink, 0, -0.44f, -0.28f, 0.44f, 0.28f);
                    p.L(alt, 1, 0.06f, -0.4f, 0.24f, 0f, -0.04f, 0.4f, 0.24f);
                    break;
                case BusinessIcon.Drop:
                    p.D(ink, 0, 0f, -0.14f, 0.27f, 10);
                    p.P(ink, 0, -0.24f, -0.02f, 0f, 0.44f, 0.24f, -0.02f);
                    p.A(alt, 1, 0f, -0.14f, 0.16f, 0.05f, 4, 190, 270);
                    break;
                case BusinessIcon.Cleaver:
                    p.P(ink, 0, -0.42f, -0.06f, -0.42f, 0.34f, 0.14f, 0.34f, 0.14f, -0.06f);
                    p.L(alt, 1, 0.12f, 0.12f, 0.2f, 0.44f, -0.3f);
                    p.D(alt, 1, -0.3f, 0.22f, 0.05f, 5);
                    break;
                case BusinessIcon.Icecream:
                    p.P(ink, 0, -0.2f, 0f, 0.2f, 0f, 0f, -0.44f);
                    p.D(alt, 1, -0.1f, 0.1f, 0.15f, 7);
                    p.D(alt, 1, 0.1f, 0.1f, 0.15f, 7);
                    p.D(ink, 0, 0f, 0.27f, 0.15f, 7);
                    break;
                case BusinessIcon.Star:
                    for (int i = 0; i < 5; i++)
                    {
                        double a = i * Math.PI * 2 / 5, l = a - Math.PI / 5, r = a + Math.PI / 5;
                        p.P(ink, 0, 0f, 0f, 0.18f * (float)Math.Sin(l), 0.18f * (float)Math.Cos(l),
                            0.46f * (float)Math.Sin(a), 0.46f * (float)Math.Cos(a), 0.18f * (float)Math.Sin(r), 0.18f * (float)Math.Cos(r));
                    }
                    break;
                case BusinessIcon.Gear:
                    p.A(ink, 0, 0f, 0f, 0.24f, 0.13f, 10, 0, 360);
                    for (int i = 0; i < 6; i++)
                    {
                        double a = i * Math.PI / 3;
                        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                        p.L(ink, 1, 0.12f, 0.29f * c, 0.29f * s, 0.4f * c, 0.4f * s);
                    }
                    break;
                case BusinessIcon.Chimney:
                    p.Box(ink, 0, -0.44f, -0.42f, 0.44f, -0.1f);
                    p.P(ink, 0, 0.16f, -0.1f, 0.2f, 0.26f, 0.34f, 0.26f, 0.38f, -0.1f);
                    p.P(ink, 0, -0.44f, -0.1f, -0.14f, 0.1f, -0.14f, -0.1f);
                    p.P(ink, 0, -0.14f, -0.1f, 0.14f, 0.1f, 0.14f, -0.1f);
                    p.D(alt, 1, 0.2f, 0.36f, 0.08f, 6);
                    p.D(alt, 1, 0.05f, 0.4f, 0.06f, 6);
                    break;
                case BusinessIcon.Diamond:
                    p.P(ink, 0, -0.42f, 0f, 0f, 0.42f, 0.42f, 0f, 0f, -0.42f);
                    p.P(alt, 1, -0.2f, 0f, 0f, 0.2f, 0.2f, 0f, 0f, -0.2f);
                    break;
                case BusinessIcon.Clock:
                    p.D(ink, 0, 0f, 0f, 0.43f, 12);
                    p.D(alt, 1, 0f, 0f, 0.32f, 12);
                    p.L(ink, 2, 0.055f, 0f, 0.24f, 0f, 0f, 0.18f, -0.08f);
                    break;
                default:    // bars
                    p.Box(ink, 0, -0.4f, -0.4f, -0.2f, -0.02f);
                    p.Box(alt, 0, -0.1f, -0.4f, 0.1f, 0.18f);
                    p.Box(ink, 0, 0.2f, -0.4f, 0.4f, 0.42f);
                    break;
            }
        }
    }
}
