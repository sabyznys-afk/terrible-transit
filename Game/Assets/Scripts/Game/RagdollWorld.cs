using System.Collections.Generic;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The physical part of a bus a falling passenger can hit: floor, walls, ceiling, step wells, doorways closed by a slab nobody sees,
    /// seats, furniture, poles and rails (<see cref="BusInterior"/>, from the layout file), all on one kinematic body that follows the bus
    /// every physics step, so friction carries riders and a hard brake slides them forward. The bus prefab's own colliders are not used.
    /// </summary>
    public sealed class RagdollWorld
    {
        public const float WallThickness = BusInterior.Slab;
        /// <summary>A jump of the pose in one step faster than this (m/s, rad/s) is a teleport: placed, not swept through the riders.</summary>
        public const float TeleportSpeed = 100f, TeleportTurn = 6f;
        readonly GameObject _go; readonly Rigidbody _body;
        Vector3 _last; Quaternion _lastTurn = Quaternion.identity; bool _have;
        /// <summary>How fast the bus's origin moved in the last physics step (world m/s).</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>How fast it turned (world, rad/s).</summary>
        public Vector3 AngularVelocity { get; private set; }
        /// <summary>The velocity of the point of the bus at <paramref name="world"/>: what somebody there moves with.</summary>
        public Vector3 PointVelocity(Vector3 world) => Velocity + Vector3.Cross(AngularVelocity, world - _last);
        /// <summary>How many times the shell was moved and where it was last told to go (for tests).</summary>
        public int Follows { get; private set; } public Vector3 LastTarget => _last;
        public float HalfWidth { get; }
        public float HalfLength { get; }
        public float FloorY { get; }
        public CrewLayout Layout { get; }
        /// <summary>The shapes the colliders were made from.</summary>
        public IReadOnlyList<BusShapePart> Shapes { get; }
        /// <summary>The physics budget of the shell: one kinematic body carrying this many primitive colliders.</summary>
        public int ColliderCount => Shapes.Count;
        public Transform Root => _go.transform;
        /// <summary>Speed of a body against the bus that nothing inside a cabin should reach (m/s), and how far outside the shell counts
        /// as having left it (m).</summary>
        public const float MaxSlipSpeed = 8f, OutsideMargin = 0.25f;
        readonly List<SkeletonRagdoll> _occupants = new List<SkeletonRagdoll>();

        /// <summary>A bus-local point of a world point, from the pose the physics has now (not the drawn, interpolated one).</summary>
        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(_body.rotation) * (world - _body.position);
        public Vector3 ToWorld(Vector3 local) => _body.position + _body.rotation * local;

        /// <summary>Whether a bus-local point has got out through the floor, the walls or the roof.</summary>
        public bool Outside(Vector3 local) =>
            Mathf.Abs(local.x) > HalfWidth + OutsideMargin || Mathf.Abs(local.z) > HalfLength + OutsideMargin
            || local.y > BusInterior.CeilingOf(Layout) + OutsideMargin || local.y < (Layout.stepWell == null ? FloorY : 0f) - OutsideMargin - 0.1f;

        /// <summary>A body that is loose in this cabin: it is carried along when the bus is put somewhere else.</summary>
        public void Enter(SkeletonRagdoll body) { if (!_occupants.Contains(body)) _occupants.Add(body); }
        public void Leave(SkeletonRagdoll body) => _occupants.Remove(body);

        /// <summary>Call every FixedUpdate from <paramref name="step"/> after all other physics code of the step.</summary>
        public void DrivenBy(System.Action<float> step)
        {
            var driver = _go.GetComponent<RagdollWorldStep>(); if (driver == null) driver = _go.AddComponent<RagdollWorldStep>();
            driver.Step = step;
        }

        // ---- the people who are not falling: a falling body runs into them instead of through them. Only placed while somebody is down.
        sealed class Body { public CapsuleCollider Capsule; public bool Used; }
        readonly Dictionary<int, Body> _people = new Dictionary<int, Body>();
        public const float PersonRadius = 0.16f;

        /// <summary>Somebody at <paramref name="feet"/> (bus-local), solid from <paramref name="bottom"/> to <paramref name="top"/> above them.</summary>
        public void Person(int key, Vector3 feet, float bottom, float top)
        {
            if (!_people.TryGetValue(key, out var p))
            {
                var g = new GameObject("person_" + key); g.transform.SetParent(_go.transform, false);
                p = new Body { Capsule = g.AddComponent<CapsuleCollider>() };
                p.Capsule.radius = PersonRadius; p.Capsule.sharedMaterial = ShellMaterial; p.Capsule.enabled = false;
                _people[key] = p;
            }
            p.Used = true;
            p.Capsule.height = Mathf.Max(top - bottom, 2f * PersonRadius);
            var at = feet + Vector3.up * ((bottom + top) * 0.5f);
            if ((p.Capsule.transform.localPosition - at).sqrMagnitude > 1e-6f) p.Capsule.transform.localPosition = at;
            if (p.Capsule.enabled) return;
            p.Capsule.enabled = true;          // newly there: whoever already overlaps them is not pushed out with a kick
            foreach (var o in _occupants) if (o != null) o.IgnoreOverlap(p.Capsule);
        }

        /// <summary>Before placing everybody again.</summary>
        public void BeginPeople() { foreach (var p in _people.Values) p.Used = false; }
        /// <summary>Whoever was not placed since <see cref="BeginPeople"/> is gone.</summary>
        public void EndPeople() { foreach (var p in _people.Values) if (!p.Used && p.Capsule != null) p.Capsule.enabled = false; }
        /// <summary>A body about to be let loose ignores whoever it is already touching.</summary>
        internal void IgnorePeopleTouching(SkeletonRagdoll body) { foreach (var p in _people.Values) if (p.Capsule != null && p.Capsule.enabled) body.IgnoreOverlap(p.Capsule); }
        // nobody is loose any more: the people stop being solid (thrown things must not hit them where they once stood)
        void ForgetPeople() { if (_occupants.Count > 0 || PeopleNow == 0) return; BeginPeople(); EndPeople(); }
        /// <summary>How many people are solid now (for tests).</summary>
        public int PeopleNow { get { int n = 0; foreach (var p in _people.Values) if (p.Capsule != null && p.Capsule.enabled) n++; return n; } }

        public RagdollWorld(CrewLayout layout, Transform parent)
        {
            Layout = layout; HalfWidth = layout.halfWidth; HalfLength = layout.halfLength; FloorY = layout.floorY;
            _go = new GameObject("RagdollWorld");
            if (parent != null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_go, parent.gameObject.scene);   // the same physics scene as the passengers, whichever scene was active when this was built
            _go.transform.SetParent(parent, false);
            _body = _go.AddComponent<Rigidbody>(); _body.isKinematic = true; _body.interpolation = RigidbodyInterpolation.Interpolate;
            var shapes = BusInterior.Build(layout); Shapes = shapes;
            foreach (var s in shapes) Add(s);
        }

        static PhysicsMaterial _shellMat;
        static PhysicsMaterial ShellMaterial => _shellMat != null ? _shellMat : _shellMat = new PhysicsMaterial("BusShell") { dynamicFriction = 0.7f, staticFriction = 0.7f, bounciness = 0f, hideFlags = HideFlags.HideAndDontSave };

        void Add(in BusShapePart s)
        {
            var g = new GameObject(s.Name); g.transform.SetParent(_go.transform, false); g.transform.localPosition = s.Centre;
            if (s.Capsule)
            {
                var c = g.AddComponent<CapsuleCollider>(); c.direction = s.Axis; c.radius = s.Radius; c.height = s.Height; c.sharedMaterial = ShellMaterial;
            }
            else
            {
                var c = g.AddComponent<BoxCollider>(); c.size = s.Size; c.sharedMaterial = ShellMaterial;
            }
        }

        /// <summary>Call once per FixedUpdate with the bus pose of THIS physics step.</summary>
        public void Follow(Vector3 position, Quaternion rotation, float dt)
        {
            if (!(dt > 0f)) return;
            ForgetPeople();
            var velocity = Vector3.zero; var spin = Vector3.zero;
            if (_have)
            {
                velocity = (position - _last) / dt;
                (rotation * Quaternion.Inverse(_lastTurn)).ToAngleAxis(out float degrees, out var axis);
                if (degrees > 180f) degrees -= 360f;
                if (Mathf.Abs(degrees) > 1e-4f && !float.IsInfinity(axis.x)) spin = axis * (degrees * Mathf.Deg2Rad / dt);
            }
            if (velocity.sqrMagnitude > TeleportSpeed * TeleportSpeed || spin.sqrMagnitude > TeleportTurn * TeleportTurn)
            {
                Snap(position, rotation); Follows++; return;       // a teleport (restart, resync) is not a speed
            }
            Velocity = velocity; AngularVelocity = spin; _last = position; _lastTurn = rotation; _have = true;
            Follows++; _body.MovePosition(position); _body.MoveRotation(rotation);
        }

        public void Snap(Vector3 position, Quaternion rotation)
        {
            if (_occupants.Count > 0)
            {
                var from = Matrix4x4.TRS(_body.position, _body.rotation, Vector3.one); var to = Matrix4x4.TRS(position, rotation, Vector3.one);
                var move = to * from.inverse; var turn = rotation * Quaternion.Inverse(_body.rotation);
                foreach (var o in _occupants) if (o != null) o.Carry(move, turn);
            }
            _have = false; Velocity = AngularVelocity = Vector3.zero; _last = position; _lastTurn = rotation;
            _go.transform.SetPositionAndRotation(position, rotation); _body.position = position; _body.rotation = rotation;
        }

        public void Dispose() { if (_go != null) Object.Destroy(_go); }
    }
}
