using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TerribleTransit.CityGen
{
    public static partial class Signage
    {
        /// <summary>The tile size the budget is kept in; CityWorld streams the same squares.</summary>
        public const double TileM = 128;
        /// <summary>No tile carries more sign triangles than this at lod 0: the lowest-priority signs are left out.</summary>
        public const int TileTriangleBudget = 18000;
        /// <summary>Clear distance between any sign and the edge of any carriageway.</summary>
        public const double KerbClearance = 0.12;
        const float TallOverCap = 1.65f;     // fascia height over cap height: room for accents

        public static List<SignSpec> Plan(CityPlan plan, IReadOnlyList<StopSite> stops) => new Planner(plan, stops ?? new StopSite[0]).Run();

        sealed class Junction
        {
            public P2 At;
            public int A, B;
            public double SA, SB;       // distance along each road
        }

        sealed partial class Planner
        {
            readonly CityPlan _city;
            readonly IReadOnlyList<StopSite> _stops;
            readonly int _seed;
            /// <summary>Businesses follow the detail seed: it re-lets the shops without moving a wall.</summary>
            readonly int _detail;
            readonly Path2[] _paths;
            readonly string[] _names;
            readonly Path2 _street;
            readonly SpatialHash _buildings = new SpatialHash(), _taken = new SpatialHash();
            readonly Dictionary<long, List<P2>> _props = new Dictionary<long, List<P2>>();
            readonly Dictionary<long, List<int>> _segments = new Dictionary<long, List<int>>();
            readonly List<(P2 A, P2 B, double Half)> _segment = new List<(P2, P2, double)>();
            // Accepted signs with their priority: the budget drops the highest numbers first.
            readonly List<(SignSpec Sign, int Priority)> _signs = new List<(SignSpec, int)>();
            readonly List<Junction> _junctions = new List<Junction>();

            public Planner(CityPlan city, IReadOnlyList<StopSite> stops)
            {
                _city = city; _stops = stops; _seed = SeedOf(city);
                var config = city.Manifest != null ? city.Manifest.Config : null;
                _detail = config != null && config.DetailSeed != 0 ? config.DetailSeed : _seed;
                _paths = new Path2[city.Roads.Count];
                for (int i = 0; i < _paths.Length; i++) _paths[i] = new Path2(city.Roads[i].Points);
                _street = _paths[0];
                _names = StreetNames(city);
                foreach (var b in city.Buildings) _buildings.Add(b.Footprint);
                foreach (var p in city.Props)
                {
                    if (p.Kind == PropKind.ForestTree || p.Kind == PropKind.Car) continue;
                    long key = Cell(p.At.X, p.At.Z, 8);
                    if (!_props.TryGetValue(key, out var list)) _props[key] = list = new List<P2>();
                    list.Add(p.At);
                }
                foreach (var road in city.Roads)
                    for (int k = 0; k + 1 < road.Points.Count; k++)
                    {
                        P2 a = road.Points[k], b = road.Points[k + 1];
                        double half = road.Width * 0.5, reach = half + 4;
                        for (int x = (int)Math.Floor((Math.Min(a.X, b.X) - reach) / 24); x <= (int)Math.Floor((Math.Max(a.X, b.X) + reach) / 24); x++)
                            for (int z = (int)Math.Floor((Math.Min(a.Z, b.Z) - reach) / 24); z <= (int)Math.Floor((Math.Max(a.Z, b.Z) + reach) / 24); z++)
                            {
                                long key = ((long)x << 32) ^ (uint)z;
                                if (!_segments.TryGetValue(key, out var list)) _segments[key] = list = new List<int>();
                                list.Add(_segment.Count);
                            }
                        _segment.Add((a, b, half));
                    }
            }

            public List<SignSpec> Run()
            {
                StopFurniture();
                FindJunctions();
                RoadSigns();
                StreetPlates();
                Speeds();
                OneWays();
                ParkingSigns();
                Warnings();
                Roadworks();
                Adverts();
                Wayfinders();
                Fascias();
                return Budget();
            }

            static P2 PostOf(SignSpec s)
            {
                if (s.Kind == SignKind.Direction) return s.At - s.Footprint.AxisX * (s.Width * 0.5 - 0.15);
                if (s.Kind == SignKind.StreetName) return s.At + s.Footprint.AxisX * ((s.Value & 2) != 0 ? s.Width * 0.5 + 0.04 : -0.04 - s.Width * 0.5);
                return s.At;
            }

            static long Cell(double x, double z, double size) => ((long)(int)Math.Floor(x / size) << 32) ^ (uint)(int)Math.Floor(z / size);

            CityRandom Random(P2 at, int salt) => new CityRandom(_seed, CityStream.Detail, CityRandom.Id(at, salt));

            static double YawOf(P2 forward) => Math.Atan2(forward.X, forward.Z) * 180 / Math.PI;

            /// <summary>Distance from the nearest carriageway edge; negative on a road. Exact within 4 m of one.</summary>
            double Edge(P2 p)
            {
                double best = double.MaxValue;
                if (_segments.TryGetValue(Cell(p.X, p.Z, 24), out var list))
                    foreach (int i in list) best = Math.Min(best, SegmentDistance(p, _segment[i].A, _segment[i].B) - _segment[i].Half);
                return best;
            }

            double BaseAt(P2 p)
            {
                double d = _street.Distance(p);
                return d >= 3.8 && d <= 8.3 ? 0.15 : 0.0;
            }

            SignSpec Make(SignKind kind, P2 at, double yaw, string text = null, int value = 0)
            {
                var t = TypeOf(kind);
                return new SignSpec
                {
                    Kind = kind, At = at, Yaw = yaw, BaseY = BaseAt(at), Width = t.Width, Height = t.Height, Bottom = t.Bottom,
                    Text = text, Value = value, Background = t.Background, Ink = t.Ink
                };
            }

            bool OnOpenGround(in OBB box)
            {
                var c = box.Corners();
                for (int i = 0; i < 4; i++)
                    if (Edge(c[i]) < KerbClearance || Edge((c[i] + c[(i + 1) % 4]) * 0.5) < KerbClearance) return false;
                if (Edge(box.Center) < KerbClearance) return false;
                var carriage = Carriageway.For(_city);
                foreach (var p in c) if (carriage.InCorner(p)) return false;
                var at = box.Center;
                if (Math.Abs(at.Z - _city.Masterplan.RailZ) < 6) return false;
                // Bridges carry nothing but the route's own furniture.
                if (Math.Abs(at.Z - Masterplan.RiverZ(at.X)) < _city.Masterplan.RiverHalfWidth + 3) return false;
                return true;
            }

            bool PropNear(in OBB box)
            {
                int cx = (int)Math.Floor(box.Center.X / 8), cz = (int)Math.Floor(box.Center.Z / 8);
                var grown = box.Grow(0.45);
                P2 ax = grown.AxisX, az = grown.AxisZ;
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                        if (_props.TryGetValue(((long)x << 32) ^ (uint)z, out var list))
                            foreach (var p in list)
                                if (Math.Abs(P2.Dot(p - grown.Center, ax)) < grown.Width * 0.5 && Math.Abs(P2.Dot(p - grown.Center, az)) < grown.Depth * 0.5)
                                    return true;
                return false;
            }

            /// <summary>Adds street furniture if its spot is free.</summary>
            bool Try(SignSpec s, int priority)
            {
                // a post on a square junction corner steps back with the rounded kerb
                var post = PostOf(s);
                s.At += Carriageway.For(_city).Kerbside(post, 0.4) - post;
                var box = s.Footprint;
                if (InWalkway(PostOf(s)) || !OnOpenGround(box) || _buildings.Overlaps(box.Grow(0.1)) || _taken.Overlaps(box.Grow(0.15)) || PropNear(box)) return false;
                Add(s, priority);
                return true;
            }

            /// <summary>The walking middle of the route's pavements: no post goes there.</summary>
            bool InWalkway(P2 p)
            {
                double d = _street.Distance(p);
                return d > 5.3 && d < 7.7;
            }

            void Add(SignSpec s, int priority)
            {
                _taken.Add(s.Footprint);
                _signs.Add((s, priority));
            }

            // ------------------------------------------------------------ stops

            void StopFurniture()
            {
                var names = StopNames(_city, _stops, _names);
                int line = LineNumber(_city);
                // The stops in driving order, for the route boards.
                var order = new List<(double S, int Index)>();
                for (int i = 0; i < _stops.Count; i++) { _street.Nearest(_stops[i].At, out _, out _, out var s); order.Add((s, i)); }
                order.Sort((a, b) => a.S.CompareTo(b.S));
                var list = new string[order.Count];
                for (int i = 0; i < order.Count; i++) list[i] = names[order[i].Index];
                string all = string.Join("\n", list);

                // Where the game puts its shelter and bench: nothing of ours goes there.
                foreach (var (s, _) in order)
                {
                    var p = _street.At(s, out var d);
                    _taken.Add(new OBB(p + d.Right * 5.45, 2.0, 4.6, YawOf(d)));
                    var q = _street.At(s - 4.2, out var e);
                    _taken.Add(new OBB(q + e.Right * 6.2, 0.9, 2.0, YawOf(e)));
                }

                for (int i = 0; i < order.Count; i++)
                {
                    double s = order[i].S;
                    string name = list[i];

                    // 3.5 m past the stop point, further along (or back) where a crossing road takes that spot.
                    foreach (double step in FlagSteps)
                    {
                        var p = _street.At(s + step, out var d);
                        var right = d.Right;
                        var post = p + right * 4.3;
                        var flag = Make(SignKind.StopFlag, post + right * 0.38, YawOf(d), name, line);
                        flag.Depth = 0.1f;
                        var table = Make(SignKind.Timetable, post + right * 0.09, YawOf(right * -1), name, line);
                        table.Depth = 0.06f;
                        if (!Free(flag) || !Free(table)) continue;
                        Add(flag, 0);
                        _signs.Add((table, 0));     // shares the flag's post
                        break;
                    }

                    foreach (double step in BoardSteps)
                    {
                        var q = _street.At(s + step, out var e);
                        var board = Make(SignKind.RouteBoard, q + e.Right * 4.45, YawOf(e.Right * -1), "LINKA " + line + "\n" + all, i);
                        board.Text2 = name;
                        if (!Free(board) || _taken.Overlaps(board.Footprint.Grow(0.1))) continue;
                        Add(board, 0);
                        break;
                    }

                }

                // One advertising panel behind each stop, after all the stops' own furniture stands.
                foreach (var (s, _) in order)
                    for (double back = 8.5; back <= 28; back += 1.5)
                        if (Advert(s - back, 1, 1)) break;
            }

            /// <summary>An advert this close along the kerb to a stop's flag or route board hides it, or is hidden by it.</summary>
            const double AdvertClearOfStop = 8;

            static readonly double[] FlagSteps = { 3.5, 4.5, 6, 7.5, 9, 11, -3, -6, -9, 14, -12, 18, -16, 24, -22, 30 };
            // The first step keeps a board clear of the docked bus's front door (about 6 m past the stop point, the panel is 2.4 m wide).
            static readonly double[] BoardSteps = { 10, 12, -6.5, -10, 15, -13, 20, -18, 26, -24, 32 };

            /// <summary>Stop furniture goes up whatever trees and lamps are about, but never on a road or in a wall.</summary>
            bool Free(SignSpec s)
            {
                var box = s.Footprint;
                var c = box.Corners();
                for (int i = 0; i < 4; i++)
                    if (Edge(c[i]) < KerbClearance || Edge((c[i] + c[(i + 1) % 4]) * 0.5) < KerbClearance) return false;
                return Edge(box.Center) >= KerbClearance && !_buildings.Overlaps(box);
            }

            bool Advert(double s, int side, int priority)
            {
                var p = _street.At(s, out var d);
                var at = p + d.Right * (side * 4.75);
                var random = Random(at, 21);
                var h = side > 0 ? d : d * -1;
                var sign = Make(SignKind.AdPanel, at, YawOf(h), random.Pick(Campaigns), random.Int(0, 3));
                sign.Text2 = random.Pick(Campaigns);
                foreach (var (other, _) in _signs)
                    if ((other.Kind == SignKind.RouteBoard || other.Kind == SignKind.StopFlag)
                        && P2.Distance(other.At, at) < AdvertClearOfStop) return false;
                return Try(sign, priority);
            }

            void Adverts()
            {
                for (double s = 70; s < _street.Length - 40; s += 190)
                {
                    int side = ((int)(s / 190) & 1) == 0 ? 1 : -1;
                    for (int k = 0; k < 6; k++)
                        if (Advert(s + k * 3, side, 4)) break;
                }
            }

            // ------------------------------------------------------------ junctions

            static int Rank(Road road) => road.Class == RoadClass.Route || road.Class == RoadClass.Arterial ? 3
                : road.Class == RoadClass.Secondary ? 2 : 1;

            static double Half(Road road) => road.Class == RoadClass.Route ? 3.8 : road.Width * 0.5;

            void FindJunctions()
            {
                var roads = _city.Roads;
                var bounds = new (double X0, double Z0, double X1, double Z1)[roads.Count];
                for (int i = 0; i < roads.Count; i++)
                {
                    double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                    foreach (var p in roads[i].Points) { x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z); }
                    bounds[i] = (x0 - 3, z0 - 3, x1 + 3, z1 + 3);
                }
                for (int a = 0; a < roads.Count; a++)
                    for (int b = a + 1; b < roads.Count; b++)
                    {
                        if (bounds[a].X1 < bounds[b].X0 || bounds[b].X1 < bounds[a].X0 || bounds[a].Z1 < bounds[b].Z0 || bounds[b].Z1 < bounds[a].Z0) continue;
                        var pa = roads[a].Points; var pb = roads[b].Points;
                        double sa = 0;
                        for (int i = 0; i + 1 < pa.Count; sa += P2.Distance(pa[i], pa[i + 1]), i++)
                        {
                            double sb = 0;
                            for (int j = 0; j + 1 < pb.Count; sb += P2.Distance(pb[j], pb[j + 1]), j++)
                            {
                                P2 u = pa[i + 1] - pa[i], v = pb[j + 1] - pb[j], w = pb[j] - pa[i];
                                double lu = u.Length, lv = v.Length, cross = u.X * v.Z - u.Z * v.X;
                                if (Math.Abs(cross) < 0.45 * lu * lv) continue;
                                double t = (w.X * v.Z - w.Z * v.X) / cross, r = (w.X * u.Z - w.Z * u.X) / cross;
                                // Streets stop a little short of, or run a little past, what they meet.
                                if (t < -2.5 / lu || t > 1 + 2.5 / lu || r < -2.5 / lv || r > 1 + 2.5 / lv) continue;
                                var at = pa[i] + u * t;
                                bool seen = false;
                                foreach (var other in _junctions)
                                    if (P2.Distance(other.At, at) < 9) { seen = true; break; }
                                if (!seen) _junctions.Add(new Junction { At = at, A = a, B = b, SA = sa + t * lu, SB = sb + r * lv });
                            }
                        }
                    }
            }

            /// <summary>
            /// Where a driver heading for distance <paramref name="s"/> of a road is, <paramref name="back"/> metres before
            /// it: the kerb on the right and the heading there. False when the road does not come from that side.
            /// </summary>
            bool Approach(int road, double s, int way, double back, double outward, out P2 at, out P2 heading)
            {
                var path = _paths[road];
                double from = s - way * back;
                at = default; heading = default;
                if (from < 1 || from > path.Length - 1) return false;
                var p = path.At(from, out var d);
                heading = way > 0 ? d : d * -1;
                at = p + heading.Right * (Half(_city.Roads[road]) + outward);
                return true;
            }

            /// <summary>Places a sign for that driver, stepping back along the road until the kerb is free.</summary>
            bool Roadside(SignKind kind, int road, double s, int way, double back, int priority, string text = null, int value = 0)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (!Approach(road, s, way, back + k * 2.5, 0.55, out var at, out var h)) return false;
                    var sign = Make(kind, at, YawOf(h), text, value);
                    if (kind == SignKind.Roadworks) { sign = Make(kind, at + h.Right * 0.3, YawOf(h), text, value); sign.Depth = 0.5f; }
                    if (Try(sign, priority)) return true;
                }
                return false;
            }

            void RoadSigns()
            {
                foreach (var j in _junctions)
                {
                    var a = _city.Roads[j.A]; var b = _city.Roads[j.B];
                    int ra = Rank(a), rb = Rank(b);
                    var random = Random(j.At, 31);
                    foreach (int way in new[] { -1, 1 })
                    {
                        Leg(j.A, j.SA, way, ra, rb, Half(b), j.At, ref random);
                        Leg(j.B, j.SB, way, rb, ra, Half(a), j.At, ref random);
                    }
                }
            }

            void Leg(int road, double s, int way, int rank, int other, double otherHalf, P2 junction, ref CityRandom random)
            {
                double roll = random.Value();
                // The route's cross streets must clear its pavement.
                double back = otherHalf + (otherHalf < 4 ? 6.5 : 3.0);
                if (rank < other)
                {
                    bool halt = _city.Masterplan.TypeAt(junction) == DistrictType.Historic && roll < 0.35;
                    Roadside(halt ? SignKind.Stop : SignKind.GiveWay, road, s, way, back, 1);
                    return;
                }
                if (rank >= 2 && other >= 2)
                {
                    if (rank >= 3 && other >= 3) Directions(road, s, way, junction);
                    if (roll < 0.5) Roadside(SignKind.PedestrianCrossing, road, s, way, back, 2);
                }
                else if (rank > other && rank >= 2)
                {
                    if (roll < 0.22) Roadside(SignKind.PriorityRoad, road, s, way, back + 9, 2);
                    else if (roll < 0.34) Roadside(SignKind.PedestrianCrossing, road, s, way, back, 2);
                }
            }

            void Directions(int road, double s, int way, P2 junction)
            {
                if (!Approach(road, s, way, 30, 0, out var from, out var h)) return;
                var lines = new string[3];
                var near = new double[] { double.MaxValue, double.MaxValue, double.MaxValue };
                void Offer(string name, P2 to)
                {
                    var v = to - junction;
                    double distance = v.Length;
                    if (name == null || distance < 70) return;
                    double ahead = P2.Dot(v, h) / distance, side = P2.Dot(v, h.Right) / distance;
                    if (ahead < -0.5) return;
                    int slot = ahead > 0.77 ? 0 : side < 0 ? 1 : 2;
                    if (distance >= near[slot]) return;
                    near[slot] = distance; lines[slot] = name;
                }
                foreach (var t in Targets()) Offer(t.Name, t.At);
                Offer("CENTRUM", new P2(40, 320));

                var text = "";
                int count = 0;
                for (int slot = 0; slot < 3; slot++)
                {
                    if (lines[slot] == null || text.Contains(lines[slot])) continue;
                    text += (count++ > 0 ? "\n" : "") + (slot == 0 ? "↑ " : slot == 1 ? "← " : "→ ") + lines[slot];
                }
                if (count == 0) return;
                var type = TypeOf(SignKind.Direction);
                for (int k = 0; k < 4; k++)
                {
                    if (!Approach(road, s, way, 30 + k * 4, 0.25 + type.Width * 0.5, out var at, out var heading)) return;
                    var sign = Make(SignKind.Direction, at, YawOf(heading), text);
                    sign.Height = 0.12f + 0.34f * count;
                    bool crowded = false;
                    foreach (var (other, _) in _signs)
                        if (other.Kind == SignKind.Direction && P2.Distance(other.At, at) < 45) { crowded = true; break; }
                    if (crowded || Try(sign, 1)) return;
                }
            }

            // ------------------------------------------------------------ wayfinding

            /// <summary>What signs point to: the major landmarks by their stop names, and the parks.</summary>
            List<(string Name, P2 At, bool Park)> Targets()
            {
                var targets = new List<(string, P2, bool)>();
                foreach (var l in _city.Landmarks)
                    if (l.Major) targets.Add(((l.StopName ?? l.Name).ToUpperInvariant(), l.At, false));
                foreach (var zone in _city.Zones)
                    if (zone.IsPark) targets.Add((zone.Name.ToUpperInvariant(), Poly.Centroid(zone.Outline), true));
                return targets;
            }

            /// <summary>Small stacked blades at the route's kerb, facing the traffic, to what lies near.</summary>
            void Wayfinders()
            {
                var targets = Targets();
                var recent = new List<string>();
                var near = new List<(int Seen, double D, int Index, string Name, P2 At, bool Park)>();
                for (double s = 55; s < _street.Length - 30; s += 130)
                {
                    for (int k = 0; k < 28; k++)
                    {
                        int way = (k & 1) == 0 ? 1 : -1;
                        var p = _street.At(s + (k / 2) * 4.0, out var d);
                        var h = way > 0 ? d : d * -1;
                        var at = p + h.Right * 4.6;
                        near.Clear();
                        for (int i = 0; i < targets.Count; i++)
                        {
                            var v = targets[i].At - at;
                            double distance = v.Length;
                            if (distance < 35 || distance > 450 || P2.Dot(v, h) / distance < -0.25) continue;
                            near.Add((recent.Contains(targets[i].Name) ? 1 : 0, distance, i, targets[i].Name, targets[i].At, targets[i].Park));
                        }
                        near.Sort((a, b) => a.Seen != b.Seen ? a.Seen.CompareTo(b.Seen) : a.D != b.D ? a.D.CompareTo(b.D) : a.Index.CompareTo(b.Index));

                        string text = "";
                        var names = new List<string>();
                        int parks = 0;
                        float wide = 0.8f;
                        foreach (var t in near)
                        {
                            if (names.Count == 3) break;
                            if (names.Contains(t.Name)) continue;
                            var v = (t.At - at).Normalized;
                            string line = (P2.Dot(v, h) > 0.8 ? "↑ " : P2.Dot(v, h.Right) < 0 ? "← " : "→ ") + t.Name;
                            if (t.Park) parks |= 1 << names.Count;
                            text += (names.Count > 0 ? "\n" : "") + line;
                            wide = Math.Max(wide, StrokeFont.Width(line, WayfinderCap) + 0.14f);
                            names.Add(t.Name);
                        }
                        if (names.Count == 0) break;

                        var sign = Make(SignKind.Wayfinder, at, YawOf(h), text, parks);
                        sign.Width = Math.Min(1.3f, wide);
                        sign.Height = names.Count * WayfinderPitch - 0.03f;
                        sign.Depth = 0.2f;
                        if (!InSight(sign) || !Try(sign, 1)) continue;
                        recent = names;
                        break;
                    }
                }
            }

            /// <summary>
            /// No lamp post or street tree on the reader's side of the blades (or just behind them) where it would cut
            /// across the names: the lamps and trees of a pavement stand in the same line as the sign's post.
            /// </summary>
            bool InSight(SignSpec s)
            {
                P2 facing = s.Facing, right = s.Footprint.AxisX;
                foreach (var p in _city.Props)
                {
                    bool tree = p.Kind == PropKind.TreeSmall || p.Kind == PropKind.TreeRound || p.Kind == PropKind.TreeTall;
                    if (!tree && p.Kind != PropKind.Lamp) continue;
                    var v = p.At - s.At;
                    double ahead = P2.Dot(v, facing);
                    if (ahead < -1.5 || ahead > 9) continue;
                    if (Math.Abs(P2.Dot(v, right)) < s.Width * 0.5 + (tree ? 0.9 : 0.45)) return false;
                }
                return true;
            }

            // ------------------------------------------------------------ street names

            void StreetPlates()
            {
                var done = new List<P2>();
                foreach (var j in _junctions)
                {
                    bool close = false;
                    foreach (var p in done) if (P2.Distance(p, j.At) < 36) { close = true; break; }
                    if (close || _names[j.A] == _names[j.B]) continue;
                    _paths[j.A].At(j.SA, out var da);
                    _paths[j.B].At(j.SB, out var db);
                    double cross = Math.Abs(da.X * db.Z - da.Z * db.X);
                    if (cross < 0.45) continue;
                    double outA = (Half(_city.Roads[j.A]) + 0.5) / cross, outB = (Half(_city.Roads[j.B]) + 0.5) / cross;
                    int first = Random(j.At, 41).Int(0, 3);
                    for (int k = 0; k < 4; k++)
                    {
                        int corner = (first + k) & 3;
                        double sa = (corner & 1) == 0 ? 1 : -1, sb = (corner & 2) == 0 ? 1 : -1;
                        var post = j.At + da * (outB * sa) + db * (outA * sb);
                        var plate = Blade(post, da, da * sa, _names[j.A], true);
                        if (InWalkway(post) || !Try(plate, 1)) continue;
                        post = PostOf(plate);           // it may have stepped back from a rounded corner
                        var second = Blade(post, db, db * sb, _names[j.B], false);
                        second.Bottom += second.Height + 0.04f;
                        var box = second.Footprint;
                        if (OnOpenGround(box) && !_buildings.Overlaps(box)) Add(second, 1);
                        done.Add(j.At);
                        break;
                    }
                }
            }

            /// <summary>A two-sided name blade running along <paramref name="road"/>, reaching from its post in <paramref name="away"/>.</summary>
            SignSpec Blade(P2 post, P2 road, P2 away, string name, bool posted)
            {
                const float Cap = 0.17f;
                float width = StrokeFont.Width(name, Cap) + 0.18f;
                var normal = road.Right;
                var sign = Make(SignKind.StreetName, post + away * (width * 0.5 + 0.04), YawOf(normal), name);
                sign.Width = width; sign.Depth = 0.1f; sign.BaseY = BaseAt(post);
                // Bit 0: it has a post. Bit 1: the post is at the +x end.
                bool postRight = P2.Dot(away, sign.Footprint.AxisX) < 0;
                sign.Value = (posted ? 1 : 0) | (postRight ? 2 : 0);
                return sign;
            }

            // ------------------------------------------------------------ along the roads

            void Speeds()
            {
                for (int r = 0; r < _city.Roads.Count; r++)
                {
                    var road = _city.Roads[r];
                    var path = _paths[r];
                    int rank = Rank(road);
                    if (rank < 2) continue;
                    foreach (int way in new[] { -1, 1 })
                        for (double along = way > 0 ? 42 : 150; along < path.Length - 30; along += 260)
                        {
                            double s = way > 0 ? along : path.Length - along;
                            var p = path.At(s, out _);
                            var type = _city.Masterplan.TypeAt(p);
                            int limit = type == DistrictType.Historic ? 30 : road.Class == RoadClass.Route ? 40 : 50;
                            Roadside(SignKind.SpeedLimit, r, s, way, 0, 3, null, limit);
                        }
                }
                // Thirty where a side street leaves a main road.
                foreach (var j in _junctions)
                {
                    var random = Random(j.At, 51);
                    if (!random.Chance(0.3)) continue;
                    int ra = Rank(_city.Roads[j.A]), rb = Rank(_city.Roads[j.B]);
                    if (ra == rb) continue;
                    int minor = ra < rb ? j.A : j.B;
                    double s = ra < rb ? j.SA : j.SB, clear = Half(_city.Roads[ra < rb ? j.B : j.A]) + 8;
                    foreach (int way in new[] { -1, 1 })
                        if (Roadside(SignKind.SpeedLimit, minor, s, way, -clear, 3, null, 30)) break;
                }
            }

            void OneWays()
            {
                for (int r = 1; r < _city.Roads.Count; r++)
                {
                    var road = _city.Roads[r];
                    var path = _paths[r];
                    if (road.Class != RoadClass.Local || path.Length < 34) continue;
                    var type = _city.Masterplan.TypeAt(path.At(path.Length * 0.5, out _));
                    if (type != DistrictType.Historic && type != DistrictType.Commercial) continue;
                    if (CityRandom.Id(_names[r]) % 3 != 0) continue;
                    // Traffic runs from the first point to the last.
                    Roadside(SignKind.OneWay, r, 9, 1, 0, 2);
                    Roadside(SignKind.NoEntry, r, path.Length - 9, -1, 0, 2);
                }
            }

            void ParkingSigns()
            {
                int n = 0;
                foreach (var prop in _city.Props)
                {
                    if (prop.Kind != PropKind.Car || n++ % 6 != 0) continue;
                    for (int r = 1; r < _city.Roads.Count; r++)
                    {
                        var road = _city.Roads[r];
                        if (road.Class == RoadClass.Arterial) continue;
                        double off = _paths[r].Nearest(prop.At, out _, out var d, out var s);
                        if (off > road.Width * 0.5) continue;
                        int way = P2.Dot(prop.At - _paths[r].At(s, out _), d.Right) >= 0 ? 1 : -1;
                        Roadside(SignKind.Parking, r, s, way, 4, 4);
                        break;
                    }
                }
            }

            void Warnings()
            {
                var m = _city.Masterplan;
                int children = 0, bends = 0;
                for (int r = 0; r < _city.Roads.Count; r++)
                {
                    var road = _city.Roads[r];
                    var path = _paths[r];
                    for (double s = 4; s < path.Length - 4; s += 4)
                    {
                        P2 p = path.At(s, out _), q = path.At(s + 4, out _);
                        // The rail underpass and the river bridges, from whichever side comes to them.
                        bool rail = (p.Z - m.RailZ) * (q.Z - m.RailZ) < 0;
                        bool wetP = Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < m.RiverHalfWidth + 2;
                        bool wetQ = Math.Abs(q.Z - Masterplan.RiverZ(q.X)) < m.RiverHalfWidth + 2;
                        if (rail && !road.Name.StartsWith("Railside", StringComparison.Ordinal))
                        {
                            Roadside(SignKind.Warning, r, s, 1, 24, 2, "4,5 M", 3);
                            Roadside(SignKind.Warning, r, s + 4, -1, 24, 2, "4,5 M", 3);
                        }
                        else if (wetP != wetQ && bends < 8 && Roadside(SignKind.Warning, r, wetQ ? s : s + 4, wetQ ? 1 : -1, 14, 3, null, 2)) bends++;
                    }
                }
                foreach (var block in _city.Blocks)
                {
                    if (block.Use != BlockUse.Park || children >= 10) continue;
                    var centre = Poly.Centroid(block.Outline);
                    for (int r = 1; r < _city.Roads.Count; r++)
                    {
                        double d = _paths[r].Nearest(centre, out _, out _, out var s);
                        if (d > 45) continue;
                        if (Roadside(SignKind.Warning, r, s, 1, 16, 3, null, 1)) { children++; break; }
                    }
                }
            }

            void Roadworks()
            {
                var streets = new List<int>();
                for (int r = 1; r < _city.Roads.Count; r++)
                    if (_city.Roads[r].Class == RoadClass.Local && _paths[r].Length > 50) streets.Add(r);
                var random = new CityRandom(_seed, CityStream.Detail, CityRandom.Id("roadworks"));
                for (int i = 0, placed = 0; i < 40 && placed < 6 && streets.Count > 0; i++)
                {
                    int r = streets[random.Int(0, streets.Count - 1)];
                    if (Roadside(SignKind.Roadworks, r, _paths[r].Length * 0.5, 1, 0, 2)) placed++;
                }
            }

            // ------------------------------------------------------------ shop fascias

            static readonly Business Station = new Business
            {
                Name = "HLAVNÍ NÁDRAŽÍ", Trade = "", Category = BusinessCategory.Services, Icon = BusinessIcon.Clock,
                Back = Palette.GlassDeep, Ink = Palette.Cream, Accent = Palette.Butter, Style = SignStyle.Framed
            };

            static readonly Business Store = new Business
            {
                Name = "KORUNA", Trade = "OBCHODNÍ DŮM", Category = BusinessCategory.Clothing, Icon = BusinessIcon.Diamond,
                Back = Palette.DarkTimber, Ink = Palette.Cream, Accent = Palette.Butter, Style = SignStyle.Cornice,
                Lettering = Lettering.Raised, Extras = StorefrontExtras.Display | StorefrontExtras.Awning | StorefrontExtras.Lamps
            };

            /// <summary>Which businesses a building may carry and how large; false for families without shop fronts.</summary>
            static bool FasciaRule(BuildingSpec b, out double chance, out BusinessCategory? only, out int slots, out float cap, out float vMax,
                                   out Business own)
            {
                double w = b.Footprint.Width;
                bool trade = b.District == DistrictType.Commercial || b.District == DistrictType.Historic || b.District == DistrictType.Waterfront;
                chance = 0; only = null; slots = 1; cap = 0.46f; vMax = 6.5f; own = null;
                switch (b.Family)
                {
                    case Family.Commercial: chance = 0.95; slots = w >= 15 ? 2 : 1; break;
                    case Family.HistoricHouse: chance = trade ? 0.6 : 0.2; break;
                    case Family.Townhouse: chance = trade ? 0.6 : 0.3; slots = Math.Max(1, Math.Min(3, (int)Math.Round(w / 6.8))); break;
                    case Family.ArtNouveau: chance = trade ? 0.75 : 0.35; break;
                    case Family.PerimeterBlock: chance = trade ? 0.75 : 0.3; slots = w >= 18 ? 2 : 1; break;
                    case Family.ModernResidential: chance = trade ? 0.5 : 0.15; break;
                    case Family.PostWarSlab: chance = 0.25; break;
                    case Family.OfficeBlock: case Family.OfficeTower: chance = 0.8; only = BusinessCategory.Office; cap = 0.6f; break;
                    case Family.Warehouse: case Family.Factory: case Family.FreightShed: chance = 0.75; only = BusinessCategory.Industry; cap = 0.9f; vMax = 10f; break;
                    case Family.RailwayStation: chance = 1; own = Station; cap = 1.1f; vMax = 14f; break;
                    case Family.DepartmentStore: chance = 1; own = Store; cap = 0.9f; vMax = 12f; break;
                    default: return false;
                }
                return true;
            }

            void Fascias()
            {
                var candidates = new List<BuildingSpec>();
                foreach (var b in _city.Buildings)
                    if (b.Prefab == null && FasciaRule(b, out _, out _, out _, out _, out _, out _)) candidates.Add(b);
                // Scanning a front builds the whole building, so it runs on all cores; the boards are then placed in order.
                var scans = new FrontScan[Math.Max(1, Environment.ProcessorCount) * 4];
                for (int i = 0; i < scans.Length; i++) scans[i] = new FrontScan();
                for (int start = 0; start < candidates.Count; start += scans.Length)
                {
                    int count = Math.Min(scans.Length, candidates.Count - start);
                    Parallel.For(0, count, i =>
                    {
                        var c = candidates[start + i];
                        FasciaRule(c, out _, out _, out _, out _, out float top, out _);
                        scans[i].Scan(c, top);
                    });
                    for (int i = 0; i < count; i++) Frontage(candidates[start + i], scans[i]);
                }
            }

            void Frontage(BuildingSpec b, FrontScan scan)
            {
                FasciaRule(b, out double chance, out var only, out int slots, out float cap, out _, out var own);
                // Which fronts trade follows the city; who trades there follows the detail seed.
                var layout = Random(b.Footprint.Center, 61);
                double w = b.Footprint.Width;
                var forward = b.Footprint.AxisZ;
                var right = b.Footprint.AxisX;
                for (int slot = 0; slot < slots; slot++)
                {
                    if (!layout.Chance(chance)) continue;
                    var random = new CityRandom(_detail, CityStream.Detail, CityRandom.Id(b.Footprint.Center, 62 + slot));
                    var door = b.Footprint.Center + right * (-w * 0.5 + (slot + 0.5) * w / slots) - forward * (b.Footprint.Depth * 0.5);
                    var business = own ?? Choose(b.District, only, door, b.Floors, ref random);

                    float from = (float)(-w * 0.5 + slot * w / slots) + 0.2f, to = (float)(-w * 0.5 + (slot + 1) * w / slots) - 0.2f;
                    var sign = Make(SignKind.ShopFront, default, b.Footprint.Yaw);
                    if (!Compose(scan, from, to, cap, business, own == Station, sign, out float u, out float v0, out float z)) continue;

                    var at = b.Footprint.Center + right * u + forward * z;
                    sign.At = at; sign.BaseY = 0; sign.Bottom = v0; sign.Depth = 0.22f;
                    sign.Business = business;
                    sign.Value = random.Int(0, 1 << 20);
                    sign.Background = business.Back; sign.Ink = business.Ink;
                    // Never a board the colour of its own wall.
                    if (sign.Background == b.Wall)
                    {
                        bool dark = b.Wall != Palette.Charcoal;
                        sign.Background = dark ? Palette.Charcoal : Palette.Cream;
                        sign.Ink = dark ? Palette.Cream : Palette.Charcoal;
                    }
                    // Somebody must be able to stand in front of it.
                    var street = at - forward * 2.0;
                    if (_buildings.Overlaps(new OBB(street, 0.5, 0.5, 0))) continue;
                    // A few buildings behind the blocks reach over a street; no board out there.
                    bool onRoad = false;
                    for (double k = -0.5; k <= 0.5001 && !onRoad; k += 0.0625)
                        onRoad = Edge(at + right * (sign.Width * k) - forward * 0.11) < KerbClearance
                              || Edge(at + right * (sign.Width * k) + forward * 0.11) < KerbClearance;
                    if (onRoad) continue;
                    Add(sign, 5);
                    Opened(business, door);
                    _wanted[sign] = Furnish(scan, sign, from, to, u, z, ref random);
                }
            }

            // ------------------------------------------------------------ budget

            List<SignSpec> Budget()
            {
                var order = new int[_signs.Count];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                Array.Sort(order, (a, b) => _signs[a].Priority != _signs[b].Priority ? _signs[a].Priority.CompareTo(_signs[b].Priority) : a.CompareTo(b));
                var spent = new Dictionary<long, int>();
                var keep = new bool[_signs.Count];
                var scratch = new MeshData();
                foreach (int i in order)
                {
                    var s = _signs[i].Sign;
                    scratch.Positions.Clear(); scratch.Normals.Clear(); scratch.Attributes.Clear(); scratch.Triangles.Clear();
                    Build(scratch, s, 0);
                    long key = Cell(s.At.X, s.At.Z, TileM);
                    spent.TryGetValue(key, out int used);
                    if (used + scratch.TriangleCount > TileTriangleBudget) continue;
                    spent[key] = used + scratch.TriangleCount;
                    keep[i] = true;
                }
                var result = new List<SignSpec>(_signs.Count);
                for (int i = 0; i < keep.Length; i++) if (keep[i]) result.Add(_signs[i].Sign);
                // Then the storefronts take what room their tiles have left.
                Dress(spent, result);
                return result;
            }
        }
    }
}
