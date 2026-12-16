using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>Parser/writer for spawn tables (restricted YAML subset, see CHUNK_FORMAT.md). Never throws: returns Result. Semantic checks live in SpawnValidator.</summary>
    public static class SpawnYaml
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Result<SpawnTable> Parse(string text)
        {
            if (text == null) return Result<SpawnTable>.Fail(ErrorCode.InvalidArgument, "text is null");
            if (text.Length > 1_000_000) return Result<SpawnTable>.Fail(ErrorCode.Oversize, "spawn file > 1 MB");
            var tb = new SpawnTable(); bool inSpawns = false; int lineNo = 0;
            try
            {
                foreach (var raw in text.Split('\n'))
                {
                    lineNo++;
                    string line = raw; int hash = line.IndexOf('#'); if (hash >= 0) line = line.Substring(0, hash);
                    string t = line.Trim(); if (t.Length == 0) continue;
                    bool indented = line[0] == ' ' || line[0] == '\t';
                    if (t.StartsWith("-"))
                    {
                        if (!inSpawns) return Bad(lineNo, "list item outside spawns:");
                        var sp = ParseItem(t.Substring(1).Trim(), out string err); if (sp == null) return Bad(lineNo, err);
                        tb.Spawns.Add(sp); continue;
                    }
                    int c = t.IndexOf(':'); if (c <= 0) return Bad(lineNo, "expected key: value");
                    string key = t.Substring(0, c).Trim(), val = t.Substring(c + 1).Trim();
                    if (!indented) inSpawns = false;
                    if (val.Length == 0) { if (key != "spawns") return Bad(lineNo, "unknown section " + key); inSpawns = true; continue; }
                    switch (key)
                    {
                        case "chunk": tb.ChunkId = val; break;
                        case "half_width": tb.HalfWidth = Num(val); break;
                        case "road_half_width": tb.RoadHalfWidth = Num(val); break;
                        case "lane_center": tb.LaneCenter = Num(val); break;
                        case "lane_half_width": tb.LaneHalfWidth = Num(val); break;
                        case "collision": { var v = Floats(val); if (v.Length != 2) return Bad(lineNo, "collision needs [start_m, end_m]"); tb.Collision.Add(new CollisionSpan(v[0], v[1])); break; }
                        case "dressing":
                        {
                            string inner = val.Trim(); if (inner.StartsWith("[")) inner = inner.Substring(1); if (inner.EndsWith("]")) inner = inner.Substring(0, inner.Length - 1);
                            var p = inner.Split(','); if (p.Length != 3 || p[2].Trim().Length == 0) return Bad(lineNo, "dressing needs [t, lateral, hook]");
                            tb.Dressing.Add(new DressingHook(Num(p[0].Trim()), Num(p[1].Trim()), p[2].Trim())); break;
                        }
                        default: return Bad(lineNo, "unknown key " + key);
                    }
                }
            }
            catch (FormatException) { return Bad(lineNo, "not a number or bool"); }
            catch (OverflowException) { return Bad(lineNo, "number out of range"); }
            if (string.IsNullOrEmpty(tb.ChunkId)) return Result<SpawnTable>.Fail(ErrorCode.Malformed, "missing chunk id");
            return Result<SpawnTable>.Ok(tb);
        }

        static Spawn ParseItem(string s, out string err)
        {
            err = null;
            if (!s.StartsWith("{") || !s.EndsWith("}")) { err = "spawn must be an inline map {kind: .., t: .., lateral: .., radius: ..}"; return null; }
            var sp = new Spawn { Radius = 0.5f }; bool hasKind = false, hasT = false, hasLat = false;
            foreach (var part in s.Substring(1, s.Length - 2).Split(','))
            {
                if (part.Trim().Length == 0) continue;
                int c = part.IndexOf(':'); if (c <= 0) { err = "expected key: value in spawn"; return null; }
                string k = part.Substring(0, c).Trim(), v = part.Substring(c + 1).Trim();
                switch (k)
                {
                    case "kind": sp.Kind = v; hasKind = true; break;
                    case "t": sp.T = Num(v); hasT = true; break;
                    case "lateral": sp.Lateral = Num(v); hasLat = true; break;
                    case "radius": sp.Radius = Num(v); break;
                    case "asset": sp.Asset = v; break;
                    case "class": sp.Class = v; break;
                    case "blocking": sp.HasBlocking = true; sp.BlockingFlag = Bool(v); break;
                    case "bypass": sp.Bypass = Bool(v); break;
                    default: err = "unknown spawn key " + k; return null;
                }
            }
            if (!hasKind || !hasT || !hasLat) { err = "spawn needs kind, t and lateral"; return null; }
            return sp;
        }

        /// <summary>Canonical text form; Parse(Write(x)) reproduces the same table.</summary>
        public static string Write(SpawnTable tb)
        {
            var sb = new StringBuilder();
            sb.Append("chunk: ").Append(tb.ChunkId).Append('\n');
            sb.Append("half_width: ").Append(F(tb.HalfWidth)).Append('\n').Append("road_half_width: ").Append(F(tb.RoadHalfWidth)).Append('\n');
            sb.Append("lane_center: ").Append(F(tb.LaneCenter)).Append('\n').Append("lane_half_width: ").Append(F(tb.LaneHalfWidth)).Append('\n');
            foreach (var c in tb.Collision) sb.Append("collision: [").Append(F(c.Start)).Append(", ").Append(F(c.End)).Append("]\n");
            foreach (var d in tb.Dressing) sb.Append("dressing: [").Append(F(d.T)).Append(", ").Append(F(d.Lateral)).Append(", ").Append(d.Hook).Append("]\n");
            sb.Append("spawns:\n");
            foreach (var s in tb.Spawns)
            {
                sb.Append("  - {kind: ").Append(s.Kind).Append(", t: ").Append(F(s.T)).Append(", lateral: ").Append(F(s.Lateral)).Append(", radius: ").Append(F(s.Radius));
                if (!string.IsNullOrEmpty(s.Asset)) sb.Append(", asset: ").Append(s.Asset);
                if (!string.IsNullOrEmpty(s.Class)) sb.Append(", class: ").Append(s.Class);
                if (s.HasBlocking) sb.Append(", blocking: ").Append(s.BlockingFlag ? "true" : "false");
                if (s.Bypass) sb.Append(", bypass: true");
                sb.Append("}\n");
            }
            return sb.ToString();
        }

        static string F(float f) => f.ToString("0.####", Inv);
        static Result<SpawnTable> Bad(int line, string why) => Result<SpawnTable>.Fail(ErrorCode.Malformed, "line " + line + ": " + why);
        static float Num(string s) => float.Parse(s, NumberStyles.Float, Inv);
        static bool Bool(string s) { if (s == "true") return true; if (s == "false") return false; throw new FormatException(); }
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
