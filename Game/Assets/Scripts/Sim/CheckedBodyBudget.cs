using System;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// B04 runtime assertion: an IBodyBudget wrapper that checks the caps after every acquire/promote (and release/demote).
    /// A broken invariant increments <see cref="InvariantViolations"/>, raises <see cref="InvariantViolated"/> and Debug.Asserts
    /// (development builds only), so tests can count failures without relying on the log.
    /// </summary>
    public sealed class CheckedBodyBudget : IBodyBudget
    {
        readonly IBodyBudget _inner;
        public CheckedBodyBudget() : this(new BodyBudget()) { }
        public CheckedBodyBudget(IBodyBudget inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _inner.Demoted += (id, k) => Demoted?.Invoke(id, k);
        }

        public event Action<int, BodyKind> Demoted;
        /// <summary>Args: operation name, dynamic roots seen.</summary>
        public event Action<string, int> InvariantViolated;
        public int InvariantViolations { get; private set; }
        public long Checks { get; private set; }
        public int MaxDynamicRootsSeen { get; private set; }

        public int DynamicRoots => _inner.DynamicRoots;
        public int Count(BodyKind kind) => _inner.Count(kind);
        public bool IsDynamic(int bodyId) => _inner.IsDynamic(bodyId);

        public bool TryAcquire(BodyKind kind, int bodyId, int priority, out int evictedBodyId)
        { bool ok = _inner.TryAcquire(kind, bodyId, priority, out evictedBodyId); Check("TryAcquire"); return ok; }
        public bool TryPromoteToActive(int passengerId) { bool ok = _inner.TryPromoteToActive(passengerId); Check("TryPromoteToActive"); return ok; }
        public void Release(int bodyId) { _inner.Release(bodyId); Check("Release"); }
        public void Demote(int passengerId) { _inner.Demote(passengerId); Check("Demote"); }

        /// <summary>True when all caps hold: total &lt;= 60, each kind &lt;= its cap, per-kind counts sum to the total.</summary>
        public static bool InvariantHolds(IBodyBudget b)
        {
            int a = b.Count(BodyKind.ActivePassenger), l = b.Count(BodyKind.LooseObject), c = b.Count(BodyKind.CarryProxy), t = b.DynamicRoots;
            return t >= 0 && t <= BodyBudgetLimits.Total && a >= 0 && a <= BodyBudgetLimits.ActivePassenger && l >= 0 && l <= BodyBudgetLimits.LooseObject
                && c >= 0 && c <= BodyBudgetLimits.CarryProxy && t == a + l + c;
        }

        void Check(string op)
        {
            Checks++; int roots = _inner.DynamicRoots; if (roots > MaxDynamicRootsSeen) MaxDynamicRootsSeen = roots;
            if (InvariantHolds(_inner)) return;
            InvariantViolations++;
            InvariantViolated?.Invoke(op, roots);
#if UNITY_5_3_OR_NEWER
            UnityEngine.Debug.Assert(false, "BodyBudget invariant broken after " + op + ": dynamic roots " + roots);
#endif
        }
    }
}
