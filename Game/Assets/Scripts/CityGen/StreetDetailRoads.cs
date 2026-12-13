using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public static partial class StreetDetail
    {
        sealed partial class Planner
        {
            P2 OnRoute(double s, double lateral, out P2 dir)
            {
                var p = _street.At(s, out dir);
                return p + dir.Right * lateral;
            }

            bool NearStop(double s, double within)
            {
                foreach (var stop in _stopS) if (Math.Abs(s - stop) < within) return true;
                return false;
            }

            // ------------------------------------------------------------ bus stops

            void StopBay(double s)
            {
                for (double t = s - 10; t < s + 7; t += 2)
                {
                    var kerb = OnRoute(t + 0.95, 3.5, out var dir);
                    Line(kerb, dir, 1.9, 0.14, Palette.Butter);
                    var inner = OnRoute(t + 0.6, 0.38, out dir);
                    Line(inner, dir, 1.2, 0.14, Palette.Butter);
                }
                foreach (double end in new[] { s - 10.4, s + 7.3 })
                {
                    var at = OnRoute(end, 1.95, out var dir);
                    Lay(DetailKind.Paint, at, YawOf(dir), 3.0, 0.18, Palette.Butter);
                }
                Lettering(s - 8, 1.95);
            }

            // "BUS", read by the driver coming up the lane. Strokes on a 3 x 5 grid; uprights full, bars between them.
            void Lettering(double s, double lateral)
            {
                const double cell = 0.22, tall = 0.42, gap = 0.3;
                var letters = new[]
                {
                    new[] { "##.", "#.#", "##.", "#.#", "##." },
                    new[] { "#.#", "#.#", "#.#", "#.#", "###" },
                    new[] { "###", "#..", "###", "..#", "###" },
                };
                for (int n = 0; n < letters.Length; n++)
                {
                    double left = lateral - (3 * 3 * cell + 2 * gap) * 0.5 + n * (3 * cell + gap);
                    for (int row = 0; row < 5; row++)
                    {
                        var line = letters[n][row];
                        for (int col = 0; col < 3; col++)
                        {
                            if (line[col] != '#') continue;
                            int to = col;
                            while (to + 1 < 3 && line[to + 1] == '#') to++;
                            var at = OnRoute(s + (4 - row) * tall, left + (col + to + 1) * 0.5 * cell, out var dir);
                            Lay(DetailKind.Paint, at, YawOf(dir), (to - col + 1) * cell - 0.01, tall - 0.01, Palette.Butter);
                            col = to;
                        }
                    }
                }
            }

            // ------------------------------------------------------------ junctions with the route

            List<Junction> FindRouteJunctions()
            {
                var found = new List<Junction>();
                foreach (var seg in _segments)
                {
                    var points = _street.Points;
                    double s = 0;
                    for (int i = 0; i + 1 < points.Count; i++)
                    {
                        P2 a = points[i], b = points[i + 1];
                        double length = P2.Distance(a, b);
                        if (Intersect(a, b, seg.A, seg.B, out var at))
                        {
                            var dir = (b - a).Normalized;
                            var cross = (seg.B - seg.A).Normalized;
                            double here = s + P2.Distance(a, at);
                            if (Math.Abs(P2.Dot(dir, cross)) < 0.6 && InTown(at) && !found.Exists(j => Math.Abs(j.S - here) < 7))
                            {
                                var right = dir.Right;
                                found.Add(new Junction
                                {
                                    S = here, At = at, Road = seg.Road, Half = seg.Half, Cross = P2.Dot(cross, right) >= 0 ? cross : cross * -1,
                                    Right = Distance(at + right * 8, seg) < 3, Left = Distance(at - right * 8, seg) < 3
                                });
                            }
                        }
                        s += length;
                    }
                }
                found.Sort((x, y) => x.S.CompareTo(y.S));
                return found;
            }

            static bool Intersect(P2 a, P2 b, P2 c, P2 d, out P2 at)
            {
                at = default;
                P2 r = b - a, s = d - c;
                double den = r.X * s.Z - r.Z * s.X;
                if (Math.Abs(den) < 1e-9) return false;
                double t = ((c.X - a.X) * s.Z - (c.Z - a.Z) * s.X) / den, u = ((c.X - a.X) * r.Z - (c.Z - a.Z) * r.X) / den;
                if (t < 0 || t >= 1 || u < 0 || u > 1) return false;
                at = a + r * t;
                return true;
            }

            void RouteJunctions()
            {
                foreach (var j in FindRouteJunctions())
                {
                    bool big = j.Road.Width >= 10;
                    var random = Random(j.At, 11);
                    // Side street mouths: give way at the route's edge, then the crossing that carries the pavement over.
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        if (side > 0 ? !j.Right : !j.Left) continue;
                        _street.At(j.S, out var dir);
                        var outward = j.Cross * side;
                        double slant = Math.Max(0.6, Math.Abs(P2.Dot(outward, dir.Right)));
                        var mouth = j.At + outward * (6.3 / slant);
                        Zebra(mouth, outward, j.Road.Width, 2.2);
                        Bar(j.At + outward * (4.35 / slant), outward * -1, 0.25, j.Half - 0.3, true);
                        foreach (double edge in new[] { -1.0, 1.0 })
                        {
                            var pad = mouth + dir * (edge * (j.Half + 0.9));
                            Lay(DetailKind.Tactile, pad, YawOf(outward), 1.2, 1.6, Palette.Ashlar);
                        }
                        if (big && !NearStop(j.S, 24))
                            Arrow(j.At + outward * (j.Half + 16) + outward.Right * -(j.Half * 0.5), outward * -1, 1);
                    }
                    if (OverRiver(j.At, 14)) continue;

                    // Crossings over the route itself: both sides of a big junction, one side of the others.
                    int only = big ? 0 : random.Chance(0.5) ? -1 : 1;
                    foreach (int end in new[] { -1, 1 })
                    {
                        if (!big && end != only) continue;
                        double s = j.S + end * (j.Half + 3.4);
                        if (NearStop(s, 13)) continue;
                        var centre = OnRoute(s, 0, out var dir);
                        Zebra(centre, dir, 2 * RouteHalf, 3.0);
                        foreach (double side in new[] { -1.0, 1.0 })
                        {
                            Lay(DetailKind.Tactile, centre + dir.Right * (side * 4.4), YawOf(dir), 0.9, 2.6, Palette.Ashlar);
                            if (big)
                                TryStand(DetailKind.PedestrianLight, OnRoute(s + end * 2.1, side * 4.35, out var pd), YawOf(pd.Right * side), 0.4, 0.4, 2.9, Palette.Charcoal);
                        }
                        // Approaching traffic: northbound in the right lane meets the near (-1) end, oncoming the far one.
                        double lane = -end;
                        var travel = dir * lane;
                        var bar = OnRoute(s + end * 2.2, 0, out _);
                        Bar(bar, travel, 0.18, RouteHalf - 0.2, !big);
                        if (!big) continue;
                        if (!NearStop(s + end * 13, 14))
                            Arrow(OnRoute(s + end * 11, lane * 1.95, out _), travel, random.Chance(0.5) ? 1 : 2);
                        foreach (double shift in new[] { 2.6, 3.6, 1.4, 5.0 })
                        {
                            var pole = OnRoute(s + end * shift, lane * 4.4, out var d);
                            if (TryStand(DetailKind.TrafficLight, pole, YawOf(d * lane), 0.45, 0.45, 4.6, Palette.Charcoal) != null) break;
                        }
                        // Rails keep people from stepping out short of the crossing.
                        for (double t = s + end * 6.5; Math.Abs(t - s) < 14; t += end * 2.4)
                        {
                            var rail = OnRoute(t, lane * 4.1, out var d);
                            TryStand(DetailKind.GuardRail, rail, YawOf(d) + 90, 2.2, 0.12, 1.05, Palette.Steel);
                        }
                    }
                }
            }

            // ------------------------------------------------------------ junctions between other streets

            void SideJunctions()
            {
                var seen = new List<P2>();
                for (int a = 0; a < _segments.Count; a++)
                {
                    var one = _segments[a];
                    for (int b = a + 1; b < _segments.Count; b++)
                    {
                        var two = _segments[b];
                        if (one.Road == two.Road || !Intersect(one.A, one.B, two.A, two.B, out var at)) continue;
                        P2 u = (one.B - one.A).Normalized, v = (two.B - two.A).Normalized;
                        if (Math.Abs(P2.Dot(u, v)) > 0.7 || !InTown(at) || InRail(at) || OverRiver(at, 6)) continue;
                        if (FromRoute(at, out _, out _, out _) < 18 || seen.Exists(p => P2.Distance(p, at) < 12)) continue;
                        seen.Add(at);
                        bool big = one.Road.Width >= 10 && two.Road.Width >= 10;
                        var random = Random(at, 13);
                        // The narrower road gives way.
                        Arms(at, one, u, two.Half, big, one.Half <= two.Half, ref random);
                        Arms(at, two, v, one.Half, big, two.Half < one.Half, ref random);
                    }
                }
            }

            void Arms(P2 at, in Segment road, P2 dir, double otherHalf, bool big, bool yields, ref CityRandom random)
            {
                foreach (double way in new[] { -1.0, 1.0 })
                {
                    var arm = dir * way;
                    var mouth = at + arm * (otherHalf + 2.2);
                    bool exists = false;
                    foreach (var s in Near(mouth)) if (s.Road == road.Road && Distance(at + arm * (otherHalf + 8), s) < 1) { exists = true; break; }
                    if (!exists || OnSideRoad(mouth, 1, road.Road)) continue;
                    var travel = arm * -1;
                    bool crossing = big || (yields && random.Chance(0.3));
                    if (crossing) Zebra(mouth, travel, road.Half * 2, 2.6);
                    double back = crossing ? 4.3 : 0.7;
                    if (big || yields) Bar(at + arm * (otherHalf + back), travel, 0.2, road.Half - 0.3, !big);
                    if (!big) continue;
                    if (random.Chance(0.6)) Arrow(at + arm * (otherHalf + 14) + travel.Right * (road.Half * 0.5), travel, random.Int(0, 2));
                    var corner = at + arm * (otherHalf + 0.38) + travel.Right * (road.Half + 0.38);
                    TryStand(DetailKind.TrafficLight, corner, YawOf(travel), 0.45, 0.45, 4.6, Palette.Charcoal);
                }
            }

            // ------------------------------------------------------------ parked cars

            void ParkingBays()
            {
                foreach (var car in _city.Props)
                {
                    if (car.Kind != PropKind.Car) continue;
                    double r = car.Yaw * Math.PI / 180;
                    var dir = new P2(Math.Sin(r), Math.Cos(r));
                    var right = dir.Right;
                    Line(car.At - right * 1.12, dir, 5.3, 0.1);
                    foreach (double end in new[] { -2.7, 2.7 })
                        Lay(DetailKind.Paint, car.At + dir * end - right * 0.02, YawOf(dir), 2.1, 0.1, Palette.Cream);

                    var type = _plan.TypeAt(car.At);
                    if (type != DistrictType.Commercial && type != DistrictType.Business && type != DistrictType.Historic) continue;
                    var random = Random(car.At, 17);
                    if (random.Chance(0.55))
                        TryStand(DetailKind.ParkingMeter, car.At + right * 1.58 + dir * random.Range(1.5, 2.8), YawOf(right), 0.3, 0.3, 1.35, Palette.DarkStone);
                }
            }

            // ------------------------------------------------------------ covers, gullies and repairs

            void RoadWear()
            {
                for (double s = 7; s < _street.Length - 4; s += 27)
                {
                    var random = Random(OnRoute(s, 0, out _), 19);
                    foreach (double side in new[] { -1.0, 1.0 })
                        Lay(DetailKind.Drain, OnRoute(s + side * 4, side * 3.57, out var d), YawOf(d), 0.36, 0.7, Palette.Charcoal, false, 0.006f);
                    var cover = OnRoute(s + random.Range(3, 20), (random.Chance(0.5) ? 1 : -1) * random.Range(0.8, 2.6), out var dir);
                    Lay(DetailKind.Manhole, cover, random.Range(0, 90), 0.72, 0.72, Palette.DarkStone, false, 0.006f);
                    if (random.Chance(0.5))
                    {
                        var patch = OnRoute(s + random.Range(0, 24), (random.Chance(0.5) ? 1 : -1) * random.Range(1.3, 2.6), out dir);
                        Lay(DetailKind.Patch, patch, YawOf(dir), random.Range(0.9, 1.9), random.Range(1.4, 4), Palette.Charcoal, false, 0.004f);
                    }
                }
                foreach (var road in _city.Roads)
                {
                    if (road.Class == RoadClass.Route) continue;
                    var path = new Path2(road.Points);
                    double half = road.Width * 0.5;
                    for (double s = 9; s < path.Length - 6; s += 38)
                    {
                        var at = path.At(s, out var dir);
                        if (OverRiver(at, 6) || FromRoute(at, out _, out _, out _) < PavementEdge + 3) continue;
                        var random = Random(at, 23);
                        double side = random.Chance(0.5) ? 1 : -1;
                        Lay(DetailKind.Drain, at + dir.Right * (side * (half - 0.25)), YawOf(dir), 0.34, 0.65, Palette.Charcoal, false, 0.006f);
                        Lay(DetailKind.Manhole, path.At(s + random.Range(5, 25), out dir) + dir.Right * random.Range(0.7, half - 1),
                            random.Range(0, 90), 0.68, 0.68, Palette.DarkStone, false, 0.006f);
                        if (random.Chance(0.3))
                            Lay(DetailKind.Patch, path.At(s + random.Range(8, 30), out dir) - dir.Right * random.Range(1.2, half - 1.2),
                                YawOf(dir), random.Range(1, 2), random.Range(1.5, 4.5), Palette.Charcoal, false, 0.004f);
                    }
                }
            }
        }
    }
}
