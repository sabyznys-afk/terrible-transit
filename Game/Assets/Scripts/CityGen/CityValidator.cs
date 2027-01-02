using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public sealed class ValidationReport
    {
        public readonly List<string> Issues = new List<string>();
        public int OverlappingBuildings, BuildingsOnRoads, BuildingsInCorridor, BuildingsInRiverOrRail, WrongFamily, WrongHeight;
        public int RoadComponents;
        public double LookAlikeNeighbourShare;
        public double FrontageShare, LongestFrontGap;
        public int RoadsAlongRoute, RoadsIntoRiver;
        public readonly Dictionary<DistrictType, int> BuildingsByDistrict = new Dictionary<DistrictType, int>();
        public bool Ok => Issues.Count == 0;
    }

    /// <summary>Checks a finished plan against the masterplan's rules. Reads only the plan.</summary>
    public static class CityValidator
    {
        /// <summary>Above this share of neighbouring pairs that look identical, the city reads as copy-paste.</summary>
        public const double MaxLookAlikeShare = 0.12;

        public static ValidationReport Validate(CityPlan city)
        {
            var r = new ValidationReport();
            var plan = city.Masterplan;
            var street = new Path2(city.Roads[0].Points);
            var hash = new SpatialHash();

            foreach (var b in city.Buildings)
            {
                if (hash.Overlaps(b.Footprint)) r.OverlappingBuildings++;
                hash.Add(b.Footprint);

                r.BuildingsByDistrict.TryGetValue(b.District, out var count);
                r.BuildingsByDistrict[b.District] = count + 1;

                foreach (var road in city.Roads)
                {
                    if (road.Class == RoadClass.Route) continue;
                    var grown = b.Footprint.Grow(road.Width * 0.5 - 0.6);
                    bool hit = false;
                    for (int i = 0; i + 1 < road.Points.Count && !hit; i++) hit = CityGenerator.SegmentHits(road.Points[i], road.Points[i + 1], grown);
                    if (hit) { r.BuildingsOnRoads++; break; }
                }

                foreach (var c in b.Footprint.Corners())
                {
                    if (street.Distance(c) < 7.8) { r.BuildingsInCorridor++; break; }
                    if (Math.Abs(c.Z - Masterplan.RiverZ(c.X)) < plan.RiverHalfWidth + 6 || Math.Abs(c.Z - plan.RailZ) < plan.RailHalfWidth - 0.5)
                    { r.BuildingsInRiverOrRail++; break; }
                }

                if (b.Landmark || b.Prefab != null) continue;
                var rule = DistrictRule.For(b.District);
                bool allowed = Array.IndexOf(rule.Families, b.Family) >= 0 || (b.District == DistrictType.Business && b.Family == Family.OfficeTower)
                               || DistrictIdentity.AllowsExtra(plan, b.Footprint.Center, b.Family);
                if (!allowed) r.WrongFamily++;
                rule.Floors(b.Family, out int min, out int max);
                if (b.Family != Family.OfficeTower && b.Family != Family.PostWarSlab && (b.Floors < min || b.Floors > max)) r.WrongHeight++;
            }

            if (r.OverlappingBuildings > 0) r.Issues.Add($"{r.OverlappingBuildings} buildings overlap");
            if (r.BuildingsOnRoads > 0) r.Issues.Add($"{r.BuildingsOnRoads} buildings stand on a street");
            if (r.BuildingsInCorridor > 0) r.Issues.Add($"{r.BuildingsInCorridor} buildings block the route");
            if (r.BuildingsInRiverOrRail > 0) r.Issues.Add($"{r.BuildingsInRiverOrRail} buildings stand in the river or on the railway");
            if (r.WrongFamily > 0) r.Issues.Add($"{r.WrongFamily} buildings do not belong in their district");
            if (r.WrongHeight > 0) r.Issues.Add($"{r.WrongHeight} buildings break their district's height range");

            foreach (var b in city.Buildings)
                if (!b.Landmark)
                    foreach (var zone in city.Zones)
                        if (zone.Contains(b.Footprint.Center)) { r.Issues.Add("a building stands in " + zone.Name); break; }

            Frontage(city, street, hash, r);
            StreetLines(city, street, r);
            if (r.FrontageShare < MinFrontageShare) r.Issues.Add($"only {r.FrontageShare:P0} of the street front is built");
            if (r.RoadsAlongRoute > 0) r.Issues.Add($"{r.RoadsAlongRoute} streets run along the route");
            if (r.RoadsIntoRiver > 0) r.Issues.Add($"{r.RoadsIntoRiver} streets end in the river");

            r.RoadComponents = Components(city.Roads);
            if (r.RoadComponents != 1) r.Issues.Add($"the road network has {r.RoadComponents} unconnected parts");

            r.LookAlikeNeighbourShare = LookAlike(city.Buildings);
            if (r.LookAlikeNeighbourShare > MaxLookAlikeShare) r.Issues.Add($"{r.LookAlikeNeighbourShare:P0} of neighbouring buildings look the same");

            int landmarks = 0;
            foreach (var b in city.Buildings) if (b.Landmark) landmarks++;
            if (landmarks < plan.Landmarks.Count) r.Issues.Add($"only {landmarks} of {plan.Landmarks.Count} landmarks were placed");

            foreach (DistrictType t in Enum.GetValues(typeof(DistrictType)))
            {
                r.BuildingsByDistrict.TryGetValue(t, out var n);
                if (n < 20) r.Issues.Add($"the {t} district has only {n} buildings");
            }
            return r;
        }

        /// <summary>Below this share of built street front (stops, river and railway aside) the route drives through gaps.</summary>
        public const double MinFrontageShare = 0.6;

        static void Frontage(CityPlan city, Path2 street, SpatialHash built, ValidationReport r)
        {
            var plan = city.Masterplan;
            int samples = 0, covered = 0;
            foreach (int side in new[] { -1, 1 })
            {
                double gap = 0;
                for (double s = 60; s < street.Length - 60; s += 2)
                {
                    var p = street.At(s, out var dir);
                    if (Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < 60 || Math.Abs(p.Z - plan.RailZ) < 24) { gap = 0; continue; }
                    bool open = false;      // the route runs along a park or a square on purpose
                    foreach (var zone in city.Zones) if (zone.Contains(p + dir.Right * (side * 14.0), 4)) open = true;
                    if (open) { gap = 0; continue; }
                    bool hit = false;
                    foreach (var off in new[] { 10.0, 13.0, 16.0 })
                        if (!hit && built.Overlaps(new OBB(p + dir.Right * (side * off), 0.6, 0.6, 0))) hit = true;
                    samples++;
                    if (hit) { covered++; gap = 0; }
                    else { gap += 2; r.LongestFrontGap = Math.Max(r.LongestFrontGap, gap); }
                }
            }
            r.FrontageShare = samples == 0 ? 1 : (double)covered / samples;
        }

        static void StreetLines(CityPlan city, Path2 street, ValidationReport r)
        {
            foreach (var road in city.Roads)
            {
                if (road.Class == RoadClass.Route) continue;
                var path = new Path2(road.Points);
                double along = 0;
                for (double s = 0; s <= path.Length; s += 2)
                {
                    var p = path.At(s, out var dir);
                    double d = street.Nearest(p, out _, out var sd, out _);
                    if (d < city.Masterplan.CorridorHalfWidth - 4 && Math.Abs(P2.Dot(dir, sd)) > 0.85) along += 2;
                }
                if (along > 20) r.RoadsAlongRoute++;
                foreach (var end in new[] { road.Points[0], road.Points[road.Points.Count - 1] })
                    if (Math.Abs(end.X) < city.Masterplan.MaxX && Math.Abs(end.Z - Masterplan.RiverZ(end.X)) < city.Masterplan.RiverHalfWidth)
                    { r.RoadsIntoRiver++; break; }
            }
        }

        static int Components(List<Road> roads)
        {
            var parent = new int[roads.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }

            var boxes = new (double x0, double z0, double x1, double z1)[roads.Count];
            for (int i = 0; i < roads.Count; i++)
            {
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                foreach (var p in roads[i].Points) { x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z); }
                double m = roads[i].Width * 0.5 + 4;
                boxes[i] = (x0 - m, z0 - m, x1 + m, z1 + m);
            }

            for (int i = 0; i < roads.Count; i++)
                for (int j = i + 1; j < roads.Count; j++)
                {
                    var a = boxes[i]; var b = boxes[j];
                    if (a.x1 < b.x0 || b.x1 < a.x0 || a.z1 < b.z0 || b.z1 < a.z0 || Find(i) == Find(j)) continue;
                    if (Meet(roads[i], roads[j])) parent[Find(i)] = Find(j);
                }

            var roots = new HashSet<int>();
            for (int i = 0; i < roads.Count; i++) roots.Add(Find(i));
            return roots.Count;
        }

        static bool Meet(Road a, Road b)
        {
            double reach = (a.Width + b.Width) * 0.5 + 3;
            for (int i = 0; i + 1 < a.Points.Count; i++)
                for (int j = 0; j + 1 < b.Points.Count; j++)
                    if (SegmentDistance(a.Points[i], a.Points[i + 1], b.Points[j], b.Points[j + 1]) <= reach) return true;
            return false;
        }

        static double SegmentDistance(P2 a, P2 b, P2 c, P2 d)
        {
            double Cross(P2 u, P2 v) => u.X * v.Z - u.Z * v.X;
            double d1 = Cross(d - c, a - c), d2 = Cross(d - c, b - c), d3 = Cross(b - a, c - a), d4 = Cross(b - a, d - a);
            if (d1 * d2 < 0 && d3 * d4 < 0) return 0;
            double Point(P2 p, P2 s, P2 e)
            {
                P2 se = e - s; double len = P2.Dot(se, se);
                double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - s, se) / len));
                return P2.Distance(p, s + se * t);
            }
            return Math.Min(Math.Min(Point(a, c, d), Point(b, c, d)), Math.Min(Point(c, a, b), Point(d, a, b)));
        }

        /// <summary>Share of buildings whose nearest neighbour has the same shape and colours.</summary>
        static double LookAlike(List<BuildingSpec> buildings)
        {
            var cells = new Dictionary<(int, int), List<BuildingSpec>>();
            foreach (var b in buildings)
            {
                var key = ((int)Math.Floor(b.Footprint.Center.X / 40), (int)Math.Floor(b.Footprint.Center.Z / 40));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<BuildingSpec>();
                list.Add(b);
            }
            int pairs = 0, same = 0;
            foreach (var b in buildings)
            {
                int cx = (int)Math.Floor(b.Footprint.Center.X / 40), cz = (int)Math.Floor(b.Footprint.Center.Z / 40);
                BuildingSpec nearest = null; double best = 40;
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                        if (cells.TryGetValue((x, z), out var list))
                            foreach (var o in list)
                            {
                                if (ReferenceEquals(o, b)) continue;
                                double d = P2.Distance(o.Footprint.Center, b.Footprint.Center);
                                if (d < best) { best = d; nearest = o; }
                            }
                if (nearest == null) continue;
                pairs++;
                if (nearest.Family == b.Family && nearest.Floors == b.Floors && nearest.Wall == b.Wall && nearest.RoofColor == b.RoofColor
                    && nearest.Roof == b.Roof && nearest.Prefab == b.Prefab && Math.Abs(nearest.Footprint.Width - b.Footprint.Width) < 1) same++;
            }
            return pairs == 0 ? 0 : (double)same / pairs;
        }
    }
}
