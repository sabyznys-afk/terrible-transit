using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew
{
    /// <summary>
    /// Walking and collision of the crew inside one bus, computed in bus-local coordinates (DR-0004). A crew member is a circle of
    /// crewRadius; walls, furniture and seats are rectangles. Immutable after construction; <see cref="Step"/> depends only on its
    /// arguments and allocates nothing.
    /// </summary>
    public sealed class CrewWorld
    {
        /// <summary>Overlap below this is rounding noise.</summary>
        public const float Tolerance = 1e-4f;
        const float Skin = 1e-5f, Cell = 0.05f, Far = float.PositiveInfinity;

        struct Rect
        {
            public readonly float X0, X1, Z0, Z1;
            public Rect(float x0, float x1, float z0, float z1) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; }
        }

        public CrewLayout Layout { get; }
        public CrewTuning Tuning { get; }
        public float Radius { get; }

        readonly Rect[] _cabin, _roof, _leaves;
        readonly float[] _stationX, _stationZ;
        readonly CrewLevel[] _stationLevel;
        readonly bool[] _hasStation;

        // Grid shared with the path finder: cells where a crew circle touches no fixed geometry (doors are checked per query).
        internal readonly int Columns, Rows;
        internal readonly float GridX, GridZ;
        internal readonly bool[][] Free = new bool[2][];

        public CrewWorld(CrewLayout layout, CrewTuning tuning = null)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            Tuning = tuning ?? new CrewTuning();
            Radius = layout.crewRadius;
            if (!(Radius > 0f) || layout.doors.Length > 31) throw new ArgumentException("bad layout");

            float hw = layout.halfWidth, hl = layout.halfLength, t = Tuning.WallThickness, kerb = hw + t + Tuning.KerbDepth;

            var cabin = new List<Rect>
            {
                new Rect(-Far, -hw, -Far, Far),            // left wall
                new Rect(-Far, hw + t, -Far, -hl),         // rear wall
                new Rect(-Far, hw + t, hl, Far),           // front wall
                new Rect(kerb, Far, -Far, Far)             // outer edge of the kerb
            };
            // Right wall between the door gaps, and everything outside it that is not kerb in front of a door.
            var doors = (CrewLayout.Door[])layout.doors.Clone();
            Array.Sort(doors, (a, b) => a.z.CompareTo(b.z));
            float wallFrom = -hl, padFrom = -Far;
            foreach (var d in doors)
            {
                cabin.Add(new Rect(hw, hw + t, wallFrom, d.z - d.width / 2f));
                wallFrom = d.z + d.width / 2f;
                float padStart = d.z - d.width / 2f - Tuning.KerbMargin;
                if (padStart > padFrom) cabin.Add(new Rect(hw + t, Far, padFrom, padStart));
                padFrom = Math.Max(padFrom, d.z + d.width / 2f + Tuning.KerbMargin);
            }
            cabin.Add(new Rect(hw, hw + t, wallFrom, hl));
            cabin.Add(new Rect(hw + t, Far, padFrom, Far));
            AddSolids(cabin, layout.solids, layout.floorY);
            foreach (var s in layout.seats)
                cabin.Add(new Rect(s.x - layout.seatWidth / 2f, s.x + layout.seatWidth / 2f, s.z - layout.seatLength / 2f, s.z + layout.seatLength / 2f));
            _cabin = cabin.ToArray();

            var w = layout.roofWalk;
            var roof = new List<Rect>
            {
                new Rect(-Far, w.x0, -Far, Far), new Rect(w.x1, Far, -Far, Far),
                new Rect(-Far, Far, -Far, w.z0), new Rect(-Far, Far, w.z1, Far)
            };
            AddSolids(roof, layout.roofSolids, layout.roofY);
            _roof = roof.ToArray();

            _leaves = new Rect[layout.doors.Length];
            for (int i = 0; i < _leaves.Length; i++)
            {
                var d = layout.doors[i];
                _leaves[i] = new Rect(hw, hw + t, d.z - d.width / 2f, d.z + d.width / 2f);
            }

            int stationCount = Enum.GetValues(typeof(StationId)).Length;
            _stationX = new float[stationCount]; _stationZ = new float[stationCount];
            _stationLevel = new CrewLevel[stationCount]; _hasStation = new bool[stationCount];
            foreach (var s in layout.stations)
            {
                int i = (int)(StationId)Enum.Parse(typeof(StationId), s.id);
                _stationX[i] = s.x; _stationZ[i] = s.z; _hasStation[i] = true;
                _stationLevel[i] = s.y < (layout.floorY + layout.roofY) / 2f ? CrewLevel.Cabin : CrewLevel.Roof;
            }

            float zMin = -hl, zMax = hl;
            foreach (var d in layout.doors)
            {
                zMin = Math.Min(zMin, d.z - d.width / 2f - Tuning.KerbMargin);
                zMax = Math.Max(zMax, d.z + d.width / 2f + Tuning.KerbMargin);
            }
            GridX = -hw; GridZ = zMin;
            Columns = (int)Math.Ceiling((kerb + hw) / Cell) + 1;
            Rows = (int)Math.Ceiling((zMax - zMin) / Cell) + 1;
            for (int level = 0; level < 2; level++)
            {
                Free[level] = new bool[Columns * Rows];
                for (int i = 0; i < Free[level].Length; i++)
                    Free[level][i] = ClearOfFixed((CrewLevel)level, CellX(i), CellZ(i));
            }
        }

        void AddSolids(List<Rect> into, CrewLayout.Solid[] solids, float floor)
        {
            foreach (var s in solids)
                if (s.y - s.h / 2f < floor + Layout.crewHeight - Tolerance && s.y + s.h / 2f > floor + Tolerance)
                    into.Add(new Rect(s.x - s.w / 2f, s.x + s.w / 2f, s.z - s.l / 2f, s.z + s.l / 2f));
        }

        internal float CellSize => Cell;
        internal float CellX(int i) => GridX + (i % Columns) * Cell;
        internal float CellZ(int i) => GridZ + (i / Columns) * Cell;

        // ---- queries ----

        /// <summary>Height of the feet in bus-local y: cabin floor, roof deck, or the ground (0) outside.</summary>
        public float FeetY(in CrewState s)
        {
            if (s.Level == CrewLevel.Roof) return Layout.roofY;
            if (IsOutside(s)) return 0f;
            return Layout.stepWell == null ? Layout.floorY : CabinFeetY(s.X, s.Z);   // no step well: exactly the old flat answer
        }

        /// <summary>
        /// Feet height in the cabin of a bus with a step well: the floor, lowered into stairs inside each door zone. The stairs run from the
        /// ground at the outer wall face (x = halfWidth + WallThickness/2) inward over StepWell.run, and fade out sideways over one crew radius
        /// beyond the door width. Continuous in x and z; outside the bus the feet are on the ground (0).
        /// </summary>
        public float CabinFeetY(float x, float z)
        {
            var well = Layout.stepWell;
            if (well == null) return Layout.floorY;
            float outer = Layout.halfWidth + Tuning.WallThickness / 2f;
            if (x >= outer) return 0f;
            float along = Clamp((outer - x) / well.run, 0f, 1f);
            if (along >= 1f) return Layout.floorY;
            float near = float.MaxValue;
            for (int i = 0; i < Layout.doors.Length; i++)
                near = Math.Min(near, Math.Abs(z - Layout.doors[i].z) - Layout.doors[i].width / 2f);
            float inZone = 1f - Clamp(near / Math.Max(Radius, Tolerance), 0f, 1f);
            if (inZone <= 0f) return Layout.floorY;
            float stairs = StairFraction(along, well.risers);
            return Layout.floorY * (1f + (stairs - 1f) * inZone);
        }

        /// <summary>
        /// Height fraction (0 ground .. 1 floor) at fraction u (0 outer edge .. 1 inner edge) of a stair with the given number of risers:
        /// each step is a flat tread followed by a short rise, so it is continuous and non-decreasing and ends exactly at 1.
        /// </summary>
        public static float StairFraction(float u, int risers)
        {
            if (risers < 1) return 1f;
            u = Clamp(u, 0f, 1f);
            if (u >= 1f) return 1f;
            float scaled = u * risers, step = MathF.Floor(scaled), within = scaled - step;
            const float flat = 0.4f;    // share of each step that is level tread
            float rise = within <= flat ? 0f : (within - flat) / (1f - flat);
            return (step + rise) / risers;
        }

        public bool IsOutside(in CrewState s) => s.Level == CrewLevel.Cabin && s.X > Layout.halfWidth + Tuning.WallThickness / 2f;

        bool Within(in CrewState s, CrewLevel level, float x, float z, float reach)
        {
            float dx = s.X - x, dz = s.Z - z;
            return s.Active && s.Level == level && !IsOutside(s) && dx * dx + dz * dz <= (reach + Tolerance) * (reach + Tolerance);
        }

        /// <summary>The distance rule for stations: within zoneRadius of the stand point, on the same level, inside the bus.</summary>
        public bool CanUseStation(in CrewState s, StationId station)
        {
            int i = (int)station;
            return i >= 0 && i < _hasStation.Length && _hasStation[i] && Within(s, _stationLevel[i], _stationX[i], _stationZ[i], Layout.zoneRadius);
        }

        /// <summary>The luggage rack work spot on the roof.</summary>
        public bool CanUseRoofWork(in CrewState s) => Within(s, CrewLevel.Roof, Layout.roofWork.x, Layout.roofWork.z, Layout.zoneRadius);

        /// <summary>Close enough to the ladder or hatch to change level.</summary>
        public bool CanClimb(in CrewState s) => Within(s, s.Level, Layout.hatch.x, Layout.hatch.z, Layout.zoneRadius);

        public bool TryGetStationStand(StationId station, out CrewLevel level, out float x, out float z)
        {
            int i = (int)station;
            bool ok = i >= 0 && i < _hasStation.Length && _hasStation[i];
            level = ok ? _stationLevel[i] : CrewLevel.Cabin; x = ok ? _stationX[i] : 0f; z = ok ? _stationZ[i] : 0f;
            return ok;
        }

        /// <summary>True when a crew circle here touches no wall, furniture, seat or door that is not passable.</summary>
        public bool IsWalkable(CrewLevel level, float x, float z, in CrewDoors doors)
        {
            if (!Finite(x) || !Finite(z) || !ClearOfFixed(level, x, z)) return false;
            return level != CrewLevel.Cabin || ClearOfDoors(x, z, doors);
        }

        bool ClearOfFixed(CrewLevel level, float x, float z)
        {
            var rects = level == CrewLevel.Roof ? _roof : _cabin;
            for (int i = 0; i < rects.Length; i++)
                if (Touches(rects[i], x, z)) return false;
            return true;
        }

        internal bool ClearOfDoors(float x, float z, in CrewDoors doors)
        {
            for (int i = 0; i < _leaves.Length; i++)
                if (!doors.Passable(i) && Touches(_leaves[i], x, z)) return false;
            return true;
        }

        bool Touches(in Rect r, float x, float z)
        {
            float dx = x - Clamp(x, r.X0, r.X1), dz = z - Clamp(z, r.Z0, r.Z1), min = Radius - Tolerance;
            return dx * dx + dz * dz < min * min;
        }

        internal bool ClearOfCrew(CrewState[] crew, int count, int self, CrewLevel level, float x, float z)
        {
            float min = 2f * Radius - Tolerance;
            for (int j = 0; j < count; j++)
            {
                if (j == self || !crew[j].Active || crew[j].Level != level || crew[j].Squeezing) continue;
                float dx = x - crew[j].X, dz = z - crew[j].Z;
                if (dx * dx + dz * dz < min * min) return false;
            }
            return true;
        }

        // ---- simulation ----

        /// <summary>Activates slot <paramref name="index"/> at the free point nearest to (x, z) inside the bus. False if there is no room.</summary>
        public bool Spawn(CrewState[] crew, int count, int index, CrewLevel level, float x, float z)
        {
            crew[index] = new CrewState { Active = true, Level = level == CrewLevel.Roof ? CrewLevel.Roof : CrewLevel.Cabin, X = x, Z = z };
            if (Recover(crew, count, index)) { crew[index].Events = CrewEvents.None; return true; }
            crew[index].Active = false;
            return false;
        }

        /// <summary>
        /// Advances all active crew. busAccelX/Z is the bus's own acceleration in bus-local axes (braking has negative z);
        /// people are pushed the opposite way. inputs[i] belongs to crew[i]. Lower indices move first.
        /// </summary>
        public void Step(CrewState[] crew, CrewInput[] inputs, int count, float dt, float busAccelX, float busAccelZ, in CrewDoors doors)
        {
            if (crew == null) throw new ArgumentNullException(nameof(crew));
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (count < 0 || count > crew.Length || count > inputs.Length) throw new ArgumentOutOfRangeException(nameof(count));

            for (int i = 0; i < count; i++) crew[i].Events = CrewEvents.None;
            for (int i = 0; i < count; i++) if (crew[i].Active) Validate(crew, count, i, doors);

            for (int i = 0; i < count; i++)
            {
                if (!crew[i].Active) continue;
                bool pressed = inputs[i].Climb && !crew[i].ClimbHeld;
                crew[i].ClimbHeld = inputs[i].Climb;
                if (pressed) Climb(crew, count, i);
            }

            if (!(dt > 0f)) return;
            dt = Math.Min(dt, Tuning.MaxDt);

            float ax = Finite(busAccelX) ? busAccelX : 0f, az = Finite(busAccelZ) ? busAccelZ : 0f;
            ax = Clamp(ax, -Tuning.MaxBusAcceleration, Tuning.MaxBusAcceleration);
            az = Clamp(az, -Tuning.MaxBusAcceleration, Tuning.MaxBusAcceleration);
            float magnitude = MathF.Sqrt(ax * ax + az * az), forceX = 0f, forceZ = 0f;
            if (magnitude > Tuning.StumbleThreshold)
            {
                float scale = -(magnitude - Tuning.StumbleThreshold) * Tuning.StumbleGain / magnitude;
                forceX = ax * scale; forceZ = az * scale;
            }

            // Sub-steps of at most a quarter radius, so nothing can be jumped over.
            int steps = Math.Max(1, (int)MathF.Ceiling((Tuning.WalkSpeed + Tuning.MaxPushSpeed) * dt / (Radius * 0.25f)));
            float h = dt / steps, keep = MathF.Exp(-Tuning.StumbleDamping * h);
            for (int step = 0; step < steps; step++)
                for (int i = 0; i < count; i++)
                    if (crew[i].Active) Advance(crew, count, i, inputs[i], h, forceX, forceZ, keep, doors);
        }

        void Advance(CrewState[] crew, int count, int i, in CrewInput input, float h, float forceX, float forceZ, float keep, in CrewDoors doors)
        {
            ref var s = ref crew[i];

            float px = 0f, pz = 0f;
            if (!s.Braced)
            {
                bool outside = IsOutside(s);       // the kerb does not accelerate
                px = (s.PushX + (outside ? 0f : forceX * h)) * keep;
                pz = (s.PushZ + (outside ? 0f : forceZ * h)) * keep;
                float speed = MathF.Sqrt(px * px + pz * pz);
                if (speed > Tuning.MaxPushSpeed) { px *= Tuning.MaxPushSpeed / speed; pz *= Tuning.MaxPushSpeed / speed; }
                else if (speed < 0.01f && forceX == 0f && forceZ == 0f) { px = 0f; pz = 0f; }
            }
            s.PushX = px; s.PushZ = pz;

            float mx = Finite(input.MoveX) ? Clamp(input.MoveX, -1f, 1f) : 0f, mz = Finite(input.MoveZ) ? Clamp(input.MoveZ, -1f, 1f) : 0f;
            float length = MathF.Sqrt(mx * mx + mz * mz);
            if (length > 1f) { mx /= length; mz /= length; }
            float walk = Tuning.WalkSpeed;
            if (px * px + pz * pz > Tuning.StumblingSpeed * Tuning.StumblingSpeed) walk *= Tuning.StumblingControl;

            float dx = (mx * walk + px) * h, dz = (mz * walk + pz) * h;
            if (dx == 0f && dz == 0f) return;

            float fromX = s.X, fromZ = s.Z;
            // Slide along obstacles; if the combined move cannot be resolved, try each axis alone, else stay.
            if (!TryMove(crew, count, i, dx, dz, doors) && !TryMove(crew, count, i, dx, 0f, doors)) TryMove(crew, count, i, 0f, dz, doors);

            // Whatever stopped the body also stops the stumble in that direction.
            if (s.PushX != 0f && (s.X - fromX) * s.PushX <= 0f && dx * s.PushX > 0f) s.PushX = 0f;
            if (s.PushZ != 0f && (s.Z - fromZ) * s.PushZ <= 0f && dz * s.PushZ > 0f) s.PushZ = 0f;
        }

        bool TryMove(CrewState[] crew, int count, int self, float dx, float dz, in CrewDoors doors)
        {
            if (dx == 0f && dz == 0f) return false;
            var level = crew[self].Level;
            float x = crew[self].X + dx, z = crew[self].Z + dz;
            var rects = level == CrewLevel.Roof ? _roof : _cabin;
            for (int iteration = 0; iteration < 8; iteration++)
            {
                bool pushed = false;
                for (int i = 0; i < rects.Length; i++) pushed |= PushOut(rects[i], ref x, ref z);
                if (level == CrewLevel.Cabin)
                    for (int i = 0; i < _leaves.Length; i++)
                        if (!doors.Passable(i)) pushed |= PushOut(_leaves[i], ref x, ref z);
                for (int j = 0; j < count && !crew[self].Squeezing; j++)
                {
                    if (j == self || !crew[j].Active || crew[j].Level != level || crew[j].Squeezing) continue;
                    float ox = x - crew[j].X, oz = z - crew[j].Z, d2 = ox * ox + oz * oz, min = 2f * Radius;
                    if (d2 >= (min - Tolerance / 2f) * (min - Tolerance / 2f) || d2 < 1e-8f) continue;
                    float scale = (min + Skin) / MathF.Sqrt(d2);
                    x = crew[j].X + ox * scale; z = crew[j].Z + oz * scale; pushed = true;
                }
                if (!pushed) break;
            }
            if (!IsWalkable(level, x, z, doors) || (!crew[self].Squeezing && !ClearOfCrew(crew, count, self, level, x, z))) return false;
            float movedX = x - crew[self].X, movedZ = z - crew[self].Z;
            if (movedX * movedX + movedZ * movedZ > 4f * (dx * dx + dz * dz) + 1e-6f) return false;   // never jump
            crew[self].X = x; crew[self].Z = z;
            return true;
        }

        bool PushOut(in Rect r, ref float x, ref float z)
        {
            float cx = Clamp(x, r.X0, r.X1), cz = Clamp(z, r.Z0, r.Z1), dx = x - cx, dz = z - cz, d2 = dx * dx + dz * dz;
            if (d2 >= (Radius - Tolerance / 2f) * (Radius - Tolerance / 2f)) return false;
            if (d2 > 1e-10f)
            {
                float scale = (Radius + Skin) / MathF.Sqrt(d2);
                x = cx + dx * scale; z = cz + dz * scale;
                return true;
            }
            float left = x - r.X0, right = r.X1 - x, back = z - r.Z0, front = r.Z1 - z, best = Math.Min(Math.Min(left, right), Math.Min(back, front));
            if (best == left) x = r.X0 - Radius - Skin;
            else if (best == right) x = r.X1 + Radius + Skin;
            else if (best == back) z = r.Z0 - Radius - Skin;
            else z = r.Z1 + Radius + Skin;
            return true;
        }

        void Climb(CrewState[] crew, int count, int i)
        {
            if (!CanClimb(crew[i])) return;
            var to = crew[i].Level == CrewLevel.Cabin ? CrewLevel.Roof : CrewLevel.Cabin;
            if (!FindLanding(crew, count, i, to, out float x, out float z)) { crew[i].Events |= CrewEvents.ClimbBlocked; return; }
            crew[i].Level = to; crew[i].X = x; crew[i].Z = z; crew[i].PushX = 0f; crew[i].PushZ = 0f;
            crew[i].Events |= to == CrewLevel.Roof ? CrewEvents.ClimbedUp : CrewEvents.ClimbedDown;
        }

        // Straight through the hatch, or the nearest free spot beside it when somebody stands there.
        bool FindLanding(CrewState[] crew, int count, int self, CrewLevel level, out float x, out float z)
        {
            float hx = Layout.hatch.x, hz = Layout.hatch.z, reach = 2f * Radius + 0.1f, best = reach * reach;
            x = hx; z = hz;
            if (ClearOfFixed(level, hx, hz) && ClearOfCrew(crew, count, self, level, hx, hz)) return true;
            bool found = false;
            var free = Free[(int)level];
            for (int c = 0; c < free.Length; c++)
            {
                if (!free[c]) continue;
                float cx = CellX(c), cz = CellZ(c), d2 = (cx - hx) * (cx - hx) + (cz - hz) * (cz - hz);
                if (d2 > best || cx > Layout.halfWidth - Radius || !ClearOfCrew(crew, count, self, level, cx, cz)) continue;
                best = d2; x = cx; z = cz; found = true;
            }
            return found;
        }

        // Repairs a state that must not exist: bad numbers, inside geometry or a closed door, overlapping, or outside a moving bus.
        void Validate(CrewState[] crew, int count, int i, in CrewDoors doors)
        {
            ref var s = ref crew[i];
            bool badLevel = s.Level != CrewLevel.Cabin && s.Level != CrewLevel.Roof;
            if (badLevel) s.Level = CrewLevel.Cabin;
            if (!Finite(s.PushX) || !Finite(s.PushZ)) { s.PushX = 0f; s.PushZ = 0f; }

            bool valid = !badLevel && IsWalkable(s.Level, s.X, s.Z, doors) && (s.Level == CrewLevel.Roof || doors.BusStopped || s.X <= Layout.halfWidth);
            // Of an overlapping pair only the higher index moves.
            if (valid && (s.Squeezing || ClearOfCrew(crew, i, -1, s.Level, s.X, s.Z))) return;

            // A door that shuts on somebody while the bus stands pushes them to the side their body is mostly on.
            if (!valid && !badLevel && s.Level == CrewLevel.Cabin && doors.BusStopped && Finite(s.X) && Finite(s.Z)
                && ClearOfFixed(s.Level, s.X, s.Z) && !ClearOfDoors(s.X, s.Z, doors))
            {
                float t = Tuning.WallThickness;
                float x = s.X <= Layout.halfWidth + t / 2f ? Layout.halfWidth - Radius : Layout.halfWidth + t + Radius;
                if (IsWalkable(s.Level, x, s.Z, doors) && ClearOfCrew(crew, count, i, s.Level, x, s.Z))
                {
                    s.X = x; s.PushX = 0f; s.Events |= CrewEvents.Recovered;
                    return;
                }
            }
            Recover(crew, count, i);
        }

        // Nearest free point inside the bus on the same level.
        bool Recover(CrewState[] crew, int count, int i)
        {
            ref var s = ref crew[i];
            var level = s.Level;
            float inside = Layout.halfWidth - Radius;
            float fromX = Finite(s.X) ? s.X : Layout.hatch.x, fromZ = Finite(s.Z) ? s.Z : Layout.hatch.z;
            float x = Math.Min(fromX, inside), z = fromZ;
            if (!ClearOfFixed(level, x, z) || !ClearOfCrew(crew, count, i, level, x, z))
            {
                float best = float.MaxValue;
                var free = Free[(int)level];
                for (int c = 0; c < free.Length; c++)
                {
                    if (!free[c]) continue;
                    float cx = CellX(c), cz = CellZ(c), d2 = (cx - fromX) * (cx - fromX) + (cz - fromZ) * (cz - fromZ);
                    // A state billions of metres away makes every d2 equal; any free cell will do then.
                    if ((d2 >= best && best != float.MaxValue) || cx > inside + Tolerance || !ClearOfCrew(crew, count, i, level, cx, cz)) continue;
                    best = Math.Min(d2, 1e30f); x = cx; z = cz;
                }
                if (best == float.MaxValue) return false;
            }
            s.X = x; s.Z = z; s.PushX = 0f; s.PushZ = 0f; s.Events |= CrewEvents.Recovered;
            return true;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
