using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>Uniform grid over building footprints, for overlap tests.</summary>
    public sealed class SpatialHash
    {
        const double Cell = 32;
        readonly Dictionary<long, List<OBB>> _cells = new Dictionary<long, List<OBB>>();

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        void Range(in OBB b, out int x0, out int z0, out int x1, out int z1)
        {
            double r = b.Radius;
            x0 = (int)Math.Floor((b.Center.X - r) / Cell); x1 = (int)Math.Floor((b.Center.X + r) / Cell);
            z0 = (int)Math.Floor((b.Center.Z - r) / Cell); z1 = (int)Math.Floor((b.Center.Z + r) / Cell);
        }

        public bool Overlaps(in OBB box)
        {
            Range(box, out int x0, out int z0, out int x1, out int z1);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    if (_cells.TryGetValue(Key(x, z), out var list))
                        foreach (var other in list) if (box.Overlaps(other)) return true;
            return false;
        }

        public void Add(in OBB box)
        {
            Range(box, out int x0, out int z0, out int x1, out int z1);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!_cells.TryGetValue(Key(x, z), out var list)) _cells[Key(x, z)] = list = new List<OBB>();
                    list.Add(box);
                }
        }
    }

    /// <summary>
    /// Builds a city from the masterplan, the route and a seed, in a fixed order: masterplan roads, district street
    /// networks and blocks, cross streets to the route, landmarks, street front, block parcels, then props.
    /// Pure data; no Unity types and no global random state.
    /// </summary>
    public sealed class CityGenerator
    {
        public const double StreetOffsetFromRoute = 1.75;   // the route is the right-hand lane
        public const double FrontSetback = 8.9;             // street middle to the front wall: road half plus pavement
        public const double StopClear = 12;
        /// <summary>Junctions on one side of the route are at least this far apart; other streets stop behind the street front.</summary>
        public const double JunctionSpacing = 75;
        /// <summary>A zone comes this close to the route's street and no closer.</summary>
        public const double RouteClear = 10;
        /// <summary>Width of the street around a zone.</summary>
        const double RingWidth = 8;

        readonly CityGenerationConfig _config;
        int DetailSeed => _config.DetailSeed != 0 ? _config.DetailSeed : _config.Seed;
        readonly AssetCatalog _catalog;
        readonly Masterplan _plan;
        CityPlan _city;
        Path2 _street, _river;
        SpatialHash _built;
        readonly List<Road> _crossStreets = new List<Road>();
        readonly List<double>[] _junctions = { new List<double>(), new List<double>() };
        /// <summary>Where the bus stops, as distances along the route's street: no side street may open there.</summary>
        readonly List<double> _stopAt = new List<double>();

        CityGenerator(CityGenerationConfig config, AssetCatalog catalog, Masterplan plan)
        {
            _config = config; _catalog = catalog; _plan = plan;
        }

        /// <param name="routeLine">The route's centreline (the bus lane) as sampled points, in driving order.</param>
        /// <param name="stops">Distances along the route where the bus stops.</param>
        public static CityPlan Generate(CityGenerationConfig config, IReadOnlyList<P2> routeLine, IReadOnlyList<float> stops,
            AssetCatalog catalog = null, Masterplan masterplan = null)
        {
            var g = new CityGenerator(config.Clone(), catalog ?? AssetCatalog.Empty, masterplan ?? Masterplan.CreateDefault());
            return g.Run(routeLine, stops ?? new float[0]);
        }

        CityPlan Run(IReadOnlyList<P2> routeLine, IReadOnlyList<float> stops)
        {
            var route = new Path2(routeLine);
            var street = new List<P2>();
            for (double s = -60; s <= route.Length + 60; s += 4)
            {
                var p = route.At(s, out var dir);
                street.Add(p - dir.Right * StreetOffsetFromRoute);
            }
            _street = new Path2(street);
            _river = _plan.River();
            _built = new SpatialHash();
            _city = new CityPlan { Masterplan = _plan, Route = route };
            foreach (var stop in stops)
            {
                var p = route.At(stop, out var dir);
                _street.Nearest(p - dir.Right * StreetOffsetFromRoute, out _, out _, out var at);
                _stopAt.Add(at);
            }

            _city.Roads.Add(new Road { Class = RoadClass.Route, Name = "Downtown Line", Width = 7.6, Points = street });
            foreach (var a in _plan.Arterials)
                _city.Roads.Add(new Road { Class = a.Class, Name = a.Name, Width = a.Width, Points = new List<P2>(a.Points) });

            foreach (var zone in _plan.Zones)
            {
                var outline = _street.ClipAway(new List<P2>(zone.Outline), RouteClear);
                if (outline.Count >= 3) _city.Zones.Add(new LandUseZone { Name = zone.Name, Kind = zone.Kind, Outline = outline });
            }
            foreach (var district in _plan.Districts) Subdivide(district);
            foreach (var zone in _city.Zones) RingStreets(zone);
            _city.Roads.AddRange(_crossStreets);

            PlaceLandmarks();
            PlaceStreetFront(route, stops);
            foreach (var block in _city.Blocks) FillBlock(block);
            NameStops(route, stops);
            OpenSightlines(route, stops);
            PlaceProps(route, stops);

            _city.Manifest = new CityManifest
            {
                Config = _config, CatalogHash = _catalog.Hash, MasterplanVersion = Masterplan.Version,
                Roads = _city.Roads.Count, Blocks = _city.Blocks.Count, Buildings = _city.Buildings.Count,
                Props = _city.Props.Count, PlanHash = HashOf(_city)
            };
            _city.Manifest.Zones.AddRange(_city.Zones);
            _city.Manifest.Monuments.AddRange(_city.Landmarks);
            foreach (var b in _city.Buildings) { if (b.Prefab != null) _city.Manifest.PrefabBuildings++; if (b.Landmark) _city.Manifest.Landmarks++; }
            return _city;
        }

        // ------------------------------------------------------------ streets and blocks

        void Subdivide(District district)
        {
            var regions = new List<List<P2>> { Poly.Rect(district.X0, district.Z0, district.X1, district.Z1) };
            // Keep off every straight arterial: along an edge it trims the district, through the middle it splits it.
            foreach (var a in _plan.Arterials)
            {
                if (a.Points.Length != 2) continue;
                P2 p0 = a.Points[0], p1 = a.Points[1];
                bool vertical = Math.Abs(p0.X - p1.X) < 0.1;
                var normal = vertical ? new P2(1, 0) : new P2(0, 1);
                double half = a.Width * 0.5 + 0.2;
                double from = vertical ? Math.Min(p0.Z, p1.Z) : Math.Min(p0.X, p1.X), to = vertical ? Math.Max(p0.Z, p1.Z) : Math.Max(p0.X, p1.X);
                var next = new List<List<P2>>();
                foreach (var region in regions)
                {
                    Extent(region, vertical ? new P2(0, 1) : new P2(1, 0), out var along0, out var along1);
                    Extent(region, normal, out var lo, out var hi);
                    double at = vertical ? p0.X : p0.Z;
                    if (to <= along0 || from >= along1 || at + half <= lo || at - half >= hi) { next.Add(region); continue; }
                    foreach (var side in new[] { Poly.Clip(region, p0 - normal * half, normal * -1), Poly.Clip(region, p0 + normal * half, normal) })
                        if (side.Count >= 3 && Poly.Area(side) > 500) next.Add(side);
                }
                regions = next;
            }
            // The rail embankment and the river split a district into a south and a north part.
            foreach (var region in regions)
                foreach (var part in SplitByBands(region))
                {
                    var random = new CityRandom(_config.Seed, CityStream.Road, CityRandom.Id(Poly.Centroid(part), 11));
                    Split(part, district, random.Next(), 0);
                }
        }

        /// <summary>A street along each side of a zone, where no arterial, river or railway already runs there.</summary>
        void RingStreets(LandUseZone zone)
        {
            var outline = zone.Outline;
            for (int i = 0; i < outline.Count; i++)
            {
                P2 a = outline[i], b = outline[(i + 1) % outline.Count];
                if (P2.Distance(a, b) < 20) continue;
                var outward = Poly.InwardNormal(outline, i) * -1;
                var mid = (a + b) * 0.5 + outward * (RingWidth * 0.5);
                if (_street.Distance(mid) < RouteClear + RingWidth) continue;
                if (Math.Abs(mid.Z - Masterplan.RiverZ(mid.X)) < _plan.RiverClearance) continue;
                if (Math.Abs(mid.Z - _plan.RailZ) < _plan.RailHalfWidth + 26) continue;
                bool served = false;
                foreach (var arterial in _plan.Arterials)
                    if (new Path2(arterial.Points).Distance(mid) < arterial.Width * 0.5 + 10) served = true;
                if (served) continue;
                var dir = (b - a).Normalized;
                var shift = outward * (RingWidth * 0.5);
                P2 from = ReachRoute(a + shift - dir * 14, dir * -1), to = ReachRoute(b + shift + dir * 14, dir);
                AddCrossStreet(from, to, RingWidth, RoadClass.Local, zone.Name + " street");
            }
        }

        bool InZone(in OBB box, double slack)
        {
            foreach (var zone in _city.Zones)
            {
                if (zone.Contains(box.Center, slack)) return true;
                foreach (var c in box.Corners()) if (zone.Contains(c, slack)) return true;
            }
            return false;
        }

        IEnumerable<List<P2>> SplitByBands(List<P2> region)
        {
            if (region.Count < 3) yield break;
            var railS = Poly.Clip(region, new P2(0, _plan.RailZ - _plan.RailHalfWidth - 9), new P2(0, -1));
            var railN = Poly.Clip(region, new P2(0, _plan.RailZ + _plan.RailHalfWidth + 9), new P2(0, 1));
            foreach (var piece in new[] { railS, railN })
            {
                if (piece.Count < 3 || Poly.Area(piece) < 400) continue;
                double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
                foreach (var p in piece) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z); }
                if (maxZ < 612 - 34 - _plan.RiverClearance || minZ > 612 + 34 + _plan.RiverClearance) { yield return piece; continue; }
                // Cut into slices so each can follow the meander, with a street down to the embankment between them.
                int slices = Math.Max(1, (int)Math.Ceiling((maxX - minX) / 78));
                const double half = 4;
                for (int i = 0; i < slices; i++)
                {
                    double x0 = minX + (maxX - minX) * i / slices, x1 = minX + (maxX - minX) * (i + 1) / slices;
                    var slice = Poly.Clip(Poly.Clip(piece, new P2(x0 + (i == 0 ? 0 : half), 0), new P2(1, 0)), new P2(x1 - (i == slices - 1 ? 0 : half), 0), new P2(-1, 0));
                    if (i > 0)
                    {
                        double river = Masterplan.RiverZ(x0);
                        if (minZ < river - 50) SliceStreet(x0, minZ - 8, Math.Min(maxZ + 8, river - 42), half * 2);
                        if (maxZ > river + 50) SliceStreet(x0, Math.Max(minZ - 8, river + 42), maxZ + 8, half * 2);
                    }
                    if (slice.Count < 3) continue;
                    double low = double.MaxValue, high = double.MinValue;
                    for (double x = x0; x <= x1; x += 5) { double z = Masterplan.RiverZ(x); low = Math.Min(low, z); high = Math.Max(high, z); }
                    var south = Poly.Clip(slice, new P2(0, low - _plan.RiverClearance), new P2(0, -1));
                    var north = Poly.Clip(slice, new P2(0, high + _plan.RiverClearance), new P2(0, 1));
                    if (south.Count >= 3 && Poly.Area(south) > 500) yield return south;
                    if (north.Count >= 3 && Poly.Area(north) > 500) yield return north;
                }
            }
        }

        void SliceStreet(double x, double z0, double z1, double width)
        {
            if (z1 - z0 >= 6) AddCrossStreet(new P2(x, z0), new P2(x, z1), width, RoadClass.Local, "Riverside street");
        }

        /// <summary>
        /// Adds a district street, cut so that it never runs along the route: beside the street front it may only cross,
        /// and it crosses only where the last junction is far enough away.
        /// </summary>
        void AddCrossStreet(P2 from, P2 to, double width, RoadClass cls, string name)
        {
            double length = P2.Distance(from, to);
            if (length < 6) return;
            var dir = (to - from).Normalized;
            int steps = (int)Math.Ceiling(length / 2);
            var keep = new bool[steps + 1];
            for (int i = 0; i <= steps; i++) keep[i] = _street.Distance(from + dir * (length * i / steps)) >= _plan.CorridorHalfWidth;

            // Each pass through the corridor either becomes a junction or is left out.
            for (int i = 0; i <= steps; i++)
            {
                if (keep[i]) continue;
                int end = i;
                while (end + 1 <= steps && !keep[end + 1]) end++;
                double best = double.MaxValue, at = 0; P2 along = default, where = default;
                for (int k = i; k <= end; k++)
                {
                    var p = from + dir * (length * k / steps);
                    double d = _street.Nearest(p, out _, out var sd, out var s);
                    if (d < best) { best = d; at = s; along = sd; where = p; }
                }
                bool square = Math.Abs(P2.Dot(dir, along)) < 0.5;
                if (square && GrantJunction(at, width, along, i == 0 ? to : from, i == 0 || end == steps, where))
                    for (int k = i; k <= end; k++) keep[k] = true;
                i = end;
            }

            // Zones are not crossed: a street that meets one ends on the street around it.
            for (int i = 0; i <= steps; i++)
                foreach (var zone in _city.Zones)
                    if (keep[i] && zone.Contains(from + dir * (length * i / steps), RingWidth * 0.5 - 0.5)) keep[i] = false;

            for (int i = 0; i <= steps; i++)
            {
                if (!keep[i]) continue;
                int end = i;
                while (end + 1 <= steps && keep[end + 1]) end++;
                P2 a = from + dir * (length * i / steps), b = from + dir * (length * end / steps);
                if (P2.Distance(a, b) >= 8)
                    _crossStreets.Add(new Road { Class = cls, Width = width, Name = name, Points = new List<P2> { a, b } });
                i = end;
            }
        }

        bool GrantJunction(double s, double width, P2 routeDirection, P2 other, bool oneSided, P2 where)
        {
            // A shelter, its bench and its queue stand on the pavement: no street may cut it away there.
            foreach (var stop in _stopAt)
                if (Math.Abs(stop - s) < StopClear + width * 0.5) return false;
            int side = P2.Dot(other - where, routeDirection.Right) >= 0 ? 1 : 0;
            // A street passing right through joins from both sides.
            var lists = oneSided ? new[] { _junctions[side] } : _junctions;
            foreach (var list in lists)
                foreach (var t in list)
                    if (Math.Abs(t - s) < JunctionSpacing && Math.Abs(t - s) > 12) return false;
            foreach (var list in lists) list.Add(s);
            return true;
        }

        void Split(List<P2> poly, District district, ulong seed, int depth)
        {
            if (poly.Count < 3) return;
            var random = new CityRandom(_config.Seed, CityStream.Road, seed);
            var type = _plan.TypeAt(Poly.Centroid(poly));
            var rule = DistrictIdentity.RuleFor(_plan, Poly.Centroid(poly), type);
            double area = Poly.Area(poly);

            double angle = random.Range(-rule.AngleJitter, rule.AngleJitter) * Math.PI / 180;
            var u = new P2(Math.Cos(angle), Math.Sin(angle)); var v = new P2(-u.Z, u.X);
            Extent(poly, u, out var u0, out var u1); Extent(poly, v, out var v0, out var v1);
            bool alongU = u1 - u0 >= v1 - v0;
            var axis = alongU ? u : v; double a0 = alongU ? u0 : v0, a1 = alongU ? u1 : v1;

            bool tooLong = a1 - a0 > 2.4 * rule.MinBlockSide;
            if (depth >= 14 || (area <= rule.MaxBlockArea && !tooLong) || a1 - a0 < 2 * rule.MinBlockSide + rule.StreetWidth)
            {
                Leaf(poly, district);
                return;
            }

            double at = a0 + (a1 - a0) * random.Range(0.4, 0.6);
            var point = axis * at;
            double half = rule.StreetWidth * 0.5;
            var low = Poly.Clip(poly, point - axis * half, axis * -1);
            var high = Poly.Clip(poly, point + axis * half, axis);
            AddStreet(poly, point, axis, rule.StreetWidth, type);
            Split(low, district, random.Next(), depth + 1);
            Split(high, district, random.Next(), depth + 1);
        }

        static void Extent(List<P2> poly, P2 axis, out double min, out double max)
        {
            min = double.MaxValue; max = double.MinValue;
            foreach (var p in poly) { double d = P2.Dot(p, axis); min = Math.Min(min, d); max = Math.Max(max, d); }
        }

        // The street is the split line's chord through the parent, run out to meet what bounds it.
        void AddStreet(List<P2> poly, P2 point, P2 normal, double width, DistrictType type)
        {
            var hits = new List<P2>();
            for (int i = 0; i < poly.Count; i++)
            {
                P2 a = poly[i], b = poly[(i + 1) % poly.Count];
                double da = P2.Dot(a - point, normal), db = P2.Dot(b - point, normal);
                if ((da <= 0 && db > 0) || (da > 0 && db <= 0)) hits.Add(a + (b - a) * (da / (da - db)));
            }
            if (hits.Count < 2) return;
            var dir = (hits[1] - hits[0]).Normalized;
            P2 from = hits[0] - dir * 7, to = hits[1] + dir * 7;
            // A street that stops at the street front carries on to the route: a real junction.
            from = ReachRoute(from, dir * -1); to = ReachRoute(to, dir);
            AddCrossStreet(from, to, width, width >= 11 ? RoadClass.Secondary : RoadClass.Local, type + " street");
        }

        P2 ReachRoute(P2 end, P2 outward)
        {
            if (_street.Distance(end) > _plan.CorridorHalfWidth + 12) return end;
            _street.Nearest(end, out _, out var along, out _);
            if (Math.Abs(P2.Dot(outward, along)) >= 0.5) return end;
            for (double t = 1; t <= 70; t += 1)
            {
                var p = end + outward * t;
                if (_street.Distance(p) < 2) return p;
            }
            return end;
        }

        void Leaf(List<P2> poly, District district)
        {
            var clipped = _street.ClipAway(poly, _plan.CorridorHalfWidth);
            if (clipped.Count < 3 || Poly.Area(clipped) < 260) return;
            var free = new List<List<P2>> { clipped };
            foreach (var zone in _city.Zones)
            {
                var next = new List<List<P2>>();
                foreach (var piece in free) next.AddRange(Overlap(piece, zone.Outline, RingWidth) ? LandUseZone.Subtract(piece, zone.Outline, RingWidth) : new List<List<P2>> { piece });
                free = next;
            }
            foreach (var piece in free) if (Poly.Area(piece) >= 260) AddBlock(piece);
        }

        static bool Overlap(List<P2> a, List<P2> b, double margin)
        {
            Extent(a, new P2(1, 0), out var ax0, out var ax1); Extent(a, new P2(0, 1), out var az0, out var az1);
            Extent(b, new P2(1, 0), out var bx0, out var bx1); Extent(b, new P2(0, 1), out var bz0, out var bz1);
            return ax0 < bx1 + margin && ax1 > bx0 - margin && az0 < bz1 + margin && az1 > bz0 - margin;
        }

        void AddBlock(List<P2> clipped)
        {
            var centre = Poly.Centroid(clipped);
            var type = _plan.TypeAt(centre);
            var random = new CityRandom(_config.Seed, CityStream.District, CityRandom.Id(centre, 3));
            var use = random.Chance(DistrictIdentity.RuleFor(_plan, centre, type).ParkShare) ? BlockUse.Park : BlockUse.Buildings;
            _city.Blocks.Add(new Block { District = type, Use = use, Outline = clipped });
        }

        // ------------------------------------------------------------ landmarks

        void PlaceLandmarks()
        {
            foreach (var slot in _plan.Landmarks)
            {
                var random = new CityRandom(_config.Seed, CityStream.Landmark, CityRandom.Id(slot.Name));
                if (_plan.ZoneAt(slot.Target) != null)
                {
                    var box = new OBB(slot.Target, slot.Width, slot.Depth, slot.Yaw);
                    var type = _plan.TypeAt(slot.Target);
                    _built.Add(box);
                    Place(slot, box, type, random.Next());
                    continue;
                }
                var target = slot.Target + new P2(random.Range(-18, 18), random.Range(-18, 18));
                // Nearest blocks first; the landmark takes the first one it fits, turned to the block's longest edge.
                var order = new List<Block>(_city.Blocks);
                order.Sort((a, b) => P2.Distance(Poly.Centroid(a.Outline), target).CompareTo(P2.Distance(Poly.Centroid(b.Outline), target)));
                bool placed = false;
                for (double scale = 1.0; scale >= 0.6 && !placed; scale -= 0.1)
                    foreach (var block in order)
                    {
                        if (block.Use == BlockUse.Square || HoldsLandmark(block)) continue;
                        var centre = Poly.Centroid(block.Outline);
                        if (P2.Distance(centre, target) > 150) break;
                        int longest = 0; double best = 0;
                        for (int i = 0; i < block.Outline.Count; i++)
                        {
                            double len = P2.Distance(block.Outline[i], block.Outline[(i + 1) % block.Outline.Count]);
                            if (len > best) { best = len; longest = i; }
                        }
                        var inward = Poly.InwardNormal(block.Outline, longest);
                        double yaw = Yaw(inward);
                        foreach (var turn in new[] { 0.0, 90.0 })
                        {
                            var box = new OBB(centre, slot.Width * scale, slot.Depth * scale, yaw + turn);
                            if (!Poly.Contains(block.Outline, box) || _built.Overlaps(box) || Crossed(box)) continue;
                            if (HasSquare(slot.Family)) block.Use = BlockUse.Square;
                            else block.Use = BlockUse.Buildings;
                            // Keep a yard around it free of the neighbours that fill the rest of the block.
                            _built.Add(HasSquare(slot.Family) ? box : box.Grow(5));
                            Place(slot, box, block.District, random.Next());
                            placed = true;
                            break;
                        }
                        if (placed) break;
                    }
            }
        }

        void Place(LandmarkSlot slot, in OBB box, DistrictType district, ulong variant)
        {
            _city.Buildings.Add(new BuildingSpec
            {
                Id = CityRandom.Id(slot.Name), Family = slot.Family, District = district, Footprint = box,
                Floors = Math.Max(1, (int)(slot.Height / 4)), FloorHeight = 4, Roof = slot.Roof, Wall = slot.Wall,
                RoofColor = slot.RoofColor, Trim = Palette.Ashlar, Variant = variant, Height = slot.Height, Landmark = true
            });
            _city.Landmarks.Add(new LandmarkInfo { Name = slot.Name, StopName = slot.StopName, Family = slot.Family, At = box.Center, Major = slot.Major });
        }

        /// <summary>Gives each major landmark the nearest stop within reach, one monument to a stop.</summary>
        void NameStops(Path2 route, IReadOnlyList<float> stops)
        {
            var pairs = new List<(double D, int Landmark, int Stop)>();
            var ordered = new List<float>(stops); ordered.Sort();
            for (int l = 0; l < _city.Landmarks.Count; l++)
                for (int s = 0; s < ordered.Count; s++)
                {
                    double d = P2.Distance(route.At(ordered[s], out _), _city.Landmarks[l].At);
                    if (_city.Landmarks[l].Major && d < StopReach) pairs.Add((d, l, s));
                }
            pairs.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Landmark != b.Landmark ? a.Landmark.CompareTo(b.Landmark) : a.Stop.CompareTo(b.Stop));
            var taken = new HashSet<int>();
            foreach (var p in pairs)
                if (_city.Landmarks[p.Landmark].Stop < 0 && taken.Add(p.Stop)) _city.Landmarks[p.Landmark].Stop = p.Stop;
        }

        public const double StopReach = 340;

        /// <summary>
        /// Lets a monument be seen from the stop that carries its name: houses on the line between them go from the near
        /// part, leaving a small forecourt, and farther off they are kept low.
        /// </summary>
        void OpenSightlines(Path2 route, IReadOnlyList<float> stops)
        {
            var ordered = new List<float>(stops); ordered.Sort();
            foreach (var mark in _city.Landmarks)
            {
                if (mark.Stop < 0) continue;
                var from = route.At(ordered[mark.Stop], out _);
                double length = P2.Distance(from, mark.At), clear = Math.Min(55, length * 0.45);
                for (int i = _city.Buildings.Count - 1; i >= 0; i--)
                {
                    var b = _city.Buildings[i];
                    if (b.Landmark || !SegmentHits(from, mark.At, b.Footprint.Grow(5))) continue;
                    if (P2.Distance(from, b.Footprint.Center) < clear || (b.Prefab != null && b.Height > 12)) { _city.Buildings.RemoveAt(i); continue; }
                    if (b.Prefab != null) continue;
                    DistrictIdentity.RuleFor(_plan, b.Footprint.Center, b.District).Floors(b.Family, out int min, out _);
                    if (b.Floors <= min) continue;
                    b.Height -= (b.Floors - min) * b.FloorHeight;
                    b.Floors = min;
                }
            }
        }

        static bool HasSquare(Family f) => f == Family.Cathedral || f == Family.TownHall || f == Family.ClockTower
            || f == Family.RailwayStation || f == Family.OperaHouse || f == Family.DepartmentStore;

        bool HoldsLandmark(Block block)
        {
            foreach (var b in _city.Buildings)
                if (b.Landmark && Poly.Contains(block.Outline, b.Footprint.Center, 0)) return true;
            return false;
        }

        static double Yaw(P2 forward) => Math.Atan2(forward.X, forward.Z) * 180 / Math.PI;

        /// <summary>Whether a street runs through the footprint.</summary>
        bool Crossed(in OBB box)
        {
            foreach (var road in _city.Roads.Count > 0 ? (IEnumerable<Road>)_city.Roads : _crossStreets)
            {
                if (road.Class == RoadClass.Route) continue;
                var grown = box.Grow(road.Width * 0.5 - 0.2);
                for (int i = 0; i + 1 < road.Points.Count; i++)
                    if (SegmentHits(road.Points[i], road.Points[i + 1], grown)) return true;
            }
            return false;
        }

        public static bool SegmentHits(P2 a, P2 b, in OBB box)
        {
            // Slab test in the box's own axes.
            P2 ax = box.AxisX, az = box.AxisZ;
            double x0 = P2.Dot(a - box.Center, ax), z0 = P2.Dot(a - box.Center, az);
            double dx = P2.Dot(b - a, ax), dz = P2.Dot(b - a, az);
            double t0 = 0, t1 = 1;
            return Slab(x0, dx, box.Width * 0.5, ref t0, ref t1) && Slab(z0, dz, box.Depth * 0.5, ref t0, ref t1);
        }

        static bool Slab(double start, double delta, double half, ref double t0, ref double t1)
        {
            if (Math.Abs(delta) < 1e-9) return Math.Abs(start) <= half;
            double a = (-half - start) / delta, b = (half - start) / delta;
            if (a > b) { var t = a; a = b; b = t; }
            if (a > t0) t0 = a;
            if (b < t1) t1 = b;
            return t0 <= t1;
        }

        // ------------------------------------------------------------ street front along the route

        void PlaceStreetFront(Path2 route, IReadOnlyList<float> stops)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var random = new CityRandom(_config.Seed, CityStream.Parcel, CityRandom.Id(side < 0 ? "front-left" : "front-right"));
                string last = null, before = null;
                double s = -36;
                while (s < route.Length + 36)
                {
                    var p = route.At(s, out var dir);
                    var mid = p - dir.Right * StreetOffsetFromRoute;
                    var probe = mid + dir.Right * (side * 16.0);
                    var type = _plan.TypeAt(probe);
                    var rule = DistrictIdentity.RuleFor(_plan, probe, type);

                    var choices = new List<CatalogEntry>();
                    foreach (var e in _catalog.Entries)
                        if (Array.IndexOf(e.Districts, type) >= 0 && e.Name != last && e.Name != before && e.Depth <= 17) choices.Add(e);

                    // Three module choices, then a generated building as narrow as the district allows.
                    bool placed = false;
                    for (int attempt = 0; attempt < 5 && !placed; attempt++)
                    {
                        CatalogEntry entry = attempt < 3 && choices.Count > 0 ? choices[random.Int(0, choices.Count - 1)] : null;
                        double width = entry?.Width ?? (attempt == 4 ? rule.MinWidth * 0.75 : random.Range(rule.MinWidth, Math.Min(rule.MaxWidth, 22)));
                        double depth = entry?.Depth ?? (attempt == 4 ? rule.MinDepth * 0.85 : random.Range(rule.MinDepth, rule.MaxDepth));

                        double centreAt = s + width * 0.5;
                        var c = route.At(centreAt, out var cdir);
                        var normal = cdir.Right * side;
                        var centre = c - cdir.Right * StreetOffsetFromRoute + normal * (FrontSetback + depth * 0.5);
                        // Front (local -z) faces the street, so local +z points away from it.
                        var box = new OBB(centre, width, depth, Yaw(normal));

                        bool atStop = false;
                        if (side > 0) foreach (var stop in stops) if (centreAt > stop - StopClear - width * 0.5 && centreAt < stop + StopClear + width * 0.5) atStop = true;
                        if (atStop || InZone(box, 1) || !Buildable(box) || _built.Overlaps(box) || _street.Distance(centre) < FrontSetback + depth * 0.5 - 0.8) continue;

                        _built.Add(box);
                        var spec = entry != null
                            ? new BuildingSpec
                            {
                                Family = entry.Stand, Prefab = entry.Name, Wall = entry.Wall, RoofColor = entry.RoofColor,
                                Floors = Math.Max(1, (int)Math.Round((entry.Height - 2) / 3.2)), FloorHeight = 3.2, Roof = RoofType.Gable,
                                Height = entry.Height, Variant = random.Next()
                            }
                            : Vary(box, type, rule.PickFamily(ref random));
                        spec.Id = CityRandom.Id(centre, 1); spec.District = type; spec.Footprint = box; spec.Trim = Palette.Ashlar;
                        _city.Buildings.Add(spec);
                        before = last; last = entry?.Name;
                        s += width + random.Range(rule.MinGap, Math.Min(rule.MaxGap, 3)) + 0.15;
                        placed = true;
                    }
                    if (!placed) s += 1.5;
                }
            }
        }

        bool Buildable(in OBB box)
        {
            if (Crossed(box)) return false;
            foreach (var c in box.Corners())
            {
                if (Math.Abs(c.Z - Masterplan.RiverZ(c.X)) < _plan.RiverClearance) return false;
                if (Math.Abs(c.Z - _plan.RailZ) < _plan.RailHalfWidth) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ parcels

        BuildingSpec Vary(in OBB box, DistrictType type, Family family)
        {
            var rule = DistrictIdentity.RuleFor(_plan, box.Center, type);
            ulong id = CityRandom.Id(box.Center, 1);
            var random = new CityRandom(DetailSeed, CityStream.Variation, id);
            rule.Floors(family, out int min, out int max);
            int floors = random.Int(min, max);
            if (family == Family.OfficeTower || family == Family.PostWarSlab)
                floors = Math.Max(min, (int)Math.Round(floors * _config.HeightScale));
            double fh = rule.FloorHeightOf(family);
            var roof = random.Pick(rule.RoofTypes);
            if (family == Family.OfficeTower || family == Family.OfficeBlock || family == Family.PostWarSlab) roof = RoofType.Flat;
            if (family == Family.DetachedHouse || family == Family.SemiDetached) roof = random.Chance(0.6) ? RoofType.Gable : RoofType.Hip;
            if (family == Family.Warehouse || family == Family.Factory || family == Family.FreightShed)
                roof = random.Pick(new[] { RoofType.Sawtooth, RoofType.Shed, RoofType.Flat, RoofType.Vault });
            double rise = roof == RoofType.Flat ? 1.6 : roof == RoofType.Mansard ? 3.4 : roof == RoofType.Sawtooth ? 2.6 : Math.Min(box.Depth, box.Width) * 0.28 + 1;
            if (family == Family.OfficeTower) rise = 8;
            return new BuildingSpec
            {
                Id = id, Family = family, District = type, Footprint = box, Floors = floors, FloorHeight = fh, Roof = roof,
                Wall = random.Pick(rule.Walls), RoofColor = random.Pick(rule.Roofs), Trim = Palette.Ashlar,
                Variant = random.Next(), Height = floors * fh + rise
            };
        }

        void FillBlock(Block block)
        {
            if (block.Use != BlockUse.Buildings) return;
            var centre = Poly.Centroid(block.Outline);
            var random = new CityRandom(_config.Seed, CityStream.Parcel, CityRandom.Id(centre, 5));
            var type = block.District;
            var rule = DistrictIdentity.RuleFor(_plan, centre, type);

            if (type == DistrictType.Business && Poly.Area(block.Outline) > 2500 && random.Chance(0.42))
            {
                FillTowers(block, ref random);
                return;
            }
            if (type == DistrictType.Industrial) { FillGrid(block, rule, ref random); return; }

            var outline = block.Outline;
            for (int i = 0; i < outline.Count; i++)
            {
                P2 a = outline[i], b = outline[(i + 1) % outline.Count];
                double length = P2.Distance(a, b);
                if (length < rule.MinWidth) continue;
                var dir = (b - a).Normalized;
                var inward = Poly.InwardNormal(outline, i);
                double u = 0;
                while (u < length - rule.MinWidth * 0.7)
                {
                    var family = rule.PickFamily(ref random);
                    double width = random.Range(rule.MinWidth, rule.MaxWidth), depth = random.Range(rule.MinDepth, rule.MaxDepth);
                    if (family == Family.PostWarSlab) { width = random.Range(26, 42); depth = random.Range(10, 13); }
                    if (family == Family.DetachedHouse) { width = Math.Min(width, 11); }
                    if (family == Family.SemiDetached) width = Math.Max(width, 11);
                    bool placed = false;
                    foreach (var scale in new[] { 1.0, 0.72 })
                    {
                        double w = Math.Max(rule.MinWidth * 0.75, width * scale);
                        var at = a + dir * (u + w * 0.5) + inward * (rule.Setback + depth * 0.5);
                        var box = new OBB(at, w, depth, Yaw(inward));
                        if (!Poly.Contains(outline, box, 0.1) || _built.Overlaps(box.Grow(0.05)) || !Buildable(box)) continue;
                        if (_config.Density < 1 && random.Value() > _config.Density) continue;
                        _built.Add(box);
                        _city.Buildings.Add(Vary(box, type, family));
                        u += w + random.Range(rule.MinGap, rule.MaxGap) + 0.12;
                        placed = true;
                        break;
                    }
                    if (!placed) u += 4;
                }
            }
        }

        void FillTowers(Block block, ref CityRandom random)
        {
            var centre = Poly.Centroid(block.Outline);
            var inward = Poly.InwardNormal(block.Outline, 0);
            double yaw = Yaw(inward);
            int count = random.Int(1, 2);
            var along = inward.Right;
            for (int i = 0; i < count; i++)
            {
                var at = centre + along * (count == 1 ? 0 : (i == 0 ? -20 : 20));
                for (double size = random.Range(26, 34); size >= 18; size -= 4)
                {
                    var box = new OBB(at, size, size * random.Range(0.75, 1.0), yaw);
                    if (!Poly.Contains(block.Outline, box, 0.1) || _built.Overlaps(box) || !Buildable(box)) continue;
                    _built.Add(box);
                    _city.Buildings.Add(Vary(box, block.District, Family.OfficeTower));
                    break;
                }
            }
        }

        void FillGrid(Block block, DistrictRule rule, ref CityRandom random)
        {
            var inward = Poly.InwardNormal(block.Outline, 0);
            var along = inward.Right;
            var origin = block.Outline[0];
            Extent(block.Outline, along, out var u0, out var u1); Extent(block.Outline, inward, out var v0, out var v1);
            double baseU = P2.Dot(origin, along), baseV = P2.Dot(origin, inward);
            double v = v0 + rule.Setback;
            while (v < v1 - rule.MinDepth)
            {
                double depth = random.Range(rule.MinDepth, rule.MaxDepth);
                double u = u0 + rule.Setback;
                while (u < u1 - rule.MinWidth)
                {
                    double width = random.Range(rule.MinWidth, rule.MaxWidth);
                    var at = origin + along * (u + width * 0.5 - baseU) + inward * (v + depth * 0.5 - baseV);
                    var box = new OBB(at, width, depth, Yaw(inward));
                    if (Poly.Contains(block.Outline, box, 0.1) && !_built.Overlaps(box) && Buildable(box))
                    {
                        _built.Add(box);
                        _city.Buildings.Add(Vary(box, block.District, rule.PickFamily(ref random)));
                        u += width + random.Range(rule.MinGap, rule.MaxGap);
                    }
                    else u += 6;
                }
                v += depth + random.Range(rule.MinGap, rule.MaxGap);
            }
        }

        // ------------------------------------------------------------ vegetation, furniture, parked cars

        bool Clear(P2 at, double radius)
        {
            var box = new OBB(at, radius * 2, radius * 2, 0);
            return !_built.Overlaps(box) && !Crossed(box) && Math.Abs(at.Z - Masterplan.RiverZ(at.X)) > _plan.RiverHalfWidth + 3
                   && Math.Abs(at.Z - _plan.RailZ) > _plan.RailHalfWidth - 2 && _street.Distance(at) > 5.2;
        }

        void PlaceProps(Path2 route, IReadOnlyList<float> stops)
        {
            var paths = new List<(Road Road, Path2 Path)>();
            foreach (var road in _city.Roads)
                if (road.Class != RoadClass.Route) paths.Add((road, new Path2(road.Points)));

            // Lamps and trees along the route's pavements.
            for (double s = -30; s < route.Length + 30; s += 9)
            {
                var p = route.At(s, out var dir);
                var mid = p - dir.Right * StreetOffsetFromRoute;
                int step = (int)Math.Round((s + 30) / 9);
                foreach (int side in new[] { -1, 1 })
                {
                    bool atStop = false;
                    foreach (var stop in stops) if (side > 0 && Math.Abs(s - stop) < StopClear) atStop = true;
                    if (atStop) continue;
                    var at = mid + dir.Right * (side * 5.0);
                    double yaw = Yaw(dir) + (side < 0 ? 90 : -90);
                    var kind = step % 3 == 0 ? PropKind.Lamp : (step % 3 == 1 ? PropKind.TreeSmall : (step % 6 == 2 ? PropKind.Planter : PropKind.Bench));
                    if (!OnRoad(paths, at, 1, null)) _city.Props.Add(new Prop(kind, at, yaw, 1));
                }
            }

            // Parks and squares first, then gardens and courtyards, each in proportion to what it asks for.
            var wants = new int[_city.Blocks.Count];
            int green = 0, garden = 0;
            for (int n = 0; n < _city.Blocks.Count; n++)
            {
                var block = _city.Blocks[n];
                double area = Poly.Area(block.Outline);
                wants[n] = block.Use == BlockUse.Park ? (int)(area / 130) : block.Use == BlockUse.Square ? (int)(area / 420)
                    : block.District == DistrictType.Suburban ? (int)(area / 260) : block.District == DistrictType.Residential ? (int)(area / 420)
                    : block.District == DistrictType.Outskirts ? (int)(area / 340) : (int)(area / 1400);
                if (block.Use == BlockUse.Buildings) garden += wants[n]; else green += wants[n];
            }
            double greenShare = green <= _config.MaxStreetTrees ? 1 : _config.MaxStreetTrees / (double)green;
            double gardenShare = garden == 0 ? 0 : Math.Max(0, Math.Min(1, (_config.MaxStreetTrees - green * greenShare) / garden));
            for (int n = 0; n < _city.Blocks.Count; n++)
            {
                var block = _city.Blocks[n];
                int want = (int)(wants[n] * (block.Use == BlockUse.Buildings ? gardenShare : greenShare) + 0.5);
                if (want <= 0) continue;
                var random = new CityRandom(DetailSeed, CityStream.Vegetation, CityRandom.Id(Poly.Centroid(block.Outline), 7));
                double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
                foreach (var p in block.Outline) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z); }
                for (int i = 0; i < want * 3 && want > 0; i++)
                {
                    var at = new P2(random.Range(minX, maxX), random.Range(minZ, maxZ));
                    if (!Poly.Contains(block.Outline, at, -2) || !Clear(at, 1.6)) continue;
                    var kind = random.Chance(0.6) ? PropKind.TreeRound : random.Chance(0.5) ? PropKind.TreeTall : PropKind.Bush;
                    _city.Props.Add(new Prop(kind, at, random.Range(0, 360), random.Range(0.8, 1.25)));
                    want--;
                }
            }

            // Parked cars on the local streets.
            int cars = 0;
            foreach (var road in _crossStreets)
            {
                if (cars >= _config.MaxParkedCars) break;
                var path = new Path2(road.Points);
                var random = new CityRandom(DetailSeed, CityStream.Detail, CityRandom.Id(road.Points[0], 9));
                for (double s = 12; s < path.Length - 12 && cars < _config.MaxParkedCars; s += random.Range(16, 60))
                {
                    var p = path.At(s, out var dir);
                    var at = p + dir.Right * (road.Width * 0.5 - 1.2);
                    if (_street.Distance(at) < 14 || _built.Overlaps(new OBB(at, 2, 4.4, Yaw(dir))) || OnRoad(paths, at, 2.5, road)) continue;
                    _city.Props.Add(new Prop(PropKind.Car, at, Yaw(dir), 1));
                    cars++;
                }
            }

            // The quay walks: trees and lamps between each embankment road and the water.
            foreach (var (road, path) in paths)
            {
                if (!road.Name.EndsWith("Embankment")) continue;
                int n = 0;
                for (double s = 6; s < path.Length; s += 12, n++)
                {
                    var p = path.At(s, out var dir);
                    if (p.X < _plan.MinX || p.X > _plan.MaxX) continue;
                    double toRiver = Masterplan.RiverZ(p.X) > p.Z ? 1 : -1;
                    var side = dir.Right.Z * toRiver > 0 ? dir.Right : dir.Right * -1;
                    var at = p + side * (road.Width * 0.5 + 1.6);
                    if (_street.Distance(at) < 9 || OnRoad(paths, at, 1, road) || _built.Overlaps(new OBB(at, 1, 1, 0))) continue;
                    var kind = n % 3 == 0 ? PropKind.Lamp : PropKind.TreeSmall;
                    _city.Props.Add(new Prop(kind, at, Yaw(side), 1));
                    if (n % 6 == 3) _city.Props.Add(new Prop(PropKind.Bench, at + dir * 4, Yaw(side), 1));
                }
            }

            FurnishStreets(paths);
        }

        /// <summary>Most lamps and most plants the districts' own streets get between them.</summary>
        public const int MaxDistrictLamps = 450, MaxStreetPlants = 500;
        const double FurnishOffset = 4;
        /// <summary>Nothing is set on the pavement this close to where another street comes in.</summary>
        const double CornerClear = 9;

        /// <summary>
        /// Lamps on one pavement and each district's own planting on the other, spaced as its identity says
        /// (<see cref="DistrictIdentity"/>). Counted last, so it moves nothing that was placed before.
        /// </summary>
        void FurnishStreets(List<(Road Road, Path2 Path)> paths)
        {
            var taken = new SpatialHash();
            foreach (var p in _city.Props) taken.Add(new OBB(p.At, 1.2, 1.2, 0));
            int lamps = 0, plants = 0;
            // Every other street first, then the rest, so a full budget thins the whole city instead of ending early.
            for (int pass = 0; pass < 2; pass++)
                for (int r = pass; r < _crossStreets.Count; r += 2)
                {
                    var road = _crossStreets[r];
                    var path = new Path2(road.Points);
                    var id = DistrictIdentity.At(_plan, path.At(path.Length * 0.5, out _));
                    if (id == null) continue;
                    // 4 m out from the carriageway: nearer, the lamps and plants became obstacles on the committed bus routes.
                    double offset = road.Width * 0.5 + FurnishOffset;
                    if (id.LampSpacing > 0)
                        for (double s = 11; s < path.Length - 8 && lamps < MaxDistrictLamps; s += id.LampSpacing)
                        {
                            var p = path.At(s, out var dir);
                            if (Furnish(paths, road, taken, p, p + dir.Right * offset, PropKind.Lamp, Yaw(dir) - 90)) lamps++;
                        }
                    if (id.PlantSpacing > 0)
                        for (double s = 14; s < path.Length - 8 && plants < MaxStreetPlants; s += id.PlantSpacing)
                        {
                            var p = path.At(s, out var dir);
                            if (Furnish(paths, road, taken, p, p - dir.Right * offset, id.Planting, Yaw(dir) + 90)) plants++;
                        }
                }
        }

        bool Furnish(List<(Road Road, Path2 Path)> paths, Road road, SpatialHash taken, P2 onRoad, P2 at, PropKind kind, double yaw)
        {
            var box = new OBB(at, 1.2, 1.2, 0);
            if (_street.Distance(at) < _plan.CorridorHalfWidth * 0.5 || _built.Overlaps(box) || taken.Overlaps(box)) return false;
            if (InZone(box, 0.5) || OnRoad(paths, at, 0.5, road) || OnRoad(paths, onRoad, CornerClear, road)) return false;
            if (Math.Abs(at.Z - Masterplan.RiverZ(at.X)) < _plan.RiverHalfWidth + 3 || Math.Abs(at.Z - _plan.RailZ) < _plan.RailHalfWidth + 2) return false;
            taken.Add(box);
            _city.Props.Add(new Prop(kind, at, yaw, 1));
            return true;
        }

        static bool OnRoad(List<(Road Road, Path2 Path)> paths, P2 at, double margin, Road except)
        {
            foreach (var (road, path) in paths)
                if (road != except && path.Distance(at) < road.Width * 0.5 + margin) return true;
            return false;
        }

        /// <summary>A fingerprint of everything placed, to a tenth of a metre.</summary>
        public static string HashOf(CityPlan city)
        {
            ulong h = 14695981039346656037UL;
            void Add(long v) { unchecked { h = (h ^ (ulong)v) * 1099511628211UL; } }
            void Point(P2 p) { Add((long)Math.Round(p.X * 10)); Add((long)Math.Round(p.Z * 10)); }
            foreach (var r in city.Roads) foreach (var p in r.Points) Point(p);
            foreach (var zone in city.Zones) { Add((int)zone.Kind); foreach (var p in zone.Outline) Point(p); }
            foreach (var b in city.Buildings)
            {
                Point(b.Footprint.Center); Add((long)Math.Round(b.Footprint.Width * 10)); Add((long)Math.Round(b.Footprint.Depth * 10));
                Add((int)b.Family); Add(b.Floors); Add(b.Wall); Add(b.RoofColor); Add((int)b.Roof);
                Add((long)Math.Round(b.Footprint.Yaw)); Add(unchecked((long)b.Variant)); Add(b.Wall * 256 + b.RoofColor * 8 + (int)b.Roof);
                Add((long)Math.Round(b.Height * 10)); Add((long)Math.Round(b.FloorHeight * 10));
                if (b.Prefab != null) Add(unchecked((long)CityRandom.Id(b.Prefab)));
            }
            foreach (var p in city.Props) { Point(p.At); Add((int)p.Kind); Add((long)Math.Round(p.Yaw)); Add((long)Math.Round(p.Scale * 100)); }
            return h.ToString("x16");
        }
    }
}
