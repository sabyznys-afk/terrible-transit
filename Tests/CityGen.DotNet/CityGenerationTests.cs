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

    [Test]
    public void Detail_seed_varies_buildings_and_props_without_changing_roads_or_blocks()
    {
        CityFixture.Route(out var line, out var stops);
        var baseline = CityGenerator.Generate(new CityGenerationConfig { Seed = 10001, DetailSeed = 0 }, line, stops);
        var varied = CityGenerator.Generate(new CityGenerationConfig { Seed = 10001, DetailSeed = 77777 }, line, stops);

        Assert.AreNotEqual(baseline.Manifest.PlanHash, varied.Manifest.PlanHash, "detail seed changes final city details");
        Assert.AreEqual(baseline.Roads.Count, varied.Roads.Count, "road count fixed by masterplan seed");
        for (int i = 0; i < baseline.Roads.Count; i++)
        {
            Assert.AreEqual(baseline.Roads[i].Points.Count, varied.Roads[i].Points.Count);
            for (int k = 0; k < baseline.Roads[i].Points.Count; k++)
                Assert.AreEqual((baseline.Roads[i].Points[k].X, baseline.Roads[i].Points[k].Z), (varied.Roads[i].Points[k].X, varied.Roads[i].Points[k].Z));
        }
        Assert.AreEqual(baseline.Blocks.Count, varied.Blocks.Count, "block count fixed by masterplan seed");
        Assert.AreEqual(baseline.Buildings.Count, varied.Buildings.Count, "parcel count fixed by masterplan seed");
        int changedDetails = 0;
        for (int i = 0; i < baseline.Buildings.Count; i++)
        {
            var a = baseline.Buildings[i];
            var b = varied.Buildings[i];
            Assert.AreEqual(a.Footprint.Center.X, b.Footprint.Center.X, 1e-6);
            Assert.AreEqual(a.Footprint.Center.Z, b.Footprint.Center.Z, 1e-6);
            Assert.AreEqual(a.Footprint.Width, b.Footprint.Width, 1e-6);
            Assert.AreEqual(a.Footprint.Depth, b.Footprint.Depth, 1e-6);
            if (!a.Landmark && (a.Floors != b.Floors || a.Wall != b.Wall || a.RoofColor != b.RoofColor || a.Roof != b.Roof || a.Variant != b.Variant))
                changedDetails++;
        }
        Assert.Greater(changedDetails, 500, "detail seed restyles generated buildings");
    }

    [Test]
    public void Catalog_seed_10001_matches_committed_manifest_hash()
    {
        CityFixture.Route(out var line, out var stops);
        var resDir = System.IO.Path.Combine(CityFixture.Root, "Game/Assets/Art/WN/City/Resources");
        var catalog = AssetCatalog.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(resDir, "city_catalog.txt")));
        var committed = CityManifest.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(resDir, "city_manifest.json")));
        var generated = CityGenerator.Generate(committed.Config, line, stops, catalog);
        var report = CityValidator.Validate(generated);

        Assert.AreEqual(committed.CatalogHash, generated.Manifest.CatalogHash);
        Assert.AreEqual(committed.PlanHash, generated.Manifest.PlanHash);
        Assert.IsEmpty(report.Issues, string.Join("; ", report.Issues));
    }
}
