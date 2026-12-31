using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The land-use zones that are neither park nor industry: retail and business parks, the bus station and depot, and
    /// the woods and green belts inside the city. The layout is authored per zone kind in metres from the zone's
    /// south-west corner (u east, v north); the city seed moves sizes a little and places the trees, the detail seed
    /// changes finishes. Item frame as for industry: W along local x, D along local z, the front is local -z.
    /// Meshes are in HubsMesh.cs. Scenery only: no colliders.
    /// </summary>
    public static partial class Hubs
    {
        public const int Store = 1, Office = 2, CarRow = 3, PylonSign = 4, TrolleyBay = 5, Bus = 6, Platform = 7,
            Terminal = 8, DepotShed = 9, FuelCanopy = 10, Fence = 11, Grove = 12, Boulders = 13, LogPile = 14,
            Stand = 15, LampPost = 16;

        /// <summary>Spacing of parked cars along a row, and of depot buses across their yard.</summary>
        public const double CarPitch = 2.7, BusPitch = 5.0;
        public const double BusLength = 12, BusWidth = 2.55;

        struct Flat { public List<P2> Outline; public float Y; public int Color, Surface; }

        sealed class Layout
        {
            public readonly List<SiteItem> Items = new List<SiteItem>();
            public readonly List<Flat> Flats = new List<Flat>();
            public LandUseZone Zone;
            public double X0, Z0, W, D;
            public CityRandom Shape, Finish;
            public readonly List<OBB> Landmarks = new List<OBB>();

            public void Open(CityPlan city, LandUseZone zone)
            {
                Zone = zone;
                double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                foreach (var p in zone.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
                X0 = x0; Z0 = z0; W = x1 - x0; D = z1 - z0;
                var config = city.Manifest.Config;
                ulong owner = CityRandom.Id(zone.Name);
                Shape = new CityRandom(config.Seed, CityStream.Parcel, owner);
                Finish = new CityRandom(config.DetailSeed != 0 ? config.DetailSeed : config.Seed, CityStream.Variation, owner);
            }

            public P2 At(double u, double v) => new P2(X0 + u, Z0 + v);

            /// <summary>Adds the thing unless any corner of its footprint would leave the zone (zones may be trimmed by the route).</summary>
            public bool Put(int kind, double u, double v, double w, double d, double h, int color = 0, double yaw = 0)
            {
                var box = new OBB(At(u, v), w, d, yaw);
                foreach (var c in box.Corners()) if (!Zone.Contains(c)) return false;
                foreach (var mark in Landmarks) if (mark.Overlaps(box)) return false;
                Items.Add(new SiteItem { Kind = kind, At = box.Center, Yaw = yaw, W = w, D = d, H = h, Color = color, Variant = Finish.Next() });
                return true;
            }

            /// <summary>A flat surface over the whole zone outline.</summary>
            public void Floor(float y, int color, int surface) => Flats.Add(new Flat { Outline = Zone.Outline, Y = y, Color = color, Surface = surface });

            /// <summary>A flat rectangle, cut to the zone.</summary>
            public void Pad(double u0, double v0, double u1, double v1, float y, int color, int surface)
            {
                var poly = Poly.Rect(X0 + u0, Z0 + v0, X0 + u1, Z0 + v1);
                for (int i = 0; i < Zone.Outline.Count && poly.Count >= 3; i++)
                    poly = Poly.Clip(poly, Zone.Outline[i], Poly.InwardNormal(Zone.Outline, i));
                if (poly.Count >= 3) Flats.Add(new Flat { Outline = poly, Y = y, Color = color, Surface = surface });
            }
        }

        static readonly int[] StoreWalls = { Palette.Cream, Palette.TowerStone, Palette.Terracotta, Palette.DustyBlue, Palette.Sage, Palette.Butter };
        static readonly int[] OfficeWalls = { Palette.TowerStone, Palette.Limestone, Palette.GlassSky, Palette.TowerConcrete, Palette.Cream };
        static readonly int[] CarPaint = { Palette.Cream, Palette.DustyBlue, Palette.BrickRed, Palette.Charcoal, Palette.Steel, Palette.Sage, Palette.Ochre, Palette.TowerStone };

        public static List<SiteItem> Plan(CityPlan city) => Lay(city).Items;

        static Layout Lay(CityPlan city)
        {
            var site = new Layout();
            foreach (var b in city.Buildings) if (b.Landmark) site.Landmarks.Add(b.Footprint.Grow(3));
            foreach (var zone in city.Zones)
            {
                if (!zone.IsHub) continue;
                site.Open(city, zone);
                switch (zone.Kind)
                {
                    case ZoneKind.RetailPark: LayRetail(site); break;
                    case ZoneKind.BusinessPark: LayBusiness(site); break;
                    case ZoneKind.BusStation: LayStation(site); break;
                    case ZoneKind.BusDepot: LayDepot(site); break;
                    case ZoneKind.Woodland: LayWoods(site); break;
                    case ZoneKind.Farmland: LayFarm(site); break;
                }
            }
            return site;
        }

        // ------------------------------------------------------------ commerce

        /// <summary>A row of stores along the north side facing a car park, small shops along the south.</summary>
        static void LayRetail(Layout s)
        {
            s.Floor(0.10f, Palette.TowerConcrete, Surface.Concrete);
            s.Pad(4, 4, s.W - 4, s.D - 50, 0.12f, Palette.Asphalt, Surface.Asphalt);
            int stores = Math.Max(1, (int)(s.W / 68));
            double pitch = (s.W - 12) / stores;
            for (int i = 0; i < stores; i++)
                s.Put(Store, 6 + pitch * (i + 0.5), s.D - 25, pitch - 4, s.Shape.Range(34, 40), s.Shape.Range(8, 11.5), s.Finish.Pick(StoreWalls));
            // Double rows of bays with a driving aisle between them.
            int row = 0;
            for (double v = 30; v < s.D - 56; v += 16)
            {
                if (row++ % 3 == 2)
                {
                    s.Pad(10, v - 0.5, s.W - 10, v + 5.9, 0.16f, Palette.Meadow, Surface.Vegetation);
                    for (double u = 16; u < s.W - 14; u += 24) Line(s, u, v + 2.7, 6, 3, TreeSpecies.Birch, 7);
                    continue;
                }
                for (double u = 14; u + 30 <= s.W - 8; u += 34)
                    foreach (var back in new[] { 0.0, 5.4 })
                    {
                        s.Put(CarRow, u + 15, v + back, 29.7, 4.6, 1.5);
                        for (double t = 0; t <= 29.7; t += CarPitch)
                            s.Pad(u + t - 0.06, v + back - 2.4, u + t + 0.06, v + back + 2.4, 0.14f, Palette.Cream, Surface.Plastic);
                    }
                s.Put(LampPost, s.W * 0.5, v + 10.7, 0.5, 0.5, 8);
                s.Put(TrolleyBay, 9, v + 2.7, 3, 5, 2.3);
            }
            s.Put(PylonSign, 8, 8, 4, 1.2, 16, Palette.Terracotta);
            for (double u = 24; u + 9 < s.W - 6; u += s.W * 0.32)
                s.Put(Store, u + 9, 12, 16, 10, 4.6, s.Finish.Pick(StoreWalls), 180);
        }

        /// <summary>Office pavilions on lawns, each with its own car row, around a central drive.</summary>
        static void LayBusiness(Layout s)
        {
            s.Floor(0.10f, Palette.Meadow, Surface.Vegetation);
            double mid = s.D * 0.5;
            s.Pad(0, mid - 3.5, s.W, mid + 3.5, 0.13f, Palette.Asphalt, Surface.Asphalt);
            for (double u = 8; u + 44 <= s.W - 4; u += 52)
            {
                s.Pad(u + 20, 6, u + 24, s.D - 6, 0.12f, Palette.Paving, Surface.Concrete);
                foreach (bool north in new[] { false, true })
                {
                    double v = north ? mid + (s.D - mid) * 0.62 : mid * 0.38;
                    double lot = north ? mid + 9 : mid - 9;
                    s.Put(Office, u + 22, v, s.Shape.Range(28, 36), s.Shape.Range(15, 19), 3.6 * s.Shape.Int(3, 6), s.Finish.Pick(OfficeWalls), north ? 0 : 180);
                    s.Pad(u + 6, lot - 3, u + 38, lot + 3, 0.135f, Palette.Asphalt, Surface.Asphalt);
                    s.Put(CarRow, u + 22, lot, 29.7, 4.6, 1.5);
                    s.Put(LampPost, u + 45, lot, 0.5, 0.5, 6);
                    Clump(s, u + 46, v, 4.5, 4, TreeSpecies.Birch);
                }
            }
            for (double u = 6; u < s.W - 24; u += 30)
            {
                foreach (double v in new[] { mid - 17, mid + 17 }) Line(s, u, v, 8, 3, TreeSpecies.Oak, 8);
                Line(s, u, 4, 7, 4, TreeSpecies.Spruce, 10);
                Line(s, u, s.D - 4, 7, 4, TreeSpecies.Spruce, 10);
            }
        }

        // ------------------------------------------------------------ public transport

        /// <summary>Sheltered platforms with a bus in the bay beside each, and the waiting hall at the north end.</summary>
        static void LayStation(Layout s)
        {
            s.Floor(0.10f, Palette.Asphalt, Surface.Asphalt);
            double length = Math.Min(30, s.W - 14);
            for (double v = 9; v <= s.D - 24; v += 11)
            {
                s.Pad(s.W * 0.5 - length * 0.5, v - 1.6, s.W * 0.5 + length * 0.5, v + 1.6, 0.22f, Palette.Paving, Surface.Concrete);
                s.Put(Platform, s.W * 0.5, v, length, 3.0, 3.4, Palette.DustyBlue);
                double u = s.W * 0.5 + s.Shape.Range(-length * 0.2, length * 0.2);
                if (s.Shape.Chance(0.8)) s.Put(Bus, u, v + 4.2, BusWidth, BusLength, 3.1, s.Finish.Pick(CarPaint), 90);
                for (double t = 3; t < length - 2; t += 3.2)
                    s.Pad(s.W * 0.5 - length * 0.5 + t, v + 2.6, s.W * 0.5 - length * 0.5 + t + 1.6, v + 2.76, 0.14f, Palette.Butter, Surface.Plastic);
            }
            s.Put(Terminal, s.W * 0.5, s.D - 8, Math.Min(34, s.W - 8), 9, 6.5, Palette.Limestone);
            s.Put(LampPost, 4, 4, 0.5, 0.5, 8);
            s.Put(LampPost, s.W - 4, 4, 0.5, 0.5, 8);
        }

        /// <summary>A shed across the north, the fleet parked in ranks in front of it, a fuel canopy by the gate, a fence.</summary>
        static void LayDepot(Layout s)
        {
            s.Floor(0.10f, Palette.TowerConcrete, Surface.Concrete);
            s.Put(DepotShed, s.W * 0.5, s.D - 19, s.W - 14, 30, 7.5, Palette.BrickRed);
            for (double v = 36; v + BusLength * 0.5 < s.D - 42; v += 18)
                for (double u = 10; u < s.W - 24; u += BusPitch)
                {
                    s.Pad(u - 0.08, v - 6.6, u + 0.08, v + 6.6, 0.14f, Palette.Butter, Surface.Plastic);
                    if (s.Shape.Chance(0.72)) s.Put(Bus, u + BusPitch * 0.5, v, BusWidth, BusLength, 3.1, s.Finish.Pick(CarPaint));
                }
            s.Put(FuelCanopy, s.W - 13, 34, 14, 9, 5.2, Palette.Ochre);
            s.Put(Office, s.W - 14, 62, 16, 12, 7.2, Palette.Cream, 270);
            // Fence with a gate in the middle of the south side.
            for (double u = 6; u < s.W - 6; u += 12)
                if (Math.Abs(u + 6 - s.W * 0.5) > 8) s.Put(Fence, u + 6, 1, 12, 0.3, 2.2);
            for (double v = 6; v < s.D - 6; v += 12)
            {
                s.Put(Fence, 1, v + 6, 12, 0.3, 2.2, 0, 90);
                s.Put(Fence, s.W - 1, v + 6, 12, 0.3, 2.2, 0, 90);
            }
            s.Put(LampPost, s.W * 0.25, 18, 0.5, 0.5, 9);
            s.Put(LampPost, s.W * 0.75, 18, 0.5, 0.5, 9);
        }

        // ------------------------------------------------------------ woods

        const double TreePitch = 7.2, GroveCell = 30;

        /// <summary>
        /// A real wood: trees on a jittered grid in stands of one leading species, a winding path through it and a
        /// clearing with timber, rocks and a hunting stand.
        /// </summary>
        static void LayWoods(Layout s)
        {
            s.Floor(0.09f, Palette.HillGrass, Surface.Vegetation);
            bool alongX = s.W >= s.D;
            double span = alongX ? s.W : s.D, across = alongX ? s.D : s.W;
            double phase = s.Shape.Range(0, Math.PI * 2), sway = across * 0.18;
            double PathAt(double t) => across * 0.5 + sway * Math.Sin(t / 47 + phase);
            P2 Local(double t, double a) => alongX ? s.At(t, a) : s.At(a, t);
            for (double t = 0; t < span - 0.1; t += 8)
            {
                double t1 = Math.Min(span, t + 8);
                var a = Local(t, PathAt(t)); var b = Local(t1, PathAt(t1));
                var side = (b - a).Normalized.Right * 1.7;
                var strip = new List<P2> { a + side, b + side, b - side, a - side };
                if (strip.TrueForAll(p => s.Zone.Contains(p))) s.Flats.Add(new Flat { Outline = strip, Y = 0.13f, Color = Palette.Ochre, Surface = Surface.Stone });
            }

            var clearing = Poly.Centroid(s.Zone.Outline) + new P2(s.Shape.Range(-20, 20), s.Shape.Range(-12, 12));
            double radius = Math.Min(19, across * 0.2);
            var ring = new List<P2>();
            for (int i = 0; i < 12; i++) ring.Add(clearing + new P2(Math.Cos(i * Math.PI / 6), Math.Sin(i * Math.PI / 6)) * radius);
            if (ring.TrueForAll(p => s.Zone.Contains(p))) s.Flats.Add(new Flat { Outline = ring, Y = 0.11f, Color = Palette.Meadow, Surface = Surface.Vegetation });

            var cells = new SortedDictionary<(int, int), List<P2>>();
            for (double u = 3; u < s.W - 2; u += TreePitch)
                for (double v = 3; v < s.D - 2; v += TreePitch)
                {
                    double ju = u + s.Shape.Range(-2.6, 2.6), jv = v + s.Shape.Range(-2.6, 2.6);
                    var p = s.At(ju, jv);
                    if (!s.Zone.Contains(p, -2.5) || P2.Distance(p, clearing) < radius + 2) continue;
                    if (Math.Abs((alongX ? jv : ju) - PathAt(alongX ? ju : jv)) < 4.5) continue;
                    var key = ((int)(ju / GroveCell), (int)(jv / GroveCell));
                    if (!cells.TryGetValue(key, out var list)) cells.Add(key, list = new List<P2>());
                    list.Add(p);
                }
            var mix = new[] { TreeSpecies.Spruce, TreeSpecies.Spruce, TreeSpecies.Pine, TreeSpecies.Oak, TreeSpecies.Oak, TreeSpecies.Birch };
            foreach (var cell in cells) Grove_(s, cell.Value, s.Shape.Pick(mix));

            s.Put(LogPile, clearing.X - s.X0 + radius * 0.35, clearing.Z - s.Z0, 5, 2.4, 1.6);
            s.Put(Boulders, clearing.X - s.X0 - radius * 0.4, clearing.Z - s.Z0 + radius * 0.3, 6, 6, 1.6);
            s.Put(Stand, clearing.X - s.X0, clearing.Z - s.Z0 - radius * 0.55, 2.4, 2.8, 5.8, 0, s.Shape.Range(0, 360));
        }

        static void Grove_(Layout s, List<P2> trunks, TreeSpecies species, double height = 15)
        {
            var centre = new P2(0, 0);
            foreach (var p in trunks) centre = centre + p;
            centre = centre * (1.0 / trunks.Count);
            s.Items.Add(new SiteItem { Kind = Grove, At = centre, W = GroveCell, D = GroveCell, H = height, Color = (int)species, Variant = s.Finish.Next(), Points = trunks.ToArray() });
        }

        /// <summary>Trees of one kind in a straight line going east, for avenues and planted strips.</summary>
        static void Line(Layout s, double u, double v, double pitch, int count, TreeSpecies species, double height)
        {
            var trunks = new List<P2>();
            for (int i = 0; i < count; i++)
            {
                var p = s.At(u + i * pitch, v);
                if (s.Zone.Contains(p, -1.5) && !s.Landmarks.Exists(m => m.Overlaps(new OBB(p, 2, 2, 0)))) trunks.Add(p);
            }
            if (trunks.Count > 0) Grove_(s, trunks, species, height);
        }

        /// <summary>A few trees of one kind around a spot, for planting between buildings.</summary>
        static void Clump(Layout s, double u, double v, double spread, int count, TreeSpecies species)
        {
            var trunks = new List<P2>();
            for (int i = 0; i < count; i++)
            {
                var p = s.At(u + s.Shape.Range(-spread, spread), v + s.Shape.Range(-spread * 2, spread * 2));
                if (s.Zone.Contains(p, -2)) trunks.Add(p);
            }
            if (trunks.Count > 0) Grove_(s, trunks, species, 10);
        }
    }
}
