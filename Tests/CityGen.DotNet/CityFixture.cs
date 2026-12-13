using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Routes;

public static class CityFixture
{
    public static string Root => Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../.."));

    static List<P2> _line; static List<float> _stops;

    public static void Route(out List<P2> line, out List<float> stops)
    {
        if (_line == null)
        {
            var dir = Path.Combine(Root, "Game/Assets/Routes/Stage1/RouteA_DowntownLoop");
            var baked = RouteBaker.BakeSpecs(Directory.GetFiles(dir, "*.yaml").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllText));
            Assert.IsTrue(baked.IsOk, baked.Detail);
            var r = new RouteSource("a", baked.Value);
            _line = new List<P2>(); _stops = new List<float>(); float before = 0f;
            for (int c = 0; c < r.ChunkCount; c++)
            {
                float len = r.GetChunk(c).Value.LengthMeters;
                for (float d = 0f; d < len; d += 4f) { var p = r.Sample(c, d / len).Position; _line.Add(new P2(p.X, p.Z)); }
                foreach (var t in r.StopPositions(c)) _stops.Add(before + t * len);
                before += len;
            }
            var end = r.Sample(r.ChunkCount - 1, 1f).Position; _line.Add(new P2(end.X, end.Z));
        }
        line = _line; stops = _stops;
    }

    public static CityPlan Generate(int seed, AssetCatalog catalog = null)
    {
        Route(out var line, out var stops);
        return CityGenerator.Generate(new CityGenerationConfig { Seed = seed }, line, stops, catalog);
    }
}
