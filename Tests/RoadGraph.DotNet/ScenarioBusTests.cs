using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>The five depot buses as the game measures them: handling profile and cabin size from the layout file.</summary>
public sealed class Depot
{
    public readonly HandlingProfile Profile;
    public readonly float HalfLength, HalfWidth;
    Depot(HandlingProfile profile, float halfLength, float halfWidth) { Profile = profile; HalfLength = halfLength; HalfWidth = halfWidth; }

    public static readonly string[] Ids = { "city", "mini", "party", "regional", "highway" };

    public static Depot Of(string id)
    {
        var (file, profile) = id == "city" ? ("city_bus", HandlingProfiles.City) : id == "mini" ? ("minibus", HandlingProfiles.Minibus)
            : id == "party" ? ("party_bus", HandlingProfiles.Party) : id == "regional" ? ("regional_coach", HandlingProfiles.Regional) : ("highway_coach", HandlingProfiles.Highway);
        var root = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../.."));
        var json = File.ReadAllText(Path.Combine(root, "Game/Assets/Layout/" + file + "_layout.json"));
        float Read(string name) => float.Parse(Regex.Match(json, "\"" + name + "\"\\s*:\\s*([0-9.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        return new Depot(profile, Read("halfLength"), RoadScenarioDrive.BodyHalfWidth(Read("halfWidth")));
    }

    static readonly Dictionary<string, RoadPlanner> Planners = new Dictionary<string, RoadPlanner>();

    public static RoadPlanner Planner(string id)
    {
        if (Planners.TryGetValue(id, out var known)) return known;
        var city = City.Shared; var bus = Of(id);
        return Planners[id] = RoadScenarioDrive.Planner(city.Plan, city.Graph, city.World, bus.Profile, bus.HalfLength, bus.HalfWidth);
    }
}

public sealed class ScenarioBusTests
{
    /// <summary>
    /// The routes of seed 1 with the city bus. A change of the city, the graph, the planner or the bus's numbers changes these;
    /// host and client must then run the same build (DR-0029).
    /// </summary>
    static readonly Dictionary<string, string> Golden = new Dictionary<string, string> { { "old_town", "8df59113a2941316" }, { "north_run", "87d6a4972698394c" }, { "east_side", "bfa30d91a89ce7bd" } };

    static IEnumerable<TestCaseData> Lines() =>
        from bus in Depot.Ids from scenario in RoadScenarios.All select new TestCaseData(bus, scenario.Id);

    static IEnumerable<string> TwoBuses() => new[] { "city", "highway" };

    static RouteScenario Scenario(string id) => RoadScenarios.All.Single(s => s.Id == id);

    [Test]
    public void TheCommittedRoutesAreStillPlanned()
    {
        var planner = Depot.Planner("city");
        var now = RoadScenarios.All.Select(s => (s.Id, Route: RoadScenarioDrive.PlanFitting(planner, s, 1))).ToList();
        foreach (var (id, route) in now) TestContext.Progress.WriteLine($"golden {id} = {route.Hash}, {route.LengthM:0} m, graph {planner.Graph.Hash}");
        foreach (var (id, route) in now) Assert.AreEqual(Golden[id], route.Hash, id);
    }

    [Test]
    public void EachBusGetsItsOwnTurningLimit()
    {
        double Min(string id) => Depot.Planner(id).Options.MinRadiusM;
        Assert.Greater(Min("highway"), 14.4);
        Assert.Greater(Min("city"), 11.8);
        Assert.Less(Min("city"), 12.5);
        Assert.Less(Min("mini"), 6);
    }

    /// <summary>Every accepted line, for every bus: clear of the solid world, no bend too tight, stops with room, and driven without a touch.</summary>
    [TestCaseSource(nameof(Lines))]
    public void EveryAcceptedRouteTakesTheBus(string busId, string scenarioId)
    {
        var city = City.Shared;
        var bus = Depot.Of(busId); var planner = Depot.Planner(busId);
        var scenario = Scenario(scenarioId);
        var free = RoadScenarioDrive.PathFree(city.World, bus.HalfLength + RoadScenarioDrive.LengthSlackM, bus.HalfWidth + RoadScenarioDrive.SideRoomM,
            bus.Profile.RearAxleM);
        // the shortest and the longest body are driven on three seeds, the others on one
        int seeds = busId == "city" || busId == "highway" ? 3 : 1;
        for (int seed = 1; seed <= seeds; seed++)
        {
            var route = RoadScenarioDrive.PlanFitting(planner, scenario, seed);
            Assert.IsNotNull(route, "no route fits for seed " + seed);
            Assert.IsTrue(free(route.Line), "seed " + seed);
            Assert.GreaterOrEqual(route.TightestRadiusM, planner.Options.MinRadiusM, "seed " + seed);

            var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, bus.HalfLength, bus.HalfWidth);
            var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(s => s.Shelter).Select(s => s.Site).ToList());
            var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
            follower.Sequential = true;
            follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
            follower.AutoSteer = true; follower.TargetSpeedMps = 3.5f;
            int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), touches = 0;
            float furthest = 0f, jump = 0f;
            while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
            {
                follower.Step();
                if (follower.EdgeContact) touches++;
                jump = Math.Max(jump, follower.RouteDistanceM - furthest); furthest = Math.Max(furthest, follower.RouteDistanceM);
            }
            string where = $"seed {seed} at {follower.RouteDistanceM:0} of {route.LengthM:0} m ({follower.Position.X:0},{follower.Position.Z:0})";
            TestContext.Progress.WriteLine($"{busId} {scenarioId} seed {seed}: {route.LengthM:0} m, tightest {route.TightestRadiusM:0.0} m, shelters {stops.Count(s => s.Shelter)} of {stops.Count}, touches {touches}, jump {jump:0.0} m, {where}");
            Assert.AreEqual(0, follower.Returns, "put back on the road: " + where);
            Assert.AreEqual(0, touches, "touched something: " + where);
            Assert.IsTrue(follower.AtEnd, "did not arrive: " + where);
            Assert.Less(jump, 6f, "the match leapt ahead: " + where);
        }
    }

    [TestCaseSource(nameof(TwoBuses))]
    public void TwoBuildsPlanTheSameRoute(string busId)
    {
        var again = City.Make(); var bus = Depot.Of(busId);
        var other = RoadScenarioDrive.Planner(again.Plan, again.Graph, again.World, bus.Profile, bus.HalfLength, bus.HalfWidth);
        foreach (var scenario in RoadScenarios.All)
            Assert.AreEqual(RoadScenarioDrive.PlanFitting(Depot.Planner(busId), scenario, 5)?.Hash, RoadScenarioDrive.PlanFitting(other, scenario, 5)?.Hash, scenario.Id);
    }
}
