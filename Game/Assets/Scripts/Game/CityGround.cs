using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;

namespace TerribleTransit.Game
{
    /// <summary>Terrain, river, roads, bridges and the railway for a <see cref="CityPlan"/>, as mesh data.</summary>
    public static class CityGround
    {
        const float WaterY = -1.65f, BedY = -4.4f, CopingY = -0.02f;
        public const float RoadHalfM = 3.8f, WalkWidthM = 4.5f;
        /// <summary>The cobbled gutter at the carriageway's edge and the kerbstone on the pavement's, metres.</summary>
        public const float GutterM = 0.3f, KerbStoneM = 0.2f;
        public const float KerbTopY = 0.158f, KerbChamferM = 0.025f;
        /// <summary>Heights of what lies on the ground, metres: the route's road and gutter, its pavement, the road that replaces
        /// the pavement at a junction, the ground of the blocks and the strip between the pavement and them. <see cref="StreetGround"/>
        /// answers from these.</summary>
        public const float RoadTopY = 0.03f, PavementY = 0.15f, JunctionY = 0.02f, BlockY = -0.01f, VergeY = -0.015f;
        public static float SideRoadY(RoadClass c) => c == RoadClass.Arterial ? 0.012f : c == RoadClass.Secondary ? 0.008f : 0.004f;
        const double CourtInsetM = 16;

        static int GroundColor(DistrictType type, out int surface)
        {
            switch (type)
            {
                case DistrictType.Suburban:
                case DistrictType.Outskirts: surface = Surface.Vegetation; return Palette.Meadow;
                case DistrictType.Industrial: surface = Surface.Concrete; return Palette.DarkStone;
                case DistrictType.Historic: surface = Surface.Stone; return Palette.Paving;
                default: surface = Surface.Concrete; return Palette.Paving;
            }
        }

        static float Smooth(float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return t * t * (3f - 2f * t); }

        // ---- the landscape around the city. Its shape lives in CityGen.Landscape, which the forest shares.

        const double HorizonReach = 2100, HorizonStep = 45, HorizonOverlap = 90;
        const int HorizonRows = 88;

        /// <summary>Flat inside the city; wooded hills rise beyond its edges, then two rings of mountains.</summary>
        public static float Height(Masterplan plan, double x, double z) => Landscape.Height(LandBounds.Of(plan), x, z);

        // One triangle of open country, seen from above, coloured by its own place, height and slope.
        static void Land(MeshData m, in LandBounds bounds, P3 a, P3 b, P3 c)
        {
            var n = P3.Cross(b - a, c - a);
            if (n.Y < 0) { var t = b; b = c; c = t; n = n * -1f; }
            float y = (a.Y + b.Y + c.Y) / 3f;
            int color = Countryside.GroundColor(bounds, (a.X + b.X + c.X) / 3.0, (a.Z + b.Z + c.Z) / 3.0, y, n.Normalized.Y, out int surface);
            m.Tri(a, b, c, color, surface);
        }

