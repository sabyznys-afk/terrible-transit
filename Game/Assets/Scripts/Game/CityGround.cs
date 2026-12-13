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

        // ---- the landscape around the city: one height function for the terrain, the forest trees and the horizon.

        const double TerrainStep = 24, TerrainReach = 624, HorizonReach = 2340, HorizonStep = 90;
        const int HorizonRows = 44;

        // Value noise on an integer lattice, 0..1; the same everywhere and on every run.
        static double Lattice(int x, int z, int salt) => (CityRandom.Id(new P2(x, z), salt) >> 11) * (1.0 / (1UL << 53));

        static double Noise(double x, double z, int salt)
        {
            double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz;
            int ix = (int)fx, iz = (int)fz;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double a = Lattice(ix, iz, salt), b = Lattice(ix + 1, iz, salt), c = Lattice(ix, iz + 1, salt), d = Lattice(ix + 1, iz + 1, salt);
            return (a + (b - a) * u) * (1 - v) + (c + (d - c) * u) * v;
        }

        static double Fbm(double x, double z, int salt) => 0.65 * Noise(x, z, salt) + 0.35 * Noise(x * 2.3, z * 2.3, salt + 1);

        // Sharp crests where the noise crosses its middle: a ridgeline, not a row of domes.
        static double Ridged(double x, double z, int salt) =>
            0.7 * (1 - Math.Abs(2 * Noise(x, z, salt) - 1)) + 0.3 * (1 - Math.Abs(2 * Noise(x * 2.7, z * 2.7, salt + 1) - 1));

        /// <summary>Distance from the middle of the city, z a little compressed so the rings follow the city's long shape.</summary>
        static double RingDistance(Masterplan plan, double x, double z, out double cos, out double sin)
        {
            double dx = x - (plan.MinX + plan.MaxX) * 0.5, dz = (z - (plan.MinZ + plan.MaxZ) * 0.5) * 0.9;
            double q = Math.Sqrt(dx * dx + dz * dz);
            cos = q > 1 ? dx / q : 1; sin = q > 1 ? dz / q : 0;
            return q;
        }

        static double Ring(double q, double centre, double halfWidth)
        {
            double t = 1 - Math.Abs(q - centre) / halfWidth;
            return t <= 0 ? 0 : Math.Pow(t, 1.25);
        }

        /// <summary>Flat inside the city; wooded hills rise beyond its edges, then two rings of mountains.</summary>
        public static float Height(Masterplan plan, double x, double z)
        {
            double out_ = Math.Max(0, Math.Max(Math.Max(plan.MinX - x, x - plan.MaxX), Math.Max(plan.MinZ - z, z - plan.MaxZ)));
            if (out_ <= 0) return 0f;
            double q = RingDistance(plan, x, z, out double cos, out double sin);
            double hills = Smooth((float)(out_ / 420.0)) * (14 + 92 * Fbm(x / 260.0, z / 260.0, 11)) * (1 - 0.6 * Smooth((float)((q - 2400) / 500.0)));

            double ranges = 0;
            if (q > 1600)
            {
                // Sampled on a circle, so the rings close without a seam.
                double first = 2300 + (Noise(cos * 3 + 7, sin * 3 + 3, 21) - 0.5) * 420;
                double second = 3350 + (Noise(cos * 3 + 19, sin * 3 + 23, 22) - 0.5) * 380;
                double near = Ring(q, first, 540) * (70 + 210 * Ridged(cos * 4.5 + 11, sin * 4.5 + 5, 31));
                double far = Ring(q, second, 660) * (150 + 390 * Ridged(cos * 6 + 31, sin * 6 + 17, 41));
                ranges = Math.Max(near, far) * (0.86 + 0.28 * Ridged(x / 230.0, z / 230.0, 51));
            }
            double h = Math.Max(hills, ranges * Smooth((float)(out_ / 300.0)));
            float valley = Smooth((float)((Math.Abs(z - Masterplan.RiverZ(x)) - (plan.RiverHalfWidth + 2)) / (160.0 + Math.Max(0, q - 1500) * 0.2)));
            return (float)(h * valley);
        }

        /// <summary>Colour of open country: forest patches, meadows and fields low down, bare rock on the steep and high, snow on top.</summary>
        static int LandColor(double x, double z, float height, float normalY, out int surface)
        {
            double patch = Fbm(x / 260.0, z / 260.0, 61), grain = Noise(x / 47.0, z / 47.0, 63);
            surface = Surface.Matte;
            if (height > 390 + 110 * grain && normalY > 0.5f) return Palette.Cream;
            if (normalY < 0.55f || height > 250 + 90 * patch)
                return height > 230 ? (grain > 0.45 ? Palette.SlateRoof : Palette.DarkStone) : (grain > 0.6 ? Palette.Ashlar : Palette.DarkStone);
            surface = Surface.Vegetation;
            if (patch > 0.54) return Palette.HedgeGreen;
            if (height < 9f && patch < 0.33) return Palette.Meadow;
            return Palette.HillGrass;
        }

        // One triangle of open country, seen from above, coloured by its own height and slope.
        static void Land(MeshData m, P3 a, P3 b, P3 c)
        {
            var n = P3.Cross(b - a, c - a);
            if (n.Y < 0) { var t = b; b = c; c = t; n = n * -1f; }
            float y = (a.Y + b.Y + c.Y) / 3f;
            int color = LandColor((a.X + b.X + c.X) / 3.0, (a.Z + b.Z + c.Z) / 3.0, y, n.Normalized.Y, out int surface);
            m.Tri(a, b, c, color, surface);
        }

        // A clump of trees as one chunky cone: five triangles.
        static void Clump(MeshData m, double x, double z, float ground, double pick)
        {
            float radius = 6f + 6f * (float)pick, tall = 10f + 9f * (float)Noise(x / 13.0, z / 13.0, 73);
            m.SetFrame(new P2(x, z), pick * 360.0, ground - 2.5f);
            m.Prism(0f, 0f, 0f, radius, 0f, tall, 5, pick > 0.45 ? Palette.ForestDark : Palette.HedgeGreen, Surface.Vegetation);
            m.ResetFrame();
        }

        static bool ClumpGrows(Masterplan plan, double x, double z, float height)
        {
            double out_ = Math.Max(Math.Max(plan.MinX - x, x - plan.MaxX), Math.Max(plan.MinZ - z, z - plan.MaxZ));
            if (out_ < 50 || height < 1f || height > 230f) return false;
            if (Math.Abs(z - Masterplan.RiverZ(x)) < plan.RiverHalfWidth + 30 || Math.Abs(z - plan.RailZ) < 30) return false;
            return Fbm(x / 170.0, z / 170.0, 61) > 0.49;      // the same patches LandColor paints as forest
        }

        /// <summary>
        /// The horizon beyond <see cref="Terrain"/>: forested hills, two mountain rings out to about 4 km from the city's
        /// middle, the river running on between them, and clumps of trees on the slopes. Adds to the given meshes (the
        /// terrain's own will do). The camera's far plane has to reach about 6 km to show it from either end of the city.
        /// </summary>
        public static void Mountains(MeshData land, MeshData water, Masterplan plan)
        {
            double half = plan.RiverHalfWidth + 2;
            // The rectangle Terrain() covers; this mesh reaches a cell under it, a little lower, so no gap can open.
            double inX0 = plan.MinX - TerrainReach, inX1 = inX0 + Math.Ceiling((plan.MaxX + TerrainReach - inX0) / TerrainStep) * TerrainStep;
            double inZ0 = plan.MinZ - TerrainReach, inZ1 = plan.MaxZ + TerrainReach;

            var xs = new List<double>();
            int side0 = (int)(HorizonReach / HorizonStep), middle = (int)Math.Ceiling((inX1 - inX0) / HorizonStep);
            for (int i = side0; i > 0; i--) xs.Add(inX0 - i * HorizonStep);
            for (int i = 0; i < middle; i++) xs.Add(inX0 + (inX1 - inX0) * i / middle);
            for (int i = 0; i <= side0; i++) xs.Add(inX1 + i * HorizonStep);

            bool Under(double x, double z) => x > inX0 + 1 && x < inX1 - 1 && z > inZ0 + 1 && z < inZ1 - 1;
            bool Deep(P3 p) => p.X > inX0 + HorizonStep && p.X < inX1 - HorizonStep && p.Z > inZ0 + HorizonStep && p.Z < inZ1 - HorizonStep;
            P3 V(double x, double z) => new P3((float)x, Height(plan, x, z) - (Under(x, z) ? 3f : 0.04f), (float)z);
            bool Beyond(P3 p) => RingDistance(plan, p.X, p.Z, out _, out _) > 4100;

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
                        Land(land, p00, p01, p11);
                        Land(land, p00, p11, p10);
                        if (Under(p00.X, p00.Z) || Under(p11.X, p11.Z)) continue;
                        // Trees on the triangles just drawn, so they stand on the ground at any distance.
                        for (int t = 0; t < 2; t++)
                        {
                            double u = Lattice(c * 2 + t, i * 2 + side, 71), v = Lattice(c * 2 + t, i * 2 + side, 72);
                            if (u + v > 1) { u = 1 - u; v = 1 - v; }
                            P3 q1 = t == 0 ? p01 : p11, q2 = t == 0 ? p11 : p10;
                            P3 at = p00 + (q1 - p00) * (float)u + (q2 - p00) * (float)v;
                            if (ClumpGrows(plan, at.X, at.Z, at.Y) && RingDistance(plan, at.X, at.Z, out _, out _) < 3000) Clump(land, at.X, at.Z, at.Y, Lattice(c, i * 2 + t + side, 74));
                        }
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

            // Denser woods on the near hills, inside the terrain's own rectangle.
            const double grid = 46;
            int cols = (int)((inX1 - inX0) / grid), rows = (int)((inZ1 - inZ0) / grid);
            for (int i = 0; i < cols; i++)
                for (int k = 0; k < rows; k++)
                {
                    double x = inX0 + (i + 0.15 + 0.7 * Lattice(i, k, 75)) * grid, z = inZ0 + (k + 0.15 + 0.7 * Lattice(i, k, 76)) * grid;
                    float h = Height(plan, x, z);
                    if (ClumpGrows(plan, x, z, h)) Clump(land, x, z, h, Lattice(i, k, 77));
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
            const double step = TerrainStep, reach = TerrainReach;
            double half = plan.RiverHalfWidth + 2;
            for (double x = plan.MinX - reach; x < plan.MaxX + reach; x += step)
            {
                double x1 = x + step, r0 = Masterplan.RiverZ(x), r1 = Masterplan.RiverZ(x1);
                // South bank, then north bank, each from the river outwards.
                foreach (int side in new[] { -1, 1 })
                {
                    double end = side < 0 ? plan.MinZ - reach : plan.MaxZ + reach;
                    double a0 = r0 + side * half, a1 = r1 + side * half;
                    int cells = (int)Math.Ceiling(Math.Abs(end - r0) / step);
                    for (int i = 0; i < cells; i++)
                    {
                        double z00 = a0 + (end - a0) * i / cells, z01 = a0 + (end - a0) * (i + 1) / cells;
                        double z10 = a1 + (end - a1) * i / cells, z11 = a1 + (end - a1) * (i + 1) / cells;
                        P3 p00 = new P3((float)x, Height(plan, x, z00) - 0.04f, (float)z00), p01 = new P3((float)x, Height(plan, x, z01) - 0.04f, (float)z01);
                        P3 p10 = new P3((float)x1, Height(plan, x1, z10) - 0.04f, (float)z10), p11 = new P3((float)x1, Height(plan, x1, z11) - 0.04f, (float)z11);
                        double cx = x + step * 0.5, cz = (z00 + z01) * 0.5;
                        bool outside = cx < plan.MinX || cx > plan.MaxX || cz < plan.MinZ || cz > plan.MaxZ;
                        if (outside)
                        {
                            Land(ground, p00, p01, p11);
                            Land(ground, p00, p11, p10);
                            continue;
                        }
                        int color = GroundColor(plan.DistrictAt(new P2(cx, cz)).Type, out _);
                        int surface = color == Palette.Meadow ? Surface.Vegetation : Surface.Concrete;
                        if (side > 0) ground.Quad(p00, p01, p11, p10, color, surface);
                        else ground.Quad(p00, p10, p11, p01, color, surface);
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
                Polygon(m, block.Outline, -0.01f, color, surface);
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
            foreach (var road in city.Roads)
            {
                if (road.Class == RoadClass.Route) continue;
                float y = road.Class == RoadClass.Arterial ? 0.012f : road.Class == RoadClass.Secondary ? 0.008f : 0.004f;
                var path = new Path2(road.Points);
                int parts = Math.Max(1, (int)Math.Ceiling(path.Length / 6.0));
                float halfW = (float)(road.Width * 0.5);
                for (int i = 0; i < parts; i++)
                {
                    var a = path.At(path.Length * i / parts, out var da);
                    var b = path.At(path.Length * (i + 1) / parts, out var db);
                    var seg = (b - a).Normalized.Right * halfW;
                    Flat(m, a - seg, b - seg, b + seg, a + seg, y, Palette.Asphalt, Surface.Asphalt);
                    // A centre line on the wider streets, broken at the route's junction.
                    if (road.Width >= 10 && i % 2 == 0 && street.Distance(a) > 8)
                    {
                        var line = (b - a).Normalized.Right * 0.09;
                        Flat(m, a - line, b - line, b + line, a + line, y + 0.006f, Palette.Cream, Surface.Plastic);
                    }
                }
            }
        }

        /// <summary>The route's own road, pavements, kerbs and centre line, and the ground between it and the blocks.</summary>
        public static void RouteRoad(MeshData m, CityPlan city)
        {
            var street = new Path2(city.Roads[0].Points);
            var plan = city.Masterplan;
            const double step = 3;
            int parts = (int)Math.Ceiling(street.Length / step);
            P2 previous = street.At(0, out var pdir);
            for (int i = 1; i <= parts; i++)
            {
                var at = street.At(Math.Min(street.Length, i * step), out var dir);
                P2 A(double off) => previous + pdir.Right * off;
                P2 B(double off) => at + dir.Right * off;
                void Strip(double from, double to, float y, int color, int surface) => Flat(m, A(from), B(from), B(to), A(to), y, color, surface);

                Strip(-RoadHalfM, RoadHalfM, 0.03f, Palette.Asphalt, Surface.Asphalt);
                if (i % 4 < 2) Strip(-0.09, 0.09, 0.042f, Palette.Cream, Surface.Plastic);
                bool overRiver = Math.Abs(at.Z - Masterplan.RiverZ(at.X)) < plan.RiverHalfWidth + 2;
                foreach (int side in new[] { -1, 1 })
                {
                    double inner = side * RoadHalfM, outer = side * (RoadHalfM + WalkWidthM);
                    // Pavements stop where another street joins.
                    var mid = B((inner + outer) * 0.5);
                    bool junction = false;
                    for (int r = 1; r < city.Roads.Count && !junction; r++)
                        junction = city.Roads[r].Class != RoadClass.Route && Near(city.Roads[r], mid, city.Roads[r].Width * 0.5);
                    Strip(inner, outer, junction ? 0.02f : 0.15f, junction ? Palette.Asphalt : Palette.Paving, junction ? Surface.Asphalt : Surface.Concrete);
                    if (!junction)
                    {
                        P3 k0 = P(A(inner), 0.03f), k1 = P(B(inner), 0.03f), k2 = P(B(inner), 0.15f), k3 = P(A(inner), 0.15f);
                        if (side > 0) m.Quad(k1, k2, k3, k0, Palette.Ashlar, Surface.Stone);
                        else m.Quad(k0, k3, k2, k1, Palette.Ashlar, Surface.Stone);
                        int color = GroundColor(plan.TypeAt(B(side * 20)), out int surface);
                        if (!overRiver) Strip(outer, side * (plan.CorridorHalfWidth + 1), -0.015f, color, surface);
                    }
                    if (overRiver) Parapet(m, A(side * (RoadHalfM + WalkWidthM)), B(side * (RoadHalfM + WalkWidthM)));
                }
                previous = at; pdir = dir;
            }
        }

        static P3 P(P2 p, float y) => new P3((float)p.X, y, (float)p.Z);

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

        /// <summary>Decks, piers and parapets wherever a street crosses the river (the route's bridge included).</summary>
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
                if (road.Class != RoadClass.Route) continue;
                for (double s = 0; s <= path.Length; s += 4)
                {
                    var p = path.At(s, out var dir);
                    var next = path.At(Math.Min(path.Length, s + 4), out _);
                    bool here = Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < plan.RiverHalfWidth + 2;
                    bool there = Math.Abs(next.Z - Masterplan.RiverZ(next.X)) < plan.RiverHalfWidth + 2;
                    if (here == there) continue;
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        m.SetFrame(p + dir.Right * (side * (RoadHalfM + WalkWidthM + 0.6)), Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
                        m.Box(0f, BedY, 0f, 1.5f, -BedY + 4.4f, 1.5f, Palette.Ashlar, Surface.Stone);
                        m.Box(0f, 4.4f, 0f, 1.9f, 0.35f, 1.9f, Palette.DarkStone, Surface.Stone);
                        m.Box(0f, 4.75f, 0f, 0.5f, 0.7f, 0.5f, Palette.WarmGlow, Surface.Lamp);
                        m.Hip(0f, 5.45f, 0f, 0.8f, 0.8f, 0.6f, Palette.CopperPatina);
                        m.ResetFrame();
                    }
                }
            }
        }

        /// <summary>The viaduct the railway crosses the city on; no pier stands where a street passes under it.</summary>
        public static void Railway(MeshData m, CityPlan city)
        {
            var plan = city.Masterplan;
            float z = (float)plan.RailZ, top = (float)plan.RailDeckHeight;
            float from = (float)plan.MinX - 500f, to = (float)plan.MaxX + 500f, mid = (from + to) * 0.5f, length = to - from;
            m.ResetFrame();
            m.Box(mid, top - 1.2f, z, length, 1.2f, 9f, Palette.Ashlar, Surface.Stone);
            foreach (float side in new[] { -4.3f, 4.3f }) m.Box(mid, top, z + side, length, 0.9f, 0.45f, Palette.DarkStone, Surface.Stone);
            foreach (float rail in new[] { -2.5f, -1.1f, 1.1f, 2.5f }) m.Box(mid, top, z + rail, length, 0.14f, 0.14f, Palette.Steel, Surface.Metal);
            for (float x = from; x <= to; x += 17f)
            {
                var at = new P2(x, plan.RailZ);
                bool blocked = false;
                foreach (var road in city.Roads)
                {
                    if (road.Name.StartsWith("Railside")) continue;
                    double need = road.Class == RoadClass.Route ? RoadHalfM + WalkWidthM + 2 : road.Width * 0.5 + 2.5;
                    if (Near(road, at, need)) { blocked = true; break; }
                }
                if (blocked) continue;
                m.Box(x, BedY, z, 3.2f, top - 1.2f - BedY, 8.4f, Palette.BrickRed, Surface.Brick, false);
                m.Box(x, top - 2.4f, z, 5.6f, 1.2f, 8.6f, Palette.BrickRed, Surface.Brick);
            }
            // A brick tower either side of the route and a painted girder between them.
            var street = new Path2(city.Roads[0].Points);
            for (double s = 0; s < street.Length; s += 1)
            {
                var p = street.At(s, out var dir);
                if (p.Z < plan.RailZ) continue;
                double reach = RoadHalfM + WalkWidthM + 1.6;
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var at = p + dir.Right * (side * reach);
                    m.SetFrame(at, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
                    m.Box(0f, 0f, 0f, 3f, top + 2.6f, 10f, Palette.BrickRed, Surface.Brick);
                    m.Box(0f, top + 2.6f, 0f, 3.5f, 0.4f, 10.5f, Palette.Ashlar, Surface.Stone);
                    m.Hip(0f, top + 3f, 0f, 3.2f, 4f, 1.8f, Palette.CopperPatina);
                    m.ResetFrame();
                }
                m.SetFrame(p, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
                foreach (float face in new[] { -4.7f, 4.7f })
                    m.Box(0f, top - 2.2f, face, (float)reach * 2f, 1.3f, 0.35f, Palette.CopperPatina, Surface.PaintArch);
                m.ResetFrame();
                break;
            }
        }
    }
}
