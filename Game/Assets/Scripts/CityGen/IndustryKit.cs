using System;

namespace TerribleTransit.CityGen
{
    /// <summary>Solids the industrial builders share. Every face is oriented from an outward hint, so none can face in.</summary>
    public static partial class Industry
    {
        static P3 V(float x, float y, float z) => new P3(x, y, z);

        static void Face4(MeshData m, P3 a, P3 b, P3 c, P3 d, P3 outward, int color, int surface)
        {
            var n = P3.Cross(c - a, d - b);
            if (P3.Dot(n, outward) >= 0) m.Quad(a, b, c, d, color, surface);
            else m.Quad(a, d, c, b, color, surface);
        }

        static void Face3(MeshData m, P3 a, P3 b, P3 c, P3 outward, int color, int surface)
        {
            if (P3.Dot(P3.Cross(b - a, c - a), outward) >= 0) m.Tri(a, b, c, color, surface);
            else m.Tri(a, c, b, color, surface);
        }

        /// <summary>A box by its extents; no bottom face.</summary>
        static void Bx(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int color, int surface, bool top = true) =>
            m.Box((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f, x1 - x0, y1 - y0, z1 - z0, color, surface, top);

        /// <summary>A box that is seen from below as well (decks, canopies, pipes, vehicle bodies).</summary>
        static void Solid(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int color, int surface)
        {
            Bx(m, x0, y0, z0, x1, y1, z1, color, surface);
            m.Quad(V(x0, y0, z0), V(x1, y0, z0), V(x1, y0, z1), V(x0, y0, z1), color, surface);
        }

        /// <summary>A round bar or pipe between any two points.</summary>
        static void Rod(MeshData m, P3 a, P3 b, float radius, int sides, int color, int surface, bool caps = false)
        {
            var axis = (b - a).Normalized;
            var u = P3.Cross(axis, Math.Abs(axis.Y) > 0.99f ? V(1, 0, 0) : V(0, 1, 0)).Normalized;
            var w = P3.Cross(u, axis);
            // Four sides are turned so that a beam shows flat faces up, down and sideways.
            double phase = Math.PI / sides;
            for (int i = 0; i < sides; i++)
            {
                double a0 = i * Math.PI * 2 / sides + phase, a1 = (i + 1) * Math.PI * 2 / sides + phase;
                var r0 = u * (radius * (float)Math.Cos(a0)) + w * (radius * (float)Math.Sin(a0));
                var r1 = u * (radius * (float)Math.Cos(a1)) + w * (radius * (float)Math.Sin(a1));
                Face4(m, a + r0, a + r1, b + r1, b + r0, r0 + r1, color, surface);
                if (!caps) continue;
                Face3(m, a, a + r0, a + r1, axis * -1f, color, surface);
                Face3(m, b, b + r0, b + r1, axis, color, surface);
            }
        }

        /// <summary>A square section member of side <paramref name="t"/>.</summary>
        static void Beam(MeshData m, P3 a, P3 b, float t, int color, int surface = CityGen.Surface.Metal) =>
            Rod(m, a, b, t * 0.707f, 4, color, surface);

        /// <summary>A vertical cylinder or cone.</summary>
        static void Cyl(MeshData m, float cx, float y0, float cz, float r0, float r1, float h, int sides, int color, int surface, bool cap = true) =>
            m.Prism(cx, y0, cz, r0, r1, h, sides, color, surface, cap);

        /// <summary>A walkway ring around a shaft: top, underside and rim.</summary>
        static void Ring(MeshData m, float cx, float y, float cz, float inner, float outer, int sides, int color, int surface)
        {
            for (int i = 0; i < sides; i++)
            {
                double a0 = (i + 0.5) * Math.PI * 2 / sides, a1 = (i + 1.5) * Math.PI * 2 / sides;
                P3 d0 = V((float)Math.Sin(a0), 0, (float)Math.Cos(a0)), d1 = V((float)Math.Sin(a1), 0, (float)Math.Cos(a1));
                P3 c = V(cx, y, cz), lift = V(0, 0.18f, 0);
                Face4(m, c + d0 * inner + lift, c + d0 * outer + lift, c + d1 * outer + lift, c + d1 * inner + lift, V(0, 1, 0), color, surface);
                Face4(m, c + d0 * inner, c + d0 * outer, c + d1 * outer, c + d1 * inner, V(0, -1, 0), color, surface);
                Face4(m, c + d0 * outer, c + d1 * outer, c + d1 * outer + lift, c + d0 * outer + lift, d0 + d1, color, surface);
            }
        }

        /// <summary>A handrail around a ring: posts and a top rail.</summary>
        static void RailRing(MeshData m, float cx, float y, float cz, float radius, int sides, int color)
        {
            for (int i = 0; i < sides; i++)
            {
                double a0 = (i + 0.5) * Math.PI * 2 / sides, a1 = (i + 1.5) * Math.PI * 2 / sides;
                P3 p = V(cx + radius * (float)Math.Sin(a0), y, cz + radius * (float)Math.Cos(a0));
                P3 q = V(cx + radius * (float)Math.Sin(a1), y, cz + radius * (float)Math.Cos(a1));
                Rod(m, p + V(0, 1f, 0), q + V(0, 1f, 0), 0.05f, 3, color, CityGen.Surface.Metal);
                Rod(m, p, p + V(0, 1f, 0), 0.05f, 3, color, CityGen.Surface.Metal);
            }
        }

        /// <summary>
        /// A roof that is one profile (s across, y up) swept from t0 to t1, with the gable ends filled down to the eaves.
        /// With <paramref name="acrossZ"/> the profile runs along z and the ridge along x; otherwise the other way round.
        /// The profile must run towards increasing s and start and end at the eaves.
        /// </summary>
        static void Profile(MeshData m, float[] s, float[] y, int count, bool acrossZ, float t0, float t1, float eaves,
                            int roof, int wall, int wallSurface, bool cap0, bool cap1, int steep = -1, int steepSurface = CityGen.Surface.Lamp)
        {
            P3 At(float across, float up, float along) => acrossZ ? V(along, up, across) : V(across, up, along);
            P3 length = At(0, 0, 1);
            for (int i = 0; i + 1 < count; i++)
            {
                float ds = s[i + 1] - s[i], dy = y[i + 1] - y[i];
                bool glazed = steep >= 0 && Math.Abs(dy) > Math.Abs(ds) * 1.6f;
                Face4(m, At(s[i], y[i], t0), At(s[i], y[i], t1), At(s[i + 1], y[i + 1], t1), At(s[i + 1], y[i + 1], t0),
                      At(-dy, ds, 0), glazed ? steep : roof, glazed ? steepSurface : CityGen.Surface.Plastic);
                if (ds < 0.01f) continue;
                if (y[i] - eaves < 0.01f && y[i + 1] - eaves < 0.01f) continue;
                for (int end = 0; end < 2; end++)
                {
                    if (end == 0 ? !cap0 : !cap1) continue;
                    float t = end == 0 ? t0 : t1;
                    var outward = length * (end == 0 ? -1f : 1f);
                    P3 a = At(s[i], eaves, t), b = At(s[i], y[i], t), c = At(s[i + 1], y[i + 1], t), d = At(s[i + 1], eaves, t);
                    if (y[i] - eaves < 0.01f) Face3(m, a, c, d, outward, wall, wallSurface);
                    else if (y[i + 1] - eaves < 0.01f) Face3(m, a, b, d, outward, wall, wallSurface);
                    else Face4(m, a, b, c, d, outward, wall, wallSurface);
                }
            }
        }

        /// <summary>The underside of the same roof, for sheds that are open to the eye.</summary>
        static void ProfileUnder(MeshData m, float[] s, float[] y, int count, bool acrossZ, float t0, float t1, int color, int surface)
        {
            P3 At(float across, float up, float along) => acrossZ ? V(along, up, across) : V(across, up, along);
            for (int i = 0; i + 1 < count; i++)
            {
                float ds = s[i + 1] - s[i], dy = y[i + 1] - y[i];
                Face4(m, At(s[i], y[i], t0), At(s[i], y[i], t1), At(s[i + 1], y[i + 1], t1), At(s[i + 1], y[i + 1], t0),
                      At(dy, -ds, 0), color, surface);
            }
        }

        static void Wheel(MeshData m, float x, float y, float z, float radius, float width, bool axleAlongX)
        {
            var half = axleAlongX ? V(width * 0.5f, 0, 0) : V(0, 0, width * 0.5f);
            Rod(m, V(x, y, z) - half, V(x, y, z) + half, radius, 8, Palette.Charcoal, CityGen.Surface.Rubber, true);
        }

        static int Pick(ref CityRandom random, params int[] items) => random.Pick(items);
    }
}
