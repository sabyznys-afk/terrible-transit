using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public static partial class StreetDetail
    {
        static readonly int[] Parasols = { Palette.BrickRed, Palette.Butter, Palette.Sage, Palette.DustyBlue, Palette.Terracotta, Palette.Cream };
        static readonly int[] Boxes = { Palette.BrickRed, Palette.DustyBlue, Palette.Sage, Palette.Ochre, Palette.CopperPatina };

        sealed partial class Planner
        {
            // ------------------------------------------------------------ squares and parks

            void PublicSpaces()
            {
                foreach (var block in _city.Blocks)
                {
                    if (block.Use != BlockUse.Square && block.Use != BlockUse.Park) continue;
                    var centre = Poly.Centroid(block.Outline);
                    var random = Random(centre, 29);
                    bool square = block.Use == BlockUse.Square;
                    double area = Poly.Area(block.Outline);

                    if (square || random.Chance(0.35))
                        InBlock(block, ref random, DetailKind.Fountain, 1, 6, 6, 3, Palette.Limestone, true);
                    if (square || random.Chance(0.35))
                        InBlock(block, ref random, DetailKind.Sculpture, square ? 2 : 1, 2.4, 2.4, 4.5, Palette.Bronze, false);
                    InBlock(block, ref random, DetailKind.FlowerBed, Math.Max(2, Math.Min(square ? 6 : 5, (int)(area / 600))), 3.6, 1.8, 0.55, Palette.Ashlar, false);
                    InBlock(block, ref random, DetailKind.InfoBoard, 1, 1.4, 0.35, 2.2, Palette.DarkTimber, false);
                    InBlock(block, ref random, DetailKind.LitterBin, square ? 4 : 2, 0.55, 0.55, 0.95, Palette.HedgeGreen, false);
                    InBlock(block, ref random, DetailKind.Bench, square ? 6 : 3, 1.8, 0.7, 0.9, Palette.DarkTimber, false);
                    if (square)
                        InBlock(block, ref random, DetailKind.Terrace, Math.Min(7, (int)(area / 350)), 2.6, 2.6, 2.6, -1, false);
                }
            }

            // Tries spots inside the block until enough have taken; the first try of a centrepiece is the middle.
            void InBlock(Block block, ref CityRandom random, DetailKind kind, int want, double w, double d, double h, int color, bool centred)
            {
                var centre = Poly.Centroid(block.Outline);
                double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                foreach (var p in block.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
                double inset = Math.Sqrt(w * w + d * d) * 0.5 + 0.3;
                for (int i = 0; i < want * 12 && want > 0; i++)
                {
                    var at = centred && i < 4 ? centre + new P2(random.Range(-4, 4) * i, random.Range(-4, 4) * i)
                                              : new P2(random.Range(x0, x1), random.Range(z0, z1));
                    double yaw = random.Range(0, 360);
                    int paint = color >= 0 ? color : random.Pick(Parasols);
                    if (!Poly.Contains(block.Outline, at, -inset)) continue;
                    if (TryStand(kind, at, yaw, w, d, h, paint) != null) want--;
                }
            }

            // ------------------------------------------------------------ the route's pavements

            void RouteFurniture()
            {
                foreach (int side in new[] { -1, 1 })
                {
                    double length = _city.Route.Length;
                    // Kerb zone.
                    double s = 4;
                    for (int n = 0; s < length; n++)
                    {
                        var p = OnRoute(s, side * 4.55, out var dir);
                        var random = Random(p, 31);
                        var type = _plan.TypeAt(OnRoute(s, side * 16, out _));
                        s += random.Range(7, 14);
                        if (OverRiver(p, 6)) continue;
                        double along = YawOf(dir) + 90, face = YawOf(dir * 1) + (side > 0 ? 90 : -90);
                        double roll = random.Value();
                        bool centre = type == DistrictType.Historic || type == DistrictType.Commercial || type == DistrictType.Waterfront;
                        if (roll < 0.22 && (centre || type == DistrictType.Business))
                        {
                            for (int k = 0; k < 5; k++)
                                TryStand(DetailKind.Bollard, OnRoute(s - 6 + k * 1.3, side * 4.1, out _), 0, 0.24, 0.24, 0.95,
                                    type == DistrictType.Business ? Palette.Steel : Palette.Charcoal);
                        }
                        else if (roll < 0.4) TryStand(DetailKind.LitterBin, p, face, 0.55, 0.55, 0.95, Palette.HedgeGreen);
                        else if (roll < 0.48 && type != DistrictType.Industrial && type != DistrictType.Outskirts)
                            TryStand(DetailKind.BikeRack, p, along, 2.4, 0.8, 0.85, Palette.Steel);
                        else if (roll < 0.53 && type != DistrictType.Historic && type != DistrictType.Suburban)
                            TryStand(DetailKind.Recycling, p, along, 2.1, 0.75, 1.25, Palette.DustyBlue);
                        else if (roll < 0.565 && (centre || type == DistrictType.Business))
                            TryStand(DetailKind.StreetClock, p, along, 0.8, 0.8, 4.2, Palette.Charcoal);
                        else if (roll < 0.62) TryStand(DetailKind.UtilityBox, p, along, 1.0, 0.45, 1.15, Palette.Sage);
                    }
                    // Frontage zone, hard against the building line: only where there is a building behind.
                    s = 2;
                    while (s < length)
                    {
                        var p = OnRoute(s, side * 7.78, out var dir);
                        var random = Random(p, 37);
                        var type = _plan.TypeAt(OnRoute(s, side * 16, out _));
                        s += random.Range(4, 9);
                        if (OverRiver(p, 6) || !_solid.Overlaps(new OBB(OnRoute(s, side * 9.6, out _), 1.5, 1.5, 0))) continue;
                        p = OnRoute(s, side * 7.78, out dir);
                        double face = YawOf(dir) + (side > 0 ? 90 : -90);
                        double roll = random.Value();
                        bool cafes = type == DistrictType.Historic || type == DistrictType.Commercial || type == DistrictType.Waterfront || type == DistrictType.Residential;
                        if (cafes && roll < (type == DistrictType.Residential ? 0.08 : 0.3))
                        {
                            int color = random.Pick(Parasols);
                            int tables = random.Int(2, 3);
                            for (int k = 0; k < tables; k++)
                                TryStand(DetailKind.Terrace, OnRoute(s + k * 2.2, side * 7.78, out _), face, 1.9, 1.02, 2.6, color);
                            s += tables * 2.2;
                        }
                        else if (roll < 0.62 && type != DistrictType.Industrial && type != DistrictType.Outskirts)
                        {
                            for (int k = 0; k < 2; k++)
                                TryStand(DetailKind.PottedPlant, OnRoute(s + k * 1.6, side * 7.98, out _), face, 0.55, 0.55, 1.0, Palette.ClayRoof);
                        }
                        else if (roll < 0.68) TryStand(DetailKind.UtilityBox, OnRoute(s, side * 8.03, out _), YawOf(dir) + 90, 1.0, 0.45, 1.15, Palette.Sage);
                    }
                }
            }

            // ------------------------------------------------------------ the river

            void Quayside()
            {
                double water = _plan.RiverHalfWidth + 2;
                var crossings = new List<Road>();
                foreach (var road in _city.Roads)
                    if (Math.Abs(road.Points[0].Z - road.Points[road.Points.Count - 1].Z) > 20) crossings.Add(road);

                foreach (int side in new[] { -1, 1 })
                {
                    int n = 0;
                    for (double x = _plan.MinX + 8; x < _plan.MaxX - 8; x += 6, n++)
                    {
                        double slope = Masterplan.RiverZ(x + 0.5) - Masterplan.RiverZ(x - 0.5);
                        var tangent = new P2(1, slope).Normalized;
                        double yaw = YawOf(tangent) + 90;   // local x runs with the river
                        P2 At(double off) => new P2(x, Masterplan.RiverZ(x) + side * off);
                        var here = At(water + 3);
                        if (NearCrossing(crossings, here)) continue;
                        // Local -z faces the water.
                        double face = side > 0 ? yaw + 180 : yaw;

                        // Bollards on the coping, between the water and the rail.
                        if (n % 2 == 0)
                        {
                            var spec = TryStand(DetailKind.MooringPost, At(water + 0.28), yaw, 0.36, 0.36, 0.5, Palette.Charcoal, true);
                            if (spec != null) spec.Y = -0.02f;
                        }
                        if (n % 31 == 9)
                        {
                            var at = At(water - 0.65);
                            Specs.Add(new DetailSpec
                            {
                                Kind = DetailKind.WaterStairs, At = at, Yaw = face, Y = -0.02f, W = 4.6f, D = 1.2f, H = 1.9f,
                                Color = Palette.Ashlar, Variant = CityRandom.Id(at, 41)
                            });
                        }
                        if (n % 4 == 1) TryStand(DetailKind.RiverLight, At(water + 2.3), face, 0.35, 0.35, 3.4, Palette.Charcoal);
                        if (n % 6 == 3) TryStand(DetailKind.Bench, At(water + 3.4), face, 1.8, 0.7, 0.9, Palette.DarkTimber);
                        if (n % 13 == 5) TryStand(DetailKind.FlowerBed, At(water + 5.2), yaw, 3.6, 1.6, 0.55, Palette.Ashlar);
                        if (n % 23 == 14)
                        {
                            int color = Parasols[(int)(CityRandom.Id(here, 59) % (ulong)Parasols.Length)];
                            for (int k = 0; k < 3; k++)
                                TryStand(DetailKind.Terrace, At(water + 4.6) + tangent * (k * 2.4), face, 1.9, 1.4, 2.6, color);
                        }
                        if (n % 17 == 11) TryStand(DetailKind.LitterBin, At(water + 2.4), face, 0.55, 0.55, 0.95, Palette.HedgeGreen);
                    }
                }
            }

            static bool NearCrossing(List<Road> crossings, P2 p)
            {
                foreach (var road in crossings)
                {
                    double within = road.Class == RoadClass.Route ? PavementEdge + 2 : road.Width * 0.5 + 3.5;
                    for (int i = 0; i + 1 < road.Points.Count; i++)
                    {
                        var seg = new Segment { A = road.Points[i], B = road.Points[i + 1] };
                        if (Distance(p, seg) < within) return true;
                    }
                }
                return false;
            }

            // ------------------------------------------------------------ industrial yards

            void Yards()
            {
                foreach (var b in _city.Buildings)
                {
                    if (b.Landmark || (b.Family != Family.Warehouse && b.Family != Family.FreightShed && b.Family != Family.Factory)) continue;
                    var box = b.Footprint;
                    var front = box.AxisZ * -1;
                    var random = Random(box.Center, 43);
                    double width = Math.Min(8, box.Width * 0.45);
                    var at = box.Center + front * (box.Depth * 0.5 + 0.68) + box.AxisX * random.Range(-0.2, 0.2) * box.Width;
                    // Local -z is the dock's open edge, so it takes the building's own yaw.
                    if (TryStand(DetailKind.LoadingDock, at, box.Yaw, width, 1.3, 3.6, Palette.Ashlar) == null) continue;
                    for (double off = -width * 0.5; off <= width * 0.5 + 0.01; off += width / 2)
                        Lay(DetailKind.Paint, at + front * 3.4 + box.AxisX * off, box.Yaw, 0.15, 4.6, Palette.Butter);
                }

                foreach (var block in _city.Blocks)
                {
                    bool yard = block.Use == BlockUse.Yard || (block.Use == BlockUse.Buildings && block.District == DistrictType.Industrial);
                    if (!yard) continue;
                    var random = Random(Poly.Centroid(block.Outline), 47);
                    var outline = block.Outline;
                    double area = Poly.Area(outline);

                    for (int i = 0; i < outline.Count; i++)
                    {
                        P2 a = outline[i], b = outline[(i + 1) % outline.Count];
                        double length = P2.Distance(a, b);
                        if (length < 8) continue;
                        var dir = (b - a).Normalized;
                        var inward = Poly.InwardNormal(outline, i);
                        if (!OnSideRoad((a + b) * 0.5, 1.5)) continue;
                        int panels = (int)((length - 1) / 4);
                        for (int k = 0; k < panels; k++)
                        {
                            if ((k + i) % 6 == 4) continue;   // a gate
                            TryStand(DetailKind.Fence, a + dir * (2.5 + k * 4) + inward * 0.3, YawOf(dir) + 90, 3.9, 0.14, 1.9, Palette.Steel);
                        }
                    }

                    // Stock stands square to the block.
                    double yaw = YawOf(Poly.InwardNormal(outline, 0));
                    int share = Math.Max(1, (int)(area / 1400));
                    Scatter(block, ref random, DetailKind.Container, share, 6.1, 2.5, 2.6, -1, yaw);
                    Scatter(block, ref random, DetailKind.Pallets, share * 2, 1.4, 1.2, 1.2, Palette.Ochre, yaw);
                    Scatter(block, ref random, DetailKind.Barrels, share, 1.5, 1.5, 1.0, -1, yaw);
                    Scatter(block, ref random, DetailKind.PipeRack, Math.Max(1, share / 2), 6, 1.6, 2.4, Palette.Steel, yaw);
                }
            }

            void Scatter(Block block, ref CityRandom random, DetailKind kind, int want, double w, double d, double h, int color, double yaw)
            {
                double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                foreach (var p in block.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
                double inset = Math.Sqrt(w * w + d * d) * 0.5 + 0.8;
                for (int i = 0; i < want * 8 && want > 0; i++)
                {
                    var at = new P2(random.Range(x0, x1), random.Range(z0, z1));
                    int paint = color >= 0 ? color : random.Pick(Boxes);
                    double turn = yaw + (random.Chance(0.5) ? 90 : 0);
                    if (!Poly.Contains(block.Outline, at, -inset)) continue;
                    var spec = TryStand(kind, at, turn, w, d, h, paint);
                    if (spec == null) continue;
                    if (kind == DetailKind.Container && spec.Variant % 3 == 0) spec.H = (float)h * 2;   // stacked
                    want--;
                }
            }

            // ------------------------------------------------------------ other streets

            void SideFurniture()
            {
                foreach (var road in _city.Roads)
                {
                    if (road.Class == RoadClass.Route) continue;
                    var path = new Path2(road.Points);
                    double half = road.Width * 0.5;
                    foreach (double side in new[] { -1.0, 1.0 })
                        for (double s = 7; s < path.Length - 5;)
                        {
                            var line = path.At(s, out var dir);
                            var p = line + dir.Right * (side * (half + 0.36));
                            var random = Random(p, 53);
                            s += random.Range(9, 24);
                            if (OverRiver(p, 6)) continue;
                            var type = _plan.TypeAt(p);
                            double along = YawOf(dir) + 90, face = YawOf(dir) + (side > 0 ? 90 : -90);
                            double roll = random.Value();
                            switch (type)
                            {
                                case DistrictType.Historic:
                                case DistrictType.Waterfront:
                                    if (roll < 0.3) Bollards(path, s - 10, side * (half + 0.3), Palette.Charcoal);
                                    else if (roll < 0.45) TryStand(DetailKind.LitterBin, p, face, 0.5, 0.5, 0.95, Palette.HedgeGreen);
                                    break;
                                case DistrictType.Commercial:
                                case DistrictType.Business:
                                    if (roll < 0.2) Bollards(path, s - 10, side * (half + 0.3), Palette.Steel);
                                    else if (roll < 0.35) TryStand(DetailKind.BikeRack, p, along, 2.4, 0.5, 0.85, Palette.Steel);
                                    else if (roll < 0.45) TryStand(DetailKind.LitterBin, p, face, 0.5, 0.5, 0.95, Palette.DarkStone);
                                    else if (roll < 0.52) TryStand(DetailKind.UtilityBox, p, along, 1.0, 0.4, 1.15, Palette.Sage);
                                    else if (roll < 0.72) MeteredBay(line, dir, side, half);
                                    break;
                                case DistrictType.Residential:
                                case DistrictType.Suburban:
                                    if (roll < 0.18) TryStand(DetailKind.Recycling, p, along, 1.6, 0.5, 1.1, Palette.HedgeGreen);
                                    else if (roll < 0.26) TryStand(DetailKind.BikeRack, p, along, 2.0, 0.5, 0.85, Palette.Steel);
                                    else if (roll < 0.34) TryStand(DetailKind.UtilityBox, p, along, 0.9, 0.4, 1.15, Palette.Sage);
                                    // Pots by the doors, where the front is set back far enough.
                                    TryStand(DetailKind.PottedPlant, line + dir.Right * (side * (half + 2.0)), face, 0.5, 0.5, 1.0, Palette.ClayRoof);
                                    break;
                                default:
                                    if (roll < 0.15) TryStand(DetailKind.UtilityBox, p, along, 1.0, 0.4, 1.15, Palette.DarkStone);
                                    break;
                            }
                        }
                }
            }

            // A marked kerbside space, where the generator parks its cars, with the meter beside it.
            void MeteredBay(P2 line, P2 dir, double side, double half)
            {
                var at = line + dir.Right * (side * (half - 1.2));
                if (half < 4 || OnSideRoad(at + dir * 3, 0.5, RoadAt(line)) || OnSideRoad(at - dir * 3, 0.5, RoadAt(line))) return;
                if (TryStand(DetailKind.ParkingMeter, line + dir.Right * (side * (half + 0.36)) + dir * 2.2, YawOf(dir.Right * side), 0.3, 0.3, 1.35, Palette.DarkStone) == null) return;
                Line(at - dir.Right * (side * 1.12), dir, 5.3, 0.1);
                foreach (double end in new[] { -2.7, 2.7 }) Lay(DetailKind.Paint, at + dir * end, YawOf(dir), 2.1, 0.1, Palette.Cream);
            }

            Road RoadAt(P2 p)
            {
                foreach (var s in Near(p)) if (Distance(p, s) < 0.01) return s.Road;
                return null;
            }

            void Bollards(Path2 path, double from, double lateral, int color)
            {
                for (int k = 0; k < 4; k++)
                {
                    var p = path.At(from + k * 1.5, out var dir);
                    if (!OverRiver(p, 6)) TryStand(DetailKind.Bollard, p + dir.Right * lateral, 0, 0.22, 0.22, 0.95, color);
                }
            }
        }
    }
}
