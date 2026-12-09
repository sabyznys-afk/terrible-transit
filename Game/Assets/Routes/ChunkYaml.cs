using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>
    /// Parser/writer for the restricted chunk YAML subset (see CHUNK_FORMAT.md). Never throws on bad input: returns Result.
    /// Supported: "key: value", "key: [a, b, c]", "- [x, y, z]" list items under points:, one nesting level for generate:, '#' comments.
    /// </summary>
    public static class ChunkYaml
    {
        public sealed class Spec
        {
            public string Id; public int Stage = 1; public float[] Stops = Array.Empty<float>();
            public List<Float3> Points;                       // explicit centerline (optional)
            public string Kind; public float TurnDegrees;     // generate: (optional)
            public Float3 Start = Float3.Zero; public float HeadingDegrees; public bool HasStart, HasHeading;   // absent => chained from the previous chunk by RouteBaker
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Result<Spec> ParseSpec(string text)
        {
            if (text == null) return Result<Spec>.Fail(ErrorCode.InvalidArgument, "text is null");
            if (text.Length > 1_000_000) return Result<Spec>.Fail(ErrorCode.Oversize, "chunk file > 1 MB");
            var spec = new Spec(); string section = null; int lineNo = 0;
            foreach (var raw in text.Split('\n'))
            {
                lineNo++;
                string line = raw; int hash = line.IndexOf('#'); if (hash >= 0) line = line.Substring(0, hash);
                if (line.Trim().Length == 0) continue;
                bool indented = line.Length > 0 && (line[0] == ' ' || line[0] == '\t');
                string t = line.Trim();
                try
                {
                    if (t.StartsWith("- "))
                    {
                        if (section != "points") return Bad(lineNo, "list item outside points:");
                        var v = Floats(t.Substring(2)); if (v.Length != 3) return Bad(lineNo, "point needs 3 numbers");
                        (spec.Points ??= new List<Float3>()).Add(new Float3(v[0], v[1], v[2])); continue;
                    }
                    int c = t.IndexOf(':'); if (c <= 0) return Bad(lineNo, "expected key: value");
                    string key = t.Substring(0, c).Trim(), val = t.Substring(c + 1).Trim();
                    if (!indented) section = null;
                    if (val.Length == 0) { if (key != "points" && key != "generate") return Bad(lineNo, "unknown section " + key); section = key; continue; }
                    if (indented && section == "generate")
                    {
                        if (key == "kind") spec.Kind = val; else if (key == "turn_degrees") spec.TurnDegrees = Num(val); else return Bad(lineNo, "unknown generate key " + key);
                        continue;
                    }
                    switch (key)
                    {
                        case "id": spec.Id = val; break;
                        case "stage": spec.Stage = (int)Num(val); break;
                        case "stops": spec.Stops = Floats(val); break;
                        case "start": { var v = Floats(val); if (v.Length != 3) return Bad(lineNo, "start needs 3 numbers"); spec.Start = new Float3(v[0], v[1], v[2]); spec.HasStart = true; break; }
                        case "heading_degrees": spec.HeadingDegrees = Num(val); spec.HasHeading = true; break;
                        default: return Bad(lineNo, "unknown key " + key);
                    }
                }
                catch (FormatException) { return Bad(lineNo, "not a number"); }
            }
            if (string.IsNullOrEmpty(spec.Id)) return Result<Spec>.Fail(ErrorCode.Malformed, "missing id");
            if (spec.Points == null && spec.Kind == null) return Result<Spec>.Fail(ErrorCode.Malformed, "need points: or generate:");
            if (spec.Kind != null && spec.Kind != "straight" && spec.Kind != "arc") return Result<Spec>.Fail(ErrorCode.Malformed, "generate kind must be straight or arc");
            return Result<Spec>.Ok(spec);
        }

        /// <summary>Parse and build the baked chunk. For generate: specs the end pose is returned for chaining.</summary>
        public static Result<ChunkData> Parse(string text)
        {
            var sp = ParseSpec(text); if (!sp.IsOk) return Result<ChunkData>.Fail(sp.Code, sp.Detail);
            var s = sp.Value;
            if (s.Points != null) return Result<ChunkData>.Ok(new ChunkData { Id = s.Id, Stage = s.Stage, Points = s.Points.ToArray(), Stops = s.Stops });
            return Result<ChunkData>.Ok(ChunkBuilder.Build(s.Id, s.Stage, s.Start, s.HeadingDegrees, s.Kind == "arc" ? s.TurnDegrees : 0f, s.Stops, out _, out _));
        }

        /// <summary>Canonical baked form (explicit points). Write(Parse(x)) parses back to an identical ContentHash.</summary>
        public static string Write(ChunkData c)
        {
            var sb = new StringBuilder();
            sb.Append("id: ").Append(c.Id).Append('\n').Append("stage: ").Append(c.Stage.ToString(Inv)).Append('\n');
            sb.Append("stops: [").Append(string.Join(", ", Array.ConvertAll(c.Stops, f => f.ToString("0.####", Inv)))).Append("]\n");
            sb.Append("points:\n");
            foreach (var p in c.Points) sb.Append("  - [").Append(p.X.ToString("0.###", Inv)).Append(", ").Append(p.Y.ToString("0.###", Inv)).Append(", ").Append(p.Z.ToString("0.###", Inv)).Append("]\n");
            return sb.ToString();
        }

        static Result<Spec> Bad(int line, string why) => Result<Spec>.Fail(ErrorCode.Malformed, "line " + line + ": " + why);
        static float Num(string s) => float.Parse(s, NumberStyles.Float, Inv);
        static float[] Floats(string s)
        {
            s = s.Trim(); if (s.StartsWith("[")) s = s.Substring(1); if (s.EndsWith("]")) s = s.Substring(0, s.Length - 1);
            if (s.Trim().Length == 0) return Array.Empty<float>();
            var parts = s.Split(','); var r = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) r[i] = Num(parts[i].Trim());
            return r;
        }
    }
}