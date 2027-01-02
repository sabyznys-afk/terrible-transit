using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>A bus as the line planner needs it: the same numbers free driving gets.</summary>
    public readonly struct TransitBus
    {
        public readonly string Id;
        public readonly HandlingProfile Profile;
        public readonly float HalfLength, HalfWidth;
        public TransitBus(string id, HandlingProfile profile, float halfLength, float halfWidth)
        {
            Id = id; Profile = profile; HalfLength = halfLength; HalfWidth = halfWidth;
        }
    }

    /// <summary>A line as planned over one city: the streets, the stops with the line's names, and the planner for its navigator.</summary>
    public sealed class TransitPlan
    {
        public TransitLine Line;
        public PlannedRoute Route;
        public RoadPlanner Planner;
        /// <summary>The largest footprint of the line's buses: stops are placed clear of it.</summary>
        public float HalfLength, HalfWidth;
    }

    /// <summary>
    /// Plans the fixed lines. A line is planned once for all its buses together: the tightest corner any of them can take, the
    /// longest and widest body. So every allowed bus drives the same streets, and it does not depend on which bus is chosen.
    /// A line also never drives a body up onto the first road's raised pavement. Pure C#.
    /// </summary>
    public static class TransitNetwork
    {
        /// <summary>A body may hang this far past the carriageway's edge (the kerbstone's width plus a little) before it counts.</summary>
        public const double KerbSlackM = 0.3;

        /// <summary>
        /// Whether a body driven along a line stays off the raised pavement: the first road's, the only ground in the city
        /// that stands above the street. Where another street crosses, the pavement is open.
        /// </summary>
        public static Func<IReadOnlyList<P2>, bool> PavementFree(CityPlan city, float halfLength, float halfWidth)
        {
            var street = new Path2(city.Roads[0].Points);
            double reach = CityGround.RoadHalfM + CityGround.WalkWidthM + halfLength + halfWidth;
            double minX = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue, minZ = double.MaxValue;
            foreach (var p in street.Points)
            {
                minX = Math.Min(minX, p.X - reach); maxX = Math.Max(maxX, p.X + reach);
                minZ = Math.Min(minZ, p.Z - reach); maxZ = Math.Max(maxZ, p.Z + reach);
            }
            return line =>
            {
                if (line.Count < 2) return true;
                var path = new Path2(line);
                if (!(path.Length >= 0 && path.Length < 1e7)) return false;
                for (double s = 0; ; s += 0.75)
                {
                    double at = Math.Min(s, path.Length);
                    var p = path.At(at, out var way);
                    if (p.X >= minX && p.X <= maxX && p.Z >= minZ && p.Z <= maxZ && street.Distance(p) < reach)
                    {
                        var box = new RoamBox((float)p.X, (float)p.Z, halfWidth, halfLength, (float)Math.Atan2(way.X, way.Z));
                        for (int f = -4; f <= 4; f++)
                        {
                            box.Point(-box.HalfWidth, f * box.HalfLength / 4f, out float lx, out float lz);
                            box.Point(box.HalfWidth, f * box.HalfLength / 4f, out float rx, out float rz);
                            if (OnPavement(city, street, new P2(lx, lz)) || OnPavement(city, street, new P2(rx, rz))) return false;
                        }
                    }
                    if (at >= path.Length) return true;
                }
            };
        }

        /// <summary>Whether a point is on the raised pavement of the first road.</summary>
        public static bool OnPavement(CityPlan city, Path2 street, P2 at)
        {
            double from = street.Distance(at);
            return from > CityGround.RoadHalfM + KerbSlackM && from < CityGround.RoadHalfM + CityGround.WalkWidthM && !CityGround.Junction(city, at);
        }

        /// <summary>The planner for a line, or null when a bus of the line is not known to the caller.</summary>
        /// <param name="world">The solid world of the city as built for its first road.</param>
        /// <param name="bus">The bus of a depot id.</param>
        public static TransitPlan Plan(TransitLine line, CityPlan city, RoadGraph graph, RoamWorld world, Func<string, TransitBus> bus)
        {
            double min = 0, comfort = 0;
            float halfLength = 0, halfWidth = 0;
            double rearAxle = 0, wheelbase = 0, maxSteer = 90;
            foreach (var id in line.Buses)
            {
                var b = bus(id);
                if (b.Profile == null) return null;
                var own = RoadScenarioDrive.Options(b.Profile, null);
                min = Math.Max(min, own.MinRadiusM);
                comfort = Math.Max(comfort, own.TurnRadiusM);
                halfLength = Math.Max(halfLength, b.HalfLength);
                halfWidth = Math.Max(halfWidth, b.HalfWidth);
                rearAxle = Math.Max(rearAxle, b.Profile.RearAxleM);
                wheelbase = Math.Max(wheelbase, b.Profile.WheelbaseM);
                maxSteer = Math.Min(maxSteer, b.Profile.MaxSteerDeg);
            }
            var solid = RoadScenarioDrive.PathFree(world, halfLength + RoadScenarioDrive.LengthSlackM, halfWidth + RoadScenarioDrive.SideRoomM, (float)rearAxle);
            var level = PavementFree(city, halfLength, halfWidth);
            var options = new PlannerOptions
            {
                MinRadiusM = min, TurnRadiusM = comfort, TurnPenaltyM = line.TurnPenaltyM,
                PathFree = path => solid(path) && level(path),
                // as for free driving: every corner of a line is one the longest of its buses takes without leaving the road
                Road = Carriageway.For(city),
                Body = new BusFootprint(halfLength + RoadScenarioDrive.LengthSlackM, halfWidth, rearAxle, wheelbase, maxSteer)
            };
            var planner = new RoadPlanner(graph, options, city.Landmarks, city.Masterplan);
            var route = RoadScenarioDrive.PlanFitting(planner, line.Scenario(), line.Seed);
            if (route == null) return null;
            Name(route, line);
            return new TransitPlan { Line = line, Route = route, Planner = planner, HalfLength = halfLength, HalfWidth = halfWidth };
        }

        // the line's own stop names, on the stops and in what the navigator knows
        static void Name(PlannedRoute route, TransitLine line)
        {
            int said = 0;
            for (int i = 0; i < route.Stops.Count; i++)
            {
                var stop = route.Stops[i];
                stop.Name = line.Stops[i].Name;
                route.Stops[i] = stop;
            }
            for (int i = 0; i < route.Turns.Count && said < line.Stops.Count; i++)
                if (route.Turns[i].Kind == TurnKind.Stop)
                    route.Turns[i] = new Maneuver(TurnKind.Stop, route.Turns[i].DistanceM, line.Stops[said++].Name);
        }
    }
}
