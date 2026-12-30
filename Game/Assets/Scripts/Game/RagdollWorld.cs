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
            _have = false; Velocity = AngularVelocity = Vector3.zero; _last = position; _lastTurn = rotation;
            _go.transform.SetPositionAndRotation(position, rotation); _body.position = position; _body.rotation = rotation;
        }

        public void Dispose() { if (_go != null) Object.Destroy(_go); }
    }
}
