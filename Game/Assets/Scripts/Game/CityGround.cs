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

        /// <summary>Flat inside the city; wooded hills rise beyond its edges.</summary>
        public static float Height(Masterplan plan, double x, double z)
        {
            double out_ = Math.Max(0, Math.Max(Math.Max(plan.MinX - x, x - plan.MaxX), Math.Max(plan.MinZ - z, z - plan.MaxZ)));
            if (out_ <= 0) return 0f;
            double noise = 0.6 + 0.28 * Math.Sin(x * 0.0061 + z * 0.0043) + 0.12 * Math.Cos(x * 0.012 - z * 0.009);
            float valley = Smooth((float)((Math.Abs(z - Masterplan.RiverZ(x)) - (plan.RiverHalfWidth + 2)) / 160.0));
            return Smooth((float)(out_ / 420.0)) * valley * (float)(80.0 * noise);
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
            const double step = 24, reach = 624;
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
                        int color = outside ? (p00.Y > 40f ? Palette.ForestDark : Palette.HillGrass)
                                            : GroundColor(plan.DistrictAt(new P2(cx, cz)).Type, out _);
                        int surface = outside || color == Palette.Meadow ? Surface.Vegetation : Surface.Concrete;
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
                    color = pick == 0 ? Palette.Meadow : pick == 1 ? Palette.HillGrass : Palette.Ochre;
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
