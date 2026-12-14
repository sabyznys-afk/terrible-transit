using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Parks, gardens, sports grounds: everything inside the zones where <see cref="LandUseZone.IsPark"/>.
    /// The layout (lawns, paths, water, buildings) is authored per park and follows the city seed only through the
    /// streets it connects to; trees, flowers, reeds and rocks follow the detail seed. <see cref="Plan"/> returns the
    /// things that stand in a park, <see cref="Ground"/> the flat surfaces; both come from the same layout.
    /// </summary>
    public static partial class Parks
    {
        // ------------------------------------------------------------ SiteItem.Kind

        /// <summary>A cluster or a piece of an avenue: <see cref="SiteItem.Points"/> are the trunks, Color the leading species.</summary>
        public const int TreeCluster = 1;
        public const int Shrubs = 2, Flowers = 3, Reeds = 4, Rocks = 5;
        /// <summary>A park lamp: the integrator may add <see cref="SiteItem.At"/> to the night lamp map.</summary>
        public const int Lamp = 6;
        public const int Bench = 7, Fence = 8, Gate = 9, InfoBoard = 10, Bandstand = 11, Monument = 12, Sculpture = 13,
            Playground = 14, Cafe = 15, Bridge = 16, Fountain = 17, Pergola = 18, Hedge = 19, Boat = 20, Jetty = 21,
            Table = 22, Ducks = 23, LilyPads = 24, Goal = 25, Net = 26, Hoop = 27, Bleachers = 28, Floodlight = 29,
            Clubhouse = 30, RoseArch = 31, Deck = 32;

        // ------------------------------------------------------------ tree species (SiteItem.Color of a cluster)

        public const int Linden = 0, Oak = 1, Poplar = 2, Conifer = 3, Willow = 4, Birch = 5, Blossom = 6;

        // Heights of the flat layers above the city's ground (y = 0). Lawns 0.12, paths 0.14.
        const float LawnY = 0.12f, MeadowY = 0.123f, SurfaceY = 0.128f, LineY = 0.134f, PathY = 0.14f,
            AxisY = 0.143f, PlazaY = 0.146f, InlayY = 0.151f, BedY = 0.156f, WaterY = 0.035f;

        static readonly string[] Names =
        {
            "LIPOVÉ SADY", "VRBOVÉ NÁBŘEŽÍ", "VRBOVÉ LOUKY", "BOTANICKÁ ZAHRADA", "SPORTOVNÍ PARK",
            "SOLNÉ SADY", "SEVERNÍ PARK", "PARK NA VÝSLUNÍ"
        };

        public static List<SiteItem> Plan(CityPlan city)
        {
            var items = new List<SiteItem>();
            foreach (var design in Layout(city)) items.AddRange(design.Items);
            return items;
        }

        /// <summary>Flat surfaces of all park zones, built once: lawns and paths into ground, lakes into water.</summary>
        public static void Ground(MeshData ground, MeshData water, CityPlan city)
        {
            ground.ResetFrame(); water.ResetFrame();
            foreach (var design in Layout(city))
            {
                var holes = new List<List<P2>>();
                foreach (var pond in design.Waters) holes.Add(pond.Outline);
                Fill(ground, design.Zone.Outline, holes, LawnY, Palette.Meadow, Surface.Vegetation);
                foreach (var patch in design.Patches)
                {
                    // A plaza around a pool leaves the water open.
                    var inside = new List<List<P2>>();
                    foreach (var hole in holes) if (hole.TrueForAll(p => Inside(patch.Outline, p))) inside.Add(hole);
                    Fill(ground, patch.Outline, inside, patch.Y, patch.Color, patch.Surf);
                }
                foreach (var way in design.Ways) Ribbon(ground, way, design.Waters);
                foreach (var pond in design.Waters)
                {
                    Fill(water, pond.Outline, null, WaterY, Palette.GlassDeep, Surface.Matte);
                    Bank(ground, pond);
                }
            }
        }

        // ------------------------------------------------------------ flat surfaces

        static P3 At(P2 p, float y) => new P3((float)p.X, y, (float)p.Z);

        static void UpTri(MeshData m, P2 a, P2 b, P2 c, float y, int color, int surface)
        {
            double turn = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
            if (Math.Abs(turn) < 1e-6) return;
            if (turn > 0) m.Tri(At(a, y), At(b, y), At(c, y), color, surface);
            else m.Tri(At(a, y), At(c, y), At(b, y), color, surface);
        }

        static void UpQuad(MeshData m, P2 a, P2 b, P2 c, P2 d, float y, int color, int surface)
        {
            UpTri(m, a, b, c, y, color, surface);
            UpTri(m, a, c, d, y, color, surface);
        }

        /// <summary>
        /// Fills a simple polygon (convex or not) minus simple holes inside it, by cutting it into horizontal
        /// trapezoids: no overlaps and no gaps, whatever the shapes.
        /// </summary>
        static void Fill(MeshData m, List<P2> outline, List<List<P2>> holes, float y, int color, int surface)
        {
            var edges = new List<(P2 a, P2 b)>();
            var levels = new List<double>();
            void Ring(List<P2> ring)
            {
                for (int i = 0; i < ring.Count; i++)
                {
                    edges.Add((ring[i], ring[(i + 1) % ring.Count]));
                    levels.Add(ring[i].Z);
                }
            }
            Ring(outline);
            if (holes != null) foreach (var hole in holes) Ring(hole);
            levels.Sort();
            var span = new List<(double mid, double lo, double hi)>();
            for (int i = 0; i + 1 < levels.Count; i++)
            {
                double z0 = levels[i], z1 = levels[i + 1];
                if (z1 - z0 < 1e-4) continue;
                double zm = (z0 + z1) * 0.5;
                span.Clear();
                foreach (var (a, b) in edges)
                {
                    if ((a.Z <= zm) == (b.Z <= zm)) continue;
                    double slope = (b.X - a.X) / (b.Z - a.Z);
                    span.Add((a.X + slope * (zm - a.Z), a.X + slope * (z0 - a.Z), a.X + slope * (z1 - a.Z)));
                }
                span.Sort((p, q) => p.mid.CompareTo(q.mid));
                for (int k = 0; k + 1 < span.Count; k += 2)
                {
                    var l = span[k]; var r = span[k + 1];
                    UpQuad(m, new P2(l.lo, z0), new P2(l.hi, z1), new P2(r.hi, z1), new P2(r.lo, z0), y, color, surface);
                }
            }
        }

        static void Ribbon(MeshData m, Way way, List<Pond> ponds)
        {
            var p = way.Points;
            double half = way.Width * 0.5;
            var left = new P2[p.Count]; var right = new P2[p.Count];
            for (int i = 0; i < p.Count; i++)
            {
                var d = (p[Math.Min(p.Count - 1, i + 1)] - p[Math.Max(0, i - 1)]).Normalized.Right * half;
                left[i] = p[i] - d; right[i] = p[i] + d;
            }
            for (int i = 0; i + 1 < p.Count; i++)
            {
                bool wet = false;
                foreach (var pond in ponds) wet |= Inside(pond.Outline, p[i]) || Inside(pond.Outline, p[i + 1]);
                if (!wet) UpQuad(m, left[i], left[i + 1], right[i + 1], right[i], way.Y, way.Color, way.Surf);
            }
        }

        /// <summary>The bank of a lake: a rim lying on the lawn and the wall down to the water.</summary>
        static void Bank(MeshData m, Pond pond)
        {
            var o = pond.Outline;
            int n = o.Count;
            double turn = 0;
            for (int i = 0; i < n; i++) turn += o[i].X * o[(i + 1) % n].Z - o[(i + 1) % n].X * o[i].Z;
            var outer = new P2[n];
            for (int i = 0; i < n; i++)
            {
                var d = (o[(i + 1) % n] - o[(i + n - 1) % n]).Normalized.Right;
                outer[i] = o[i] + d * ((turn > 0 ? 1 : -1) * (pond.Formal ? 0.9 : 1.6));
            }
            int rim = pond.Formal ? Palette.Ashlar : Palette.Ochre, surf = pond.Formal ? Surface.Stone : Surface.Matte;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                UpQuad(m, o[i], o[j], outer[j], outer[i], 0.137f, rim, surf);
                // The wall faces the water.
                var a = turn > 0 ? o[i] : o[j]; var b = turn > 0 ? o[j] : o[i];
                m.Quad(At(a, WaterY), At(a, 0.137f), At(b, 0.137f), At(b, WaterY), Palette.DarkStone, Surface.Stone);
            }
        }

        // ------------------------------------------------------------ plan geometry

        /// <summary>Even-odd test for any simple polygon.</summary>
        static bool Inside(List<P2> ring, P2 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                P2 a = ring[i], b = ring[j];
                if ((a.Z > p.Z) != (b.Z > p.Z) && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X) inside = !inside;
            }
            return inside;
        }

        static double SegmentDistance(P2 p, P2 a, P2 b)
        {
            var ab = b - a;
            double len = P2.Dot(ab, ab);
            double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
            return P2.Distance(p, a + ab * t);
        }

        static List<P2> Ellipse(double x, double z, double rx, double rz, int sides = 24, double wobble = 0, int salt = 0)
        {
            var ring = new List<P2>(sides);
            var random = new CityRandom(salt, CityStream.Variation, CityRandom.Id(new P2(x, z), 41));
            for (int i = 0; i < sides; i++)
            {
                double a = i * Math.PI * 2 / sides, k = 1 + (wobble > 0 ? random.Range(-wobble, wobble) : 0);
                ring.Add(new P2(x + Math.Cos(a) * rx * k, z + Math.Sin(a) * rz * k));
            }
            return ring;
        }

        /// <summary>A Catmull-Rom curve through the control points, sampled about every <paramref name="step"/> metres.</summary>
        static List<P2> Smooth(IList<P2> c, bool closed = false, double step = 2.5)
        {
            var result = new List<P2>();
            int n = c.Count, segments = closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                P2 p0 = c[closed ? (i + n - 1) % n : Math.Max(0, i - 1)], p1 = c[i], p2 = c[(i + 1) % n],
                   p3 = c[closed ? (i + 2) % n : Math.Min(n - 1, i + 2)];
                int parts = Math.Max(1, (int)Math.Ceiling(P2.Distance(p1, p2) / step));
                // Tangents are limited by the segment, so a long leg next to a short one cannot loop.
                double len = P2.Distance(p1, p2);
                P2 t1 = (p2 - p0) * 0.5, t2 = (p3 - p1) * 0.5;
                if (t1.Length > len) t1 = t1.Normalized * len;
                if (t2.Length > len) t2 = t2.Normalized * len;
                for (int k = 0; k < parts; k++)
                {
                    double t = (double)k / parts, t2s = t * t, t3 = t2s * t;
                    result.Add(p1 * (2 * t3 - 3 * t2s + 1) + t1 * (t3 - 2 * t2s + t) + p2 * (-2 * t3 + 3 * t2s) + t2 * (t3 - t2s));
                }
            }
            result.Add(closed ? c[0] : c[n - 1]);
            return result;
        }
    }
}
