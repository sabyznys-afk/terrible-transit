using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>Bakes authoring YAML files (name order = route order) into chunks, chaining start pose from the previous chunk when omitted.</summary>
    public static class RouteBaker
    {
        public static Result<List<ChunkData>> BakeSpecs(IEnumerable<string> yamlTexts)
        {
            var chunks = new List<ChunkData>(); Float3 pos = Float3.Zero; float heading = 0f; int n = 0;
            foreach (var text in yamlTexts)
            {
                var sp = ChunkYaml.ParseSpec(text); if (!sp.IsOk) return Result<List<ChunkData>>.Fail(sp.Code, "file " + n + ": " + sp.Detail);
                var s = sp.Value; ChunkData c;
                if (s.Points != null) c = new ChunkData { Id = s.Id, Stage = s.Stage, Points = s.Points.ToArray(), Stops = s.Stops };
                else c = ChunkBuilder.Build(s.Id, s.Stage, s.HasStart || n == 0 ? s.Start : pos, s.HasHeading || n == 0 ? s.HeadingDegrees : heading,
                                            s.Kind == "arc" ? s.TurnDegrees : 0f, s.Stops, out _, out _);
                if (c.Points == null || c.Points.Length < 2) return Result<List<ChunkData>>.Fail(ErrorCode.Malformed, "file " + n + ": needs >= 2 points");
                pos = c.Points[c.Points.Length - 1]; var t = c.EndTangent; heading = MathF.Atan2(t.X, t.Z) * 180f / MathF.PI;
                chunks.Add(c); n++;
            }
            return Result<List<ChunkData>>.Ok(chunks);
        }

        /// <summary>Reads *.yaml from inputDir, bakes, validates; writes &lt;id&gt;.chunk.yaml into outputDir only when validation passes.</summary>
        public static Result BakeDirectory(string inputDir, string outputDir, List<string> issues)
        {
            if (!Directory.Exists(inputDir)) return Result.Fail(ErrorCode.NotFound, inputDir);
            var files = Directory.GetFiles(inputDir, "*.yaml").Where(f => !f.EndsWith(".chunk.yaml")).OrderBy(f => f, StringComparer.Ordinal).ToList();
            var baked = BakeSpecs(files.Select(File.ReadAllText)); if (!baked.IsOk) return baked.AsResult();
            var route = new RouteSource(Path.GetFileName(inputDir.TrimEnd('/', '\\')), baked.Value);
            var v = route.Validate(issues); if (!v.IsOk) return v;
            Directory.CreateDirectory(outputDir);
            foreach (var c in baked.Value) File.WriteAllText(Path.Combine(outputDir, c.Id + ".chunk.yaml"), ChunkYaml.Write(c));
            return Result.Ok;
        }
    }
}