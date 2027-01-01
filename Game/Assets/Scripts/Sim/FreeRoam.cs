using System;
using System.Collections.Generic;

namespace TerribleTransit.Sim
{
    /// <summary>A rectangle on the ground. Yaw in radians, atan2(x, z): the local length axis is (sin yaw, cos yaw).</summary>
    public readonly struct RoamBox
    {
        public readonly float X, Z, HalfWidth, HalfLength, Yaw, Sin, Cos;
        public RoamBox(float x, float z, float halfWidth, float halfLength, float yawRad)
        {
            X = x; Z = z; HalfWidth = halfWidth; HalfLength = halfLength; Yaw = yawRad; Sin = (float)Math.Sin(yawRad); Cos = (float)Math.Cos(yawRad);
        }
        public float Radius => (float)Math.Sqrt(HalfWidth * HalfWidth + HalfLength * HalfLength);

        /// <summary>World point of a local offset (right, forward).</summary>
        public void Point(float right, float forward, out float x, out float z) { x = X + Cos * right + Sin * forward; z = Z - Sin * right + Cos * forward; }

        /// <summary>Separating-axis test; touching does not count.</summary>
        public bool Overlaps(in RoamBox o)
        {
            float dx = o.X - X, dz = o.Z - Z, r = Radius + o.Radius;
            if (dx * dx + dz * dz > r * r) return false;
            return !(Separates(this, o, Cos, -Sin) || Separates(this, o, Sin, Cos) || Separates(this, o, o.Cos, -o.Sin) || Separates(this, o, o.Sin, o.Cos));
        }

        static bool Separates(in RoamBox a, in RoamBox b, float ax, float az)
        {
            float centres = Math.Abs((b.X - a.X) * ax + (b.Z - a.Z) * az);
            float ra = a.HalfWidth * Math.Abs(a.Cos * ax - a.Sin * az) + a.HalfLength * Math.Abs(a.Sin * ax + a.Cos * az);
            float rb = b.HalfWidth * Math.Abs(b.Cos * ax - b.Sin * az) + b.HalfLength * Math.Abs(b.Sin * ax + b.Cos * az);
            return centres >= ra + rb;
        }

        /// <summary>Distance from a point to the rectangle (0 inside).</summary>
        public float Distance(float x, float z)
        {
            float dx = x - X, dz = z - Z;
            float u = Math.Max(0f, Math.Abs(dx * Cos - dz * Sin) - HalfWidth), v = Math.Max(0f, Math.Abs(dx * Sin + dz * Cos) - HalfLength);
            return (float)Math.Sqrt(u * u + v * v);
        }
    }

    /// <summary>
    /// What a free-driving bus may not go through: the map's edge, solid boxes (in a uniform grid) and water. Outside the flat
    /// open rectangle only a narrow strip along the road line is drivable (the landscape there is not flat ground).
    /// Pure C#, deterministic.
    /// </summary>
    public sealed class RoamWorld
    {
        const float Cell = 24f;
        /// <summary>Half width of the drivable strip along the road line where it leaves the open rectangle, and the strip no solid may enter.</summary>
        public const float StripM = 12f, ClearM = 2.2f;

        readonly float _minX, _maxX, _minZ, _maxZ;
        readonly Func<float, float, bool> _water;
        readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        readonly Dictionary<long, List<int>> _line = new Dictionary<long, List<int>>();
        readonly List<RoamBox> _solids = new List<RoamBox>();
        readonly List<float> _px = new List<float>(), _pz = new List<float>();

        public IReadOnlyList<RoamBox> Solids => _solids;
        public float MinX => _minX; public float MaxX => _maxX; public float MinZ => _minZ; public float MaxZ => _maxZ;

        /// <param name="roadLine">The whole road the lines run on, as points at most a few metres apart.</param>
        public RoamWorld(float minX, float maxX, float minZ, float maxZ, IReadOnlyList<(float X, float Z)> roadLine, Func<float, float, bool> water = null)
        {
            _minX = minX; _maxX = maxX; _minZ = minZ; _maxZ = maxZ; _water = water;
            if (roadLine == null) return;
            for (int i = 0; i < roadLine.Count; i++)
            {
                var a = roadLine[i];
                var b = roadLine[Math.Min(roadLine.Count - 1, i + 1)];
                float len = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                int steps = Math.Max(1, (int)Math.Ceiling(len / 2f));
                for (int k = 0; k < steps; k++) AddLinePoint(a.X + (b.X - a.X) * k / steps, a.Z + (b.Z - a.Z) * k / steps);
            }
        }

