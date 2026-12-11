using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>PhysX questions about a greybox bus, asked in bus-local coordinates.</summary>
    public sealed class BusGeometry
    {
        public const float Cell = 0.05f;
        readonly Transform _root; readonly BusLayout _layout; readonly Collider[] _hits = new Collider[64];
        public PhysicsScene Physics { get; }

        public BusGeometry(BusGreybox bus) : this(bus.transform, bus.Data, bus.gameObject.scene.GetPhysicsScene()) { }
        public BusGeometry(Transform root, BusLayout layout, PhysicsScene physics) { _root = root; _layout = layout; Physics = physics; }

        BusLayout D => _layout;
        Vector3 W(Vector3 local) => _root.TransformPoint(local);
        public Vector2 Entry(BusLayout.Door door) => new Vector2(D.halfWidth - 0.45f, door.z);

        /// <summary>Names of everything an upright capsule standing on <paramref name="floor"/> would intersect.</summary>
        public List<string> Touching(float x, float z, float floor, float radius, float height, Collider ignore = null)
        {
            var low = W(new Vector3(x, floor + radius + 0.03f, z)); var high = W(new Vector3(x, floor + height - radius, z));
            int n = Physics.OverlapCapsule(low, high, radius - 0.005f, _hits, ~0, QueryTriggerInteraction.Ignore);
            var names = new List<string>();
            for (int i = 0; i < n; i++) if (_hits[i] != ignore) names.Add(_hits[i].name);
            return names;
        }

        /// <summary>Grid search over the floor: can a capsule walk from one point to another?</summary>
        public bool Walk(Vector2 from, Vector2 to, float floor, float radius, float height, Collider ignore = null)
        {
            var start = Key(from); var goal = Key(to);
            var queue = new Queue<Vector2Int>(); var seen = new HashSet<Vector2Int> { start }; queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if ((c - goal).sqrMagnitude <= 1) return true;
                foreach (var step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    var n = c + step;
                    if (Mathf.Abs(n.x * Cell) > D.halfWidth || Mathf.Abs(n.y * Cell) > D.halfLength || !seen.Add(n)) continue;
                    if (Touching(n.x * Cell, n.y * Cell, floor, radius, height, ignore).Count == 0) queue.Enqueue(n);
                }
            }
            return false;
        }

        static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.y / Cell));

        /// <summary>The aisle spot beside a seat's row: pairs on the driver side are entered past the inner seat.</summary>
        public float AisleX(BusLayout.Spot seat)
        {
            if (seat.x > 0f) return 0.49f;
            foreach (var other in D.seats) if (other != seat && other.x < 0f && Mathf.Abs(other.z - seat.z) < 0.01f) return -0.06f;
            return -0.49f;
        }
    }
}