        /// <summary>
        /// The horizon beyond <see cref="Terrain"/>: hills and two mountain rings out to about 4 km from the city's middle,
        /// the river running on between them. Adds to the given meshes (the terrain's own will do). The camera's far plane
        /// has to reach about 6 km to show it from either end of the city. The land is meant to be drawn smooth
        /// (<see cref="LandSmoothing"/>); the clumps of wood on it go to <paramref name="woods"/>, which keeps their facets
        /// (the land's own mesh when null).
        /// </summary>
        public static void Mountains(MeshData land, MeshData water, Masterplan plan, MeshData woods = null)
        {
            woods = woods ?? land;
            var bounds = LandBounds.Of(plan);
            double half = plan.RiverHalfWidth + 2;
            // The rectangle Terrain() covers; this mesh reaches a cell under it, a little lower, so no gap can open.
            double inX0 = bounds.X0, inX1 = bounds.X1, inZ0 = bounds.Z0, inZ1 = bounds.Z1;

            var xs = new List<double>();
            int side0 = (int)(HorizonReach / HorizonStep), middle = (int)Math.Ceiling((inX1 - inX0) / HorizonStep);
            for (int i = side0; i > 0; i--) xs.Add(inX0 - i * HorizonStep);
            for (int i = 0; i < middle; i++) xs.Add(inX0 + (inX1 - inX0) * i / middle);
            for (int i = 0; i <= side0; i++) xs.Add(inX1 + i * HorizonStep);

            bool Under(double x, double z) => x > inX0 + 1 && x < inX1 - 1 && z > inZ0 + 1 && z < inZ1 - 1;
            bool Deep(P3 p) => p.X > inX0 + HorizonOverlap && p.X < inX1 - HorizonOverlap && p.Z > inZ0 + HorizonOverlap && p.Z < inZ1 - HorizonOverlap;
            P3 V(double x, double z) => new P3((float)x, Height(plan, x, z) - (Under(x, z) ? 3f : 0.04f), (float)z);
            var around = bounds;
            bool Beyond(P3 p) => Landscape.RingDistance(around, p.X, p.Z, out _, out _) > 4100;

            for (int c = 0; c + 1 < xs.Count; c++)
            {
                double x = xs[c], x1 = xs[c + 1], r0 = Masterplan.RiverZ(x), r1 = Masterplan.RiverZ(x1);
                bool outsideX = x1 <= inX0 + 1 || x >= inX1 - 1;
                foreach (int side in new[] { -1, 1 })
                {
                    double end = side < 0 ? inZ0 - HorizonReach : inZ1 + HorizonReach;
                    double a0 = r0 + side * half, a1 = r1 + side * half;
                    for (int i = 0; i < HorizonRows; i++)
                    {
                        P3 p00 = V(x, a0 + (end - a0) * i / HorizonRows), p01 = V(x, a0 + (end - a0) * (i + 1) / HorizonRows);
                        P3 p10 = V(x1, a1 + (end - a1) * i / HorizonRows), p11 = V(x1, a1 + (end - a1) * (i + 1) / HorizonRows);
                        if (Deep(p00) && Deep(p01) && Deep(p10) && Deep(p11)) continue;
                        if (Beyond(p00) && Beyond(p01) && Beyond(p10) && Beyond(p11)) continue;
                        Land(land, bounds, p00, p01, p11);
                        Land(land, bounds, p00, p11, p10);
                        Countryside.FarWoods(woods, bounds, p00, p01, p11, true);
                        Countryside.FarWoods(woods, bounds, p00, p11, p10, true);
                    }
                }
                if (!outsideX) continue;
                // The river goes on: water and a plain bank either side.
                Flat(water, new P2(x, r0 - half), new P2(x1, r1 - half), new P2(x1, r1 + half), new P2(x, r0 + half), WaterY, Palette.GlassDeep, Surface.Matte);
                foreach (int side in new[] { -1, 1 })
                {
                    double a0 = r0 + side * half, a1 = r1 + side * half;
                    P3 bed0 = new P3((float)x, BedY, (float)a0), bed1 = new P3((float)x1, BedY, (float)a1);
                    P3 top0 = new P3((float)x, -0.04f, (float)a0), top1 = new P3((float)x1, -0.04f, (float)a1);
                    if (side < 0) land.Quad(bed1, top1, top0, bed0, Palette.DarkStone, Surface.Matte);
                    else land.Quad(bed0, top0, top1, bed1, Palette.DarkStone, Surface.Matte);
                }
            }
        }

        // A flat quad seen from above; corners in any order around the shape.
        static void Flat(MeshData m, P2 a, P2 b, P2 c, P2 d, float y, int color, int surface)
        {
            P3 V(P2 p) => new P3((float)p.X, y, (float)p.Z);
            if (P3.Cross(V(b) - V(a), V(c) - V(a)).Y >= 0) m.Quad(V(a), V(b), V(c), V(d), color, surface);
            else m.Quad(V(d), V(c), V(b), V(a), color, surface);
        }

