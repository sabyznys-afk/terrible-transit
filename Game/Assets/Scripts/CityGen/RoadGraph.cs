using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public sealed class RoadNode
    {
        public int Id;
        public P2 At;
        /// <summary>The directed edges that leave this junction.</summary>
        public readonly List<int> Out = new List<int>();
    }

    public sealed class RoadEdge
    {
        public int Id, A, B;
        /// <summary>The street's middle line from node A to node B.</summary>
        public List<P2> Points;
        /// <summary>The same piece on the street as it is built: <see cref="Points"/> is bent to the merged junctions, up to
        /// <see cref="RoadGraph.MergeM"/> aside, while this stays on the asphalt. Lanes are laid along this one.</summary>
        public List<P2> Street;
        public double Length, Width;
        public string Name;
        public RoadClass Class;
    }

    /// <summary>
    /// The streets of a <see cref="CityPlan"/> as junctions and the pieces between them (DR-0029). It adds nothing to the city:
    /// it reads <see cref="CityPlan.Roads"/>. An "arc" is an edge with a direction: edge * 2 runs A to B, edge * 2 + 1 back.
    /// Pure and deterministic: the same roads in any order give the same numbering.
    /// </summary>
    public sealed class RoadGraph
    {
        /// <summary>Junctions nearer to each other than this are one junction.</summary>
        public const double MergeM = 8;
        /// <summary>A street that ends this far beyond another street's kerb still meets it.</summary>
        const double ReachM = 3;
        /// <summary>Dead ends shorter than this are leftovers of the cutting, not streets.</summary>
        const double StubM = 20;
        /// <summary>A direction is measured over this much street, so a kink at a junction does not count as a turn.</summary>
        const double HeadingM = 15;

        public IReadOnlyList<RoadNode> Nodes { get; }
        public IReadOnlyList<RoadEdge> Edges { get; }
        public int ArcCount => Edges.Count * 2;
        public string Hash { get; }

        readonly P2[] _leaving, _arriving;          // the direction of each arc at its start and at its end

        RoadGraph(List<RoadNode> nodes, List<RoadEdge> edges)
        {
            Nodes = nodes; Edges = edges;
            _leaving = new P2[edges.Count * 2]; _arriving = new P2[edges.Count * 2];
            foreach (var e in edges)
            {
                var path = new Path2(e.Points);
                var head = path.At(Math.Min(path.Length, HeadingM), out _) - path.At(0, out _);
                var tail = path.At(path.Length, out _) - path.At(Math.Max(0, path.Length - HeadingM), out _);
                _leaving[e.Id * 2] = head; _arriving[e.Id * 2] = tail;
                _leaving[e.Id * 2 + 1] = tail * -1; _arriving[e.Id * 2 + 1] = head * -1;
            }
            foreach (var e in edges) { nodes[e.A].Out.Add(e.Id * 2); nodes[e.B].Out.Add(e.Id * 2 + 1); }
            Hash = HashOf(nodes, edges);
        }

        public static int Twin(int arc) => arc ^ 1;
        public RoadEdge EdgeOf(int arc) => Edges[arc >> 1];
        public int From(int arc) => (arc & 1) == 0 ? Edges[arc >> 1].A : Edges[arc >> 1].B;
        public int To(int arc) => (arc & 1) == 0 ? Edges[arc >> 1].B : Edges[arc >> 1].A;
        public IReadOnlyList<int> Out(int node) => Nodes[node].Out;
        public double Length(int arc) => Edges[arc >> 1].Length;

        /// <summary>The middle line in driving order.</summary>
        public List<P2> Points(int arc)
        {
            var points = new List<P2>(Edges[arc >> 1].Points);
            if ((arc & 1) == 1) points.Reverse();
            return points;
        }

        /// <summary>The middle of the built street in driving order (see <see cref="RoadEdge.Street"/>).</summary>
        public List<P2> StreetPoints(int arc)
        {
            var points = new List<P2>(Edges[arc >> 1].Street);
            if ((arc & 1) == 1) points.Reverse();
            return points;
        }

        /// <summary>The turn from the end of one arc into the next, in degrees: positive is to the right.</summary>
        public double TurnDegrees(int inArc, int outArc) => Signed(_arriving[inArc], _leaving[outArc]);

        internal static double Signed(P2 from, P2 to)
        {
            double a = Math.Atan2(to.X, to.Z) - Math.Atan2(from.X, from.Z);
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a <= -Math.PI) a += 2 * Math.PI;
            return a * 180 / Math.PI;
        }

        // ------------------------------------------------------------ building

        sealed class Line
        {
            public Road Road;
            public Path2 Path;
            public readonly List<(double S, P2 At, int Rank)> Cuts = new List<(double, P2, int)>();
        }

        sealed class Piece
        {
            public int A, B;
            public List<P2> Points, Street;
            public double Width;
            public string Name;
            public RoadClass Class;
            public double Length => new Path2(Points).Length;
        }

        public static RoadGraph Build(IReadOnlyList<Road> roads)
        {
            var lines = new List<Line>();
            foreach (var road in roads)
            {
                if (road.Class == RoadClass.Path || road.Points == null || road.Points.Count < 2) continue;
                var points = new List<P2>();
                foreach (var p in road.Points)
                {
                    var q = Round(p);
                    if (points.Count == 0 || P2.Distance(points[points.Count - 1], q) > 0.05) points.Add(q);
                }
                if (points.Count < 2) continue;
                if (Before(points[points.Count - 1], points[0])) points.Reverse();
                lines.Add(new Line { Road = road, Path = new Path2(points) });
            }
            lines.Sort(Compare);

            Crossings(lines);
            Ends(lines);
            var nodes = Cluster(lines);
            var pieces = Cut(lines, nodes);
            Tidy(pieces, nodes);
            return Number(pieces, nodes);
        }

        static P2 Round(P2 p) => new P2(Math.Round(p.X * 10) / 10, Math.Round(p.Z * 10) / 10);
        static bool Before(P2 a, P2 b) => a.X < b.X || (a.X == b.X && a.Z < b.Z);

        static int Compare(Line a, Line b)
        {
            var p = a.Path.Points; var q = b.Path.Points;
            for (int i = 0; i < p.Count && i < q.Count; i++)
            {
                int c = p[i].X.CompareTo(q[i].X); if (c != 0) return c;
                c = p[i].Z.CompareTo(q[i].Z); if (c != 0) return c;
            }
            int d = p.Count.CompareTo(q.Count); if (d != 0) return d;
            d = a.Road.Width.CompareTo(b.Road.Width); if (d != 0) return d;
            return string.CompareOrdinal(a.Road.Name, b.Road.Name);
        }

        static void Crossings(List<Line> lines)
        {
            for (int i = 0; i < lines.Count; i++)
                for (int j = i + 1; j < lines.Count; j++)
                {
                    var a = lines[i].Path.Points; var b = lines[j].Path.Points;
                    double sa = 0;
                    for (int m = 0; m + 1 < a.Count; sa += P2.Distance(a[m], a[m + 1]), m++)
                    {
                        double sb = 0;
                        for (int n = 0; n + 1 < b.Count; sb += P2.Distance(b[n], b[n + 1]), n++)
                        {
                            P2 r = a[m + 1] - a[m], s = b[n + 1] - b[n], o = b[n] - a[m];
                            double den = r.X * s.Z - r.Z * s.X;
                            if (Math.Abs(den) < 1e-9) continue;
                            double t = (o.X * s.Z - o.Z * s.X) / den, u = (o.X * r.Z - o.Z * r.X) / den;
                            if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                            var at = Round(a[m] + r * t);
                            lines[i].Cuts.Add((sa + r.Length * t, at, 0));
                            lines[j].Cuts.Add((sb + s.Length * u, at, 0));
                        }
                    }
                }
        }

        // T junctions, where a street stops short of the one it meets, and the loose ends
        static void Ends(List<Line> lines)
        {
            foreach (var line in lines)
                foreach (double s in new[] { 0.0, line.Path.Length })
                {
                    var end = line.Path.At(s, out _);
                    bool met = false;
                    foreach (var other in lines)
                    {
                        if (other == line) continue;
                        double d = other.Path.Nearest(end, out var closest, out _, out var there);
                        if (d > other.Road.Width * 0.5 + ReachM) continue;
                        var at = Round(closest);
                        other.Cuts.Add((there, at, 1));
                        line.Cuts.Add((s, at, 1));
                        met = true;
                    }
                    if (!met) line.Cuts.Add((s, end, 2));
                }
        }

        static List<P2> Cluster(List<Line> lines)
        {
            var all = new List<(int Rank, P2 At)>();
            foreach (var line in lines) foreach (var cut in line.Cuts) all.Add((cut.Rank, cut.At));
            all.Sort((a, b) =>
            {
                int c = a.Rank.CompareTo(b.Rank); if (c != 0) return c;
                c = a.At.X.CompareTo(b.At.X); return c != 0 ? c : a.At.Z.CompareTo(b.At.Z);
            });
            var nodes = new List<P2>();
            foreach (var p in all)
                if (Nearest(nodes, p.At) < 0) nodes.Add(p.At);
            return nodes;
        }

        static int Nearest(List<P2> nodes, P2 p)
        {
            int best = -1; double d = MergeM;
            for (int i = 0; i < nodes.Count; i++)
            {
                double e = P2.Distance(nodes[i], p);
                if (e < d) { d = e; best = i; }
            }
            return best;
        }

        static List<Piece> Cut(List<Line> lines, List<P2> nodes)
        {
            var pieces = new List<Piece>();
            foreach (var line in lines)
            {
                line.Cuts.Sort((a, b) => a.S.CompareTo(b.S));
                int previous = -1; double from = 0;
                foreach (var cut in line.Cuts)
                {
                    int node = Nearest(nodes, cut.At);
                    if (node < 0 || node == previous) { if (node == previous) from = cut.S; continue; }
                    if (previous >= 0)
                    {
                        var points = new List<P2> { nodes[previous] };
                        double s = 0;
                        var road = line.Path.Points;
                        for (int i = 0; i < road.Count; i++)
                        {
                            if (i > 0) s += P2.Distance(road[i - 1], road[i]);
                            if (s > from && s < cut.S && P2.Distance(road[i], nodes[previous]) > 10 && P2.Distance(road[i], nodes[node]) > 10) points.Add(road[i]);
                        }
                        points.Add(nodes[node]);
                        pieces.Add(new Piece { A = previous, B = node, Points = points, Street = Slice(line.Path, from, cut.S, points), Width = line.Road.Width, Name = line.Road.Name, Class = line.Road.Class });
                    }
                    previous = node; from = cut.S;
                }
            }
            return pieces;
        }

        // the built street between two cuts, without the points that sit inside the junctions
        static List<P2> Slice(Path2 path, double from, double to, List<P2> fallback)
        {
            if (to - from < 1) return new List<P2>(fallback);
            var slice = new List<P2> { path.At(from, out _) };
            double s = 0;
            var road = path.Points;
            for (int i = 0; i < road.Count; i++)
            {
                if (i > 0) s += P2.Distance(road[i - 1], road[i]);
                if (s > from + 10 && s < to - 10) slice.Add(road[i]);
            }
            slice.Add(path.At(to, out _));
            return slice;
        }

        // one piece between two junctions, no stubs, and no junction where there is only the same street carrying straight on
        static void Tidy(List<Piece> pieces, List<P2> nodes)
        {
            for (int i = 0; i < pieces.Count; i++)
                for (int j = pieces.Count - 1; j > i; j--)
                {
                    Piece a = pieces[i], b = pieces[j];
                    bool same = (a.A == b.A && a.B == b.B) || (a.A == b.B && a.B == b.A);
                    if (!same || Math.Abs(a.Length - b.Length) > 10) continue;
                    if (b.Width > a.Width) pieces[i] = b;
                    pieces.RemoveAt(j);
                }

            var degree = new int[nodes.Count];
            void Count()
            {
                Array.Clear(degree, 0, degree.Length);
                foreach (var p in pieces) { degree[p.A]++; degree[p.B]++; }
            }
            for (bool changed = true; changed;)
            {
                Count();
                changed = pieces.RemoveAll(p => (degree[p.A] == 1) != (degree[p.B] == 1) && p.Length < StubM) > 0;
            }

            for (int node = 0; node < nodes.Count; node++)
            {
                int first = -1, second = -1, seen = 0;
                for (int i = 0; i < pieces.Count; i++)
                    if (pieces[i].A == node || pieces[i].B == node) { if (seen == 0) first = i; else second = i; seen++; }
                if (seen != 2) continue;
                Piece a = pieces[first], b = pieces[second];
                if (a.Name != b.Name || a.Width != b.Width || a.Class != b.Class) continue;
                var head = new List<P2>(a.Points); if (a.A == node) head.Reverse();
                var tail = new List<P2>(b.Points); if (b.B == node) tail.Reverse();
                int from = a.A == node ? a.B : a.A, to = b.A == node ? b.B : b.A;
                if (from == to) continue;
                var into = head[head.Count - 1] - head[head.Count - 2];
                if (Math.Abs(Signed(into, tail[1] - tail[0])) > 20) continue;
                head.RemoveAt(head.Count - 1); tail.RemoveAt(0); head.AddRange(tail);
                var before = new List<P2>(a.Street); if (a.A == node) before.Reverse();
                var after = new List<P2>(b.Street); if (b.B == node) after.Reverse();
                before.RemoveAt(before.Count - 1); after.RemoveAt(0); before.AddRange(after);
                pieces[first] = new Piece { A = from, B = to, Points = head, Street = before, Width = a.Width, Name = a.Name, Class = a.Class };
                pieces.RemoveAt(second);
            }
        }

        static RoadGraph Number(List<Piece> pieces, List<P2> at)
        {
            var used = new SortedSet<int>();
            foreach (var p in pieces) { used.Add(p.A); used.Add(p.B); }
            var order = new List<int>(used);
            order.Sort((a, b) => { int c = at[a].X.CompareTo(at[b].X); return c != 0 ? c : at[a].Z.CompareTo(at[b].Z); });
            var id = new Dictionary<int, int>();
            var nodes = new List<RoadNode>();
            foreach (int old in order) { id[old] = nodes.Count; nodes.Add(new RoadNode { Id = nodes.Count, At = at[old] }); }

            var edges = new List<RoadEdge>();
            foreach (var p in pieces)
            {
                int a = id[p.A], b = id[p.B];
                var points = new List<P2>(p.Points);
                var street = new List<P2>(p.Street);
                if (a > b) { var t = a; a = b; b = t; points.Reverse(); street.Reverse(); }
                edges.Add(new RoadEdge { A = a, B = b, Points = points, Street = street, Length = p.Length, Width = p.Width, Name = p.Name, Class = p.Class });
            }
            edges.Sort((x, y) =>
            {
                int c = x.A.CompareTo(y.A); if (c != 0) return c;
                c = x.B.CompareTo(y.B); if (c != 0) return c;
                c = x.Length.CompareTo(y.Length); if (c != 0) return c;
                return string.CompareOrdinal(x.Name, y.Name);
            });
            for (int i = 0; i < edges.Count; i++) edges[i].Id = i;
            return new RoadGraph(nodes, edges);
        }

        static string HashOf(List<RoadNode> nodes, List<RoadEdge> edges)
        {
            var hash = new Fnv();
            foreach (var n in nodes) hash.Point(n.At);
            foreach (var e in edges)
            {
                hash.Add(e.A); hash.Add(e.B); hash.Add((long)Math.Round(e.Width * 10));
                foreach (var p in e.Points) hash.Point(p);
            }
            return hash.ToString();
        }

        internal struct Fnv
        {
            ulong _h; bool _started;
            public void Add(long v)
            {
                if (!_started) { _h = 14695981039346656037UL; _started = true; }
                unchecked { _h = (_h ^ (ulong)v) * 1099511628211UL; }
            }
            public void Point(P2 p) { Add((long)Math.Round(p.X * 10)); Add((long)Math.Round(p.Z * 10)); }
            public override string ToString() => _h.ToString("x16");
        }
    }
}
