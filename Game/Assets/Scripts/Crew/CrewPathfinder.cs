using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew
{
    /// <summary>One point of a route. A waypoint on the other level means: climb here.</summary>
    public struct CrewWaypoint
    {
        public CrewLevel Level;
        public float X, Z;
    }

    /// <summary>A* on the 5 cm grid of one <see cref="CrewWorld"/>. Holds scratch memory: use one instance per thread.</summary>
    public sealed class CrewPathfinder
    {
        const float Diagonal = 1.41421356f;

        readonly CrewWorld _world;
        readonly float[] _cost, _heapKey;
        readonly int[] _parent, _mark, _closed, _heap;
        readonly List<int> _cells = new List<int>();
        int _search, _heapCount;

        // current query
        CrewState[] _crew;
        int _crewCount, _self;
        CrewLevel _level;
        CrewDoors _doors;

        public CrewPathfinder(CrewWorld world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            int n = world.Columns * world.Rows;
            _cost = new float[n]; _parent = new int[n]; _mark = new int[n]; _closed = new int[n];
            _heap = new int[n * 8]; _heapKey = new float[n * 8];
        }

        /// <summary>
        /// Route from crew[self] to a station's stand point (or, if that is blocked, to a free point inside its zone).
        /// avoidCrew treats the other crew as standing obstacles. False when there is no way; path is then empty.
        /// </summary>
        public bool TryFindStationPath(CrewState[] crew, int count, int self, StationId station, in CrewDoors doors, bool avoidCrew, List<CrewWaypoint> path)
        {
            path.Clear();
            return _world.TryGetStationStand(station, out var level, out float x, out float z)
                   && TryFindPath(crew, count, self, level, x, z, _world.Layout.zoneRadius, doors, avoidCrew, path);
        }

        /// <summary>Route from crew[self] to a point; goalSlack is how far from the point the route may end if the point itself is blocked.</summary>
        public bool TryFindPath(CrewState[] crew, int count, int self, CrewLevel goalLevel, float goalX, float goalZ, float goalSlack,
            in CrewDoors doors, bool avoidCrew, List<CrewWaypoint> path)
        {
            path.Clear();
            _crew = crew; _crewCount = avoidCrew ? count : 0; _self = self; _doors = doors;
            var start = crew[self];
            float x = start.X, z = start.Z;
            if (start.Level != goalLevel)
            {
                float hx = _world.Layout.hatch.x, hz = _world.Layout.hatch.z;
                if (!Leg(start.Level, x, z, hx, hz, _world.Layout.zoneRadius, path)) { path.Clear(); return false; }
                // The climb itself: the same spot on the other level.
                x = hx; z = hz;
                path.Add(new CrewWaypoint { Level = goalLevel, X = x, Z = z });
            }
            if (!Leg(goalLevel, x, z, goalX, goalZ, goalSlack, path)) { path.Clear(); return false; }
            return true;
        }

        bool Open(float x, float z) =>
            (_level != CrewLevel.Cabin || _world.ClearOfDoors(x, z, _doors)) && _world.ClearOfCrew(_crew, _crewCount, _self, _level, x, z);

        bool OpenCell(int c) => _world.Free[(int)_level][c] && Open(_world.CellX(c), _world.CellZ(c));

        // A straight walk without touching anything, sampled every 2.5 cm.
        bool Straight(float x0, float z0, float x1, float z1)
        {
            float dx = x1 - x0, dz = z1 - z0;
            int n = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dz * dz) / (_world.CellSize / 2f)));
            for (int i = 1; i <= n; i++)
            {
                float x = x0 + dx * i / n, z = z0 + dz * i / n;
                if (!_world.IsWalkable(_level, x, z, _doors) || !_world.ClearOfCrew(_crew, _crewCount, _self, _level, x, z)) return false;
            }
            return true;
        }

        // Nearest open cell that can be walked to straight from the point.
        int Anchor(float x, float z)
        {
            int best = -1;
            float bestD = 0.4f * 0.4f;
            int column = (int)MathF.Round((x - _world.GridX) / _world.CellSize), row = (int)MathF.Round((z - _world.GridZ) / _world.CellSize);
            for (int r = row - 8; r <= row + 8; r++)
                for (int c = column - 8; c <= column + 8; c++)
                {
                    if (c < 0 || r < 0 || c >= _world.Columns || r >= _world.Rows) continue;
                    int i = r * _world.Columns + c;
                    float dx = _world.CellX(i) - x, dz = _world.CellZ(i) - z, d = dx * dx + dz * dz;
                    if (d >= bestD || !OpenCell(i) || !Straight(x, z, _world.CellX(i), _world.CellZ(i))) continue;
                    best = i; bestD = d;
                }
            return best;
        }

        bool Leg(CrewLevel level, float fromX, float fromZ, float goalX, float goalZ, float slack, List<CrewWaypoint> path)
        {
            _level = level;
            bool exact = _world.IsWalkable(level, goalX, goalZ, _doors) && _world.ClearOfCrew(_crew, _crewCount, _self, level, goalX, goalZ);
            int start = Anchor(fromX, fromZ);
            int goal = exact ? Anchor(goalX, goalZ) : -1;
            if (start < 0 || (exact && goal < 0)) return false;

            int columns = _world.Columns;
            _search++;
            _heapCount = 0;
            _mark[start] = _search; _cost[start] = 0f; _parent[start] = -1;
            Push(start, 0f);
            int reached = -1;
            while (_heapCount > 0)
            {
                int at = Pop();
                if (_closed[at] == _search) continue;
                _closed[at] = _search;
                if (exact ? at == goal : Distance(at, goalX, goalZ) <= slack) { reached = at; break; }
                int column = at % columns, row = at / columns;
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int c = column + dc, r = row + dr;
                        if ((dr == 0 && dc == 0) || c < 0 || r < 0 || c >= columns || r >= _world.Rows) continue;
                        int next = r * columns + c;
                        if (_closed[next] == _search || !OpenCell(next)) continue;
                        bool diagonal = dr != 0 && dc != 0;
                        if (diagonal && (!OpenCell(row * columns + c) || !OpenCell(r * columns + column))) continue;
                        float cost = _cost[at] + (diagonal ? Diagonal : 1f);
                        if (_mark[next] == _search && cost >= _cost[next]) continue;
                        _mark[next] = _search; _cost[next] = cost; _parent[next] = at;
                        Push(next, cost + Distance(next, goalX, goalZ) / _world.CellSize);
                    }
            }
            if (reached < 0) return false;

            _cells.Clear();
            for (int c = reached; c >= 0; c = _parent[c]) _cells.Add(c);
            _cells.Reverse();

            // Pull the string: keep only the corners.
            float x = fromX, z = fromZ;
            int index = 0;
            while (index < _cells.Count)
            {
                int far = index;
                for (int j = _cells.Count - 1; j > index; j--)
                    if (Straight(x, z, _world.CellX(_cells[j]), _world.CellZ(_cells[j]))) { far = j; break; }
                x = _world.CellX(_cells[far]); z = _world.CellZ(_cells[far]);
                path.Add(new CrewWaypoint { Level = level, X = x, Z = z });
                index = far + 1;
            }
            if (exact) path.Add(new CrewWaypoint { Level = level, X = goalX, Z = goalZ });
            return true;
        }

        float Distance(int cell, float x, float z)
        {
            float dx = _world.CellX(cell) - x, dz = _world.CellZ(cell) - z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        void Push(int cell, float key)
        {
            int i = _heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (_heapKey[parent] <= key) break;
                _heap[i] = _heap[parent]; _heapKey[i] = _heapKey[parent]; i = parent;
            }
            _heap[i] = cell; _heapKey[i] = key;
        }

        int Pop()
        {
            int top = _heap[0], cell = _heap[--_heapCount];
            float key = _heapKey[_heapCount];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= _heapCount) break;
                if (child + 1 < _heapCount && _heapKey[child + 1] < _heapKey[child]) child++;
                if (_heapKey[child] >= key) break;
                _heap[i] = _heap[child]; _heapKey[i] = _heapKey[child]; i = child;
            }
            _heap[i] = cell; _heapKey[i] = key;
            return top;
        }
    }

    /// <summary>Turns a route into inputs, for a bot or an assist key. Reset Index to 0 for a new route.</summary>
    public struct CrewPathFollower
    {
        public int Index;

        /// <summary>False when the route is finished. Does not replan: the caller does that if the walker makes no progress.</summary>
        public bool TryGetInput(CrewWorld world, in CrewState state, List<CrewWaypoint> path, float dt, out CrewInput input)
        {
            input = default;
            while (Index < path.Count)
            {
                var target = path[Index];
                if (target.Level != state.Level)
                {
                    input.Climb = !state.ClimbHeld;
                    return true;
                }
                float dx = target.X - state.X, dz = target.Z - state.Z, distance = MathF.Sqrt(dx * dx + dz * dz);
                if (distance <= 0.03f) { Index++; continue; }
                float reach = world.Tuning.WalkSpeed * MathF.Max(dt, 1e-4f);
                float scale = Math.Min(1f, distance / reach) / distance;
                input.MoveX = dx * scale; input.MoveZ = dz * scale;
                return true;
            }
            return false;
        }
    }
}
