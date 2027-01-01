using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>The share of a driven route on which any part of the bus is in the opposing lane (a model: the autopilot).</summary>
public static class LaneShare
{
    /// <summary>The autopilot strays a few centimetres from its line; the line itself is held to <see cref="LaneRule.ToleranceM"/>.</summary>
    public const double DrivenToleranceM = 0.1;


    public static (int Wrong, int Looked, double WorstM) Drive(PlannedRoute route, Depot bus)
    {
        var city = City.Shared;
        var lanes = new LaneRule(city.Graph, Carriageway.For(city.Plan));
        var junctions = route.JunctionsM;
        var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, bus.HalfLength, bus.HalfWidth, bus.Profile.RearAxleM);
        var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(x => x.Shelter).Select(x => x.Site).ToList());
        var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
        follower.Sequential = true;
        follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
        follower.AutoSteer = true; follower.TargetSpeedMps = 3.5f;
        int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), wrong = 0, looked = 0;
        double worst = 0, worstAt = 0;
        while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
        {
            follower.Step();
            if (ticks % 6 != 0) continue;
            var box = follower.Box;
            box.Point(0, 1, out float fx, out float fz); box.Point(0, -1, out float bx, out float bz);
            var heading = new P2(fx - bx, fz - bz).Normalized;
            int first = 0, last;
            while (first < junctions.Length && junctions[first] < follower.RouteDistanceM - 40) first++;
            for (last = first; last < junctions.Length && junctions[last] <= follower.RouteDistanceM + 40; last++) { }
            double into = 0;
            int parts = (int)Math.Ceiling(box.HalfLength * 2);
            for (int k = 0; k <= parts; k++)
                foreach (float side in new[] { -1f, 1f })
                {
                    box.Point(side * box.HalfWidth, box.HalfLength * (2f * k / parts - 1f), out float x, out float z);
                    into = Math.Max(into, lanes.Into(new P2(x, z), heading, route.Arcs, first, last));
                }
            looked++;
            if (into > DrivenToleranceM) wrong++;
            if (into > worst) { worst = into; worstAt = follower.RouteDistanceM; }
        }
        if (worst > LaneRule.ToleranceM) NUnit.Framework.TestContext.Progress.WriteLine($"lane: {wrong} of {looked} samples over {DrivenToleranceM} m, worst {worst:0.00} m at {worstAt:0} of {route.LengthM:0} m, junctions {string.Join(" ", junctions.Where(j => Math.Abs(j - worstAt) < 60).Select(j => $"{j:0}"))}");
        return (wrong, looked, worst);
    }
}
