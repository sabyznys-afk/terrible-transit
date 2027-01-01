using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TerribleTransit.CityGen;

// Regression tests for planner termination on awkward graphs: dead ends, disconnected streets, a single line,
// and wrong turns. Every call must return within a bound; a planner that loops is a release blocker.
[TestFixture]
public sealed class PlannerTerminationTests
{
    static readonly TimeSpan Bound = TimeSpan.FromSeconds(60);

    static T Finish<T>(Func<T> work, string what)
    {
        var task = Task.Run(work);
        Assert.IsTrue(task.Wait(Bound), what + " did not return within " + Bound.TotalSeconds + " s");
        return task.Result;
    }

    static RouteScenario Tour(P2 near, int calls = 3) => new RouteScenario("term", new P2(0, -40), new P2(0, 100),
        Enumerable.Range(0, calls).Select(i => new RouteCall(near, 300)).ToArray()) { MinLegM = 60, MaxLegM = 900 };

    [Test]
    public void ADeadEndOnlyLineTerminatesAndGivesNoLoopRoute()
    {
        // one straight street with two dead ends: no arc can be followed on from the other
        var g = RoadGraph.Build(new[] { Streets.Line("Stub", 0, -200, 0, 200) });
        var planner = new RoadPlanner(g, new PlannerOptions());
        var route = Finish(() => planner.Plan(Tour(new P2(0, 0)), 1), "dead-end plan");
        Assert.IsNull(route, "a line with no loop cannot carry a multi-call tour");
    }

    [Test]
    public void DisconnectedStreetsDoNotStopThePlannerLooping()
    {
        // a loop of streets and, far away, a separate single street the bus can never reach
        var roads = Streets.Grid(3).Concat(new[] { Streets.Line("Island", 3000, 0, 3300, 0) }).ToList();
        var planner = new RoadPlanner(RoadGraph.Build(roads), new PlannerOptions());
        var route = Finish(() => planner.Plan(Tour(new P2(0, 0)), 2), "disconnected plan");
        if (route != null)
            Assert.IsFalse(route.Arcs.Any(a => planner.Graph.EdgeOf(a).Name == "Island"), "route entered the unreachable street");
    }

    [Test]
    public void AStopOutsideTheStreetsGivesNoRouteAndTerminates()
    {
        var planner = new RoadPlanner(RoadGraph.Build(Streets.Grid(3)), new PlannerOptions());
        var route = Finish(() => planner.Plan(Tour(new P2(9000, 9000), 2), 3), "unreachable stop plan");
        Assert.IsNull(route);
    }

    [Test]
    public void AWayBackFromAStreetWithNoWayOnTerminates()
    {
        // a dead-end street: the bus is past its end, the route runs on the grid next to it
        var roads = Streets.Grid(3).Concat(new[] { Streets.Line("Stub", 500, 0, 700, 0) }).ToList();
        var g = RoadGraph.Build(roads);
        var planner = new RoadPlanner(g, new PlannerOptions());
        var routeArcs = new List<int> { Streets.Arc(g, 0, 0, 0, 200) };
        var back = Finish(() => planner.WayBack(new P2(650, 0), new P2(-1, 0), routeArcs, new P2(0, 0), new P2(0, 1)), "way back from a dead end");
        if (back != null) Assert.IsNotEmpty(back.Arcs, "a way back that is given must have arcs");
    }

    [Test]
    public void AWayBackOnAFullyCyclicGraphTerminates()
    {
        var g = RoadGraph.Build(Streets.Grid(4));
        var planner = new RoadPlanner(g, new PlannerOptions());
        var routeArcs = new List<int> { Streets.Arc(g, 0, 0, 0, 200) };
        var back = Finish(() => planner.WayBack(new P2(-40, 20), new P2(1, 0), routeArcs, new P2(0, 0), new P2(0, 1)), "way back on a cyclic grid");
        Assert.IsNotNull(back, "a grid with a loop always has a way back");
    }
}
