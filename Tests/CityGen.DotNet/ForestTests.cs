using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

[TestFixture]
public class ForestTests
{
    static CityPlan _city;
    static List<SiteItem> _items;

    static CityPlan City => _city ??= CityFixture.Generate(10001);
    static List<SiteItem> Items => _items ??= Forest.Plan(City);
    static LandBounds Bounds => LandBounds.Of(City.Masterplan);

    static float Ground(double x, double z) => Landscape.Height(Bounds, x, z);

    static MeshData Built(SiteItem item, int lod)
    {
        var mesh = new MeshData();
        Forest.Build(mesh, item, lod, Ground);
        return mesh;
    }

    static IEnumerable<P3> Vertices(MeshData m)
    {
        for (int i = 0; i < m.Positions.Count; i += 3) yield return new P3(m.Positions[i], m.Positions[i + 1], m.Positions[i + 2]);
    }

    [Test]
    public void PatchesSurroundTheCityOnTheLattice()
    {
        Assert.Greater(Items.Count, 400);
        var centre = new P2((Bounds.MinX + Bounds.MaxX) * 0.5, (Bounds.MinZ + Bounds.MaxZ) * 0.5);
        foreach (var item in Items)
        {
            Assert.AreEqual(Forest.PatchM * 0.5, ((item.At.X % Forest.PatchM) + Forest.PatchM) % Forest.PatchM, 1e-6);
            Assert.AreEqual(Forest.PatchM * 0.5, ((item.At.Z % Forest.PatchM) + Forest.PatchM) % Forest.PatchM, 1e-6);
        }
        var country = Items.Where(i => i.Kind == Forest.Country).ToList();
        Assert.IsTrue(country.Any(i => i.At.X < centre.X - 1200));
        Assert.IsTrue(country.Any(i => i.At.X > centre.X + 1200));
        Assert.IsTrue(country.Any(i => i.At.Z > Bounds.MaxZ + 600));
        Assert.IsTrue(country.Any(i => i.At.Z < Bounds.MinZ - 600));
    }

    [Test]
    public void EveryPatchKeepsItsTriangleBudget()
    {
        long far = 0; int near = 0, middle = 0;
        foreach (var item in Items)
        {
            int a = Built(item, 0).TriangleCount, b = Built(item, 1).TriangleCount, c = Built(item, 2).TriangleCount;
            Assert.LessOrEqual(a, 14000, $"lod0 at {item.At}");
            Assert.LessOrEqual(b, 1800, $"lod1 at {item.At}");
            Assert.LessOrEqual(c, 220, $"lod2 at {item.At}");
            near = Math.Max(near, a); middle = Math.Max(middle, b); far += c;
        }
        Assert.LessOrEqual(far, 450000);
        TestContext.Progress.WriteLine($"patches {Items.Count}, max lod0 {near}, max lod1 {middle}, lod2 total {far}");
    }

    [Test]
    public void TheWoodsAreDenseToTheNorthAndOpenToTheEast()
    {
        double Share(Func<SiteItem, bool> where) => Items.Where(i => i.Kind == Forest.Country && where(i)).Average(i => (double)Built(i, 1).TriangleCount);
        var b = Bounds;
        double north = Share(i => i.At.Z > b.MaxZ + 250 && i.At.X > b.MinX && i.At.X < b.MaxX);
        double east = Share(i => i.At.X > b.MaxX + 250 && i.At.Z > b.MinZ && i.At.Z < b.MaxZ);
        Assert.Greater(north, east * 1.5, $"north {north:0} east {east:0}");
    }

    [Test]
    public void NothingGrowsOnTheRouteTheRiverTheLineOrInTheCity()
    {
        var b = Bounds;
        foreach (var item in Items)
            foreach (var v in Vertices(Built(item, 0)))
            {
                var p = new P2(v.X, v.Z);
                if (b.Outside(v.X, v.Z) <= 0)
                {
                    // Only the fringe trees go into the city, and only its edge; a country tree's crown may just reach over.
                    Assert.Less(b.Inside(v.X, v.Z), item.Kind == Forest.Fringe ? 90 : 9, $"inside the city at {p}");
                    Assert.Greater(City.Route.Distance(p), 25, $"route at {p}");
                }
                Assert.Greater(Math.Abs(v.Z - Masterplan.RiverZ(v.X)), b.RiverHalf + 8, $"river at {p}");
                if (v.X > b.PortalWest && v.X < b.PortalEast) Assert.Greater(Math.Abs(v.Z - b.RailZ), 12, $"line at {p}");
            }
    }

    [Test]
    public void FringeTreesStandClearOfBuildingsAndRoads()
    {
        var fringe = Items.Where(i => i.Kind == Forest.Fringe).ToList();
        Assert.Greater(fringe.Count, 10);
        foreach (var item in fringe)
            for (int n = 4; n < item.Points.Length; n++)
            {
                var p = item.Points[n];
                Assert.IsFalse(City.Buildings.Any(s => Inside(s.Footprint.Grow(4.5), p)), $"building at {p}");
                foreach (var road in City.Roads)
                    Assert.Greater(new Path2(road.Points).Distance(p), road.Width * 0.5 + 4, $"{road.Name} at {p}");
            }
        static bool Inside(OBB box, P2 p)
        {
            var d = p - box.Center;
            return Math.Abs(P2.Dot(d, box.AxisX)) <= box.Width * 0.5 && Math.Abs(P2.Dot(d, box.AxisZ)) <= box.Depth * 0.5;
        }
    }

