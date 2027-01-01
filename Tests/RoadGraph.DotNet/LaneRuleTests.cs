using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;

/// <summary>
/// The owner's rule: no route is accepted on which the bus leaves its lane. A bus that cannot keep it on a line is not offered
/// that line. All of it is the .NET model (geometry and the autopilot), not a measurement in the engine or with a player.
/// </summary>
public sealed class LaneRuleTests
{
    static readonly string[] ProfileIds = { "city", "mini", "party", "regional", "highway" };

    static string ProfileId(string busId) => Depot.Of(busId).Profile.Id;

    public static bool Offered(string busId, string line) => RoadScenarioDrive.Offered(line, Depot.Of(busId).Profile);

    static IEnumerable<TestCaseData> Pairs(bool offered) =>
        from bus in ProfileIds from line in RoadScenarios.All where Offered(bus, line.Id) == offered select new TestCaseData(bus, line.Id);

    static IEnumerable<TestCaseData> OfferedPairs() => Pairs(true);
    static IEnumerable<TestCaseData> Exceptions() => Pairs(false);

    static RouteScenario Scenario(string id) => RoadScenarios.All.Single(s => s.Id == id);

    [Test]
    public void TheExceptionsNameRealLinesAndBusesOnce()
    {
        var buses = ProfileIds.Select(ProfileId).ToList();
        foreach (var (line, bus) in RoadScenarioDrive.NotOffered)
        {
            Assert.IsTrue(RoadScenarios.All.Any(s => s.Id == line), line);
            CollectionAssert.Contains(buses, bus);
        }
        CollectionAssert.AllItemsAreUnique(RoadScenarioDrive.NotOffered);
        foreach (var line in RoadScenarios.All)
            Assert.IsTrue(ProfileIds.Any(b => Offered(b, line.Id)), "no bus at all is offered " + line.Id);
    }

    /// <summary>A listed pair really has no route: when the streets or the planner change so that it has one, take it off the list.</summary>
    [TestCaseSource(nameof(Exceptions))]
    public void AnExceptedPairHasNoRoute(string busId, string line)
    {
        for (int seed = 1; seed <= 3; seed++)
            Assert.IsNull(RoadScenarioDrive.PlanFitting(Depot.Planner(busId), Scenario(line), seed), "seed " + seed);
    }

    [TestCaseSource(nameof(OfferedPairs))]
    public void TheDrivenBusKeepsToItsLane(string busId, string line)
    {
        var bus = Depot.Of(busId);
        var lanes = new LaneRule(City.Shared.Graph, Carriageway.For(City.Shared.Plan));
        for (int seed = 1; seed <= 3; seed++)
        {
            var route = RoadScenarioDrive.PlanFitting(Depot.Planner(busId), Scenario(line), seed);
            Assert.IsNotNull(route, "no route for seed " + seed);
            double planned = lanes.Along(route.Line, route.Arcs, route.JunctionsM, RoadScenarioDrive.Body(bus.Profile, bus.HalfLength, bus.HalfWidth), out double at);
            Assert.LessOrEqual(planned, LaneRule.ToleranceM, $"planned line, seed {seed} at {at:0} m");
            var (wrong, looked, worst) = LaneShare.Drive(route, bus);
            TestContext.Progress.WriteLine($"{busId} {line} seed {seed}: in the opposing lane {100.0 * wrong / looked:0.0}% of the drive, at most {worst:0.00} m");
            Assert.AreEqual(0, wrong, $"seed {seed}: up to {worst:0.00} m into the opposing lane");
        }
    }

    // ---------------------------------------------------------------- the rule itself, on a crossroads

    static (LaneRule Rule, int[] Arcs) Crossroads()
    {
        var roads = new List<Road>
        {
            new Road { Class = RoadClass.Local, Name = "ns", Width = 8, Points = new List<P2> { new P2(0, -200), new P2(0, 200) } },
            new Road { Class = RoadClass.Local, Name = "ew", Width = 8, Points = new List<P2> { new P2(-200, 0), new P2(200, 0) } }
        };
        var graph = RoadGraph.Build(roads);
        var north = Enumerable.Range(0, graph.ArcCount).Where(a => System.Math.Abs(graph.StreetPoints(a)[0].X) < 0.1
            && graph.StreetPoints(a).Last().Z > graph.StreetPoints(a)[0].Z + 1).OrderBy(a => graph.StreetPoints(a)[0].Z).ToArray();
        return (new LaneRule(graph, new Carriageway(roads)), north);
    }

    [TestCase(2.0, -60, 0.0)]      // in its lane
    [TestCase(-0.5, -60, 0.5)]     // over the middle
    [TestCase(-2.0, 60, 2.0)]      // wholly on the wrong side, beyond the junction
    [TestCase(-2.0, -8, 0.0)]      // in the junction's mouth, where no lanes are marked
    [TestCase(-2.0, -10, 2.0)]     // just short of it
    public void TheLeftOfTheMiddleIsTheOpposingLane(double x, double z, double into)
    {
        var (rule, arcs) = Crossroads();
        Assert.AreEqual(into, rule.Into(new P2(x, z), new P2(0, 1), arcs, 0, arcs.Length - 1), 0.01);
    }

    [Test]
    public void ASideStreetBeyondTheMouthIsNotToBeStoodAcross()
    {
        var (rule, arcs) = Crossroads();
        Assert.Greater(rule.Into(new P2(20, 2), new P2(0, 1), arcs, 0, arcs.Length - 1), 0.5);
    }
}
