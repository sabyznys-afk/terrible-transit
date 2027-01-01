using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>The follower of a generated line: it cannot jump ahead where the line crosses or repeats itself.</summary>
public sealed class ScenarioMatchTests
{
    // up the x = 0 street to z 200, round a block, along the same stretch a second time the same way, and on
    static readonly P2[] Lap = { new P2(0, 0), new P2(0, 200), new P2(80, 200), new P2(80, 20), new P2(0, 20), new P2(0, 300) };

    static BusRouteFollower Follower(out Path2 path)
    {
        path = new Path2(Lap.ToList());
        var line = new List<P2>();
        for (double s = 0; s < path.Length; s += 3) line.Add(path.At(s, out _));
        line.Add(Lap[Lap.Length - 1]);
        var route = RoadScenarioDrive.Source(new PlannedRoute { ScenarioId = "lap", Line = line, Stops = new List<PlannedStop>() });
        var bus = BusRouteFollower.ForProfile(route, HandlingProfiles.City);
        bus.Sequential = true;
        bus.EnableFreeRoam(new RoamWorld(-300, 300, -100, 500, null), 7.25f, 1.275f);
        return bus;
    }

    [Test]
    public void AStretchDrivenTwiceIsTheFirstPassFirst()
    {
        var bus = Follower(out _);
        Assert.IsTrue(bus.PlaceAt(0, 40, 0));
        Assert.Less(bus.RouteDistanceM, 60f);
    }

    [Test]
    public void StandingFurtherAlongTheLineIsNotProgress()
    {
        var bus = Follower(out _);
        bus.AutoSteer = false;
        Assert.IsTrue(bus.PlaceAt(80, 100, 180));              // the far side of the block, 380 m on
        for (int i = 0; i < 60; i++) bus.Step();
        Assert.Less(bus.RouteDistanceM, 60f);
        Assert.Greater(bus.OffRoadM, 50f);
    }

    [Test]
    public void DrivingAlongAFurtherStretchRejoinsThereButNotPastTheLimit()
    {
        var limited = Follower(out _);
        limited.RejoinLimitM = 200f;
        var free = Follower(out _);
        foreach (var bus in new[] { limited, free })
        {
            bus.AutoSteer = false;
            Assert.IsTrue(bus.PlaceAt(80, 150, 180));
        }
        limited.TargetSpeedMps = free.TargetSpeedMps = 3f;
        for (int i = 0; i < 1200; i++) { limited.Step(); free.Step(); }
        Assert.Greater(free.OdometerM, BusRouteFollower.RejoinDriveM + 5f, "it drove");
        Assert.Greater(free.RouteDistanceM, 300f);
        Assert.Less(limited.RouteDistanceM, 60f);
    }

    [Test]
    public void TheAutopilotDrivesTheWholeLapInOrder()
    {
        var bus = Follower(out var path);
        bus.AutoSteer = true; bus.TargetSpeedMps = 3f;
        float furthest = 0f, jump = 0f;
        for (int i = 0; i < 60 * 600 && !bus.AtEnd; i++)
        {
            bus.Step();
            jump = Math.Max(jump, bus.RouteDistanceM - furthest); furthest = Math.Max(furthest, bus.RouteDistanceM);
        }
        Assert.Less(jump, 6f);
        Assert.Greater(furthest, (float)path.Length - 25f);
    }
}

/// <summary>The navigator over a planned route: corners said, leaving it noticed, a way back found, the route untouched.</summary>
public sealed class RouteGuideTests
{
    static (RoadPlanner Planner, PlannedRoute Route) Planned()
    {
        var planner = Depot.Planner("mini");
        return (planner, RoadScenarioDrive.PlanFitting(planner, RoadScenarios.All[0], 1));
    }

    [Test]
    public void OnTheRouteItSaysTheNextCorner()
    {
        var (planner, route) = Planned();
        var guide = new RouteGuide(planner, route);
        var path = new Path2(route.Line);
        var at = path.At(5, out var way);
        guide.Update(at, way, 5, 0);
        Assert.IsFalse(guide.Off);
        Assert.IsFalse(guide.Against);
        var turn = route.Turns.First(t => t.DistanceM > 5 && t.Kind != TurnKind.Stop);
        var first = route.Turns.First(t => t.DistanceM > 5);
        if (first.Kind == turn.Kind) Assert.AreEqual(turn.Kind, guide.Next);
        guide.Update(at, way * -1, 5, 1);
        Assert.IsTrue(guide.Against);
    }

    [Test]
    public void AWrongTurnGetsAWayBackToTheSameRoute()
    {
        var (planner, route) = Planned();
        var hash = route.Hash; int points = route.Line.Count;
        var path = new Path2(route.Line);
        int found = 0, tried = 0, near = 0;
        for (double s = 200; s < path.Length - 200; s += 150)
        {
            // a street the bus fits and the route does not use, near this point of it
            var here = path.At(s, out _);
            var graph = planner.Graph;
            int arc = Enumerable.Range(0, graph.ArcCount).FirstOrDefault(a =>
                !route.Arcs.Contains(a) && !route.Arcs.Contains(RoadGraph.Twin(a)) && planner.ArcOpen(a)
                && P2.Distance(graph.Points(a)[graph.Points(a).Count / 2], here) is double d && d > 30 && d < 120);
            var lane = new Path2(graph.Points(arc).ToList());
            var at = lane.At(lane.Length / 2, out var heading);
            var guide = new RouteGuide(planner, route);
            if (RouteGuide.Distance(path, at, s, out _) <= RouteGuide.OffRouteM) continue;
            tried++;
            guide.Update(at, heading, s, 0);
            Assert.IsTrue(guide.Off, "at " + s);
            if (guide.WayBack == null) continue;
            found++;
            var back = guide.WayBack.Line;
            if (P2.Distance(back[0], at) < 12) near++;
            else TestContext.Progress.WriteLine($"way back at {s} starts {P2.Distance(back[0], at):0} m away, on the nearest connected street");
            Assert.Less(RouteGuide.Distance(path, back[back.Count - 1], s + RouteGuide.RejoinAheadM, out _), 8, "ends on the route, at " + s);
            var on = path.At(s, out var way);
            guide.Update(on, way, s, 10);
            Assert.IsFalse(guide.Off);
            Assert.IsNull(guide.WayBack);
        }
        TestContext.Progress.WriteLine($"way back found {found} of {tried}");
        Assert.Greater(tried, 5);
        Assert.GreaterOrEqual(found, tried - 1);
        // Was three in four before the lane rule: fewer corners may be taken, so more wrong turns end where there is no way on
        Assert.GreaterOrEqual(near, found * 2 / 3, "the way back starts where the bus is");
        Assert.AreEqual(hash, route.Hash);
        Assert.AreEqual(points, route.Line.Count);
    }
}
