using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Where everything stands. Positions are authored per zone kind in metres from the zone's south-west corner (u east,
    /// v north); the city seed moves sizes a little, the detail seed only changes finishes. Nothing is placed that leaves
    /// its zone, meets a landmark, or (for things on the ground) stands on a road, a track or another thing.
    /// </summary>
    public static partial class Industry
    {
        /// <summary>No item is longer than this, so tiles stay the size they claim to be.</summary>
        public const double MaxPiece = 64;

        static readonly int[] HeavyWalls = { Palette.BrickRed, Palette.BrickBrown, Palette.Bronze, Palette.TowerConcrete, Palette.Steel, Palette.DarkStone, Palette.Ochre };
        static readonly int[] ShedWalls = { Palette.Cream, Palette.TowerStone, Palette.Limestone, Palette.Steel, Palette.DustyBlue, Palette.TowerConcrete, Palette.Sage };
        static readonly int[] WorkWalls = { Palette.BrickRed, Palette.BrickBrown, Palette.Terracotta, Palette.Ashlar, Palette.Sage, Palette.DustyBlue, Palette.Butter, Palette.TowerConcrete };
        static readonly int[] TankPaint = { Palette.Cream, Palette.TowerStone, Palette.Steel, Palette.CopperPatina, Palette.Limestone, Palette.TowerConcrete };
        static readonly int[] BoxPaint = { Palette.BrickRed, Palette.DustyBlue, Palette.Sage, Palette.Ochre, Palette.Terracotta, Palette.Cream, Palette.Steel, Palette.CopperPatina };

        struct Strip { public double U0, V0, U1, V1; }
        struct Pad { public double X0, Z0, X1, Z1; public int Color, Surface; }

        sealed class Site
        {
            public readonly List<SiteItem> Items = new List<SiteItem>();
            public readonly List<Pad> Roads = new List<Pad>(), Tracks = new List<Pad>(), Pads = new List<Pad>(), Lines = new List<Pad>(), CraneRails = new List<Pad>();
            public readonly List<(LandUseZone Zone, int Color, int Surface)> Yards = new List<(LandUseZone, int, int)>();

            readonly List<OBB> _landmarks = new List<OBB>(), _solids = new List<OBB>(), _roads = new List<OBB>(), _tracks = new List<OBB>();
            readonly List<Strip> _zoneRoads = new List<Strip>();
            readonly CityPlan _city;
            LandUseZone _zone;
            public double X0, Z0, W, Dp;
            public CityRandom Layout, Finish;

            public Site(CityPlan city)
            {
                _city = city;
                foreach (var b in city.Buildings) if (b.Landmark) _landmarks.Add(b.Footprint.Grow(2));
            }

            public void Open(LandUseZone zone)
            {
                _zone = zone;
                _solids.Clear(); _roads.Clear(); _tracks.Clear(); _zoneRoads.Clear();
                double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                foreach (var p in zone.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
                X0 = x0; Z0 = z0; W = x1 - x0; Dp = z1 - z0;
                var config = _city.Manifest.Config;
                ulong owner = CityRandom.Id(zone.Name);
                Layout = new CityRandom(config.Seed, CityStream.Parcel, owner);
                Finish = new CityRandom(config.DetailSeed != 0 ? config.DetailSeed : config.Seed, CityStream.Variation, owner);
            }

            public double Jitter(double value, double by) => value + Layout.Range(-by, by);
            public int Paint(int[] from) => Finish.Pick(from);
            public ulong Variant(int style, int flags = 0) => ((Finish.Next() & 0x7FFFFFFFUL) << 8) | (ulong)(uint)(((flags & 15) << 4) | (style & 15));
            P2 World(double u, double v) => new P2(X0 + u, Z0 + v);

            public void Yard(int color, int surface) => Yards.Add((_zone, color, surface));

            public void PadAt(double u0, double v0, double u1, double v1, int color, int surface) =>
                Pads.Add(new Pad { X0 = X0 + u0, Z0 = Z0 + v0, X1 = X0 + u1, Z1 = Z0 + v1, Color = color, Surface = surface });

            public void Line(double u0, double v0, double u1, double v1, int color) =>
                Lines.Add(new Pad { X0 = X0 + u0, Z0 = Z0 + v0, X1 = X0 + u1, Z1 = Z0 + v1, Color = color, Surface = CityGen.Surface.Plastic });

            /// <summary>An internal service road. One that reaches the zone's edge gets a gate in the fence there.</summary>
            public void Road(double u0, double v0, double u1, double v1)
            {
                Roads.Add(new Pad { X0 = X0 + u0, Z0 = Z0 + v0, X1 = X0 + u1, Z1 = Z0 + v1, Color = Palette.Asphalt, Surface = CityGen.Surface.Asphalt });
                _roads.Add(new OBB(World((u0 + u1) / 2, (v0 + v1) / 2), u1 - u0, v1 - v0, 0));
                _zoneRoads.Add(new Strip { U0 = u0, V0 = v0, U1 = u1, V1 = v1 });
            }

            public void Track(double u0, double u1, double v)
            {
                Tracks.Add(new Pad { X0 = X0 + u0, Z0 = Z0 + v, X1 = X0 + u1, Z1 = Z0 + v });
                _tracks.Add(new OBB(World((u0 + u1) / 2, v), u1 - u0, 3.4, 0));
            }

            /// <summary>Whether a footprint lies inside the zone, clear of landmarks and of what <paramref name="on"/> names.</summary>
            public bool Fits(in OBB box, Stands on)
            {
                foreach (var c in box.Corners()) if (!_zone.Contains(c, 0.05)) return false;
                foreach (var l in _landmarks) if (l.Overlaps(box)) return false;
                if (on == Stands.Over) return true;
                foreach (var s in _solids) if (s.Overlaps(box)) return false;
                foreach (var r in _roads) if (r.Overlaps(box)) return false;
                if (on == Stands.Ground) foreach (var t in _tracks) if (t.Overlaps(box)) return false;
                return true;
            }

            public OBB Box(double u, double v, double yaw, double w, double d) => new OBB(World(u, v), w, d, yaw);

            public void Claim(in OBB box) => _solids.Add(box);

            public void Emit(int kind, double u, double v, double yaw, double w, double d, double h, int color, ulong variant) =>
                Items.Add(new SiteItem { Kind = kind, At = World(u, v), Yaw = yaw, W = w, D = d, H = h, Color = color, Variant = variant });

            public bool Add(int kind, double u, double v, double yaw, double w, double d, double h, int color, int style = 0, Stands on = Stands.Ground)
            {
                var box = Box(u, v, yaw, w, d);
                if (!Fits(box, on)) return false;
                if (on != Stands.Over) Claim(box);
                Emit(kind, u, v, yaw, w, d, h, color, Variant(style));
                return true;
            }

            /// <summary>A long building cut into pieces of at most <see cref="MaxPiece"/> that share a finish and open onto each other.</summary>
            public bool Long(int kind, double u, double v, double yaw, double length, double depth, double h, int color, int style)
            {
                var box = Box(u, v, yaw, length, depth);
                if (!Fits(box, Stands.Ground)) return false;
                Claim(box);
                int pieces = (int)Math.Ceiling(length / MaxPiece);
                double r = yaw * Math.PI / 180, piece = length / pieces;
                ulong finish = Variant(style);
                for (int i = 0; i < pieces; i++)
                {
                    double x = -length / 2 + piece * (i + 0.5);
                    int flags = (i > 0 ? 1 : 0) | (i < pieces - 1 ? 2 : 0);
                    Emit(kind, u + x * Math.Cos(r), v - x * Math.Sin(r), yaw, piece, depth, h, color, finish | (ulong)(uint)(flags << 4));
                }
                return true;
            }

            /// <summary>A pipe rack or other run along u (v0 == v1) or v, cut into pieces; spans over roads stand clear of them.</summary>
            public void Rack(double u0, double v0, double u1, double v1, double h)
            {
                bool alongU = Math.Abs(v1 - v0) < 0.01;
                double a = alongU ? u0 : v0, b = alongU ? u1 : v1, across = alongU ? v0 : u0;
                var cuts = new List<(double From, double To)>();
                foreach (var r in _zoneRoads)
                {
                    double lo = alongU ? r.V0 : r.U0, hi = alongU ? r.V1 : r.U1;
                    double from = (alongU ? r.U0 : r.V0) - 0.8, to = (alongU ? r.U1 : r.V1) + 0.8;
                    if (across < lo || across > hi || to <= a || from >= b) continue;
                    cuts.Add((Math.Max(a, from), Math.Min(b, to)));
                }
                cuts.Sort((x, y) => x.From.CompareTo(y.From));
                ulong finish = Variant(0);
                int color = Finish.Chance(0.5) ? Palette.Charcoal : Palette.Bronze;
                void Piece(double from, double to, int style)
                {
                    if (to - from < 1.5) return;
                    int n = style == 1 ? 1 : (int)Math.Ceiling((to - from) / 32);
                    for (int i = 0; i < n; i++)
                    {
                        double len = (to - from) / n, c = from + len * (i + 0.5);
                        double u = alongU ? c : across, v = alongU ? across : c, yaw = alongU ? 0 : 270;
                        var box = Box(u, v, yaw, len, 4);
                        if (!Fits(box, Stands.Over)) continue;
                        Emit(PipeRack, u, v, yaw, len, 4, h, color, finish | (ulong)(uint)style);
                        // Trestles stand on the ground, so nothing loose is put under them later.
                        if (style == 0) Claim(box);
                    }
                }
                double at = a;
                foreach (var cut in cuts)
                {
                    Piece(at, cut.From, 0);
                    Piece(cut.From, cut.To, 1);
                    at = Math.Max(at, cut.To);
                }
                Piece(at, b, 0);
            }

            /// <summary>The perimeter fence, with a gate wherever a service road leaves the zone.</summary>
            public void Perimeter(int color)
            {
                const double inset = 0.8;
                for (int edge = 0; edge < 4; edge++)
                {
                    bool alongU = edge == 0 || edge == 2;
                    double length = alongU ? W : Dp;
                    var gaps = new List<(double From, double To)>();
                    foreach (var r in _zoneRoads)
                    {
                        bool touches = edge == 0 ? r.V0 < 1 : edge == 1 ? r.U1 > W - 1 : edge == 2 ? r.V1 > Dp - 1 : r.U0 < 1;
                        if (!touches) continue;
                        double from = alongU ? r.U0 : r.V0, to = alongU ? r.U1 : r.V1;
                        if (to - from < 20) gaps.Add((from - 0.8, to + 0.8));
                    }
                    gaps.Sort((x, y) => x.From.CompareTo(y.From));
                    double yaw = edge == 0 ? 0 : edge == 1 ? 270 : edge == 2 ? 180 : 90;
                    double fixedAt = edge == 0 ? inset : edge == 1 ? W - inset : edge == 2 ? Dp - inset : inset;
                    void Run(double from, double to)
                    {
                        if (to - from < 1) return;
                        int n = (int)Math.Ceiling((to - from) / 32);
                        for (int i = 0; i < n; i++)
                        {
                            double len = (to - from) / n, c = from + len * (i + 0.5);
                            double u = alongU ? c : fixedAt, v = alongU ? fixedAt : c;
                            if (Fits(Box(u, v, yaw, len, 0.3), Stands.Over)) Emit(Fence, u, v, yaw, len, 0.3, 2.3, color, Variant(0));
                        }
                    }
                    double at = inset;
                    foreach (var gap in gaps)
                    {
                        Run(at, gap.From);
                        double c = (gap.From + gap.To) / 2, width = gap.To - gap.From;
                        double u = alongU ? c : fixedAt, v = alongU ? fixedAt : c;
                        if (Fits(Box(u, v, yaw, width, 0.9), Stands.Over)) Emit(Gate, u, v, yaw, width, 0.9, 3.2, color, Variant(0));
                        at = gap.To;
                    }
                    Run(at, length - inset);
                }
            }

            /// <summary>Loose equipment and materials wherever there is room in a region.</summary>
            public void Scatter(int tries, double u0, double v0, double u1, double v1, int storageStyles = 63)
            {
                for (int i = 0; i < tries; i++)
                {
                    double u = Layout.Range(u0, u1), v = Layout.Range(v0, v1), yaw = Layout.Int(0, 3) * 90;
                    if (Layout.Chance(0.55))
                    {
                        int style = Layout.Int(0, 4);
                        double w = style == 0 ? 2.2 : style == 1 ? 4.4 : style == 3 ? 4.2 : style == 4 ? 7 : 3.2;
                        double d = style == 0 ? 3.6 : style == 4 ? 3 : 2.4;
                        int color = style == 0 ? Palette.Ochre : style == 4 ? Paint(ShedWalls) : Paint(BoxPaint);
                        if (Fits(Box(u, v, yaw, w + 1.5, d + 1.5), Stands.Ground)) Add(Equipment, u, v, yaw, w, d, 2.5, color, style);
                    }
                    else
                    {
                        int style = Layout.Int(0, 5);
                        if ((storageStyles & (1 << style)) == 0) continue;
                        double w = Layout.Range(6, 13), d = Layout.Range(4.5, 8);
                        int color = style == 3 ? Palette.DarkStone : style == 1 ? Palette.Ochre : Paint(BoxPaint);
                        if (Fits(Box(u, v, yaw, w + 1.5, d + 1.5), Stands.Ground)) Add(Storage, u, v, yaw, w, d, 3, color, style);
                    }
                }
            }

            /// <summary>Light masts beside a road running along v at u.</summary>
            public void Masts(double u, double v0, double v1, double pitch)
            {
                for (double v = v0; v <= v1; v += pitch) Add(LightMast, u, v, 90, 2.8, 1, 13, Palette.Steel);
            }
        }

        enum Stands { Ground, OnTrack, Over }

        static Site Layout(CityPlan city)
        {
            var site = new Site(city);
            foreach (var zone in city.Zones)
            {
                if (!zone.IsIndustry) continue;
                site.Open(zone);
                switch (zone.Kind)
                {
                    case ZoneKind.HeavyIndustry: LayHeavy(site); break;
                    case ZoneKind.Logistics: LayLogistics(site); break;
                    case ZoneKind.RailFreight: LayRail(site); break;
                    case ZoneKind.Workshops: LayWorkshops(site); break;
                    case ZoneKind.Utility: if (site.W >= 220) LayPowerPlant(site); else LayTankFarm(site); break;
                }
            }
            return site;
        }

        // ------------------------------------------------------------ heavy industry

        static void LayHeavy(Site s)
        {
            s.Yard(Palette.DarkStone, CityGen.Surface.Concrete);
            s.Road(108, 0, 116, s.Dp);
            foreach (double v in new[] { 110.0, 246, 372 }) s.Road(0, v - 3.5, s.W, v + 3.5);
            void Hall_(double u, double v, double yaw, double l, double d, double h, int style) =>
                s.Long(Hall, u, v, yaw, s.Jitter(l, 2), s.Jitter(d, 1.2), s.Jitter(h, 0.8), s.Paint(HeavyWalls), style);
            void Stack(double u, double v, double w, double h, int style) =>
                s.Add(Chimney, u, v, 0, w, w, s.Jitter(h, 2), style == 1 ? Palette.Steel : Palette.BrickRed, style);

            // Ore yard: stockpiles, the stacker working between them, and the conveyor up to the stock house.
            s.PadAt(3, 3, 105, 105, Palette.BrickBrown, CityGen.Surface.Matte);
            foreach (var (u, v, length, width, height, colour) in new[] { (50.0, 17.0, 82.0, 19.0, 8.0, Palette.Charcoal), (48, 40, 76, 16, 6.5, Palette.Bronze), (46, 91, 66, 20, 9, Palette.DarkStone) })
                foreach (int half in new[] { -1, 1 })
                    s.Add(Heap, u + half * length / 4, v, 0, s.Jitter(length / 2 - 1.5, 1), width, s.Jitter(height, 1), colour);
            s.Add(Stacker, 40, 64, 0, 44, 6, 11, Palette.Ochre);
            Hall_(86, 141, 0, 17, 15, 14, HallFlat);
            s.Add(Conveyor, 86, 103, 270, 62, 4, 14, Palette.Steel, 0, Stands.Over);

            Hall_(165, 31, 0, 84, 42, 13, HallMonitor);
            Hall_(163, 80, 0, 66, 30, 8, HallVault);
            Stack(207, 68, 5.4, 30, 1);

            // Blast furnace A with its stoves, cast house and stack.
            s.Add(Furnace, 49, 163, 0, 32, 44, 38, Palette.Bronze);
            s.Add(Stoves, 17, 170, 90, 27, 11, 24, Palette.DarkStone);
            Hall_(50, 213, 0, 46, 26, 9, HallGable);
            Stack(15, 214, 7.4, 43, 0);

            Hall_(140, 162, 90, 72, 32, 17, HallFlat);
            s.Add(Gasholder, 186, 150, 0, 34, 34, 25, Palette.CopperPatina);
            Stack(197, 205, 7, 46, 0);
            Hall_(186, 182, 0, 24, 13, 6, HallShed);
            Hall_(140, 219, 0, 32, 20, 8, HallMultiGable);
            Hall_(196, 232, 0, 26, 14, 6, HallSawtooth);

            // Furnace B, smaller, and the melting side.
            s.Add(Furnace, 49, 289, 0, 30, 44, 31, Palette.BrickBrown);
            s.Add(Stoves, 17, 298, 90, 22, 10, 19, Palette.Bronze);
            Hall_(47, 344, 0, 56, 26, 9, HallStepped);
            Stack(86, 342, 5.8, 36, 1);
            s.Add(Heap, 82, 272, 0, 24, 20, 6, Palette.DarkStone);
            s.Add(Tank, 82, 310, 0, 15, 15, 9, Palette.CopperPatina, 2);
            Hall_(163, 281, 0, 86, 44, 19, HallStepped);
            Hall_(162, 345, 0, 72, 36, 9, HallSawtooth);

            Hall_(52, 414, 0, 90, 38, 11, HallVault);
            Hall_(165, 415, 0, 78, 42, 10, HallMultiGable);
            Stack(108 - 9, 446, 4.6, 27, 1);

            s.Rack(101, 116, 101, 368, 9);
            s.Rack(8, 120, 208, 120, 8.2);
            s.Rack(8, 236, 101, 236, 8);
            s.Rack(101, 318, 210, 318, 9.6);
            s.Rack(8, 381, 208, 381, 7.4);

            s.Add(Gatehouse, 104, 6, 0, 4.4, 4, 3.5, Palette.Ashlar, 0, Stands.Over);
            s.Masts(119, 20, s.Dp - 20, 58);
            s.Scatter(260, 4, 114, s.W - 4, s.Dp - 4);
            s.Perimeter(Palette.Charcoal);
        }

        // ------------------------------------------------------------ logistics

        /// <summary>A distribution centre with trucks backed onto its docks and bay lines in the yard.</summary>
        static void Centre(Site s, double u, double v, double yaw, double length, double depth, double h, double occupancy)
        {
            length = s.Jitter(length, 2);
            h = s.Jitter(h, 0.7);
            if (!s.Long(Warehouse, u, v, yaw, length, depth, h, s.Paint(ShedWalls), 0)) return;
            int pieces = (int)Math.Ceiling(length / MaxPiece);
            double r = yaw * Math.PI / 180, cos = Math.Cos(r), sin = Math.Sin(r), piece = length / pieces;
            for (int p = 0; p < pieces; p++)
            {
                double px = -length / 2 + piece * (p + 0.5);
                int docks = DockCount(piece);
                for (int i = 0; i <= docks; i++)
                {
                    double x = px + (i - docks * 0.5) * DockPitch, z = -depth / 2 - 11;
                    double lu = u + x * cos + z * sin, lv = v - x * sin + z * cos;
                    double hu = Math.Abs(sin) > 0.5 ? 7 : 0.07, hv = Math.Abs(sin) > 0.5 ? 0.07 : 7;
                    if (s.Fits(s.Box(lu, lv, 0, hu * 2, hv * 2), Stands.OnTrack)) s.Line(lu - hu, lv - hv, lu + hu, lv + hv, Palette.Butter);
                }
                for (int i = 0; i < docks; i++)
                {
                    if (!s.Layout.Chance(occupancy)) continue;
                    int style = s.Layout.Chance(0.55) ? 1 : s.Layout.Chance(0.75) ? 0 : 2;
                    double len = style == 1 ? 13.6 : style == 0 ? 16.4 : 9.5;
                    double x = px + DockX(piece, i), z = -depth / 2 - 0.7 - len / 2;
                    s.Add(Truck, u + x * cos + z * sin, v - x * sin + z * cos, yaw, 2.7, len, 4, s.Paint(BoxPaint), style);
                }
            }
        }

        /// <summary>A row of parked lorries or trailers nosing south.</summary>
        static void Park(Site s, double u0, double u1, double v, int style, double occupancy)
        {
            double len = style == 1 ? 13.6 : style == 2 ? 9.5 : 16.4;
            for (double u = u0; u <= u1; u += 4.6)
            {
                s.Line(u - 2.36, v - len / 2, u - 2.24, v + len / 2, Palette.Cream);
                if (s.Layout.Chance(occupancy))
                    s.Add(Truck, u, v, s.Layout.Chance(0.8) ? 0 : 180, 2.7, len, 4, s.Paint(style == 3 ? TankPaint : BoxPaint), style);
            }
        }

        static void LayLogistics(Site s)
        {
            s.Yard(Palette.TowerConcrete, CityGen.Surface.Concrete);
            s.Road(8, 0, 16, s.Dp);
            s.Road(228, 0, 235, s.Dp);
            foreach (double v in new[] { 127.5, 267.5, 381.5 }) s.Road(0, v - 3.5, s.W, v + 3.5);
            s.PadAt(22, 4, 222, 64, Palette.DarkStone, CityGen.Surface.Asphalt);
            s.PadAt(60, 187, 208, 260, Palette.DarkStone, CityGen.Surface.Asphalt);
            s.PadAt(22, 274, 222, 319, Palette.DarkStone, CityGen.Surface.Asphalt);
            s.PadAt(20, 388, 108, s.Dp - 4, Palette.DarkStone, CityGen.Surface.Asphalt);

            Centre(s, 118, 89, 0, 178, 46, 11, 0.65);
            Centre(s, 274, 80, 90, 72, 38, 9, 0.6);
            Park(s, 30, 214, 17, 2, 0.35);
            s.Add(Gatehouse, 4.5, 8, 0, 4.4, 4, 3.5, Palette.Cream);

            Centre(s, 134, 160, 180, 142, 52, 13, 0.55);
            Park(s, 40, 214, 236, 1, 0.55);
            s.Add(Office, 36, 160, 90, 36, 14, 10.5, s.Paint(WorkWalls));
            s.Long(Hall, 267, 160, 0, 50, 28, s.Jitter(8, 0.5), s.Paint(ShedWalls), HallVault);
            s.Add(Canopy, 256, 204, 0, 22, 12, 6.2, Palette.Ochre);
            s.PadAt(244, 186, 286, 196, Palette.Charcoal, CityGen.Surface.Metal);
            for (double v = 186; v <= 246; v += 13) s.Add(Truck, 291, v, 0, 2.7, 9.5, 4, s.Paint(BoxPaint), 2);
            s.Add(Storage, 250, 251, 0, 18, 8, 3, Palette.DustyBlue, 4);

            Centre(s, 120, 345, 0, 196, 48, 12, 0.6);
            s.Add(Office, 268, 312, 90, 44, 16, 14, s.Paint(ShedWalls));
            s.Add(OpenShed, 268, 356, 90, 32, 14, 6, s.Paint(WorkWalls));

            Park(s, 242, 292, 28, 1, 0.6);
            Park(s, 242, 292, 284, 2, 0.6);
            Park(s, 26, 100, 400, 2, 0.6);
            Park(s, 26, 100, 434, 0, 0.45);
            s.Add(Canopy, 134, 403, 0, 24, 11, 5.6, Palette.BrickRed);
            s.Add(Tank, 120, 431, 0, 9, 9, 6, Palette.Cream, 1);
            s.Long(Hall, 140, 437, 0, 20, 13, 6, s.Paint(ShedWalls), HallGable);
            Centre(s, 183, 421, 0, 56, 38, 10, 0.6);
            Centre(s, 267, 425, 0, 54, 30, 8.5, 0.55);

            s.Masts(19.5, 20, s.Dp - 20, 56);
            s.Masts(224.5, 40, s.Dp - 20, 62);
            s.Scatter(220, 18, 4, s.W - 4, s.Dp - 4, 1 | 16);
            s.Perimeter(Palette.Steel);
        }

        // ------------------------------------------------------------ rail freight

        static void LayRail(Site s)
        {
            bool wide = s.W >= 220;
            s.Yard(Palette.DarkStone, CityGen.Surface.Concrete);
            double cross = wide ? 132 : 148;
            s.Road(0, 58, s.W, 64);
            s.Road(cross - 3, 0, cross + 3, s.Dp);
            s.Road(0, 136, s.W, 141.5);
            var tracks = new[] { 13.0, 19.5, 71, 77.5, 104 };
            for (int t = 0; t < tracks.Length; t++)
            {
                double v = tracks[t];
                s.Track(3, s.W - 3, v);
                s.Add(BufferStop, 4.2, v, 0, 2, 3, 2, Palette.BrickRed, 0, Stands.Over);
                s.Add(BufferStop, s.W - 4.2, v, 180, 2, 3, 2, Palette.BrickRed, 0, Stands.Over);
            }

            // Gantries straddle the two southern sidings and the stacks beside them.
            foreach (double u in wide ? new[] { 62.0, 205.0 } : new[] { 76.0 })
            {
                s.Add(Gantry, u + s.Layout.Range(-8, 8), 29, 0, 12, 45.6, 15, s.Finish.Chance(0.5) ? Palette.Ochre : Palette.Terracotta, 0, Stands.Over);
            }
            foreach (double v in new[] { 7.0, 51.0 })
                s.CraneRails.Add(new Pad { X0 = s.X0 + 6, Z0 = s.Z0 + v, X1 = s.X0 + s.W - 6, Z1 = s.Z0 + v });
            for (double u = 18; u < s.W - 14; u += 21.5)
                foreach (double v in new[] { 30.5, 41.5 })
                    if (s.Layout.Chance(0.82)) s.Add(Containers, u, v, 0, 19, 8.1, 7.8, s.Paint(BoxPaint));
            for (double u = 16; u < s.W - 14; u += 20.5)
                foreach (double v in new[] { 86.5, 94.5 })
                    if (s.Layout.Chance(0.55)) s.Add(Containers, u, v, 0, 19, 5.4, 5.2, s.Paint(BoxPaint), 1);

            // Rakes on the sidings; a shunting engine heads two of them.
            for (int t = 0; t < tracks.Length; t++)
            {
                double u = 9 + s.Layout.Range(0, 14);
                bool engine = t == 0 || t == 3;
                while (u < s.W - 16)
                {
                    if (engine)
                    {
                        if (s.Add(Loco, u + 7, tracks[t], 180, 13, 3, 4.3, s.Finish.Chance(0.5) ? Palette.BrickRed : Palette.DustyBlue, 0, Stands.OnTrack)) engine = false;
                        u += 14;
                        continue;
                    }
                    int style = s.Layout.Int(0, 4), count = s.Layout.Int(2, 5);
                    int paint = style == 2 ? s.Paint(TankPaint) : s.Paint(BoxPaint);
                    for (int i = 0; i < count && u < s.W - 16; i++, u += 14.6)
                        s.Add(Wagon, u + 7, tracks[t], 0, 14, 3, 4.5, style == 0 ? s.Paint(BoxPaint) : paint, style, Stands.OnTrack);
                    u += s.Layout.Range(8, 40);
                }
            }

            // Goods shed on the northern siding, offices and the lorry side beyond it.
            double shed = wide ? 150 : 94;
            s.Long(FreightShed, wide ? 70 : 52, 119, 0, wide ? 110 : 92, 24, 8, s.Paint(WorkWalls), 0);
            if (wide) s.Long(FreightShed, shed + 50, 119, 0, 74, 24, 7.2, s.Paint(WorkWalls), 0);
            else s.Long(Hall, shed + 45, 119, 0, 46, 22, 7, s.Paint(ShedWalls), HallShed);
            for (double u = 10; u < s.W - 8; u += 4.6)
                if (s.Layout.Chance(0.3)) s.Add(Truck, u, 149, s.Layout.Chance(0.5) ? 0 : 180, 2.7, 9.5, 4, s.Paint(BoxPaint), 2);
            s.Add(Office, s.W - 26, 149, 180, 28, 9, 7.2, s.Paint(WorkWalls));
            s.Add(Gatehouse, cross - 6.4, 5, 0, 4.4, 4, 3.5, Palette.Ashlar, 0, Stands.Over);

            for (double u = 20; u < s.W - 12; u += 52)
            {
                s.Add(LightMast, u, 54.5, 0, 2.8, 1, 16, Palette.Steel);
                s.Add(LightMast, u + 20, 98.8, 0, 2.8, 1, 14, Palette.Steel);
            }
            s.Scatter(70, 4, 81, s.W - 4, s.Dp - 4, 1 | 2 | 4 | 32);
            s.Scatter(20, 4, 46, s.W - 4, 56, 4 | 32);
            s.Perimeter(Palette.Charcoal);
        }

        // ------------------------------------------------------------ workshops

        static void LayWorkshops(Site s)
        {
            s.Yard(Palette.Paving, CityGen.Surface.Concrete);
            double mid = s.W / 2, band = s.Dp / 4;
            s.Road(mid - 3, 0, mid + 3, s.Dp);
            for (int i = 1; i < 4; i++) s.Road(0, band * i - 3, s.W, band * i + 3);

            // A shuffled deck: every plot of a zone gets its own kind of building; -1 open shed, -2 materials yard.
            var deck = new[] { HallSawtooth, HallVault, HallMonitor, -1, HallShed, HallMultiGable, -2, HallStepped, HallGable, HallSawtooth, -1, HallFlat, HallVault, -2, HallMonitor, HallGable };
            for (int i = deck.Length - 1; i > 0; i--)
            {
                int j = s.Layout.Int(0, i);
                var t = deck[i]; deck[i] = deck[j]; deck[j] = t;
            }
            int plot = 0;
            bool chimney = false;
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 2; column++)
                    for (int half = 0; half < 2; half++)
                    {
                        double u0 = column == 0 ? 3 : mid + 4, u1 = column == 0 ? mid - 4 : s.W - 3;
                        double v0 = band * row + (row == 0 ? 2 : 4), v1 = band * (row + 1) - (row == 3 ? 2 : 4);
                        double h2 = (v1 - v0) / 2, low = v0 + h2 * half, high = low + h2;
                        Plot(s, u0, low, u1, high, deck[plot++ % deck.Length]);
                        if (!chimney && row >= 1)
                            chimney = s.Add(Chimney, column == 0 ? u0 + 2.6 : u1 - 2.6, high - 3, 0, 4.6, 4.6, s.Jitter(27, 3), Palette.BrickRed, 0);
                    }
            s.Add(Gatehouse, mid - 7, 5, 0, 4.4, 4, 3.5, Palette.Ashlar);
            s.Masts(mid + 4.4, 16, s.Dp - 16, 54);
            s.Scatter(380, 3, 3, s.W - 3, s.Dp - 3);
            s.Perimeter(s.Finish.Chance(0.5) ? Palette.Charcoal : Palette.DarkTimber);
        }

        static void Plot(Site s, double u0, double v0, double u1, double v1, int what)
        {
            double pw = u1 - u0, ph = v1 - v0, cu = (u0 + u1) / 2;
            bool back = s.Layout.Chance(0.5);
            if (what == -2)
            {
                // Materials under the open sky, with a little store at one end.
                s.Long(Hall, u0 + 9, (v0 + v1) / 2, 90, ph - 14, 9, s.Jitter(4.5, 0.4), s.Paint(WorkWalls), HallShed);
                for (double u = u0 + 24; u < u1 - 6; u += 13)
                    for (double v = v0 + 8; v < v1 - 5; v += 11)
                    {
                        int style = s.Layout.Int(0, 5);
                        int color = style == 3 ? Palette.DarkStone : style == 1 ? Palette.Ochre : s.Paint(BoxPaint);
                        s.Add(Storage, u, v, s.Layout.Chance(0.5) ? 0 : 90, s.Jitter(8, 1), s.Jitter(8, 1), 3, color, style);
                    }
                return;
            }
            // Fittings stand up to five metres off a wall, so the hall keeps that distance from the plot's edge.
            double w = pw * s.Layout.Range(0.62, 0.86), d = Math.Min(ph - 14, s.Layout.Range(19, 30)), h = s.Layout.Range(5.6, 9.4);
            if (what == HallVault || what == HallMonitor) h = Math.Max(h, 6.4);
            if (what == HallStepped) h *= 0.85;
            double yaw = back ? 0 : 180, v2 = back ? v1 - 5.5 - d / 2 : v0 + 5.5 + d / 2;
            int colour = s.Paint(WorkWalls);
            for (int attempt = 0; attempt < 3; attempt++, w *= 0.66)
            {
                double u = cu + s.Layout.Range(-1, 1) * Math.Max(0, (pw - w) / 2 - 2.5);
                if (attempt > 0) u = attempt == 1 ? u0 + 2.5 + w / 2 : u1 - 2.5 - w / 2;
                bool placed = what == -1
                    ? s.Add(OpenShed, u, v2, yaw, w, Math.Min(d, 18), Math.Min(h, 7), colour)
                    : s.Long(Hall, u, v2, yaw, w, d, h, colour, what);
                if (!placed) continue;
                // A store or a works office in what is left beside it.
                double free = u - w / 2 - u0 > u1 - u - w / 2 ? u - w / 2 - u0 : u1 - u - w / 2;
                if (free > 15)
                {
                    double w3 = Math.Min(free - 7, 20), u3 = u - w / 2 - u0 > u1 - u - w / 2 ? u0 + 1.5 + w3 / 2 : u1 - 1.5 - w3 / 2;
                    if (s.Layout.Chance(0.3)) s.Add(Office, u3, v2, yaw, w3, 10, s.Jitter(7.4, 0.5), s.Paint(WorkWalls));
                    else s.Long(Hall, u3, v2, yaw, w3, s.Jitter(13, 2), s.Jitter(4.6, 0.5), s.Paint(WorkWalls), s.Layout.Chance(0.5) ? HallShed : HallGable);
                }
                // Stock and a lorry in the yard the hall faces.
                double yard = back ? v0 + 6 : v1 - 6;
                for (int k = -1; k <= 1; k++)
                {
                    int style = s.Layout.Int(0, 5);
                    double at = cu + k * pw * 0.31 + s.Layout.Range(-2, 2);
                    if (k == 1 && s.Layout.Chance(0.6)) s.Add(Truck, at, yard, 90, 2.7, 9.5, 4, s.Paint(BoxPaint), 2);
                    else s.Add(Storage, at, yard, 0, s.Jitter(10, 2), 6, 3, style == 3 ? Palette.DarkStone : s.Paint(BoxPaint), style);
                }
                return;
            }
        }

        // ------------------------------------------------------------ utilities

        static void LayPowerPlant(Site s)
        {
            s.Yard(Palette.Paving, CityGen.Surface.Concrete);
            s.Road(80, 0, 87, s.Dp);
            s.Road(0, 150, s.W, 156);
            s.PadAt(8, 8, 76, 146, Palette.Meadow, CityGen.Surface.Vegetation);
            s.PadAt(184, 8, 256, 128, Palette.BrickBrown, CityGen.Surface.Matte);
            s.PadAt(6, 160, 78, 252, Palette.Meadow, CityGen.Surface.Vegetation);

            s.Add(CoolingTower, 43, 45, 0, 52, 52, s.Jitter(52, 3), Palette.TowerConcrete);
            s.Add(CoolingTower, 44, 108, 0, 44, 44, s.Jitter(42, 2), Palette.Ashlar);
            s.Long(Hall, 138, 38, 0, 80, 28, 12, s.Paint(ShedWalls), HallVault);
            s.Long(Hall, 129, 90, 0, 56, 38, s.Jitter(26, 1.5), Palette.BrickRed, HallFlat);
            s.Add(Chimney, 174, 82, 0, 8, 8, s.Jitter(58, 2), Palette.Steel, 1);
            s.Add(Chimney, 174, 107, 0, 7, 7, s.Jitter(48, 2), Palette.BrickRed, 0);
            s.Add(Heap, 222, 36, 0, 60, 26, 9, Palette.Charcoal);
            s.Add(Heap, 224, 72, 0, 54, 22, 7.5, Palette.Charcoal);
            s.Add(Stacker, 220, 115, 0, 46, 6, 12, Palette.Ochre);
            s.Add(Conveyor, 187, 95.5, 180, 58, 4, 23, Palette.Steel, 0, Stands.Over);
            for (int i = 0; i < 3; i++) s.Add(Transformer, 108 + i * 17, 10, 0, 10, 8, 5, Palette.DustyBlue);
            s.Long(Hall, 126, 123, 0, 40, 12, 6.5, s.Paint(WorkWalls), HallFlat);

            // Water treatment basins.
            s.Add(Tank, 24, 180, 0, 30, 30, 4.5, Palette.TowerConcrete, 2);
            s.Add(Tank, 58, 180, 0, 26, 26, 5, Palette.Ashlar, 2);
            s.Add(Tank, 25, 222, 0, 36, 36, 5.5, Palette.TowerConcrete, 2);
            s.Add(Tank, 62, 224, 0, 18, 18, 10, Palette.CopperPatina, 1);
            s.Long(Hall, 40, 262, 0, 46, 18, 6, s.Paint(WorkWalls), HallSawtooth);

            s.Add(Tank, 112, 186, 0, 30, 30, 16, s.Paint(TankPaint), 0);
            s.Add(Tank, 147, 186, 0, 28, 28, 18, s.Paint(TankPaint), 0);
            s.Add(Tank, 182, 182, 0, 19, 19, 16, Palette.Cream, 3);
            s.Add(Tank, 207, 182, 0, 19, 19, 14, Palette.Cream, 3);
            s.Long(Hall, 128, 241, 0, 56, 30, 8, s.Paint(HeavyWalls), HallSawtooth);
            s.Long(Hall, 194, 243, 0, 46, 28, 9, s.Paint(HeavyWalls), HallMonitor);
            s.Add(Gasholder, 242, 254, 0, 30, 30, 21, Palette.CopperPatina);
            s.Add(Office, 242, 205, 90, 40, 15, 10.5, s.Paint(ShedWalls));

            s.Rack(8, 140, 252, 140, 8.6);
            s.Rack(93, 6, 93, 272, 7.6);
            s.Rack(95, 162, 228, 162, 6.6);
            s.Add(Gatehouse, 76, 5, 0, 4.4, 4, 3.5, Palette.Ashlar, 0, Stands.Over);
            s.Masts(77, 24, s.Dp - 20, 60);
            s.Scatter(110, 90, 4, s.W - 4, s.Dp - 4, 4 | 16 | 32);
            s.Perimeter(Palette.DarkStone);
        }

        static void LayTankFarm(Site s)
        {
            s.Yard(Palette.Paving, CityGen.Surface.Concrete);
            s.Road(85, 0, 91, s.Dp);
            s.Road(0, 132, s.W, 138);
            s.PadAt(4, 4, 83, 130, Palette.Limestone, CityGen.Surface.Matte);
            s.PadAt(98, 4, s.W - 4, 130, Palette.Limestone, CityGen.Surface.Matte);
            s.PadAt(5, 143, 80, 236, Palette.DarkStone, CityGen.Surface.Matte);
            s.PadAt(96, 143, s.W - 4, s.Dp - 4, Palette.Meadow, CityGen.Surface.Vegetation);

            void Store(double u, double v, double w, double h, int style)
            {
                if (s.Add(Tank, u, v, 0, w, w, s.Jitter(h, 0.8), style == 3 ? Palette.Cream : s.Paint(TankPaint), style))
                    s.Add(Bund, u, v, 0, w + 3, w + 3, 1.1, Palette.Ashlar, 0, Stands.Over);
            }
            Store(25, 30, 34, 14, 0); Store(63, 30, 30, 18, 1);
            Store(27, 87, 38, 12, 2); Store(65, 75, 26, 22, 0); Store(66, 111, 19, 13, 1);
            Store(120, 32, 40, 14, 1); Store(157, 36, 28, 20, 0);
            Store(117, 90, 32, 16, 2); Store(155, 76, 19, 15, 3); Store(156, 107, 19, 16, 3);

            // The substation: transformers, portals and the control house.
            for (int i = 0; i < 3; i++) s.Add(Transformer, 18 + i * 24, 155, 0, 10, 8, s.Jitter(5, 0.4), Palette.DustyBlue);
            for (int i = 0; i < 3; i++) s.Add(BusGantry, 43, 176 + i * 21, 0, 62, 12, 10 + i, Palette.Steel);
            s.Long(Hall, 36, 252, 0, 40, 15, 6.5, s.Paint(WorkWalls), HallFlat);
            foreach (double u in new[] { 22.0, 64.0 }) s.Add(Fence, u, 240, 0, 32, 0.3, 2.3, Palette.Steel);

            var pylons = new[] { 156.0, 214, 270 };
            for (int i = 0; i < pylons.Length; i++)
            {
                s.Add(Pylon, 116, pylons[i], 0, 15, 9, s.Jitter(31, 1), Palette.Steel);
                if (i > 0) s.Add(Wires, 116, (pylons[i] + pylons[i - 1]) / 2, 270, pylons[i] - pylons[i - 1], 14, 30, Palette.Charcoal, 0, Stands.Over);
            }
            s.Add(Office, 158, 162, 90, 28, 13, 9, s.Paint(ShedWalls));
            s.Long(Hall, 154, 214, 90, 40, 26, 7.5, s.Paint(HeavyWalls), HallGable);
            s.Add(Tank, 148, 258, 0, 20, 20, 11, Palette.CopperPatina, 1);

            s.Rack(4, 127, 174, 127, 6.4);
            s.Rack(95, 6, 95, 272, 7.2);
            s.Add(Gatehouse, 81, 5, 0, 4.4, 4, 3.5, Palette.Ashlar, 0, Stands.Over);
            s.Masts(83, 20, s.Dp - 16, 62);
            s.Scatter(70, 4, 140, s.W - 4, s.Dp - 4, 4 | 16);
            s.Perimeter(Palette.DarkStone);
        }

        // ------------------------------------------------------------ the ground

        /// <summary>Flat surfaces of all industrial zones, built once: yards, service roads, sidings.</summary>
        public static void Ground(MeshData ground, CityPlan city)
        {
            var site = Layout(city);
            var m = ground;
            m.ResetFrame();
            var up = V(0, 1, 0);
            foreach (var (zone, color, surface) in site.Yards)
            {
                var o = zone.Outline;
                var centre = Poly.Centroid(o);
                for (int i = 0; i < o.Count; i++)
                {
                    P2 a = o[i], b = o[(i + 1) % o.Count];
                    Face3(m, new P3(centre.X, 0.10, centre.Z), new P3(a.X, 0.10, a.Z), new P3(b.X, 0.10, b.Z), up, color, surface);
                    var outward = Poly.InwardNormal(o, i) * -1;
                    Face4(m, new P3(a.X, -0.05, a.Z), new P3(b.X, -0.05, b.Z), new P3(b.X, 0.10, b.Z), new P3(a.X, 0.10, a.Z), new P3(outward.X, 0, outward.Z), Palette.DarkStone, CityGen.Surface.Concrete);
                }
            }
            void Flat(double x0, double z0, double x1, double z1, float y, int color, int surface) =>
                Face4(m, new P3(x0, y, z0), new P3(x1, y, z0), new P3(x1, y, z1), new P3(x0, y, z1), up, color, surface);
            foreach (var p in site.Pads) Flat(p.X0, p.Z0, p.X1, p.Z1, 0.12f, p.Color, p.Surface);
            foreach (var r in site.Roads)
            {
                Flat(r.X0, r.Z0, r.X1, r.Z1, 0.14f, r.Color, r.Surface);
                bool alongX = r.X1 - r.X0 > r.Z1 - r.Z0;
                double from = alongX ? r.X0 : r.Z0, to = alongX ? r.X1 : r.Z1, c = alongX ? (r.Z0 + r.Z1) / 2 : (r.X0 + r.X1) / 2;
                for (double t = from + 2; t < to - 3; t += 6)
                {
                    double x0 = alongX ? t : c - 0.08, x1 = alongX ? t + 2.5 : c + 0.08, z0 = alongX ? c - 0.08 : t, z1 = alongX ? c + 0.08 : t + 2.5;
                    bool crosses = false;
                    foreach (var o in site.Roads)
                        if ((o.X0 != r.X0 || o.Z0 != r.Z0) && x1 > o.X0 && x0 < o.X1 && z1 > o.Z0 && z0 < o.Z1) crosses = true;
                    foreach (var k in site.Tracks) if (x1 > k.X0 && x0 < k.X1 && z1 > k.Z0 - 2 && z0 < k.Z0 + 2) crosses = true;
                    if (!crosses) Flat(x0, z0, x1, z1, 0.16f, Palette.Cream, CityGen.Surface.Plastic);
                }
            }
            foreach (var l in site.Lines) Flat(l.X0, l.Z0, l.X1, l.Z1, 0.16f, l.Color, l.Surface);
            foreach (var t in site.Tracks)
            {
                double x0 = t.X0, x1 = t.X1, z = t.Z0;
                Flat(x0, z - 1.5, x1, z + 1.5, 0.17f, Palette.TowerConcrete, CityGen.Surface.Stone);
                foreach (int side in new[] { -1, 1 })
                    Face4(m, new P3(x0, 0.17, z + side * 1.5), new P3(x1, 0.17, z + side * 1.5), new P3(x1, 0.10, z + side * 1.9), new P3(x0, 0.10, z + side * 1.9),
                          V(0, 1, side), Palette.TowerConcrete, CityGen.Surface.Stone);
                for (double x = x0 + 0.4; x < x1 - 0.4; x += 0.95)
                    Flat(x, z - 1.2, x + 0.28, z + 1.2, 0.19f, Palette.DarkTimber, CityGen.Surface.Wood);
                foreach (float side in new[] { -0.75f, 0.75f })
                    Bx(m, (float)x0, 0.17f, (float)z + side - 0.045f, (float)x1, RailTop, (float)z + side + 0.045f, Palette.Steel, CityGen.Surface.Metal);
                // Level crossings where a road runs over the siding.
                foreach (var r in site.Roads)
                {
                    if (r.X1 - r.X0 > r.Z1 - r.Z0 || z < r.Z0 || z > r.Z1 || r.X0 < x0 || r.X1 > x1) continue;
                    foreach (var (a, b) in new[] { (-1.6, -0.86), (-0.64, 0.64), (0.86, 1.6) })
                        Flat(r.X0, z + a, r.X1, z + b, 0.29f, Palette.Charcoal, CityGen.Surface.Asphalt);
                }
            }
            foreach (var c in site.CraneRails)
                Bx(m, (float)c.X0, 0.10f, (float)c.Z0 - 0.14f, (float)c.X1, 0.2f, (float)c.Z0 + 0.14f, Palette.Charcoal, CityGen.Surface.Metal);
        }
    }
}
