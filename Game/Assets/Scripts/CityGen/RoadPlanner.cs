using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>One call of a scenario: the planner picks a stop somewhere in this circle.</summary>
    public readonly struct RouteCall
    {
        public readonly P2 Near;
        public readonly double RadiusM;
        public RouteCall(P2 near, double radiusM) { Near = near; RadiusM = radiusM; }
    }

    /// <summary>Where a shift starts and the parts of town it calls at, in order. Which stops and streets is the seed's choice.</summary>
    public sealed class RouteScenario
    {
        public readonly string Id;
        /// <summary>Where the bus stands at the start, and a point ahead of it that says which way it faces.</summary>
        public readonly P2 Start, Toward;
        public readonly IReadOnlyList<RouteCall> Calls;
        public double MinLegM = 200, MaxLegM = 900;

        public RouteScenario(string id, P2 start, P2 toward, params RouteCall[] calls)
        {
            Id = id; Start = start; Toward = toward; Calls = calls;
        }
    }

    public sealed class PlannerOptions
    {
        /// <summary>The bus drives this far right of the street's middle (the same as <see cref="CityGenerator.StreetOffsetFromRoute"/>).</summary>
        public double LaneOffsetM = CityGenerator.StreetOffsetFromRoute;
        /// <summary>Radius of the bus lane at a corner. The city bus's tightest circle is 7.4 / tan 32 degrees = 11.8 m (assumed values).</summary>
        public double TurnRadiusM = 15;
        /// <summary>Where a short street leaves less room than that, a corner is rounded tighter, but never tighter than this.</summary>
        public double MinRadiusM = 12;
        /// <summary>No corner sharper than this is taken.</summary>
        public double MaxTurnDeg = 135;
        public double MinWidthM = 6.5;
        /// <summary>A leg is made this much longer, in metres, for every turn, so a route does not zigzag.</summary>
        public double TurnPenaltyM = 60;
        /// <summary>Whether a bus can drive along this line. Null: every street is open. Must give the same answer on host and client.</summary>
        public Func<IReadOnlyList<P2>, bool> PathFree;
    }

    public struct PlannedStop
    {
        public int Arc;
        /// <summary>Metres along the arc from its first junction.</summary>
        public double OffsetM;
        public string Name;
        /// <summary>Metres along the route; filled in by the planner.</summary>
        public double DistanceM;
        public PlannedStop(int arc, double offsetM, string name) { Arc = arc; OffsetM = offsetM; Name = name; DistanceM = 0; }
    }

    public sealed class PlannedRoute
    {
        public string ScenarioId;
        public int Seed;
        public List<int> Arcs;
        /// <summary>The line the bus drives: the right-hand lane, corners rounded.</summary>
        public List<P2> Line;
        public double LengthM;
        /// <summary>The smallest radius of any bend of the line.</summary>
        public double TightestRadiusM;
        public List<PlannedStop> Stops;
        public List<Maneuver> Turns;
        /// <summary>Host and client compare this to know they drive the same route.</summary>
        public string Hash;
    }

    /// <summary>
    /// Chooses a route through a <see cref="RoadGraph"/> for a scenario and a seed (DR-0029): no U-turns, no lane driven twice,
    /// only corners the bus fits. Deterministic for the same graph, options, scenario and seed.
    /// </summary>
    public sealed class RoadPlanner
    {
        const int Attempts = 24;
        const double StopMarginM = 35, StopSpacingM = 150, PastLastStopM = 10, NameReachM = 120;

        public RoadGraph Graph { get; }
        public PlannerOptions Options { get; }

        readonly Masterplan _plan;
        readonly IReadOnlyList<LandmarkInfo> _landmarks;
        readonly Dictionary<long, bool> _corners = new Dictionary<long, bool>();
        readonly Dictionary<int, bool> _open = new Dictionary<int, bool>();
        List<int>[] _next;
        bool[] _core;

        /// <param name="landmarks">The city's landmarks: a stop near one takes its name.</param>
        public RoadPlanner(RoadGraph graph, PlannerOptions options, IReadOnlyList<LandmarkInfo> landmarks = null, Masterplan plan = null)
        {
            Graph = graph; Options = options ?? new PlannerOptions(); _landmarks = landmarks; _plan = plan;
        }

        // ------------------------------------------------------------ what may be driven

        /// <summary>The street itself, away from its corners.</summary>
        public bool ArcOpen(int arc)
        {
            if (_open.TryGetValue(arc, out bool known)) return known;
            var edge = Graph.EdgeOf(arc);
            bool open = edge.Width >= Options.MinWidthM;
            if (open && Options.PathFree != null)
            {
                var path = new Path2(Trace(new[] { arc }, out _, out _, out double tightest));
                double margin = Math.Min(Options.TurnRadiusM, path.Length * 0.5);
                open = tightest >= Options.MinRadiusM
                       && (path.Length <= 2 * margin + 1 || Options.PathFree(Slice(path, margin, path.Length - margin)));
            }
            _open[arc] = open;
            return open;
        }

        /// <summary>May the bus leave one arc for the next at the junction they share.</summary>
        public bool CanTurn(int inArc, int outArc)
        {
            long key = (long)inArc << 32 | (uint)outArc;
            if (_corners.TryGetValue(key, out bool known)) return known;
            bool can = outArc != RoadGraph.Twin(inArc) && Graph.To(inArc) == Graph.From(outArc) && ArcOpen(outArc);
            if (can)
            {
                double degrees = Math.Abs(Graph.TurnDegrees(inArc, outArc));
                double tangent = degrees > 20 ? Options.TurnRadiusM * Math.Tan(degrees * Math.PI / 360) : 0;
                can = degrees <= Options.MaxTurnDeg && tangent <= Graph.Length(inArc) * 0.5 && tangent <= Graph.Length(outArc) * 0.5;
                if (can)
                {
                    var line = Trace(new[] { inArc, outArc }, out var junctions, out _, out double tightest);
                    can = tightest >= Options.MinRadiusM;
                    if (can && Options.PathFree != null)
                    {
                        var path = new Path2(line);
                        double reach = Math.Max(Options.TurnRadiusM, tangent) + 5;
                        can = Options.PathFree(Slice(path, Math.Max(0, junctions[0] - reach), Math.Min(path.Length, junctions[0] + tangent + reach)));
                    }
                }
            }
            _corners[key] = can;
            return can;
        }

        void Prepare()
        {
            if (_next != null) return;
            int count = Graph.ArcCount;
            _next = new List<int>[count];
            for (int a = 0; a < count; a++)
            {
                _next[a] = new List<int>();
                foreach (int b in Graph.Out(Graph.To(a)))
                    if (CanTurn(a, b)) _next[a].Add(b);
            }
            _core = LargestLoop();
        }

        // the largest set of arcs from each of which every other can be reached (Tarjan, without recursion)
        bool[] LargestLoop()
        {
            int count = Graph.ArcCount, clock = 0;
            var index = new int[count]; var low = new int[count]; var on = new bool[count];
            var stack = new Stack<int>(); var best = new List<int>();
            var work = new Stack<(int Arc, int Child)>();
            for (int i = 0; i < count; i++) index[i] = -1;
            for (int root = 0; root < count; root++)
            {
                if (index[root] >= 0) continue;
                work.Push((root, 0));
                while (work.Count > 0)
                {
                    var (arc, child) = work.Pop();
                    if (child == 0) { index[arc] = low[arc] = clock++; stack.Push(arc); on[arc] = true; }
                    else low[arc] = Math.Min(low[arc], low[_next[arc][child - 1]]);
                    bool deeper = false;
                    for (int c = child; c < _next[arc].Count; c++)
                    {
                        int to = _next[arc][c];
                        if (index[to] < 0) { work.Push((arc, c + 1)); work.Push((to, 0)); deeper = true; break; }
                        if (on[to]) low[arc] = Math.Min(low[arc], index[to]);
                    }
                    if (deeper || low[arc] != index[arc]) continue;
                    var loop = new List<int>();
                    int popped;
                    do { popped = stack.Pop(); on[popped] = false; loop.Add(popped); } while (popped != arc);
                    if (loop.Count > best.Count) best = loop;
                }
            }
            var core = new bool[count];
            foreach (int a in best) core[a] = true;
            return core;
        }

        // ------------------------------------------------------------ choosing

        /// <summary>Null when the scenario cannot be driven on this graph.</summary>
        public PlannedRoute Plan(RouteScenario scenario, int seed)
        {
            Prepare();
            if (!StartOn(scenario, out int startArc, out double startOffset)) return null;
            var sites = Sites();
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var random = new CityRandom(seed, CityStream.Road, CityRandom.Id("road-graph/" + scenario.Id + "/" + attempt));
                var arcs = new List<int> { startArc };
                var used = new HashSet<int> { startArc };
                var stops = new List<PlannedStop>();
                int arc = startArc; double offset = startOffset; string street = null;
                foreach (var call in scenario.Calls)
                {
                    var candidates = new List<PlannedStop>();
                    foreach (var site in sites)
                        if (P2.Distance(PointOn(site.Arc, site.OffsetM), call.Near) <= call.RadiusM) candidates.Add(site);
                    for (int i = candidates.Count - 1; i > 0; i--)
                    {
                        int j = random.Int(0, i);
                        var t = candidates[i]; candidates[i] = candidates[j]; candidates[j] = t;
                    }
                    // another street than the last stop's, where there is one
                    var ordered = new List<PlannedStop>();
                    foreach (var c in candidates) if (Graph.EdgeOf(c.Arc).Name != street) ordered.Add(c);
                    foreach (var c in candidates) if (Graph.EdgeOf(c.Arc).Name == street) ordered.Add(c);

                    var from = Search(arc, used, out var length);
                    bool placed = false;
                    foreach (var site in ordered)
                    {
                        double leg;
                        if (site.Arc == arc) leg = site.OffsetM - offset;
                        else if (from[site.Arc] >= 0) leg = length[site.Arc] + Graph.Length(arc) - offset + site.OffsetM;
                        else continue;
                        if (leg < scenario.MinLegM || leg > scenario.MaxLegM) continue;
                        var path = new List<int>();
                        for (int a = site.Arc; a != arc; a = from[a]) path.Add(a);
                        path.Reverse();
                        foreach (int a in path) { arcs.Add(a); used.Add(a); }
                        arc = site.Arc; offset = site.OffsetM; street = Graph.EdgeOf(arc).Name;
                        stops.Add(site);
                        placed = true;
                        break;
                    }
                    if (!placed) break;
                }
                if (stops.Count != scenario.Calls.Count) continue;
                var route = Build(scenario.Id, seed, arcs, startOffset, stops);
                // two turns close together can leave less room than either alone
                if (route.TightestRadiusM >= Options.MinRadiusM && (Options.PathFree == null || Options.PathFree(route.Line))) return route;
            }
            return null;
        }

        // cheapest way from the end of one arc to the start of every other, never on a lane already driven
        int[] Search(int start, HashSet<int> used, out double[] metres)
        {
            int count = Graph.ArcCount;
            var from = new int[count]; var cost = new long[count]; var done = new bool[count];
            metres = new double[count];
            for (int i = 0; i < count; i++) { from[i] = -1; cost[i] = long.MaxValue; }
            var queue = new SortedSet<(long Cost, int Arc)> { (0, start) };
            cost[start] = 0;
            while (queue.Count > 0)
            {
                var head = queue.Min;
                queue.Remove(head);
                int a = head.Arc;
                if (done[a]) continue;
                done[a] = true;
                foreach (int b in _next[a])
                {
                    if (used.Contains(b) || done[b]) continue;
                    // whole decimetres, so that two machines never break a tie differently
                    long step = a == start ? 0 : (long)Math.Round(Graph.Length(a) * 10);
                    if (used.Contains(RoadGraph.Twin(b))) step += (long)Math.Round(Graph.Length(b) * 20);
                    if (Math.Abs(Graph.TurnDegrees(a, b)) > 45) step += (long)Math.Round(Options.TurnPenaltyM * 10);
                    long total = cost[a] + step;
                    if (total >= cost[b]) continue;
                    if (cost[b] != long.MaxValue) queue.Remove((cost[b], b));
                    cost[b] = total; from[b] = a;
                    metres[b] = a == start ? 0 : metres[a] + Graph.Length(a);
                    queue.Add((total, b));
                }
            }
            return from;
        }

        bool StartOn(RouteScenario scenario, out int arc, out double offset)
        {
            arc = -1; offset = 0;
            var heading = scenario.Toward - scenario.Start;
            long best = long.MaxValue;
            for (int a = 0; a < Graph.ArcCount; a++)
            {
                if (_next[a].Count == 0 || !ArcOpen(a)) continue;
                double d = new Path2(Graph.Points(a)).Nearest(scenario.Start, out _, out var direction, out var s);
                long dm = (long)Math.Round(d * 10);
                if (dm >= best || P2.Dot(direction, heading) <= 0) continue;
                best = dm; arc = a; offset = Math.Round(s * 10) / 10;
            }
            return arc >= 0;
        }

        /// <summary>Every place a stop may stand: on the main loop of streets, clear of the corners.</summary>
        public List<PlannedStop> Sites()
        {
            Prepare();
            var sites = new List<PlannedStop>();
            for (int a = 0; a < Graph.ArcCount; a++)
            {
                double room = Graph.Length(a) - 2 * StopMarginM;
                if (!_core[a] || room < 0) continue;
                int count = 1 + (int)(room / StopSpacingM);
                for (int i = 0; i < count; i++)
                {
                    double offset = Math.Round((StopMarginM + room * (i + 0.5) / count) * 10) / 10;
                    sites.Add(new PlannedStop(a, offset, Name(a, offset)));
                }
            }
            return sites;
        }

        P2 PointOn(int arc, double offset) => new Path2(Graph.Points(arc)).At(offset, out _);

        string Name(int arc, double offset)
        {
            var at = PointOn(arc, offset);
            string name = null; double best = NameReachM;
            if (_landmarks != null)
                foreach (var mark in _landmarks)
                {
                    double d = P2.Distance(mark.At, at);
                    if (mark.StopName != null && d < best) { best = d; name = mark.StopName; }
                }
            if (name != null) return name;
            return Spoken(arc) ?? (_plan != null ? _plan.DistrictAt(at).Name : Graph.EdgeOf(arc).Name);
        }

        // only the masterplan's own streets have names a person would say
        string Spoken(int arc)
        {
            var edge = Graph.EdgeOf(arc);
            return edge.Class == RoadClass.Arterial || edge.Class == RoadClass.Route ? edge.Name : null;
        }

        // ------------------------------------------------------------ the way back after a wrong turn

        /// <summary>
        /// The way from where a bus is to a point of its route, over corners it can take (no U-turn). The route itself is not
        /// touched: this is only what the navigator says until the bus is on it again. Null when there is no way.
        /// </summary>
        /// <param name="routeArcs">The arcs of the route, in order.</param>
        /// <param name="to">The point of the route to rejoin at, and the way the route runs there.</param>
        public PlannedRoute WayBack(P2 from, P2 heading, IReadOnlyList<int> routeArcs, P2 to, P2 toward)
        {
            Prepare();
            int goal = -1;
            double best = double.MaxValue;
            foreach (int a in routeArcs)
            {
                double d = new Path2(Lane(a)).Nearest(to, out _, out var direction, out _);
                if (P2.Dot(direction, toward) > 0 && d < best) { best = d; goal = a; }
            }
            if (goal < 0) return null;

            // the street the bus is on; where there is no way on from it, the nearest one from which every street is reached
            List<int> arcs = null;
            int start = -1;
            P2 on = from, rejoin = to;
            for (int pass = 0; pass < 2 && arcs == null; pass++)
            {
                start = -1; best = double.MaxValue;
                for (int a = 0; a < Graph.ArcCount; a++)
                {
                    if (pass == 0 ? _next[a].Count == 0 : !_core[a]) continue;
                    var points = Graph.Points(a);
                    if (Far(points, from, Graph.Length(a) + 90)) continue;
                    double d = new Path2(points).Nearest(from, out _, out var direction, out _);
                    if (P2.Dot(direction, heading) < 0.3) d += 30;        // a street the bus is across or against, only when there is no other
                    if (d < best) { best = d; start = a; }
                }
                if (start < 0) continue;
                new Path2(Lane(start)).Nearest(from, out on, out _, out double fromS);
                new Path2(Lane(goal)).Nearest(to, out rejoin, out _, out double toS);
                if (start == goal && toS > fromS + 5) { arcs = new List<int> { start }; continue; }
                double shortest = double.MaxValue;
                foreach (int b in _next[start])
                {
                    var came = Search(b, new HashSet<int>(), out var metres);
                    if (goal != b && came[goal] < 0) continue;
                    double length = goal == b ? 0 : metres[goal] + Graph.Length(b);
                    if (length >= shortest) continue;
                    shortest = length;
                    var path = new List<int>();
                    for (int a = goal; a != b; a = came[a]) path.Add(a);
                    path.Add(b); path.Add(start);
                    path.Reverse();
                    arcs = path;
                }
            }
            if (arcs == null) return null;

            var whole = new Path2(Trace(arcs, out var junctions, out _, out double tightest));
            double begin = Along(whole, on, 0);
            double end = Along(whole, rejoin, arcs.Count > 1 ? Math.Max(begin, junctions[junctions.Length - 1]) : begin);
            if (end <= begin + 1) end = whole.Length;
            var turns = Instructions(arcs, junctions, begin, end);
            return new PlannedRoute { Arcs = arcs, Line = Slice(whole, begin, end), LengthM = end - begin, TightestRadiusM = tightest, Stops = new List<PlannedStop>(), Turns = turns };
        }

        static bool Far(IReadOnlyList<P2> points, P2 p, double reach)
        {
            double dx = points[0].X - p.X, dz = points[0].Z - p.Z;
            return dx * dx + dz * dz > reach * reach;
        }

        // ------------------------------------------------------------ the line and what the navigator says

        /// <summary>Turns a chain of arcs and its stops into a route. <see cref="Plan"/> ends here; so do tests and hand-made routes.</summary>
        public PlannedRoute Build(string scenarioId, int seed, IReadOnlyList<int> arcs, double startOffsetM, IReadOnlyList<PlannedStop> stops)
        {
            var whole = new Path2(Trace(arcs, out var junctions, out _, out double tightest));
            var first = new Path2(Lane(arcs[0]));
            double start = 0;
            if (startOffsetM > 0) whole.Nearest(first.At(Math.Min(first.Length, startOffsetM), out _), out _, out _, out start);

            var placed = new List<PlannedStop>();
            double after = start; int k = 0;
            foreach (var stop in stops)
            {
                // the stop is looked for only from its own arc on, so a lane crossing earlier cannot claim it
                while (k < arcs.Count - 1 && arcs[k] != stop.Arc) k++;
                if (k > 0) after = Math.Max(after, junctions[k - 1]);
                var lane = new Path2(Lane(stop.Arc));
                var at = lane.At(stop.OffsetM * lane.Length / Graph.Length(stop.Arc), out _);
                var copy = stop;
                after = Along(whole, at, after);
                copy.DistanceM = after - start;
                placed.Add(copy);
            }
            double end = Math.Min(whole.Length, (placed.Count > 0 ? placed[placed.Count - 1].DistanceM + start : whole.Length) + PastLastStopM);

            var turns = Instructions(arcs, junctions, start, end);
            foreach (var stop in placed) turns.Add(new Maneuver(TurnKind.Stop, stop.DistanceM, stop.Name));
            turns.Sort((a, b) => a.DistanceM.CompareTo(b.DistanceM));

            var route = new PlannedRoute
            {
                ScenarioId = scenarioId, Seed = seed, Arcs = new List<int>(arcs), Line = Slice(whole, start, end),
                LengthM = end - start, TightestRadiusM = tightest, Stops = placed, Turns = turns
            };
            var hash = new RoadGraph.Fnv();
            foreach (var p in route.Line) hash.Point(p);
            foreach (var s in route.Stops) hash.Add((long)Math.Round(s.DistanceM * 10));
            route.Hash = hash.ToString();
            return route;
        }

        // what is said at each junction between two distances of the line, measured from the first
        List<Maneuver> Instructions(IReadOnlyList<int> arcs, double[] junctions, double start, double end)
        {
            var turns = new List<Maneuver>();
            for (int i = 1; i < arcs.Count; i++)
            {
                var others = new List<double>();
                foreach (int other in Graph.Out(Graph.From(arcs[i])))
                    if (other != arcs[i] && other != RoadGraph.Twin(arcs[i - 1]) && Graph.EdgeOf(other).Width >= Options.MinWidthM)
                        others.Add(Graph.TurnDegrees(arcs[i - 1], other));
                var kind = TurnGuide.Classify(Graph.TurnDegrees(arcs[i - 1], arcs[i]), others);
                double at = junctions[i - 1] - start;
                if (kind != null && at > 0 && at + start < end) turns.Add(new Maneuver(kind.Value, at, Spoken(arcs[i])));
            }
            return turns;
        }

        // distance along the path of a point on it, the first time it is passed after a given distance
        static double Along(Path2 path, P2 p, double after)
        {
            double s = 0, best = double.MaxValue, at = after;
            var points = path.Points;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                P2 a = points[i], ab = points[i + 1] - a;
                double length = ab.Length;
                if (s + length >= after && length > 1e-6)
                {
                    double t = Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / (length * length)));
                    double d = P2.Distance(p, a + ab * t);
                    if (d < best) { best = d; at = Math.Max(after, s + length * t); }
                    else if (best < 1 && d > 3) break;
                }
                s += length;
            }
            return at;
        }

        static List<P2> Slice(Path2 path, double from, double to)
        {
            var line = new List<P2> { path.At(from, out _) };
            double s = 0;
            for (int i = 0; i < path.Points.Count; i++)
            {
                if (i > 0) s += P2.Distance(path.Points[i - 1], path.Points[i]);
                if (s > from + 0.05 && s < to - 0.05) line.Add(path.Points[i]);
            }
            line.Add(path.At(to, out _));
            return line;
        }

        // the street's middle line moved into the right-hand lane
        List<P2> Lane(int arc)
        {
            var points = Graph.Points(arc);
            var lane = new List<P2>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                var before = i > 0 ? (points[i] - points[i - 1]).Normalized : (points[1] - points[0]).Normalized;
                var after = i + 1 < points.Count ? (points[i + 1] - points[i]).Normalized : before;
                var normal = (before.Right + after.Right).Normalized;
                double stretch = Math.Max(0.5, P2.Dot(normal, before.Right));
                lane.Add(points[i] + normal * (Options.LaneOffsetM / stretch));
            }
            return lane;
        }

        /// <summary>The lanes of a chain of arcs as one smooth line.</summary>
        /// <param name="junctions">For each junction passed, the distance along the line where its bend begins.</param>
        /// <param name="tangents">How much straight each of those bends takes on either side of the corner.</param>
        /// <param name="tightest">The smallest radius of any bend.</param>
        List<P2> Trace(IReadOnlyList<int> arcs, out double[] junctions, out double[] tangents, out double tightest)
        {
            var corners = new List<P2>(Lane(arcs[0]));
            var at = new P2[arcs.Count - 1];
            for (int k = 1; k < arcs.Count; k++)
            {
                var lane = Lane(arcs[k]);
                P2 a = corners[corners.Count - 2], b = corners[corners.Count - 1], c = lane[0], d = lane[1];
                P2 r = (b - a).Normalized, s = (d - c).Normalized;
                double den = r.X * s.Z - r.Z * s.X;
                var corner = (b + c) * 0.5;
                if (Math.Abs(den) > 0.05)
                {
                    var o = c - a;
                    var cross = a + r * ((o.X * s.Z - o.Z * s.X) / den);
                    if (P2.Distance(cross, corner) < 2 * RoadGraph.MergeM) corner = cross;
                }
                corners[corners.Count - 1] = corner;
                at[k - 1] = corner;
                for (int i = 1; i < lane.Count; i++) corners.Add(lane[i]);
            }

            var simple = Simplify(corners, 0.3);
            MakeRoom(simple);
            var line = Fillet(simple, out var bends);
            tightest = double.MaxValue;
            foreach (var bend in bends) tightest = Math.Min(tightest, bend.RadiusM);
            var path = new Path2(line);
            junctions = new double[at.Length]; tangents = new double[at.Length];
            double after = 0;
            for (int k = 0; k < at.Length; k++)
            {
                bool bent = false;
                foreach (var bend in bends)
                    if (P2.Distance(bend.Corner, at[k]) < 0.01) { junctions[k] = bend.StartM; tangents[k] = bend.TangentM; bent = true; break; }
                if (!bent) junctions[k] = Along(path, at[k], after);
                after = junctions[k];
            }
            return line;
        }

        // a street that wanders a little just before or after a sharp corner would leave the corner no straight to bend from
        void MakeRoom(List<P2> line)
        {
            double Turn(int i) => Math.Abs(RoadGraph.Signed(line[i] - line[i - 1], line[i + 1] - line[i]));
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 1; i + 1 < line.Count && !changed; i++)
                {
                    double size = Turn(i);
                    if (size <= 20) continue;
                    double need = 2 * Options.TurnRadiusM * Math.Tan(size * Math.PI / 360) + 2;
                    foreach (int j in new[] { i + 1, i - 1 })
                    {
                        if (j <= 0 || j >= line.Count - 1 || P2.Distance(line[i], line[j]) >= need || Turn(j) >= 10) continue;
                        line.RemoveAt(j);
                        changed = true;
                        break;
                    }
                }
            }
        }

        // Douglas-Peucker: points that bend the line by less than the tolerance would only shorten the corners next to them
        static List<P2> Simplify(List<P2> points, double tolerance)
        {
            var keep = new bool[points.Count];
            keep[0] = keep[points.Count - 1] = true;
            var spans = new Stack<(int A, int B)>();
            spans.Push((0, points.Count - 1));
            while (spans.Count > 0)
            {
                var (a, b) = spans.Pop();
                P2 from = points[a], along = points[b] - points[a];
                double len2 = P2.Dot(along, along), worst = tolerance;
                int at = -1;
                for (int i = a + 1; i < b; i++)
                {
                    double t = len2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(points[i] - from, along) / len2));
                    double d = P2.Distance(points[i], from + along * t);
                    if (d > worst) { worst = d; at = i; }
                }
                if (at < 0) continue;
                keep[at] = true;
                spans.Push((a, at)); spans.Push((at, b));
            }
            var result = new List<P2>();
            for (int i = 0; i < points.Count; i++) if (keep[i]) result.Add(points[i]);
            return result;
        }

        // rounds every corner with the turning radius (less where there is no room) and samples the line finely
        List<P2> Fillet(List<P2> corners, out List<(P2 Corner, double StartM, double TangentM, double RadiusM)> bends)
        {
            bends = new List<(P2, double, double, double)>();
            var line = new List<P2> { corners[0] };
            double length = 0;
            void Add(P2 p)
            {
                double d = P2.Distance(line[line.Count - 1], p);
                if (d < 0.02) return;
                length += d; line.Add(p);
            }
            void Straight(P2 to)
            {
                var from = line[line.Count - 1];
                int steps = (int)Math.Ceiling(P2.Distance(from, to) / 2);
                for (int i = 1; i <= steps; i++) Add(from + (to - from) * ((double)i / steps));
            }
            for (int i = 1; i + 1 < corners.Count; i++)
            {
                P2 v = corners[i], into = (v - corners[i - 1]).Normalized, away = (corners[i + 1] - v).Normalized;
                double turn = RoadGraph.Signed(into, away) * Math.PI / 180, size = Math.Abs(turn);
                if (size < 0.004) { Straight(v); continue; }
                double tangent = Options.TurnRadiusM * Math.Tan(size * 0.5);
                double room = P2.Dot(v - line[line.Count - 1], into);
                double next = P2.Distance(v, corners[i + 1]) * (i + 2 == corners.Count ? 1 : 0.5);
                tangent = Math.Max(0, Math.Min(tangent, Math.Min(room, next)));
                double radius = tangent / Math.Tan(size * 0.5);
                var start = v - into * tangent;
                Straight(start);
                bends.Add((v, length, tangent, radius));
                double side = Math.Sign(turn);                       // +1 bends to the right
                var centre = start + into.Right * (side * radius);
                var spoke = start - centre;
                int steps = Math.Max(1, (int)Math.Ceiling(size / (1.5 * Math.PI / 180)));
                for (int step = 1; step <= steps; step++)
                {
                    double a = turn * step / steps, cos = Math.Cos(a), sin = Math.Sin(a);
                    // a heading grows to the right: from +z toward +x
                    Add(centre + new P2(spoke.X * cos + spoke.Z * sin, spoke.Z * cos - spoke.X * sin));
                }
            }
            Straight(corners[corners.Count - 1]);
            return line;
        }
    }
}
