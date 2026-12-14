using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The parts the monuments are put together from. All coordinates are local to the mesh's current frame.
    /// Rings run in the same order as <see cref="MeshData.Prism"/> (angle from +z toward +x), so that
    /// <see cref="MoLoft"/> from a lower ring to an upper one faces outward.
    /// </summary>
    public static partial class Arch
    {
        const int MoGlass = Palette.GlassDeep, MoSkyGlass = Palette.GlassSky;

        static float MoMin(float a, float b) => a < b ? a : b;
        static float MoMax(float a, float b) => a > b ? a : b;
        static float MoClamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        static int MoCount(float length, float spacing, int lo, int hi) => Math.Max(lo, Math.Min(hi, (int)(length / spacing)));

        static void MoBox(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int color, int surface = Surface.Stone, bool top = true)
        {
            if (x1 - x0 < 0.02f || y1 - y0 < 0.02f || z1 - z0 < 0.02f) return;
            m.Box((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f, x1 - x0, y1 - y0, z1 - z0, color, surface, top);
        }

        /// <summary>A box that also has an underside (canopies, bridges, cantilevers).</summary>
        static void MoSlab(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int color, int surface = Surface.Stone)
        {
            MoBox(m, x0, y0, z0, x1, y1, z1, color, surface);
            m.Quad(new P3(x0, y0, z0), new P3(x1, y0, z0), new P3(x1, y0, z1), new P3(x0, y0, z1), color, surface);
        }

        static Face MoFront(float x0, float z, float length) => new Face(new P3(x0, 0f, z), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), length);
        static Face MoBack(float x1, float z, float length) => new Face(new P3(x1, 0f, z), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), length);
        static Face MoRight(float x, float z0, float length) => new Face(new P3(x, 0f, z0), new P3(0f, 0f, 1f), new P3(1f, 0f, 0f), length);
        static Face MoLeft(float x, float z1, float length) => new Face(new P3(x, 0f, z1), new P3(0f, 0f, -1f), new P3(-1f, 0f, 0f), length);

        // ------------------------------------------------------------ rings

        static P3[] MoRing(float cx, float cz, float rx, float rz, int n, float power = 2f, float phase = 0.5f)
        {
            var ring = new P3[n];
            for (int i = 0; i < n; i++)
            {
                double a = (i + phase) * Math.PI * 2.0 / n;
                double sx = Math.Sin(a), sz = Math.Cos(a);
                if (power != 2f)
                {
                    sx = Math.Sign(sx) * Math.Pow(Math.Abs(sx), 2.0 / power);
                    sz = Math.Sign(sz) * Math.Pow(Math.Abs(sz), 2.0 / power);
                }
                ring[i] = new P3(cx + (float)sx * rx, 0f, cz + (float)sz * rz);
            }
            return ring;
        }

        static P3 MoAt(P3 p, float y) => new P3(p.X, y, p.Z);

        /// <summary>
        /// The band between two rings. Lower to upper faces outward; a wider ring to a narrower one faces up; the reverse
        /// of either faces the other way.
        /// </summary>
        static void MoLoft(MeshData m, P3[] a, float ya, P3[] b, float yb, int color, int surface)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                m.Quad(MoAt(a[i], ya), MoAt(a[j], ya), MoAt(b[j], yb), MoAt(b[i], yb), color, surface);
            }
        }

        /// <summary>The wall between two neighbouring points of a ring, running left to right as seen from outside.</summary>
        static Face MoRingFace(P3[] ring, int i)
        {
            P3 a = ring[(i + 1) % ring.Length], b = ring[i];
            var run = new P3(b.X - a.X, 0f, b.Z - a.Z);
            float length = (float)Math.Sqrt(P3.Dot(run, run));
            var along = run * (1f / length);
            return new Face(a, along, new P3(along.Z, 0f, -along.X), length);
        }

        /// <summary>A ring drawn together to a point: a cone, spire or flat cap.</summary>
        static void MoCone(MeshData m, P3[] a, float ya, float cx, float cz, float yTip, int color, int surface)
        {
            var tip = new P3(cx, yTip, cz);
            for (int i = 0; i < a.Length; i++) m.Tri(MoAt(a[i], ya), MoAt(a[(i + 1) % a.Length], ya), tip, color, surface);
        }

        /// <summary>A turned solid: pairs of radius and height from the bottom up. A final radius of 0 closes it.</summary>
        static void MoRevolve(MeshData m, float cx, float cz, int sides, int color, int surface, params float[] profile)
        {
            for (int k = 0; k + 3 < profile.Length; k += 2)
            {
                float r0 = profile[k], y0 = profile[k + 1], r1 = profile[k + 2], y1 = profile[k + 3];
                if (r1 > 0.001f && r0 > 0.001f) MoLoft(m, MoRing(cx, cz, r0, r0, sides), y0, MoRing(cx, cz, r1, r1, sides), y1, color, surface);
                else if (r0 > 0.001f) MoCone(m, MoRing(cx, cz, r0, r0, sides), y0, cx, cz, y1, color, surface);
            }
        }

        /// <summary>A round or polygonal stage with its flat top.</summary>
        static void MoDrum(MeshData m, float cx, float cz, float y0, float y1, float r, int sides, int color, int surface) =>
            m.Prism(cx, y0, cz, r, r, y1 - y0, sides, color, surface, true);

        static void MoDome(MeshData m, float cx, float cz, float y0, float y1, float r, int sides, int rings, int color, int surface = Surface.Metal) =>
            m.Dome(cx, y0, cz, r, y1 - y0, sides, rings, color, surface);

        /// <summary>Raised ribs running up a dome of the same radius and height.</summary>
        static void MoRibs(MeshData m, float cx, float cz, float y0, float y1, float r, int ribs, int steps, float width, int color)
        {
            for (int k = 0; k < ribs; k++)
            {
                double a = (k + 0.5) * Math.PI * 2.0 / ribs;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                for (int i = 0; i < steps; i++)
                {
                    double t0 = i * Math.PI * 0.5 / steps, t1 = (i + 1) * Math.PI * 0.5 / steps;
                    float r0 = (float)Math.Cos(t0) * r + 0.07f, r1 = (float)Math.Cos(t1) * r + 0.07f;
                    float v0 = y0 + (y1 - y0) * (float)Math.Sin(t0) + 0.05f, v1 = y0 + (y1 - y0) * (float)Math.Sin(t1) + 0.05f;
                    var p0 = new P3(cx + sx * r0, v0, cz + sz * r0); var p1 = new P3(cx + sx * r1, v1, cz + sz * r1);
                    var side = new P3(sz, 0f, -sx) * (width * 0.5f);
                    m.Quad(p0 - side, p0 + side, p1 + side, p1 - side, color, Surface.Metal);
                }
            }
        }

        /// <summary>A small pinnacle or turret cap: a four-sided spike on a square.</summary>
        static void MoSpike(MeshData m, float cx, float y, float cz, float half, float height, int color)
        {
            var tip = new P3(cx, y + height, cz);
            P3 a = new P3(cx - half, y, cz - half), b = new P3(cx + half, y, cz - half), c = new P3(cx + half, y, cz + half), e = new P3(cx - half, y, cz + half);
            m.Tri(a, tip, b, color, Surface.Metal); m.Tri(b, tip, c, color, Surface.Metal);
            m.Tri(c, tip, e, color, Surface.Metal); m.Tri(e, tip, a, color, Surface.Metal);
            m.Quad(a, b, c, e, color, Surface.Metal);   // the underside, seen from the pavement
        }

        static void MoFinial(MeshData m, float cx, float y0, float cz, float y1, int color)
        {
            float h = y1 - y0;
            if (h < 0.1f) return;
            float r = MoMin(0.45f, h * 0.18f);
            m.Prism(cx, y0, cz, r * 0.3f, r * 0.2f, h * 0.55f, 4, color, Surface.Metal, false);
            m.Prism(cx, y0 + h * 0.45f, cz, r * 0.2f, r, h * 0.12f, 6, color, Surface.Metal, false);
            m.Prism(cx, y0 + h * 0.57f, cz, r, 0f, h * 0.43f, 6, color, Surface.Metal, false);
        }

        // ------------------------------------------------------------ classical parts

        static void MoColumn(MeshData m, float x, float z, float y0, float y1, float r, int color, int sides = 8)
        {
            float h = y1 - y0, cap = MoMin(r * 0.9f, h * 0.08f);
            m.Box(x, y0, z, r * 2.6f, cap, r * 2.6f, color, Surface.Stone);
            m.Prism(x, y0 + cap, z, r, r * 0.84f, h - cap * 2f, sides, color, Surface.Stone, false);
            MoSlab(m, x - r * 1.35f, y1 - cap, z - r * 1.35f, x + r * 1.35f, y1, z + r * 1.35f, color);
        }

        /// <summary>Stacked steps rising toward +z; the first tread starts at zFront and the last ends at zFront + steps x run.</summary>
        static void MoStairs(MeshData m, float cx, float zFront, float width, int steps, float rise, float run, int color)
        {
            for (int i = 0; i < steps; i++)
                MoBox(m, cx - width * 0.5f, i == 0 ? -0.3f : i * rise, zFront + i * run, cx + width * 0.5f, (i + 1) * rise, zFront + steps * run, color);
        }

        /// <summary>A gable end standing on y0 with a raking cornice, its roof running back by depth.</summary>
        static void MoPediment(MeshData m, float cx, float zFront, float y0, float width, float rise, float depth, int wall, int roof, int trim)
        {
            P3 a = new P3(cx - width * 0.5f, y0, zFront), b = new P3(cx + width * 0.5f, y0, zFront), c = new P3(cx, y0 + rise, zFront);
            var back = new P3(0f, 0f, depth);
            m.Tri(a, c, b, wall, Surface.Stone);
            m.Tri(a + back, b + back, c + back, wall, Surface.Stone);
            m.Quad(a, a + back, c + back, c, roof, Surface.Plastic);
            m.Quad(c, c + back, b + back, b, roof, Surface.Plastic);
            var f = MoFront(cx - width * 0.5f, zFront, width);
            MoStroke(m, f, 0f, y0 + 0.1f, width * 0.5f, y0 + rise + 0.05f, 0.34f, trim, 0.12f);
            MoStroke(m, f, width * 0.5f, y0 + rise + 0.05f, width, y0 + 0.1f, 0.34f, trim, 0.12f);
            MoStroke(m, f, 0f, y0 + 0.1f, width, y0 + 0.1f, 0.34f, trim, 0.14f);
        }

        /// <summary>A balustrade along a face: rail, and balusters where it is seen close.</summary>
        static void MoBalustrade(MeshData m, in Face f, float u0, float u1, float y, float height, int color, bool near)
        {
            if (u1 - u0 < 0.3f) return;
            if (!near) { m.Panel(f, u0, y, u1, y + height, color, Surface.Stone, 0f); return; }
            m.Ledge(f, u0, y + height - 0.18f, u1, y + height, 0.2f, color, Surface.Stone);
            int n = MoCount(u1 - u0, 0.75f, 1, 60);
            for (int i = 0; i <= n; i++)
            {
                float u = u0 + (u1 - u0) * i / n;
                m.Panel(f, MoMax(u0, u - 0.11f), y, MoMin(u1, u + 0.11f), y + height - 0.18f, color, Surface.Stone, 0.1f);
            }
        }

        /// <summary>A flat straight bar on a wall from one point to another: tracery, mullions, rakes, clock hands.</summary>
        static void MoStroke(MeshData m, in Face f, float u0, float v0, float u1, float v1, float width, int color, float proud, int surface = Surface.Stone)
        {
            float du = u1 - u0, dv = v1 - v0, l = (float)Math.Sqrt(du * du + dv * dv);
            if (l < 0.05f) return;
            float nu = -dv / l * width * 0.5f, nv = du / l * width * 0.5f;
            m.Quad(f.At(u0 - nu, v0 - nv, proud), f.At(u0 + nu, v0 + nv, proud), f.At(u1 + nu, v1 + nv, proud), f.At(u1 - nu, v1 - nv, proud), color, surface);
        }

        static void MoDisc(MeshData m, in Face f, float u, float v, float r, int sides, int color, int surface, float proud)
        {
            for (int i = 0; i < sides; i++)
            {
                double a = i * Math.PI * 2.0 / sides, b = (i + 1) * Math.PI * 2.0 / sides;
                m.Tri(f.At(u, v, proud), f.At(u - (float)Math.Cos(a) * r, v + (float)Math.Sin(a) * r, proud),
                    f.At(u - (float)Math.Cos(b) * r, v + (float)Math.Sin(b) * r, proud), color, surface);
            }
        }

        static void MoClock(MeshData m, in Face f, float u, float v, float r, bool near, float proud = 0.1f)
        {
            MoDisc(m, f, u, v, r, near ? 16 : 8, Palette.Bronze, Surface.Metal, proud);
            MoDisc(m, f, u, v, r * 0.82f, near ? 16 : 8, Palette.Cream, Surface.Lamp, proud + 0.04f);
            MoStroke(m, f, u, v, u, v + r * 0.68f, r * 0.11f, Palette.Charcoal, proud + 0.08f, Surface.Matte);
            MoStroke(m, f, u, v, u + r * 0.45f, v - r * 0.12f, r * 0.14f, Palette.Charcoal, proud + 0.09f, Surface.Matte);
            if (!near) return;
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6.0;
                float su = (float)Math.Sin(a), sv = (float)Math.Cos(a);
                MoStroke(m, f, u + su * r * 0.66f, v + sv * r * 0.66f, u + su * r * 0.79f, v + sv * r * 0.79f, r * 0.08f, Palette.Charcoal, proud + 0.07f, Surface.Matte);
            }
        }

        /// <summary>A lantern on a post, as tall as top.</summary>
        static void MoLampPost(MeshData m, float x, float y, float z, float height)
        {
            m.Prism(x, y, z, 0.16f, 0.09f, height - 0.55f, 5, Palette.Charcoal, Surface.Metal, false);
            m.Box(x, y + height - 0.55f, z, 0.36f, 0.4f, 0.36f, Palette.WarmGlow, Surface.Lamp, false);
            MoSpike(m, x, y + height - 0.15f, z, 0.28f, 0.3f, Palette.CopperPatina);
        }

        /// <summary>A stylised standing figure with one arm raised.</summary>
        static void MoFigure(MeshData m, float x, float y, float z, float height, int color)
        {
            float u = height / 6f;
            m.Prism(x, y, z, u * 0.95f, u * 0.5f, u * 3.2f, 6, color, Surface.Metal, false);
            m.Prism(x, y + u * 3.2f, z, u * 0.5f, u * 0.72f, u * 1.2f, 6, color, Surface.Metal, true);
            m.Prism(x, y + u * 4.45f, z, u * 0.34f, u * 0.34f, u * 0.7f, 6, color, Surface.Metal, true);
            MoBox(m, x + u * 0.55f, y + u * 4f, z - u * 0.15f, x + u * 0.85f, y + u * 5.7f, z + u * 0.15f, color, Surface.Metal);
            MoSpike(m, x + u * 0.7f, y + u * 5.7f, z, u * 0.24f, u * 0.3f, Palette.WarmGlow);
        }

        // ------------------------------------------------------------ openings with real depth

        const int MoFlat = 0, MoRound = 1, MoPointedArch = 2;

        /// <summary>One hole in a facade slab: centre and half width along the wall, sill, springing and arch rise.</summary>
        readonly struct MoHole
        {
            public readonly float U, Half, Sill, Spring, Rise; public readonly int Shape;
            public MoHole(float u, float half, float sill, float spring, float rise, int shape = MoRound)
            {
                U = u; Half = half; Sill = sill; Spring = spring; Shape = shape; Rise = shape == MoFlat ? 0f : rise;
            }
        }

        static float MoCurve(in MoHole h, float t)
        {
            // t runs 0..1 across the opening.
            float x = Math.Abs(t * 2f - 1f);
            if (h.Shape == MoRound) return h.Spring + h.Rise * (float)Math.Sqrt(Math.Max(0f, 1f - x * x));
            if (h.Shape == MoPointedArch) return h.Spring + h.Rise * (float)(Math.Sqrt(Math.Max(0f, 4f - (1f + x) * (1f + x))) / Math.Sqrt(3.0));
            return h.Spring;
        }

        /// <summary>Position across the opening of sample i of seg, packed toward the jambs where the curve turns fastest.</summary>
        static float MoSample(int i, int seg) => i == seg ? 1f : i == 0 ? 0f : (float)(0.5 - 0.5 * Math.Cos(Math.PI * i / seg));

        /// <summary>The flat filling of an arched opening, facing out, at a depth (positive) behind the face.</summary>
        static void MoFill(MeshData m, in Face f, in MoHole h, float depth, int color, int surface, int seg)
        {
            float u0 = h.U - h.Half, u1 = h.U + h.Half, o = -depth;
            if (h.Spring - h.Sill > 0.02f) m.Quad(f.At(u0, h.Sill, o), f.At(u0, h.Spring, o), f.At(u1, h.Spring, o), f.At(u1, h.Sill, o), color, surface);
            if (h.Shape == MoFlat || h.Rise < 0.02f) return;
            for (int i = 0; i < seg; i++)
            {
                float ta = MoSample(i, seg), tb = MoSample(i + 1, seg);
                m.Tri(f.At(h.U, h.Spring, o), f.At(u0 + ta * 2f * h.Half, MoCurve(h, ta), o), f.At(u0 + tb * 2f * h.Half, MoCurve(h, tb), o), color, surface);
            }
        }

        /// <summary>A band of the given width following the arch and jambs of an opening, standing proud of the wall.</summary>
        static void MoArchivolt(MeshData m, in Face f, in MoHole h, float width, float proud, int color, int seg)
        {
            MoStroke(m, f, h.U - h.Half - width * 0.5f, h.Sill, h.U - h.Half - width * 0.5f, h.Spring, width, color, proud);
            MoStroke(m, f, h.U + h.Half + width * 0.5f, h.Spring, h.U + h.Half + width * 0.5f, h.Sill, width, color, proud);
            if (h.Shape == MoFlat) { MoStroke(m, f, h.U - h.Half - width, h.Spring + width * 0.5f, h.U + h.Half + width, h.Spring + width * 0.5f, width, color, proud); return; }
            var outer = new MoHole(h.U, h.Half + width, h.Sill, h.Spring, h.Rise + width, h.Shape);
            for (int i = 0; i < seg; i++)
            {
                float ta = MoSample(i, seg), tb = MoSample(i + 1, seg);
                float ia = h.U - h.Half + ta * 2f * h.Half, ib = h.U - h.Half + tb * 2f * h.Half;
                float oa = outer.U - outer.Half + ta * 2f * outer.Half, ob = outer.U - outer.Half + tb * 2f * outer.Half;
                m.Quad(f.At(ia, MoCurve(h, ta), proud), f.At(oa, MoCurve(outer, ta), proud), f.At(ob, MoCurve(outer, tb), proud), f.At(ib, MoCurve(h, tb), proud), color, Surface.Stone);
            }
        }

        /// <summary>Jambs, soffit and sill of an opening, from the face back by depth.</summary>
        static void MoReveal(MeshData m, in Face f, in MoHole h, float depth, int color, int surface, int seg)
        {
            float u0 = h.U - h.Half, u1 = h.U + h.Half, o = -depth;
            if (h.Spring - h.Sill > 0.02f)
            {
                m.Quad(f.At(u0, h.Sill), f.At(u0, h.Spring), f.At(u0, h.Spring, o), f.At(u0, h.Sill, o), color, surface);
                m.Quad(f.At(u1, h.Sill, o), f.At(u1, h.Spring, o), f.At(u1, h.Spring), f.At(u1, h.Sill), color, surface);
            }
            m.Quad(f.At(u0, h.Sill, o), f.At(u1, h.Sill, o), f.At(u1, h.Sill), f.At(u0, h.Sill), color, surface);
            int n = h.Shape == MoFlat ? 1 : seg;
            for (int i = 0; i < n; i++)
            {
                float ta = h.Shape == MoFlat ? 0f : MoSample(i, seg), tb = h.Shape == MoFlat ? 1f : MoSample(i + 1, seg);
                float a = u0 + ta * 2f * h.Half, b = u0 + tb * 2f * h.Half, va = MoCurve(h, ta), vb = MoCurve(h, tb);
                m.Quad(f.At(a, va, o), f.At(a, va), f.At(b, vb), f.At(b, vb, o), color, surface);
            }
        }

        /// <summary>
        /// A wall with openings that really go in: the wall between them, their reveals, glazing or doors at the back and
        /// the slab's two ends and top. The body behind must start at the depth given. Holes are listed left to right.
        /// </summary>
        static void MoFacade(MeshData m, in Face f, float y0, float y1, float depth, int wall, int surface, int trim, int back, int backSurface,
            MoHole[] holes, int seg, bool dress = true, float u0 = 0f, float u1 = -1f)
        {
            if (u1 < 0f) u1 = f.Length;
            float at = u0;
            foreach (var h in holes)
            {
                float a = h.U - h.Half, b = h.U + h.Half;
                if (a - at > 0.01f) m.Quad(f.At(at, y0), f.At(at, y1), f.At(a, y1), f.At(a, y0), wall, surface);
                if (h.Sill - y0 > 0.02f) m.Quad(f.At(a, y0), f.At(a, h.Sill), f.At(b, h.Sill), f.At(b, y0), wall, surface);
                int n = h.Shape == MoFlat ? 1 : seg;
                for (int i = 0; i < n; i++)
                {
                    float ta = h.Shape == MoFlat ? 0f : MoSample(i, seg), tb = h.Shape == MoFlat ? 1f : MoSample(i + 1, seg);
                    float ua = a + ta * 2f * h.Half, ub = a + tb * 2f * h.Half;
                    m.Quad(f.At(ua, MoCurve(h, ta)), f.At(ua, y1), f.At(ub, y1), f.At(ub, MoCurve(h, tb)), wall, surface);
                }
                MoReveal(m, f, h, depth, trim, Surface.Stone, seg);
                MoFill(m, f, h, depth - 0.05f, back, backSurface, seg);   // just clear of the body behind
                if (dress) MoArchivolt(m, f, h, MoClamp(h.Half * 0.14f, 0.12f, 0.45f), 0.07f, trim, seg);
                at = b;
            }
            if (u1 - at > 0.01f) m.Quad(f.At(at, y0), f.At(at, y1), f.At(u1, y1), f.At(u1, y0), wall, surface);
            m.Quad(f.At(u0, y0, -depth), f.At(u0, y1, -depth), f.At(u0, y1), f.At(u0, y0), wall, surface);
            m.Quad(f.At(u1, y0), f.At(u1, y1), f.At(u1, y1, -depth), f.At(u1, y0, -depth), wall, surface);
            m.Quad(f.At(u0, y1), f.At(u0, y1, -depth), f.At(u1, y1, -depth), f.At(u1, y1), wall, surface);
        }

        /// <summary>An evenly spaced row of equal openings between two points of a wall.</summary>
        static MoHole[] MoRow(float u0, float u1, int count, float fill, float sill, float spring, int shape, float riseShare = 1f)
        {
            var holes = new MoHole[count];
            float bay = (u1 - u0) / count, half = bay * fill * 0.5f;
            for (int i = 0; i < count; i++) holes[i] = new MoHole(u0 + bay * (i + 0.5f), half, sill, spring, half * riseShare, shape);
            return holes;
        }

        /// <summary>A window set on a wall: glass with a sill, a head and a glazing bar.</summary>
        static void MoWindow(MeshData m, in Face f, float u, float v0, float v1, float half, int shape, int trim, bool near, int glass = MoGlass)
        {
            if (v1 - v0 < 0.2f || half < 0.05f) return;   // no room on a squeezed copy
            float rise = shape == MoFlat ? 0f : MoMin(half * (shape == MoPointedArch ? 1.7f : 1f), (v1 - v0) * 0.45f);
            var h = new MoHole(u, half, v0, v1 - rise, rise, shape);
            MoFill(m, f, h, -0.05f, glass, Surface.Lamp, near ? 4 : 2);
            if (!near) return;
            MoArchivolt(m, f, h, MoMin(0.2f, half * 0.3f), 0.07f, trim, 4);
            m.Sill(f, u - half - 0.22f, v0 - 0.18f, u + half + 0.22f, v0, 0.22f, trim, Surface.Stone);
            MoStroke(m, f, u, v0, u, v1 - rise * 0.15f, 0.08f, trim, 0.09f);
            MoStroke(m, f, u - half, h.Spring, u + half, h.Spring, 0.08f, trim, 0.09f);
        }

        static void MoWindows(MeshData m, in Face f, float u0, float u1, int count, float v0, float v1, float fill, int shape, int trim, bool near, int glass = MoGlass)
        {
            float bay = (u1 - u0) / Math.Max(1, count);
            for (int i = 0; i < count; i++) MoWindow(m, f, u0 + bay * (i + 0.5f), v0, v1, bay * fill * 0.5f, shape, trim, near, glass);
        }

        /// <summary>A cornice right round a rectangle.</summary>
        static void MoCornice(MeshData m, float x0, float z0, float x1, float z1, float y, float height, float out_, int color) =>
            MoSlab(m, x0 - out_, y, z0 - out_, x1 + out_, y + height, z1 + out_, color);
    }
}
