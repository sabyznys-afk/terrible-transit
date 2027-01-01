using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum DetailKind
    {
        // flat on the ground
        Paint, Arrow, Manhole, Drain, Patch, Tactile,
        // street furniture
        Bollard, LitterBin, Recycling, BikeRack, UtilityBox, GuardRail, ParkingMeter, StreetClock, TrafficLight, PedestrianLight,
        // public spaces and frontages
        Fountain, Sculpture, FlowerBed, InfoBoard, Terrace, PottedPlant, Bench,
        // yards
        Pallets, Container, Barrels, PipeRack, Fence, LoadingDock,
        // waterfront
        MooringPost, WaterStairs, RiverLight,
    }

    /// <summary>One piece of street detail: everything its mesh needs. Width along local x, depth along local z, front -z.</summary>
    public sealed class DetailSpec
    {
        public DetailKind Kind;
        public P2 At;
        public double Yaw;
        /// <summary>Height of the surface it stands (or lies) on.</summary>
        public float Y;
        public float W, D, H;
        /// <summary>Palette index of the main colour.</summary>
        public int Color;
        public ulong Variant;
        /// <summary>Paint that stays visible at lod 1 (crossings).</summary>
        public bool Far;

        public OBB Footprint => new OBB(At, W, D, Yaw);
        public bool Flat => Kind <= DetailKind.Tactile;
    }

    /// <summary>
    /// Road paint, street furniture and small urban detail on top of a finished <see cref="CityPlan"/>. It only reads the
    /// plan, so the plan and its hash do not change. Heights and widths follow CityGround.Roads and CityGround.RouteRoad.
    /// </summary>
    public static partial class StreetDetail
    {
        // CityGround's numbers. Distances are from the middle of the route's street (plan.Roads[0]).
        public const double RouteHalf = 3.8, PavementEdge = 8.3;
        /// <summary>The route pavement's walking line: no standing detail between these distances from the street middle.</summary>
        public const double WalkFrom = 5.65, WalkTo = 7.25;
        /// <summary>The same beside other streets, measured from the carriageway edge.</summary>
        public const double SideWalkFrom = 0.65, SideWalkTo = 1.55;
        /// <summary>Nothing stands on the shelter side of the route this close to a stop.</summary>
        public const double StopKeep = 12;
        /// <summary>Shelter and bench as CityWorld.PlaceStops puts them.</summary>
        public const double ShelterOffset = 5.4, BenchOffset = 6.2, BenchBack = 4.2;
        const float RouteY = 0.03f, KerbY = 0.15f, JunctionY = 0.02f, GroundY = -0.01f, PaintLift = 0.007f;

        /// <param name="keepClear">Ground already taken by other layers (sign posts, for one): nothing stands there.</param>
        public static List<DetailSpec> Plan(CityPlan plan, IReadOnlyList<StopSite> stops, IEnumerable<OBB> keepClear = null)
        {
            var planner = new Planner(plan, stops ?? new StopSite[0]);
            if (keepClear != null) planner.KeepClear(keepClear);
            planner.Run();
            return planner.Specs;
        }

        static float RoadY(RoadClass c) => c == RoadClass.Arterial ? 0.012f : c == RoadClass.Secondary ? 0.008f : 0.004f;

        static double YawOf(P2 forward) => Math.Atan2(forward.X, forward.Z) * 180 / Math.PI;

        struct Segment { public P2 A, B; public Road Road; public double Half; }

        sealed class Junction
        {
            public double S, Half;
            public Road Road;
            public P2 At, Cross;
            public bool Left, Right;
        }

        sealed partial class Planner
        {
            public readonly List<DetailSpec> Specs = new List<DetailSpec>(16000);

            readonly CityPlan _city;
            readonly Masterplan _plan;
            readonly IReadOnlyList<StopSite> _stops;
            readonly int _seed;
            readonly Path2 _street;
            readonly Carriageway _carriage;
            readonly HashSet<long> _beside = new HashSet<long>();
            readonly List<double> _stopS = new List<double>();
            readonly SpatialHash _solid = new SpatialHash();
            readonly SpatialHash _paint = new SpatialHash();
            readonly Dictionary<long, List<Segment>> _grid = new Dictionary<long, List<Segment>>();
            readonly List<Segment> _segments = new List<Segment>();
            static readonly List<Segment> None = new List<Segment>();
            const double Cell = 32, Reach = 14;

            public Planner(CityPlan city, IReadOnlyList<StopSite> stops)
            {
                _city = city; _plan = city.Masterplan; _stops = stops;
                var config = city.Manifest.Config;
                _seed = config.DetailSeed != 0 ? config.DetailSeed : config.Seed;
                _street = new Path2(city.Roads[0].Points);
                _carriage = Carriageway.For(city);
                // The cells that can hold anything within 20 m of the route (its points are a few metres apart).
                foreach (var p in _street.Points)
                    for (int x = (int)Math.Floor((p.X - 24) / Cell); x <= (int)Math.Floor((p.X + 24) / Cell); x++)
                        for (int z = (int)Math.Floor((p.Z - 24) / Cell); z <= (int)Math.Floor((p.Z + 24) / Cell); z++)
                            _beside.Add(Key(x, z));

                foreach (var road in city.Roads)
                {
                    if (road.Class == RoadClass.Route) continue;
                    for (int i = 0; i + 1 < road.Points.Count; i++)
                    {
                        var seg = new Segment { A = road.Points[i], B = road.Points[i + 1], Road = road, Half = road.Width * 0.5 };
                        _segments.Add(seg);
                        double pad = seg.Half + Reach;
                        int x0 = (int)Math.Floor((Math.Min(seg.A.X, seg.B.X) - pad) / Cell), x1 = (int)Math.Floor((Math.Max(seg.A.X, seg.B.X) + pad) / Cell);
                        int z0 = (int)Math.Floor((Math.Min(seg.A.Z, seg.B.Z) - pad) / Cell), z1 = (int)Math.Floor((Math.Max(seg.A.Z, seg.B.Z) + pad) / Cell);
                        for (int x = x0; x <= x1; x++)
                            for (int z = z0; z <= z1; z++)
                            {
                                if (!_grid.TryGetValue(Key(x, z), out var list)) _grid[Key(x, z)] = list = new List<Segment>();
                                list.Add(seg);
                            }
                    }
                }
            }

            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            List<Segment> Near(P2 p) =>
                _grid.TryGetValue(Key((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Z / Cell)), out var list) ? list : None;

            static double Distance(P2 p, in Segment s)
            {
                P2 ab = s.B - s.A;
                double len = P2.Dot(ab, ab);
                double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - s.A, ab) / len));
                return P2.Distance(p, s.A + ab * t);
            }

            // Path2.Nearest walks most of the route for a far point, and almost every point of the city is far.
            double FromRoute(P2 p, out P2 closest, out P2 direction, out double s)
            {
                if (_beside.Contains(Key((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Z / Cell))))
                    return _street.Nearest(p, out closest, out direction, out s);
                closest = p; direction = new P2(0, 1); s = 0;
                return double.MaxValue;
            }

            bool OnSideRoad(P2 p, double margin, Road except = null)
            {
                foreach (var s in Near(p)) if (s.Road != except && Distance(p, s) < s.Half + margin) return true;
                return false;
            }

            bool OverRiver(P2 p, double margin = 2) => Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < _plan.RiverHalfWidth + margin;
            bool InRail(P2 p) => Math.Abs(p.Z - _plan.RailZ) < 9;
            bool InTown(P2 p) => p.X > _plan.MinX && p.X < _plan.MaxX && p.Z > _plan.MinZ && p.Z < _plan.MaxZ;

            CityRandom Random(P2 at, int salt) => new CityRandom(_seed, CityStream.Detail, CityRandom.Id(at, salt));

            /// <summary>Height of what CityGround has drawn at a point.</summary>
            float SurfaceY(P2 p)
            {
                double d = FromRoute(p, out var closest, out var dir, out var s);
                if (d <= RouteHalf) return RouteY;
                if (d <= PavementEdge)
                {
                    int side = P2.Dot(p - closest, dir.Right) >= 0 ? 1 : -1;
                    return d <= _carriage.KerbOffset(_street, s, side, RouteHalf, PavementEdge) ? JunctionY : KerbY;
                }
                float y = _carriage.InCorner(p) ? RoadY(RoadClass.Local) : GroundY;
                foreach (var seg in Near(p)) if (Distance(p, seg) <= seg.Half) y = Math.Max(y, RoadY(seg.Road.Class));
                return y;
            }

            // ------------------------------------------------------------ standing things

            /// <summary>Whether a footprint keeps off carriageways, walking lines, stops, the rail and everything solid.</summary>
            bool Fits(in OBB box, bool quay)
            {
                var c = box.Corners();
                double near = double.MaxValue, far = 0;
                for (int i = 0; i < 4; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        var p = c[i] + (c[(i + 1) % 4] - c[i]) * (k * 0.5);
                        if (InRail(p) || !InTown(p) || (!quay && OverRiver(p, 3.6))) return false;
                        if (_carriage.InCorner(p)) return false;            // the rounded corner is road
                        double d = FromRoute(p, out var closest, out var dir, out var s);
                        near = Math.Min(near, d); far = Math.Max(far, d);
                        if (d < PavementEdge && P2.Dot(p - closest, dir.Right) > 0)
                            foreach (var stop in _stopS) if (Math.Abs(s - stop) < StopKeep) return false;
                    }
                if (near < RouteHalf + 0.1 || (near < WalkTo && far > WalkFrom)) return false;

                double radius = box.Radius;
                foreach (var seg in Near(box.Center))
                {
                    double d = Distance(box.Center, seg) - seg.Half;
                    if (d > radius + SideWalkTo) continue;
                    double lo = double.MaxValue, hi = double.MinValue;
                    for (int i = 0; i < 4; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            double v = Distance(c[i] + (c[(i + 1) % 4] - c[i]) * (k * 0.5), seg) - seg.Half;
                            lo = Math.Min(lo, v); hi = Math.Max(hi, v);
                        }
                    if (lo < 0.05 || (lo < SideWalkTo && hi > SideWalkFrom) || SinksIn(box, seg)) return false;
                }
                return !_solid.Overlaps(box);
            }

            // A road that runs under the middle of a wide footprint without any sample point seeing it.
            static bool SinksIn(in OBB box, in Segment seg) => CityGenerator.SegmentHits(seg.A, seg.B, box.Grow(seg.Half));

            DetailSpec TryStand(DetailKind kind, P2 at, double yaw, double w, double d, double h, int color, bool quay = false, bool register = true)
            {
                at = _carriage.Kerbside(at, Math.Max(w, d) * 0.5 + 0.1);        // a post on a square corner steps back with the kerb
                var box = new OBB(at, w, d, yaw);
                if (!Fits(box, quay)) return null;
                // Cabinets and bins repeated every few metres read as clutter.
                double apart = kind == DetailKind.UtilityBox ? 45 : kind == DetailKind.LitterBin ? 22 : 0;
                if (apart > 0)
                    foreach (var other in Specs)
                        if (other.Kind == kind && P2.Distance(other.At, at) < apart) return null;
                float y = SurfaceY(at);
                foreach (var p in box.Corners()) if (!quay && Math.Abs(SurfaceY(p) - y) > 0.05f) return null;
                if (register) _solid.Add(box);
                var spec = new DetailSpec
                {
                    Kind = kind, At = at, Yaw = yaw, Y = y, W = (float)w, D = (float)d, H = (float)h, Color = color,
                    Variant = CityRandom.Id(at, 101 + (int)kind)
                };
                Specs.Add(spec);
                return spec;
            }

            // ------------------------------------------------------------ flat things

            /// <summary>Lays a rectangle on whatever is there. Refused if it would straddle a kerb or lie over other paint.</summary>
            DetailSpec Lay(DetailKind kind, P2 at, double yaw, double w, double d, int color, bool far = false, float lift = PaintLift)
            {
                if (!InTown(at)) return null;
                var box = new OBB(at, w, d, yaw);
                if (_paint.Overlaps(box)) return null;
                float y = SurfaceY(at), min = y, max = y;
                foreach (var c in box.Corners())
                {
                    float v = SurfaceY(at + (c - at) * 0.96);
                    min = Math.Min(min, v); max = Math.Max(max, v);
                }
                if (max - min > 0.025f) return null;
                _paint.Add(box);
                var spec = new DetailSpec
                {
                    Kind = kind, At = at, Yaw = yaw, Y = max + lift, W = (float)w, D = (float)d, Color = color, Far = far,
                    Variant = CityRandom.Id(at, 101 + (int)kind)
                };
                Specs.Add(spec);
                return spec;
            }

            void Line(P2 at, P2 along, double length, double width, int color = Palette.Cream) =>
                Lay(DetailKind.Paint, at, YawOf(along), width, length, color);

            // Stripes run with the traffic (dir), spread across the road; the existing centre line stays clear.
            void Zebra(P2 centre, P2 dir, double roadWidth, double length)
            {
                var across = dir.Right;
                for (double off = 0.55; off <= roadWidth * 0.5 - 0.45; off += 0.9)
                    foreach (double side in new[] { -1.0, 1.0 })
                        Lay(DetailKind.Paint, centre + across * (off * side), YawOf(dir), 0.5, length, Palette.Cream, true);
            }

            // Across one lane: solid stop line, or the double row of give-way dashes.
            void Bar(P2 centre, P2 travel, double from, double to, bool giveWay)
            {
                var across = travel.Right;
                if (!giveWay) { Lay(DetailKind.Paint, centre + across * ((from + to) * 0.5), YawOf(travel), to - from, 0.32, Palette.Cream); return; }
                for (double off = from; off + 0.45 <= to + 0.01; off += 0.75)
                    for (int row = 0; row < 2; row++)
                        Lay(DetailKind.Paint, centre + across * (off + 0.22) - travel * (row * 0.36), YawOf(travel), 0.45, 0.16, Palette.Cream);
            }

            void Arrow(P2 at, P2 travel, int shape)
            {
                var spec = Lay(DetailKind.Arrow, at, YawOf(travel), 1.7, 3.6, Palette.Cream);
                if (spec != null) spec.Variant = (ulong)shape;   // 0 ahead, 1 ahead and right, 2 ahead and left
            }

            // ------------------------------------------------------------ run

            public void Run()
            {
                foreach (var stop in _stops)
                {
                    _street.Nearest(stop.At, out _, out _, out var s);
                    _stopS.Add(s);
                }
                Occupy();
                foreach (var s in _stopS) StopBay(s);
                RouteJunctions();
                SideJunctions();
                ParkingBays();
                RoadWear();
                PublicSpaces();
                RouteFurniture();
                Quayside();
                Yards();
                SideFurniture();
            }

            public void KeepClear(IEnumerable<OBB> boxes)
            {
                foreach (var box in boxes) _solid.Add(box);
            }

            void Occupy()
            {
                foreach (var b in _city.Buildings) _solid.Add(b.Footprint);
                foreach (var p in _city.Props)
                {
                    if (p.Kind == PropKind.ForestTree) continue;
                    double w = 1.2, d = 1.2;
                    if (p.Kind == PropKind.Car) { w = 2.1; d = 4.8; }
                    else if (p.Kind == PropKind.Bench) { w = 2.0; d = 0.9; }
                    else if (p.Kind == PropKind.Lamp) { w = d = 0.6; }
                    _solid.Add(new OBB(p.At, w * p.Scale, d * p.Scale, p.Yaw));
                }
                foreach (var s in _stopS)
                {
                    var at = _street.At(s, out var dir);
                    _solid.Add(new OBB(at + dir.Right * ShelterOffset, 2.4, 5.4, YawOf(dir)));
                    var back = _street.At(s - BenchBack, out var bdir);
                    _solid.Add(new OBB(back + bdir.Right * BenchOffset, 1.0, 2.2, YawOf(bdir)));
                }
            }
        }
    }
}
