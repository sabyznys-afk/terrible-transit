using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public sealed class RoadPlannerTests
{
    static RouteScenario Tour(int calls = 5) => new RouteScenario("tour", new P2(0, -40), new P2(0, 100),
        Enumerable.Range(0, calls).Select(i => new RouteCall(new P2(300, 300), 500)).ToArray()) { MinLegM = 150, MaxLegM = 900 };

    static RoadPlanner Planner(Func<IReadOnlyList<P2>, bool> free = null) =>
        new RoadPlanner(RoadGraph.Build(Streets.Grid(4)), new PlannerOptions { PathFree = free });

    [Test]
    public void TheSameSeedGivesTheSameRouteOnEveryMachineBuild()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            var host = Planner().Plan(Tour(), seed);
            var client = Planner().Plan(Tour(), seed);
            Assert.IsNotNull(host, "seed " + seed);
            Assert.AreEqual(host.Hash, client.Hash, "seed " + seed);
            CollectionAssert.AreEqual(host.Arcs, client.Arcs);
        }
    }

    [Test]
    public void SeedsGiveDifferentRoutes()
    {
        var planner = Planner();
        var hashes = new HashSet<string>(Enumerable.Range(1, 20).Select(s => planner.Plan(Tour(), s).Hash));
        Assert.GreaterOrEqual(hashes.Count, 15);
    }

    [Test]
    public void ARouteNeverTurnsBackOrDrivesTheSameLaneTwice()
    {
        var planner = Planner();
        var g = planner.Graph;
        for (int seed = 1; seed <= 20; seed++)
        {
            var route = planner.Plan(Tour(), seed);
            for (int i = 1; i < route.Arcs.Count; i++)
            {
                Assert.AreEqual(g.To(route.Arcs[i - 1]), g.From(route.Arcs[i]), "arcs must join");
                Assert.AreNotEqual(RoadGraph.Twin(route.Arcs[i - 1]), route.Arcs[i], "no U-turn");
            }
            CollectionAssert.AllItemsAreUnique(route.Arcs, "seed " + seed);
        }
    }

    [Test]
    public void StopsComeInDrivingOrderWithSensibleLegs()
    {
        var planner = Planner();
        for (int seed = 1; seed <= 20; seed++)
        {
            var route = planner.Plan(Tour(), seed);
            Assert.AreEqual(5, route.Stops.Count);
            double before = 0;
            foreach (var stop in route.Stops)
            {
                Assert.GreaterOrEqual(stop.DistanceM - before, 100, "seed " + seed);
                Assert.LessOrEqual(stop.DistanceM - before, 1100, "seed " + seed);
                before = stop.DistanceM;
            }
            Assert.LessOrEqual(before, route.LengthM);
            Assert.GreaterOrEqual(route.Stops.Select(s => planner.Graph.Edges[s.Arc / 2].Name).Distinct().Count(), 2, "stops on different streets");
        }
    }

    [Test]
    public void TheLineKeepsToTheRightLaneAndTurnsNoTighterThanTheRadius()
    {
        var planner = Planner();
        var route = planner.Plan(Tour(), 3);
        // the start: heading north on x = 0, so the lane is at x = +1.75
        Assert.AreEqual(1.75, route.Line[0].X, 0.05);
        for (int i = 2; i < route.Line.Count; i++)
        {
            P2 a = route.Line[i - 1] - route.Line[i - 2], b = route.Line[i] - route.Line[i - 1];
            double angle = Math.Acos(Math.Max(-1, Math.Min(1, P2.Dot(a.Normalized, b.Normalized))));
            Assert.Less(angle * 180 / Math.PI, 2.0, "a smooth line: the chunk validator allows 2 degrees at a seam");
            double step = (a.Length + b.Length) * 0.5;
            if (angle > 1e-4) Assert.GreaterOrEqual(step / angle, planner.Options.TurnRadiusM * 0.9, "radius at " + route.Line[i]);
        }
    }

    [Test]
    public void AStreetThatWandersNextToACornerDoesNotTightenIt()
    {
        // found on the city's river bridge: a bend of the street 11 m past a junction squeezed the corner to a 5 m radius
        var planner = new RoadPlanner(RoadGraph.Build(new[]
        {
            Streets.Road("Embankment", RoadClass.Arterial, 10, -200, 0, 200, 0),
            Streets.Road("Bridge", RoadClass.Arterial, 10, 0, -100, 0, 0, 0.6, 11, 0.6, 200),
        }), new PlannerOptions());
        var g = planner.Graph;
        int west = Streets.Arc(g, 200, 0, 0, 0), north = Streets.Arc(g, 0, 0, 0.6, 200);
        Assert.IsTrue(planner.CanTurn(west, north));
        var route = planner.Build("test", 0, new[] { west, north }, 0, new List<PlannedStop> { new PlannedStop(north, 100, "End") });
        Assert.GreaterOrEqual(route.TightestRadiusM, 14.5);
    }

    [Test]
    public void ABlockedTurnIsNotUsed()
    {
        // nothing may pass near the north-east corner of the junction at (0, 200)
        bool Free(IReadOnlyList<P2> line) => line.All(p => P2.Distance(p, new P2(6, 194)) > 4);
        var open = Planner();
        var closed = Planner(Free);
        int up = Streets.Arc(open.Graph, 0, 0, 0, 200), east = Streets.Arc(open.Graph, 0, 200, 200, 200);
        Assert.IsTrue(open.CanTurn(up, east));
        Assert.IsFalse(closed.CanTurn(up, east));
        for (int seed = 1; seed <= 20; seed++)
        {
            var route = closed.Plan(Tour(), seed);
            if (route == null) continue;
            Assert.IsTrue(Free(route.Line), "seed " + seed);
        }
    }

    [Test]
    public void AScenarioThatCannotBeDrivenGivesNoRoute()
    {
        Assert.IsNull(Planner(line => false).Plan(Tour(), 1));
    }
}