        void AddLinePoint(float x, float z)
        {
            long key = Key(Index(x), Index(z));
            if (!_line.TryGetValue(key, out var list)) _line[key] = list = new List<int>();
            list.Add(_px.Count); _px.Add(x); _pz.Add(z);
        }

        static int Index(float v) => (int)Math.Floor(v / Cell);
        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>Is the road line within this distance (at most one grid cell).</summary>
        public bool NearRoad(float x, float z, float within)
        {
            int cx = Index(x), cz = Index(z);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cz - 1; j <= cz + 1; j++)
                    if (_line.TryGetValue(Key(i, j), out var list))
                        foreach (int p in list)
                            if ((_px[p] - x) * (_px[p] - x) + (_pz[p] - z) * (_pz[p] - z) <= within * within) return true;
            return false;
        }

        /// <summary>Adds a solid unless it reaches into the road line: the route must always stay drivable.</summary>
        public bool Add(in RoamBox box)
        {
            if (!(box.HalfWidth > 0f) || !(box.HalfLength > 0f) || float.IsNaN(box.X + box.Z + box.Yaw)) return false;
            float r = box.Radius + ClearM;
            for (int i = Index(box.X - r); i <= Index(box.X + r); i++)
                for (int j = Index(box.Z - r); j <= Index(box.Z + r); j++)
                    if (_line.TryGetValue(Key(i, j), out var line))
                        foreach (int p in line) if (box.Distance(_px[p], _pz[p]) < ClearM) return false;
            int id = _solids.Count; _solids.Add(box);
            r = box.Radius;
            for (int i = Index(box.X - r); i <= Index(box.X + r); i++)
                for (int j = Index(box.Z - r); j <= Index(box.Z + r); j++)
                {
                    if (!_cells.TryGetValue(Key(i, j), out var list)) _cells[Key(i, j)] = list = new List<int>();
                    list.Add(id);
                }
            return true;
        }

        /// <summary>The first solid added that has this point inside it. Only the point's grid cell is looked at: a city has
        /// thousands of solids, and callers ask for many points every physics step.</summary>
        public bool SolidAt(float x, float z, out RoamBox solid)
        {
            if (_cells.TryGetValue(Key(Index(x), Index(z)), out var list))
                foreach (int id in list)
                {
                    var s = _solids[id];
                    float dx = x - s.X, dz = z - s.Z;
                    if (Math.Abs(dx * s.Cos - dz * s.Sin) < s.HalfWidth && Math.Abs(dx * s.Sin + dz * s.Cos) < s.HalfLength) { solid = s; return true; }
                }
            solid = default;
            return false;
        }

        /// <summary>A point a bus may stand on, solids apart.</summary>
        public bool Ground(float x, float z)
        {
            if (!(x >= _minX && x <= _maxX && z >= _minZ && z <= _maxZ)) return NearRoad(x, z, StripM);
            return _water == null || !_water(x, z) || NearRoad(x, z, ClearM);
        }

        /// <summary>May a bus stand like this: no solid overlapped, every part of its outline on drivable ground.</summary>
        public bool Free(in RoamBox bus)
        {
            float r = bus.Radius;
            for (int i = Index(bus.X - r); i <= Index(bus.X + r); i++)
                for (int j = Index(bus.Z - r); j <= Index(bus.Z + r); j++)
                    if (_cells.TryGetValue(Key(i, j), out var list))
                        foreach (int id in list) if (bus.Overlaps(_solids[id])) return false;
            int along = Math.Max(1, (int)Math.Ceiling(bus.HalfLength / 1f));
            for (int k = -along; k <= along; k++)
                for (int side = -1; side <= 1; side += 1)
                {
                    bus.Point(side * bus.HalfWidth, bus.HalfLength * k / along, out float x, out float z);
                    if (!Ground(x, z)) return false;
                }
            return true;
        }
    }
}
