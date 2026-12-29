using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Between a planned route (CityGen, DR-0029) and what the game already drives: the chunks of a <see cref="RouteSource"/>,
    /// and the free-driving world as the judge of where a bus fits. Pure C#. Nothing in the game calls it yet.
    /// </summary>
    public static class RoadScenarioDrive
    {
        /// <summary>Half sizes of the city bus's footprint in metres: its layout file says 7.11 long, with a little over.</summary>
        public const float HalfLengthM = 7.25f, HalfWidthM = 1.275f;
        /// <summary>
        /// Room asked for on each side beyond the body: a driver does not hold the line exactly. With none, the autopilot
        /// hit the posts of one corner by the river bridge.
        /// </summary>
        public const float SideRoomM = 0.5f;

        /// <summary>Whether a bus driven along a line touches nothing that is solid. The city's flat rectangle counts, water does not.</summary>
        public static Func<IReadOnlyList<P2>, bool> PathFree(RoamWorld world, float halfLength = HalfLengthM, float halfWidth = HalfWidthM + SideRoomM)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            return line =>
            {
                if (line.Count < 2) return true;
                var path = new Path2(line);
                for (double s = 0; ; s += 0.75)
                {
                    double at = Math.Min(s, path.Length);
                    var p = path.At(at, out var direction);
                    var box = new RoamBox((float)p.X, (float)p.Z, halfWidth, halfLength, (float)Math.Atan2(direction.X, direction.Z));
                    if (!world.Free(box)) return false;
                    if (at >= path.Length) return true;
                }
            };
        }

        /// <summary>
        /// The route cut into the 150 m chunks every consumer of a route reads. The last one is shorter, which
        /// <see cref="RouteSource.Validate"/> (an authoring check) would report.
        /// </summary>
        public static List<ChunkData> Chunks(PlannedRoute route, int stage = 1)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            const double Chunk = RouteConstants.ChunkLengthMeters;
            var path = new Path2(route.Line);
            int count = Math.Max(1, (int)Math.Ceiling((path.Length - 1) / Chunk));
            var chunks = new List<ChunkData>(count);
            for (int c = 0; c < count; c++)
            {
                double from = c * Chunk, to = c == count - 1 ? path.Length : from + Chunk;
                var points = new List<Float3> { Flat(path.At(from, out _)) };
                double s = 0;
                for (int i = 0; i < path.Points.Count; i++)
                {
                    if (i > 0) s += P2.Distance(path.Points[i - 1], path.Points[i]);
                    if (s > from + 0.05 && s < to - 0.05) points.Add(Flat(path.Points[i]));
                }
                points.Add(Flat(path.At(to, out _)));
                var chunk = new ChunkData { Id = route.ScenarioId + "-" + route.Seed + "-" + c.ToString("00"), Stage = stage, Points = points.ToArray() };
                var stops = new List<float>();
                foreach (var stop in route.Stops)
                    if (stop.DistanceM >= from && (stop.DistanceM < to || c == count - 1))
                        stops.Add((float)Math.Min(1, (stop.DistanceM - from) / (to - from)));
                chunk.Stops = stops.ToArray();
                chunks.Add(chunk);
            }
            return chunks;
        }

        public static RouteSource Source(PlannedRoute route) => new RouteSource("road-graph-" + route.ScenarioId + "-" + route.Seed, Chunks(route));

        static Float3 Flat(P2 p) => new Float3((float)p.X, 0f, (float)p.Z);
    }
}
