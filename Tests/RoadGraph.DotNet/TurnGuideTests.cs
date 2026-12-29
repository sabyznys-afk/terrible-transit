using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public sealed class TurnGuideTests
{
    // north to the junction at (0, 0), then east 300 m to the stop
    static PlannedRoute RightTurn()
    {
        var planner = new RoadPlanner(RoadGraph.Build(new[] { Streets.Line("South Road", 0, -200, 0, 200), Streets.Line("High Street", -200, 0, 400, 0) }),
            new PlannerOptions());
        var g = planner.Graph;
        var arcs = new List<int> { Streets.Arc(g, 0, -200, 0, 0), Streets.Arc(g, 0, 0, 400, 0) };
        return planner.Build("test", 0, arcs, 0, new List<PlannedStop> { new PlannedStop(arcs[1], 300, "Market") });
    }

    [Test]
    public void TheNavigatorReadsTheTurnAndTheStop()
    {
        var route = RightTurn();
        var turns = route.Turns;
        Assert.AreEqual(TurnKind.Right, turns[0].Kind);
        Assert.AreEqual("High Street", turns[0].Street);
        // the corner of the lanes is at (1.75, -1.75), 198.25 m up; a 15 m bend starts 15 m before it
        Assert.AreEqual(183.25, turns[0].DistanceM, 1.0);
        Assert.AreEqual(TurnKind.Stop, turns[1].Kind);
        Assert.AreEqual("Market", turns[1].Street);
        Assert.AreEqual(2, turns.Count);
    }

    [Test]
    public void TheNextInstructionCountsDown()
    {
        var route = RightTurn();
        var next = TurnGuide.Next(route.Turns, route.Turns[0].DistanceM - 120, out double metres);
        Assert.AreEqual(TurnKind.Right, next.Value.Kind);
        Assert.AreEqual(120, metres, 0.01);
        Assert.AreEqual("in 120 m turn right", TurnGuide.English(next.Value.Kind, metres));

        next = TurnGuide.Next(route.Turns, route.Turns[0].DistanceM + 5, out metres);
        Assert.AreEqual(TurnKind.Stop, next.Value.Kind, "a turn that has begun gives way to what comes after it");
        Assert.IsNull(TurnGuide.Next(route.Turns, route.LengthM + 100, out _));
    }

    [Test]
    public void DistancesAreSaidInRoundNumbers()
    {
        Assert.AreEqual("in 120 m turn left", TurnGuide.English(TurnKind.Left, 123.4));
        Assert.AreEqual("in 45 m turn left", TurnGuide.English(TurnKind.Left, 46));
        Assert.AreEqual("turn left now", TurnGuide.English(TurnKind.Left, 8));
        Assert.AreEqual("in 300 m stop", TurnGuide.English(TurnKind.Stop, 301));
    }

    [Test]
    public void GoingStraightThroughAJunctionIsNotAnnounced()
    {
        var planner = new RoadPlanner(RoadGraph.Build(Streets.Grid(3)), new PlannerOptions());
        var g = planner.Graph;
        var arcs = new List<int> { Streets.Arc(g, 0, -60, 0, 0), Streets.Arc(g, 0, 0, 0, 200), Streets.Arc(g, 0, 200, 0, 400) };
        var route = planner.Build("test", 0, arcs, 0, new List<PlannedStop> { new PlannedStop(arcs[2], 100, "End") });
        Assert.AreEqual(1, route.Turns.Count);
        Assert.AreEqual(TurnKind.Stop, route.Turns[0].Kind);
    }
}
