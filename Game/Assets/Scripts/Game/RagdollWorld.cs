using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The physical part of a bus a falling passenger can hit: a floor and four walls around the cabin, riding on a kinematic body that follows the bus
    /// every physics step, so friction carries riders and a hard brake slides them forward (and an opening door is NOT a hole: nobody falls out).
    /// The bus model itself has no colliders, so seats, poles and other passengers are not solid for a tumbling body (documented limit).
    /// </summary>
    public sealed class RagdollWorld
    {
        public const float WallThickness = 0.3f, WallHeight = 2.6f;
        readonly GameObject _go; readonly Rigidbody _body;
        Vector3 _last; Quaternion _lastTurn; bool _have;
        /// <summary>How fast the bus moved in the last physics step (world m/s): what a knocked passenger starts with.</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>How many times the shell was moved and where it was last told to go (for tests).</summary>
        public int Follows { get; private set; } public Vector3 LastTarget => _last;
        public float HalfWidth { get; }
        public float HalfLength { get; }
        public Transform Root => _go.transform;

        public RagdollWorld(CrewLayout layout, Transform parent)
        {
            HalfWidth = layout.halfWidth; HalfLength = layout.halfLength;
            _go = new GameObject("RagdollWorld");
            if (parent != null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_go, parent.gameObject.scene);   // the same physics scene as the passengers, whichever scene was active when this was built
            _go.transform.SetParent(parent, false);
            _body = _go.AddComponent<Rigidbody>(); _body.isKinematic = true; _body.interpolation = RigidbodyInterpolation.Interpolate;
            float floor = layout.floorY, w = layout.halfWidth, l = layout.halfLength;
            Slab("floor", new Vector3(0f, floor - WallThickness * 0.5f, 0f), new Vector3(2f * w + 2f * WallThickness, WallThickness, 2f * l + 2f * WallThickness));
            Slab("left", new Vector3(-w - WallThickness * 0.5f, floor + WallHeight * 0.5f, 0f), new Vector3(WallThickness, WallHeight, 2f * l));
            Slab("right", new Vector3(w + WallThickness * 0.5f, floor + WallHeight * 0.5f, 0f), new Vector3(WallThickness, WallHeight, 2f * l));
            Slab("front", new Vector3(0f, floor + WallHeight * 0.5f, l + WallThickness * 0.5f), new Vector3(2f * w, WallHeight, WallThickness));
            Slab("back", new Vector3(0f, floor + WallHeight * 0.5f, -l - WallThickness * 0.5f), new Vector3(2f * w, WallHeight, WallThickness));
            Slab("ceiling", new Vector3(0f, floor + WallHeight + WallThickness * 0.5f, 0f), new Vector3(2f * w, WallThickness, 2f * l));
        }

        static PhysicsMaterial _shellMat;
        static PhysicsMaterial ShellMaterial => _shellMat != null ? _shellMat : _shellMat = new PhysicsMaterial("BusShell") { dynamicFriction = 0.7f, staticFriction = 0.7f, bounciness = 0f, hideFlags = HideFlags.HideAndDontSave };

        void Slab(string name, Vector3 centre, Vector3 size)
        {
            var g = new GameObject(name); g.transform.SetParent(_go.transform, false); g.transform.localPosition = centre;
            var c = g.AddComponent<BoxCollider>(); c.size = size;
            c.sharedMaterial = ShellMaterial;
        }

        /// <summary>A change between two physics steps that no driving makes: a restart, a resync, or the bus put back on the road.</summary>
        public static bool IsJump(Vector3 from, Quaternion fromTurn, Vector3 to, Quaternion toTurn, float dt)
            => (to - from).magnitude > 100f * dt || Quaternion.Angle(fromTurn, toTurn) > 30f;

        /// <summary>Call once per FixedUpdate with the bus pose of THIS physics step.</summary>
        public void Follow(Vector3 position, Quaternion rotation, float dt)
        {
            if (!(dt > 0f)) return;
            // moving a kinematic shell that far would sweep the riders out of it, so it is put there instead
            if (_have && IsJump(_last, _lastTurn, position, rotation, dt)) { Snap(position, rotation); Follows++; }
            else
            {
                Velocity = _have ? (position - _last) / dt : Vector3.zero;
                Follows++; _body.MovePosition(position); _body.MoveRotation(rotation);
            }
            _last = position; _lastTurn = rotation; _have = true;
        }

        public void Snap(Vector3 position, Quaternion rotation) { _have = false; Velocity = Vector3.zero; _go.transform.SetPositionAndRotation(position, rotation); _body.position = position; _body.rotation = rotation; }
        public void Dispose() { if (_go != null) Object.Destroy(_go); }
    }
}
