using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

/// <summary>Free driving in the generated city of every route: the line stays drivable end to end and a soak never ends inside anything.</summary>
public class FreeRoamCityTests
{
    static readonly string[] Folders = { "Stage1/RouteA_DowntownLoop", "Stage1/RouteB_HillRoad", "Stage2/RouteC_Harbour", "Stage2/RouteD_Ridge", "Stage3/RouteE_Quarry", "Stage4/RouteF_Intercity" };

    internal static BusRouteFollower Bus(string folder, out RoamWorld world, out float length)
    {
        var dir = Path.Combine(CityFixture.Root, "Game/Assets/Routes", folder);
        var baked = RouteBaker.BakeSpecs(Directory.GetFiles(dir, "*.yaml").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllText));
        Assert.IsTrue(baked.IsOk, baked.Detail);
        var route = new RouteSource("r", baked.Value);
        var line = new List<P2>(); var road = new List<(float X, float Z)>(); var stops = new List<float>(); float before = 0f;
        for (int c = 0; c < route.ChunkCount; c++)
        {
            float len = route.GetChunk(c).Value.LengthMeters;
            for (float d = 0f; d < len; d += 4f) { var p = route.Sample(c, d / len).Position; line.Add(new P2(p.X, p.Z)); road.Add((p.X, p.Z)); }
            foreach (var t in route.StopPositions(c)) stops.Add(before + t * len);
            before += len;
        }
        var end = route.Sample(route.ChunkCount - 1, 1f).Position; line.Add(new P2(end.X, end.Z)); road.Add((end.X, end.Z));
        length = before;
        var city = CityGenerator.Generate(new CityGenerationConfig { Seed = 1 }, line, stops, null);
        var sites = Sites(route, stops);
        world = FreeRoamCity.Build(city, road, stops: sites, details: StreetDetail.Plan(city, sites));
        var bus = new BusRouteFollower(route);
        bus.EnableFreeRoam(world, 6f, 1.275f);
        return bus;
    }

    static List<StopSite> Sites(RouteSource route, List<float> stops)
    {
        var sites = new List<StopSite>();
        foreach (var s in stops)
        {
            float d = s; int c = 0;
            while (c < route.ChunkCount - 1 && d > route.GetChunk(c).Value.LengthMeters) d -= route.GetChunk(c++).Value.LengthMeters;
            var p = route.Sample(c, Math.Min(1f, d / route.GetChunk(c).Value.LengthMeters));
            sites.Add(new StopSite(new P2(p.Position.X, p.Position.Z), Math.Atan2(p.Tangent.X, p.Tangent.Z) * 180 / Math.PI));
        }
        return sites;
    }

    static bool Blocked(RoamWorld world, P2 at) => !world.Free(new RoamBox((float)at.X, (float)at.Z, 0.05f, 0.05f, 0f));

    /// <summary>Share of these places that stop a bus; those too near the road line are left open on purpose.</summary>
    static void AssertSolid(RoamWorld world, IEnumerable<P2> places, string what)
    {
        var open = places.Where(p => !world.NearRoad((float)p.X, (float)p.Z, 8f)).ToList();
        Assert.Greater(open.Count, 0, "no " + what + " to look at");
        int solid = open.Count(p => Blocked(world, p));
        Assert.AreEqual(open.Count, solid, what + " a bus can drive through");
    }

    [Test] public void Trees_Lamps_Benches_Fences_And_Stop_Shelters_Are_Solid()
    {
        var bus = Bus("Stage1/RouteA_DowntownLoop", out var world, out _);
        Assert.IsNotNull(bus);
        var dir = Path.Combine(CityFixture.Root, "Game/Assets/Routes", "Stage1/RouteA_DowntownLoop");
        var route = new RouteSource("r", RouteBaker.BakeSpecs(Directory.GetFiles(dir, "*.yaml").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllText)).Value);
        var line = new List<P2>(); var stops = new List<float>(); float before = 0f;
        for (int c = 0; c < route.ChunkCount; c++)
        {
            float len = route.GetChunk(c).Value.LengthMeters;
            for (float d = 0f; d < len; d += 4f) { var p = route.Sample(c, d / len).Position; line.Add(new P2(p.X, p.Z)); }
            foreach (var t in route.StopPositions(c)) stops.Add(before + t * len);
            before += len;
        }
        var end = route.Sample(route.ChunkCount - 1, 1f).Position; line.Add(new P2(end.X, end.Z));
        var city = CityGenerator.Generate(new CityGenerationConfig { Seed = 1 }, line, stops, null);

        // where each stands: one on a rounded junction corner has stepped back behind the kerb, and none may be left on it
        var carriage = Carriageway.For(city);
        P2[] Standing(Func<PropKind, bool> kind) => city.Props.Where(p => kind(p.Kind)).Select(p => carriage.Kerbside(p).At).ToArray();
        var trees = Standing(k => k == PropKind.TreeRound || k == PropKind.TreeSmall || k == PropKind.TreeTall);
        var lamps = Standing(k => k == PropKind.Lamp);
        var benches = Standing(k => k == PropKind.Bench);
        Assert.IsFalse(trees.Concat(lamps).Concat(benches).Any(carriage.InCorner), "furniture left on a rounded corner");
        AssertSolid(world, trees, "street tree");
        AssertSolid(world, lamps, "street lamp");
        AssertSolid(world, benches, "street bench");
        var parks = Parks.Plan(city);
        AssertSolid(world, parks.Where(i => i.Kind == Parks.TreeCluster).SelectMany(i => i.Points), "park tree");
        AssertSolid(world, parks.Where(i => i.Kind == Parks.Lamp).Select(i => i.At), "park lamp");
        AssertSolid(world, parks.Where(i => i.Kind == Parks.Fence).SelectMany(i => Enumerable.Range(0, i.Points.Length - 1)
            .Where(k => P2.Dot(i.Points[k + 1] - i.Points[k], i.Points[k + 1] - i.Points[k]) > 0.01).Select(k => (i.Points[k] + i.Points[k + 1]) * 0.5)), "park fence");

        // every stop's shelter, on the pavement to the right of the direction of travel
        foreach (var site in Sites(route, stops))
        {
            double r = site.Yaw * Math.PI / 180;
            var forward = new P2(Math.Sin(r), Math.Cos(r));
            Assert.IsTrue(Blocked(world, site.At - forward * 1.2 + forward.Right * 5.9), "shelter at " + site.At.X + ", " + site.At.Z);
            Assert.IsFalse(Blocked(world, site.At), "the stop itself stays open");
        }
    }

    [Test] public void The_Autopilot_Drives_Every_Route_Without_Touching_Anything([ValueSource(nameof(Folders))] string folder)
    {
        var bus = Bus(folder, out var world, out float length);
        Assert.Greater(world.Solids.Count, 100);
        bus.TargetSpeedMps = 10f;
        int touched = 0;
        for (int i = 0; i < 60 * 600 && bus.RouteDistanceM < length - 3f; i++) { bus.Step(); if (bus.EdgeContact) touched++; }
        Assert.GreaterOrEqual(bus.RouteDistanceM, length - 3f, "stopped at " + bus.Position.X + ", " + bus.Position.Z);
        Assert.AreEqual(0, touched);
        Assert.AreEqual(0, bus.Returns);
    }

    [Test] public void Random_Driving_In_The_City_Never_Ends_Inside_Anything([ValueSource(nameof(Folders))] string folder)
    {
        var bus = Bus(folder, out _, out float length);
        var random = new Random(folder.Length);
        for (int start = 0; start < 4; start++)
        {
            var p = bus.Position;
            for (int tries = 0; tries < 200 && !bus.PlaceAt(p.X + random.Next(-200, 200), p.Z + random.Next(100, 500), random.Next(360)); tries++) { }
            TerribleTransit.Sim.Tests.FreeRoamTests.Soak(bus, start + 1, 6000);
            bus.BackToRoad();
        }
    }
}