        static void Polygon(MeshData m, List<P2> poly, float y, int color, int surface)
        {
            P3 V(P2 p) => new P3((float)p.X, y, (float)p.Z);
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                P3 a = V(poly[0]), b = V(poly[i]), c = V(poly[i + 1]);
                if (P3.Cross(b - a, c - a).Y >= 0) m.Tri(a, b, c, color, surface);
                else m.Tri(a, c, b, color, surface);
            }
        }

        public static void Terrain(MeshData ground, MeshData water, Masterplan plan)
        {
            var bounds = LandBounds.Of(plan);
            const double step = Landscape.Cell;
            double half = plan.RiverHalfWidth + 2;

            // One triangle: countryside outside the city and raggedly just inside its edge, district ground within.
            void Patch(P3 a, P3 b, P3 c)
            {
                double cx = (a.X + b.X + c.X) / 3.0, cz = (a.Z + b.Z + c.Z) / 3.0;
                if (bounds.Outside(cx, cz) > 0) { Land(ground, bounds, a, b, c); Countryside.FarWoods(ground, bounds, a, b, c, false); return; }
                if (P3.Cross(b - a, c - a).Y < 0) { var t = b; b = c; c = t; }
                int color = GroundColor(plan.DistrictAt(new P2(cx, cz)).Type, out _);
                if (bounds.Inside(cx, cz) < 130 * Landscape.Noise(cx / 85.0, cz / 85.0, 141) - 20)
                    color = Landscape.Noise(cx / 60.0, cz / 60.0, 142) > 0.5 ? Palette.HillGrass : Palette.Meadow;
                int surface = color == Palette.Meadow || color == Palette.HillGrass ? Surface.Vegetation : Surface.Concrete;
                ground.Tri(a, b, c, color, surface);
            }

            for (double x = bounds.X0; x < bounds.X1 - 1; x += step)
            {
                double x1 = x + step, r0 = Masterplan.RiverZ(x), r1 = Masterplan.RiverZ(x1);
                // South bank, then north bank, each from the river outwards, on the lattice Landscape.Surface reads.
                foreach (int side in new[] { -1, 1 })
                {
                    double a0 = r0 + side * half, a1 = r1 + side * half;
                    int rows = Landscape.RowCount(bounds, side);
                    for (int i = 0; i < rows; i++)
                    {
                        double z00 = Landscape.RowZ(bounds, x, side, i), z01 = Landscape.RowZ(bounds, x, side, i + 1);
                        double z10 = Landscape.RowZ(bounds, x1, side, i), z11 = Landscape.RowZ(bounds, x1, side, i + 1);
                        P3 p00 = new P3((float)x, Height(plan, x, z00) - 0.04f, (float)z00), p01 = new P3((float)x, Height(plan, x, z01) - 0.04f, (float)z01);
                        P3 p10 = new P3((float)x1, Height(plan, x1, z10) - 0.04f, (float)z10), p11 = new P3((float)x1, Height(plan, x1, z11) - 0.04f, (float)z11);
                        Patch(p00, p01, p11);
                        Patch(p00, p11, p10);
                    }

                    // Quay wall from the bed to the walk, and its coping.
                    P3 bed0 = new P3((float)x, BedY, (float)a0), bed1 = new P3((float)x1, BedY, (float)a1);
                    P3 top0 = new P3((float)x, CopingY, (float)a0), top1 = new P3((float)x1, CopingY, (float)a1);
                    if (side < 0) ground.Quad(bed1, top1, top0, bed0, Palette.Ashlar, Surface.Stone);
                    else ground.Quad(bed0, top0, top1, bed1, Palette.Ashlar, Surface.Stone);
                    Flat(ground, new P2(x, a0), new P2(x1, a1), new P2(x1, a1 + side * 1.4), new P2(x, a0 + side * 1.4), CopingY, Palette.DarkStone, Surface.Stone);
                }
                Flat(water, new P2(x, r0 - half), new P2(x1, r1 - half), new P2(x1, r1 + half), new P2(x, r0 + half), WaterY, Palette.GlassDeep, Surface.Matte);
            }
            // Field rows and margins, farm yards, garden plots, orchard floors and the lanes to them.
            Countryside.Ground(ground, plan);
        }

