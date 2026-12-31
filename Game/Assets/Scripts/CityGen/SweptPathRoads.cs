using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The swept path against the streets of a <see cref="RoadGraph"/>. The carriageway is every street's width about its
    /// middle line, together; kerb corners are square, so a rounded corner in the built city has a little more room.
    /// </summary>
    public static class SweptPathRoads
    {
        const double CellM = 32, OffRoadM = 4, BeforeM = 40, AfterM = 50;

        /// <summary>Metres from a point to the nearest kerb, negative on the pavement (no further than 4 m is told apart).</summary>
        public static Func<P2, double> Kerbs(IEnumerable<(IReadOnlyList<P2> Middle, double Width)> streets)
        {
            var cells = new Dictionary<(int, int), List<(P2 A, P2 B, double Half)>>();
            foreach (var (middle, width) in streets)
                for (int i = 0; i + 1 < middle.Count; i++)
                {
                    P2 a = middle[i], b = middle[i + 1];
                    double half = width * 0.5, reach = half + OffRoadM;
                    for (int x = Cell(Math.Min(a.X, b.X) - reach); x <= Cell(Math.Max(a.X, b.X) + reach); x++)
                        for (int z = Cell(Math.Min(a.Z, b.Z) - reach); z <= Cell(Math.Max(a.Z, b.Z) + reach); z++)
                        {
                            if (!cells.TryGetValue((x, z), out var list)) cells[(x, z)] = list = new List<(P2, P2, double)>();
                            list.Add((a, b, half));
                        }
                }
            return p =>
            {
                double best = -OffRoadM;
                if (!cells.TryGetValue((Cell(p.X), Cell(p.Z)), out var list)) return best;
                foreach (var (a, b, half) in list)
                {
                    var along = b - a;
                    double t = Math.Max(0, Math.Min(1, P2.Dot(p - a, along) / Math.Max(1e-9, P2.Dot(along, along))));
                    best = Math.Max(best, half - P2.Distance(p, a + along * t));
                }
                return best;
            };
        }

        static int Cell(double v) => (int)Math.Floor(v / CellM);

        public static Func<P2, double> Kerbs(RoadGraph graph)
        {
            var streets = new List<(IReadOnlyList<P2>, double)>();
            foreach (var edge in graph.Edges) streets.Add((edge.Points, edge.Width));
            return Kerbs(streets);
        }

        /// <summary>One corner, on the planner's own lane line, from 40 m before the junction to 50 m after it.</summary>
        public static SweptReport Turn(RoadPlanner planner, int inArc, int outArc, SweptBus bus, Func<P2, double> kerb)
        {
            var route = planner.Build("swept", 0, new[] { inArc, outArc }, 0, new PlannedStop[0]);
            var path = new Path2(route.Line);
            path.Nearest(planner.Graph.Nodes[planner.Graph.To(inArc)].At, out _, out _, out double corner);
            double from = Math.Max(0, corner - BeforeM), to = Math.Min(path.Length, corner + AfterM);
            var piece = new List<P2>();
            for (double s = from; s < to; s += 0.5) piece.Add(path.At(s, out _));
            piece.Add(path.At(to, out _));
            return SweptPath.Analyse(piece, bus, kerb, planner.Options.LaneOffsetM);
        }

        /// <summary>Every corner of at least <paramref name="minDegrees"/> that the planner would take, for one bus.</summary>
        public static List<(int InArc, int OutArc, SweptReport Report)> Turns(RoadPlanner planner, SweptBus bus, double minDegrees = 45)
        {
            var graph = planner.Graph;
            var kerb = Kerbs(graph);
            var list = new List<(int, int, SweptReport)>();
            for (int a = 0; a < graph.ArcCount; a++)
                foreach (int b in graph.Out(graph.To(a)))
                    if (Math.Abs(graph.TurnDegrees(a, b)) >= minDegrees && planner.CanTurn(a, b))
                        list.Add((a, b, Turn(planner, a, b, bus, kerb)));
            return list;
        }
    }
}
