using System;
using System.Collections.Generic;

namespace TerribleTransit.Game
{
    public enum DepotSpotKind { RouteBoard, BusBay, CrewBoard, Dispatch, Fuel, Supplies, Charger }

    /// <summary>A place in the yard where a player can press the use key.</summary>
    public struct DepotSpot { public DepotSpotKind Kind; public float X, Z, Radius; /// <summary>Look yaw (degrees, 0 = north) that faces the thing.</summary>
        public float Facing; }

    /// <summary>One walker as the yard sees them.</summary>
    public struct DepotBody { public float X, Z, Yaw; public bool Moving; }

    /// <summary>
    /// The walkable part of the depot: a flat yard (a rectangle, optionally trimmed by a polygon), boxes people cannot enter and the
    /// places where something can be used. Pure C#; the scene is built from it. Positions are world metres on the ground plane.
    /// </summary>
    public sealed class DepotWorld
    {
        public const float Radius = 0.35f, WalkSpeed = 3.6f, SprintSpeed = 6f, TurnPerSecond = 720f;

        struct Box { public float X0, Z0, X1, Z1; }

        public readonly float MinX, MinZ, MaxX, MaxZ;
        readonly List<Box> _boxes = new List<Box>();
        readonly List<DepotSpot> _spots = new List<DepotSpot>();
        float[] _outline;                       // x,z pairs of a polygon the yard is trimmed to; null = the whole rectangle

        public DepotWorld(float minX, float minZ, float maxX, float maxZ)
        {
            if (maxX - minX < 20f || maxZ - minZ < 20f) throw new ArgumentException("a depot yard is bigger than that");
            MinX = minX; MinZ = minZ; MaxX = maxX; MaxZ = maxZ;
        }

        public float CentreX => (MinX + MaxX) * 0.5f;
        public IReadOnlyList<DepotSpot> Spots => _spots;
        public int ObstacleCount => _boxes.Count;

        /// <summary>The Vozovna zone of the generated city (Masterplan: x -178..-22, z -80..106), used when the city is not built.</summary>
        public static DepotWorld Vozovna() => Layout(new DepotWorld(-178f, -80f, -22f, 106f));

        /// <summary>Puts the board, the bay, the crew board and the dispatcher on the apron inside the gate (south side) of a yard.</summary>
        public static DepotWorld Layout(DepotWorld world)
        {
            float cx = world.CentreX, z0 = world.MinZ;
            world._spots.Clear(); world._boxes.Clear();
            world.AddSpot(DepotSpotKind.RouteBoard, cx - 24f, z0 + 14f, 2.6f);
            world.AddSpot(DepotSpotKind.BusBay, cx + 6f, z0 + 12.2f, 3.2f);
            world.AddSpot(DepotSpotKind.CrewBoard, cx + 26f, z0 + 14f, 2.6f);
            world.AddSpot(DepotSpotKind.Dispatch, cx + 40f, z0 + 14f, 2.6f);
            world.AddSpot(DepotSpotKind.Fuel, cx - 14f, z0 + 14f, 2.6f);
            world.AddSpot(DepotSpotKind.Supplies, cx - 4f, z0 + 14f, 2.6f);
            world.AddSpot(DepotSpotKind.Charger, cx + 16f, z0 + 14f, 2.6f);
            // the things themselves: two board posts each, the bus in its bay
            world.AddBox(cx - 14f, z0 + 16f, 1.4f, 1.0f);
            world.AddBox(cx - 4f, z0 + 16f, 2.2f, 1.0f);
            world.AddBox(cx + 16f, z0 + 16f, 1.2f, 1.0f);
            world.AddBox(cx - 24f, z0 + 16f, 3.4f, 0.7f);
            world.AddBox(cx + 6f, z0 + 17f, 12.4f, 2.7f);
            world.AddBox(cx + 26f, z0 + 16f, 3.4f, 0.7f);
            world.AddBox(cx + 40f, z0 + 16f, 1.8f, 1.2f);
            return world;
        }

        public void AddSpot(DepotSpotKind kind, float x, float z, float radius, float facing = 0f) => _spots.Add(new DepotSpot { Kind = kind, X = x, Z = z, Radius = radius, Facing = facing });

        /// <summary>An axis-aligned obstacle from its centre and full size.</summary>
        public void AddBox(float cx, float cz, float width, float depth) =>
            _boxes.Add(new Box { X0 = cx - width * 0.5f, X1 = cx + width * 0.5f, Z0 = cz - depth * 0.5f, Z1 = cz + depth * 0.5f });

