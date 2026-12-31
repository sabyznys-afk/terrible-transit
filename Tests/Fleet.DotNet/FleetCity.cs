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
public sealed class FleetCity
{
    public CityPlan Plan;
    public RoamWorld World;
    public RoadGraph Graph;
    public RoadPlanner Planner;
    public RouteSource Fixed;
    /// <summary>The first route's line, which the game's solid world keeps clear.</summary>
    public List<(float X, float Z)> RoadLine;

    static FleetCity _shared;
    public static FleetCity Shared => _shared ?? (_shared = Make());

    public static FleetCity Make()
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
        var city = new FleetCity { Plan = CityGenerator.Generate(config, line, stops, catalog) };
        var path = new Path2(line);
        var sites = stops.Select(s => { var p = path.At(s, out var f); return new StopSite(p, Math.Atan2(f.X, f.Z) * 180 / Math.PI); }).ToList();
        var details = StreetDetail.Plan(city.Plan, sites, new List<OBB>());
        city.RoadLine = line.Select(p => ((float)p.X, (float)p.Z)).ToList();
        city.World = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: sites, details: details);
        city.Graph = RoadGraph.Build(city.Plan.Roads);
        city.Planner = new RoadPlanner(city.Graph, new PlannerOptions { PathFree = RoadScenarioDrive.PathFree(city.World) },
            city.Plan.Landmarks, city.Plan.Masterplan);
        city.Fixed = route;
        return city;
    }
}
