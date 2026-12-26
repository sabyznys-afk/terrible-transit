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
        FormattableString.Invariant($"{s.Kind} {s.At} {s.Yaw:0.00} {s.BaseY:0.00} {s.Bottom:0.00} {s.Width:0.00}x{s.Height:0.00} {s.Text}|{s.Text2} {s.Value} {s.Background}/{s.Ink} {s.Business?.Key} {s.Icon}") + Parts(s);

    static string Parts(SignSpec s) => s.Parts == null ? "" : string.Concat(s.Parts.Select(p =>
        FormattableString.Invariant($" [{p.Kind} {p.U:0.00} {p.V:0.00} {p.W:0.00}x{p.H:0.00} {p.Z:0.00}]")));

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

    // The bus stops with its centre on the stop point, so its front door is about 6 m further along, 3 m right of the street's middle.
    // Passengers cross from the pavement (4.3 m) to that door: no route board may stand in the way.
    [TestCase(10001)]
    [TestCase(57291)]
    public void No_route_board_stands_in_front_of_the_bus_door(int seed)
    {
        var (city, signs) = For(seed);
        var boards = signs.Where(s => s.Kind == SignKind.RouteBoard).ToList();
        Assert.IsNotEmpty(boards);
        foreach (var stop in Stops(city))
        {
            double yaw = stop.Yaw * Math.PI / 180;
            var forward = new P2(Math.Sin(yaw), Math.Cos(yaw));
            var right = new P2(forward.Z, -forward.X);
            foreach (var board in boards)
            {
                double along = P2.Dot(board.At - stop.At, forward), out_ = P2.Dot(board.At - stop.At, right);
                if (out_ < 2.5 || out_ > 5.5) continue;
                Assert.IsFalse(along + board.Width / 2 > 5.0 && along - board.Width / 2 < 7.3,
                    FormattableString.Invariant($"route board {along:0.0} m past the stop point covers the door"));
            }
        }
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
        Assert.LessOrEqual(worst.Value, Signage.TileTriangleBudget);
    }

    // ------------------------------------------------------------ businesses and storefronts

    [Test]
    public void The_registry_is_large_distinct_drawable_and_fits_a_frontage()
    {
        var all = Businesses.All;
        Assert.GreaterOrEqual(all.Count, 60);
        CollectionAssert.AllItemsAreUnique(all.Select(b => b.Key).ToList());
        foreach (BusinessCategory c in Enum.GetValues(typeof(BusinessCategory)))
            Assert.GreaterOrEqual(all.Count(b => b.Category == c), 5, c.ToString());
        foreach (var b in all)
        {
            foreach (var c in b.Name + b.Trade) Assert.IsTrue(StrokeFont.Has(c), b.Key);
            Assert.LessOrEqual(b.Name.Length, 14, b.Key);
            Assert.AreNotEqual(b.Back, b.Ink, b.Key);
            Assert.AreNotEqual(b.Back, b.Accent, b.Key);
            Assert.AreNotEqual(0, b.Districts, b.Key);
        }
        TestContext.Progress.WriteLine($"registry: {all.Count} businesses, {Businesses.SurnameCount} surnames for family firms");
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Neighbouring_shops_differ_and_names_seldom_repeat(int seed)
    {
        var shops = For(seed).Signs.FindAll(s => s.Kind == SignKind.ShopFront && s.Business != null);
        var uses = shops.GroupBy(s => s.Business.Key).ToDictionary(g => g.Key, g => g.ToList());
        int nearby = 0;
        foreach (var pair in uses)
            foreach (var a in pair.Value)
                foreach (var b in pair.Value)
                    if (a != b && P2.Distance(a.At, b.At) < 90) nearby++;
        var counts = uses.Values.Select(v => v.Count).ToList();
        TestContext.Progress.WriteLine($"seed {seed}: {shops.Count} business fascias, {uses.Count} different names, " +
            $"mean {counts.Average():0.00} fronts per name, most {counts.Max()}, once only {counts.Count(c => c == 1)}, " +
            $"family firms {shops.Count(s => s.Business.Independent)}, same name within 90 m: {nearby / 2} pairs");
        foreach (var p in uses.OrderByDescending(p => p.Value.Count).Take(6)) TestContext.Progress.WriteLine($"  {p.Key}: {p.Value.Count}");
        foreach (var g in shops.GroupBy(s => s.Business.Category))
            TestContext.Progress.WriteLine($"  {g.Key}: {g.Count()} fronts, {g.Select(s => s.Business.Key).Distinct().Count()} names");
        Assert.AreEqual(0, nearby, "the same name twice within 90 m");
        Assert.LessOrEqual(counts.Average(), 4.0);
        // Next door is another business.
        foreach (var a in shops)
            foreach (var b in shops)
                if (a != b && P2.Distance(a.At, b.At) < 9) Assert.AreNotEqual(a.Business.Key, b.Business.Key);
    }

    [Test]
    public void The_detail_seed_relets_the_shops_and_moves_nothing_else()
    {
        var (city, signs) = For(10001);
        var other = CityFixture.Generate(10001);
        other.Manifest.Config.DetailSeed = 4242;     // the same walls, new tenants
        var again = Signage.Plan(other, Stops(other));
        Func<List<SignSpec>, List<string>> furniture = list => list.Where(s => s.Kind != SignKind.ShopFront).Select(Describe).ToList();
        CollectionAssert.AreEqual(furniture(signs), furniture(again));
        CollectionAssert.AreEqual(Signage.StreetNames(city), Signage.StreetNames(other));
        CollectionAssert.AreEqual(Signage.StopNames(city, Stops(city)), Signage.StopNames(other, Stops(other)));
        var first = signs.Where(s => s.Business != null).ToDictionary(s => (Math.Round(s.At.X), Math.Round(s.At.Z), Math.Round(s.Bottom / 3)), s => s.Business.Key);
        int same = 0, changed = 0;
        foreach (var s in again.Where(s => s.Business != null))
            if (first.TryGetValue((Math.Round(s.At.X), Math.Round(s.At.Z), Math.Round(s.Bottom / 3)), out var was))
            {
                if (was == s.Business.Key) same++; else changed++;
            }
        TestContext.Progress.WriteLine($"detail seed: {changed} fronts changed hands, {same} kept the name (station and arcade included)");
        Assert.Greater(changed, same * 8);
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Storefronts_carry_their_pieces_and_leave_headroom(int seed)
    {
        var shops = For(seed).Signs.FindAll(s => s.Kind == SignKind.ShopFront && s.Business != null);
        var parts = shops.Where(s => s.Parts != null).SelectMany(s => s.Parts.Select(p => (Sign: s, Part: p))).ToList();
        foreach (var g in parts.GroupBy(p => p.Part.Kind)) TestContext.Progress.WriteLine($"  {g.Key}: {g.Count()}");
        TestContext.Progress.WriteLine($"  dressed {shops.Count(s => s.Parts != null)} of {shops.Count}");
        foreach (ShopPartKind kind in Enum.GetValues(typeof(ShopPartKind)))
            Assert.IsTrue(parts.Any(p => p.Part.Kind == kind), kind.ToString());
        foreach (var (sign, part) in parts)
        {
            if (part.Kind == ShopPartKind.Hanging) Assert.GreaterOrEqual(part.V, 2.4f, Describe(sign));
            if (part.Kind == ShopPartKind.Awning)
            {
                Assert.GreaterOrEqual(part.V - part.H - 0.17f, 2.15f, "awning headroom " + Describe(sign));
                bool across = Math.Abs(part.U) < (part.W + sign.Width) * 0.5f;
                if (across) Assert.IsTrue(part.V <= sign.Bottom + 0.001f, "awning over the board " + Describe(sign));
            }
        }
    }

    [Test]
    public void Window_pieces_stand_in_front_of_glass_and_nothing_else_covers_a_window()
    {
        var (city, signs) = For(10001);
        var shops = signs.Where(s => s.Kind == SignKind.ShopFront && s.Parts != null).ToList();
        int windows = 0, boards = 0;
        var meshes = new Dictionary<BuildingSpec, MeshData>();
        for (int n = 0; n < shops.Count; n += 7)
        {
            var s = shops[n];
            var b = city.Buildings.Where(c => c.Prefab == null && Math.Abs(c.Footprint.Yaw - s.Yaw) < 0.001
                    && Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisX)) <= c.Footprint.Width * 0.5
                    && Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisZ)) <= c.Footprint.Depth * 0.5 + 0.9)
                .OrderBy(c => Math.Abs(P2.Dot(s.At - c.Footprint.Center, c.Footprint.AxisX))).First();
            if (!meshes.TryGetValue(b, out var mesh)) { meshes[b] = mesh = new MeshData(); Arch.Build(mesh, b, 0); }
            var box = new OBB(s.At, 1, 1, s.Yaw);
            foreach (var p in s.Parts)
            {
                bool window = p.Kind == ShopPartKind.Display;
                bool wall = p.Kind == ShopPartKind.MenuBoard || p.Kind == ShopPartKind.Posters || p.Kind == ShopPartKind.Pole;
                if (!window && !wall) continue;
                foreach (double fu in new[] { -0.3, 0.0, 0.3 })
                    foreach (double fv in new[] { 0.2, 0.5, 0.8 })
                    {
                        var on = s.At + box.AxisX * (p.U + p.W * fu) + box.AxisZ * (p.Z - 1.5);
                        var hit = RayHit(mesh, on, (float)(p.V + p.H * fv), box.AxisZ);
                        Assert.That(hit.Distance, Is.InRange(1.4, 1.62), $"{p.Kind} floats or is buried: {Describe(s)}");
                        // A menu, poster or pole is on the wall, never on glass; a mullion may cross a window.
                        if (wall) Assert.AreNotEqual(Surface.Lamp, hit.Surface, $"{p.Kind} over glass {Describe(s)}");
                        else if (hit.Surface == Surface.Lamp) windows++;
                        else boards++;
                    }
            }
        }
        TestContext.Progress.WriteLine($"display samples on glass {windows}, on frames or mullions {boards}");
        Assert.Greater(windows, boards * 6);
    }

    static (double Distance, int Surface) RayHit(MeshData m, P2 from, float y, P2 dir)
    {
        var o = new P3((float)from.X, y, (float)from.Z);
        var d = new P3((float)dir.X, 0f, (float)dir.Z);
        double best = double.MaxValue; int surface = -1;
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
            if (hit > 0f && hit < best) { best = hit; surface = m.Attributes[m.Triangles[t * 3] * 2 + 1]; }
        }
        return (best, surface);
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Stops_take_their_landmarks_names_and_boards_show_them(int seed)
    {
        var (city, signs) = For(seed);
        var stops = Stops(city);
        var names = Signage.StopNames(city, stops);
        CollectionAssert.AllItemsAreUnique(names);
        int claimed = 0;
        foreach (var l in city.Landmarks.Where(l => l.Stop >= 0))
        {
            Assert.AreEqual(l.StopName.ToUpperInvariant(), names[l.Stop], l.Name);
            claimed++;
        }
        TestContext.Progress.WriteLine($"seed {seed}: {claimed} of {stops.Count} stops named by landmarks: {string.Join(", ", names)}");
        Assert.Greater(claimed, 8);
        // The same names whatever order the stops are given in.
        var reversed = Enumerable.Reverse(stops).ToList();
        CollectionAssert.AreEqual(names.Reverse().ToList(), Signage.StopNames(city, reversed));
        var boards = signs.Where(s => s.Kind == SignKind.RouteBoard).ToList();
        CollectionAssert.AreEquivalent(names, boards.Select(s => s.Text2).ToList());
        foreach (var b in boards) CollectionAssert.AreEqual(new[] { "LINKA " + Signage.LineNumber(city) }.Concat(names), b.Text.Split('\n'));
    }

    [TestCase(10001)]
    [TestCase(57291)]
    public void Wayfinding_points_the_right_way_to_landmarks_and_parks(int seed)
    {
        var (city, signs) = For(seed);
        var targets = city.Landmarks.Where(l => l.Major).Select(l => (Name: l.StopName.ToUpperInvariant(), l.At))
            .Concat(city.Zones.Where(z => z.IsPark).Select(z => (Name: z.Name.ToUpperInvariant(), At: Poly.Centroid(z.Outline)))).ToList();
        var shown = new HashSet<string>();
        var finders = signs.Where(s => s.Kind == SignKind.Wayfinder).ToList();
        Assert.GreaterOrEqual(finders.Count, 8);
        foreach (var s in finders)
        {
            var heading = s.Facing * -1;
            Assert.LessOrEqual(s.Width, 1.3f);
            Assert.LessOrEqual(s.Bottom + s.Height, 3.0f, "small enough not to hide the fronts behind");
            foreach (var line in s.Text.Split('\n'))
            {
                var name = line.Substring(2);
                shown.Add(name);
                var v = (targets.Where(t => t.Name == name).OrderBy(t => P2.Distance(t.At, s.At)).First().At - s.At).Normalized;
                double side = P2.Dot(v, heading.Right);
                if (line[0] == '←') Assert.Less(side, 0.01, line);
                else if (line[0] == '→') Assert.Greater(side, -0.01, line);
                else Assert.Greater(P2.Dot(v, heading), 0.7, line);
            }
        }
        TestContext.Progress.WriteLine($"seed {seed}: {finders.Count} wayfinders naming {shown.Count} places: {string.Join(", ", shown)}");
    }

    [Test]
    public void Every_storefront_solid_faces_outward()
    {
        var face = StrokeFont.FaceToward(new P3(0f, 0f, 0f), new P3(0f, 0f, -1f));
        foreach (BusinessIcon icon in Enum.GetValues(typeof(BusinessIcon)))
        {
            var m = new MeshData();
            BusinessArt.Icon(m, face, icon, 0f, 0f, 1f, 0f, 0.1f, 1, 2);
            Assert.Greater(m.TriangleCount, 0, icon.ToString());
            Assert.LessOrEqual(m.TriangleCount, 420, icon.ToString());
            // Fronts face the viewer; every wall faces away from the piece it belongs to, so a slab's volume is positive.
            double volume = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                P3 V(int k) { int i = m.Triangles[t * 3 + k]; return new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]); }
                // Winding is cross(b - a, c - a): signed volume against the back plane z = 0.
                volume += P3.Dot(V(0), P3.Cross(V(1), V(2))) / 6.0;
                var n = m.Triangles[t * 3];
                Assert.LessOrEqual(m.Normals[n * 3 + 2], 0.001f, icon + " has a face looking into the wall");
            }
            Assert.Greater(volume, 0.002, icon + " is inside out");
        }
        // The mouths of the fascia lamps look down; a barber's pole faces away from its own axis.
        var spec = new SignSpec
        {
            Kind = SignKind.ShopFront, At = new P2(0, 0), Width = 3, Height = 0.7f, Bottom = 3, Text = "A", Business = Businesses.All[0],
            Parts = new List<ShopPart> { new ShopPart { Kind = ShopPartKind.Lamps, V = 3.7f, W = 2.7f, H = 0.2f } }
        };
        var lamps = new MeshData();
        Signage.Build(lamps, spec, 0);
        int glowing = 0;
        for (int v = 0; v < lamps.VertexCount; v++)
            if (lamps.Attributes[v * 2 + 1] == Surface.Lamp) { glowing++; Assert.Less(lamps.Normals[v * 3 + 1], -0.99f); }
        Assert.Greater(glowing, 0);
        spec.Parts = new List<ShopPart> { new ShopPart { Kind = ShopPartKind.Pole, U = 5, V = 1.4f, W = 0.22f, H = 0.8f } };
        var pole = new MeshData();
        Signage.Build(pole, spec, 0);
        int round = 0;
        for (int v = 0; v < pole.VertexCount; v++)
        {
            float x = pole.Positions[v * 3] - 5f, y = pole.Positions[v * 3 + 1], z = pole.Positions[v * 3 + 2] + 0.11f;
            // Only the striped shaft: 6.5 cm from the axis.
            if (Math.Abs(Math.Sqrt(x * x + z * z) - 0.065) > 0.001 || y < 1.4f || Math.Abs(pole.Normals[v * 3 + 1]) > 0.01f) continue;
            Assert.Greater(x * pole.Normals[v * 3] + z * pole.Normals[v * 3 + 2], 0f);
            round++;
        }
        Assert.Greater(round, 100);
        var solid = new MeshData();
        BusinessArt.Solid(solid, 1f, 1f, 1f, 2f, 3f, 5f, 0, 0);
        for (int v = 0; v < solid.VertexCount; v++)
        {
            double out_ = (solid.Positions[v * 3] - 1.5) * solid.Normals[v * 3] + (solid.Positions[v * 3 + 1] - 2) * solid.Normals[v * 3 + 1]
                        + (solid.Positions[v * 3 + 2] - 3) * solid.Normals[v * 3 + 2];
            Assert.Greater(out_, 0);
        }
    }
}