        public void TrimTo(IReadOnlyList<(float x, float z)> polygon)
        {
            if (polygon == null || polygon.Count < 3) { _outline = null; return; }
            _outline = new float[polygon.Count * 2];
            for (int i = 0; i < polygon.Count; i++) { _outline[2 * i] = polygon[i].x; _outline[2 * i + 1] = polygon[i].z; }
        }

        /// <summary>Where the n-th arrival stands: a fan just inside the gate, so nobody starts inside somebody else.</summary>
        public (float x, float z) Spawn(int index)
        {
            int row = index / 4, col = index % 4;
            return (CentreX + (col - 1.5f) * 1.3f, MinZ + 6f + row * 1.4f);
        }

        /// <summary>The yard is walkable here: inside the fence line (and the trim), and not in an obstacle.</summary>
        public bool IsFree(float x, float z)
        {
            if (x < MinX + 1.5f + Radius || x > MaxX - 1.5f - Radius || z < MinZ + 1.5f + Radius || z > MaxZ - 1.5f - Radius) return false;
            if (_outline != null && !InsidePolygon(x, z)) return false;
            foreach (var b in _boxes) if (x > b.X0 - Radius && x < b.X1 + Radius && z > b.Z0 - Radius && z < b.Z1 + Radius) return false;
            return true;
        }

        /// <summary>Inside the outer walls with this margin (no obstacles considered); for the camera.</summary>
        public bool InsideWalls(float x, float z, float margin) => x > MinX + margin && x < MaxX - margin && z > MinZ + margin && z < MaxZ - margin;

        /// <summary>The point is in an obstacle grown by pad; for the camera.</summary>
        public bool InObstacle(float x, float z, float pad)
        {
            foreach (var b in _boxes) if (x > b.X0 - pad && x < b.X1 + pad && z > b.Z0 - pad && z < b.Z1 + pad) return true;
            return false;
        }

        bool InsidePolygon(float x, float z)
        {
            bool inside = false; int n = _outline.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = _outline[2 * i], zi = _outline[2 * i + 1], xj = _outline[2 * j], zj = _outline[2 * j + 1];
                if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside;
            }
            return inside;
        }

        /// <summary>Walk for dt seconds with a stick (x east, z north, any length up to 1). Slides along walls and boxes.</summary>
        public DepotBody Step(DepotBody body, float moveX, float moveZ, float dt, bool sprint = false)
        {
            float len = (float)Math.Sqrt(moveX * moveX + moveZ * moveZ);
            if (len > 1f) { moveX /= len; moveZ /= len; len = 1f; }
            if (len < 0.05f || dt <= 0f) { body.Moving = false; return body; }
            float pace = sprint ? SprintSpeed : WalkSpeed;
            float nx = body.X + moveX * pace * dt, nz = body.Z + moveZ * pace * dt;
            float ox = body.X, oz = body.Z;
            if (IsFree(nx, nz)) { body.X = nx; body.Z = nz; }
            else if (IsFree(nx, oz)) body.X = nx;
            else if (IsFree(ox, nz)) body.Z = nz;
            float dx = body.X - ox, dz = body.Z - oz;
            body.Moving = dx * dx + dz * dz > 1e-8f;
            float want = (float)(Math.Atan2(moveX, moveZ) * 180.0 / Math.PI);       // 0 = north, positive turns east
            body.Yaw = TurnTo(body.Yaw, want, TurnPerSecond * dt);
            return body;
        }

        static float TurnTo(float from, float to, float maxStep)
        {
            float d = ((to - from) % 360f + 540f) % 360f - 180f;
            return Math.Abs(d) <= maxStep ? to : from + Math.Sign(d) * maxStep;
        }

        /// <summary>The closest place a body can use from where it stands, if any is in reach.</summary>
        public bool TryNearest(float x, float z, out DepotSpot spot)
        {
            spot = default; float best = float.MaxValue; bool found = false;
            foreach (var s in _spots)
            {
                float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz;
                if (d <= s.Radius * s.Radius && d < best) { best = d; spot = s; found = true; }
            }
            return found;
        }

        public DepotSpot SpotOf(DepotSpotKind kind) { foreach (var s in _spots) if (s.Kind == kind) return s; throw new KeyNotFoundException(kind.ToString()); }

        /// <summary>Pulls a position that came from outside (a client) back into the yard so nobody can be reported in a wall.</summary>
        public (float x, float z) Clamp(float x, float z)
        {
            if (IsFree(x, z)) return (x, z);
            return Spawn(0);
        }
    }
}
