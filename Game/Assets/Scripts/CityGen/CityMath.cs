using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>Ground-plane point (x east, z north), double precision so plans do not drift between runtimes.</summary>
    public readonly struct P2
    {
        public readonly double X, Z;
        public P2(double x, double z) { X = x; Z = z; }
        public static P2 operator +(P2 a, P2 b) => new P2(a.X + b.X, a.Z + b.Z);
        public static P2 operator -(P2 a, P2 b) => new P2(a.X - b.X, a.Z - b.Z);
        public static P2 operator *(P2 a, double s) => new P2(a.X * s, a.Z * s);
        public double Length => Math.Sqrt(X * X + Z * Z);
        public P2 Normalized { get { double l = Length; return l < 1e-9 ? new P2(0, 1) : new P2(X / l, Z / l); } }
        /// <summary>Unit vector to the right of this direction (looking down, +x is right of +z).</summary>
        public P2 Right => new P2(Z, -X);
        public static double Dot(P2 a, P2 b) => a.X * b.X + a.Z * b.Z;
        public static double Distance(P2 a, P2 b) => (a - b).Length;
        public override string ToString() => $"({X:0.00},{Z:0.00})";
    }

    /// <summary>
    /// A rectangle on the ground. Yaw is in degrees as Unity reads it: the local +z axis is (sin yaw, cos yaw).
    /// Width runs along local x, depth along local z. A building's front is its local -z side.
    /// </summary>
    public readonly struct OBB
    {
        public readonly P2 Center; public readonly double Width, Depth, Yaw;
        public OBB(P2 center, double width, double depth, double yaw) { Center = center; Width = width; Depth = depth; Yaw = yaw; }

        public P2 AxisZ { get { double r = Yaw * Math.PI / 180.0; return new P2(Math.Sin(r), Math.Cos(r)); } }
        public P2 AxisX => AxisZ.Right;

        public P2[] Corners()
        {
            P2 x = AxisX * (Width * 0.5), z = AxisZ * (Depth * 0.5);
            return new[] { Center - x - z, Center + x - z, Center + x + z, Center - x + z };
        }

        public double Radius => 0.5 * Math.Sqrt(Width * Width + Depth * Depth);

        public OBB Grow(double by) => new OBB(Center, Width + 2 * by, Depth + 2 * by, Yaw);

        /// <summary>Separating-axis test. Touching edges do not count as overlap.</summary>
        public bool Overlaps(in OBB other, double tolerance = 0.01)
        {
            if (P2.Distance(Center, other.Center) > Radius + other.Radius) return false;
            var a = Corners(); var b = other.Corners();
            return !(Separated(a, b, AxisX, tolerance) || Separated(a, b, AxisZ, tolerance)
                  || Separated(a, b, other.AxisX, tolerance) || Separated(a, b, other.AxisZ, tolerance));
        }

        static bool Separated(P2[] a, P2[] b, P2 axis, double tolerance)
        {
            double amin = double.MaxValue, amax = double.MinValue, bmin = double.MaxValue, bmax = double.MinValue;
            foreach (var p in a) { var d = P2.Dot(p, axis); if (d < amin) amin = d; if (d > amax) amax = d; }
            foreach (var p in b) { var d = P2.Dot(p, axis); if (d < bmin) bmin = d; if (d > bmax) bmax = d; }
            return amax <= bmin + tolerance || bmax <= amin + tolerance;
        }
    }

    /// <summary>Convex polygon helpers. Vertices are in either winding; all operations keep convexity.</summary>
    public static class Poly
    {
        public static List<P2> Rect(double x0, double z0, double x1, double z1) =>
            new List<P2> { new P2(x0, z0), new P2(x1, z0), new P2(x1, z1), new P2(x0, z1) };

        /// <summary>Keeps the side of the line through <paramref name="point"/> that <paramref name="normal"/> points to.</summary>
        public static List<P2> Clip(List<P2> poly, P2 point, P2 normal)
        {
            var result = new List<P2>(poly.Count + 2);
            for (int i = 0; i < poly.Count; i++)
            {
                P2 a = poly[i], b = poly[(i + 1) % poly.Count];
                double da = P2.Dot(a - point, normal), db = P2.Dot(b - point, normal);
                if (da >= 0) result.Add(a);
                if ((da > 0 && db < 0) || (da < 0 && db > 0)) result.Add(a + (b - a) * (da / (da - db)));
            }
            for (int i = result.Count - 1; i >= 0 && result.Count > 2; i--)
                if (P2.Distance(result[i], result[(i + 1) % result.Count]) < 0.05) result.RemoveAt(i);
            return result;
        }

        public static double Area(List<P2> poly)
        {
            double s = 0;
            for (int i = 0; i < poly.Count; i++) { P2 a = poly[i], b = poly[(i + 1) % poly.Count]; s += a.X * b.Z - b.X * a.Z; }
            return Math.Abs(s) * 0.5;
        }

        public static P2 Centroid(List<P2> poly)
        {
            double x = 0, z = 0;
            foreach (var p in poly) { x += p.X; z += p.Z; }
            return new P2(x / poly.Count, z / poly.Count);
        }

        /// <summary>Inward unit normal of the edge starting at vertex i.</summary>
        public static P2 InwardNormal(List<P2> poly, int i)
        {
            P2 a = poly[i], b = poly[(i + 1) % poly.Count];
            var n = (b - a).Normalized.Right;
            return P2.Dot(Centroid(poly) - a, n) >= 0 ? n : n * -1;
        }

        public static bool Contains(List<P2> poly, P2 p, double slack = 0.05)
        {
            if (poly.Count < 3) return false;
            for (int i = 0; i < poly.Count; i++)
                if (P2.Dot(p - poly[i], InwardNormal(poly, i)) < -slack) return false;
            return true;
        }

        public static bool Contains(List<P2> poly, in OBB box, double slack = 0.05)
        {
            foreach (var c in box.Corners()) if (!Contains(poly, c, slack)) return false;
            return true;
        }
    }

    /// <summary>A polyline with arc-length lookup.</summary>
    public sealed class Path2
    {
        public readonly List<P2> Points; readonly double[] _at;
        public double Length => _at[_at.Length - 1];

        public Path2(IEnumerable<P2> points)
        {
            Points = new List<P2>(points);
            if (Points.Count < 2) throw new ArgumentException("a path needs two points");
            _at = new double[Points.Count];
            for (int i = 1; i < Points.Count; i++) _at[i] = _at[i - 1] + P2.Distance(Points[i - 1], Points[i]);
        }

        /// <summary>Point and unit direction at a distance; straight on beyond either end.</summary>
        public P2 At(double s, out P2 direction)
        {
            int lo = 0, hi = Points.Count - 2;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (_at[mid] <= s) lo = mid; else hi = mid - 1; }
            direction = (Points[lo + 1] - Points[lo]).Normalized;
            return Points[lo] + direction * (s - _at[lo]);
        }

        const int Run = 16;
        double[] _box;   // x0, z0, x1, z1 per run of segments, so long paths are not walked in full

        double[] Boxes()
        {
            int segments = Points.Count - 1, runs = (segments + Run - 1) / Run;
            var box = new double[runs * 4];
            for (int r = 0; r < runs; r++)
            {
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                for (int i = r * Run; i <= Math.Min(segments, (r + 1) * Run); i++)
                {
                    var p = Points[i];
                    x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z);
                }
                box[r * 4] = x0; box[r * 4 + 1] = z0; box[r * 4 + 2] = x1; box[r * 4 + 3] = z1;
            }
            return box;
        }

        /// <summary>Nearest distance to the polyline, with the closest point and the direction there.</summary>
        public double Nearest(P2 p, out P2 closest, out P2 direction, out double s)
        {
            if (_box == null) _box = Boxes();
            double best = double.MaxValue; closest = Points[0]; direction = new P2(0, 1); s = 0;
            for (int r = 0; r * 4 < _box.Length; r++)
            {
                double dx = Math.Max(0, Math.Max(_box[r * 4] - p.X, p.X - _box[r * 4 + 2]));
                double dz = Math.Max(0, Math.Max(_box[r * 4 + 1] - p.Z, p.Z - _box[r * 4 + 3]));
                if (dx * dx + dz * dz >= best * best) continue;
                for (int i = r * Run; i < Math.Min(Points.Count - 1, (r + 1) * Run); i++)
                {
                    P2 a = Points[i], ab = Points[i + 1] - a;
                    double len2 = P2.Dot(ab, ab);
                    double t = len2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len2));
                    P2 c = a + ab * t; double d = P2.Distance(p, c);
                    if (d < best) { best = d; closest = c; direction = ab.Normalized; s = _at[i] + Math.Sqrt(len2) * t; }
                }
            }
            return best;
        }

        public double Distance(P2 p) => Nearest(p, out _, out _, out _);

        /// <summary>Removes the part of a convex polygon within <paramref name="halfWidth"/> of the path, keeping the side its centre is on.</summary>
        public List<P2> ClipAway(List<P2> poly, double halfWidth)
        {
            for (int pass = 0; pass < 8 && poly.Count >= 3; pass++)
            {
                double worst = halfWidth - 0.01; P2 at = default, closest = default; bool found = false;
                var centre = Poly.Centroid(poly);
                for (int i = 0; i < poly.Count; i++)
                {
                    P2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    int steps = Math.Max(1, (int)(P2.Distance(a, b) / 8.0));
                    for (int k = 0; k < steps; k++)
                    {
                        var p = a + (b - a) * ((double)k / steps);
                        double d = Nearest(p, out var c, out _, out _);
                        if (d < worst) { worst = d; at = p; closest = c; found = true; }
                    }
                }
                double dc = Nearest(centre, out var cc, out var cdir, out _);
                if (!found && dc >= halfWidth) return poly;
                // The half-plane beside the path, on the side the polygon's centre lies.
                P2 anchor = found ? closest : cc;
                Nearest(anchor, out _, out var dir, out _);
                var n = dir.Right;
                if (P2.Dot(centre - anchor, n) < 0) n = n * -1;
                poly = Poly.Clip(poly, anchor + n * halfWidth, n);
            }
            return poly.Count >= 3 ? poly : new List<P2>();
        }
    }
}
