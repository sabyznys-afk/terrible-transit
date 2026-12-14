using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

/// <summary>Retail and business parks, the bus station and depot, and the woods inside the city.</summary>
public class HubTests
{
    static readonly int[] Seeds = { 10001, 7, 424242 };

    static double Area(CityPlan city, ZoneKind kind) => city.Zones.Where(z => z.Kind == kind).Sum(z => Poly.Area(z.Outline));

    static OBB Box(SiteItem i) => new OBB(i.At, i.W, i.D, i.Yaw);

    [TestCaseSource(nameof(Seeds))]
    public void EveryKindOfZoneExistsAndHoldsItsThings(int seed)
    {
        var city = CityFixture.Generate(seed);
        var items = Hubs.Plan(city);
        foreach (var zone in city.Zones.Where(z => z.IsHub))
        {
            var inside = items.Where(i => zone.Contains(i.At, 0.5)).ToList();
            int Count(int kind) => inside.Count(i => i.Kind == kind);
            switch (zone.Kind)
            {
                case ZoneKind.RetailPark: Assert.GreaterOrEqual(Count(Hubs.Store), 4, zone.Name); Assert.GreaterOrEqual(Count(Hubs.CarRow), 8, zone.Name); break;
                case ZoneKind.BusinessPark: Assert.GreaterOrEqual(Count(Hubs.Office), 6, zone.Name); Assert.GreaterOrEqual(Count(Hubs.CarRow), 6, zone.Name); break;
                case ZoneKind.BusStation: Assert.GreaterOrEqual(Count(Hubs.Platform), 3, zone.Name); Assert.GreaterOrEqual(Count(Hubs.Bus), 2, zone.Name); Assert.AreEqual(1, Count(Hubs.Terminal), zone.Name); break;
                case ZoneKind.BusDepot: Assert.GreaterOrEqual(Count(Hubs.Bus), 15, zone.Name); Assert.AreEqual(1, Count(Hubs.DepotShed), zone.Name); break;
                case ZoneKind.Woodland: Assert.GreaterOrEqual(inside.Where(i => i.Kind == Hubs.Grove).Sum(i => i.Points.Length), (int)(Poly.Area(zone.Outline) / 120), zone.Name + " is too thin to read as a wood"); break;
            }
        }
        foreach (ZoneKind kind in new[] { ZoneKind.RetailPark, ZoneKind.BusinessPark, ZoneKind.BusStation, ZoneKind.BusDepot, ZoneKind.Woodland })
            Assert.Greater(Area(city, kind), 0, $"{kind} is missing");
        Assert.Greater(Area(city, ZoneKind.Woodland), 200000, "the woods inside the city must be large");
    }

    [TestCaseSource(nameof(Seeds))]
    public void NothingLeavesItsZoneOverlapsOrStandsOnTheRoute(int seed)
    {
        var city = CityFixture.Generate(seed);
        var hubs = city.Zones.Where(z => z.IsHub).ToList();
        var items = Hubs.Plan(city);
        foreach (var item in items)
        {
            var points = item.Kind == Hubs.Grove ? item.Points : Box(item).Corners();
            foreach (var p in points)
            {
                Assert.IsTrue(hubs.Any(z => z.Contains(p, 0.1)), $"kind {item.Kind} at {item.At} leaves its zone");
                Assert.Greater(city.Route.Distance(p), 5.0, $"kind {item.Kind} at {p} stands on the route");
            }
        }
        foreach (var mark in city.Buildings.Where(b => b.Landmark))
            foreach (var item in items.Where(i => i.Kind != Hubs.Grove))
                Assert.IsFalse(Box(item).Overlaps(mark.Footprint), $"kind {item.Kind} stands in the {mark.Family}");
        // Vehicles, buildings and shelters never stand in each other.
        var solid = items.Where(i => i.Kind == Hubs.Store || i.Kind == Hubs.Office || i.Kind == Hubs.CarRow || i.Kind == Hubs.Bus
            || i.Kind == Hubs.Platform || i.Kind == Hubs.Terminal || i.Kind == Hubs.DepotShed || i.Kind == Hubs.FuelCanopy || i.Kind == Hubs.PylonSign).ToList();
        for (int a = 0; a < solid.Count; a++)
            for (int b = a + 1; b < solid.Count; b++)
                Assert.IsFalse(Box(solid[a]).Overlaps(Box(solid[b])), $"kinds {solid[a].Kind} and {solid[b].Kind} overlap near {solid[a].At}");
    }

    [Test]
    public void TheSameSeedPlacesTheSameThingsAndAnotherSeedDoesNot()
    {
        string Picture(int seed) => string.Join(";", Hubs.Plan(CityFixture.Generate(seed)).Select(i => $"{i.Kind}@{i.At}:{(i.Points == null ? 0 : i.Points.Length)}"));
        var first = Picture(10001);
        Assert.AreEqual(first, Picture(10001));
        Assert.AreNotEqual(first, Picture(7));
    }

    [Test]
    public void EveryLevelOfDetailBuildsAndGetsCheaper()
    {
        var city = CityFixture.Generate(10001);
        var triangles = new int[3];
        for (int lod = 0; lod < 3; lod++)
        {
            var mesh = new MeshData();
            foreach (var item in Hubs.Plan(city)) Hubs.Build(mesh, item, lod);
            triangles[lod] = mesh.TriangleCount;
        }
        var ground = new MeshData();
        Hubs.Ground(ground, city);
        TestContext.Progress.WriteLine($"hub triangles by level: {triangles[0]}, {triangles[1]}, {triangles[2]}; ground {ground.TriangleCount}");
        Assert.Greater(ground.TriangleCount, 0);
        Assert.Greater(triangles[0], triangles[1]);
        Assert.Greater(triangles[1], triangles[2]);
        Assert.Greater(triangles[2], 0);
        for (int i = 1; i < ground.Normals.Count; i += 3) Assert.Greater(ground.Normals[i], 0.99f, "a ground face looks down");
    }
}
