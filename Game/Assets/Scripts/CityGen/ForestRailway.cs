using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The railway across the city: an arched brick viaduct that leaves every street open, grass embankments at both
    /// ends running into tunnel mouths in the hills, masts and wires, and a train standing near the Central Station.
    /// The line runs along x.
    /// </summary>
    public static class Viaduct
    {
        public const double HalfWidth = 4.5, RouteHalf = 8.3, EmbankmentM = 220, EmbankmentFoot = 19;
        /// <summary>The least height over any street, as the warning signs promise.</summary>
        public const double Clearance = 4.5;
        const float Foot = -1f, FaceZ = 4.2f;
        const int Steps = 7;

        /// <summary>Stretches of x that a street passing under the line needs free, sorted and merged.</summary>
        public static List<(double A, double B)> Openings(CityPlan city)
        {
            double z = city.Masterplan.RailZ, band = HalfWidth + 2;
            var found = new List<(double A, double B)>();
            foreach (var road in city.Roads)
            {
                if (road.Name != null && road.Name.StartsWith("Railside", StringComparison.Ordinal)) continue;
                double half = road.Class == RoadClass.Route ? RouteHalf : road.Width * 0.5;
                double lo = double.MaxValue, hi = double.MinValue;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    P2 p = road.Points[i], q = road.Points[i + 1];
                    int n = Math.Max(1, (int)Math.Ceiling(P2.Distance(p, q)));
                    for (int k = 0; k <= n; k++)
                    {
                        var at = p + (q - p) * (k / (double)n);
                        if (Math.Abs(at.Z - z) > band + half) continue;
                        lo = Math.Min(lo, at.X); hi = Math.Max(hi, at.X);
                    }
                }
                if (hi >= lo) found.Add((lo - half - 1.6, hi + half + 1.6));
            }
            found.Sort((p, q) => p.A.CompareTo(q.A));
            var merged = new List<(double A, double B)>();
            foreach (var o in found)
                // Two openings with no room for a whole pier between them become one.
                if (merged.Count > 0 && o.A - merged[merged.Count - 1].B < 3.5)
                    merged[merged.Count - 1] = (merged[merged.Count - 1].A, Math.Max(o.B, merged[merged.Count - 1].B));
                else merged.Add(o);
            return merged;
        }

        /// <summary>The clear spans between piers from one end of the viaduct to the other; a street never has a pier in it.</summary>
        public static List<(double A, double B)> Bays(CityPlan city, double from, double to)
        {
            var bays = new List<(double A, double B)>();
            // The openings are fixed; even arches, with piers of 3 m, divide what lies between them.
            double at = from;
            int index = 0;
            void Arches(double a, double b)
            {
                double room = b - a;
                if (room < 3) return;
                double want = 15 + 2 * (index++ % 3);                  // spans vary along the line
                int n = Math.Max(1, (int)Math.Round((room + 3) / (want + 3)));
                double span = (room - (n - 1) * 3) / n;
                for (int i = 0; i < n; i++) bays.Add((a + i * (span + 3), a + i * (span + 3) + span));
            }
            foreach (var o in Openings(city))
            {
                if (o.B < from || o.A > to) continue;
                if (o.A - 3 - at >= 6) Arches(at, o.A - 3);
                bays.Add((o.A, o.B));
                at = o.B + 3;
            }
            Arches(at, to);
            return bays;
        }

        public static void Build(MeshData m, CityPlan city)
        {
            var plan = city.Masterplan;
            var bounds = LandBounds.Of(plan);
            float z = (float)plan.RailZ, top = (float)plan.RailDeckHeight, under = top - 1.2f;
            float from = (float)bounds.PortalWest, to = (float)bounds.PortalEast, mid = (from + to) * 0.5f, length = to - from;
            double first = from + EmbankmentM, last = to - EmbankmentM;
            m.ResetFrame();

            // Deck, parapets, ballast, rails.
            m.Box(mid, under, z, length, 1.2f, 9f, Palette.Ashlar, Surface.Stone);
            foreach (float side in new[] { -4.3f, 4.3f }) m.Box(mid, top, z + side, length, 0.9f, 0.45f, Palette.DarkStone, Surface.Stone);
            foreach (float track in new[] { -1.8f, 1.8f })
            {
                m.Box(mid, top, z + track, length, 0.06f, 2.8f, Palette.DarkStone, Surface.Stone);
                foreach (float rail in new[] { -0.72f, 0.72f }) m.Box(mid, top, z + track + rail, length, 0.2f, 0.12f, Palette.Steel, Surface.Metal);
                m.Box(mid, top + 5.3f, z + track, length, 0.06f, 0.06f, Palette.Charcoal, Surface.Metal);   // contact wire
            }

            var bays = Bays(city, first + 3, last - 3);
            for (int i = 0; i < bays.Count; i++) Bay(m, bays[i].A, bays[i].B, z, under);
            // Piers fill whatever lies between the bays; every fourth carries a pilaster and a mast.
            double at = first;
            for (int i = 0; i <= bays.Count; i++)
            {
                double end = i < bays.Count ? bays[i].A : last;
                if (end - at > 0.05) Pier(m, at, end, z, top, under, i % 4 == 0, i % 8 == 0 ? -1f : 1f);
                if (i < bays.Count) at = bays[i].B;
            }

            // A pair of turrets either side mark where the route passes through.
            var street = new Path2(city.Roads[0].Points);
            for (double s = 0; s < street.Length; s += 1)
            {
                var p = street.At(s, out _);
                if (p.Z < plan.RailZ) continue;
                foreach (var bay in bays)
                {
                    if (p.X < bay.A || p.X > bay.B) continue;
                    foreach (double x in new[] { bay.A - 1.4, bay.B + 1.4 })
                        foreach (float face in new[] { -5.4f, 5.4f })
                        {
                            m.Box((float)x, 0f, z + face, 2.6f, top + 2.6f, 2.2f, Palette.BrickRed, Surface.Brick);
                            m.Box((float)x, top + 2.6f, z + face, 3f, 0.4f, 2.6f, Palette.Ashlar, Surface.Stone);
                            m.Hip((float)x, top + 3f, z + face, 2.8f, 2.4f, 1.8f, Palette.CopperPatina);
                        }
                }
                break;
            }

            Embankment(m, from, (float)first, z, under, 1f);
            Embankment(m, to, (float)last, z, under, -1f);
            for (float x = from + 50; x < from + (float)EmbankmentM; x += 60) Mast(m, x, z, top, 1f);
            for (float x = to - 50; x > to - (float)EmbankmentM; x -= 60) Mast(m, x, z, top, -1f);
            Portal(m, from, z, top, -1f);
            Portal(m, to, z, top, 1f);
            Train(m, -172f, z - 1.8f, top + 0.2f);
        }

        // A quad turned to face a given way.
        static void Face(MeshData m, P3 a, P3 b, P3 c, P3 d, P3 facing, int color, int surface)
        {
            // Either half of the quad may be degenerate, so judge by both.
            var n = P3.Cross(b - a, c - a) + P3.Cross(c - a, d - a);
            if (P3.Dot(n, facing) >= 0) m.Quad(a, b, c, d, color, surface);
            else m.Quad(d, c, b, a, color, surface);
        }

        // One span: a segmental brick arch with a stone ring, or a painted girder where a street is too wide for one.
        static void Bay(MeshData m, double a, double b, float z, float under)
        {
            float x0 = (float)a, x1 = (float)b, span = x1 - x0;
            if (span > 22f)
            {
                foreach (float face in new[] { -4.55f, 4.55f })
                {
                    float y = under - 1.1f;
                    m.Box((x0 + x1) * 0.5f, y, z + face, span + 0.6f, 1.6f, 0.3f, Palette.CopperPatina, Surface.PaintArch);
                    Face(m, new P3(x0, y, z + face - 0.15f), new P3(x1, y, z + face - 0.15f), new P3(x1, y, z + face + 0.15f), new P3(x0, y, z + face + 0.15f),
                        new P3(0f, -1f, 0f), Palette.CopperPatina, Surface.PaintArch);
                }
                return;
            }
            float crown = under - 0.5f, rise = Math.Min(4.4f, span * 0.36f), spring = crown - rise, half = span * 0.5f, cx = x0 + half;
            for (int i = 0; i < Steps; i++)
            {
                double t0 = Math.PI * i / Steps, t1 = Math.PI * (i + 1) / Steps;
                float xa = cx - half * (float)Math.Cos(t0), ya = spring + rise * (float)Math.Sin(t0);
                float xb = cx - half * (float)Math.Cos(t1), yb = spring + rise * (float)Math.Sin(t1);
                foreach (float side in new[] { -1f, 1f })
                {
                    float fz = z + side * FaceZ, rz = z + side * (FaceZ + 0.04f);
                    var outward = new P3(0f, 0f, side);
                    Face(m, new P3(xa, ya, fz), new P3(xb, yb, fz), new P3(xb, under, fz), new P3(xa, under, fz), outward, Palette.BrickRed, Surface.Brick);
                    Face(m, new P3(xa, ya, rz), new P3(xb, yb, rz), new P3(xb, yb + 0.45f, rz), new P3(xa, ya + 0.45f, rz), outward, Palette.Ashlar, Surface.Stone);
                }
                // The underside of the vault.
                Face(m, new P3(xa, ya, z - FaceZ), new P3(xb, yb, z - FaceZ), new P3(xb, yb, z + FaceZ), new P3(xa, ya, z + FaceZ),
                    new P3(cx - (xa + xb) * 0.5f, spring - (ya + yb) * 0.5f - 0.01f, 0f), Palette.BrickBrown, Surface.Brick);
            }
        }

        static void Pier(MeshData m, double a, double b, float z, float top, float under, bool strong, float mastSide)
        {
            float width = (float)(b - a), x = (float)(a + b) * 0.5f;
            m.Box(x, Foot, z, width, under - Foot, FaceZ * 2f, Palette.BrickRed, Surface.Brick, false);
            // A stone plinth and the band the arches spring from, kept within the pier's own width.
            m.Box(x, Foot, z, width - 0.06f, 1.8f, FaceZ * 2f + 0.3f, Palette.Ashlar, Surface.Stone);
            m.Box(x, under - 4.9f, z, width - 0.06f, 0.35f, FaceZ * 2f + 0.24f, Palette.Ashlar, Surface.Stone);
            if (!strong) return;
            float w = Math.Min(2f, width - 0.4f);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Box(x, Foot, z + side * (FaceZ + 0.35f), w, top + 1.2f - Foot, 0.7f, Palette.BrickBrown, Surface.Brick);
                m.Box(x, top + 1.2f, z + side * (FaceZ + 0.35f), w + 0.4f, 0.35f, 1.1f, Palette.Ashlar, Surface.Stone);
            }
            Mast(m, x, z, top, mastSide);
        }

        static void Mast(MeshData m, float x, float z, float top, float side)
        {
            m.Box(x, top, z + side * 3.9f, 0.24f, 6.4f, 0.24f, Palette.Charcoal, Surface.Metal);
            m.Box(x, top + 6f, z + side * 1f, 0.14f, 0.14f, 5.9f, Palette.Charcoal, Surface.Metal);
            foreach (float track in new[] { -1.8f, 1.8f }) m.Box(x, top + 5.3f, z + track, 0.05f, 0.75f, 0.05f, Palette.Charcoal, Surface.Metal, false);
        }

        // An earth bank from a tunnel mouth to the abutment where the viaduct begins. toward: the x direction of the city end.
        static void Embankment(MeshData m, float portal, float end, float z, float under, float toward)
        {
            float crest = (float)HalfWidth + 0.4f, foot = (float)EmbankmentFoot;
            foreach (float side in new[] { -1f, 1f })
                Face(m, new P3(portal, Foot, z + side * foot), new P3(end, Foot, z + side * foot), new P3(end, under + 0.05f, z + side * crest),
                    new P3(portal, under + 0.05f, z + side * crest), new P3(0f, 1f, side), side < 0 ? Palette.HillGrass : Palette.Meadow, Surface.Vegetation);
            // The stone face the bank is retained by, with a brick abutment at the line.
            var facing = new P3(toward, 0f, 0f);
            Face(m, new P3(end, Foot, z - foot), new P3(end, under, z - crest), new P3(end, under, z + crest), new P3(end, Foot, z + foot), facing, Palette.Ashlar, Surface.Stone);
            m.Box(end + toward * 1.5f, Foot, z, 3f, under - Foot, FaceZ * 2f + 1.4f, Palette.BrickRed, Surface.Brick, false);
            foreach (float side in new[] { -1f, 1f })
                m.Box(end + toward * 0.7f, Foot, z + side * 9f, 1.4f, under * 0.55f - Foot, 4f, Palette.BrickRed, Surface.Brick);
        }

        /// <summary>
        /// A tunnel mouth: a brick face with an arched opening and wing walls, and behind it a vaulted gallery that runs
        /// into the rising ground. <paramref name="into"/> is the x direction the line disappears in.
        /// </summary>
        static void Portal(MeshData m, float x, float z, float top, float into)
        {
            // Lengths run along x from the face; Span turns a depth range into a box centre.
            float Span(float from, float to) => x + into * (from + to) * 0.5f;
            const float Open = 4.7f, Clear = 6.6f;
            foreach (float side in new[] { -1f, 1f })
            {
                // Jambs, and the side walls of the gallery.
                m.Box(Span(-1f, 1.5f), Foot, z + side * (Open + 1.6f), 2.5f, top + Clear + 1.6f - Foot, 3.2f, Palette.BrickRed, Surface.Brick);
                m.Box(Span(1.5f, 34f), Foot, z + side * (Open + 0.8f), 32.5f, top + Clear + 1f - Foot, 1.6f, Palette.BrickRed, Surface.Brick);
                // Stepped wing walls holding the hillside back.
                for (int i = 0; i < 3; i++)
                {
                    float height = top + 6f - i * 4f, offset = Open + 5f + i * 4f;
                    m.Box(Span(0f, 1.6f), Foot, z + side * offset, 1.6f, height - Foot, 4f, Palette.BrickRed, Surface.Brick);
                    m.Box(Span(-0.2f, 1.8f), height, z + side * offset, 2f, 0.4f, 4.3f, Palette.Ashlar, Surface.Stone);
                }
            }
            // The round head of the mouth: brick above a ring of stone.
            float face = x - into * 1f, head = top + Clear, spring = head - Open;
            var outward = new P3(-into, 0f, 0f);
            for (int i = 0; i < 10; i++)
            {
                double t0 = Math.PI * i / 10, t1 = Math.PI * (i + 1) / 10;
                float c0 = (float)Math.Cos(t0), s0 = (float)Math.Sin(t0), c1 = (float)Math.Cos(t1), s1 = (float)Math.Sin(t1);
                float za = z - Open * c0, ya = spring + Open * s0, zb = z - Open * c1, yb = spring + Open * s1;
                Face(m, new P3(face, ya, za), new P3(face, yb, zb), new P3(face, head, zb), new P3(face, head, za), outward, Palette.BrickRed, Surface.Brick);
                float ring = face - into * 0.05f, r = Open - 0.6f;
                Face(m, new P3(ring, spring + r * s0, z - r * c0), new P3(ring, spring + r * s1, z - r * c1), new P3(ring, yb, zb), new P3(ring, ya, za),
                    outward, Palette.Ashlar, Surface.Stone);
            }
            // Lintel, parapet and keystone.
            m.Box(Span(-1f, 1.5f), head, z, 2.5f, 2.4f, Open * 2f + 0.01f, Palette.BrickRed, Surface.Brick);
            m.Box(Span(-1.3f, 1.8f), head + 2.4f, z, 3.1f, 0.6f, Open * 2f + 6.8f, Palette.Ashlar, Surface.Stone);
            m.Box(Span(-1.3f, -1.1f), head - 0.6f, z, 0.2f, 1.6f, 1f, Palette.Ashlar, Surface.Stone);
            // Gallery roof, its underside, the deck carried in and the dark at the end of it.
            m.Box(Span(1.5f, 34f), head + 1f, z, 32.5f, 1f, Open * 2f + 3.2f, Palette.DarkStone, Surface.Stone);
            float a = x + into * 1.5f, b = x + into * 34f, x0 = Math.Min(a, b), x1 = Math.Max(a, b), y = head + 1f;
            Face(m, new P3(x0, y, z - Open), new P3(x1, y, z - Open), new P3(x1, y, z + Open), new P3(x0, y, z + Open), new P3(0f, -1f, 0f), Palette.Charcoal, Surface.Matte);
            m.Box(Span(0f, 14f), top - 1.2f, z, 14f, 1.2f, Open * 2f, Palette.DarkStone, Surface.Stone);
            m.Box(Span(12.5f, 14f), top - 1.2f, z, 1.5f, Clear + 2.2f, Open * 2f, Palette.Charcoal, Surface.Matte);
        }

        // Four coaches and a locomotive at their eastern end, from x, on the southern track.
        static void Train(MeshData m, float x, float z, float y)
        {
            for (int car = 0; car < 5; car++)
            {
                bool engine = car == 4;
                float length = engine ? 14f : 18f, cx = x + car * 19f + length * 0.5f;
                int body = engine ? Palette.BrickRed : Palette.DustyBlue;
                foreach (float bogie in new[] { -0.33f, 0.33f }) m.Box(cx + bogie * length, y, z, 3.2f, 0.7f, 2.4f, Palette.Charcoal, Surface.Metal);
                m.Box(cx, y + 0.7f, z, length, 0.3f, 2.9f, Palette.Charcoal, Surface.Metal);
                m.Box(cx, y + 1f, z, length, 2.4f, 2.9f, body, Surface.PaintArch, false);
                m.Hip(cx, y + 3.4f, z, length, 3f, 0.55f, engine ? Palette.Charcoal : Palette.SlateRoof);
                m.Box(cx, y + 1.55f, z, length + 0.04f, 0.18f, 2.94f, Palette.Cream, Surface.PaintArch);
                if (engine)
                {
                    m.Box(cx + length * 0.5f - 1.2f, y + 2.2f, z, 2.45f, 0.85f, 2.96f, Palette.GlassDeep, Surface.Metal);
                    m.Box(cx - 1.5f, y + 3.6f, z, 4f, 0.7f, 1.8f, Palette.DarkStone, Surface.Metal);
                }
                else
                    for (int w = 0; w < 7; w++)
                        m.Box(cx - length * 0.5f + 2.1f + w * 2.3f, y + 2.05f, z, 1.6f, 0.9f, 2.96f, Palette.GlassDeep, Surface.Metal);
            }
        }
    }
}