        public static void Blocks(MeshData m, CityPlan city)
        {
            foreach (var block in city.Blocks)
            {
                int color = GroundColor(block.District, out int surface);
                if (block.Use == BlockUse.Park) { color = Palette.Meadow; surface = Surface.Vegetation; }
                if (block.Use == BlockUse.Square) { color = Palette.Paving; surface = Surface.Stone; }
                // Fields of three colours let the fringe run into the hills.
                if (block.District == DistrictType.Outskirts && block.Use == BlockUse.Buildings)
                {
                    int pick = (int)(CityRandom.Id(Poly.Centroid(block.Outline)) % 3);
                    color = pick == 0 ? Palette.Meadow : pick == 1 ? Palette.HillGrass : Palette.Sage;
                }
                Polygon(m, block.Outline, BlockY, color, surface);
                if (block.Use != BlockUse.Buildings) continue;
                // Green courtyards behind the perimeter buildings.
                if (block.District != DistrictType.Residential && block.District != DistrictType.Commercial && block.District != DistrictType.Waterfront) continue;
                var court = block.Outline;
                for (int i = 0; i < block.Outline.Count && court.Count >= 3; i++)
                {
                    var inward = Poly.InwardNormal(block.Outline, i);
                    court = Poly.Clip(court, block.Outline[i] + inward * CourtInsetM, inward);
                }
                if (court.Count >= 3 && Poly.Area(court) > 120) Polygon(m, court, -0.006f, Palette.Meadow, Surface.Vegetation);
            }
        }

        public static void Roads(MeshData m, CityPlan city)
        {
            var street = new Path2(city.Roads[0].Points);
            var carriage = Carriageway.For(city);
            foreach (var road in city.Roads)
            {
                if (road.Class == RoadClass.Route) continue;
                float y = SideRoadY(road.Class);
                var path = new Path2(road.Points);
                int parts = Math.Max(1, (int)Math.Ceiling(path.Length / 6.0));
                float halfW = (float)(road.Width * 0.5);
                for (int i = 0; i < parts; i++)
                {
                    var a = path.At(path.Length * i / parts, out var da);
                    var b = path.At(path.Length * (i + 1) / parts, out var db);
                    // Each end is squared to the road's own direction there, which the next piece shares: no wedge-shaped
                    // gaps or overlaps at the bends.
                    P2 ra = da.Right * halfW, rb = db.Right * halfW;
                    Flat(m, a - ra, b - rb, b + rb, a + ra, y, Palette.Asphalt, Surface.Asphalt);
                    Edging(m, carriage, path, path.Length * i / parts, path.Length * (i + 1) / parts, halfW, y, street);
                    // A centre line on the wider streets, stopped short of every junction.
                    if (road.Width >= 10 && i % 2 == 0 && street.Distance(a) > 8 && !Mouth(city, road, a) && !Mouth(city, road, b))
                    {
                        var line = (b - a).Normalized.Right * 0.09;
                        Flat(m, a - line, b - line, b + line, a + line, y + 0.006f, Palette.Cream, Surface.Plastic);
                    }
                }
            }
            Corners(m, carriage, street);
            Country(m, city.Masterplan);
        }

