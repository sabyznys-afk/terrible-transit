using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The woods around the city, planned in patches so they can be streamed. A patch is 128 m square; what grows in it is
    /// worked out inside <see cref="Build"/> from the item alone, the same at every level of detail, so nothing moves when
    /// a patch changes level. Where the woods are comes from <see cref="Landscape.Cover"/> and never changes; the detail
    /// seed only chooses the individual trees.
    /// </summary>
    public static partial class Forest
    {
        /// <summary>A 128 m patch of open country: woods, hedgerows, groves, tracks.</summary>
        public const int Country = 1;
        /// <summary>Trees on free ground just inside the city's edge; the item carries their places.</summary>
        public const int Fringe = 2;

        public const double PatchM = 128;
        const int Head = 4;                 // Points before the road segments or tree places
        const double RoadM = 6.5;

        // ------------------------------------------------------------ planning

        public static List<SiteItem> Plan(CityPlan city)
        {
            var plan = city.Masterplan;
            var b = LandBounds.Of(plan);
            var config = city.Manifest.Config;
            int seed = config.DetailSeed != 0 ? config.DetailSeed : config.Seed;
            var roads = Landscape.CountryRoads(plan);
            var steadings = Countryside.Steadings(plan);
            foreach (var steading in steadings)
            {
                var lane = new CountryRoad();
                lane.Points.AddRange(steading.Lane);
                roads.Add(lane);
            }
            var items = new List<SiteItem>();
            var fringe = FringePlaces(city, b, seed);

            int i0 = (int)Math.Ceiling(b.X0 / PatchM), i1 = (int)Math.Floor(b.X1 / PatchM);
            int k0 = (int)Math.Ceiling(b.Z0 / PatchM), k1 = (int)Math.Floor(b.Z1 / PatchM);
            for (int i = i0; i < i1; i++)
                for (int k = k0; k < k1; k++)
                {
                    var centre = new P2((i + 0.5) * PatchM, (k + 0.5) * PatchM);
                    ulong id = CityRandom.Id(centre, 120);
                    ulong variant = new CityRandom(seed, CityStream.Vegetation, id).Next();
                    if (fringe.TryGetValue((i, k), out var places))
                        items.Add(Item(Fringe, centre, variant, b, places, 0));
                    if (!Grows(b, centre)) continue;
                    var near = new List<P2>();
                    foreach (var road in roads)
                        for (int n = 0; n + 1 < road.Points.Count; n++)
                        {
                            P2 p = road.Points[n], q = road.Points[n + 1], mid = (p + q) * 0.5;
                            if (Math.Abs(mid.X - centre.X) > PatchM * 0.5 + 24 || Math.Abs(mid.Z - centre.Z) > PatchM * 0.5 + 24) continue;
                            near.Add(p); near.Add(q);
                        }
                    int segments = near.Count / 2;
                    // After the roads, the plots near this patch as centre and half size: nothing wild grows on them.
                    foreach (var steading in steadings)
                        if (Math.Abs(steading.At.X - centre.X) < PatchM * 0.5 + steading.HalfX + 16 && Math.Abs(steading.At.Z - centre.Z) < PatchM * 0.5 + steading.HalfZ + 16)
                        { near.Add(steading.At); near.Add(new P2(steading.HalfX, steading.HalfZ)); }
                    items.Add(Item(Country, centre, variant, b, near, segments));
                }
            return items;
        }

        static SiteItem Item(int kind, P2 centre, ulong variant, in LandBounds b, List<P2> extra, int segments)
        {
            var points = new P2[Head + extra.Count];
            points[0] = new P2(b.MinX, b.MinZ);
            points[1] = new P2(b.MaxX, b.MaxZ);
            points[2] = new P2(b.RailZ, b.RailTop);
            points[3] = new P2(b.RiverHalf, segments);
            for (int n = 0; n < extra.Count; n++) points[Head + n] = extra[n];
            return new SiteItem { Kind = kind, At = centre, W = PatchM, D = PatchM, H = 20, Variant = variant, Points = points };
        }

        /// <summary>The tree places a <see cref="Fringe"/> item carries.</summary>
        public static IEnumerable<P2> Places(SiteItem item)
        {
            for (int i = Head; i < item.Points.Length; i++) yield return item.Points[i];
        }

        static LandBounds Bounds(SiteItem item) =>
            new LandBounds(item.Points[0].X, item.Points[1].X, item.Points[0].Z, item.Points[1].Z, item.Points[2].X, item.Points[2].Z, item.Points[3].X);

        static bool Grows(in LandBounds b, P2 centre)
        {
            for (int i = 0; i < 8; i++)
                for (int k = 0; k < 8; k++)
                {
                    double x = centre.X + (i - 3.5) * PatchM / 8, z = centre.Z + (k - 3.5) * PatchM / 8, d = b.Outside(x, z);
                    if (d > 18 && d < 700 && Math.Abs(z - Masterplan.RiverZ(x)) > b.RiverHalf + 30) return true;
                    if (Landscape.Cover(b, x, z) > 0.02) return true;
                }
            return false;
        }

        /// <summary>
        /// Free ground inside the city's outer 70 m: clear of every building, road, zone, the river and the line. Trees
        /// there ravel the edge of the rectangle.
        /// </summary>
        static Dictionary<(int, int), List<P2>> FringePlaces(CityPlan city, in LandBounds b, int seed)
        {
            const double Step = 8.5, Band = 70, Deepest = 88, Bin = 40;
            var buildings = new Dictionary<(int, int), List<OBB>>();
            foreach (var spec in city.Buildings)
            {
                var box = spec.Footprint.Grow(5);
                double r = box.Radius;
                for (int i = (int)Math.Floor((box.Center.X - r) / Bin); i <= (int)Math.Floor((box.Center.X + r) / Bin); i++)
                    for (int k = (int)Math.Floor((box.Center.Z - r) / Bin); k <= (int)Math.Floor((box.Center.Z + r) / Bin); k++)
                    {
                        if (!buildings.TryGetValue((i, k), out var list)) buildings.Add((i, k), list = new List<OBB>());
                        list.Add(box);
                    }
            }
            var taken = new HashSet<(int, int)>();
            foreach (var prop in city.Props) taken.Add(((int)Math.Floor(prop.At.X / 4), (int)Math.Floor(prop.At.Z / 4)));
            var roads = new List<(double Half, Path2 Path)>();
            foreach (var road in city.Roads)
                if (road.Class != RoadClass.Route) roads.Add((road.Width * 0.5, new Path2(road.Points)));

            var places = new Dictionary<(int, int), List<P2>>();
            int cols = (int)((b.MaxX - b.MinX) / Step), rows = (int)((b.MaxZ - b.MinZ) / Step);
            for (int i = 0; i < cols; i++)
                for (int k = 0; k < rows; k++)
                {
                    double x = b.MinX + (i + 0.5) * Step, z = b.MinZ + (k + 0.5) * Step;
                    if (b.Inside(x, z) > Deepest) continue;
                    var random = new CityRandom(seed, CityStream.Vegetation, CityRandom.Id(new P2(x, z), 131));
                    var p = new P2(x + random.Range(-3, 3), z + random.Range(-3, 3));
                    double depth = b.Inside(p.X, p.Z);
                    // Where a tongue of woodland arrives from outside, it carries on into the free ground here.
                    bool tongue = Landscape.TongueAt(x, z) > 0.5;
                    double deep = tongue ? Deepest : Math.Min(Deepest, Band * (0.25 + 1.1 * Landscape.Noise(x / 120.0, z / 120.0, 132)));
                    if (depth < 3 || depth > deep) continue;
                    if (Landscape.Noise(p.X / 46.0, p.Z / 46.0, 133) < (tongue ? 0.25 : 0.46)) continue;
                    if (Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < b.RiverHalf + 40 || Math.Abs(p.Z - b.RailZ) < 34) continue;
                    if (city.Route.Distance(p) < 32) continue;
                    if (city.Masterplan.ZoneAt(p, 8) != null) continue;
                    bool free = true;
                    foreach (var zone in city.Zones) if (zone.Contains(p, 8)) { free = false; break; }
                    if (free && buildings.TryGetValue(((int)Math.Floor(p.X / Bin), (int)Math.Floor(p.Z / Bin)), out var near))
                        foreach (var box in near)
                        {
                            var d = p - box.Center;
                            if (Math.Abs(P2.Dot(d, box.AxisX)) <= box.Width * 0.5 && Math.Abs(P2.Dot(d, box.AxisZ)) <= box.Depth * 0.5) { free = false; break; }
                        }
                    if (!free) continue;
                    foreach (var road in roads)
                        if (road.Path.Distance(p) < road.Half + 4.5) { free = false; break; }
                    int px = (int)Math.Floor(p.X / 4), pz = (int)Math.Floor(p.Z / 4);
                    for (int u = -1; u <= 1 && free; u++)
                        for (int v = -1; v <= 1; v++)
                            if (taken.Contains((px + u, pz + v))) { free = false; break; }
                    if (!free) continue;
                    var key = ((int)Math.Floor(p.X / PatchM), (int)Math.Floor(p.Z / PatchM));
                    if (!places.TryGetValue(key, out var list)) places.Add(key, list = new List<P2>());
                    list.Add(p);
                }
            return places;
        }

        // ------------------------------------------------------------ forest roads and footpaths

        // Footpaths in two families, north-south and east-west, as functions so they join up across patches. Roads are
        // only the ones that lead somewhere: the country roads and the lanes to the farms, drawn with the ground.
        static double PathSpacing(bool northSouth) => northSouth ? 288 : 352;

        static double PathAt(bool northSouth, int n, double t)
        {
            double spacing = PathSpacing(northSouth);
            return northSouth ? n * spacing + 40 + 30 * Math.Sin(t / 97 + n * 3.0) + 7 * Math.Sin(t / 31 + n)
                              : n * spacing + 200 + 35 * Math.Sin(t / 120 + n * 5.0) + 8 * Math.Sin(t / 37 + n);
        }

        static double PathDistance(double x, double z)
        {
            double best = double.MaxValue;
            for (int way = 0; way < 2; way++)
            {
                bool ns = way == 0;
                double across = ns ? x : z, along = ns ? z : x;
                int n = (int)Math.Floor(across / PathSpacing(ns));
                for (int i = n - 1; i <= n + 1; i++) best = Math.Min(best, Math.Abs(across - PathAt(ns, i, along)));
            }
            return best;
        }

        static List<(P2 A, P2 B)> Footpaths(in LandBounds b, P2 centre)
        {
            const double Step = 8;
            var result = new List<(P2, P2)>();
            for (int way = 0; way < 2; way++)
            {
                bool ns = way == 0;
                double across = ns ? centre.X : centre.Z, along = ns ? centre.Z : centre.X, spacing = PathSpacing(ns);
                int n = (int)Math.Floor(across / spacing);
                for (int i = n - 1; i <= n + 1; i++)
                    for (double t = along - PatchM * 0.5; t < along + PatchM * 0.5 - 0.1; t += Step)
                    {
                        double s0 = PathAt(ns, i, t), s1 = PathAt(ns, i, t + Step), mid = (s0 + s1) * 0.5;
                        if (mid < across - PatchM * 0.5 || mid >= across + PatchM * 0.5) continue;
                        P2 p = ns ? new P2(s0, t) : new P2(t, s0), q = ns ? new P2(s1, t + Step) : new P2(t + Step, s1);
                        // Only deep in the woods, where the trees hide where they go.
                        var m = (p + q) * 0.5;
                        if (b.Outside(m.X, m.Z) > 24 && Landscape.Cover(b, m.X, m.Z) > 0.6) result.Add((p, q));
                    }
            }
            return result;
        }

        // ------------------------------------------------------------ what grows in a patch

        struct Plant { public P2 At; public TreeSpecies Species; public float Height; public int Tone; public float Phase; }
        struct Rock { public P2 At; public float R, H; public ulong Shape; public int Color; }
        struct Thing { public int What; public P2 At; public double Yaw; }
        const int Stand = 0, Pile = 1, Bale = 2, Shrine = 3, Fallen = 4;

        sealed class Patch
        {
            public readonly List<Plant> Trees = new List<Plant>(), Under = new List<Plant>();
            public readonly List<Rock> Rocks = new List<Rock>();
            public readonly List<Thing> Things = new List<Thing>();
            public List<(P2 A, P2 B)> Roads = new List<(P2, P2)>(), Paths = new List<(P2, P2)>();
        }

        // Which species make up the woods on each side of the city: spruce, pine, oak, birch, poplar.
        static readonly double[] West = { 0.38, 0.12, 0.40, 0.10, 0.00 };
        static readonly double[] North = { 0.56, 0.16, 0.18, 0.10, 0.00 };
        static readonly double[] East = { 0.05, 0.08, 0.55, 0.24, 0.08 };
        static readonly double[] South = { 0.10, 0.44, 0.18, 0.24, 0.04 };

        static TreeSpecies SpeciesFor(in LandBounds b, P2 p, double pick)
        {
            Landscape.Sides(b, p.X, p.Z, out double w, out double n, out double e, out double s);
            double sum = 0;
            for (int i = 0; i < 5; i++)
            {
                sum += w * West[i] + n * North[i] + e * East[i] + s * South[i];
                if (pick < sum) return (TreeSpecies)i;
            }
            return TreeSpecies.Oak;
        }

        static float TreeHeight(TreeSpecies species, double r)
        {
            switch (species)
            {
                case TreeSpecies.Spruce: return (float)(10 + 7 * r);
                case TreeSpecies.Pine: return (float)(12 + 6 * r);
                case TreeSpecies.Oak: return (float)(8.5 + 5 * r);
                case TreeSpecies.Birch: return (float)(9 + 4.5 * r);
                case TreeSpecies.Poplar: return (float)(13 + 6 * r);
                case TreeSpecies.Sapling: return (float)(3 + 3 * r);
                default: return (float)(1.2 + 1.6 * r);
            }
        }

        /// <summary>Ground no tree may take: a road, a track, the line, the river bank or the tunnel mouth.</summary>
        static bool Clear(in LandBounds b, SiteItem item, P2 p, double canopy)
        {
            double river = Math.Abs(p.Z - Masterplan.RiverZ(p.X));
            if (river < b.RiverHalf + 12 + canopy) return false;
            if (p.X > b.PortalWest - 8 && p.X < b.PortalEast + 40 && Math.Abs(p.Z - b.RailZ) < Viaduct.EmbankmentFoot + 1 + canopy) return false;
            int segments = (int)item.Points[3].Z;
            for (int i = 0; i < segments; i++)
            {
                P2 a = item.Points[Head + i * 2], ab = item.Points[Head + i * 2 + 1] - a;
                double len = P2.Dot(ab, ab), t = len < 1e-9 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
                if (P2.Distance(p, a + ab * t) < RoadM * 0.5 + 1.5 + canopy) return false;
            }
            for (int i = Head + segments * 2; i + 1 < item.Points.Length; i += 2)
                if (Math.Abs(p.X - item.Points[i].X) < item.Points[i + 1].X + 1.5 + canopy
                    && Math.Abs(p.Z - item.Points[i].Z) < item.Points[i + 1].Z + 1.5 + canopy) return false;
            return true;
        }

        // What a level does not draw is not worked out; each kind has its own random stream, so the trees never move.
        static Patch Gather(SiteItem item, in LandBounds b, int lod)
        {
            var patch = new Patch();
            int seed = (int)(item.Variant & 0x7FFFFFFF);
            P2 c = item.At;
            double x0 = c.X - PatchM * 0.5, z0 = c.Z - PatchM * 0.5;

            if (item.Kind == Fringe)
            {
                for (int i = Head; i < item.Points.Length; i++)
                {
                    var p = item.Points[i];
                    var random = new CityRandom(seed, CityStream.Vegetation, CityRandom.Id(p, 140));
                    double pick = random.Value();
                    var species = pick < 0.34 ? TreeSpecies.Oak : pick < 0.54 ? TreeSpecies.Birch : pick < 0.66 ? TreeSpecies.Spruce : pick < 0.74 ? TreeSpecies.Poplar : TreeSpecies.Bush;
                    float h = species == TreeSpecies.Bush ? TreeHeight(species, random.Value()) : (float)random.Range(5.5, 9.5);
                    patch.Trees.Add(new Plant { At = p, Species = species, Height = h, Tone = random.Int(0, 29), Phase = (float)random.Value() });
                }
                return patch;
            }

            for (int i = 0; i < (int)item.Points[3].Z; i++) patch.Roads.Add((item.Points[Head + i * 2], item.Points[Head + i * 2 + 1]));
            if (lod == 0) patch.Paths = Footpaths(b, c);

            // Rock outcrops first: the trees keep off them.
            {
                var random = new CityRandom(seed, CityStream.Vegetation, 2);
                double px = c.X + random.Range(-44, 44), pz = c.Z + random.Range(-44, 44);
                bool here = random.Chance(0.24) && b.Outside(px, pz) > 130 && Clear(b, item, new P2(px, pz), 12);
                int count = random.Int(3, 7);
                for (int i = 0; i < count; i++)
                {
                    var at = new P2(px + random.Range(-9, 9), pz + random.Range(-6, 6));
                    float r = (float)(i == 0 ? random.Range(3.2, 5.5) : random.Range(0.9, 2.8));
                    float h = (float)(r * random.Range(0.7, 1.5));
                    var shape = random.Next();
                    int color = random.Chance(0.55) ? Palette.Ashlar : Palette.DarkStone;
                    if (here && Clear(b, item, at, r)) patch.Rocks.Add(new Rock { At = at, R = r, H = h, Shape = shape, Color = color });
                }
            }

            bool OnRock(P2 p)
            {
                foreach (var rock in patch.Rocks) if (P2.Distance(p, rock.At) < rock.R + 1.5) return true;
                return false;
            }

            // The woods: a jittered grid, thinned by the cover.
            {
                const int N = 17;
                var random = new CityRandom(seed, CityStream.Vegetation, 1);
                double cell = PatchM / N;
                for (int i = 0; i < N; i++)
                    for (int k = 0; k < N; k++)
                    {
                        double x = x0 + (i + 0.5 + random.Range(-0.42, 0.42)) * cell, z = z0 + (k + 0.5 + random.Range(-0.42, 0.42)) * cell;
                        double accept = random.Value(), pick = random.Value(), mix = random.Value(), size = random.Value();
                        int tone = random.Int(0, 29);
                        float phase = (float)random.Value();
                        double cover = Landscape.Cover(b, x, z);
                        if (cover <= 0.02) continue;
                        double thick = 0.45 + 1.0 * Landscape.Noise(x / 95.0, z / 95.0, 121);     // open and close stands
                        // The wood thins toward the last patches, where the far clumps of the ground mesh take over.
                        if (accept > cover * thick * (1 - 0.65 * Landscape.Smooth((200 - Countryside.PatchInset(b, x, z)) / 200.0))) continue;
                        var p = new P2(x, z);
                        // A stand of one species, as planted forests are, with strangers mixed in.
                        double wx = x + 50 * (Landscape.Noise(x / 60.0, z / 60.0, 122) - 0.5), wz = z + 50 * (Landscape.Noise(x / 60.0, z / 60.0, 123) - 0.5);
                        var stand = new P2(Math.Floor(wx / 92), Math.Floor(wz / 92));
                        ulong standId = CityRandom.Id(stand, 124);
                        var species = SpeciesFor(b, p, mix < 0.2 ? pick : (standId % 1000) / 1000.0);
                        double age = 0.66 + 0.5 * ((standId >> 20) % 100) / 100.0;
                        float h = TreeHeight(species, size) * (float)age;
                        if (cover < 0.55 && mix > 0.72) { species = mix > 0.87 ? TreeSpecies.Bush : TreeSpecies.Sapling; h = TreeHeight(species, size); }
                        if (PathDistance(x, z) < 2.4 || OnRock(p) || !Clear(b, item, p, h * 0.2)) continue;
                        patch.Trees.Add(new Plant { At = p, Species = species, Height = h, Tone = (int)(standId % 3) + 3 * (tone % 10), Phase = phase });
                    }
            }

            // Hedgerows along field boundaries in the open country.
            {
                const int N = 30;
                var random = new CityRandom(seed, CityStream.Vegetation, 3);
                double cell = PatchM / N;
                for (int i = 0; i < N; i++)
                    for (int k = 0; k < N; k++)
                    {
                        double x = x0 + (i + 0.5 + random.Range(-0.25, 0.25)) * cell, z = z0 + (k + 0.5 + random.Range(-0.25, 0.25)) * cell;
                        double pick = random.Value(), size = random.Value();
                        int tone = random.Int(0, 29);
                        double d = b.Outside(x, z);
                        if (d < 16 || d > 640) continue;
                        Landscape.Field(x, z, out ulong field, out ulong other, out double edge);
                        if (edge > 1.9) continue;
                        Landscape.Sides(b, x, z, out _, out _, out double east, out _);
                        ulong pair = CityRandom.Id(new P2(Math.Min(field % 100003, other % 100003), Math.Max(field % 100003, other % 100003)), 125);
                        if (pair % 100 >= 24 + 34 * east) continue;
                        if (Landscape.Noise(x / 34.0, z / 34.0, 126) < 0.3 || Landscape.Cover(b, x, z) > 0.2) continue;
                        var species = pick < 0.56 ? TreeSpecies.Bush : pick < 0.74 ? TreeSpecies.Oak : pick < 0.86 ? TreeSpecies.Birch : pick < 0.93 ? TreeSpecies.Poplar : TreeSpecies.Sapling;
                        float h = species == TreeSpecies.Bush ? TreeHeight(species, size) * 1.3f : TreeHeight(species, size) * 0.82f;
                        var p = new P2(x, z);
                        if (!Clear(b, item, p, h * 0.2)) continue;
                        patch.Trees.Add(new Plant { At = p, Species = species, Height = h, Tone = tone, Phase = (float)size });
                    }
            }

            // Groves standing alone in the fields.
            {
                var random = new CityRandom(seed, CityStream.Vegetation, 4);
                Landscape.Sides(b, c.X, c.Z, out _, out _, out double east, out _);
                // More of them close to the city, to break its outline, and to the bare east.
                double off = b.Outside(c.X, c.Z);
                int groves = random.Int(0, 1) + (random.Chance(0.35 + 0.55 * east) ? 1 : 0) + (off > 0 && off < 260 ? 1 : 0) + (random.Chance(0.7 * east) ? 1 : 0);
                for (int g = 0; g < groves; g++)
                {
                    double px = c.X + random.Range(-42, 42), pz = c.Z + random.Range(-42, 42), radius = random.Range(8, 21);
                    double kind = random.Value();
                    int count = (int)Math.Max(4, Math.Min(18, radius * radius / 24));
                    var main = SpeciesFor(b, new P2(px, pz), kind);
                    for (int i = 0; i < count; i++)
                    {
                        double a = random.Range(0, Math.PI * 2), r = radius * Math.Sqrt(random.Value());
                        double size = random.Value(), mix = random.Value();
                        int tone = random.Int(0, 29);
                        var p = new P2(px + Math.Sin(a) * r, pz + Math.Cos(a) * r);
                        var species = mix > 0.85 ? TreeSpecies.Bush : mix > 0.7 ? TreeSpecies.Birch : main;
                        float h = TreeHeight(species, size);
                        if (p.X < x0 || p.X >= x0 + PatchM || p.Z < z0 || p.Z >= z0 + PatchM) continue;
                        if (b.Outside(p.X, p.Z) < 16 || Landscape.Cover(b, p.X, p.Z) > 0.2 || !Clear(b, item, p, h * 0.3)) continue;
                        patch.Trees.Add(new Plant { At = p, Species = species, Height = h, Tone = tone, Phase = (float)size });
                    }
                }
            }

            // Undergrowth and fallen wood, seen only close by.
            if (lod == 0)
            {
                var random = new CityRandom(seed, CityStream.Vegetation, 5);
                for (int i = 0; i < 170; i++)
                {
                    var p = new P2(x0 + random.Value() * PatchM, z0 + random.Value() * PatchM);
                    double size = random.Value(), pick = random.Value(), yaw = random.Range(0, 360);
                    int tone = random.Int(0, 29);
                    double cover = Landscape.Cover(b, p.X, p.Z);
                    if (cover <= 0.02 || !Clear(b, item, p, 1) || PathDistance(p.X, p.Z) < 1.6) continue;
                    if (pick < 0.035) patch.Things.Add(new Thing { What = Fallen, At = p, Yaw = yaw });
                    else patch.Under.Add(new Plant { At = p, Species = TreeSpecies.Bush, Height = (float)(0.7 + 1.1 * size), Tone = tone, Phase = (float)size });
                }
            }

            if (lod < 2) Furnish(patch, item, b, seed);
            return patch;
        }

        static void Furnish(Patch patch, SiteItem item, in LandBounds b, int seed)
        {
            var random = new CityRandom(seed, CityStream.Vegetation, 6);
            P2 c = item.At;

            // A hunting stand at the edge of a clearing, looking into it.
            if (random.Chance(0.45))
                for (int i = 0; i < 30; i++)
                {
                    var p = new P2(c.X + random.Range(-56, 56), c.Z + random.Range(-56, 56));
                    double turn = random.Range(0, Math.PI * 2);
                    var away = p + new P2(Math.Sin(turn), Math.Cos(turn)) * 20;
                    if (b.Outside(p.X, p.Z) < 90 || Landscape.Cover(b, p.X, p.Z) > 0.1 || Landscape.Cover(b, away.X, away.Z) < 0.6 || !Clear(b, item, p, 4)) continue;
                    var open = p * 2 - away;
                    if (Landscape.Cover(b, open.X, open.Z) > 0.3) continue;
                    var look = open - p;
                    patch.Things.Add(new Thing { What = Stand, At = p, Yaw = Math.Atan2(-look.X, -look.Z) * 180 / Math.PI });
                    break;
                }

            // Stacked timber beside a forest road.
            if (patch.Roads.Count > 0 && random.Chance(0.4))
            {
                var (a, z) = patch.Roads[random.Int(0, patch.Roads.Count - 1)];
                var dir = (z - a).Normalized;
                var p = a + dir.Right * (RoadM * 0.5 + 4.0);
                if (Math.Abs(p.X - c.X) < 64 && Math.Abs(p.Z - c.Z) < 64 && b.Outside(p.X, p.Z) > 25 && Clear(b, item, p, 4)) patch.Things.Add(new Thing { What = Pile, At = p, Yaw = Math.Atan2(dir.X, dir.Z) * 180 / Math.PI + 90 });
            }

            // Bales left in the stubble.
            int bales = 0;
            for (int i = 0; i < 60 && bales < 9; i++)
            {
                var p = new P2(c.X + random.Range(-62, 62), c.Z + random.Range(-62, 62));
                double d = b.Outside(p.X, p.Z), yaw = random.Range(-12, 12);
                if (d < 30 || d > 600) continue;
                Landscape.Field(p.X, p.Z, out ulong field, out _, out double edge);
                if (Landscape.FieldColor(field) != Palette.Butter || edge < 7 || Landscape.Cover(b, p.X, p.Z) > 0.02 || !Clear(b, item, p, 3)) continue;
                patch.Things.Add(new Thing { What = Bale, At = p, Yaw = (field % 180) + yaw });
                bales++;
            }

            // A shrine by a country road, as at every other Czech crossroads.
            int segments = (int)item.Points[3].Z;
            if (segments > 0 && random.Chance(0.14))
            {
                int i = random.Int(0, segments - 1);
                P2 a = item.Points[Head + i * 2], dir = (item.Points[Head + i * 2 + 1] - a).Normalized;
                var p = a + dir.Right * (RoadM * 0.5 + 3.2);
                if (Math.Abs(p.X - c.X) < 64 && Math.Abs(p.Z - c.Z) < 64 && b.Outside(p.X, p.Z) > 25 && Clear(b, item, p, 0.5))
                    patch.Things.Add(new Thing { What = Shrine, At = p, Yaw = Math.Atan2(dir.X, dir.Z) * 180 / Math.PI + 90 });
            }
        }

        // ------------------------------------------------------------ meshes

        const int Lod0Budget = 14000, Lod1Budget = 1800;

        static int FullCost(TreeSpecies s) =>
            s == TreeSpecies.Birch ? 22 : s == TreeSpecies.Poplar ? 26 : s == TreeSpecies.Sapling ? 6 : s == TreeSpecies.Bush ? 10 : 36;

        /// <param name="height">Terrain height at a place.</param>
        public static void Build(MeshData mesh, SiteItem item, int lod, Func<double, double, float> height)
        {
            var b = Bounds(item);
            var patch = Gather(item, b, lod);

            // The lattice corners repeat from tree to tree; keep them. Local, so patches may be built on any thread.
            var corners = new Dictionary<(double, double), float>();
            Func<double, double, float> at = (x, z) =>
            {
                if (!corners.TryGetValue((x, z), out var h)) corners.Add((x, z), h = height(x, z));
                return h;
            };
            var bounds = b;
            float Ground(P2 p) => Landscape.Surface(bounds, p.X, p.Z, at);

            if (lod >= 2) Canopy(mesh, item, patch, Ground);
            else if (lod == 1) Middle(mesh, patch, b, at, Ground);
            else Close(mesh, patch, b, at, Ground);
            mesh.ResetFrame();
        }

        static void Close(MeshData mesh, Patch patch, in LandBounds b, Func<double, double, float> height, Func<P2, float> ground)
        {
            int start = mesh.TriangleCount;
            foreach (var (p, q) in patch.Paths) Landscape.Drape(mesh, b, Landscape.Ribbon(p, q, 1.3), height, 0.12f, Palette.Bark, Surface.Matte);

            foreach (var rock in patch.Rocks)
            {
                mesh.SetFrame(rock.At, rock.Shape % 360, ground(rock.At));
                ForestMesh.Boulder(mesh, rock.R, rock.H, rock.Shape, rock.Color, 7);
            }
            foreach (var thing in patch.Things)
            {
                mesh.SetFrame(thing.At, thing.Yaw, ground(thing.At));
                switch (thing.What)
                {
                    case Stand: ForestMesh.HuntingStand(mesh); break;
                    case Pile: ForestMesh.LogPile(mesh, 4.5f); break;
                    case Bale: ForestMesh.Bale(mesh); break;
                    case Shrine: ForestMesh.Shrine(mesh); break;
                    default: ForestMesh.Log(mesh, 0.22f, 0f, 0.3f, 5f, Palette.Bark, Palette.Ochre); break;
                }
            }

            // Every tree stands; should a patch ever be too full, every few get the plain form instead.
            int full = 0, plain = 0;
            foreach (var tree in patch.Trees) { full += FullCost(tree.Species); plain += ForestMesh.FarCost(tree.Species); }
            int room = Lod0Budget - 100 - (mesh.TriangleCount - start);
            double share = full <= room ? 1 : Math.Max(0, (room - plain) / (double)(full - plain));
            double due = 0;
            foreach (var tree in patch.Trees)
            {
                if (mesh.TriangleCount - start > Lod0Budget - 40) break;
                mesh.SetFrame(tree.At, tree.Phase * 360, ground(tree.At));
                due += share;
                if (due >= 0.999) { due -= 1; ForestMesh.Tree(mesh, tree.Species, tree.Height, tree.Tone, tree.Phase); }
                else ForestMesh.Far(mesh, tree.Species, tree.Height, tree.Tone, tree.Phase);
            }
            foreach (var bush in patch.Under)
            {
                if (mesh.TriangleCount - start > Lod0Budget - 40) break;
                mesh.SetFrame(bush.At, bush.Phase * 360, ground(bush.At));
                ForestMesh.Tree(mesh, TreeSpecies.Bush, bush.Height, bush.Tone, bush.Phase);
            }
        }

        static void Middle(MeshData mesh, Patch patch, in LandBounds b, Func<double, double, float> height, Func<P2, float> ground)
        {
            int start = mesh.TriangleCount;
            foreach (var rock in patch.Rocks)
            {
                if (rock.R < 2.4f) continue;
                mesh.SetFrame(rock.At, rock.Shape % 360, ground(rock.At));
                ForestMesh.Boulder(mesh, rock.R, rock.H, rock.Shape, rock.Color, 5);
            }
            foreach (var thing in patch.Things)
                if (thing.What == Shrine) { mesh.SetFrame(thing.At, thing.Yaw, ground(thing.At)); mesh.Box(0f, -0.3f, 0f, 0.9f, 3.4f, 0.9f, Palette.Cream, Surface.PaintArch); }

            int want = 0;
            foreach (var tree in patch.Trees) want += ForestMesh.FarCost(tree.Species);
            int room = Lod1Budget - 16 - (mesh.TriangleCount - start);
            double share = want <= room ? 1 : Math.Max(0, room / (double)want);
            float swell = share >= 0.8 ? 1f : 1.12f;
            double due = 0;
            foreach (var tree in patch.Trees)
            {
                due += share;
                if (due < 0.999) continue;
                due -= 1;
                if (mesh.TriangleCount - start > Lod1Budget - 8) break;
                mesh.SetFrame(tree.At, tree.Phase * 360, ground(tree.At));
                ForestMesh.Far(mesh, tree.Species, tree.Height * swell, tree.Tone, tree.Phase);
            }
        }

        /// <summary>The far silhouette: one four-sided crown for each clump of trees in a 7 x 7 division of the patch.</summary>
        static void Canopy(MeshData mesh, SiteItem item, Patch patch, Func<P2, float> ground)
        {
            const int N = 7;
            var count = new int[N * N]; var conifers = new int[N * N]; var tone = new int[N * N];
            var x = new double[N * N]; var z = new double[N * N]; var h = new double[N * N];
            double x0 = item.At.X - PatchM * 0.5, z0 = item.At.Z - PatchM * 0.5;
            foreach (var tree in patch.Trees)
            {
                if (tree.Species == TreeSpecies.Bush) continue;
                int i = Math.Max(0, Math.Min(N - 1, (int)((tree.At.X - x0) / PatchM * N))), k = Math.Max(0, Math.Min(N - 1, (int)((tree.At.Z - z0) / PatchM * N)));
                int c = i * N + k;
                if (count[c] == 0) tone[c] = tree.Tone;
                count[c]++;
                if (ForestMesh.Conifer(tree.Species) || tree.Species == TreeSpecies.Pine) conifers[c]++;
                x[c] += tree.At.X; z[c] += tree.At.Z; h[c] += tree.Height;
            }
            for (int c = 0; c < N * N; c++)
            {
                if (count[c] == 0) continue;
                var at = new P2(x[c] / count[c], z[c] / count[c]);
                bool pointed = conifers[c] * 2 >= count[c];
                float radius = (float)Math.Min(13, 2.5 + 3.4 * Math.Sqrt(count[c]));
                float height = (float)(h[c] / count[c]) * (pointed ? 1.05f : 0.92f);
                int color = pointed ? Palette.ForestDark : tone[c] % 3 == 0 ? Palette.HedgeGreen : Palette.HillGrass;
                mesh.SetFrame(at, (tone[c] * 37 + c * 13) % 90, ground(at));
                ForestMesh.Cone(mesh, 0f, -1.2f, height, 0f, radius, 4, 0f, color, Surface.Vegetation, false);
            }
        }
    }
}
