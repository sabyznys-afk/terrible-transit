using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>Immutable-by-convention baked chunk: dense centerline polyline + stop positions. No UnityEngine.</summary>
    public sealed class ChunkData
    {
        public string Id; public int Stage;
        public Float3[] Points;          // dense centerline, >= 2 points, ~2.5 m apart when generated
        public float[] Stops;            // t in [0,1], ascending
        float[] _cum;

        public float Length { get { Ensure(); return _cum[_cum.Length - 1]; } }
        internal float[] Cumulative { get { Ensure(); return _cum; } }

        void Ensure()
        {
            if (_cum != null) return;
            var c = new float[Points.Length];
            for (int i = 1; i < Points.Length; i++) c[i] = c[i - 1] + RouteMath.Distance(Points[i - 1], Points[i]);
            _cum = c;
        }

        /// <summary>FNV-1a over id, stage, quantised (1 mm) points and stops: stable across machines.</summary>
        public uint ContentHash()
        {
            uint h = 2166136261u;
            void Mix(int v) { unchecked { for (int k = 0; k < 4; k++) { h ^= (uint)((v >> (8 * k)) & 0xFF); h *= 16777619u; } } }
            foreach (char ch in Id ?? "") Mix(ch);
            Mix(Stage);
            foreach (var p in Points) { Mix((int)MathF.Round(p.X * 1000f)); Mix((int)MathF.Round(p.Y * 1000f)); Mix((int)MathF.Round(p.Z * 1000f)); }
            foreach (var s in Stops) Mix((int)MathF.Round(s * 10000f));
            return h;
        }

        public RoutePoint Sample(float t)
        {
            Ensure();
            t = float.IsNaN(t) ? 0f : Math.Min(1f, Math.Max(0f, t));
            float d = t * Length;
            int lo = 0, hi = _cum.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (_cum[mid] <= d) lo = mid; else hi = mid; }
            float seg = _cum[hi] - _cum[lo]; float u = seg > 1e-6f ? (d - _cum[lo]) / seg : 0f;
            var tan = SegmentDir(lo);
            var prev = SegmentDir(Math.Max(0, lo - 1)); var next = SegmentDir(Math.Min(Points.Length - 2, lo + 1));
            float curv = RouteMath.AngleRad(prev, next) / Math.Max(0.001f, 3f * Math.Max(seg, 0.001f));
            return new RoutePoint { Position = Float3.Lerp(Points[lo], Points[hi], u), Tangent = tan, Up = new Float3(0, 1, 0), Curvature = curv };
        }

        Float3 SegmentDir(int i) => RouteMath.Normalize(Points[i + 1] - Points[i]);
        public Float3 StartTangent => SegmentDir(0);
        public Float3 EndTangent => SegmentDir(Points.Length - 2);
    }

    static class RouteMath
    {
        public static float Distance(Float3 a, Float3 b) => MathF.Sqrt((b - a).SqrMagnitude);
        public static Float3 Normalize(Float3 v) { float m = MathF.Sqrt(v.SqrMagnitude); return m < 1e-9f ? new Float3(0, 0, 1) : v * (1f / m); }
        public static float Dot(Float3 a, Float3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static float AngleRad(Float3 a, Float3 b) => MathF.Acos(Math.Min(1f, Math.Max(-1f, Dot(a, b))));
    }
}