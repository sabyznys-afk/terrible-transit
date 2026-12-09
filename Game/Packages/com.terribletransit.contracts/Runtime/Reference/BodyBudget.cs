using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts.Reference
{
    /// <summary>Production-grade reference for IBodyBudget (B04 may use it as-is or wrap it). O(n) per op with n <= 60.</summary>
    public sealed class BodyBudget : IBodyBudget
    {
        private sealed class Entry { public int Id; public BodyKind Kind; public int Priority; public long Seq; }
        private readonly Dictionary<int, Entry> _byId = new Dictionary<int, Entry>();
        private readonly int[] _counts = new int[3];
        private long _seq;
        public event Action<int, BodyKind> Demoted;

        public int DynamicRoots => _byId.Count;
        public int Count(BodyKind kind) => _counts[(int)kind];
        public bool IsDynamic(int bodyId) => _byId.ContainsKey(bodyId);

        public bool TryAcquire(BodyKind kind, int bodyId, int priority, out int evictedBodyId)
        {
            evictedBodyId = -1;
            if (_byId.TryGetValue(bodyId, out var existing))
            {
                if (existing.Kind == kind) { existing.Priority = priority; return true; }   // idempotent re-acquire updates priority
                Release(bodyId);
            }
            int cap = BodyBudgetLimits.For(kind);
            if (_counts[(int)kind] >= cap)
            {
                Entry lowest = null;
                foreach (var e in _byId.Values)
                    if (e.Kind == kind && (lowest == null || e.Priority < lowest.Priority || (e.Priority == lowest.Priority && e.Seq < lowest.Seq))) lowest = e;
                if (lowest == null || priority <= lowest.Priority) return false;          // ties never evict
                _byId.Remove(lowest.Id); _counts[(int)kind]--; evictedBodyId = lowest.Id;
            }
            _byId[bodyId] = new Entry { Id = bodyId, Kind = kind, Priority = priority, Seq = _seq++ };
            _counts[(int)kind]++;
            if (evictedBodyId >= 0) Demoted?.Invoke(evictedBodyId, kind);
            return true;
        }

        public void Release(int bodyId)
        {
            if (_byId.TryGetValue(bodyId, out var e)) { _byId.Remove(bodyId); _counts[(int)e.Kind]--; }
        }
        public bool TryPromoteToActive(int passengerId) => TryAcquire(BodyKind.ActivePassenger, passengerId, 0, out _);
        public void Demote(int passengerId) => Release(passengerId);
    }
}
