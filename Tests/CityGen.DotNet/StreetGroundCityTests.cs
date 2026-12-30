using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;

/// <summary>The ground query and the walkers' lanes on the generated city of the line.</summary>
public class StreetGroundCityTests
{
    [Test] public void Ground_And_Lanes_On_The_Generated_City()
    {
        var city = CityFixture.Generate(1);
        CityFixture.Route(out _, out var stops);
        var ground = new StreetGround(city);
        var street = ground.Street;
        var sites = new List<StopSite>();
        foreach (var s in stops) { var p = street.At(s, out var dir); sites.Add(new StopSite(p, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI)); }
        var signs = Signage.Plan(city, sites);
        var details = StreetDetail.Plan(city, sites);
        var obstacles = WalkLanes.Obstacles(city, sites, details, signs);
        var lanes = new WalkLanes(street, obstacles);

        var close = obstacles.FindAll(o => street.Distance(o.Center) < 14 + o.Radius);
        int places = 0, through = 0, aside = 0;
        for (double s = 0; s < street.Length; s += 0.5)
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 3; i++)
                {
                    float x = lanes.Lateral(s, side, i * 0.5f);
                    var mid = street.At(s, out var dir);
                    var at = mid + dir.Right * (side * x);
                    places++;
                    if (x < WalkLanes.ClearFrom - 0.01 || x > WalkLanes.ClearTo + 0.01) aside++;
                    foreach (var box in close)
                    {
                        var d = at - box.Center;
                        if (Math.Abs(P2.Dot(d, box.AxisX)) < box.Width * 0.5 + 0.1 && Math.Abs(P2.Dot(d, box.AxisZ)) < box.Depth * 0.5 + 0.1) { through++; break; }
                    }
                }
        TestContext.Out.WriteLine($"{places} places, {through} inside something, {aside} off the clear line, {close.Count} obstacles near");
        Assert.LessOrEqual(through, places / 500, "walkers go round what stands there");

        var mesh = new MeshData();
        CityGround.RouteRoad(mesh, city);
        var flat = new List<(double, double, double, double, double, double, double, double, double)>();
        for (int t = 0; t + 2 < mesh.Triangles.Count; t += 3)
        {
            int a = mesh.Triangles[t] * 3, b = mesh.Triangles[t + 1] * 3, c = mesh.Triangles[t + 2] * 3;
            var q = mesh.Positions;
            if (q[a + 1] > 0.5f) continue;
            flat.Add((q[a], q[a + 1], q[a + 2], q[b], q[b + 1], q[b + 2], q[c], q[c + 1], q[c + 2]));
        }
        int sampled = 0, wrong = 0;
        for (double s = 7.3; s < street.Length - 5; s += 11.7)
            foreach (double off in new[] { -6.5, -5.0, -3.65, -1.0, 1.0, 3.65, 3.9, 5.0, 6.5, 8.0 })
            {
                var mid = street.At(s, out var dir);
                var p = mid + dir.Right * off;
                double drawn = double.MinValue;
                foreach (var (ax, ay, az, bx, by, bz, cx, cy, cz) in flat)
                {
                    double det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
                    if (Math.Abs(det) < 1e-9) continue;
                    double u = ((bz - cz) * (p.X - cx) + (cx - bx) * (p.Z - cz)) / det, v = ((cz - az) * (p.X - cx) + (ax - cx) * (p.Z - cz)) / det, w = 1 - u - v;
                    if (u < -1e-6 || v < -1e-6 || w < -1e-6) continue;
                    drawn = Math.Max(drawn, u * ay + v * by + w * cy);
                }
                if (drawn == double.MinValue) continue;
                sampled++;
                if (Math.Abs(drawn - ground.Height(p.X, p.Z)) > 0.025) wrong++;
            }
        TestContext.Out.WriteLine($"{sampled} points against the drawn street, {wrong} off by more than 25 mm");
        Assert.Greater(sampled, 1000);
        Assert.LessOrEqual(wrong, sampled / 100, "bends and junction corners apart, the query is what is drawn");
    }
}