        // The asphalt inside the rounded kerbs of the junctions, their kerbstones, and the links that close a street's gap.
        // Where a corner lies in the route's pavement, RouteRoad draws over it.
        static void Corners(MeshData m, Carriageway carriage, Path2 route)
        {
            foreach (var link in carriage.Links)
            {
                var half = (link.B - link.A).Normalized.Right * (link.Width * 0.5);
                Flat(m, link.A - half, link.B - half, link.B + half, link.A + half, SideRoadY(link.Class) - 0.001f, Palette.Asphalt, Surface.Asphalt);
            }
            foreach (var corner in carriage.Corners)
            {
                // the route's own street counts as the lowest of its neighbour's: RouteRoad lies above both
                float y = corner.ClassA == RoadClass.Route ? SideRoadY(corner.ClassB)
                    : corner.ClassB == RoadClass.Route ? SideRoadY(corner.ClassA) : Math.Min(SideRoadY(corner.ClassA), SideRoadY(corner.ClassB));
                y -= 0.0005f;
                var arc = corner.Arc(10);
                var fan = new List<P2> { corner.Corner };
                for (int i = 0; i + 1 < arc.Count; i++)
                {
                    fan.RemoveRange(1, fan.Count - 1);
                    fan.Add(arc[i]); fan.Add(arc[i + 1]);
                    Polygon(m, fan, y, Palette.Asphalt, Surface.Asphalt);
                    P2 a = arc[i], b = arc[i + 1];
                    P2 a1 = a + (corner.Centre - a).Normalized * KerbStoneM, b1 = b + (corner.Centre - b).Normalized * KerbStoneM;
                    var mid = (a1 + b1) * 0.5;
                    if (route.Distance(mid) >= RoadHalfM + WalkWidthM && !carriage.Contains(mid))
                        Flat(m, a, b, b1, a1, y + 0.0005f, Palette.Ashlar, Surface.Concrete);
                }
            }
        }

        // A line of kerbstones along both edges of a side street, level with it, left out wherever anything else is paved
        // or the route's own pavement lies.
        static void Edging(MeshData m, Carriageway carriage, Path2 path, double from, double to, float halfW, float y, Path2 route)
        {
            int pieces = Math.Max(1, (int)Math.Ceiling((to - from) / 1.0));
            var a = path.At(from, out var da);
            for (int i = 1; i <= pieces; i++)
            {
                var b = path.At(from + (to - from) * i / pieces, out var db);
                foreach (int side in new[] { -1, 1 })
                {
                    P2 a0 = a + da.Right * (side * halfW), a1 = a + da.Right * (side * (halfW + KerbStoneM));
                    P2 b0 = b + db.Right * (side * halfW), b1 = b + db.Right * (side * (halfW + KerbStoneM));
                    var mid = (a1 + b1) * 0.5;
                    if (route.Distance(mid) >= RoadHalfM + WalkWidthM + 0.2 && !carriage.Contains(mid))
                        Flat(m, a0, b0, b1, a1, y, Palette.Ashlar, Surface.Concrete);
                }
                a = b; da = db;
            }
        }

        // The arterials carried on into the valley, laid on the terrain's own triangles.
        static void Country(MeshData m, Masterplan plan)
        {
            var bounds = LandBounds.Of(plan);
            Func<double, double, float> height = (x, z) => Landscape.Height(bounds, x, z);
            foreach (var road in Landscape.CountryRoads(plan))
            {
                var p = road.Points;
                P2 Side(int i) => (p[Math.Min(p.Count - 1, i + 1)] - p[Math.Max(0, i - 1)]).Normalized.Right;
                for (int i = 0; i + 1 < p.Count; i++)
                {
                    List<P2> Band(double half) => new List<P2> { p[i] - Side(i) * half, p[i + 1] - Side(i + 1) * half, p[i + 1] + Side(i + 1) * half, p[i] + Side(i) * half };
                    Landscape.Drape(m, bounds, Band(road.Width * 0.5 + 0.9), height, 0.015f, Palette.Ashlar, Surface.Stone);
                    Landscape.Drape(m, bounds, Band(road.Width * 0.5), height, 0.045f, Palette.Asphalt, Surface.Asphalt);
                }
            }
        }

