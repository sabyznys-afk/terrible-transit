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
        world = FreeRoamCity.Build(CityGenerator.Generate(new CityGenerationConfig { Seed = 1 }, line, stops, null), road);
        var bus = new BusRouteFollower(route);
        bus.EnableFreeRoam(world, 6f, 1.275f);
        return bus;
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
