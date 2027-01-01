using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The owner's lane rule: no part of a bus may be in a lane meant for somebody else. Right-hand traffic. Where two streets
    /// cross, and on the rounded kerb ground between them, there are no lanes; everywhere else the ground left of a street's
    /// middle, seen the way the route runs along it, is the opposing lane. A street the route does not use is judged by the
    /// way the bus is heading, and the bus may not stand across it at all. Pure and deterministic.
    /// </summary>
    public sealed class LaneRule
    {
        /// <summary>What counts as touching the middle line rather than crossing it.</summary>
        public const double ToleranceM = 0.05;
        const double Cell = 32, WindowM = 30;
        /// <summary>
        /// How far beyond the kerb line of the crossing street a junction reaches along each of its streets: the stop lines
        /// stand behind the pedestrian crossing, which is drawn to 4.9 m beyond the route's junctions. No lanes are marked within.
        /// </summary>
        public const double MouthM = 5;

        readonly RoadGraph _graph;
        readonly Carriageway _road;
        /// <summary>One straight piece of a street. From and Length are metres along the street; MouthA and MouthB are how far
        /// from its two ends the junction there reaches.</summary>
        struct Piece { public P2 A, B; public double Half, From, Length, MouthA, MouthB; public int Arc; }

        // every street once (the lower of its two arcs), by the cells it covers
        readonly Dictionary<(int, int), List<Piece>> _cells = new Dictionary<(int, int), List<Piece>>();

        public LaneRule(RoadGraph graph, Carriageway road)
        {
            _graph = graph; _road = road;
            // a junction is a node where streets meet at an angle; its mouth reaches along every street to it
            var widest = new double[graph.Nodes.Count];
            var ways = new List<P2>[graph.Nodes.Count];
            var junction = new bool[graph.Nodes.Count];
            for (int arc = 0; arc < graph.ArcCount; arc++)
            {
                int node = graph.From(arc);
                var points = graph.StreetPoints(arc);
                var way = (points[1] - points[0]).Normalized;
                widest[node] = Math.Max(widest[node], graph.EdgeOf(arc).Width * 0.5);
                if (ways[node] == null) ways[node] = new List<P2>();
                foreach (var other in ways[node])
                    if (Math.Abs(way.X * other.Z - way.Z * other.X) > 0.35) junction[node] = true;
                ways[node].Add(way);
            }
            for (int arc = 0; arc < graph.ArcCount; arc++)
            {
                if (RoadGraph.Twin(arc) < arc) continue;
                var points = graph.StreetPoints(arc);
                double half = graph.EdgeOf(arc).Width * 0.5, total = 0, from = 0;
                for (int i = 0; i + 1 < points.Count; i++) total += P2.Distance(points[i], points[i + 1]);
                int start = graph.From(arc), end = graph.To(arc);
                double mouthA = junction[start] ? widest[start] + MouthM : 0, mouthB = junction[end] ? widest[end] + MouthM : 0;
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    P2 a = points[i], b = points[i + 1];
                    var piece = new Piece { A = a, B = b, Half = half, Arc = arc, From = from, Length = total, MouthA = mouthA, MouthB = mouthB };
                    from += P2.Distance(a, b);
                    double reach = half + Math.Max(widest[start], widest[end]);
                    for (int x = Index(Math.Min(a.X, b.X) - reach); x <= Index(Math.Max(a.X, b.X) + reach); x++)
                        for (int z = Index(Math.Min(a.Z, b.Z) - reach); z <= Index(Math.Max(a.Z, b.Z) + reach); z++)
                        {
                            if (!_cells.TryGetValue((x, z), out var list)) _cells[(x, z)] = list = new List<Piece>();
                            list.Add(piece);
                        }
                }
            }
        }

        static int Index(double v) => (int)Math.Floor(v / Cell);

        /// <summary>Metres a point of the bus is into the opposing lane, 0 when it is not.</summary>
        /// <param name="heading">The way the bus points.</param>
        /// <param name="arcs">The arcs of the route; <paramref name="first"/> to <paramref name="last"/> are those the bus is on or near.</param>
        public double Into(P2 p, P2 heading, IReadOnlyList<int> arcs, int first, int last)
        {
            if (!_cells.TryGetValue((Index(p.X), Index(p.Z)), out var list)) return 0;
            if (_road != null && _road.InCorner(p)) return 0;
            // in a junction's mouth, on any street that runs into it, there are no lanes
            foreach (var piece in list)
            {
                var along = piece.B - piece.A;
                double length = along.Length;
                if (length < 1e-6) continue;
                var way = along * (1 / length);
                if (Math.Abs(P2.Dot(p - piece.A, way.Right)) > piece.Half) continue;
                double s = P2.Dot(p - piece.A, way), at = piece.From + s;
                bool head = piece.From <= 0, tail = piece.From + length >= piece.Length - 1e-6;
                // beyond the two ends of the street only the junction itself reaches
                if (s < 0 && !(head && piece.MouthA > 0) || s > length && !(tail && piece.MouthB > 0)) continue;
                if (piece.MouthA > 0 && at >= -piece.MouthA && at <= piece.MouthA) return 0;
                if (piece.MouthB > 0 && at >= piece.Length - piece.MouthB && at <= piece.Length + piece.MouthB) return 0;
            }

            bool onRoute = false, any = false;
            double wrong = double.MaxValue, other = 0;
            foreach (var piece in list)
            {
                P2 a = piece.A, b = piece.B;
                double half = piece.Half;
                int arc = piece.Arc;
                var along = b - a;
                double length = P2.Dot(along, along);
                if (length < 1e-9) continue;
                double t = Math.Max(0, Math.Min(1, P2.Dot(p - a, along) / length));
                var on = a + along * t;
                if (P2.Distance(p, on) > half) continue;
                var way = along.Normalized;
                any = true;
                int used = 0;
                for (int k = first; k <= last && used == 0; k++)
                    used = arcs[k] == arc ? 1 : arcs[k] == RoadGraph.Twin(arc) ? -1 : 0;
                double lateral = P2.Dot(p - on, way.Right);
                if (used != 0)
                {
                    onRoute = true;
                    wrong = Math.Min(wrong, Math.Max(0, -lateral * used));
                }
                else
                {
                    double facing = P2.Dot(heading, way);
                    // along it: the left half is the opposing lane; across it: any part of it is
                    other = Math.Max(other, Math.Abs(facing) > 0.7 ? Math.Max(0, -lateral * Math.Sign(facing)) : half - Math.Abs(lateral));
                }
            }
            return !any ? 0 : onRoute ? wrong : other;
        }

        /// <summary>The furthest any part of the body gets into the opposing lane on a line, and where along it.</summary>
        /// <param name="junctionsM">For each junction of <paramref name="arcs"/>, how far along the line it is.</param>
        /// <param name="stopAtM">Looking further is not needed once the intrusion is more than this.</param>
        public double Along(IReadOnlyList<P2> line, IReadOnlyList<int> arcs, IReadOnlyList<double> junctionsM, BusFootprint bus,
                            out double atM, double stopAtM = double.MaxValue, double stepM = 1.0)
        {
            var outline = BodyTrack.Outline(bus);
            double worst = 0; atM = 0;
            int first = 0, last = 0;
            double window = bus.HalfLengthM + WindowM;
            foreach (var pose in BodyTrack.Trace(new Path2(line), bus, stepM))
            {
                while (first < junctionsM.Count && junctionsM[first] < pose.AtM - window) first++;
                while (last < junctionsM.Count && junctionsM[last] <= pose.AtM + window) last++;
                foreach (var (right, forward) in outline)
                {
                    double into = Into(BodyTrack.At(pose, right, forward), pose.Heading, arcs, first, Math.Max(first, last));
                    if (into <= worst) continue;
                    worst = into; atM = pose.AtM;
                    if (worst > stopAtM) return worst;
                }
            }
            return worst;
        }
    }
}