        /// <summary>The route's own road, pavements, kerbs and centre line, and the ground between it and the blocks. Where
        /// another street joins, the kerb curves out into it (<see cref="Carriageway.KerbOffset"/>).</summary>
        public static void RouteRoad(MeshData m, CityPlan city)
        {
            var street = new Path2(city.Roads[0].Points);
            var carriage = Carriageway.For(city);
            var plan = city.Masterplan;
            const double step = 3;
            const int Slices = 6;
            int parts = (int)Math.Ceiling(street.Length / step);
            double outerM = RoadHalfM + WalkWidthM;
            P2 previous = street.At(0, out var pdir);
            for (int i = 1; i <= parts; i++)
            {
                double s0 = (i - 1) * step, s1 = Math.Min(street.Length, i * step);
                var at = street.At(s1, out var dir);
                P2 A(double off) => previous + pdir.Right * off;
                P2 B(double off) => at + dir.Right * off;
                void Strip(double from, double to, float y, int color, int surface) => Flat(m, A(from), B(from), B(to), A(to), y, color, surface);

                Strip(-(RoadHalfM - GutterM), RoadHalfM - GutterM, RoadTopY, Palette.Asphalt, Surface.Asphalt);
                if (i % 4 < 2 && !Mouth(city, city.Roads[0], previous) && !Mouth(city, city.Roads[0], at)) Strip(-0.09, 0.09, 0.042f, Palette.Cream, Surface.Plastic);
                bool overRiver = Math.Abs(at.Z - Masterplan.RiverZ(at.X)) < plan.RiverHalfWidth + 2;
                foreach (int side in new[] { -1, 1 })
                {
                    // the kerb's distance from the middle at each slice; a straight piece needs only its two ends
                    var kerb = new double[Slices + 1];
                    bool joined = false;
                    for (int k = 0; k <= Slices; k++)
                    {
                        kerb[k] = carriage.KerbOffset(street, s0 + (s1 - s0) * k / Slices, side, RoadHalfM, outerM);
                        joined |= kerb[k] > RoadHalfM;
                    }
                    int count = joined ? Slices : 1, skip = joined ? 1 : Slices;
                    P2 last = previous; var lastDir = pdir;
                    for (int n = 0; n < count; n++)
                    {
                        double u1 = s0 + (s1 - s0) * (n + 1) / count;
                        P2 next = at; var nextDir = dir;
                        if (n + 1 < count) next = street.At(u1, out nextDir);
                        P2 from = last, fromDir = lastDir;
                        Pavement(m, plan, side, kerb[n * skip], kerb[(n + 1) * skip],
                            off => from + fromDir.Right * off, off => next + nextDir.Right * off, overRiver);
                        last = next; lastDir = nextDir;
                    }
                    if (overRiver) Parapet(m, A(side * outerM), B(side * outerM));
                }
                previous = at; pdir = dir;
            }
        }

        // one slice of one side of the route's street: gutter, the road that has taken pavement, kerb, pavement and verge
        static void Pavement(MeshData m, Masterplan plan, int side, double k0, double k1, Func<double, P2> a, Func<double, P2> b, bool overRiver)
        {
            void Strip(double from0, double from1, double to0, double to1, float y, int color, int surface) =>
                Flat(m, a(side * from0), b(side * from1), b(side * to1), a(side * to0), y, color, surface);
            double outer = RoadHalfM + WalkWidthM;
            bool open = k0 > RoadHalfM || k1 > RoadHalfM;
            // Stone (family 9) lying flat at street level is drawn as cobbles: the gutter.
            Strip(RoadHalfM - GutterM, RoadHalfM - GutterM, RoadHalfM, RoadHalfM, RoadTopY,
                open ? Palette.Asphalt : Palette.DarkStone, open ? Surface.Asphalt : Surface.Stone);
            if (open) Strip(RoadHalfM, RoadHalfM, k0, k1, JunctionY, Palette.Asphalt, Surface.Asphalt);
            if (k0 >= outer && k1 >= outer) return;                       // the other street takes the whole pavement

            // Kerbstone: face, a small chamfer that catches the light, its top, then the paving behind it.
            double lip0 = Math.Min(outer, k0 + KerbChamferM), lip1 = Math.Min(outer, k1 + KerbChamferM);
            double back0 = Math.Min(outer, k0 + KerbStoneM), back1 = Math.Min(outer, k1 + KerbStoneM);
            Strip(back0, back1, outer, outer, PavementY, Palette.Paving, Surface.Concrete);
            Strip(lip0, lip1, back0, back1, KerbTopY, Palette.Ashlar, Surface.Concrete);
            float foot = open ? JunctionY : RoadTopY;
            P3 f0 = P(a(side * k0), foot), f1 = P(b(side * k1), foot), f2 = P(b(side * k1), KerbTopY - 0.02f), f3 = P(a(side * k0), KerbTopY - 0.02f);
            P3 c2 = P(b(side * lip1), KerbTopY), c3 = P(a(side * lip0), KerbTopY);
            if (side > 0) { m.Quad(f1, f2, f3, f0, Palette.Ashlar, Surface.Concrete); m.Quad(f2, c2, c3, f3, Palette.Ashlar, Surface.Concrete); }
            else { m.Quad(f0, f3, f2, f1, Palette.Ashlar, Surface.Concrete); m.Quad(f3, c3, c2, f2, Palette.Ashlar, Surface.Concrete); }
            int color = GroundColor(plan.TypeAt(b(side * 20)), out int surface);
            if (!overRiver) Strip(outer, outer, plan.CorridorHalfWidth + 1, plan.CorridorHalfWidth + 1, VergeY, color, surface);
        }

