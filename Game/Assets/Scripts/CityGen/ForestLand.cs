using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>The few masterplan numbers the open country depends on.</summary>
    public readonly struct LandBounds
    {
        public readonly double MinX, MaxX, MinZ, MaxZ, RailZ, RailTop, RiverHalf;
        public LandBounds(double minX, double maxX, double minZ, double maxZ, double railZ, double railTop, double riverHalf)
        { MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; RailZ = railZ; RailTop = railTop; RiverHalf = riverHalf; }

        public static LandBounds Of(Masterplan p) => new LandBounds(p.MinX, p.MaxX, p.MinZ, p.MaxZ, p.RailZ, p.RailDeckHeight, p.RiverHalfWidth);

        /// <summary>Metres beyond the city's rectangle; 0 inside it.</summary>
        public double Outside(double x, double z)
        {
            double dx = Math.Max(0, Math.Max(MinX - x, x - MaxX)), dz = Math.Max(0, Math.Max(MinZ - z, z - MaxZ));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Metres inside the city's rectangle, to its nearest edge; negative outside.</summary>
        public double Inside(double x, double z) => Math.Min(Math.Min(x - MinX, MaxX - x), Math.Min(z - MinZ, MaxZ - z));

        // ---- the terrain lattice (see Landscape.RowZ)
        public double X0 => Math.Floor((MinX - Landscape.Reach) / Landscape.Cell) * Landscape.Cell;
        public double X1 => Math.Ceiling((MaxX + Landscape.Reach) / Landscape.Cell) * Landscape.Cell;
        public double Z0 => Math.Floor((MinZ - Landscape.Reach) / Landscape.Cell) * Landscape.Cell;
        public double Z1 => Math.Ceiling((MaxZ + Landscape.Reach) / Landscape.Cell) * Landscape.Cell;

        /// <summary>Where the railway goes into the hills, west and east.</summary>
        public double PortalWest => Math.Floor((MinX - 500) / Landscape.Cell) * Landscape.Cell;
        public double PortalEast => Math.Ceiling((MaxX + 500) / Landscape.Cell) * Landscape.Cell;
    }

    /// <summary>A road out of the city into the valley.</summary>
    public sealed class CountryRoad
    {
        public string Name;
        public double Width = 6;
        public readonly List<P2> Points = new List<P2>();
    }

    /// <summary>
    /// The country around the city as pure functions: terrain height, where woodland grows, the field parcels, the
    /// country roads and the triangles the terrain is drawn with. The terrain mesh (CityGround) and the forest share it,
    /// so trees and paths stand exactly on the ground that is drawn. Nothing here depends on the seed: the shape of the
    /// country is authored; only what grows in it varies.
    /// </summary>
    public static class Landscape
    {
        public const double Cell = 32, Reach = 960;
        const int StripRows = 4;

        // ------------------------------------------------------------ noise

        public static double Lattice(int x, int z, int salt) => (CityRandom.Id(new P2(x, z), salt) >> 11) * (1.0 / (1UL << 53));

        public static double Noise(double x, double z, int salt)
        {
            double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz;
            int ix = (int)fx, iz = (int)fz;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double a = Lattice(ix, iz, salt), b = Lattice(ix + 1, iz, salt), c = Lattice(ix, iz + 1, salt), d = Lattice(ix + 1, iz + 1, salt);
            return (a + (b - a) * u) * (1 - v) + (c + (d - c) * u) * v;
        }

        public static double Fbm(double x, double z, int salt) => 0.65 * Noise(x, z, salt) + 0.35 * Noise(x * 2.3, z * 2.3, salt + 1);

        // Sharp crests where the noise crosses its middle: a ridgeline, not a row of domes.
        static double Ridged(double x, double z, int salt) =>
            0.7 * (1 - Math.Abs(2 * Noise(x, z, salt) - 1)) + 0.3 * (1 - Math.Abs(2 * Noise(x * 2.7, z * 2.7, salt + 1) - 1));

        public static double Smooth(double t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }

        /// <summary>How much a place belongs to each side of the city; the four add up to 1.</summary>
        public static void Sides(in LandBounds b, double x, double z, out double west, out double north, out double east, out double south)
        {
            double u = (x - (b.MinX + b.MaxX) * 0.5) / ((b.MaxX - b.MinX) * 0.5), v = (z - (b.MinZ + b.MaxZ) * 0.5) / ((b.MaxZ - b.MinZ) * 0.5);
            west = Math.Max(0, -u); east = Math.Max(0, u); north = Math.Max(0, v); south = Math.Max(0, -v);
            west *= west; east *= east; north *= north; south *= south;
            double sum = west + east + north + south;
            if (sum < 1e-9) { west = north = east = south = 0.25; return; }
            west /= sum; north /= sum; east /= sum; south /= sum;
        }

        // ------------------------------------------------------------ height

        /// <summary>Distance from the middle of the city, z a little compressed so the rings follow the city's long shape.</summary>
        public static double RingDistance(in LandBounds b, double x, double z, out double cos, out double sin)
        {
            double dx = x - (b.MinX + b.MaxX) * 0.5, dz = (z - (b.MinZ + b.MaxZ) * 0.5) * 0.9;
            double q = Math.Sqrt(dx * dx + dz * dz);
            cos = q > 1 ? dx / q : 1; sin = q > 1 ? dz / q : 0;
            return q;
        }

        static double Ring(double q, double centre, double halfWidth)
        {
            double t = 1 - Math.Abs(q - centre) / halfWidth;
            return t <= 0 ? 0 : Math.Pow(t, 1.25);
        }

        /// <summary>
        /// Flat in the city and for a short way beyond it; wooded hills rise farther out, then two rings of mountains.
        /// The railway runs in a cutting of its own until it meets the hill its tunnel goes into.
        /// </summary>
        public static float Height(in LandBounds b, double x, double z)
        {
            double rect = Math.Max(Math.Max(b.MinX - x, x - b.MaxX), Math.Max(b.MinZ - z, z - b.MaxZ));
            double out_ = Math.Max(0, rect - 40);     // a lattice cell that reaches into the city stays flat
            if (out_ <= 0) return 0f;
            double q = RingDistance(b, x, z, out double cos, out double sin);
            Sides(b, x, z, out double w, out double n, out double e, out double s);
            double side = 1.1 * w + 1.05 * n + 0.68 * e + 0.8 * s;
            double hills = Smooth(out_ / 420.0) * (14 + 92 * Fbm(x / 260.0, z / 260.0, 11)) * side * (1 - 0.6 * Smooth((q - 2400) / 500.0));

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
            double h = Math.Max(hills, ranges * Smooth(out_ / 300.0));
            h *= Smooth((Math.Abs(z - Masterplan.RiverZ(x)) - (b.RiverHalf + 2)) / (160.0 + Math.Max(0, q - 1500) * 0.2));

            double off = Math.Abs(z - b.RailZ);
            if (off < 110)
            {
                double past = Math.Max(b.PortalWest - x, x - b.PortalEast), k = Smooth(past / Cell);
                double cutting = Smooth((off - 14) / 60.0);
                h *= cutting + (1 - cutting) * Smooth(past / 110.0);      // the hillside behind the mouth is not a wall
                if (past > 0 && past < 420)
                {
                    double hill = (b.RailTop + 13) * k * Smooth(1 - (off - 30) / 70.0) * (1 - Smooth((past - 220) / 200.0));
                    h = Math.Max(h, hill);
                }
            }
            return (float)h;
        }

        // ------------------------------------------------------------ woodland

        /// <summary>
        /// How densely trees stand at a place, 0..1. Woods begin close to the city to the north and west, well out to the
        /// east where the country stays open, and never on the river meadows or the line.
        /// </summary>
        public static double Cover(in LandBounds b, double x, double z)
        {
            double d = b.Outside(x, z);
            if (d <= 0) return 0;
            double river = Math.Abs(z - Masterplan.RiverZ(x));
            double meadow = b.RiverHalf + 30 + 70 * Noise(x / 95.0, z / 95.0, 101);
            if (river < meadow) return 0;
            if (Math.Abs(z - b.RailZ) < 24 && x > b.PortalWest - 8 && x < b.PortalEast + 24) return 0;

            Sides(b, x, z, out double w, out double n, out double e, out double s);
            double start = 70 * w + 90 * n + 190 * e + 160 * s;
            double open = Smooth((river - meadow) / 25.0);
            double tongue = Tongue(b, x, z, d) * open;
            double warped = d + (Noise(x / 140.0, z / 140.0, 103) - 0.5) * 240 + (Noise(x / 47.0, z / 47.0, 104) - 0.5) * 70;
            double ramp = Smooth((warped - start) / 200.0);
            if (ramp <= 0) return tongue;
            // The threshold falls with distance: far hills close up into continuous forest.
            double threshold = 0.33 * w + 0.30 * n + 0.56 * e + 0.49 * s - (0.10 * (w + n + s) + 0.05 * e) * Smooth((d - 450) / 350.0);
            double mass = Smooth((Fbm(x / 230.0, z / 230.0, 61) - threshold) / 0.09 + 0.5);
            double clearing = Noise(x / 68.0, z / 68.0, 107);
            if (clearing > 0.80 && d < 800) mass *= 1 - Smooth((clearing - 0.80) / 0.04);
            return Math.Max(ramp * mass * open, tongue);
        }

        /// <summary>
        /// Fingers of woodland that reach from the country right up to the city, on every side, so its edge is not a ruled
        /// line. Sampled at the nearest point of the city's rectangle, so each runs outwards from it.
        /// </summary>
        public static double Tongue(in LandBounds b, double x, double z, double d)
        {
            double wx = x + 90 * (Noise(x / 110.0, z / 110.0, 151) - 0.5), wz = z + 90 * (Noise(x / 110.0, z / 110.0, 153) - 0.5);
            double nx = Math.Max(b.MinX, Math.Min(b.MaxX, wx)), nz = Math.Max(b.MinZ, Math.Min(b.MaxZ, wz));
            double here = TongueAt(nx, nz);
            if (here <= 0) return 0;
            double reach = 150 + 280 * Noise(nx / 90.0, nz / 90.0, 152);
            return here * Smooth((reach - d) / 90.0) * Smooth((d - 2) / 12.0);
        }

        /// <summary>Whether a tongue of woodland starts at this place on the city's edge, 0..1.</summary>
        public static double TongueAt(double x, double z) => Smooth((Noise(x / 165.0, z / 165.0, 150) - 0.50) / 0.08);

        // ------------------------------------------------------------ fields

        /// <summary>Fields are cut from square blocks of this size, on the terrain's own lattice, so their edges are straight.</summary>
        public const double FieldBlock = 6 * Cell;

        /// <summary>The rectangle of the field at a place: a whole block, or one of the two or three strips it is cut into.</summary>
        public static ulong Parcel(double x, double z, out double x0, out double z0, out double x1, out double z1)
        {
            int i = (int)Math.Floor(x / FieldBlock);
            double shift = (int)(Lattice(i, 0, 111) * 6) * Cell;        // each column of blocks starts somewhere else
            int k = (int)Math.Floor((z + shift) / FieldBlock);
            x0 = i * FieldBlock; x1 = x0 + FieldBlock; z0 = k * FieldBlock - shift; z1 = z0 + FieldBlock;
            ulong block = CityRandom.Id(new P2(i, k), 113);
            int cut = (int)(block % 5);                                 // 0 whole, 1-2 two strips, 3-4 three
            if (cut == 0) return block;
            bool acrossX = ((block >> 8) & 1) == 0;
            double from = acrossX ? x0 : z0, at = (acrossX ? x : z) - from, a, w;
            int part;
            if (cut <= 2)
            {
                double first = cut == 1 ? 3 * Cell : 2 * Cell;
                part = at < first ? 0 : 1;
                a = part == 0 ? 0 : first; w = part == 0 ? first : FieldBlock - first;
            }
            else
            {
                part = Math.Min(2, (int)(at / (2 * Cell)));
                a = part * 2 * Cell; w = 2 * Cell;
            }
            if (acrossX) { x0 = from + a; x1 = x0 + w; } else { z0 = from + a; z1 = z0 + w; }
            return CityRandom.Id(new P2(i * 4 + part, k), 114);
        }

        /// <summary>
        /// The field parcel at a place, the neighbour across its nearest boundary, and the distance to that boundary.
        /// </summary>
        public static void Field(double x, double z, out ulong id, out ulong neighbour, out double edge)
        {
            id = Parcel(x, z, out double x0, out double z0, out double x1, out double z1);
            double w = x - x0, e = x1 - x, s = z - z0, n = z1 - z;
            edge = Math.Min(Math.Min(w, e), Math.Min(s, n));
            double nx = x, nz = z;
            if (edge == w) nx = x0 - 1; else if (edge == e) nx = x1 + 1; else if (edge == s) nz = z0 - 1; else nz = z1 + 1;
            neighbour = Parcel(nx, nz, out _, out _, out _, out _);
        }

        /// <summary>The ground of a field: pasture mostly, with young corn, barley, wheat, stubble and ploughed land between.</summary>
        public static int FieldColor(ulong id)
        {
            switch ((int)(id % 12))
            {
                case 3: case 4: return Palette.HillGrass;
                case 5: case 6: return Palette.CanopyBright;
                case 7: case 8: return Palette.Sage;
                case 9: return Palette.Butter;
                case 10: return Palette.Ochre;
                default: return Palette.Meadow;
            }
        }

        /// <summary>The colour of a field's rows, or -1 for pasture, which has none.</summary>
        public static int FurrowColor(ulong id)
        {
            switch ((int)(id % 12))
            {
                case 5: case 6: return Palette.Meadow;
                case 7: case 8: return Palette.CanopyBright;
                case 9: return Palette.Ochre;
                case 10: return Palette.Butter;
                case 11: return Palette.Bark;           // ploughed: brown rows in the grass
                default: return -1;
            }
        }

        // ------------------------------------------------------------ country roads

        /// <summary>
        /// The city's roads carried on out into the valley, from where the arterials reach its edge. Each ends at the gate
        /// of a farm (see <see cref="Countryside.Steadings"/>), on the flattest ground within reach.
        /// </summary>
        public static List<CountryRoad> CountryRoads(Masterplan plan)
        {
            var b = LandBounds.Of(plan);
            var roads = new List<CountryRoad>();
            int index = 0;
            foreach (var a in plan.Arterials)
            {
                bool embankment = a.Name == "North Embankment";
                if (!embankment && a.Name != "West Ring" && a.Name != "East Ring" && a.Name != "Northern Boulevard" && a.Name != "Meadow Road") continue;
                for (int end = 0; end < 2; end++)
                {
                    P2 p = end == 0 ? a.Points[0] : a.Points[a.Points.Length - 1];
                    P2 before = end == 0 ? a.Points[1] : a.Points[a.Points.Length - 2];
                    if (b.Inside(p.X, p.Z) > 40) continue;        // this end stops inside the city
                    var dir = (p - before).Normalized;
                    if (embankment) dir = new P2(dir.X < 0 ? -1 : 1, 0);
                    else dir = Math.Abs(dir.X) > Math.Abs(dir.Z) ? new P2(Math.Sign(dir.X), 0) : new P2(0, Math.Sign(dir.Z));
                    var road = new CountryRoad { Name = a.Name + (end == 0 ? " out-a" : " out-b"), Width = a.Name == "West Ring" || a.Name == "Meadow Road" ? 6.5 : 5.5 };
                    road.Points.Add(p);
                    double phase = 2.4 * index++;
                    for (double s = 24; ; s += 24)
                    {
                        P2 at;
                        if (embankment) { double x = p.X + dir.X * s; at = new P2(x, Masterplan.RiverZ(x) + 44 + 34 * Smooth(s / 300.0) * Math.Sin(s / 190.0)); }
                        else
                        {
                            double sway = 46 * Smooth(s / 220.0) * Math.Sin(s / 170.0 + phase) + 9 * Smooth(s / 90.0) * Math.Sin(s / 57.0 + phase);
                            at = p + dir * s + dir.Right * sway;
                        }
                        if (at.X < b.X0 + 48 || at.X > b.X1 - 48 || at.Z < b.Z0 + 48 || at.Z > b.Z1 - 48) break;
                        road.Points.Add(at);
                    }
                    EndAtTheFlattest(b, road);
                    if (road.Points.Count > 1) roads.Add(road);
                }
            }
            return roads;
        }

        /// <summary>Where the farm at the end of a road stands: beyond its last point; north of it beside the river.</summary>
        public static P2 RoadFarm(CountryRoad road)
        {
            P2 last = road.Points[road.Points.Count - 1];
            var dir = road.Name.StartsWith("North Embankment", StringComparison.Ordinal) ? new P2(0, 1) : (last - road.Points[road.Points.Count - 2]).Normalized;
            return last + dir * 40;
        }

        static void EndAtTheFlattest(in LandBounds b, CountryRoad road)
        {
            int best = road.Points.Count - 1;
            double score = double.MaxValue;
            var probe = new CountryRoad { Name = road.Name };
            for (int i = 2; i < road.Points.Count; i++)
            {
                double d = b.Outside(road.Points[i].X, road.Points[i].Z);
                if (d < 230 || d > 560) continue;
                probe.Points.Clear();
                probe.Points.Add(road.Points[i - 1]); probe.Points.Add(road.Points[i]);
                double range = Countryside.HeightRange(b, RoadFarm(probe), 24, 24) + d * 0.004;
                if (range < score) { score = range; best = i; }
            }
            road.Points.RemoveRange(best + 1, road.Points.Count - best - 1);
        }

        // ------------------------------------------------------------ the terrain lattice

        static double Bank(in LandBounds b, double x, int side) => Masterplan.RiverZ(x) + side * (b.RiverHalf + 2);

        // The first lattice line that clears the river everywhere along its swing.
        static double FixedLine(in LandBounds b, int side) =>
            side < 0 ? Math.Floor((612 - 34 - b.RiverHalf - 2) / Cell) * Cell : Math.Ceiling((612 + 34 + b.RiverHalf + 2) / Cell) * Cell;

        /// <summary>Rows of lattice cells from the river outwards on one side (-1 south, +1 north).</summary>
        public static int RowCount(in LandBounds b, int side) =>
            StripRows + (int)Math.Round(side < 0 ? (FixedLine(b, side) - b.Z0) / Cell : (b.Z1 - FixedLine(b, side)) / Cell);

        /// <summary>
        /// z of row line <paramref name="row"/> on the column edge at x: the first few lines fan out from the river bank,
        /// the rest are straight world-aligned lines.
        /// </summary>
        public static double RowZ(in LandBounds b, double x, int side, int row)
        {
            double line = FixedLine(b, side);
            if (row >= StripRows) return line + side * Cell * (row - StripRows);
            double bank = Bank(b, x, side);
            return bank + (line - bank) * row / StripRows;
        }

        /// <summary>
        /// Height of the drawn terrain (its flat triangles, not the smooth function they sample) at a place.
        /// </summary>
        public static float Surface(in LandBounds b, double x, double z, Func<double, double, float> height)
        {
            double xa = b.X0 + Math.Floor((x - b.X0) / Cell) * Cell, u = (x - xa) / Cell;
            int side = z < Masterplan.RiverZ(x) ? -1 : 1;
            double line = FixedLine(b, side);
            int row;
            if ((z - line) * side >= 0) row = StripRows + (int)Math.Floor((z - line) * side / Cell);
            else
            {
                double at = Bank(b, xa, side) * (1 - u) + Bank(b, xa + Cell, side) * u;
                if ((z - at) * side <= 0) return height(x, z);     // over the water
                row = Math.Min(StripRows - 1, Math.Max(0, (int)Math.Floor((z - at) / (line - at) * StripRows)));
            }
            P2 p00 = new P2(xa, RowZ(b, xa, side, row)), p01 = new P2(xa, RowZ(b, xa, side, row + 1));
            P2 p10 = new P2(xa + Cell, RowZ(b, xa + Cell, side, row)), p11 = new P2(xa + Cell, RowZ(b, xa + Cell, side, row + 1));
            var p = new P2(x, z);
            bool left = Cross(p11 - p00, p - p00) * Cross(p11 - p00, p01 - p00) >= 0;
            P2 q = left ? p01 : p11, r = left ? p11 : p10;
            double det = Cross(q - p00, r - p00);
            if (Math.Abs(det) < 1e-9) return height(x, z);
            double wq = Cross(p - p00, r - p00) / det, wr = Cross(q - p00, p - p00) / det;
            double h0 = height(p00.X, p00.Z);
            return (float)(h0 + wq * (height(q.X, q.Z) - h0) + wr * (height(r.X, r.Z) - h0));
        }

        static double Cross(P2 a, P2 b) => a.X * b.Z - a.Z * b.X;

        /// <summary>
        /// Lays a convex flat shape on the drawn terrain: cut along the lattice triangles, each piece lifted
        /// <paramref name="lift"/> metres above its triangle, facing up. Nothing sinks into a ridge or floats over a dip.
        /// </summary>
        public static void Drape(MeshData m, in LandBounds b, List<P2> shape, Func<double, double, float> height, float lift, int color, int surface)
        {
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            foreach (var p in shape) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
            for (double xa = b.X0 + Math.Floor((x0 - b.X0) / Cell) * Cell; xa < x1; xa += Cell)
                for (int side = -1; side <= 1; side += 2)
                {
                    int rows = RowCount(b, side);
                    for (int row = 0; row < rows; row++)
                    {
                        double za0 = RowZ(b, xa, side, row), za1 = RowZ(b, xa, side, row + 1);
                        double zb0 = RowZ(b, xa + Cell, side, row), zb1 = RowZ(b, xa + Cell, side, row + 1);
                        if (Math.Max(Math.Max(za0, za1), Math.Max(zb0, zb1)) <= z0 || Math.Min(Math.Min(za0, za1), Math.Min(zb0, zb1)) >= z1) continue;
                        P2 p00 = new P2(xa, za0), p01 = new P2(xa, za1), p10 = new P2(xa + Cell, zb0), p11 = new P2(xa + Cell, zb1);
                        Piece(m, shape, p00, p01, p11, height, lift, color, surface);
                        Piece(m, shape, p00, p11, p10, height, lift, color, surface);
                    }
                }
        }

        static void Piece(MeshData m, List<P2> shape, P2 a, P2 b, P2 c, Func<double, double, float> height, float lift, int color, int surface)
        {
            var tri = new List<P2> { a, b, c };
            var cut = shape;
            for (int i = 0; i < 3 && cut.Count >= 3; i++) cut = Poly.Clip(cut, tri[i], Poly.InwardNormal(tri, i));
            if (cut.Count < 3 || Poly.Area(cut) < 0.02) return;
            double det = Cross(b - a, c - a);
            if (Math.Abs(det) < 1e-9) return;
            double ha = height(a.X, a.Z), hb = height(b.X, b.Z) - ha, hc = height(c.X, c.Z) - ha;
            P3 V(P2 p)
            {
                double u = Cross(p - a, c - a) / det, v = Cross(b - a, p - a) / det;
                return new P3((float)p.X, (float)(ha + u * hb + v * hc) + lift, (float)p.Z);
            }
            var first = V(cut[0]);
            for (int i = 1; i + 1 < cut.Count; i++)
            {
                P3 s = V(cut[i]), t = V(cut[i + 1]);
                if (P3.Cross(s - first, t - first).Y >= 0) m.Tri(first, s, t, color, surface);
                else m.Tri(first, t, s, color, surface);
            }
        }

        /// <summary>A ribbon along a polyline segment, a little long at both ends so bends do not gap.</summary>
        public static List<P2> Ribbon(P2 a, P2 b, double width)
        {
            var d = (b - a).Normalized;
            var n = d.Right * (width * 0.5);
            return new List<P2> { a - n, b - n, b + n, a + n };
        }
    }
}
