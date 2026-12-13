using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class SignageTests
{
    static readonly Dictionary<int, (CityPlan City, List<SignSpec> Signs)> Cache = new Dictionary<int, (CityPlan, List<SignSpec>)>();

    static List<StopSite> Stops(CityPlan city)
    {
        CityFixture.Route(out _, out var at);
        var street = new Path2(city.Roads[0].Points);
        var stops = new List<StopSite>();
        foreach (var s in at)
        {
            var p = city.Route.At(s, out var d);
            street.Nearest(p - d.Right * CityGenerator.StreetOffsetFromRoute, out var middle, out var dir, out _);
            stops.Add(new StopSite(middle, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI));
        }
        return stops;
    }

    static (CityPlan City, List<SignSpec> Signs) For(int seed)
    {
        if (!Cache.TryGetValue(seed, out var found))
        {
            var city = CityFixture.Generate(seed);
            Cache[seed] = found = (city, Signage.Plan(city, Stops(city)));
        }
        return found;
    }

    static string Describe(SignSpec s) =>
        FormattableString.Invariant($"{s.Kind} {s.At} {s.Yaw:0.00} {s.BaseY:0.00} {s.Bottom:0.00} {s.Width:0.00}x{s.Height:0.00} {s.Text}|{s.Text2} {s.Value} {s.Background}/{s.Ink}");

    static IEnumerable<P2> Samples(OBB box)
    {
        P2 x = box.AxisX * box.Width, z = box.AxisZ * box.Depth;
        for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 2; j++)
                yield return box.Center + x * (i / 8.0 - 0.5) + z * (j / 2.0 - 0.5);
    }

    static double ToRoad(P2 p, Road road)
    {
        double best = double.MaxValue;
        for (int i = 0; i + 1 < road.Points.Count; i++)
        {
            P2 a = road.Points[i], ab = road.Points[i + 1] - a;
            double len = P2.Dot(ab, ab), t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
            best = Math.Min(best, P2.Distance(p, a + ab * t));
        }
        return best;
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Plans_are_deterministic_and_leave_the_city_alone(int seed)
    {
        var (city, signs) = For(seed);
        var again = CityFixture.Generate(seed);
        var second = Signage.Plan(again, Stops(again));
        CollectionAssert.AreEqual(signs.Select(Describe).ToList(), second.Select(Describe).ToList());
        Assert.AreEqual(city.Manifest.PlanHash, CityGenerator.HashOf(city));
        CollectionAssert.AreEqual(Signage.StreetNames(city), Signage.StreetNames(again));
    }

    [Test]
    public void Every_kind_is_placed_and_catalogued()
    {
        var (_, signs) = For(10001);
        foreach (SignKind kind in Enum.GetValues(typeof(SignKind)))
        {
            Assert.AreEqual(kind, Signage.TypeOf(kind).Kind);
            TestContext.Progress.WriteLine($"{kind}: {signs.Count(s => s.Kind == kind)}");
            Assert.IsTrue(signs.Any(s => s.Kind == kind), kind.ToString());
        }
        TestContext.Progress.WriteLine("total " + signs.Count);
        CityFixture.Route(out _, out var stops);
        foreach (var kind in new[] { SignKind.StopFlag, SignKind.Timetable, SignKind.RouteBoard })
            Assert.AreEqual(stops.Count, signs.Count(s => s.Kind == kind), kind + " at every stop");
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void No_sign_stands_on_a_carriageway(int seed)
    {
        var (city, signs) = For(seed);
        foreach (var s in signs)
            foreach (var p in Samples(s.Footprint))
                foreach (var road in city.Roads)
                    if (ToRoad(p, road) <= road.Width * 0.5) Assert.Fail(Describe(s) + " on " + road.Name);
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Posts_stay_out_of_the_walking_middle_of_the_route_pavement(int seed)
    {
        var (city, signs) = For(seed);
        var street = city.Roads[0];
        // Stop flags, street furniture and plates: at the kerb (3.8..5.4 m from the street's middle) or beyond the pavement.
        foreach (var s in signs.Where(s => s.Kind != SignKind.ShopFront))
        {
            // The post: a direction sign's and a name blade's stand at one end of the plate.
            var post = s.At;
            if (s.Kind == SignKind.Direction) post = s.At - s.Footprint.AxisX * (s.Width * 0.5 - 0.15);
            if (s.Kind == SignKind.StreetName) post = s.At + s.Footprint.AxisX * ((s.Value & 2) != 0 ? s.Width * 0.5 + 0.04 : -0.04 - s.Width * 0.5);
            if (s.Kind == SignKind.StreetName && (s.Value & 1) == 0) continue;
            double d = ToRoad(post, street);
            Assert.IsFalse(d > 5.4 && d < 7.6, Describe(s) + " at " + d);
        }
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Street_furniture_is_outside_every_building(int seed)
    {
        var (city, signs) = For(seed);
        var built = new SpatialHash();
        foreach (var b in city.Buildings) built.Add(b.Footprint);
        foreach (var s in signs.Where(s => s.Kind != SignKind.ShopFront))
            Assert.IsFalse(built.Overlaps(s.Footprint), Describe(s));
    }

    [Test]
    public void Fascias_sit_flush_on_generated_fronts_with_nothing_over_them()
    {
        var (city, signs) = For(10001);
        var fascias = signs.Where(s => s.Kind == SignKind.ShopFront).ToList();
        Assert.Greater(fascias.Count, 100);
        var meshes = new Dictionary<BuildingSpec, MeshData>();
        int checkedCount = 0;
        for (int n = 0; n < fascias.Count; n += 5)
        {
            var s = fascias[n];
            var b = city.Buildings.Where(c => Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisX)) <= c.Footprint.Width * 0.5
                    && Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisZ)) <= c.Footprint.Depth * 0.5 + 0.9 && Math.Abs(c.Footprint.Yaw - s.Yaw) < 0.001)
                .OrderBy(c => Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisX))).First();
            Assert.IsNull(b.Prefab, "authored prefabs carry their own signs");
            if (!meshes.TryGetValue(b, out var mesh)) { meshes[b] = mesh = new MeshData(); Arch.Build(mesh, b, 0); }
            var facing = s.Facing;
            var right = s.Footprint.AxisX;
            // Rays from just in front of the board into the wall: the first thing met is wall, 0 to 8 cm behind.
            foreach (double fu in new[] { -0.45, -0.2, 0.05, 0.3, 0.45 })
                foreach (double fv in new[] { 0.15, 0.5, 0.85 })
                {
                    var on = s.At + right * (s.Width * fu);
                    float y = (float)(s.Bottom + s.Height * fv);
                    var from = on + facing * 1.5;
                    double hit = Ray(mesh, from, y, facing * -1);
                    if (hit < 1.45 || hit > 1.58) Assert.Fail($"{Describe(s)} on {b.Family} at {fu},{fv}: first hit {hit}");
                }
            checkedCount++;
        }
        Assert.Greater(checkedCount, 20);
    }

    static double Ray(MeshData m, P2 from, float y, P2 dir)
    {
        var o = new P3((float)from.X, y, (float)from.Z);
        var d = new P3((float)dir.X, 0f, (float)dir.Z);
        double best = double.MaxValue;
        for (int t = 0; t < m.TriangleCount; t++)
        {
            P3 V(int k) { int i = m.Triangles[t * 3 + k]; return new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]); }
            P3 a = V(0), e1 = V(1) - a, e2 = V(2) - a, p = P3.Cross(d, e2);
            float det = P3.Dot(e1, p);
            if (Math.Abs(det) < 1e-7f) continue;
            var s = o - a;
            float u = P3.Dot(s, p) / det;
            var q = P3.Cross(s, e1);
            float v = P3.Dot(d, q) / det;
            if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue;
            float hit = P3.Dot(e2, q) / det;
            if (hit > 0f && hit < best) best = hit;
        }
        return best;
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Street_names_are_deterministic_unique_and_drawable(int seed)
    {
        var (city, _) = For(seed);
        var names = Signage.StreetNames(city);
        Assert.AreEqual(city.Roads.Count, names.Length);
        var major = Enumerable.Range(0, names.Length).Where(i => city.Roads[i].Class != RoadClass.Local).Select(i => city.Roads[i]).ToList();
        var majorNames = Enumerable.Range(0, names.Length).Where(i => city.Roads[i].Class == RoadClass.Route || city.Roads[i].Class == RoadClass.Arterial).Select(i => names[i]).ToList();
        CollectionAssert.AllItemsAreUnique(majorNames);
        foreach (var n in names) foreach (var c in n) Assert.IsTrue(StrokeFont.Has(c), n);
        var other = Signage.StreetNames(For(seed == 10001 ? 57291 : 10001).City);
        CollectionAssert.AreNotEqual(names, other);
        CollectionAssert.AllItemsAreUnique(Signage.StopNames(city, Stops(city)));
    }

    [TestCase(10001)]
    public void The_post_does_not_run_through_a_street_name(int seed)
    {
        var names = For(seed).Signs.FindAll(s => s.Kind == SignKind.StreetName);
        int crossed = 0;
        foreach (var lower in names)
        {
            if ((lower.Value & 1) == 0) continue;
            var post = lower.At + lower.Footprint.AxisX * ((lower.Value & 2) != 0 ? lower.Width * 0.5 + 0.04 : -0.04 - lower.Width * 0.5);
            foreach (var blade in names)
            {
                if (P2.Distance(blade.At, post) > blade.Width * 0.5 + 0.1) continue;
                double along = Math.Abs(P2.Dot(post - blade.At, blade.Footprint.AxisX));
                Assert.That(along, Is.GreaterThanOrEqualTo(blade.Width * 0.5 + 0.039), "post inside " + blade.Text);
                if ((blade.Value & 1) == 0) crossed++;
            }
        }
        Assert.That(crossed, Is.GreaterThan(0));
    }

    [Test]
    public void The_font_has_every_character_the_signs_use()
    {
        foreach (var c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÁČĎÉĚÍŇÓŘŠŤÚŮÝŽáčďéěíňóřšťúůýž.,:;!?-–'\"()/&+%#*=<>←→↑ ")
            Assert.IsTrue(StrokeFont.Has(c), c.ToString());
        var (_, signs) = For(10001);
        foreach (var s in signs)
            foreach (var text in new[] { s.Text, s.Text2 })
                if (text != null) foreach (var c in text) Assert.IsTrue(c == '\n' || StrokeFont.Has(c), text);
    }

    // For a sign facing f, the viewer's right is (-f.z, f.x): looking north (f = south), that is east.
    [TestCase(0, -1)]
    [TestCase(0, 1)]
    [TestCase(1, 0)]
    [TestCase(-1, 0)]
    [TestCase(0.6, -0.8)]
    public void Text_is_never_mirrored(double fx, double fz)
    {
        var right = new P2(-fz, fx);
        var face = StrokeFont.FaceToward(new P3(0f, 0f, 0f), new P3((float)fx, 0f, (float)fz));
        // "L." : the upright of the L is at the left, the dot at the right.
        var m = new MeshData();
        StrokeFont.Draw(m, "L", face, 0f, 0f, 1f, 0, 0f);
        int vertices = m.VertexCount;
        float high = 0f; int n = 0;
        for (int v = 0; v < vertices; v++)
            if (m.Positions[v * 3 + 1] > 0.5f) { high += (float)P2.Dot(new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]), right); n++; }
        Assert.Less(high / n, StrokeFont.Width("L", 1f) * 0.3f, "the upright of L must be on the viewer's left");
        StrokeFont.Draw(m, " I", face, StrokeFont.Width("L", 1f), 0f, 1f, 0, 0f);
        for (int v = vertices; v < m.VertexCount; v++)
            Assert.Greater(P2.Dot(new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]), right), StrokeFont.Width("L", 1f), "text advances to the viewer's right");
        for (int k = 0; k < m.VertexCount; k++)
            Assert.Greater(m.Normals[k * 3] * fx + m.Normals[k * 3 + 2] * fz, 0.99, "glyphs face the viewer");
    }

    [Test]
    public void Signs_built_from_specs_read_the_right_way()
    {
        foreach (double yaw in new[] { 0.0, 90.0, 180.0, 233.0 })
        {
            var spec = new SignSpec { Kind = SignKind.ShopFront, At = new P2(5, 7), Yaw = yaw, Width = 6, Height = 1.5f, Bottom = 0, Text = "L", Background = 1, Ink = 2 };
            var m = new MeshData();
            Signage.Build(m, spec, 0);
            var right = new P2(-spec.Facing.Z, spec.Facing.X);
            double low = 0, high = 0; int nl = 0, nh = 0;
            for (int v = 0; v < m.VertexCount; v++)
            {
                if (m.Attributes[v * 2] != 2) continue;
                double u = P2.Dot(new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]) - spec.At, right);
                if (m.Positions[v * 3 + 1] > 0.9f) { high += u; nh++; } else { low += u; nl++; }
                Assert.Greater(m.Normals[v * 3] * spec.Facing.X + m.Normals[v * 3 + 2] * spec.Facing.Z, 0.99);
            }
            Assert.Less(high / nh, low / nl, "yaw " + yaw);
        }
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Every_tile_keeps_its_triangle_budget_and_bounds(int seed)
    {
        var (_, signs) = For(seed);
        var tiles = new Dictionary<(int, int), int>();
        var far = new Dictionary<(int, int), int>();
        var byKind = new Dictionary<SignKind, int>();
        var m = new MeshData();
        long total = 0, total1 = 0;
        foreach (var s in signs)
        {
            var key = ((int)Math.Floor(s.At.X / Signage.TileM), (int)Math.Floor(s.At.Z / Signage.TileM));
            m = new MeshData();
            Signage.Build(m, s, 0);
            tiles.TryGetValue(key, out var t); tiles[key] = t + m.TriangleCount;
            byKind.TryGetValue(s.Kind, out var k); byKind[s.Kind] = k + m.TriangleCount;
            total += m.TriangleCount;

            var box = s.Footprint.Grow(0.12);
            for (int v = 0; v < m.VertexCount; v++)
            {
                var p = new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]) - box.Center;
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, box.AxisX)), box.Width * 0.5, "outside its footprint: " + Describe(s));
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, box.AxisZ)), box.Depth * 0.5 + 0.15, "outside its footprint: " + Describe(s));
            }

            var low = new MeshData();
            Signage.Build(low, s, 1);
            Assert.LessOrEqual(low.TriangleCount, m.TriangleCount);
            Assert.LessOrEqual(low.TriangleCount, 80, Describe(s));
            far.TryGetValue(key, out var f); far[key] = f + low.TriangleCount;
            total1 += low.TriangleCount;
        }
        var worst = tiles.OrderByDescending(p => p.Value).First();
        TestContext.Progress.WriteLine($"seed {seed}: {signs.Count} signs, lod0 {total}, lod1 {total1}, tiles {tiles.Count}, worst lod0 {worst.Value} at {worst.Key}, worst lod1 {far.Values.Max()}, median lod0 {tiles.Values.OrderBy(v => v).ElementAt(tiles.Count / 2)}");
        foreach (var p in byKind) TestContext.Progress.WriteLine($"  {p.Key}: {p.Value} tris / {signs.Count(s => s.Kind == p.Key)}");
        Assert.LessOrEqual(worst.Value, 15000);
    }
}