        static P3 P(P2 p, float y) => new P3((float)p.X, y, (float)p.Z);

        /// <summary>Whether another street joins at this point of the route's pavement, so that road is drawn there instead.</summary>
        internal static bool Junction(CityPlan city, P2 mid)
        {
            for (int r = 1; r < city.Roads.Count; r++)
                if (city.Roads[r].Class != RoadClass.Route && Near(city.Roads[r], mid, city.Roads[r].Width * 0.5)) return true;
            return false;
        }

        // No lane is marked where the bus may use the whole width of the street to turn: the mouth of a junction (LaneRule).
        static bool Mouth(CityPlan city, Road own, P2 p)
        {
            new Path2(own.Points).Nearest(p, out _, out var way, out _);
            foreach (var road in city.Roads)
            {
                if (road == own || road.Class == RoadClass.Path) continue;
                double within = road.Width * 0.5 + LaneRule.MouthM;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    P2 a = road.Points[i], ab = road.Points[i + 1] - a;
                    double len = P2.Dot(ab, ab);
                    if (len < 1e-12) continue;
                    double t = Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
                    if (P2.Distance(p, a + ab * t) <= within && Math.Abs(P2.Dot(way.Normalized.Right, ab.Normalized)) > 0.35) return true;
                }
            }
            return false;
        }

        static bool Near(Road road, P2 p, double within)
        {
            for (int i = 0; i + 1 < road.Points.Count; i++)
            {
                P2 a = road.Points[i], ab = road.Points[i + 1] - a;
                double len = P2.Dot(ab, ab);
                double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
                if (P2.Distance(p, a + ab * t) <= within) return true;
            }
            return false;
        }

        static void Parapet(MeshData m, P2 a, P2 b)
        {
            var d = b - a;
            if (d.Length < 0.1) return;
            var mid = a + d * 0.5;
            float length = (float)d.Length + 0.05f;
            m.SetFrame(mid, Math.Atan2(d.X, d.Z) * 180 / Math.PI);
            m.Box(0f, -0.6f, 0f, 0.45f, 0.78f, length, Palette.Ashlar, Surface.Stone);
            m.Box(0f, 0.98f, 0f, 0.34f, 0.14f, length, Palette.Ashlar, Surface.Stone);
            for (float z = -length * 0.5f + 0.4f; z < length * 0.5f; z += 1.0f)
                m.Box(0f, 0.18f, z, 0.18f, 0.8f, 0.18f, Palette.Cream, Surface.Stone, false);
            m.ResetFrame();
        }

        /// <summary>Railings along both quays, broken where a street meets the water, and a few boats.</summary>
        public static void Quays(MeshData m, CityPlan city)
        {
            var plan = city.Masterplan;
            double half = plan.RiverHalfWidth + 2.6;
            foreach (int side in new[] { -1, 1 })
                for (double x = plan.MinX; x < plan.MaxX; x += 3)
                {
                    P2 a = new P2(x, Masterplan.RiverZ(x) + side * half), b = new P2(x + 3, Masterplan.RiverZ(x + 3) + side * half);
                    var mid = (a + b) * 0.5;
                    bool crossing = false;
                    foreach (var road in city.Roads)
                        if (Math.Abs(road.Points[0].Z - road.Points[road.Points.Count - 1].Z) > 20
                            && Near(road, mid, road.Class == RoadClass.Route ? RoadHalfM + WalkWidthM + 1 : road.Width * 0.5 + 2.5)) { crossing = true; break; }
                    if (crossing) continue;
                    var d = b - a;
                    m.SetFrame(mid, Math.Atan2(d.X, d.Z) * 180 / Math.PI);
                    m.Box(0f, 0.86f, 0f, 0.08f, 0.08f, (float)d.Length + 0.03f, Palette.Charcoal, Surface.Metal);
                    m.Box(0f, CopingY, 0f, 0.1f, 0.9f, 0.1f, Palette.Charcoal, Surface.Metal, false);
                    m.ResetFrame();
                }
            int n = 0;
            for (double x = plan.MinX + 60; x < plan.MaxX - 60; x += 137, n++)
            {
                double side = n % 2 == 0 ? -1 : 1, z = Masterplan.RiverZ(x) + side * (plan.RiverHalfWidth - 5);
                double yaw = Math.Atan2(3.0, Masterplan.RiverZ(x + 1.5) - Masterplan.RiverZ(x - 1.5)) * 180 / Math.PI;
                int hull = n % 3 == 0 ? Palette.BrickRed : n % 3 == 1 ? Palette.DustyBlue : Palette.Sage;
                m.SetFrame(new P2(x, z), yaw, WaterY);
                m.Box(0f, -0.2f, 0f, 3.2f, 0.9f, 10f, hull, Surface.PaintArch);
                m.Box(0f, 0.7f, -1.2f, 2.3f, 1.3f, 4f, Palette.Cream, Surface.PaintArch);
                m.ResetFrame();
            }
        }

        /// <summary>Decks, piers and parapets wherever a street crosses the river; the route's bridge gets its towers from Arch.RiverBridge.</summary>
        public static void Bridges(MeshData m, CityPlan city)
        {
            var plan = city.Masterplan;
            foreach (var road in city.Roads)
            {
                var path = new Path2(road.Points);
                P2? previous = null; int index = 0;
                for (double s = 0; s <= path.Length; s += 4, index++)
                {
                    var p = path.At(s, out var dir);
                    bool over = Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < plan.RiverHalfWidth + 2 && Math.Abs(Math.Abs(dir.X) - 1) > 0.3;
                    if (!over) { previous = null; continue; }
                    double width = road.Class == RoadClass.Route ? 2 * (RoadHalfM + WalkWidthM) : road.Width + 2.5;
                    if (previous.HasValue)
                    {
                        var side = dir.Right * (width * 0.5);
                        if (road.Class != RoadClass.Route) { Parapet(m, previous.Value - side, p - side); Parapet(m, previous.Value + side, p + side); }
                        m.SetFrame((previous.Value + p) * 0.5, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
                        m.Box(0f, -0.75f, 0f, (float)width, 0.7f, 4.1f, Palette.Ashlar, Surface.Stone, false);
                        if (index % 4 == 0) m.Box(0f, BedY, 0f, (float)width * 0.8f, -BedY - 0.6f, 1.8f, Palette.DarkStone, Surface.Stone);
                        m.ResetFrame();
                    }
                    previous = p;
                }
            }
        }

        /// <summary>
        /// The railway (see <see cref="Viaduct"/>), and with it the buildings of the farms and gardens outside the city,
        /// which belong in the same always-drawn, shadow-casting mesh.
        /// </summary>
        public static void Railway(MeshData m, CityPlan city)
        {
            Viaduct.Build(m, city);
            Countryside.Buildings(m, city.Masterplan);
        }
    }
}
