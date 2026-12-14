using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class IndustryTests
{
    static readonly int[] Seeds = { 10001, 20485, 38177, 57291, 90013 };

    static readonly int[] Buildings = { Industry.Hall, Industry.Warehouse, Industry.FreightShed, Industry.OpenShed, Industry.Office };

    static OBB Box(SiteItem i) => new OBB(i.At, i.W, i.D, i.Yaw);

    static Dictionary<(int, int), int> TrianglesPerTile(List<SiteItem> items, int lod)
    {
        var tiles = new Dictionary<(int, int), int>();
        var mesh = new MeshData();
        foreach (var item in items)
        {
            int before = mesh.TriangleCount;
            Industry.Build(mesh, item, lod);
            var key = ((int)Math.Floor(item.At.X / 128), (int)Math.Floor(item.At.Z / 128));
            tiles.TryGetValue(key, out var n);
            tiles[key] = n + mesh.TriangleCount - before;
        }
        return tiles;
    }

    [TestCaseSource(nameof(Seeds))]
    public void Every_tile_stays_within_its_triangle_budget(int seed)
    {
        var items = Industry.Plan(CityFixture.Generate(seed));
        var limits = new[] { 45000, 9000, 1500 };
        for (int lod = 0; lod < 3; lod++)
        {
            var tiles = TrianglesPerTile(items, lod);
            var worst = tiles.OrderByDescending(t => t.Value).First();
            TestContext.Progress.WriteLine($"seed {seed} lod{lod}: worst tile {worst.Key} {worst.Value}, total {tiles.Values.Sum()}, tiles {tiles.Count}");
            Assert.LessOrEqual(worst.Value, limits[lod], $"lod{lod} tile {worst.Key}");
        }
    }

    [TestCaseSource(nameof(Seeds))]
    public void Items_keep_to_their_zones_and_off_the_route_and_landmarks(int seed)
    {
        var city = CityFixture.Generate(seed);
        var route = new Path2(city.Roads[0].Points);
        var landmarks = city.Buildings.Where(b => b.Landmark).ToList();
        foreach (var item in Industry.Plan(city))
        {
            var box = Box(item);
            Assert.LessOrEqual(Math.Max(item.W, item.D), Industry.MaxPiece + 0.01, $"kind {item.Kind} at {item.At}");
            foreach (var c in box.Corners())
            {
                Assert.IsTrue(city.Zones.Any(z => z.IsIndustry && z.Contains(c, 0.1)), $"kind {item.Kind} at {item.At} leaves its zone");
                Assert.GreaterOrEqual(route.Distance(c), 10, $"kind {item.Kind} at {item.At} is on the route");
            }
            foreach (var l in landmarks) Assert.IsFalse(l.Footprint.Overlaps(box), $"kind {item.Kind} at {item.At} meets {l.Family}");
        }
    }

    [Test]
    public void Buildings_do_not_overlap()
    {
        var items = Industry.Plan(CityFixture.Generate(10001)).Where(i => Buildings.Contains(i.Kind)).ToList();
        for (int i = 0; i < items.Count; i++)
            for (int j = i + 1; j < items.Count; j++)
                Assert.IsFalse(Box(items[i]).Overlaps(Box(items[j]), 0.05), $"{items[i].At} and {items[j].At}");
    }

    [TestCaseSource(nameof(Seeds))]
    public void Overhead_runs_pass_between_the_buildings(int seed)
    {
        var items = Industry.Plan(CityFixture.Generate(seed));
        var buildings = items.Where(i => Buildings.Contains(i.Kind) || i.Kind == Industry.Furnace || i.Kind == Industry.Tank).ToList();
        foreach (var run in items.Where(i => i.Kind == Industry.PipeRack))
            foreach (var b in buildings)
                Assert.IsFalse(Box(run).Overlaps(Box(b), 0.05), $"rack at {run.At} runs through kind {b.Kind} at {b.At}");
    }

    [Test]
    public void Every_zone_has_its_own_character_and_no_two_halls_are_identical()
    {
        var city = CityFixture.Generate(10001);
        var items = Industry.Plan(city);
        foreach (var zone in city.Zones.Where(z => z.IsIndustry))
        {
            var here = items.Where(i => zone.Contains(i.At, 0)).ToList();
            int Count(int kind) => here.Count(i => i.Kind == kind);
            TestContext.Progress.WriteLine($"{zone.Name}: {here.Count} items; " + string.Join(" ", here.GroupBy(i => i.Kind).OrderBy(g => g.Key).Select(g => g.Key + ":" + g.Count())));
            Assert.Greater(Count(Industry.Fence), 8, zone.Name);
            Assert.Greater(Count(Industry.Gate), 1, zone.Name);
            switch (zone.Kind)
            {
                case ZoneKind.HeavyIndustry:
                    Assert.AreEqual(2, Count(Industry.Furnace)); Assert.GreaterOrEqual(Count(Industry.Chimney), 4);
                    Assert.Greater(Count(Industry.PipeRack), 15); Assert.Greater(Count(Industry.Hall), 15);
                    Assert.GreaterOrEqual(here.Where(i => i.Kind == Industry.Hall).Select(Industry.Style).Distinct().Count(), 6);
                    break;
                case ZoneKind.Logistics:
                    Assert.Greater(Count(Industry.Warehouse), 10); Assert.Greater(Count(Industry.Truck), 60); Assert.GreaterOrEqual(Count(Industry.Gatehouse), 1);
                    break;
                case ZoneKind.RailFreight:
                    Assert.Greater(Count(Industry.Wagon), 12); Assert.Greater(Count(Industry.Containers), 10);
                    Assert.GreaterOrEqual(Count(Industry.Gantry), 1); Assert.GreaterOrEqual(Count(Industry.FreightShed), 2);
                    break;
                case ZoneKind.Workshops:
                    Assert.Greater(Count(Industry.Hall), 9); Assert.GreaterOrEqual(Count(Industry.OpenShed), 1); Assert.Greater(Count(Industry.Storage), 10);
                    break;
                case ZoneKind.Utility:
                    if (Count(Industry.CoolingTower) > 0) { Assert.AreEqual(2, Count(Industry.CoolingTower)); Assert.AreEqual(2, Count(Industry.Chimney)); }
                    else { Assert.GreaterOrEqual(Count(Industry.Tank), 10); Assert.AreEqual(3, Count(Industry.Pylon)); Assert.GreaterOrEqual(Count(Industry.Transformer), 3); }
                    break;
            }
        }
        var halls = items.Where(i => i.Kind == Industry.Hall || i.Kind == Industry.Warehouse)
                         .Select(i => (i.Kind, Industry.Style(i), Math.Round(i.W, 1), Math.Round(i.D, 1), Math.Round(i.H, 1), i.Color, i.At.X, i.At.Z)).ToList();
        var shapes = halls.Select(h => (h.Item1, h.Item2, h.Item3, h.Item4, h.Item5, h.Item6)).ToList();
        // Pieces of one long building share a finish; apart from those, no two halls repeat.
        int repeats = shapes.GroupBy(s => s).Where(g => g.Count() > 1)
                            .Count(g => halls.Where(h => (h.Item1, h.Item2, h.Item3, h.Item4, h.Item5, h.Item6).Equals(g.Key)).Any(a =>
                                         halls.Where(h => (h.Item1, h.Item2, h.Item3, h.Item4, h.Item5, h.Item6).Equals(g.Key))
                                              .All(b => (a.Item7 == b.Item7 && a.Item8 == b.Item8) || Math.Abs(a.Item7 - b.Item7) + Math.Abs(a.Item8 - b.Item8) > 70)));
        Assert.AreEqual(0, repeats);
    }

    [Test]
    public void The_plan_is_deterministic_and_the_detail_seed_keeps_the_layout()
    {
        CityFixture.Route(out var line, out var stops);
        string Layout(List<SiteItem> items) => string.Join(";", items.Select(i => $"{i.Kind} {i.At} {i.Yaw} {i.W:0.00} {i.D:0.00} {i.H:0.00}"));
        var a = Industry.Plan(CityFixture.Generate(10001));
        var b = Industry.Plan(CityFixture.Generate(10001));
        Assert.AreEqual(Layout(a), Layout(b));
        CollectionAssert.AreEqual(a.Select(i => i.Variant), b.Select(i => i.Variant));
        var varied = Industry.Plan(CityGenerator.Generate(new CityGenerationConfig { Seed = 10001, DetailSeed = 77 }, line, stops));
        Assert.AreEqual(Layout(a), Layout(varied));
        CollectionAssert.AreNotEqual(a.Select(i => i.Variant).ToList(), varied.Select(i => i.Variant).ToList());
    }

    [Test]
    public void Geometry_is_finite_solids_face_outwards_and_masses_show_at_distance()
    {
        var city = CityFixture.Generate(10001);
        var items = Industry.Plan(city);
        foreach (var item in items)
            for (int lod = 0; lod < 3; lod++)
            {
                var mesh = new MeshData();
                Industry.Build(mesh, item, lod);
                Assert.IsTrue(mesh.Positions.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), $"kind {item.Kind} lod {lod}");
                if (lod == 0) Assert.Greater(mesh.TriangleCount, 0, $"kind {item.Kind} draws nothing");
                if (lod == 2 && (Buildings.Contains(item.Kind) || item.Kind == Industry.Chimney || item.Kind == Industry.Tank
                                 || item.Kind == Industry.Gantry || item.Kind == Industry.CoolingTower || item.Kind == Industry.Furnace))
                    Assert.Greater(mesh.TriangleCount, 0, $"kind {item.Kind} vanishes at distance");
            }
        // A closed solid seen from outside: the signed volume of a tank shell with its roof is positive.
        var tank = new SiteItem { Kind = Industry.Tank, At = new P2(0, 0), W = 20, D = 20, H = 10, Variant = 1 };
        var shell = new MeshData();
        Industry.Build(shell, tank, 2);
        double volume = 0;
        for (int t = 0; t < shell.Triangles.Count; t += 3)
        {
            P3 At(int k) { int i = shell.Triangles[t + k] * 3; return new P3(shell.Positions[i], shell.Positions[i + 1], shell.Positions[i + 2]); }
            volume += P3.Dot(At(0), P3.Cross(At(1), At(2))) / 6.0;
        }
        Assert.Greater(volume, 1000);
        var ground = new MeshData();
        Industry.Ground(ground, city);
        TestContext.Progress.WriteLine($"ground triangles {ground.TriangleCount}");
        Assert.Greater(ground.TriangleCount, 1000);
    }
}
