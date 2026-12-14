using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum SteadingKind { Farm, Allotments, Orchard }

    /// <summary>A worked plot outside the city: a rectangle along the world axes and the lane that leads to it.</summary>
    public sealed class Steading
    {
        public SteadingKind Kind;
        public P2 At;
        public double HalfX, HalfZ;
        public int Turn;                              // quarter turns; a farm's yard opens toward its lane
        public readonly List<P2> Lane = new List<P2>();

        public bool Holds(double x, double z, double margin) => Math.Abs(x - At.X) < HalfX + margin && Math.Abs(z - At.Z) < HalfZ + margin;
    }

    /// <summary>
    /// What people have made of the country around the city: the colours of the ground, field rows, farmsteads with
    /// barns, garden plots, orchards, the lanes to them and the clumps of wood beyond the last forest patch. Pure
    /// functions of the masterplan; the meshes built from it are always drawn, so it all shows from any distance.
    /// </summary>
    public static class Countryside
    {
        const double LaneWidth = 3.4;

        // ------------------------------------------------------------ the ground

        /// <summary>Whether the ground at a place is ploughland or pasture cut into fields.</summary>
        public static bool Farmland(in LandBounds b, double x, double z)
        {
            double d = b.Outside(x, z);
            if (d < 30 + 70 * Landscape.Noise(x / 75.0, z / 75.0, 160) || d > 760) return false;
            if (Math.Abs(z - Masterplan.RiverZ(x)) < b.RiverHalf + 70 || Landscape.Cover(b, x, z) > 0.2) return false;
            // A clearing inside the woods is grass, not a ploughed field.
            return d <= 90 || !(Landscape.Cover(b, x - 60, z) > 0.4 || Landscape.Cover(b, x + 60, z) > 0.4
                                || Landscape.Cover(b, x, z - 60) > 0.4 || Landscape.Cover(b, x, z + 60) > 0.4);
        }

        /// <summary>
        /// Colour of open country: dark under the woods so they read as forest from far off, blocks of fields and meadows
        /// between them and the city, rough grass along its edge, bare rock on the steep and high, snow on top.
        /// </summary>
        public static int GroundColor(in LandBounds b, double x, double z, float height, float normalY, out int surface)
        {
            double patch = Landscape.Fbm(x / 260.0, z / 260.0, 61), grain = Landscape.Noise(x / 47.0, z / 47.0, 63);
            surface = Surface.Matte;
            if (height > 390 + 110 * grain && normalY > 0.5f) return Palette.Cream;
            if (normalY < 0.55f || height > 250 + 90 * patch)
                return height > 230 ? (grain > 0.45 ? Palette.SlateRoof : Palette.DarkStone) : (grain > 0.6 ? Palette.Ashlar : Palette.DarkStone);
            surface = Surface.Vegetation;

            double d = b.Outside(x, z);
            // The same cover far beyond the forest patches, where the woods are colour alone.
            double cover = Landscape.Cover(b, x, z);
            if (cover > 0.55) return d > 160 ? Palette.ForestDark : Palette.HedgeGreen;
            if (cover > 0.2) return grain > 0.5 ? Palette.HillGrass : Palette.HedgeGreen;
            if (normalY >= 0.9f && Farmland(b, x, z)) return Landscape.FieldColor(Landscape.Parcel(x, z, out _, out _, out _, out _));
            if (d < 90)
            {
                // Waste ground and grass tufts where the town peters out.
                double rough = Landscape.Noise(x / 38.0, z / 38.0, 161);
                return rough > 0.66 ? Palette.Sage : rough > 0.42 ? Palette.Meadow : Palette.HillGrass;
            }
            return patch > 0.54 ? Palette.HedgeGreen : grain > 0.58 || height > 40f ? Palette.HillGrass : Palette.Meadow;
        }

        /// <summary>How far the ground at a place varies over a rectangle, in metres.</summary>
        public static double HeightRange(in LandBounds b, P2 at, double halfX, double halfZ)
        {
            double low = double.MaxValue, high = double.MinValue;
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    double h = Landscape.Height(b, at.X + i * halfX, at.Z + k * halfZ);
                    low = Math.Min(low, h); high = Math.Max(high, h);
                }
            return high - low;
        }

        // ------------------------------------------------------------ what stands where

        // Kind, side of the city (0 west, 1 north, 2 east, 3 south), place along that side (0..1), metres out from it.
        static readonly (SteadingKind Kind, int Side, double Along, double Out)[] Wanted =
        {
            (SteadingKind.Allotments, 3, 0.10, 70), (SteadingKind.Farm, 3, 0.30, 140), (SteadingKind.Orchard, 3, 0.47, 80),
            (SteadingKind.Allotments, 3, 0.66, 60), (SteadingKind.Farm, 3, 0.84, 150), (SteadingKind.Allotments, 3, 0.95, 80),
            (SteadingKind.Farm, 0, 0.09, 130), (SteadingKind.Allotments, 0, 0.30, 60), (SteadingKind.Orchard, 0, 0.52, 90),
            (SteadingKind.Farm, 0, 0.72, 140), (SteadingKind.Allotments, 0, 0.88, 60),
            (SteadingKind.Farm, 1, 0.12, 140), (SteadingKind.Orchard, 1, 0.34, 80), (SteadingKind.Allotments, 1, 0.55, 60),
            (SteadingKind.Farm, 1, 0.76, 150), (SteadingKind.Orchard, 1, 0.92, 90),
            (SteadingKind.Allotments, 2, 0.07, 60), (SteadingKind.Orchard, 2, 0.20, 100), (SteadingKind.Farm, 2, 0.34, 170),
            (SteadingKind.Farm, 2, 0.52, 100), (SteadingKind.Allotments, 2, 0.66, 60), (SteadingKind.Orchard, 2, 0.80, 110),
            (SteadingKind.Farm, 2, 0.93, 200)
        };

        /// <summary>The farm at the end of every country road, then the plots round the city, each with its lane.</summary>
        public static List<Steading> Steadings(Masterplan plan)
        {
            var b = LandBounds.Of(plan);
            var roads = Landscape.CountryRoads(plan);
            var result = new List<Steading>();
            foreach (var road in roads)
            {
                var farm = new Steading { Kind = SteadingKind.Farm, At = Landscape.RoadFarm(road), HalfX = 28, HalfZ = 28 };
                P2 last = road.Points[road.Points.Count - 1];
                Gate(farm, last);
                farm.Lane.Add(last); farm.Lane.Add(Door(farm));
                result.Add(farm);
            }
            foreach (var want in Wanted)
            {
                var s = new Steading { Kind = want.Kind };
                s.HalfX = s.Kind == SteadingKind.Farm ? 28 : s.Kind == SteadingKind.Allotments ? 44 : 46;
                s.HalfZ = s.Kind == SteadingKind.Farm ? 28 : s.Kind == SteadingKind.Allotments ? 30 : 36;
                double width = b.MaxX - b.MinX, depth = b.MaxZ - b.MinZ;
                bool alongX = want.Side == 1 || want.Side == 3;
                if (!alongX) { double t = s.HalfX; s.HalfX = s.HalfZ; s.HalfZ = t; }
                P2 anchor = want.Side == 0 ? new P2(b.MinX - want.Out - s.HalfX, b.MinZ + want.Along * depth)
                          : want.Side == 1 ? new P2(b.MinX + want.Along * width, b.MaxZ + want.Out + s.HalfZ)
                          : want.Side == 2 ? new P2(b.MaxX + want.Out + s.HalfX, b.MinZ + want.Along * depth)
                          : new P2(b.MinX + want.Along * width, b.MinZ - want.Out - s.HalfZ);
                // The flattest free spot near the wished one.
                double best = double.MaxValue;
                P2 found = anchor;
                for (int i = -5; i <= 5; i++)
                    for (int k = -5; k <= 5; k++)
                    {
                        var p = anchor + new P2(i * 26, k * 26);
                        if (!Free(b, roads, result, p, s.HalfX, s.HalfZ)) continue;
                        double score = HeightRange(b, p, s.HalfX, s.HalfZ) + P2.Distance(p, anchor) * 0.03;
                        if (score < best) { best = score; found = p; }
                    }
                if (best == double.MaxValue) continue;
                s.At = found;
                if (Lane(b, roads, result, s)) result.Add(s);
            }
            return result;
        }

        static bool Free(in LandBounds b, List<CountryRoad> roads, List<Steading> taken, P2 p, double halfX, double halfZ)
        {
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    double x = p.X + i * halfX, z = p.Z + k * halfZ;
                    if (b.Outside(x, z) < 26) return false;
                    if (Math.Abs(z - Masterplan.RiverZ(x)) < b.RiverHalf + 45 || Math.Abs(z - b.RailZ) < 50) return false;
                }
            foreach (var other in taken)
                if (Math.Abs(other.At.X - p.X) < other.HalfX + halfX + 14 && Math.Abs(other.At.Z - p.Z) < other.HalfZ + halfZ + 14) return false;
            foreach (var road in roads)
                foreach (var q in road.Points)
                    if (Math.Abs(q.X - p.X) < halfX + 18 && Math.Abs(q.Z - p.Z) < halfZ + 18) return false;
            return true;
        }

        // Turns a plot's front to face a place; local -z is the front.
        static void Gate(Steading s, P2 toward)
        {
            var d = toward - s.At;
            s.Turn = Math.Abs(d.Z) >= Math.Abs(d.X) ? (d.Z < 0 ? 0 : 2) : (d.X < 0 ? 1 : 3);
        }

        static P2 Door(Steading s) =>
            s.At + (s.Turn == 0 ? new P2(0, -s.HalfZ) : s.Turn == 1 ? new P2(-s.HalfX, 0) : s.Turn == 2 ? new P2(0, s.HalfZ) : new P2(s.HalfX, 0));

        // A lane from the gate to the nearer of the city's edge and a country road, keeping off the river, line and plots.
        static bool Lane(in LandBounds b, List<CountryRoad> roads, List<Steading> taken, Steading s)
        {
            var targets = new List<P2>
            {
                new P2(Math.Max(b.MinX + 1, Math.Min(b.MaxX - 1, s.At.X)), Math.Max(b.MinZ + 1, Math.Min(b.MaxZ - 1, s.At.Z)))
            };
            foreach (var road in roads) targets.AddRange(road.Points);
            var from = s.At;
            targets.Sort((p, q) => P2.Distance(p, from).CompareTo(P2.Distance(q, from)));
            foreach (var target in targets)
            {
                Gate(s, target);
                P2 door = Door(s), d = target - door;
                if (d.Length < 2) continue;
                var bend = door + d * 0.5 + d.Normalized.Right * Math.Min(14, d.Length * 0.08);
                bool clear = true;
                for (int i = 0; i <= 24 && clear; i++)
                {
                    double t = i / 24.0;
                    var p = t < 0.5 ? door + (bend - door) * (t * 2) : bend + (target - bend) * (t * 2 - 1);
                    if (Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < b.RiverHalf + 14 || Math.Abs(p.Z - b.RailZ) < 30) clear = false;
                    foreach (var other in taken) if (other.Holds(p.X, p.Z, 3)) { clear = false; break; }
                }
                if (!clear) continue;
                s.Lane.Add(door); s.Lane.Add(bend); s.Lane.Add(target);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ flat things, laid on the terrain

        static readonly int[] Beds = { Palette.Bark, Palette.CanopyBright, Palette.Butter, Palette.HedgeGreen, Palette.Sage, Palette.BrickBrown };

        /// <summary>Field rows and margins, lanes, farm yards, garden beds and orchard floors, for the terrain mesh.</summary>
        public static void Ground(MeshData m, Masterplan plan)
        {
            var b = LandBounds.Of(plan);
            var bounds = b;
            var corners = new Dictionary<(double, double), float>();
            Func<double, double, float> height = (x, z) =>
            {
                if (!corners.TryGetValue((x, z), out var h)) corners.Add((x, z), h = Landscape.Height(bounds, x, z));
                return h;
            };
            var steadings = Steadings(plan);

            void Lay(double x0, double z0, double x1, double z1, float lift, int color, int surface) =>
                Landscape.Drape(m, bounds, Poly.Rect(x0, z0, x1, z1), height, lift, color, surface);

            // Rows and margins, field by field. Each piece is laid only where the ground under it is field.
            bool Open(double x, double z)
            {
                if (!Farmland(bounds, x, z)) return false;
                foreach (var s in steadings) if (s.Holds(x, z, 4)) return false;
                double h = Landscape.Height(bounds, x, z);
                return Math.Abs(Landscape.Height(bounds, x + 24, z) - h) < 9 && Math.Abs(Landscape.Height(bounds, x, z + 24) - h) < 9;
            }
            var seen = new HashSet<ulong>();
            double step = 2 * Landscape.Cell;
            for (double px = Math.Floor((b.MinX - 780) / step) * step; px < b.MaxX + 780; px += step)
                for (double pz = Math.Floor((b.MinZ - 780) / step) * step; pz < b.MaxZ + 780; pz += step)
                {
                    ulong id = Landscape.Parcel(px + 1, pz + 1, out double x0, out double z0, out double x1, out double z1);
                    if (!seen.Add(id)) continue;
                    // A grass margin along two sides; the neighbours draw the other two.
                    for (double t = 0; t < x1 - x0 - 1; t += 32)
                        if (Open(x0 + t + 16, z0 + 2)) Lay(x0 + t, z0, x0 + t + 32, z0 + 2.6, 0.01f, Palette.HedgeGreen, Surface.Vegetation);
                    for (double t = 0; t < z1 - z0 - 1; t += 32)
                        if (Open(x0 + 2, z0 + t + 16)) Lay(x0, z0 + t, x0 + 2.6, z0 + t + 32, 0.01f, Palette.HedgeGreen, Surface.Vegetation);
                    int rows = Landscape.FurrowColor(id);
                    if (rows < 0) continue;
                    bool alongX = x1 - x0 >= z1 - z0;
                    double length = alongX ? x1 - x0 : z1 - z0, across = alongX ? z1 - z0 : x1 - x0;
                    double spacing = id % 12 == 11 ? 8 : 12;
                    for (double t = 0; t < length - 1; t += 64)
                    {
                        double from = Math.Max(t, 5), to = Math.Min(Math.Min(t + 64, length) , length - 5);
                        double a0 = from + 2, a1 = to - 2;
                        bool Whole(double a) => Open(alongX ? x0 + a : (x0 + x1) * 0.5, alongX ? (z0 + z1) * 0.5 : z0 + a);
                        if (!Whole(a0) || !Whole((a0 + a1) * 0.5) || !Whole(a1)) continue;
                        for (double a = 7; a < across - 5; a += spacing)
                            if (alongX) Lay(x0 + from, z0 + a, x0 + to, z0 + a + 2.4, 0f, rows, Surface.Matte);
                            else Lay(x0 + a, z0 + from, x0 + a + 2.4, z0 + to, 0f, rows, Surface.Matte);
                    }
                }

            foreach (var s in steadings)
            {
                for (int i = 0; i + 1 < s.Lane.Count; i++)
                    Landscape.Drape(m, b, Landscape.Ribbon(s.Lane[i], s.Lane[i + 1], LaneWidth), height, 0.035f, Palette.Ashlar, Surface.Stone);
                double x0 = s.At.X - s.HalfX, x1 = s.At.X + s.HalfX, z0 = s.At.Z - s.HalfZ, z1 = s.At.Z + s.HalfZ;
                if (s.Kind == SteadingKind.Farm)
                {
                    Lay(x0, z0, x1, z1, 0.015f, Palette.Meadow, Surface.Vegetation);
                    Lay(s.At.X - 17, s.At.Z - 17, s.At.X + 17, s.At.Z + 17, 0.03f, Palette.Paving, Surface.Stone);
                }
                else if (s.Kind == SteadingKind.Allotments)
                {
                    Lay(x0, z0, x1, z1, 0.015f, Palette.Ashlar, Surface.Stone);        // the paths
                    foreach (var (at, w, d, id) in Plots(s))
                        Lay(at.X - w * 0.5, at.Z - d * 0.5, at.X + w * 0.5, at.Z + d * 0.5, 0.035f, Beds[(int)(id % (ulong)Beds.Length)], Surface.Vegetation);
                }
                else
                {
                    Lay(x0, z0, x1, z1, 0.015f, Palette.CanopyBright, Surface.Vegetation);
                    for (double z = z0 + 9; z < z1 - 4; z += 10) Lay(x0 + 3, z - 1.2, x1 - 3, z + 1.2, 0.03f, Palette.Meadow, Surface.Vegetation);
                }
            }
        }

        // The little gardens of an allotment colony: centre, size and a number to vary each by.
        static IEnumerable<(P2 At, double W, double D, ulong Id)> Plots(Steading s)
        {
            int cols = (int)((s.HalfX * 2 - 2) / 14), rows = (int)((s.HalfZ * 2 - 2) / 14);
            double w = (s.HalfX * 2 - 2) / cols, d = (s.HalfZ * 2 - 2) / rows;
            for (int i = 0; i < cols; i++)
                for (int k = 0; k < rows; k++)
                {
                    var at = new P2(s.At.X - s.HalfX + 1 + (i + 0.5) * w, s.At.Z - s.HalfZ + 1 + (k + 0.5) * d);
                    yield return (at, w - 2.4, d - 2.4, CityRandom.Id(at, 170));
                }
        }

        // ------------------------------------------------------------ things that stand up

        /// <summary>Farm buildings, garden sheds and orchard trees, for a mesh that is always drawn.</summary>
        public static void Buildings(MeshData m, Masterplan plan)
        {
            var b = LandBounds.Of(plan);
            var bounds = b;
            float Ground(P2 p) => Landscape.Surface(bounds, p.X, p.Z, (x, z) => Landscape.Height(bounds, x, z));
            foreach (var s in Steadings(plan))
            {
                if (s.Kind == SteadingKind.Farm) Farm(m, s, Ground);
                else if (s.Kind == SteadingKind.Allotments)
                    foreach (var (at, w, d, id) in Plots(s))
                    {
                        var shed = at + new P2(((id >> 4) & 1) == 0 ? -w * 0.22 : w * 0.22, d * 0.2);
                        m.SetFrame(shed, 0, Ground(shed));
                        int wall = id % 3 == 0 ? Palette.Sage : id % 3 == 1 ? Palette.Cream : Palette.Bark;
                        m.Box(0f, -0.8f, 0f, 3.4f, 3f, 2.8f, wall, Surface.Wood, false);
                        m.Gable(0f, 2.2f, 0f, 3.8f, 3.2f, 1.2f, true, id % 2 == 0 ? Palette.ClayRoof : Palette.SlateRoof, wall, Surface.Wood);
                        var bush = at + new P2(-w * 0.2, -d * 0.24);
                        m.SetFrame(bush, (double)(id % 360), Ground(bush));
                        ForestMesh.Tree(m, TreeSpecies.Bush, 1.6f, (int)(id % 3), 0.3f);
                    }
                else
                    for (double x = s.At.X - s.HalfX + 6; x < s.At.X + s.HalfX - 3; x += 10)
                        for (double z = s.At.Z - s.HalfZ + 4.5; z < s.At.Z + s.HalfZ - 3; z += 10)
                        {
                            var p = new P2(x, z);
                            ulong id = CityRandom.Id(p, 171);
                            m.SetFrame(p, (double)(id % 360), Ground(p));
                            float h = 4f + (id >> 8) % 100 * 0.015f;
                            ForestMesh.Gem(m, 0f, -0.3f, h * 0.45f, h, 0f, h * 0.55f, 5, 0f,
                                id % 7 == 0 ? Palette.Cream : id % 2 == 0 ? Palette.HillGrass : Palette.HedgeGreen, Surface.Vegetation);
                        }
            }
            m.ResetFrame();
        }

        static void Farm(MeshData m, Steading s, Func<P2, float> ground)
        {
            double yaw = s.Turn * 90;
            double r = yaw * Math.PI / 180, sin = Math.Sin(r), cos = Math.Cos(r);
            ulong id = CityRandom.Id(s.At, 172);
            // A place in the farm's own frame (front toward -z), standing on the lowest ground under it.
            void Stand(double x, double z, double reach, double turn = 0)
            {
                var p = s.At + new P2(x * cos + z * sin, -x * sin + z * cos);
                float low = ground(p);
                for (int i = 0; i < 4; i++) low = Math.Min(low, ground(p + new P2(i < 2 ? -reach : reach, i % 2 == 0 ? -reach : reach)));
                m.SetFrame(p, yaw + turn, low);
            }
            void House(float w, float d, float wall, float rise, int walls, int roof, int surface)
            {
                m.Box(0f, -1.5f, 0f, w, wall + 1.5f, d, walls, surface, false);
                m.Gable(0f, wall, 0f, w + 0.9f, d + 0.9f, rise, w >= d, roof, walls, surface);
                m.Box(0f, 0f, -d * 0.5f - 0.04f, Math.Min(3.2f, w * 0.25f), Math.Min(3.4f, wall - 0.6f), 0.08f, Palette.DarkTimber, Surface.Wood);
            }
            bool brick = id % 2 == 0;
            Stand(0, 12, 6); House(22f, 10f, 6f, 4.2f, brick ? Palette.BrickRed : Palette.DarkTimber, brick ? Palette.SlateRoof : Palette.ClayRoof, brick ? Surface.Brick : Surface.Wood);
            Stand(-13, -4, 5); House(8f, 15f, 4.6f, 3f, Palette.Cream, id % 3 == 0 ? Palette.SlateRoof : Palette.ClayRoof, Surface.PaintArch);
            m.Box(1.8f, 6.4f, 3f, 0.8f, 2.4f, 0.8f, Palette.BrickRed, Surface.Brick);
            Stand(13, -3, 5); House(7f, 13f, 3.6f, 2.4f, Palette.Butter, Palette.ClayRoof, Surface.PaintArch);
            Stand(17, 14, 3);
            m.Prism(0f, -1f, 0f, 2.6f, 2.6f, 10.5f, 8, Palette.Ashlar, Surface.Metal, false);
            ForestMesh.Cone(m, 0f, 9.5f, 12f, 0f, 2.9f, 8, 0f, Palette.SlateRoof, Surface.Metal, false);
            for (int i = 0; i < 3; i++) { Stand(-20 + i * 2.2, 14 - i * 0.6, 1, 90); ForestMesh.Bale(m); }
            Stand(-22, 4, 1); ForestMesh.Tree(m, TreeSpecies.Oak, 10f, (int)(id % 30), 0.2f);
            Stand(22, -14, 1); ForestMesh.Tree(m, TreeSpecies.Poplar, 13f, (int)(id % 29), 0.6f);
            Stand(-20, -19, 1); ForestMesh.Tree(m, TreeSpecies.Birch, 8f, (int)(id % 28), 0.4f);
            m.ResetFrame();
        }

        // ------------------------------------------------------------ woods beyond the patches

        /// <summary>Metres inside the square of forest patches, to its nearest side; negative beyond it.</summary>
        public static double PatchInset(in LandBounds b, double x, double z)
        {
            const double P = Forest.PatchM;
            double x0 = Math.Ceiling(b.X0 / P) * P, x1 = Math.Floor(b.X1 / P) * P, z0 = Math.Ceiling(b.Z0 / P) * P, z1 = Math.Floor(b.Z1 / P) * P;
            return Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z));
        }

        const double Clump = 30, FadeIn = 210, FadeOut = 620;

        /// <summary>
        /// Clumps of wood on one terrain triangle near and beyond the last forest patches: they fill in as the trees thin
        /// out, then die away into the colour of the hills, so no straight line shows where the trees stop.
        /// </summary>
        /// <param name="beyond">The triangle belongs to the horizon mesh; what lies on the near terrain is left to it.</param>
        public static void FarWoods(MeshData m, in LandBounds b, P3 a, P3 c, P3 d, bool beyond)
        {
            double minX = Math.Min(a.X, Math.Min(c.X, d.X)), maxX = Math.Max(a.X, Math.Max(c.X, d.X));
            double minZ = Math.Min(a.Z, Math.Min(c.Z, d.Z)), maxZ = Math.Max(a.Z, Math.Max(c.Z, d.Z));
            double det = (c.X - a.X) * (double)(d.Z - a.Z) - (c.Z - a.Z) * (double)(d.X - a.X);
            if (Math.Abs(det) < 1e-6) return;
            // Quick rejection: well inside the patches, or far past the fade.
            double mid = PatchInset(b, (minX + maxX) * 0.5, (minZ + maxZ) * 0.5), size = Math.Max(maxX - minX, maxZ - minZ);
            if (mid - size > FadeIn + 90 || mid + size < -FadeOut - 90) return;
            for (int i = (int)Math.Floor(minX / Clump) - 1; i <= (int)Math.Floor(maxX / Clump); i++)
                for (int k = (int)Math.Floor(minZ / Clump) - 1; k <= (int)Math.Floor(maxZ / Clump); k++)
                {
                    ulong id = CityRandom.Id(new P2(i, k), 180);
                    double x = (i + (id & 1023) / 1023.0) * Clump, z = (k + ((id >> 10) & 1023) / 1023.0) * Clump;
                    double u = ((x - a.X) * (d.Z - a.Z) - (z - a.Z) * (d.X - a.X)) / det;
                    double v = ((c.X - a.X) * (z - a.Z) - (c.Z - a.Z) * (x - a.X)) / det;
                    if (u < 0 || v < 0 || u + v >= 1) continue;
                    if (beyond && x > b.X0 && x < b.X1 && z > b.Z0 && z < b.Z1) continue;
                    double inset = PatchInset(b, x, z) + 170 * (Landscape.Noise(x / 150.0, z / 150.0, 181) - 0.5);
                    double density = inset >= FadeIn ? 0 : inset >= 0 ? 0.8 * (1 - inset / FadeIn) : 0.8 * (1 + inset / FadeOut);
                    if (((id >> 20) & 1023) / 1023.0 >= density) continue;
                    if (Landscape.Cover(b, x, z) < 0.4 || Math.Abs(z - b.RailZ) < 30) continue;
                    float y = (float)(a.Y + u * (c.Y - a.Y) + v * (d.Y - a.Y));
                    if (y > 230) continue;
                    float radius = 7f + ((id >> 30) & 7) * 0.8f, high = 11f + ((id >> 33) & 7);
                    m.SetFrame(new P2(x, z), (double)(id % 90), y);
                    ForestMesh.Cone(m, 0f, -3f, high, 0f, radius, 4, 0f,
                        (id >> 36) % 5 < 3 ? Palette.ForestDark : (id >> 36) % 5 == 3 ? Palette.HedgeGreen : Palette.HillGrass, Surface.Vegetation, false);
                }
            m.ResetFrame();
        }
    }
}
