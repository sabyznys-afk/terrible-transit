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
    /// and the free-driving world as the judge of where a bus fits. Pure C#.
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
        /// <summary>Added to a layout's half length: the drawn body is a little longer than the cabin.</summary>
        public const float LengthSlackM = 0.14f;
        /// <summary>
        /// Kept above the bus's tightest circle, and the radius a corner gets where there is room. The comfort slack is the
        /// steering a long bus keeps in hand to come back to the line: with 0.75 the highway coach met a building in one S-bend
        /// on 6 of 30 routes. Only that coach is wide enough in its turn for the slack to count.
        /// </summary>
        public const double RadiusSlackM = 0.2, ComfortRadiusM = 15, ComfortSlackM = 2.5;
        /// <summary>How many seeds are tried before a line is refused for a bus.</summary>
        public const int SeedTries = 8;
        // half the width of the route's own street; a stop on a wider street has its shelter moved out with the kerb
        const double RoadHalfWidthM = 3.8;

        /// <summary>
        /// The generated lines a bus is not offered, by <see cref="HandlingProfile.Id"/>. No route of theirs keeps its whole body
        /// off the kerbs and out of the opposing lane: these buses cannot turn between two-lane streets of 7 to 10 m without
        /// using the other lane. Worked out from the .NET model; the tests fail if a listed pair gains a route or an unlisted
        /// one loses it.
        /// </summary>
        public static readonly IReadOnlyList<(string Line, string Bus)> NotOffered = new[]
        {
            ("old_town", "city"), ("north_run", "city"), ("east_side", "city"),
            ("old_town", "regional"), ("north_run", "regional"), ("east_side", "regional"),
            ("old_town", "highway"), ("north_run", "highway"), ("east_side", "highway"),
            ("old_town", "party"), ("north_run", "party"), ("east_side", "party")
        };

        public static bool Offered(string line, HandlingProfile bus)
        {
            foreach (var pair in NotOffered)
                if (pair.Line == line && pair.Bus == bus.Id) return false;
            return true;
        }

        /// <summary>The tightest circle of a bus, standing: wheelbase over the tangent of full lock.</summary>
        public static double TightestRadiusM(HandlingProfile bus) => bus.WheelbaseM / Math.Tan(bus.MaxSteerDeg * Math.PI / 180.0);

        /// <summary>The planner's limits for one bus: no bend of the middle's line tighter than the bus can steer.</summary>
        public static PlannerOptions Options(HandlingProfile bus, Func<IReadOnlyList<P2>, bool> pathFree)
        {
            double tight = TightestRadiusM(bus);      // of the rear axle; the middle runs a little wider
            double min = Math.Sqrt(tight * tight + bus.RearAxleM * bus.RearAxleM) + RadiusSlackM;
            return new PlannerOptions { MinRadiusM = min, TurnRadiusM = Math.Max(ComfortRadiusM, min + ComfortSlackM), PathFree = pathFree };
        }

        /// <summary>The half width a free-driving bus is given: its cabin's half width and the body round it.</summary>
        public static float BodyHalfWidth(float layoutHalfWidth) => layoutHalfWidth + 0.095f;

        /// <summary>The planner for a bus of this size over the city's streets.</summary>
        /// <param name="world">The solid world of the city as built for its first road.</param>
        /// <param name="halfLength">The half length of the bus's layout, and <paramref name="halfWidth"/> the half width it drives with.</param>
        public static RoadPlanner Planner(CityPlan city, RoadGraph graph, RoamWorld world, HandlingProfile bus, float halfLength, float halfWidth)
        {
            var options = Options(bus, PathFree(world, halfLength + LengthSlackM, halfWidth + SideRoomM, bus.RearAxleM));
            options.Road = Carriageway.For(city);
            options.Body = Body(bus, halfLength, halfWidth);
            return new RoadPlanner(graph, options, city.Landmarks, city.Masterplan);
        }

        /// <summary>The bus of a profile and layout as the planner and the tests sweep it.</summary>
        public static BusFootprint Body(HandlingProfile bus, float halfLength, float halfWidth) =>
            new BusFootprint(halfLength + LengthSlackM, halfWidth, bus.RearAxleM, bus.WheelbaseM, bus.MaxSteerDeg);

        /// <summary>The seed of the n-th try; the first is the seed itself. Never zero, which means "no route seed".</summary>
        public static int SeedFor(int seed, int attempt)
        {
            int s = unchecked(seed + attempt * 1000003);
            return s == 0 ? 1 : s;
        }

        /// <summary>A route for the seed, or for one of the seeds after it; null when the bus does not fit the scenario.</summary>
        public static PlannedRoute PlanFitting(RoadPlanner planner, RouteScenario scenario, int seed, int tries = SeedTries)
        {
            for (int attempt = 0; attempt < tries; attempt++)
            {
                var route = planner.Plan(scenario, SeedFor(seed, attempt));
                if (route != null) return route;
            }
            return null;
        }

        /// <summary>One stop of a planned route as it is built in the street.</summary>
        public struct ScenarioStop
        {
            public float DistanceM;
            /// <summary>The middle of the street beside the stop (moved out on a wide street) and the way the route runs.</summary>
            public StopSite Site;
            /// <summary>There is room for a shelter and its bench; else only a flag stands here.</summary>
            public bool Shelter;
        }

        /// <summary>
        /// Where the stops of a planned route stand. A shelter is put only where it overlaps nothing solid and the bus, driven
        /// along the whole route, does not touch it: an accepted route stays drivable with its stops built.
        /// </summary>
        public static List<ScenarioStop> Stops(RoadGraph graph, PlannedRoute route, RoamWorld world, float halfLength, float halfWidth,
                                               float rearAxleM = 3f)
        {
            var path = new Path2(route.Line);
            // a line without a finite length would never reach its end: refuse it instead of looping
            if (!(path.Length >= 0 && path.Length < 1e7)) throw new ArgumentException("route line has no finite length", nameof(route));
            var buses = new List<RoamBox>();
            foreach (var pose in BodyTrack.Trace(path, new BusFootprint(halfLength, halfWidth, rearAxleM, 1, 90), 0.75))
                buses.Add(Box(pose, halfLength + LengthSlackM, halfWidth + SideRoomM));
            var list = new List<ScenarioStop>(route.Stops.Count);
            foreach (var stop in route.Stops)
            {
                double extra = Math.Max(0, graph.EdgeOf(stop.Arc).Width * 0.5 - RoadHalfWidthM);
                var item = new ScenarioStop { DistanceM = (float)stop.DistanceM };
                foreach (double along in new[] { 0.0, 3, -3, 6, -6 })
                {
                    var p = path.At(Math.Max(0, Math.Min(path.Length, stop.DistanceM + along)), out var way);
                    var at = p - way.Right * CityGenerator.StreetOffsetFromRoute + way.Right * extra;
                    var site = new StopSite(at, Math.Atan2(way.X, way.Z) * 180 / Math.PI);
                    if (along == 0) item.Site = site;
                    var box = FreeRoamCity.ShelterBox(site);
                    var bench = FreeRoamCity.BenchBox(site);
                    bool free = world.Free(box) && world.Free(bench);
                    for (int i = 0; free && i < buses.Count; i++) free = !buses[i].Overlaps(box) && !buses[i].Overlaps(bench);
                    if (!free) continue;
                    item.Site = site; item.Shelter = true;
                    break;
                }
                list.Add(item);
            }
            return list;
        }

        /// <summary>Whether a bus driven along a line touches nothing that is solid. The city's flat rectangle counts, water does not.</summary>
        public static Func<IReadOnlyList<P2>, bool> PathFree(RoamWorld world, float halfLength = HalfLengthM, float halfWidth = HalfWidthM + SideRoomM,
                                                             float rearAxleM = 3f)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            return line =>
            {
                if (line.Count < 2) return true;
                var path = new Path2(line);
                // a line without a finite length would never reach its end: it is not drivable
                if (!(path.Length >= 0 && path.Length < 1e7)) return false;
                foreach (var pose in BodyTrack.Trace(path, new BusFootprint(halfLength, halfWidth, rearAxleM, 1, 90), 0.75))
                    if (!world.Free(Box(pose, halfLength, halfWidth))) return false;
                return true;
            };
        }

        static RoamBox Box(in BodyPose pose, float halfLength, float halfWidth) =>
            new RoamBox((float)pose.Middle.X, (float)pose.Middle.Z, halfWidth, halfLength, (float)Math.Atan2(pose.Heading.X, pose.Heading.Z));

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
