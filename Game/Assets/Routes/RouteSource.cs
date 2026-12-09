using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>IRouteSource over baked chunks. Centerline is always available; EnsureLoaded/Release only track streaming state.</summary>
    public sealed class RouteSource : IRouteSource
    {
        public const float LengthToleranceMeters = 1.0f, MaxGapMeters = 0.01f, MaxTangentBreakDeg = 2f;
        readonly List<ChunkData> _chunks; readonly bool[] _loaded; readonly float[] _starts;

        public RouteSource(string routeId, IEnumerable<ChunkData> chunks)
        {
            RouteId = routeId ?? throw new ArgumentNullException(nameof(routeId));
            _chunks = new List<ChunkData>(chunks ?? throw new ArgumentNullException(nameof(chunks)));
            _loaded = new bool[_chunks.Count]; _starts = new float[_chunks.Count];
            float acc = 0; for (int i = 0; i < _chunks.Count; i++) { _starts[i] = acc; acc += _chunks[i].Length; }
            TotalLengthMeters = acc;
        }

        public string RouteId { get; }
        public int ChunkCount => _chunks.Count;
        public float TotalLengthMeters { get; }

        public Result<ChunkInfo> GetChunk(int index)
        {
            if (index < 0 || index >= _chunks.Count) return Result<ChunkInfo>.Fail(ErrorCode.NotFound, "chunk " + index);
            var c = _chunks[index];
            return Result<ChunkInfo>.Ok(new ChunkInfo { Index = index, Id = c.Id, Stage = c.Stage, LengthMeters = c.Length, ContentHash = c.ContentHash(), StopCount = c.Stops.Length });
        }

        ChunkData At(int i) => _chunks[Math.Min(_chunks.Count - 1, Math.Max(0, i))];
        public RoutePoint Sample(int chunkIndex, float t) => At(chunkIndex).Sample(t);
        public Float3 SampleCenterline(int chunkIndex, float t) => Sample(chunkIndex, t).Position;
        public IReadOnlyList<float> StopPositions(int chunkIndex) => At(chunkIndex).Stops;

        public Result EnsureLoaded(int i) { if (i < 0 || i >= _chunks.Count) return Result.Fail(ErrorCode.NotFound, "chunk " + i); _loaded[i] = true; return Result.Ok; }
        public bool IsLoaded(int i) => i >= 0 && i < _loaded.Length && _loaded[i];
        public void Release(int i) { if (i >= 0 && i < _loaded.Length) _loaded[i] = false; }

        /// <summary>Chunk validator: structure, length (150 m +-1), stops, finite numbers, continuity (&lt;1 cm gap, &lt;2 deg tangent break).</summary>
        public Result Validate(List<string> issues)
        {
            issues = issues ?? new List<string>(); int before = issues.Count;
            if (_chunks.Count == 0) issues.Add("route has no chunks");
            var ids = new HashSet<string>();
            for (int i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i]; string n = "chunk " + i + " (" + c.Id + "): ";
                if (string.IsNullOrEmpty(c.Id) || !ids.Add(c.Id)) issues.Add(n + "missing or duplicate id");
                if (c.Points == null || c.Points.Length < 2) { issues.Add(n + "needs >= 2 points"); continue; }
                bool finite = true; foreach (var p in c.Points) if (float.IsNaN(p.X + p.Y + p.Z) || float.IsInfinity(p.X + p.Y + p.Z)) finite = false;
                if (!finite) { issues.Add(n + "non-finite point"); continue; }
                if (Math.Abs(c.Length - RouteConstants.ChunkLengthMeters) > LengthToleranceMeters) issues.Add(n + "length " + c.Length.ToString("0.00") + " m, expected 150 +-1");
                float prev = -1; foreach (var s in c.Stops) { if (s < 0f || s > 1f || s <= prev) issues.Add(n + "stops must be ascending in [0,1]"); prev = s; }
                if (i > 0 && _chunks[i - 1].Points != null && _chunks[i - 1].Points.Length >= 2)
                {
                    var a = _chunks[i - 1]; float gap = RouteMath.Distance(a.Points[a.Points.Length - 1], c.Points[0]);
                    if (gap > MaxGapMeters) issues.Add(n + "gap to previous chunk " + (gap * 100f).ToString("0.0") + " cm (max 1 cm)");
                    float brk = RouteMath.AngleRad(a.EndTangent, c.StartTangent) * 180f / MathF.PI;
                    if (brk > MaxTangentBreakDeg) issues.Add(n + "tangent break " + brk.ToString("0.0") + " deg (max 2)");
                }
            }
            return issues.Count == before ? Result.Ok : Result.Fail(ErrorCode.InvalidState, (issues.Count - before) + " route issue(s)");
        }
    }
}