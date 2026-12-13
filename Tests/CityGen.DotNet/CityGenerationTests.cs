using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class CityGenerationTests
{
    public static readonly int[] Seeds = { 10001, 20485, 38177, 57291, 90013 };

    [TestCaseSource(nameof(Seeds))]
    public void Seed_passes_structural_validation(int seed)
    {
        var city = CityFixture.Generate(seed);
        var report = CityValidator.Validate(city);
        TestContext.Progress.WriteLine($"seed {seed}: buildings {city.Buildings.Count}, blocks {city.Blocks.Count}, roads {city.Roads.Count}, props {city.Props.Count}, look-alike {report.LookAlikeNeighbourShare:P1}, hash {city.Manifest.PlanHash}");
        TestContext.Progress.WriteLine("  " + string.Join(", ", report.BuildingsByDistrict.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
        Assert.IsEmpty(report.Issues, string.Join("; ", report.Issues));
    }

    [TestCaseSource(nameof(Seeds))]
    public void Same_seed_gives_the_same_city(int seed) =>
        Assert.AreEqual(CityFixture.Generate(seed).Manifest.PlanHash, CityFixture.Generate(seed).Manifest.PlanHash);

    [Test]
    public void Different_seeds_give_different_cities()
    {
        var cities = Seeds.Select(s => CityFixture.Generate(s)).ToList();
        Assert.AreEqual(Seeds.Length, cities.Select(c => c.Manifest.PlanHash).Distinct().Count());
        // Meaningfully different, not a few moved props: most building positions change between two seeds.
        var first = new HashSet<ulong>(cities[0].Buildings.Where(b => !b.Landmark).Select(b => CityRandom.Id(b.Footprint.Center)));
        double shared = cities[1].Buildings.Count(b => !b.Landmark && first.Contains(CityRandom.Id(b.Footprint.Center))) / (double)first.Count;
        Assert.Less(shared, 0.35);
    }

    [Test]
    public void Variation_depends_only_on_the_place_not_on_what_else_exists()
    {
        var full = CityFixture.Generate(10001);
        CityFixture.Route(out var line, out var stops);
        var plan = Masterplan.CreateDefault();
        plan.Landmarks.RemoveAll(l => l.Name == "Goods Crane");
        var without = CityGenerator.Generate(new CityGenerationConfig { Seed = 10001 }, line, stops, null, plan);
        var byId = without.Buildings.Where(b => !b.Landmark).ToDictionary(b => b.Id);
        int compared = 0;
        foreach (var b in full.Buildings.Where(b => !b.Landmark && b.District == DistrictType.Historic))
        {
            if (!byId.TryGetValue(b.Id, out var o)) continue;
            compared++;
            Assert.AreEqual((b.Family, b.Floors, b.Wall, b.RoofColor, b.Variant), (o.Family, o.Floors, o.Wall, o.RoofColor, o.Variant));
        }
        Assert.Greater(compared, 100);
    }

    [Test]
    public void Manifest_round_trips_and_regenerates_the_same_plan()
    {
        var city = CityFixture.Generate(38177);
        var read = CityManifest.FromJson(city.Manifest.ToJson());
        Assert.AreEqual(city.Manifest.PlanHash, read.PlanHash);
        CityFixture.Route(out var line, out var stops);
        Assert.AreEqual(read.PlanHash, CityGenerator.Generate(read.Config, line, stops).Manifest.PlanHash);
    }

    [Test]
    public void Streams_are_independent()
    {
        var a = new CityRandom(5, CityStream.Road, 9);
        var other = new CityRandom(5, CityStream.Vegetation, 9);
        for (int i = 0; i < 100; i++) other.Next();
        var b = new CityRandom(5, CityStream.Road, 9);
        for (int i = 0; i < 10; i++) Assert.AreEqual(a.Next(), b.Next());
    }
}