    [Test]
    public void TheSameSeedGrowsTheSameWoodsAndTheDetailSeedOnlyChangesTheTrees()
    {
        var again = Forest.Plan(CityFixture.Generate(10001));
        Assert.AreEqual(Items.Count, again.Count);
        for (int i = 0; i < Items.Count; i += 37)
        {
            Assert.AreEqual(Items[i].Variant, again[i].Variant);
            CollectionAssert.AreEqual(Built(Items[i], 0).Positions, Built(again[i], 0).Positions);
        }
        var other = CityFixture.Generate(10001);
        other.Manifest.Config.DetailSeed = 77;
        var changed = Forest.Plan(other);
        CollectionAssert.AreEqual(Items.Where(i => i.Kind == Forest.Country).Select(i => i.At.ToString()).ToArray(),
            changed.Where(i => i.Kind == Forest.Country).Select(i => i.At.ToString()).ToArray());
        Assert.AreNotEqual(Items[5].Variant, changed[5].Variant);
    }

    [Test]
    public void SolidsFaceOutward()
    {
        foreach (TreeSpecies species in Enum.GetValues(typeof(TreeSpecies)))
        {
            var full = new MeshData(); ForestMesh.Tree(full, species, 12f, 1, 0.3f);
            var far = new MeshData(); ForestMesh.Far(far, species, 12f, 1, 0.3f);
            Assert.Greater(Volume(full), 0, $"{species} full");
            Assert.LessOrEqual(far.TriangleCount, ForestMesh.FarCost(species));
            foreach (var mesh in new[] { full, far }) OutwardFromItsAxis(mesh, species.ToString());
        }
        var log = new MeshData(); ForestMesh.Log(log, 1f, 0f, 0.5f, 4f, 0, 0);
        Assert.AreEqual(6 * 0.5 * 0.25 * Math.Sin(Math.PI / 3) * 4, Volume(log), 0.02);
        var rock = new MeshData(); ForestMesh.Boulder(rock, 3f, 3f, 12345UL, 0, 7);
        Assert.Greater(Volume(rock), 20);
    }

    // No side face of a tree may look in towards the trunk line (crowns are round about their own axes).
    static void OutwardFromItsAxis(MeshData m, string what)
    {
        int inward = 0;
        for (int t = 0; t < m.Triangles.Count; t += 3)
        {
            var a = At(m, m.Triangles[t]); var b = At(m, m.Triangles[t + 1]); var c = At(m, m.Triangles[t + 2]);
            var n = P3.Cross(b - a, c - a);
            var mid = (a + b + c) * (1f / 3f);
            if (mid.X * mid.X + mid.Z * mid.Z > 4f && n.X * mid.X + n.Z * mid.Z < 0) inward++;
        }
        Assert.AreEqual(0, inward, what);
    }

    static P3 At(MeshData m, int i) => new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);

    static double Volume(MeshData m)
    {
        double v = 0;
        for (int t = 0; t < m.Triangles.Count; t += 3)
            v += P3.Dot(At(m, m.Triangles[t]), P3.Cross(At(m, m.Triangles[t + 1]), At(m, m.Triangles[t + 2]))) / 6.0;
        return v;
    }

    [Test]
    public void SurfaceFollowsTheDrawnTerrain()
    {
        var b = Bounds;
        var ground = new MeshData(); var water = new MeshData();
        var random = new CityRandom(3, CityStream.Detail);
        // The triangles the terrain is made of, sampled inside and compared with Surface at the same place.
        for (int n = 0; n < 4000; n++)
        {
            double x = random.Range(b.X0 + 1, b.X1 - 1);
            int side = random.Chance(0.5) ? -1 : 1, row = random.Int(0, Landscape.RowCount(b, side) - 1);
            double xa = b.X0 + Math.Floor((x - b.X0) / Landscape.Cell) * Landscape.Cell, u = (x - xa) / Landscape.Cell;
            double lo = Landscape.RowZ(b, xa, side, row) * (1 - u) + Landscape.RowZ(b, xa + 32, side, row) * u;
            double hi = Landscape.RowZ(b, xa, side, row + 1) * (1 - u) + Landscape.RowZ(b, xa + 32, side, row + 1) * u;
            double z = lo + (hi - lo) * random.Range(0.05, 0.95);
            var draped = new MeshData();
            Landscape.Drape(draped, b, Poly.Rect(x - 0.3, z - 0.3, x + 0.3, z + 0.3), Ground, 0f, 0, 0);
            Assert.Greater(draped.TriangleCount, 0);
            float surface = Landscape.Surface(b, x, z, Ground);
            var heights = Vertices(draped).Select(v => (double)v.Y).ToList();
            double slack = 0.05 + (heights.Max() - heights.Min());
            Assert.AreEqual(heights.Average(), surface, slack, $"at {x:0},{z:0}");
            for (int i = 1; i < draped.Normals.Count; i += 3) Assert.GreaterOrEqual(draped.Normals[i], 0f);
        }
    }

    [Test]
    public void TheRailwayRunsIntoHills()
    {
        var b = Bounds;
        foreach (double portal in new[] { b.PortalWest, b.PortalEast })
        {
            double into = portal < 0 ? -1 : 1;
            Assert.Less(Landscape.Height(b, portal, b.RailZ), 3f);
            Assert.Greater(Landscape.Height(b, portal + into * 40, b.RailZ), b.RailTop + 9);
            for (double x = b.MinX; into < 0 ? x > portal : x < b.MinX; x += into * 16)
                Assert.Less(Landscape.Height(b, x, b.RailZ), b.RailTop - 2, $"ground over the line at {x}");
        }
        for (double x = b.MaxX; x <= b.PortalEast; x += 16) Assert.Less(Landscape.Height(b, x, b.RailZ), b.RailTop - 2);
    }
}
