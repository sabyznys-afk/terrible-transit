using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Where the walkers go on the route's two pavements, so that they pass the shelter, benches, posts and walls instead of
    /// walking through them. Worked out once per city into two tables along the street; asking is a lookup. No colliders.
    /// Distances are metres from the middle of the street. Pure C#.
    /// </summary>
    public sealed class WalkLanes
    {
        /// <summary>Half the room a person takes, the length of a table entry, and how sharply a lane may move aside.</summary>
        public const double BodyRadius = 0.25, BinM = 0.5, AsideMPerM = 0.5;
        /// <summary>The line street detail leaves clear (<see cref="StreetDetail"/>), and the whole pavement, both for a person's middle.</summary>
        public const double ClearFrom = StreetDetail.WalkFrom + BodyRadius, ClearTo = StreetDetail.WalkTo - BodyRadius;
        public const double Inner = CityGround.RoadHalfM + CityGround.KerbStoneM + BodyRadius, Outer = StreetGround.PavementEdge - BodyRadius;

        readonly float[][] _lo = new float[2][], _hi = new float[2][];

        /// <summary>
        /// Where the people waiting at a stop stand (DemoGame.WaitingSpot): this far right of the middle of the street, from a
        /// little ahead of the stop back along it.
        /// </summary>
        public const double QueueOut = 4.3, QueueAheadM = 3, QueueBackM = 6.5;

        /// <summary>Everything in a city that stands on or beside the route's pavements.</summary>
        public static List<OBB> Obstacles(CityPlan city, IReadOnlyList<StopSite> stops, IReadOnlyList<DetailSpec> details, IReadOnlyList<SignSpec> signs)
        {
            var list = new List<OBB>();
            foreach (var b in city.Buildings) list.Add(b.Footprint);
            foreach (var p in city.Props)
                switch (p.Kind)
                {
                    case PropKind.Car: list.Add(new OBB(p.At, 2.2 * p.Scale, 4.85 * p.Scale, p.Yaw)); break;
                    case PropKind.Bench: list.Add(new OBB(p.At, 1.82 * p.Scale, 0.65 * p.Scale, p.Yaw)); break;
                    case PropKind.Planter: list.Add(new OBB(p.At, 1.32 * p.Scale, 0.53 * p.Scale, p.Yaw)); break;
                    case PropKind.Lamp: list.Add(new OBB(p.At, 0.35, 0.35, p.Yaw)); break;
                    case PropKind.Bush: list.Add(new OBB(p.At, 0.9 * p.Scale, 0.9 * p.Scale, p.Yaw)); break;
                    default: list.Add(new OBB(p.At, 0.45 * p.Scale, 0.45 * p.Scale, p.Yaw)); break;       // trunks
                }
            if (details != null)
                foreach (var d in details)
                    if (!d.Flat && d.Y < 1) list.Add(d.Footprint);
            if (signs != null)
                foreach (var s in signs)
                    if (s.Kind != SignKind.ShopFront && s.BaseY + s.Bottom < 2) list.Add(s.Footprint);       // higher hangs overhead
            if (stops != null)
                foreach (var stop in stops)
                {
                    double r = stop.Yaw * Math.PI / 180.0;
                    var forward = new P2(Math.Sin(r), Math.Cos(r));
                    list.Add(new OBB(stop.At - forward * FreeRoamCity.ShelterBack + forward.Right * FreeRoamCity.ShelterOut,
                        FreeRoamCity.ShelterDepth, FreeRoamCity.ShelterLength, stop.Yaw));
                    list.Add(new OBB(stop.At - forward * FreeRoamCity.StopBenchBack + forward.Right * StreetDetail.BenchOffset, 0.65, 1.82, stop.Yaw));
                    list.Add(new OBB(stop.At + forward * ((QueueAheadM - QueueBackM) * 0.5) + forward.Right * QueueOut, 0.5, QueueAheadM + QueueBackM, stop.Yaw));
                }
            return list;
        }

        public WalkLanes(Path2 street, IReadOnlyList<OBB> obstacles)
        {
            int bins = (int)Math.Ceiling(street.Length / BinM) + 1;
            var taken = new List<(double A, double B)>[2][];
            for (int side = 0; side < 2; side++) taken[side] = new List<(double, double)>[bins];

            const double Cell = 32;
            var near = new HashSet<long>();
            long Key(double x, double z) => ((long)(int)Math.Floor(x / Cell) << 32) ^ (uint)(int)Math.Floor(z / Cell);
            foreach (var p in street.Points)
                for (int i = -2; i <= 2; i++)
                    for (int k = -2; k <= 2; k++) near.Add(Key(p.X + i * Cell, p.Z + k * Cell));

            foreach (var box in obstacles)
            {
                if (!near.Contains(Key(box.Center.X, box.Center.Z))) continue;
                if (street.Distance(box.Center) > StreetGround.PavementEdge + box.Radius + BodyRadius) continue;
                double s0 = double.MaxValue, s1 = double.MinValue, d0 = double.MaxValue, d1 = double.MinValue;
                var c = box.Corners();
                for (int i = 0; i < 4; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        var p = c[i] + (c[(i + 1) % 4] - c[i]) * (k * 0.25);
                        street.Nearest(p, out var closest, out var dir, out var s);
                        double d = P2.Dot(p - closest, dir.Right);
                        s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); d0 = Math.Min(d0, d); d1 = Math.Max(d1, d);
                    }
                int from = Math.Max(0, (int)Math.Floor((s0 - BodyRadius) / BinM)), to = Math.Min(bins - 1, (int)Math.Ceiling((s1 + BodyRadius) / BinM));
                for (int side = 0; side < 2; side++)
                {
                    double a = (side == 0 ? -d1 : d0) - BodyRadius, b = (side == 0 ? -d0 : d1) + BodyRadius;
                    if (b <= Inner || a >= Outer) continue;
                    for (int n = from; n <= to; n++) (taken[side][n] ?? (taken[side][n] = new List<(double, double)>())).Add((a, b));
                }
            }

            for (int side = 0; side < 2; side++)
            {
                var lo = _lo[side] = new float[bins]; var hi = _hi[side] = new float[bins];
                for (int n = 0; n < bins; n++)
                {
                    Widest(taken[side][n], out double a, out double b);
                    lo[n] = (float)a; hi[n] = (float)b;
                }
                // ease into and out of every step aside
                float k = (float)(AsideMPerM * BinM);
                for (int n = 1; n < bins; n++) { lo[n] = Math.Max(lo[n], lo[n - 1] - k); hi[n] = Math.Min(hi[n], hi[n - 1] + k); }
                for (int n = bins - 2; n >= 0; n--) { lo[n] = Math.Max(lo[n], lo[n + 1] - k); hi[n] = Math.Min(hi[n], hi[n + 1] + k); }
                for (int n = 0; n < bins; n++)
                {
                    if (lo[n] <= hi[n]) continue;
                    if (hi[n] < ClearFrom) lo[n] = hi[n];
                    else if (lo[n] > ClearTo) hi[n] = lo[n];
                    else lo[n] = hi[n] = (lo[n] + hi[n]) * 0.5f;
                }
            }
        }

        // The part of the clear line that is free, else the free strip nearest to it.
        static void Widest(List<(double A, double B)> taken, out double lo, out double hi)
        {
            lo = ClearFrom; hi = ClearTo;
            if (taken == null) return;
            taken.Sort((p, q) => p.A.CompareTo(q.A));
            double at = Inner, best = double.MinValue, bestA = 0, bestB = -1;
            void Gap(double a, double b)
            {
                if (b < a) return;
                double shared = Math.Min(b, ClearTo) - Math.Max(a, ClearFrom);      // negative: how far from the line
                if (shared > best) { best = shared; bestA = a; bestB = b; }
            }
            foreach (var t in taken) { Gap(at, Math.Min(t.A, Outer)); at = Math.Max(at, t.B); }
            Gap(at, Outer);
            if (bestB < bestA) return;                          // walled off altogether: stay on the line
            lo = Math.Max(bestA, ClearFrom); hi = Math.Min(bestB, ClearTo);
            if (lo <= hi) return;
            lo = hi = bestB < ClearFrom ? bestB : bestA;
        }

        /// <summary>The distance from the middle of the street of somebody <paramref name="t"/> (0 kerb side .. 1) across the lane.</summary>
        public float Lateral(double along, int side, float t)
        {
            int s = side > 0 ? 1 : 0, last = _lo[s].Length - 1;
            double at = Math.Max(0, Math.Min(last, along / BinM));
            int n = (int)at, m = Math.Min(last, n + 1);
            float f = (float)(at - n);
            float lo = _lo[s][n] + (_lo[s][m] - _lo[s][n]) * f, hi = _hi[s][n] + (_hi[s][m] - _hi[s][n]) * f;
            return lo + (hi - lo) * Math.Max(0f, Math.Min(1f, t));
        }
    }
}
