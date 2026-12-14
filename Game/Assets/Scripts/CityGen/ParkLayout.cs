using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    // The shared machinery of a park design: what is taken, where the gates are, and how things are placed.
    public static partial class Parks
    {
        sealed class Patch { public List<P2> Outline; public float Y; public int Color, Surf; }
        sealed class Way { public List<P2> Points; public double Width; public int Color, Surf; public float Y; }
        sealed class Pond { public List<P2> Outline; public bool Formal; }
        readonly struct Entrance
        {
            public readonly P2 At, In; public readonly bool Route;
            public Entrance(P2 at, P2 inward, bool route) { At = at; In = inward; Route = route; }
        }

        sealed class Design
        {
            public CityPlan City;
            public LandUseZone Zone;
            public int Name, Seed, Detail;
            public Path2 Street;
            public readonly List<SiteItem> Items = new List<SiteItem>();
            public readonly List<Patch> Patches = new List<Patch>();
            public readonly List<Way> Ways = new List<Way>();
            public readonly List<Pond> Waters = new List<Pond>();
            /// <summary>Ground taken by something that stands there.</summary>
            public readonly List<OBB> Solids = new List<OBB>();
            /// <summary>Lawns that stay open.</summary>
            public readonly List<(P2 c, double rx, double rz)> Open = new List<(P2, double, double)>();
            public readonly List<OBB> Landmarks = new List<OBB>();
            public readonly List<P2> Trunks = new List<P2>();
            public List<Entrance> Gates;

            // -------------------------------------------------------- what is free

            public bool Within(P2 p, double r) => Zone.Contains(p, -r) && Street.Distance(p) >= CityGenerator.RouteClear + r * 0.5;

            public bool Wet(P2 p, double r)
            {
                foreach (var pond in Waters)
                {
                    if (Inside(pond.Outline, p)) return true;
                    if (r <= 0) continue;
                    for (int i = 0; i < pond.Outline.Count; i++)
                        if (SegmentDistance(p, pond.Outline[i], pond.Outline[(i + 1) % pond.Outline.Count]) < r) return true;
                }
                return false;
            }

            public bool OnLandmark(P2 p, double r)
            {
                foreach (var box in Landmarks) if (InBox(box, p, r)) return true;
                return false;
            }

            public bool OnSolid(P2 p, double r)
            {
                foreach (var box in Solids) if (InBox(box, p, r)) return true;
                return false;
            }

            public bool OnWay(P2 p, double r)
            {
                foreach (var way in Ways)
                {
                    double reach = way.Width * 0.5 + r;
                    var q = way.Points;
                    for (int i = 0; i + 1 < q.Count; i++)
                    {
                        if (Math.Abs(q[i].X - p.X) > reach + 4 || Math.Abs(q[i].Z - p.Z) > reach + 4) continue;
                        if (SegmentDistance(p, q[i], q[i + 1]) < reach) return true;
                    }
                }
                return false;
            }

            public bool Free(P2 p, double r, double wayGap = 0.3) =>
                Within(p, r) && !Wet(p, r) && !OnLandmark(p, r) && !OnSolid(p, r) && !OnWay(p, r + wayGap);

            // -------------------------------------------------------- adding things

            public SiteItem Add(int kind, P2 at, double yaw = 0, double w = 0, double d = 0, double h = 0, int color = 0, P2[] points = null)
            {
                var item = new SiteItem
                {
                    Kind = kind, At = at, Yaw = yaw, Y = LawnY, W = w, D = d, H = h, Color = color, Points = points,
                    Variant = CityRandom.Id(at, kind * 131 + color)
                };
                Items.Add(item);
                return item;
            }

            /// <summary>An item that takes a w x d piece of ground.</summary>
            public SiteItem Solid(int kind, P2 at, double yaw, double w, double d, double h = 0, int color = 0)
            {
                Solids.Add(new OBB(at, w, d, yaw));
                return Add(kind, at, yaw, w, d, h, color);
            }

            public void Flat(List<P2> outline, float y, int color, int surface) =>
                Patches.Add(new Patch { Outline = outline, Y = y, Color = color, Surf = surface });

            public void Box(double x, double z, double w, double d, float y, int color, int surface) =>
                Flat(Poly.Rect(x - w * 0.5, z - d * 0.5, x + w * 0.5, z + d * 0.5), y, color, surface);

            public Way Walk(double width, int color, float y, params P2[] control)
            {
                var way = new Way { Points = Smooth(control), Width = width, Color = color, Surf = Surface.Stone, Y = y };
                Ways.Add(way);
                return way;
            }

            public Way Loop(double width, int color, float y, params P2[] control)
            {
                var way = new Way { Points = Smooth(control, true), Width = width, Color = color, Surf = Surface.Stone, Y = y };
                Ways.Add(way);
                return way;
            }

            public void Water(bool formal, params P2[] control)
            {
                var ring = Smooth(control, true, 3.0);
                ring.RemoveAt(ring.Count - 1);
                Waters.Add(new Pond { Outline = ring, Formal = formal });
            }

            /// <summary>The entrance on a side nearest to a wanted place; the wanted place itself when the side has none.</summary>
            public Entrance Gate(P2 want, double within = 60)
            {
                int best = -1; double near = within;
                for (int i = 0; i < Gates.Count; i++)
                {
                    double d = P2.Distance(Gates[i].At, want);
                    if (d < near) { near = d; best = i; }
                }
                if (best >= 0) return Gates[best];
                var made = OnEdge(want);
                Gates.Add(made);
                return made;
            }

            Entrance OnEdge(P2 p)
            {
                var o = Zone.Outline;
                double near = double.MaxValue; var at = p; var inward = new P2(0, 1);
                for (int i = 0; i < o.Count; i++)
                {
                    P2 a = o[i], ab = o[(i + 1) % o.Count] - a;
                    double t = Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / Math.Max(1e-9, P2.Dot(ab, ab))));
                    var c = a + ab * t; double d = P2.Distance(p, c);
                    if (d < near) { near = d; at = c; inward = Poly.InwardNormal(o, i); }
                }
                return new Entrance(at, inward, Street.Distance(at) < CityGenerator.RouteClear + 4);
            }

            // -------------------------------------------------------- finishing

            /// <summary>Joins every entrance that no path reaches yet to the nearest one, keeping off water and buildings.</summary>
            public void Connect(double width, int color)
            {
                int main = Ways.Count;
                foreach (var gate in Gates)
                {
                    var inner = gate.At + gate.In * 5;
                    var near = new List<(double d, P2 p)>();
                    bool reached = false;
                    for (int w = 0; w < main && !reached; w++)
                        foreach (var p in Ways[w].Points)
                        {
                            double d = P2.Distance(inner, p);
                            if (P2.Distance(gate.At, p) < 5) { reached = true; break; }
                            near.Add((d, p));
                        }
                    if (reached) continue;
                    near.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.p.X != b.p.X ? a.p.X.CompareTo(b.p.X) : a.p.Z.CompareTo(b.p.Z));
                    foreach (var (d, target) in near)
                    {
                        var path = new List<P2> { gate.At, inner };
                        if (d > 16) path.Add((inner + target) * 0.5 + gate.In * 3);
                        path.Add(target);
                        var smooth = Smooth(path);
                        bool clear = true;
                        for (int i = 1; i < smooth.Count && clear; i++)
                        {
                            var p = smooth[i];
                            clear = !Wet(p, width) && !OnLandmark(p, width) && !OnSolid(p, width * 0.5) && Zone.Contains(p, -width * 0.4);
                        }
                        if (!clear) continue;
                        Ways.Add(new Way { Points = smooth, Width = width, Color = color, Surf = Surface.Stone, Y = PathY });
                        break;
                    }
                }
            }

            /// <summary>Gate pillars at every entrance, a name arch on the main ones and a board where the bus passes.</summary>
            public void Gateways(bool arches)
            {
                var main = new List<P2>();
                foreach (var gate in Gates)
                {
                    bool big = arches && (gate.Route || P2.Distance(gate.At, Poly.Centroid(Zone.Outline)) > 60);
                    foreach (var other in main) if (P2.Distance(other, gate.At) < 80) big = false;
                    if (big) main.Add(gate.At);
                    double width = big ? 7.5 : 4.6;
                    var at = gate.At + gate.In * 1.4;
                    double yaw = Heading(gate.In);
                    var side = gate.In.Right;
                    if (!Within(at + side * (width * 0.5), 0.4) || !Within(at - side * (width * 0.5), 0.4)) at = gate.At + gate.In * 3.5;
                    if (!Within(at, 0.5) || OnLandmark(at, width * 0.5)) continue;
                    var item = Add(Parks.Gate, at, yaw, width, 1, 0, big ? 1 : 0);
                    item.H = Name;
                    Solids.Add(new OBB(at, width + 1.6, 2, yaw));
                    if (!gate.Route) continue;
                    foreach (var s in new[] { 1.0, -1.0 })
                    {
                        var board = gate.At + gate.In * 3.2 + side * (s * (width * 0.5 + 2.4));
                        if (!Free(board, 1.0)) continue;
                        Solid(InfoBoard, board, yaw, 2.2, 0.4).H = Name;
                        break;
                    }
                }
            }

            /// <summary>A low fence around the whole park, open at the entrances.</summary>
            public void Enclose(double inset, int color)
            {
                var o = Zone.Outline;
                for (int i = 0; i < o.Count; i++)
                {
                    P2 a = o[i], b = o[(i + 1) % o.Count];
                    var n = Poly.InwardNormal(o, i);
                    double length = P2.Distance(a, b);
                    if (length < 1) continue;
                    var run = new List<P2>();
                    int steps = (int)Math.Ceiling(length / 4.0);
                    for (int k = 0; k <= steps; k++)
                    {
                        var p = a + (b - a) * ((double)k / steps) + n * inset;
                        bool open = !Zone.Contains(p, -inset * 0.5) || OnLandmark(p, 0.5);
                        foreach (var gate in Gates) open |= P2.Distance(gate.At, p) < 5.2;
                        if (!open) run.Add(p);
                        if ((open || k == steps || run.Count > 10) && run.Count > 0)
                        {
                            if (run.Count > 1) Add(Fence, run[run.Count / 2], 0, 0, 0, 1.05, color, run.ToArray());
                            var last = run[run.Count - 1];
                            run.Clear();
                            if (!open) run.Add(last);
                        }
                    }
                }
            }

            /// <summary>Lamps (alternating) and benches beside a path.</summary>
            public void Furnish(Way way, double lampEvery, double benchEvery)
            {
                var path = new Path2(way.Points);
                if (lampEvery > 0)
                {
                    int n = 0;
                    for (double s = lampEvery * 0.4; s < path.Length; s += lampEvery, n++)
                    {
                        var p = path.At(s, out var dir);
                        var at = p + dir.Right * ((way.Width * 0.5 + 0.7) * (n % 2 == 0 ? 1 : -1));
                        if (!Free(at, 0.35, 0.1) || Crowded(at, Parks.Lamp, 9)) continue;
                        Add(Parks.Lamp, at, 0, 0, 0, 3.6);
                        Solids.Add(new OBB(at, 0.6, 0.6, 0));
                    }
                }
                if (benchEvery > 0)
                {
                    int n = 1;
                    for (double s = benchEvery * 0.75; s < path.Length - 3; s += benchEvery, n++)
                    {
                        var p = path.At(s, out var dir);
                        var out_ = dir.Right * (n % 2 == 0 ? 1 : -1);
                        var at = p + out_ * (way.Width * 0.5 + 0.9);
                        if (!Free(at, 0.8, 0.05) || Crowded(at, Bench, 7)) continue;
                        Solid(Bench, at, Heading(out_), 1.8, 0.8);
                    }
                }
            }

            public bool Crowded(P2 p, int kind, double gap)
            {
                foreach (var item in Items) if (item.Kind == kind && P2.Distance(item.At, p) < gap) return true;
                return false;
            }

            // -------------------------------------------------------- planting

            bool RoomFor(P2 p, int species)
            {
                double reach = species == Poplar ? 1.6 : species == Conifer ? 2.2 : species == Willow ? 3.0 : 2.6;
                if (!Within(p, reach) || Wet(p, 1.2) || OnLandmark(p, reach + 1) || OnSolid(p, 1.6) || OnWay(p, 1.1)) return false;
                foreach (var t in Trunks) if (P2.Distance(t, p) < 4.2) return false;
                foreach (var prop in City.Props) if (P2.Distance(prop.At, p) < 3) return false;
                return true;
            }

            bool Meadowed(P2 p)
            {
                foreach (var (c, rx, rz) in Open)
                {
                    double x = (p.X - c.X) / (rx + 2), z = (p.Z - c.Z) / (rz + 2);
                    if (x * x + z * z < 1) return true;
                }
                return false;
            }

            SiteItem AddCluster(List<P2> trunks, int species)
            {
                double x = 0, z = 0;
                foreach (var t in trunks) { x += t.X; z += t.Z; }
                return Add(TreeCluster, new P2(x / trunks.Count, z / trunks.Count), 0, 0, 0, 0, species, trunks.ToArray());
            }

            /// <summary>A group of up to <paramref name="want"/> trees around a place.</summary>
            public void Grove(P2 centre, double radius, int want, int species, bool overOpen = false)
            {
                var random = new CityRandom(Detail, CityStream.Vegetation, CityRandom.Id(centre, 501 + species));
                var trunks = new List<P2>();
                for (int i = 0; i < want * 8 && trunks.Count < want; i++)
                {
                    double a = random.Range(0, Math.PI * 2), r = radius * Math.Sqrt(random.Value());
                    var p = centre + new P2(Math.Cos(a), Math.Sin(a)) * r;
                    if (!RoomFor(p, species) || (!overOpen && Meadowed(p))) continue;
                    trunks.Add(p); Trunks.Add(p);
                }
                if (trunks.Count > 0) AddCluster(trunks, species);
            }

            /// <summary>Two rows of one species along a path, in pieces short enough to stream.</summary>
            public void Avenue(Way way, double spacing, double offset, int species)
            {
                var path = new Path2(way.Points);
                foreach (int side in new[] { -1, 1 })
                {
                    var trunks = new List<P2>();
                    for (double s = 5; s < path.Length - 3; s += spacing)
                    {
                        var p = path.At(s, out var dir) + dir.Right * (side * offset);
                        if (RoomFor(p, species)) { trunks.Add(p); Trunks.Add(p); }
                        if (trunks.Count >= 5) { AddCluster(trunks, species); trunks.Clear(); }
                    }
                    if (trunks.Count > 0) AddCluster(trunks, species);
                }
            }

            /// <summary>Loose clusters over everything that is not open lawn: jittered cells, so never rows.</summary>
            public void Woodland(double cell, double share, int smallest, int largest, int[] mix)
            {
                double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                foreach (var p in Zone.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
                for (double x = x0; x < x1; x += cell)
                    for (double z = z0; z < z1; z += cell)
                    {
                        var random = new CityRandom(Detail, CityStream.Vegetation, CityRandom.Id(new P2(x, z), 77));
                        var centre = new P2(x + random.Range(0, cell), z + random.Range(0, cell));
                        if (!random.Chance(share)) continue;
                        Grove(centre, cell * 0.38, random.Int(smallest, largest), mix[random.Int(0, mix.Length - 1)]);
                    }
            }

            /// <summary>Scattered small things (flowers, reeds, shrubs, rocks) in a disc.</summary>
            public void Scatter(int kind, P2 centre, double rx, double rz, int want, int color, bool overWays = false)
            {
                var random = new CityRandom(Detail, CityStream.Vegetation, CityRandom.Id(centre, 900 + kind * 37 + color));
                var points = new List<P2>();
                for (int i = 0; i < want * 4 && points.Count < want; i++)
                {
                    double a = random.Range(0, Math.PI * 2), r = Math.Sqrt(random.Value());
                    var p = centre + new P2(Math.Cos(a) * r * rx, Math.Sin(a) * r * rz);
                    if (!Within(p, 0.6) || Wet(p, 0) || OnLandmark(p, 1) || (!overWays && OnWay(p, 0.3))) continue;
                    if (kind == Shrubs && OnSolid(p, 0.8)) continue;
                    points.Add(p);
                }
                if (points.Count > 0) Add(kind, centre, 0, rx, rz, 0, color, points.ToArray());
            }

            /// <summary>Reeds in tufts along parts of a lake's bank.</summary>
            public void Reedbank(Pond pond, int every, int tufts)
            {
                var random = new CityRandom(Detail, CityStream.Vegetation, CityRandom.Id(pond.Outline[0], 313));
                for (int i = 0; i < pond.Outline.Count; i += every)
                {
                    var at = pond.Outline[i];
                    if (OnWay(at, 2) || OnSolid(at, 1)) continue;
                    var points = new P2[tufts];
                    for (int k = 0; k < tufts; k++) points[k] = at + new P2(random.Range(-1.6, 1.6), random.Range(-1.6, 1.6));
                    Add(Reeds, at, 0, 0, 0, 0, 0, points);
                }
            }
        }

        static double Heading(P2 forward) => Math.Atan2(forward.X, forward.Z) * 180 / Math.PI;

        static bool InBox(in OBB box, P2 p, double r)
        {
            var d = p - box.Center;
            return Math.Abs(P2.Dot(d, box.AxisX)) < box.Width * 0.5 + r && Math.Abs(P2.Dot(d, box.AxisZ)) < box.Depth * 0.5 + r;
        }

        /// <summary>Where the surrounding streets run up to a zone, which is where its paths begin.</summary>
        static List<Entrance> Entrances(Design design)
        {
            var found = new List<Entrance>();
            var o = design.Zone.Outline;
            foreach (var road in design.City.Roads)
            {
                if (road.Class == RoadClass.Route || road.Points.Count < 2) continue;
                foreach (bool start in new[] { true, false })
                {
                    var end = road.Points[start ? 0 : road.Points.Count - 1];
                    var heading = (end - road.Points[start ? 1 : road.Points.Count - 2]).Normalized;
                    for (int i = 0; i < o.Count; i++)
                    {
                        P2 a = o[i], ab = o[(i + 1) % o.Count] - a;
                        var n = Poly.InwardNormal(o, i);
                        double length = ab.Length;
                        double t = P2.Dot(end - a, ab) / Math.Max(1e-9, length * length);
                        if (t * length < 5 || (1 - t) * length < 5 || P2.Dot(heading, n) < 0.75) continue;
                        double outside = -P2.Dot(end - a, n);
                        if (outside < -0.5 || outside > 22) continue;
                        var at = a + ab * t;
                        bool taken = design.OnLandmark(at + n * 3, 4);
                        foreach (var other in found) taken |= P2.Distance(other.At, at) < 26;
                        if (!taken) found.Add(new Entrance(at, n, design.Street.Distance(at) < CityGenerator.RouteClear + 4));
                    }
                }
            }
            return found;
        }

        static List<Design> Layout(CityPlan city)
        {
            var designs = new List<Design>();
            var config = city.Manifest.Config;
            var street = new Path2(city.Roads[0].Points);
            foreach (var zone in city.Zones)
            {
                if (!zone.IsPark) continue;
                var design = new Design
                {
                    City = city, Zone = zone, Seed = config.Seed, Street = street,
                    Detail = config.DetailSeed != 0 ? config.DetailSeed : config.Seed
                };
                var centre = Poly.Centroid(zone.Outline);
                foreach (var b in city.Buildings)
                    if (b.Landmark && P2.Distance(b.Footprint.Center, centre) < 400) design.Landmarks.Add(b.Footprint.Grow(3.5));
                design.Gates = Entrances(design);
                switch (zone.Kind)
                {
                    case ZoneKind.CentralPark: design.Name = 0; Central(design); break;
                    case ZoneKind.RiversidePark:
                        design.Name = zone.Name == "Vrbové louky" ? 2 : 1;
                        if (design.Name == 2) Louky(design); else Nabrezi(design);
                        break;
                    case ZoneKind.BotanicalGarden: design.Name = 3; Botanic(design); break;
                    case ZoneKind.SportsPark: design.Name = 4; Sports(design); break;
                    default:
                        design.Name = zone.Name == "Severní park" ? 6 : zone.Name == "Park Na Výsluní" ? 7 : 5;
                        Neighbourhood(design);
                        break;
                }
                designs.Add(design);
            }
            return designs;
        }
    }
}
