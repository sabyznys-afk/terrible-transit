using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public static class RouteConstants { public const float ChunkLengthMeters = 150f; }

    public struct ChunkInfo
    {
        public int Index; public string Id; public int Stage; public float LengthMeters; public uint ContentHash; public int StopCount;
    }

    public struct RoutePoint { public Float3 Position, Tangent, Up; public float Curvature; }

    /// <summary>
    /// Route = ordered 150 m chunks (F-006: 12 slice/demo, 36 EA, 56 at 1.0). Authoring lane (WS-K) implements; Bus lane consumes.
    /// ERRORS: GetChunk out of range => NotFound. Sample/StopPositions clamp chunkIndex to [0,ChunkCount-1] and t to [0,1] (never throw). Centerline data is always available (baked route index); EnsureLoaded/Release stream visuals and colliders only.
    /// DETERMINISM: Sample() is a pure function of (chunk content, t); replays within 1 cm (B02 acceptance).
    /// </summary>
    public interface IRouteSource
    {
        string RouteId { get; }
        int ChunkCount { get; }
        float TotalLengthMeters { get; }
        Result<ChunkInfo> GetChunk(int index);
        RoutePoint Sample(int chunkIndex, float t);
        Float3 SampleCenterline(int chunkIndex, float t);             // v1.0 convenience == Sample(...).Position
        IReadOnlyList<float> StopPositions(int chunkIndex);           // t values in [0,1], ascending
        Result EnsureLoaded(int chunkIndex);                          // streaming hook; idempotent; may be async-completing: IsLoaded polls
        bool IsLoaded(int chunkIndex);
        void Release(int chunkIndex);
        Result Validate(List<string> issues);                         // chunk validator: collision, nav, budget, continuity (< 1 cm gap, < 2 deg tangent break)
    }

    /// <summary>Read-only bus state published by the Bus lane (host-authoritative; clients receive interpolated copies).</summary>
    public interface IBusState
    {
        Float3 Position { get; }
        Float3 Velocity { get; }
        Float3 LocalAcceleration { get; }       // a_local in bus frame; lurch force F = -m*k*a_local (k default 1.6)
        Float3 LocalVelocity { get; }
        float YawDegrees { get; }
        float SpeedKph { get; }
        BusType Type { get; }
        string HandlingProfileId { get; }
        uint Tick { get; }
        int RouteChunk { get; }
        float RouteT { get; }
    }

    public enum BodyKind { ActivePassenger = 0, LooseObject = 1, CarryProxy = 2 }

    /// <summary>F-005 limits: 60 dynamic roots = 12 active passengers + 40 loose objects + 8 carry proxies. Hard caps, enforced by assertion.</summary>
    public static class BodyBudgetLimits
    {
        public const int Total = 60, ActivePassenger = 12, LooseObject = 40, CarryProxy = 8;
        public static int For(BodyKind k) => k == BodyKind.ActivePassenger ? ActivePassenger : k == BodyKind.LooseObject ? LooseObject : CarryProxy;
    }

    /// <summary>
    /// Body budget manager. INVARIANT: DynamicRoots == sum(Count(kind)) &lt;= 60 and Count(kind) &lt;= cap(kind) at every observable instant.
    /// TryAcquire when the kind is full: if the requester has strictly higher priority than the lowest-priority holder of that kind,
    /// that holder is evicted (Demoted event; caller converts it to kinematic/visual-only - NEVER deleted, counts stay 10/24/32/40);
    /// otherwise returns false and the requester stays kinematic. Ties never evict (stability). Equal-priority eviction order: oldest first.
    /// </summary>
    public interface IBodyBudget
    {
        int DynamicRoots { get; }
        int Count(BodyKind kind);
        bool IsDynamic(int bodyId);
        bool TryAcquire(BodyKind kind, int bodyId, int priority, out int evictedBodyId);   // evictedBodyId = -1 when none
        void Release(int bodyId);                                                           // idempotent
        bool TryPromoteToActive(int passengerId);                                           // v1.0 shim == TryAcquire(ActivePassenger, id, 0, out _)
        void Demote(int passengerId);                                                       // v1.0 shim == Release
        event Action<int, BodyKind> Demoted;
    }
}
