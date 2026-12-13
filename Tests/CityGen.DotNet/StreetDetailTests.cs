using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class StreetDetailTests
{
    const double TileM = 128;
    const int TileBudget = 25000;

    static List<StopSite> Stops(CityPlan city)
    {
        CityFixture.Route(out _, out var distances);
        var street = new Path2(city.Roads[0].Points);
        var sites = new List<StopSite>();
        foreach (var s in distances)
        {
            var p = city.Route.At(s, out var dir);
            var mid = p - dir.Right * CityGenerator.StreetOffsetFromRoute;
            sites.Add(new StopSite(mid, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI));
        }
        return sites;
    }

    static CityPlan _city; static List<StopSite> _stops; static List<DetailSpec> _specs;

    static void Fixture()
    {
        if (_specs != null) return;
        _city = CityFixture.Generate(10001);
        _stops = Stops(_city);
        _specs = StreetDetail.Plan(_city, _stops);
    }

    static string Print(DetailSpec d) => $"{d.Kind}|{d.At.X:R}|{d.At.Z:R}|{d.Yaw:R}|{d.Y:R}|{d.W}|{d.D}|{d.Color}|{d.Variant}";

    [Test]
    public void Same_plan_gives_the_same_detail_and_leaves_the_plan_alone()
    {
        Fixture();
        var again = CityFixture.Generate(10001);
        string hash = again.Manifest.PlanHash;
        var second = StreetDetail.Plan(again, Stops(again));
        CollectionAssert.AreEqual(_specs.Select(Print).ToList(), second.Select(Print).ToList());
        Assert.AreEqual(hash, CityGenerator.HashOf(again));
    }

    [Test]
    public void Every_kind_appears_and_builds_inside_its_footprint()
    {
        Fixture();
        foreach (DetailKind kind in Enum.GetValues(typeof(DetailKind)))
            Assert.IsTrue(_specs.Any(d => d.Kind == kind), "none of " + kind);
        foreach (var d in _specs)
        {
            var mesh = new MeshData();
            StreetDetail.Build(mesh, d, 0);
            Assert.Greater(mesh.TriangleCount, 0, d.Kind.ToString());
            var x = d.Footprint.AxisX; var z = d.Footprint.AxisZ;
            for (int v = 0; v < mesh.VertexCount; v++)
            {
                float y = mesh.Positions[v * 3 + 1] - d.Y;
                if (d.Kind == DetailKind.Terrace && y > 2f) continue;   // parasols overhang above head height
                var p = new P2(mesh.Positions[v * 3], mesh.Positions[v * 3 + 2]) - d.At;
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, x)), d.W * 0.5 + 0.03, d.Kind + " wider than its footprint");
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, z)), d.D * 0.5 + 0.03, d.Kind + " deeper than its footprint");
                if (d.Flat) Assert.That(y, Is.InRange(-0.001f, 0.003f), d.Kind.ToString());
                else if (d.Kind != DetailKind.WaterStairs) Assert.That(y, Is.InRange(-0.01f, d.H + 0.05f), d.Kind + " height");
            }
        }
    }

    [Test]
    public void Flat_detail_faces_up()
    {
        Fixture();
        var mesh = new MeshData();
        foreach (var d in _specs.Where(d => d.Flat).Take(4000)) StreetDetail.Build(mesh, d, 0);
        for (int v = 0; v < mesh.VertexCount; v++) Assert.Greater(mesh.Normals[v * 3 + 1], 0.9f);
    }

    [Test]
    public void Paint_on_the_route_sits_just_above_its_asphalt()
    {
        Fixture();
        var street = new Path2(_city.Roads[0].Points);
        int checkedCount = 0;
        foreach (var d in _specs.Where(d => d.Flat))
        {
            if (d.Footprint.Corners().Any(c => street.Distance(c) > StreetDetail.RouteHalf - 0.05)) continue;
            checkedCount++;
            Assert.That(d.Y, Is.InRange(0.033f, 0.041f), d.Kind + " at " + d.At);
        }
        Assert.Greater(checkedCount, 200);
    }

    [Test]
    public void Every_stop_has_its_bay_markings()
    {
        Fixture();
        foreach (var stop in _stops)
            Assert.Greater(_specs.Count(d => d.Kind == DetailKind.Paint && d.Color == Palette.Butter && P2.Distance(d.At, stop.At) < 14), 20, "stop at " + stop.At);
    }

    static IEnumerable<P2> Samples(OBB box)
    {
        var c = box.Corners();
        for (int i = 0; i < 4; i++)
            for (int k = 0; k < 4; k++) yield return c[i] + (c[(i + 1) % 4] - c[i]) * (k * 0.25);
        yield return box.Center;
    }

    [Test]
    public void Standing_detail_keeps_off_carriageways_and_walking_lines()
    {
        Fixture();
        var street = new Path2(_city.Roads[0].Points);
        var roads = _city.Roads.Skip(1).Select(r => (Half: r.Width * 0.5, Path: new Path2(r.Points))).ToList();
        foreach (var d in _specs.Where(d => !d.Flat && d.Kind != DetailKind.WaterStairs))
        {
            var near = roads.Where(r => r.Path.Distance(d.At) < r.Half + 8).ToList();
            foreach (var p in Samples(d.Footprint))
            {
                double s = street.Distance(p);
                Assert.Greater(s, StreetDetail.RouteHalf, d.Kind + " on the route at " + d.At);
                Assert.IsFalse(s > StreetDetail.WalkFrom + 0.01 && s < StreetDetail.WalkTo - 0.01, d.Kind + " on the walking line at " + d.At);
                foreach (var r in near)
                {
                    double edge = r.Path.Distance(p) - r.Half;
                    Assert.Greater(edge, 0.0, d.Kind + " on a carriageway at " + d.At);
                    Assert.IsFalse(edge > StreetDetail.SideWalkFrom + 0.01 && edge < StreetDetail.SideWalkTo - 0.01, d.Kind + " blocks a side pavement at " + d.At);
                }
            }
        }
    }

    [Test]
    public void Standing_detail_overlaps_no_building_prop_shelter_or_other_detail()
    {
        Fixture();
        var taken = new SpatialHash();
        foreach (var b in _city.Buildings) taken.Add(b.Footprint);
        foreach (var p in _city.Props)
        {
            if (p.Kind == PropKind.ForestTree) continue;
            double size = p.Kind == PropKind.Car ? 1.8 : 0.5;
            taken.Add(new OBB(p.At, size, size, p.Yaw));
        }
        var street = new Path2(_city.Roads[0].Points);
        var stopS = new List<double>();
        foreach (var stop in _stops)
        {
            street.Nearest(stop.At, out _, out _, out var s);
            stopS.Add(s);
            var at = street.At(s, out var dir);
            taken.Add(new OBB(at + dir.Right * StreetDetail.ShelterOffset, 2.2, 5.0, stop.Yaw));
        }
        foreach (var d in _specs.Where(d => !d.Flat))
        {
            Assert.IsFalse(taken.Overlaps(d.Footprint.Grow(-0.02)), d.Kind + " collides at " + d.At);
            taken.Add(d.Footprint);
            double off = street.Nearest(d.At, out var closest, out var dir, out var s);
            if (off < StreetDetail.PavementEdge && P2.Dot(d.At - closest, dir.Right) > 0)
                Assert.IsFalse(stopS.Any(t => Math.Abs(t - s) < StreetDetail.StopKeep - 1), d.Kind + " crowds a stop at " + d.At);
        }
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Tiles_stay_within_budget(int seed)
    {
        var city = CityFixture.Generate(seed);
        var stops = Stops(city);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var specs = StreetDetail.Plan(city, stops);
        TestContext.Progress.WriteLine($"seed {seed}: Plan took {clock.ElapsedMilliseconds} ms");
        foreach (int lod in new[] { 0, 1 })
        {
            var tiles = new Dictionary<(int, int), int>();
            var kinds = new Dictionary<DetailKind, int>();
            int total = 0;
            foreach (var d in specs)
            {
                var mesh = new MeshData();
                StreetDetail.Build(mesh, d, lod);
                var key = ((int)Math.Floor(d.At.X / TileM), (int)Math.Floor(d.At.Z / TileM));
                tiles.TryGetValue(key, out int n);
                tiles[key] = n + mesh.TriangleCount;
                kinds.TryGetValue(d.Kind, out int k);
                kinds[d.Kind] = k + mesh.TriangleCount;
                total += mesh.TriangleCount;
            }
            var worst = tiles.OrderByDescending(t => t.Value).First();
            var sorted = tiles.Values.OrderBy(v => v).ToList();
            TestContext.Progress.WriteLine($"lod{lod}: specs {specs.Count}, total {total}, tiles {tiles.Count}, median {sorted[sorted.Count / 2]}, worst {worst.Value} at {worst.Key}");
            TestContext.Progress.WriteLine("  " + string.Join(", ", kinds.Where(k => k.Value > 0).OrderByDescending(k => k.Value)
                .Select(k => $"{k.Key} {specs.Count(s => s.Kind == k.Key)}/{k.Value}")));
            Assert.LessOrEqual(worst.Value, lod == 0 ? TileBudget : 2500);
        }
    }
}
