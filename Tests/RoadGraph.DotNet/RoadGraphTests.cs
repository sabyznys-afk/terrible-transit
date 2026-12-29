using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

/// <summary>Small hand-made street nets, so every expected number can be worked out on paper.</summary>
public static class Streets
{
    public static Road Line(string name, params double[] xz) => Road(name, RoadClass.Arterial, 10, xz);

    public static Road Road(string name, RoadClass cls, double width, params double[] xz)
    {
        var points = new List<P2>();
        for (int i = 0; i + 1 < xz.Length; i += 2) points.Add(new P2(xz[i], xz[i + 1]));
        return new Road { Name = name, Class = cls, Width = width, Points = points };
    }

    /// <summary>A square grid of n x n streets, 200 m apart, each running 60 m past the outer crossings.</summary>
    public static List<Road> Grid(int n = 4)
    {
        var roads = new List<Road>();
        double end = (n - 1) * 200 + 60;
        for (int i = 0; i < n; i++)
        {
            roads.Add(Line("North " + i, i * 200, -60, i * 200, end));
            roads.Add(Line("East " + i, -60, i * 200, end, i * 200));
        }
        return roads;
    }

    public static int NodeAt(RoadGraph g, double x, double z)
    {
        var at = new P2(x, z);
        var node = g.Nodes.OrderBy(k => P2.Distance(k.At, at)).First();
        Assert.Less(P2.Distance(node.At, at), 1.0, "no junction at " + at);
        return node.Id;
    }

    public static int Arc(RoadGraph g, double x0, double z0, double x1, double z1)
    {
        int a = NodeAt(g, x0, z0), b = NodeAt(g, x1, z1);
        return g.Out(a).Single(arc => g.To(arc) == b);
    }
}

public sealed class RoadGraphTests
{
    [Test]
    public void TwoCrossingStreetsMakeOneJunctionOfFour()
    {
        var g = RoadGraph.Build(new[] { Streets.Line("A", 0, -100, 0, 100), Streets.Line("B", -100, 0, 100, 0) });
        Assert.AreEqual(5, g.Nodes.Count);
        Assert.AreEqual(4, g.Edges.Count);
        Assert.AreEqual(4, g.Out(Streets.NodeAt(g, 0, 0)).Count);
        Assert.AreEqual(100, g.Length(Streets.Arc(g, 0, 0, 0, 100)), 0.5);
    }

    [Test]
    public void AStreetThatStopsAtAnotherOnesKerbIsJoinedToIt()
    {
        // ends 4 m short of the centre of a 10 m wide street
        var g = RoadGraph.Build(new[] { Streets.Line("Main", 0, -100, 0, 100), Streets.Line("Side", 4, 0, 120, 0) });
        Assert.AreEqual(3, g.Out(Streets.NodeAt(g, 0, 0)).Count);
    }

    [Test]
    public void AStreetFarFromAnotherStaysApart()
    {
        var g = RoadGraph.Build(new[] { Streets.Line("Main", 0, -100, 0, 100), Streets.Line("Side", 20, 0, 120, 0) });
        Assert.AreEqual(4, g.Nodes.Count);
        Assert.AreEqual(2, g.Edges.Count);
    }

    [Test]
    public void ATurnToTheRightIsPositive()
    {
        var g = RoadGraph.Build(Streets.Grid(2));
        int up = Streets.Arc(g, 0, -60, 0, 0);                              // heading north (+z)
        Assert.AreEqual(90, g.TurnDegrees(up, Streets.Arc(g, 0, 0, 200, 0)), 0.5, "east is to the right");
        Assert.AreEqual(-90, g.TurnDegrees(up, Streets.Arc(g, 0, 0, -60, 0)), 0.5);
        Assert.AreEqual(0, g.TurnDegrees(up, Streets.Arc(g, 0, 0, 0, 200)), 0.5);
    }

    [Test]
    public void TheSameRoadsInAnyOrderGiveTheSameGraph()
    {
        var roads = Streets.Grid(3);
        var backwards = Streets.Grid(3); backwards.Reverse();
        Assert.AreEqual(RoadGraph.Build(roads).Hash, RoadGraph.Build(backwards).Hash);
    }
}
