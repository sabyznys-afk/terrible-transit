using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    public enum SpawnRule
    {
        UnknownKind, UnknownAsset, BadNumber, OutOfBoundsT, OutOfBoundsLateral, Overlap, BlocksDriveLane, StopMismatch,
        ChunkTransition, MissingCollision, NoNavigation, MissingTable, UnknownChunk, DuplicateTable, NoPassengerSpawn, TooManySpawns, Internal,
        BadDressingHook
    }

    public sealed class SpawnIssue
    {
        public SpawnRule Rule; public string ChunkId; public int SpawnIndex;   // SpawnIndex -1 = chunk-level issue
        public string Message;
        public override string ToString() => "[" + Rule + "] chunk " + ChunkId + (SpawnIndex >= 0 ? " spawn #" + SpawnIndex : "") + ": " + Message;
    }

    /// <summary>Validates spawn tables against a route (IRouteSource) and the K04 rules. Never throws; every problem becomes a SpawnIssue.</summary>
    public static class SpawnValidator
    {
        public const float MaxGapMeters = 0.01f, MaxTangentBreakDeg = 2f, CoverageToleranceMeters = 0.05f, StopToleranceT = 0.001f;
        public const float BusClearanceMeters = 3.0f, WalkClearanceMeters = 1.0f, SweepStepMeters = 0.5f;
        public const int MaxSpawnsPerChunk = 500;

        /// <param name="registry">null skips asset-id checks (kinds are still checked).</param>
        public static Result Validate(IRouteSource route, IEnumerable<SpawnTable> tables, ISpawnAssetRegistry registry, List<SpawnIssue> issues)
        {
            issues = issues ?? new List<SpawnIssue>(); int before = issues.Count;
            try { Run(route, tables, registry, issues); }
            catch (Exception e) { issues.Add(new SpawnIssue { Rule = SpawnRule.Internal, ChunkId = "?", SpawnIndex = -1, Message = e.GetType().Name + ": " + e.Message }); }
            return issues.Count == before ? Result.Ok : Result.Fail(ErrorCode.InvalidState, (issues.Count - before) + " spawn issue(s)");
        }

        static void Add(List<SpawnIssue> l, SpawnRule r, string chunk, int idx, string msg) => l.Add(new SpawnIssue { Rule = r, ChunkId = chunk ?? "?", SpawnIndex = idx, Message = msg });
        static bool Fin(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        static void Run(IRouteSource route, IEnumerable<SpawnTable> tables, ISpawnAssetRegistry registry, List<SpawnIssue> issues)
        {
            if (route == null) { Add(issues, SpawnRule.Internal, "?", -1, "route is null"); return; }
            var byId = new Dictionary<string, SpawnTable>();
            foreach (var tb in tables ?? Enumerable.Empty<SpawnTable>())
            {
                if (tb == null) continue;
                if (string.IsNullOrEmpty(tb.ChunkId) || byId.ContainsKey(tb.ChunkId)) Add(issues, SpawnRule.DuplicateTable, tb.ChunkId, -1, "missing or duplicate spawn table");
                else byId.Add(tb.ChunkId, tb);
            }
            var known = new HashSet<string>();
            for (int i = 0; i < route.ChunkCount; i++)
            {
                var ci = route.GetChunk(i); if (!ci.IsOk) continue; known.Add(ci.Value.Id);
                if (i + 1 < route.ChunkCount) CheckTransition(route, i, ci.Value, route.GetChunk(i + 1), issues);
                if (!byId.TryGetValue(ci.Value.Id, out var table)) { Add(issues, SpawnRule.MissingTable, ci.Value.Id, -1, "no spawn table for this chunk"); continue; }
                CheckTable(route, i, ci.Value, table, registry, issues);
            }
            foreach (var id in byId.Keys) if (!known.Contains(id)) Add(issues, SpawnRule.UnknownChunk, id, -1, "spawn table refers to a chunk that is not in the route");
        }

        static void CheckTransition(IRouteSource route, int i, ChunkInfo a, Result<ChunkInfo> bRes, List<SpawnIssue> issues)
        {
            if (!bRes.IsOk) return; string id = bRes.Value.Id;
            var pa = route.Sample(i, 1f); var pb = route.Sample(i + 1, 0f);
            float gap = MathF.Sqrt((pb.Position - pa.Position).SqrMagnitude);
            if (!Fin(gap) || gap > MaxGapMeters) Add(issues, SpawnRule.ChunkTransition, id, -1, "position gap to previous chunk " + a.Id + " is " + (gap * 100f).ToString("0.0") + " cm (max 1 cm)");
            float dot = pa.Tangent.X * pb.Tangent.X + pa.Tangent.Y * pb.Tangent.Y + pa.Tangent.Z * pb.Tangent.Z;
            float deg = MathF.Acos(Math.Min(1f, Math.Max(-1f, dot))) * 180f / MathF.PI;
            if (!Fin(deg) || deg > MaxTangentBreakDeg) Add(issues, SpawnRule.ChunkTransition, id, -1, "tangent break to previous chunk " + a.Id + " is " + deg.ToString("0.0") + " deg (max 2)");
        }

        static void CheckTable(IRouteSource route, int idx, ChunkInfo info, SpawnTable tb, ISpawnAssetRegistry registry, List<SpawnIssue> issues)
        {
            string id = info.Id; var sp = tb.Spawns ?? new List<Spawn>(); float len = info.LengthMeters;
            bool geomOk = Fin(tb.HalfWidth) && Fin(tb.RoadHalfWidth) && Fin(tb.LaneCenter) && Fin(tb.LaneHalfWidth) && tb.HalfWidth > 0 && tb.RoadHalfWidth > 0 && tb.RoadHalfWidth <= tb.HalfWidth && tb.LaneHalfWidth > 0;
            if (!geomOk) Add(issues, SpawnRule.BadNumber, id, -1, "layout metadata must be finite and 0 < lane_half_width, 0 < road_half_width <= half_width");

            if (!CoversFully(tb.Collision, len)) Add(issues, SpawnRule.MissingCollision, id, -1, "collision metadata does not cover the full " + len.ToString("0.#") + " m (declared " + Describe(tb.Collision) + ")");

            var dressing = tb.Dressing ?? new List<DressingHook>();
            for (int d = 0; d < dressing.Count; d++)
            {
                var h = dressing[d];
                if (!DressingHooks.IsKnown(h.Hook)) Add(issues, SpawnRule.BadDressingHook, id, -1, "dressing #" + d + ": unknown hook '" + h.Hook + "' (expected " + string.Join("|", DressingHooks.All) + ")");
                else if (!Fin(h.T) || !Fin(h.Lateral) || h.T < 0f || h.T > 1f || (geomOk && Math.Abs(h.Lateral) > tb.HalfWidth))
                    Add(issues, SpawnRule.BadDressingHook, id, -1, "dressing #" + d + ": t must be in 0..1 and |lateral| within half_width");
                else if (geomOk && Math.Abs(h.Lateral) < tb.RoadHalfWidth)
                    Add(issues, SpawnRule.BadDressingHook, id, -1, "dressing #" + d + ": lateral " + h.Lateral.ToString("0.##") + " m is on the drivable road");
            }

            if (sp.Count > MaxSpawnsPerChunk) { Add(issues, SpawnRule.TooManySpawns, id, -1, sp.Count + " spawns exceeds the limit of " + MaxSpawnsPerChunk); return; }

            var sane = new bool[sp.Count];
            for (int i = 0; i < sp.Count; i++)
            {
                var s = sp[i]; if (s == null) { Add(issues, SpawnRule.BadNumber, id, i, "null spawn"); continue; }
                bool kindOk = SpawnKinds.IsKnown(s.Kind);
                if (!kindOk) Add(issues, SpawnRule.UnknownKind, id, i, "unknown spawn kind '" + s.Kind + "' (expected " + string.Join("|", SpawnKinds.All) + ")");
                else if (registry != null && !string.IsNullOrEmpty(s.Asset) && !registry.IsKnown(s.Kind, s.Asset)) Add(issues, SpawnRule.UnknownAsset, id, i, "unknown asset '" + s.Asset + "' for kind " + s.Kind);
                if (!Fin(s.T) || !Fin(s.Lateral) || !Fin(s.Radius) || s.Radius < 0f) { Add(issues, SpawnRule.BadNumber, id, i, "t, lateral and radius must be finite and radius >= 0"); continue; }
                sane[i] = true;
                if (s.T < 0f || s.T > 1f) Add(issues, SpawnRule.OutOfBoundsT, id, i, "t=" + s.T.ToString("0.###") + " outside 0..1");
                if (geomOk && Math.Abs(s.Lateral) > tb.HalfWidth) Add(issues, SpawnRule.OutOfBoundsLateral, id, i, "lateral " + s.Lateral.ToString("0.##") + " m beyond road half-width " + tb.HalfWidth.ToString("0.##") + " m");
                if (geomOk && s.IsBlocking && !s.Bypass && Math.Abs(s.Lateral - tb.LaneCenter) - s.Radius < tb.LaneHalfWidth)
                    Add(issues, SpawnRule.BlocksDriveLane, id, i, "blocking " + s.Kind + " sits in the drive lane (lateral " + s.Lateral.ToString("0.##") + ", radius " + s.Radius.ToString("0.##") + ") without bypass");
            }

            for (int i = 0; i < sp.Count; i++)
            {
                if (!sane[i]) continue;
                for (int j = i + 1; j < sp.Count; j++)
                {
                    if (!sane[j] || sp[i].ExclusionClass != sp[j].ExclusionClass) continue;
                    float ds = (sp[i].T - sp[j].T) * len, dl = sp[i].Lateral - sp[j].Lateral, r = sp[i].Radius + sp[j].Radius;
                    if (ds * ds + dl * dl < r * r) Add(issues, SpawnRule.Overlap, id, j, "overlaps spawn #" + i + " (class '" + sp[j].ExclusionClass + "', distance " + MathF.Sqrt(ds * ds + dl * dl).ToString("0.##") + " m < " + r.ToString("0.##") + " m)");
                }
            }

            var stops = new List<int>(); for (int i = 0; i < sp.Count; i++) if (sp[i] != null && sp[i].Kind == SpawnKinds.Stop) stops.Add(i);
            stops.Sort((a, b) => sp[a].T.CompareTo(sp[b].T));
            var expect = route.StopPositions(idx);
            if (stops.Count != info.StopCount || stops.Count != expect.Count) Add(issues, SpawnRule.StopMismatch, id, -1, stops.Count + " stop spawn(s) but chunk declares StopCount " + info.StopCount);
            else for (int k = 0; k < stops.Count; k++)
                if (!sane[stops[k]] || Math.Abs(sp[stops[k]].T - expect[k]) > StopToleranceT) Add(issues, SpawnRule.StopMismatch, id, stops[k], "stop at t=" + sp[stops[k]].T.ToString("0.###") + " but ChunkInfo stop is at t=" + expect[k].ToString("0.###"));

            // content bible section 4: every chunk has station and passenger spawn data
            if (!sp.Any(s => s != null && s.Kind == SpawnKinds.Pedestrian)) Add(issues, SpawnRule.NoPassengerSpawn, id, -1, "chunk has no pedestrian (passenger) spawn");

            if (geomOk) CheckNavigation(id, len, tb, sp, sane, issues);
        }

        static bool CoversFully(List<CollisionSpan> spans, float len)
        {
            if (spans == null || spans.Count == 0) return false;
            var l = spans.Where(s => Fin(s.Start) && Fin(s.End) && s.End > s.Start).OrderBy(s => s.Start).ToList();
            if (l.Count == 0) return false;
            float reach = 0f;
            foreach (var s in l) { if (s.Start > reach + CoverageToleranceMeters) return false; reach = Math.Max(reach, s.End); }
            return reach >= len - CoverageToleranceMeters;
        }
        static string Describe(List<CollisionSpan> spans) => spans == null || spans.Count == 0 ? "none" : string.Join(", ", spans.Select(s => s.Start.ToString("0.#") + ".." + s.End.ToString("0.#") + " m"));

        static void CheckNavigation(string id, float len, SpawnTable tb, List<Spawn> sp, bool[] sane, List<SpawnIssue> issues)
        {
            var blockers = new List<Spawn>(); for (int i = 0; i < sp.Count; i++) if (sane[i] && sp[i].IsBlocking) blockers.Add(sp[i]);
            float at = Corridor(len, -tb.RoadHalfWidth, tb.RoadHalfWidth, BusClearanceMeters, blockers);
            if (at >= 0) Add(issues, SpawnRule.NoNavigation, id, -1, "no continuous drivable corridor (>= " + BusClearanceMeters.ToString("0.#") + " m wide) past " + at.ToString("0.#") + " m along the chunk");
            float a = Corridor(len, tb.RoadHalfWidth, tb.HalfWidth, WalkClearanceMeters, blockers), b = Corridor(len, -tb.HalfWidth, -tb.RoadHalfWidth, WalkClearanceMeters, blockers);
            if (a >= 0 && b >= 0) Add(issues, SpawnRule.NoNavigation, id, -1, "no continuous walkable corridor (>= " + WalkClearanceMeters.ToString("0.#") + " m wide) on either sidewalk (blocked at " + Math.Min(a, b).ToString("0.#") + " m)");
        }

        /// <summary>Sweeps along the chunk. Returns -1 when a corridor of minWidth exists from start to end, else the distance (m) where it breaks.</summary>
        static float Corridor(float len, float lo, float hi, float minWidth, List<Spawn> blockers)
        {
            List<(float, float)> prev = null; var cuts = new List<(float, float)>();
            int n = Math.Max(1, (int)MathF.Ceiling(len / SweepStepMeters));
            if (n > 20000) n = 20000;
            for (int k = 0; k <= n; k++)
            {
                float s = Math.Min(len, k * SweepStepMeters); cuts.Clear();
                foreach (var b in blockers)
                {
                    float ds = b.T * len - s, r2 = b.Radius * b.Radius - ds * ds; if (!(r2 > 0f)) continue;
                    float w = MathF.Sqrt(r2); cuts.Add((b.Lateral - w, b.Lateral + w));
                }
                cuts.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                var free = new List<(float, float)>(); float cur = lo;
                foreach (var c in cuts) { if (c.Item1 - cur >= minWidth) free.Add((cur, c.Item1)); cur = Math.Max(cur, c.Item2); }
                if (hi - cur >= minWidth) free.Add((cur, hi));
                if (free.Count == 0) return s;
                if (prev != null)
                {
                    bool linked = false;
                    foreach (var f in free) { foreach (var p in prev) if (Math.Min(f.Item2, p.Item2) - Math.Max(f.Item1, p.Item1) >= minWidth) { linked = true; break; } if (linked) break; }
                    if (!linked) return s;
                }
                prev = free;
            }
            return -1f;
        }
    }

    /// <summary>Loads *.spawns.yml files (name order) from a route folder.</summary>
    public static class SpawnTableLoader
    {
        public const string Pattern = "*.spawns.yml";
        public static Result<List<SpawnTable>> LoadDirectory(string dir)
        {
            if (!Directory.Exists(dir)) return Result<List<SpawnTable>>.Fail(ErrorCode.NotFound, dir);
            var files = Directory.GetFiles(dir, Pattern); Array.Sort(files, StringComparer.Ordinal); var list = new List<SpawnTable>();
            foreach (var f in files)
            {
                var r = SpawnYaml.Parse(File.ReadAllText(f)); if (!r.IsOk) return Result<List<SpawnTable>>.Fail(r.Code, Path.GetFileName(f) + ": " + r.Detail);
                list.Add(r.Value);
            }
            return Result<List<SpawnTable>>.Ok(list);
        }
    }
}
