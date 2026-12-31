using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// One rounded kerb where two streets meet: the two kerb lines cross at <see cref="Corner"/>, and the kerb runs instead on an
    /// arc of <see cref="Radius"/> about <see cref="Centre"/>, from <see cref="TangentA"/> to <see cref="TangentB"/>.
    /// The ground between the corner and the arc is carriageway.
    /// </summary>
    public readonly struct KerbCorner
    {
        public readonly P2 Corner, TangentA, TangentB, Centre;
        public readonly double Radius;
        /// <summary>The classes of the two streets, for the height the asphalt is drawn at.</summary>
        public readonly RoadClass ClassA, ClassB;

        public KerbCorner(P2 corner, P2 tangentA, P2 tangentB, P2 centre, double radius, RoadClass classA, RoadClass classB)
        {
            Corner = corner; TangentA = tangentA; TangentB = tangentB; Centre = centre; Radius = radius; ClassA = classA; ClassB = classB;
        }

        /// <summary>Points of the arc from <see cref="TangentA"/> to <see cref="TangentB"/>.</summary>
        public List<P2> Arc(int steps)
        {
            var from = TangentA - Centre; var to = TangentB - Centre;
            double a = Math.Atan2(from.X, from.Z), turn = Math.Atan2(to.X, to.Z) - a;
            while (turn > Math.PI) turn -= 2 * Math.PI;
            while (turn <= -Math.PI) turn += 2 * Math.PI;
            var points = new List<P2>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                double at = a + turn * i / steps;
                points.Add(Centre + new P2(Math.Sin(at), Math.Cos(at)) * Radius);
            }
            return points;
        }
    }

    /// <summary>
    /// The paved carriageway of a city: every street at its width, the short links where a street stops just short of the one it
    /// meets, and the rounded kerbs of its junctions. The drawn road, the height of the ground, the furniture at the corners and
    /// the bus planner all read this one shape. Pure and deterministic.
    /// </summary>
    public sealed class Carriageway
    {
        /// <summary>The kerb radius of a junction corner where there is room (an assumed, ordinary radius for a bus route).</summary>
        public const double KerbRadiusM = 10;
        /// <summary>A corner that cannot be rounded with at least this stays square.</summary>
        public const double MinKerbRadiusM = 2;
        /// <summary>Distances further off the carriageway than this are not told apart.</summary>
        public const double FarM = 6;
        const double Cell = 16, MaxTangentM = 18, ReachM = 3;

        readonly struct Segment
        {
            public readonly P2 A, B; public readonly double Half; public readonly bool RoundA, RoundB;
            public Segment(P2 a, P2 b, double half, bool roundA, bool roundB) { A = a; B = b; Half = half; RoundA = roundA; RoundB = roundB; }
        }

        readonly Dictionary<(int, int), List<int>> _segmentCells = new Dictionary<(int, int), List<int>>();
        // the same segments in small cells they really cover: "is this on the road" is asked millions of times
        const double FineCell = 4;
        readonly Dictionary<long, List<int>> _fine = new Dictionary<long, List<int>>();
        readonly Dictionary<(int, int), List<int>> _cornerCells = new Dictionary<(int, int), List<int>>();
        readonly List<Segment> _segments = new List<Segment>();
        readonly List<KerbCorner> _corners = new List<KerbCorner>();
        readonly List<(P2 A, P2 B, double Width, RoadClass Class)> _links = new List<(P2, P2, double, RoadClass)>();

        public IReadOnlyList<KerbCorner> Corners => _corners;
        /// <summary>Short pieces of asphalt that close the gap where a street ends just short of another.</summary>
        public IReadOnlyList<(P2 A, P2 B, double Width, RoadClass Class)> Links => _links;

        static readonly ConditionalWeakTable<CityPlan, Carriageway> Cache = new ConditionalWeakTable<CityPlan, Carriageway>();

        /// <summary>The carriageway of a finished city, worked out once. Corners give way to buildings and the river.</summary>
        public static Carriageway For(CityPlan city)
        {
            if (Cache.TryGetValue(city, out var known)) return known;
            var made = new Carriageway(city.Roads, Blocked(city));
            Cache.Add(city, made);
            return made;
        }

        static Func<P2, bool> Blocked(CityPlan city)
        {
            var cells = new Dictionary<(int, int), List<OBB>>();
            foreach (var building in city.Buildings)
            {
                var box = building.Footprint;
                var c = box.Center; double r = box.Radius + 0.5;
                for (int x = Index(c.X - r); x <= Index(c.X + r); x++)
                    for (int z = Index(c.Z - r); z <= Index(c.Z + r); z++)
                    {
                        if (!cells.TryGetValue((x, z), out var list)) cells[(x, z)] = list = new List<OBB>();
                        list.Add(box);
                    }
            }
            var plan = city.Masterplan;
            return p =>
            {
                if (plan != null && Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < plan.RiverHalfWidth + 2.5) return true;
                if (!cells.TryGetValue((Index(p.X), Index(p.Z)), out var list)) return false;
                foreach (var box in list)
                {
                    var d = p - box.Center;
                    if (Math.Abs(P2.Dot(d, box.AxisX)) < box.Width * 0.5 + 0.3 && Math.Abs(P2.Dot(d, box.AxisZ)) < box.Depth * 0.5 + 0.3) return true;
                }
                return false;
            };
        }

        /// <param name="blocked">Ground no corner may pave; null: none.</param>
        public Carriageway(IReadOnlyList<Road> roads, Func<P2, bool> blocked = null, double kerbRadiusM = KerbRadiusM)
        {
            var streets = new List<(Road Road, Path2 Path)>();
            foreach (var road in roads)
                if (road.Class != RoadClass.Path && road.Points != null && road.Points.Count >= 2) streets.Add((road, new Path2(road.Points)));

            foreach (var (road, _) in streets)
                for (int i = 0; i + 1 < road.Points.Count; i++)
                    AddSegment(new Segment(road.Points[i], road.Points[i + 1], road.Width * 0.5, i > 0, i + 2 < road.Points.Count));

            var bounds = new (double X0, double Z0, double X1, double Z1)[streets.Count];
            for (int i = 0; i < streets.Count; i++)
            {
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                foreach (var p in streets[i].Road.Points) { x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z); }
                double grow = streets[i].Road.Width * 0.5 + ReachM;
                bounds[i] = (x0 - grow, z0 - grow, x1 + grow, z1 + grow);
            }

            for (int i = 0; i < streets.Count; i++)
                for (int j = i + 1; j < streets.Count; j++)
                {
                    var a = bounds[i]; var b = bounds[j];
                    if (a.X1 < b.X0 || b.X1 < a.X0 || a.Z1 < b.Z0 || b.Z1 < a.Z0) continue;
                    foreach (var meet in Meetings(streets[i], streets[j]))
                        Round(streets[i], meet.SA, streets[j], meet.SB, meet.At, blocked, kerbRadiusM);
                }
        }

        // where two streets cross, and where one ends at or just short of the other
        List<(double SA, double SB, P2 At)> Meetings((Road Road, Path2 Path) a, (Road Road, Path2 Path) b)
        {
            var found = new List<(double, double, P2)>();
            void Add(double sa, double sb, P2 at)
            {
                foreach (var other in found) if (P2.Distance(other.Item3, at) < 5) return;
                found.Add((sa, sb, at));
            }
            var p = a.Road.Points; var q = b.Road.Points;
            double alongA = 0;
            for (int m = 0; m + 1 < p.Count; alongA += P2.Distance(p[m], p[m + 1]), m++)
            {
                double alongB = 0;
                for (int n = 0; n + 1 < q.Count; alongB += P2.Distance(q[n], q[n + 1]), n++)
                {
                    P2 r = p[m + 1] - p[m], s = q[n + 1] - q[n], o = q[n] - p[m];
                    double den = r.X * s.Z - r.Z * s.X;
                    if (Math.Abs(den) < 1e-9) continue;
                    double t = (o.X * s.Z - o.Z * s.X) / den, u = (o.X * r.Z - o.Z * r.X) / den;
                    if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                    Add(alongA + r.Length * t, alongB + s.Length * u, p[m] + r * t);
                }
            }
            foreach (bool first in new[] { true, false })
            {
                var stem = first ? a : b; var other = first ? b : a;
                foreach (double s in new[] { 0.0, stem.Path.Length })
                {
                    var end = stem.Path.At(s, out var way);
                    double d = other.Path.Nearest(end, out var closest, out _, out double there);
                    if (d > other.Road.Width * 0.5 + ReachM) continue;
                    int before = found.Count;
                    if (first) Add(s, there, closest); else Add(there, s, closest);
                    // a gap between the end and the other street's kerb is paved
                    var outward = s > 0 ? way : way * -1;
                    if (found.Count > before && d > other.Road.Width * 0.5 - 0.1 && P2.Dot(closest - end, outward) > 0)
                    {
                        _links.Add((end, closest, stem.Road.Width, stem.Road.Class));
                        AddSegment(new Segment(end, closest, stem.Road.Width * 0.5, true, false));
                    }
                }
            }
            return found;
        }

        // the arms of a street at a meeting: the way each leaves it and how far it runs
        static IEnumerable<(P2 Way, double Room)> Arms(Path2 path, double s, P2 at, double need)
        {
            foreach (int sign in new[] { 1, -1 })
            {
                double room = sign > 0 ? path.Length - s : s;
                if (room < need) continue;
                var ahead = path.At(s + sign * Math.Min(room, Math.Max(need, 8)), out _);
                var way = (ahead - at).Normalized;
                yield return (way, room);
            }
        }

        void Round((Road Road, Path2 Path) a, double sa, (Road Road, Path2 Path) b, double sb, P2 at, Func<P2, bool> blocked, double radius)
        {
            double ha = a.Road.Width * 0.5, hb = b.Road.Width * 0.5;
            foreach (var (u, roomA) in Arms(a.Path, sa, at, hb + 1.5))
                foreach (var (v, roomB) in Arms(b.Path, sb, at, ha + 1.5))
                {
                    double cos = Math.Max(-1, Math.Min(1, P2.Dot(u, v))), phi = Math.Acos(cos);
                    if (phi < 35 * Math.PI / 180 || phi > 145 * Math.PI / 180) continue;
                    P2 na = u.Right, nb = v.Right;
                    if (P2.Dot(na, v) < 0) na = na * -1;
                    if (P2.Dot(nb, u) < 0) nb = nb * -1;
                    // the two kerb lines on the sides that face each other
                    P2 oa = at + na * ha, ob = at + nb * hb, gap = ob - oa;
                    double den = u.X * v.Z - u.Z * v.X;
                    var corner = oa + u * ((gap.X * v.Z - gap.Z * v.X) / den);
                    double half = Math.Tan(phi * 0.5);
                    double tangent = Math.Min(radius / half, MaxTangentM);
                    tangent = Math.Min(tangent, Math.Min(roomA - P2.Dot(corner - at, u), roomB - P2.Dot(corner - at, v)));
                    for (; tangent * half >= MinKerbRadiusM; tangent *= 0.8)
                    {
                        double r = tangent * half;
                        P2 ta = corner + u * tangent, tb = corner + v * tangent;
                        // a street that bends away inside the corner would leave a kerb in mid air
                        if (Math.Abs(a.Path.Distance(ta) - ha) > 0.4 || Math.Abs(b.Path.Distance(tb) - hb) > 0.4) continue;
                        var centre = corner + (u + v).Normalized * (r / Math.Sin(phi * 0.5));
                        var made = new KerbCorner(corner, ta, tb, centre, r, a.Road.Class, b.Road.Class);
                        if (blocked != null && Touches(made, blocked)) continue;
                        AddCorner(made);
                        break;
                    }
                }
        }

        static bool Touches(in KerbCorner c, Func<P2, bool> blocked)
        {
            const int N = 10;
            for (int i = 0; i <= N; i++)
                for (int j = 0; i + j <= N; j++)
                {
                    var p = c.Corner + (c.TangentA - c.Corner) * ((double)i / N) + (c.TangentB - c.Corner) * ((double)j / N);
                    if (P2.Distance(p, c.Centre) >= c.Radius - 0.2 && blocked(p)) return true;
                }
            return false;
        }

        static int Index(double v) => (int)Math.Floor(v / Cell);

        static void Put(Dictionary<(int, int), List<int>> cells, int item, double x0, double z0, double x1, double z1)
        {
            for (int x = Index(x0 - FarM); x <= Index(x1 + FarM); x++)
                for (int z = Index(z0 - FarM); z <= Index(z1 + FarM); z++)
                {
                    if (!cells.TryGetValue((x, z), out var list)) cells[(x, z)] = list = new List<int>();
                    list.Add(item);
                }
        }

        void AddSegment(in Segment s)
        {
            double h = s.Half;
            Put(_segmentCells, _segments.Count, Math.Min(s.A.X, s.B.X) - h, Math.Min(s.A.Z, s.B.Z) - h, Math.Max(s.A.X, s.B.X) + h, Math.Max(s.A.Z, s.B.Z) + h);
            P2 ab = s.B - s.A;
            double len = P2.Dot(ab, ab), near = h + FineCell * 0.75;
            for (int x = Fine(Math.Min(s.A.X, s.B.X) - h); x <= Fine(Math.Max(s.A.X, s.B.X) + h); x++)
                for (int z = Fine(Math.Min(s.A.Z, s.B.Z) - h); z <= Fine(Math.Max(s.A.Z, s.B.Z) + h); z++)
                {
                    var middle = new P2((x + 0.5) * FineCell, (z + 0.5) * FineCell);
                    double t = len < 1e-9 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(middle - s.A, ab) / len));
                    if (P2.Distance(middle, s.A + ab * t) > near) continue;
                    if (!_fine.TryGetValue(Key(x, z), out var list)) _fine[Key(x, z)] = list = new List<int>();
                    list.Add(_segments.Count);
                }
            _segments.Add(s);
        }

        void AddCorner(in KerbCorner c)
        {
            Put(_cornerCells, _corners.Count,
                Math.Min(c.Corner.X, Math.Min(c.TangentA.X, c.TangentB.X)), Math.Min(c.Corner.Z, Math.Min(c.TangentA.Z, c.TangentB.Z)),
                Math.Max(c.Corner.X, Math.Max(c.TangentA.X, c.TangentB.X)), Math.Max(c.Corner.Z, Math.Max(c.TangentA.Z, c.TangentB.Z)));
            _corners.Add(c);
        }

        static bool InTriangle(P2 p, P2 a, P2 b, P2 c)
        {
            double s1 = (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);
            double s2 = (c.X - b.X) * (p.Z - b.Z) - (c.Z - b.Z) * (p.X - b.X);
            double s3 = (a.X - c.X) * (p.Z - c.Z) - (a.Z - c.Z) * (p.X - c.X);
            return (s1 >= -1e-9 && s2 >= -1e-9 && s3 >= -1e-9) || (s1 <= 1e-9 && s2 <= 1e-9 && s3 <= 1e-9);
        }

        // the corner's triangle, reaching a little into its two streets: one that bends slightly would leave a sliver between
        static bool InFillet(P2 p, in KerbCorner c) =>
            InTriangle(p, c.Corner + (c.Corner - c.Centre).Normalized * 0.5,
                c.TangentA + (c.TangentA - c.Centre).Normalized * 0.25, c.TangentB + (c.TangentB - c.Centre).Normalized * 0.25);

        /// <summary>Metres from a point to the carriageway, 0 on it, no more than <see cref="FarM"/>.</summary>
        public double Outside(P2 p)
        {
            double best = FarM;
            var key = (Index(p.X), Index(p.Z));
            if (_segmentCells.TryGetValue(key, out var segments))
                foreach (int i in segments)
                {
                    var s = _segments[i];
                    double abx = s.B.X - s.A.X, abz = s.B.Z - s.A.Z, apx = p.X - s.A.X, apz = p.Z - s.A.Z;
                    double len = abx * abx + abz * abz;
                    if (len < 1e-9) continue;
                    double t = (apx * abx + apz * abz) / len, d;
                    if (t >= 0 && t <= 1) d = Math.Abs(apx * abz - apz * abx) / Math.Sqrt(len) - s.Half;
                    else
                    {
                        // streets end square; a bend in one is filled round
                        bool round = t < 0 ? s.RoundA : s.RoundB;
                        double along = (t < 0 ? -t : t - 1) * Math.Sqrt(len), across = Math.Abs(apx * abz - apz * abx) / Math.Sqrt(len);
                        if (round)
                        {
                            double dx = t < 0 ? apx : p.X - s.B.X, dz = t < 0 ? apz : p.Z - s.B.Z;
                            d = Math.Sqrt(dx * dx + dz * dz) - s.Half;
                        }
                        else
                        {
                            double over = Math.Max(0, across - s.Half);
                            d = Math.Sqrt(along * along + over * over);
                        }
                    }
                    if (d < best) { if (d <= 0) return 0; best = d; }
                }
            if (_cornerCells.TryGetValue(key, out var corners))
                foreach (int i in corners)
                {
                    var c = _corners[i];
                    if (!InFillet(p, c)) continue;
                    double d = c.Radius - P2.Distance(p, c.Centre);
                    if (d < best) { if (d <= 0) return 0; best = d; }
                }
            return best;
        }

        static int Fine(double v) => (int)Math.Floor(v / FineCell);
        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public bool Contains(P2 p)
        {
            if (_fine.TryGetValue(Key(Fine(p.X), Fine(p.Z)), out var segments))
                for (int i = 0; i < segments.Count; i++)
                {
                    var s = _segments[segments[i]];
                    double abx = s.B.X - s.A.X, abz = s.B.Z - s.A.Z, apx = p.X - s.A.X, apz = p.Z - s.A.Z;
                    double len = abx * abx + abz * abz, t = apx * abx + apz * abz;
                    if (len < 1e-9) continue;
                    if (t >= 0 && t <= len)
                    {
                        double cross = apx * abz - apz * abx;
                        if (cross * cross <= s.Half * s.Half * len) return true;
                    }
                    else if (t < 0 ? s.RoundA : s.RoundB)
                    {
                        double dx = t < 0 ? apx : p.X - s.B.X, dz = t < 0 ? apz : p.Z - s.B.Z;
                        if (dx * dx + dz * dz <= s.Half * s.Half) return true;
                    }
                }
            return InCorner(p);
        }

        /// <summary>Whether a point lies in the rounded part of a junction corner.</summary>
        public bool InCorner(P2 p)
        {
            if (!_cornerCells.TryGetValue((Index(p.X), Index(p.Z)), out var corners)) return false;
            foreach (int i in corners)
            {
                var c = _corners[i];
                if (InFillet(p, c) && P2.Distance(p, c.Centre) >= c.Radius) return true;
            }
            return false;
        }

        /// <summary>
        /// Where something that stood on a square junction corner stands now: back on the pavement behind the rounded kerb, at
        /// least <paramref name="margin"/> from it. Anywhere else the point is returned as it is.
        /// </summary>
        public P2 Kerbside(P2 p, double margin = 0.5)
        {
            if (!_cornerCells.TryGetValue((Index(p.X), Index(p.Z)), out var corners)) return p;
            foreach (int i in corners)
            {
                var c = _corners[i];
                if (!InTriangle(p, c.Corner, c.TangentA, c.Centre) && !InTriangle(p, c.Corner, c.Centre, c.TangentB)) continue;
                double d = P2.Distance(p, c.Centre);
                if (d > c.Radius - margin) p = c.Centre + (p - c.Centre) * (Math.Max(0, c.Radius - margin) / d);
            }
            return p;
        }

        public Prop Kerbside(in Prop prop) =>
            prop.Kind == PropKind.Car ? prop : new Prop(prop.Kind, Kerbside(prop.At), prop.Yaw, prop.Scale);

        /// <summary>
        /// How far from the middle of a street its kerb runs at a distance along it: <paramref name="inner"/> where nothing joins,
        /// up to <paramref name="outer"/> where the carriageway takes the whole pavement.
        /// </summary>
        public double KerbOffset(Path2 street, double along, int side, double inner, double outer)
        {
            var at = street.At(along, out var way);
            var across = way.Right * side;
            double on = inner;
            double first = inner + 0.03;                                        // a seam of a few centimetres is not a kerb
            while (!Contains(at + across * first))
                if ((first += 0.09) > inner + 0.4) return inner;                // nothing joins here
            on = first;
            for (double d = first; ; d += 0.25)
            {
                double next = Math.Min(d, outer);
                if (!Contains(at + across * next))
                {
                    double off = next;
                    for (int i = 0; i < 10; i++)
                    {
                        double mid = (on + off) * 0.5;
                        if (Contains(at + across * mid)) on = mid; else off = mid;
                    }
                    return on;
                }
                on = next;
                if (next >= outer) return outer;
            }
        }
    }
}
