using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>A top-down plan of a city as raw RGB pixels, north up. Used to compare seeds and to review a plan.</summary>
    public static class CityMap
    {
        static readonly uint[] DistrictColors =
            { 0xC9684B, 0xEED9A4, 0x7D9BB5, 0xE2A98E, 0xA3B899, 0x8A8580, 0x5C9188, 0xB4B0A8 };

        public static byte[] Render(CityPlan city, double metresPerPixel, out int width, out int height)
        {
            var plan = city.Masterplan;
            double minX = plan.MinX - 40, minZ = plan.MinZ - 40;
            width = (int)Math.Ceiling((plan.MaxX + 40 - minX) / metresPerPixel);
            height = (int)Math.Ceiling((plan.MaxZ + 40 - minZ) / metresPerPixel);
            var pixels = new byte[width * height * 3];
            var canvas = new Canvas(pixels, width, height, minX, minZ, metresPerPixel);

            canvas.Fill(Poly.Rect(minX, minZ, plan.MaxX + 40, plan.MaxZ + 40), 0x9BBF78);
            canvas.Fill(Poly.Rect(plan.MinX, plan.MinZ, plan.MaxX, plan.MaxZ), 0xDAD5CB);
            foreach (var b in city.Blocks)
                canvas.Fill(b.Outline, b.Use == BlockUse.Park ? 0x8CB86Au : b.Use == BlockUse.Square ? 0xCFC6B0u : Tint((int)b.District));
            var river = plan.River();
            canvas.Stroke(river.Points, plan.RiverHalfWidth * 2, 0x6FA8C4);
            canvas.Fill(Poly.Rect(plan.MinX, plan.RailZ - 6, plan.MaxX, plan.RailZ + 6), 0x6B5F55);
            foreach (var road in city.Roads)
                canvas.Stroke(road.Points, road.Width, road.Class == RoadClass.Route ? 0x05757Fu : 0x5D6470u);
            foreach (var b in city.Buildings)
            {
                var color = b.Landmark ? 0x2F343Du : Shade(DistrictColors[(int)b.District], Math.Max(0.45, 1.05 - b.Height / 190.0));
                canvas.Fill(new List<P2>(b.Footprint.Corners()), color);
            }
            foreach (var p in city.Props)
                if (p.Kind == PropKind.TreeRound || p.Kind == PropKind.TreeTall || p.Kind == PropKind.ForestTree)
                    canvas.Fill(Poly.Rect(p.At.X - 1.5, p.At.Z - 1.5, p.At.X + 1.5, p.At.Z + 1.5), 0x4F7A3A);
            return pixels;
        }

        static uint Tint(int district)
        {
            uint c = DistrictColors[district];
            uint Mix(int shift) => (uint)(((c >> shift) & 255) * 0.3 + ((0xDAD5CBu >> shift) & 255) * 0.7);
            return Mix(16) << 16 | Mix(8) << 8 | Mix(0);
        }

        static uint Shade(uint c, double k)
        {
            uint Part(int shift) => (uint)Math.Min(255, ((c >> shift) & 255) * k);
            return Part(16) << 16 | Part(8) << 8 | Part(0);
        }

        readonly struct Canvas
        {
            readonly byte[] _p; readonly int _w, _h; readonly double _x0, _z0, _scale;
            public Canvas(byte[] p, int w, int h, double x0, double z0, double scale) { _p = p; _w = w; _h = h; _x0 = x0; _z0 = z0; _scale = scale; }

            public void Fill(List<P2> poly, uint color)
            {
                if (poly.Count < 3) return;
                double minZ = double.MaxValue, maxZ = double.MinValue;
                foreach (var v in poly) { minZ = Math.Min(minZ, v.Z); maxZ = Math.Max(maxZ, v.Z); }
                int row0 = Math.Max(0, (int)((minZ - _z0) / _scale)), row1 = Math.Min(_h - 1, (int)((maxZ - _z0) / _scale));
                for (int row = row0; row <= row1; row++)
                {
                    double z = _z0 + (row + 0.5) * _scale, lo = double.MaxValue, hi = double.MinValue;
                    for (int i = 0; i < poly.Count; i++)
                    {
                        P2 a = poly[i], b = poly[(i + 1) % poly.Count];
                        if ((a.Z <= z) == (b.Z <= z)) continue;
                        double x = a.X + (b.X - a.X) * (z - a.Z) / (b.Z - a.Z);
                        lo = Math.Min(lo, x); hi = Math.Max(hi, x);
                    }
                    if (lo > hi) continue;
                    int col0 = Math.Max(0, (int)Math.Round((lo - _x0) / _scale)), col1 = Math.Min(_w - 1, (int)Math.Round((hi - _x0) / _scale) - 1);
                    for (int col = col0; col <= col1; col++)
                    {
                        int at = ((_h - 1 - row) * _w + col) * 3;
                        _p[at] = (byte)(color >> 16); _p[at + 1] = (byte)(color >> 8); _p[at + 2] = (byte)color;
                    }
                }
            }

            public void Stroke(List<P2> points, double width, uint color)
            {
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    var n = (points[i + 1] - points[i]).Normalized.Right * (width * 0.5);
                    Fill(new List<P2> { points[i] - n, points[i + 1] - n, points[i + 1] + n, points[i] + n }, color);
                }
            }
        }
    }
}
