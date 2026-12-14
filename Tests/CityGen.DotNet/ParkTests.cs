using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class ParkTests
{
    static readonly Dictionary<int, CityPlan> Cities = new Dictionary<int, CityPlan>();

    static CityPlan City(int seed) => Cities.TryGetValue(seed, out var c) ? c : Cities[seed] = CityFixture.Generate(seed);

    static IEnumerable<P2> Spots(SiteItem item) => item.Points ?? new[] { item.At };

    static IEnumerable<P3> Vertices(MeshData m)
    {
        for (int i = 0; i < m.VertexCount; i++) yield return new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
    }

    static (P3 a, P3 b, P3 c) Triangle(MeshData m, int t)
    {
        P3 V(int i) => new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
        return (V(m.Triangles[t * 3]), V(m.Triangles[t * 3 + 1]), V(m.Triangles[t * 3 + 2]));
    }

    static string Fingerprint(IEnumerable<SiteItem> items) =>
        string.Join(";", items.Select(i => $"{i.Kind},{i.At},{i.Yaw:0.0},{i.Color},{i.Variant}," + (i.Points == null ? "" : string.Join("", i.Points))));

    [Test]
    public void ThePlanIsTheSameEveryTime() =>
        Assert.AreEqual(Fingerprint(Parks.Plan(City(1))), Fingerprint(Parks.Plan(CityFixture.Generate(1))));

    [Test]
    public void TheDetailSeedReplantsButDoesNotRebuild()
    {
        CityFixture.Route(out var line, out var stops);
        var other = CityGenerator.Generate(new CityGenerationConfig { Seed = 1, DetailSeed = 4242 }, line, stops, null);
        var planting = new[] { Parks.TreeCluster, Parks.Shrubs, Parks.Flowers, Parks.Reeds, Parks.Rocks };
        List<SiteItem> Built(CityPlan city) => Parks.Plan(city).Where(i => !planting.Contains(i.Kind)).ToList();
        List<SiteItem> Trees(CityPlan city) => Parks.Plan(city).Where(i => i.Kind == Parks.TreeCluster).ToList();
        Assert.AreEqual(Fingerprint(Built(City(1))), Fingerprint(Built(other)));
        Assert.AreNotEqual(Fingerprint(Trees(City(1))), Fingerprint(Trees(other)));
    }

    [TestCase(1)]
    [TestCase(20260101)]
    [TestCase(77)]
    public void EveryParkIsPlantedAndNothingLeavesItsZone(int seed)
    {
        var city = City(seed);
        var items = Parks.Plan(city);
        var route = new Path2(city.Roads[0].Points);
        var parks = city.Zones.Where(z => z.IsPark).ToList();
        foreach (var zone in parks)
        {
            var inside = items.Where(i => zone.Contains(i.At, 0.5)).ToList();
            Assert.Greater(inside.Where(i => i.Kind == Parks.TreeCluster).Sum(i => i.Points.Length), 30, zone.Name);
            Assert.IsTrue(inside.Any(i => i.Kind == Parks.Gate), zone.Name + " has no gate");
            Assert.IsTrue(inside.Any(i => i.Kind == Parks.Bench), zone.Name + " has no bench");
            Assert.IsTrue(inside.Any(i => i.Kind == Parks.Lamp), zone.Name + " has no lamp");
        }
        foreach (var item in items)
            foreach (var p in Spots(item))
            {
                Assert.IsTrue(parks.Any(z => z.Contains(p, 0.5)), $"kind {item.Kind} outside every park at {p}");
                Assert.GreaterOrEqual(route.Distance(p), 10.0, $"kind {item.Kind} at {p}");
            }
        var central = parks.Single(z => z.Kind == ZoneKind.CentralPark);
        foreach (int kind in new[] { Parks.Monument, Parks.Bandstand, Parks.Bridge, Parks.Playground, Parks.Cafe, Parks.Sculpture, Parks.InfoBoard })
            Assert.IsTrue(items.Any(i => i.Kind == kind && central.Contains(i.At)), "central park lacks kind " + kind);
    }

    [TestCase(20260101)]
    [TestCase(77)]
    public void LandmarksStayClearAndTreesStayDry(int seed)
    {
        var city = City(seed);
        var items = Parks.Plan(city);
        var mesh = new MeshData();
        foreach (var item in items) Parks.Build(mesh, item, 0);
        foreach (var b in city.Buildings.Where(b => b.Landmark))
        {
            var box = b.Footprint;
            foreach (var v in Vertices(mesh))
            {
                var d = new P2(v.X, v.Z) - box.Center;
                Assert.IsFalse(Math.Abs(P2.Dot(d, box.AxisX)) < box.Width * 0.5 && Math.Abs(P2.Dot(d, box.AxisZ)) < box.Depth * 0.5,
                    $"park geometry inside {b.Family} at ({v.X:0},{v.Z:0})");
            }
        }
        var ground = new MeshData(); var water = new MeshData();
        Parks.Ground(ground, water, city);
        // Paths, plazas and beds (everything above the lawn) keep out of the buildings too.
        foreach (var v in Vertices(ground).Where(v => v.Y > 0.121f))
            foreach (var b in city.Buildings.Where(b => b.Landmark))
            {
                var d = new P2(v.X, v.Z) - b.Footprint.Center;
                Assert.IsFalse(Math.Abs(P2.Dot(d, b.Footprint.AxisX)) < b.Footprint.Width * 0.5 && Math.Abs(P2.Dot(d, b.Footprint.AxisZ)) < b.Footprint.Depth * 0.5,
                    $"park paving inside {b.Family} at ({v.X:0},{v.Z:0})");
            }
        var trunks = items.Where(i => i.Kind == Parks.TreeCluster).SelectMany(i => i.Points).ToList();
        for (int t = 0; t < water.TriangleCount; t++)
        {
            var (a, b, c) = Triangle(water, t);
            foreach (var p in trunks)
            {
                double Side(P3 u, P3 v) => (v.X - u.X) * (p.Z - u.Z) - (v.Z - u.Z) * (p.X - u.X);
                double s0 = Side(a, b), s1 = Side(b, c), s2 = Side(c, a);
                Assert.IsFalse((s0 > 0.01 && s1 > 0.01 && s2 > 0.01) || (s0 < -0.01 && s1 < -0.01 && s2 < -0.01), "tree in the water at " + p);
            }
        }
    }

    [Test]
    public void GroundAndWaterLieFlatAndFaceUp()
    {
        var ground = new MeshData(); var water = new MeshData();
        Parks.Ground(ground, water, City(20260101));
        Assert.Greater(water.TriangleCount, 100);
        foreach (var m in new[] { ground, water })
            for (int t = 0; t < m.TriangleCount; t++)
            {
                var (a, b, c) = Triangle(m, t);
                var n = P3.Cross(b - a, c - a);
                bool wall = Math.Abs(a.Y - b.Y) > 0.01f || Math.Abs(a.Y - c.Y) > 0.01f;
                if (!wall) Assert.GreaterOrEqual(n.Y, 0f, $"face down at ({a.X:0},{a.Z:0})");
                Assert.That(a.Y, Is.InRange(0.02f, 0.2f));
            }
    }

    [TestCase(20260101)]
    [TestCase(2931)]
    [TestCase(8793)]
    public void EveryParkGateHasAPath(int seed)
    {
        var city = City(seed);
        var ground = new MeshData(); var water = new MeshData();
        Parks.Ground(ground, water, city);
        var paths = Vertices(ground).Where(v => v.Y > 0.137f).ToList();
        var items = Parks.Plan(city);
        var gates = items.Where(i => i.Kind == Parks.Gate).ToList();
        Assert.Greater(gates.Count, 30);
        foreach (var gate in gates)
            Assert.IsTrue(paths.Any(v => P2.Distance(new P2(v.X, v.Z), gate.At) < 8), "no path at the gate at " + gate.At);
    }

    [TestCase(1)]
    [TestCase(20260101)]
    [TestCase(77)]
    public void TilesStayInBudget(int seed)
    {
        var items = Parks.Plan(City(seed));
        int[] budget = { 45000, 8000, 900 };
        foreach (var tile in items.GroupBy(i => ((int)Math.Floor(i.At.X / 128), (int)Math.Floor(i.At.Z / 128))))
            for (int lod = 0; lod < 3; lod++)
            {
                var mesh = new MeshData();
                foreach (var item in tile) Parks.Build(mesh, item, lod);
                Assert.LessOrEqual(mesh.TriangleCount, budget[lod], $"tile {tile.Key} lod {lod}");
            }
    }

    [Test]
    public void CrownsAreClosedAndFaceOutward()
    {
        // The far masses are closed solids, so their signed volume must be positive.
        foreach (var item in Parks.Plan(City(1)).Where(i => i.Kind == Parks.TreeCluster).Take(20))
        {
            var mesh = new MeshData();
            Parks.Build(mesh, item, 2);
            double volume = 0;
            var origin = new P3(item.At.X, 0, item.At.Z);
            for (int t = 0; t < mesh.TriangleCount; t++)
            {
                var (a, b, c) = Triangle(mesh, t);
                volume += P3.Dot(a - origin, P3.Cross(b - origin, c - origin)) / 6.0;
            }
            Assert.Greater(volume, 5.0, "inside-out crown at " + item.At);
        }
    }
}
