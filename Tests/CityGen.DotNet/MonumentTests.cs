using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class MonumentTests
{
    static readonly Family[] Families =
    {
        Family.MarketHall, Family.Museum, Family.Library, Family.Stadium, Family.University, Family.Conservatory, Family.WaterTower,
        Family.Fountain, Family.ExhibitionCentre, Family.Cathedral, Family.TownHall, Family.RailwayStation, Family.OperaHouse, Family.TowerNeedle
    };

    static CityPlan _city;
    static CityPlan City => _city ?? (_city = CityFixture.Generate(10001));

    static BuildingSpec Placed(Family family) => City.Buildings.First(b => b.Family == family);

    static P3 Vertex(MeshData m, int i) => new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);

    static void Sound(MeshData m, string what)
    {
        for (int t = 0; t < m.TriangleCount; t++)
        {
            var a = Vertex(m, m.Triangles[t * 3]);
            var cross = P3.Cross(Vertex(m, m.Triangles[t * 3 + 1]) - a, Vertex(m, m.Triangles[t * 3 + 2]) - a);
            Assert.Greater(P3.Dot(cross, cross), 1e-10f, $"degenerate: {what} triangle {t} at {a.X},{a.Y},{a.Z}");
            int n = m.Triangles[t * 3];
            var stored = new P3(m.Normals[n * 3], m.Normals[n * 3 + 1], m.Normals[n * 3 + 2]);
            Assert.Greater(P3.Dot(cross.Normalized, stored), 0.3f, $"winding: {what} triangle {t} at {a.X},{a.Y},{a.Z}");
        }
    }

    [TestCaseSource(nameof(Families))]
    public void A_monument_keeps_its_budget_bounds_and_height(Family family)
    {
        Assert.IsTrue(Arch.IsMonument(family));
        var spec = Placed(family);
        for (int lod = 0; lod < 3; lod++)
        {
            var m = new MeshData();
            Arch.Build(m, spec, lod);
            Assert.LessOrEqual(m.TriangleCount, lod == 0 ? Arch.MonumentBudget : Arch.MonumentSkylineBudget, $"{family} lod{lod}");
            TestContext.Out.WriteLine($"{family} {spec.Footprint.Width:0.0}x{spec.Footprint.Depth:0.0}x{spec.Height:0} lod{lod} {m.TriangleCount}");
            Sound(m, $"{family} lod{lod}");

            var box = spec.Footprint.Grow(0.96);
            float top = 0f;
            for (int v = 0; v < m.VertexCount; v++)
            {
                var p = new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]) - box.Center;
                float y = m.Positions[v * 3 + 1];
                top = Math.Max(top, y);
                double x = P2.Dot(p, box.AxisX), z = P2.Dot(p, box.AxisZ);
                Assert.LessOrEqual(Math.Abs(x), box.Width * 0.5, $"{family} lod{lod} sticks out sideways at {x:0.00},{y:0.00},{z:0.00}");
                Assert.LessOrEqual(Math.Abs(z), box.Depth * 0.5, $"{family} lod{lod} sticks out in depth at {x:0.00},{y:0.00},{z:0.00}");
                Assert.That(y, Is.InRange(-4.5f, (float)spec.Height + 0.05f), $"{family} lod{lod} height at {x:0.00},{y:0.00},{z:0.00}");
                Assert.GreaterOrEqual(y, -Arch.Plinth - 0.01f, $"{family} lod{lod} below ground");
            }
            // The stadium's height is its masts, the fountain's its figure: all must use the height given, far away too.
            Assert.Greater(top, (float)spec.Height * 0.85f, $"{family} lod{lod} is too low");
        }
    }

    /// <summary>A landmark may be shrunk to fit its block; a sample of odd footprints must still be sound.</summary>
    [TestCaseSource(nameof(Families))]
    public void A_monument_holds_together_at_other_sizes(Family family)
    {
        var placed = Placed(family);
        foreach (double scale in new[] { 0.6, 0.8 })
        {
            var spec = new BuildingSpec
            {
                Family = family, Footprint = new OBB(new P2(40, -20), placed.Footprint.Width * scale, placed.Footprint.Depth * scale, 37),
                Floors = placed.Floors, FloorHeight = 4, Height = placed.Height, Wall = placed.Wall, RoofColor = placed.RoofColor,
                Trim = placed.Trim, Variant = 5, Id = 5
            };
            for (int lod = 0; lod < 2; lod++)
            {
                var m = new MeshData();
                Arch.Build(m, spec, lod);
                Sound(m, $"{family} x{scale} lod{lod}");
            }
        }
    }

    [Test]
    public void Squares_are_paved_clear_of_the_route_and_the_fountain_has_water()
    {
        var ground = new MeshData(); var water = new MeshData();
        Arch.MonumentGround(ground, water, City);
        Assert.Greater(ground.TriangleCount, 500);
        Assert.Greater(water.TriangleCount, 0);
        Sound(ground, "ground"); Sound(water, "water");
        for (int v = 0; v < ground.VertexCount; v++)
        {
            var p = Vertex(ground, v);
            var at = new P2(p.X, p.Z);
            Assert.IsTrue(City.Zones.Any(z => z.Kind == ZoneKind.LandmarkPlaza && z.Contains(at, 0.5)), "outside every square at " + at);
            Assert.GreaterOrEqual(City.Route.Distance(at), 9.9, "too near the route at " + at);
        }
        TestContext.Out.WriteLine($"ground {ground.TriangleCount} water {water.TriangleCount}");
    }

    [Test]
    public void The_river_bridge_leaves_the_bus_its_room()
    {
        var m = new MeshData();
        Arch.RiverBridge(m, City);
        Assert.Greater(m.TriangleCount, 500);
        Sound(m, "bridge");
        float top = 0f;
        for (int t = 0; t < m.TriangleCount; t++)
        {
            // corners, edge middles and the centre of every triangle
            var a = Vertex(m, m.Triangles[t * 3]); var b = Vertex(m, m.Triangles[t * 3 + 1]); var c = Vertex(m, m.Triangles[t * 3 + 2]);
            foreach (var p in new[] { a, b, c, (a + b) * 0.5f, (b + c) * 0.5f, (c + a) * 0.5f, (a + b + c) * (1f / 3f) })
            {
                top = Math.Max(top, p.Y);
                if (p.Y < 0.05f || p.Y >= 6f) continue;
                double distance = City.Route.Distance(new P2(p.X, p.Z));
                Assert.GreaterOrEqual(distance, 6.0, $"in the bus's way at {p.X:0.0},{p.Y:0.0},{p.Z:0.0}");
            }
        }
        Assert.Greater(top, 20f);
        TestContext.Out.WriteLine($"bridge {m.TriangleCount}, top {top:0.0}");
    }

    [Test]
    public void The_station_front_keeps_a_frieze_for_its_name()
    {
        var scan = new Signage.FrontScan();
        var spec = Placed(Family.RailwayStation);
        scan.Scan(spec, 14f);
        float half = (float)spec.Footprint.Width * 0.5f;
        Assert.IsTrue(scan.Find(-half + 0.2f, half - 0.2f, 1.3f, 12f, out float v, out _, out _, out _), "no room for the name");
        TestContext.Out.WriteLine($"name board possible from {v:0.0} m");
    }
}
