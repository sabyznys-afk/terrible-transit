using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Traffic;

/// <summary>Traffic on the streets of the city the game builds.</summary>
public sealed class CityTrafficTests
{
    static List<DetailSpec> Details(City city) => StreetDetail.Plan(city.Plan, new List<StopSite>(), new List<OBB>()).ToList();

    [Test]
    public void RushHourTrafficKeepsMovingOnTheRealStreets()
    {
        var city = City.Shared;
        var posts = new List<TrafficCity.Post>();
        var net = TrafficCity.Build(city.Plan, Details(city), posts);
        Assert.Greater(net.Arcs.Count, 100);
        Assert.Greater(posts.Count, 4, "signals from the city's poles");

        // a bus standing on the pavement side of nowhere, in three places along the route
        int spawned = 0, overlaps = 0, samples = 0, stuck = 0, alive = 0;
        var clock = new Stopwatch();
        int ticks = 0;
        foreach (double share in new[] { 0.2, 0.5, 0.8 })
        {
            var line = city.RoadLine;
            var at = line[(int)(line.Count * share)];
            var sim = new TrafficSim(net, 5) { Density = TrafficDensity.Rush };
            var bus = new TrafficBus { PosX = at.X + 12f, PosZ = at.Z, Length = 12f, Width = 2.55f, CanAvoid = true };
            var known = new HashSet<int>();
            var hits = new List<BusContact>();
            var inside = new HashSet<(int, int)>();
            for (int i = 0; i < 20 * 180; i++)
            {
                clock.Start(); sim.Step(0.05f, bus); clock.Stop(); ticks++;
                sim.TakeCollisions(hits);
                foreach (var v in sim.Vehicles) known.Add(v.Id);
                if (i % 10 != 0) continue;
                var all = sim.Vehicles;
                for (int a = 0; a < all.Count; a++)
                    for (int b = a + 1; b < all.Count; b++)
                    {
                        samples++;
                        if (TrafficSim.Overlapping(all[a], all[b], 0.5f) && inside.Add((all[a].Id, all[b].Id))) overlaps++;
                    }
            }
            spawned += known.Count; alive += sim.Vehicles.Count;
            stuck += sim.Vehicles.Count(v => v.WaitedSeconds > 50f);
        }
        TestContext.WriteLine($"CITYTRAFFIC arcs={net.Arcs.Count} nodes={net.Nodes.Count} posts={posts.Count} alive={alive} seen={spawned} " +
                              $"pairsMet={overlaps} stuck={stuck} msPerTick={clock.Elapsed.TotalMilliseconds / ticks:0.000}");
        Assert.Greater(alive, 60);
        Assert.Less(stuck, alive / 8, "no gridlock");
        Assert.Less(overlaps, spawned / 10, "pairs of vehicles that ever ran into each other");
    }
}
