using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

/// <summary>The generated city of the first route line, its solid world as free driving builds it, and the graph over it.</summary>
public sealed class City
{
    public CityPlan Plan;
    public RoamWorld World;
    public RoadGraph Graph;
    public RoadPlanner Planner;
    /// <summary>The first route's line, which the game's solid world keeps clear.</summary>
    public List<(float X, float Z)> RoadLine;

    static City _shared;
    public static City Shared => _shared ?? (_shared = Make());

    public static City Make()
    {
        var root = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../.."));
        var dir = Path.Combine(root, "Game/Assets/Routes/Stage1/RouteA_DowntownLoop");
        var baked = RouteBaker.BakeSpecs(Directory.GetFiles(dir, "*.yaml").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllText));
        Assert.IsTrue(baked.IsOk, baked.Detail);
        var route = new RouteSource("a", baked.Value);
        var line = new List<P2>(); var stops = new List<float>(); float before = 0f;
        for (int c = 0; c < route.ChunkCount; c++)
        {
            float length = route.GetChunk(c).Value.LengthMeters;
            for (float d = 0f; d < length; d += 4f) { var p = route.Sample(c, d / length).Position; line.Add(new P2(p.X, p.Z)); }
            foreach (var t in route.StopPositions(c)) stops.Add(before + t * length);
            before += length;
        }
        // the city the game builds: its manifest's seed and its prefab catalogue (CityWorld.LoadConfig and LoadCatalog)
        var resources = Path.Combine(root, "Game/Assets/Art/WN/City/Resources");
        var config = CityManifest.FromJson(File.ReadAllText(Path.Combine(resources, "city_manifest.json"))).Config;
        var catalog = AssetCatalog.Parse(File.ReadAllText(Path.Combine(resources, "city_catalog.txt")));
        Assert.Greater(catalog.Entries.Count, 0);
        var city = new City { Plan = CityGenerator.Generate(config, line, stops, catalog) };
        var path = new Path2(line);
        var sites = stops.Select(s => { var p = path.At(s, out var f); return new StopSite(p, Math.Atan2(f.X, f.Z) * 180 / Math.PI); }).ToList();
        var details = StreetDetail.Plan(city.Plan, sites, new List<OBB>());
        city.RoadLine = line.Select(p => ((float)p.X, (float)p.Z)).ToList();
        city.World = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: sites, details: details);
        city.Graph = RoadGraph.Build(city.Plan.Roads);
        // the planner the game builds for its minibus, the one bus every generated line is offered to (RoadScenarioDrive.NotOffered)
        var mini = Depot.Of("mini");
        city.Planner = RoadScenarioDrive.Planner(city.Plan, city.Graph, city.World, mini.Profile, mini.HalfLength, mini.HalfWidth);
        return city;
    }
}

public sealed class CityRoadTests
{
    const int Seeds = 10;

    static IEnumerable<string> Scenarios() => RoadScenarios.All.Select(s => s.Id);
    static RouteScenario Scenario(string id) => RoadScenarios.All.Single(s => s.Id == id);

    [Test]
    public void TwoMachinesBuildTheSameCityGraphAndRoutes()
    {
        var host = City.Shared;
        var client = City.Make();
        Assert.AreEqual(host.Graph.Hash, client.Graph.Hash);
        foreach (var scenario in RoadScenarios.All)
            for (int seed = 1; seed <= 3; seed++)
                Assert.AreEqual(host.Planner.Plan(scenario, seed).Hash, client.Planner.Plan(scenario, seed).Hash, scenario.Id + " seed " + seed);
    }

    [Test]
    public void TheCitysStreetsFormOneNet()
    {
        var g = City.Shared.Graph;
        var seen = new HashSet<int> { 0 };
        var todo = new Stack<int>(); todo.Push(0);
        while (todo.Count > 0)
        {
            int node = todo.Pop();
            foreach (int arc in g.Out(node)) if (seen.Add(g.To(arc))) todo.Push(g.To(arc));
        }
        TestContext.Progress.WriteLine($"graph: {g.Nodes.Count} junctions, {g.Edges.Count} street pieces, {g.Edges.Sum(e => e.Length) / 1000:0.0} km, {seen.Count} connected");
        Assert.Greater(seen.Count, g.Nodes.Count * 0.95);
    }

    [Test]
    public void PlanningTimeIsReported()
    {
        var shared = City.Shared;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var graph = RoadGraph.Build(shared.Plan.Roads);
        long build = clock.ElapsedMilliseconds;
        var planner = new RoadPlanner(graph, new PlannerOptions { PathFree = RoadScenarioDrive.PathFree(shared.World) },
            shared.Plan.Landmarks, shared.Plan.Masterplan);
        clock.Restart();
        planner.Plan(RoadScenarios.All[0], 1);
        long first = clock.ElapsedMilliseconds;
        clock.Restart();
        planner.Plan(RoadScenarios.All[0], 2);
        TestContext.Progress.WriteLine($"time: graph {build} ms, first route {first} ms, next route {clock.ElapsedMilliseconds} ms");
    }

    /// <summary>How much of the city the bus fits, for DR-0029. The bounds only catch a collapse.</summary>
    [Test]
    public void MostStreetsAndCornersTakeTheBus()
    {
        var city = City.Shared;
        var g = city.Graph;
        var bare = new RoadPlanner(g, new PlannerOptions());
        int open = Enumerable.Range(0, g.ArcCount).Count(city.Planner.ArcOpen), corners = 0, fit = 0;
        for (int a = 0; a < g.ArcCount; a++)
            foreach (int b in g.Out(g.To(a)))
            {
                if (Math.Abs(g.TurnDegrees(a, b)) < 45 || !bare.CanTurn(a, b)) continue;
                corners++;
                if (city.Planner.CanTurn(a, b)) fit++;
            }
        TestContext.Progress.WriteLine($"city plan hash {city.Plan.Manifest.PlanHash}, {city.Plan.Manifest.PrefabBuildings} prefab buildings");
        TestContext.Progress.WriteLine($"open street directions {open} of {g.ArcCount}; corners {fit} of {corners}; stop sites {city.Planner.Sites().Count}");
        Assert.Greater(open, g.ArcCount * 0.8);
        // Was over half before the lane rule: a corner is now taken only if the bus stays in its lane (the minibus: 734 of 2314).
        Assert.Greater(fit, corners * 0.3);
    }

    [TestCaseSource(nameof(Scenarios))]
    public void EverySeedGivesARouteTheBusFits(string id)
    {
        var city = City.Shared;
        var free = RoadScenarioDrive.PathFree(city.World, Depot.Of("mini").HalfLength, Depot.Of("mini").HalfWidth);
        var scenario = Scenario(id);
        var hashes = new HashSet<string>();
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var route = city.Planner.Plan(scenario, seed);
            Assert.IsNotNull(route, "seed " + seed);
            Assert.AreEqual(scenario.Calls.Count, route.Stops.Count);
            Assert.IsTrue(free(route.Line), "seed " + seed);
            Assert.GreaterOrEqual(route.TightestRadiusM, city.Planner.Options.MinRadiusM, "a bend the bus cannot make, seed " + seed);
            Assert.GreaterOrEqual(route.Stops.Select(s => city.Graph.EdgeOf(s.Arc).Name).Distinct().Count(), 2, "stops on different streets");
            Assert.Greater(route.Turns.Count(t => t.Kind != TurnKind.Stop), 0);
            hashes.Add(route.Hash);
        }
        Assert.GreaterOrEqual(hashes.Count, Seeds - 2, "seeds give different routes");
    }

    [TestCaseSource(nameof(Scenarios))]
    public void NoSeedIsLeftWithoutARoute(string id)
    {
        var city = City.Shared;
        for (int seed = 1; seed <= 100; seed++) Assert.IsNotNull(city.Planner.Plan(Scenario(id), seed), "seed " + seed);
    }

    [TestCaseSource(nameof(Scenarios))]
    public void TheRouteStartsWhereTheBusStands(string id)
    {
        var scenario = Scenario(id);
        var route = City.Shared.Planner.Plan(scenario, 1);
        Assert.Less(P2.Distance(route.Line[0], scenario.Start), 1.0);
    }

    [TestCaseSource(nameof(Scenarios))]
    public void TheRouteIsAnOrdinaryRouteSource(string id)
    {
        var route = City.Shared.Planner.Plan(Scenario(id), 1);
        var source = RoadScenarioDrive.Source(route);
        Assert.AreEqual(route.LengthM, source.TotalLengthMeters, route.LengthM * 0.002);
        float before = 0f; var stops = new List<float>();
        for (int c = 0; c < source.ChunkCount; c++)
        {
            float length = source.GetChunk(c).Value.LengthMeters;
            stops.AddRange(source.StopPositions(c).Select(t => before + t * length));
            before += length;
        }
        Assert.AreEqual(route.Stops.Count, stops.Count);
        for (int i = 0; i < stops.Count; i++) Assert.AreEqual(route.Stops[i].DistanceM, stops[i], 1.5, "stop " + i);
        // the only complaint of the authoring check may be the length of the last chunk
        var issues = new List<string>();
        source.Validate(issues);
        Assert.IsTrue(issues.All(x => x.Contains("chunk " + (source.ChunkCount - 1)) && x.Contains("length")), string.Join("; ", issues));
    }

    /// <summary>The bus of free driving, with its own autopilot and collision world, drives the whole route.</summary>
    [TestCaseSource(nameof(Scenarios))]
    public void TheAutopilotDrivesTheRouteWithoutTouchingAnything(string id)
    {
        var city = City.Shared;
        for (int seed = 1; seed <= 3; seed++)
        {
            var route = city.Planner.Plan(Scenario(id), seed);
            var mini = Depot.Of("mini");
            var bus = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), mini.Profile);
            bus.EnableFreeRoam(city.World, mini.HalfLength, mini.HalfWidth);
            Assert.AreEqual(0, bus.Returns);
            bus.AutoSteer = true; bus.TargetSpeedMps = 3.5f;
            int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), touches = 0;
            float widest = 0f;
            while (!bus.AtEnd && ticks++ < limit && bus.Returns == 0)
            {
                bus.Step();
                if (bus.EdgeContact) touches++;
                widest = Math.Max(widest, bus.OffRoadM);
            }
            TestContext.Progress.WriteLine($"{id} seed {seed}: {route.LengthM:0} m, {route.Turns.Count} instructions, off line at most {widest:0.00} m, touches {touches}");
            string where = $"seed {seed} at {bus.RouteDistanceM:0} of {route.LengthM:0} m ({bus.Position.X:0},{bus.Position.Z:0})";
            Assert.AreEqual(0, bus.Returns, "put back on the road: " + where);
            Assert.AreEqual(0, touches, "touched something: " + where);
            Assert.IsTrue(bus.AtEnd, "did not arrive: " + where);
        }
    }
}
