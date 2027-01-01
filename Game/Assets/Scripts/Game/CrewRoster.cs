using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;

namespace TerribleTransit.Game
{
    /// <summary>One crew member as a screen needs to know them (bus-local).</summary>
    public struct CrewSight
    {
        public ulong Player; public CrewLevel Level; public float X, Z, Yaw; public bool Moving;
    }

    /// <summary>
    /// Host and offline: which player is which body in the CrewWorld, what each wants to do, and the walk to a station that a
    /// number key starts. Station rules stay in DemoGame; this only reports who has arrived.
    /// </summary>
    public sealed class CrewRoster
    {
        /// <summary>Slower than this and a pushing body counts as standing still (no walk cycle).</summary>
        public const float MinWalkMetresPerSecond = 0.15f;
        public const int Size = 8;
        const float StuckSeconds = 0.8f;
        const int MaxReplans = 8;
        /// <summary>Where somebody without a station appears: the aisle just behind the front door.</summary>
        public const float SpawnX = 0.1f, SpawnZ = 4.0f;

        sealed class Member
        {
            public ulong Player; public CrewInput Wish; public float Yaw, PrevX, PrevZ;
            public StationId? Goal; public CrewPathFollower Follower; public readonly List<CrewWaypoint> Path = new List<CrewWaypoint>();
            public float Stuck, LastX, LastZ, Leaning; public int Replans; public bool Moving;
        }

        public readonly CrewWorld World;
        /// <summary>Standing passengers in the cabin (bus-local), refreshed by the game before <see cref="Step"/>: see <see cref="CrowdBump"/>.</summary>
        public readonly List<(float x, float z)> Riders = new List<(float x, float z)>();
        readonly CrewPathfinder _paths;
        readonly Member[] _members = new Member[Size];
        readonly CrewState[] _state = new CrewState[Size];
        readonly CrewInput[] _inputs = new CrewInput[Size];

        public CrewRoster(CrewWorld world)
        {
            World = world; _paths = new CrewPathfinder(world);
            for (int i = 0; i < Size; i++) _members[i] = new Member();
        }

        int Index(PlayerId player)
        {
            if (!player.IsNone) for (int i = 0; i < Size; i++) if (_members[i].Player == player.Value) return i;
            return -1;
        }

        public bool Has(PlayerId player) => Index(player) >= 0;

        /// <summary>Somebody of the crew is on the pavement (DR-0024).</summary>
        public bool AnyOutside
        {
            get { for (int i = 0; i < Size; i++) if (_members[i].Player != 0 && World.IsOutside(_state[i])) return true; return false; }
        }
        /// <summary>Everybody aboard, in slot order.</summary>
        /// <summary>How many players there are, without making the list.</summary>
        public int PlayerCount { get { int n = 0; for (int i = 0; i < Size; i++) if (_members[i].Player != 0) n++; return n; } }
        public List<PlayerId> Players() { var l = new List<PlayerId>(); for (int i = 0; i < Size; i++) if (_members[i].Player != 0) l.Add(new PlayerId(_members[i].Player)); return l; }
        public bool TryGet(PlayerId player, out CrewState state) { int i = Index(player); state = i < 0 ? default : _state[i]; return i >= 0; }
        /// <summary>The station this player is walking to.</summary>
        public StationId? GoalOf(PlayerId player) { int i = Index(player); return i < 0 ? null : _members[i].Goal; }

        public bool Add(PlayerId player)
        {
            if (player.IsNone || Has(player)) return false;
            for (int i = 0; i < Size; i++)
            {
                if (_members[i].Player != 0) continue;
                if (!World.Spawn(_state, Size, i, CrewLevel.Cabin, SpawnX, SpawnZ)) return false;
                var m = _members[i]; m.Player = player.Value; m.Wish = default; m.Goal = null; m.Yaw = 0f; m.Moving = false;
                return true;
            }
            return false;
        }

        public void Remove(PlayerId player)
        {
            int i = Index(player);
            if (i < 0) return;
            _members[i].Player = 0; _members[i].Goal = null; _state[i] = default;
        }

        /// <summary>Put a player at a station's stand point at once (lobby assignment at the start of a shift).</summary>
        public void Place(PlayerId player, StationId station)
        {
            Add(player);
            int i = Index(player);
            if (i < 0 || !World.TryGetStationStand(station, out var level, out float x, out float z)) return;
            World.Spawn(_state, Size, i, level, x, z);
            _members[i].Goal = null; _members[i].Yaw = 0f;
        }

        /// <summary>Stands a player on the pavement beside the front door, the n-th one a step further back.</summary>
        public void PlaceOutside(PlayerId player, int n)
        {
            int i = Index(player);
            if (i < 0) return;
            var layout = World.Layout;
            float x = layout.halfWidth + World.Tuning.WallThickness + World.Tuning.KerbDepth * 0.5f, door = 0f;
            foreach (var d in layout.doors) if (d.z > door) door = d.z;
            _state[i] = new CrewState { Active = true, Level = CrewLevel.Cabin, X = x, Z = door - 0.75f * n };
            _members[i].Goal = null; _members[i].Yaw = -90f;
            _members[i].PrevX = _state[i].X; _members[i].PrevZ = _state[i].Z;
        }

        /// <summary>Set what the player's controls say. Moving by hand cancels a walk that was under way.</summary>
        public void Wish(PlayerId player, CrewInput input)
        {
            int i = Index(player);
            if (i < 0) return;
            _members[i].Wish = input;
            if (input.MoveX != 0f || input.MoveZ != 0f || input.Climb) _members[i].Goal = null;      // by hand there is no squeezing past
        }

        public void CancelWalk(PlayerId player) { int i = Index(player); if (i >= 0) _members[i].Goal = null; }

        /// <summary>Start walking to a station. False when there is no way there.</summary>
        public bool WalkTo(PlayerId player, StationId station, in CrewDoors doors)
        {
            int i = Index(player);
            if (i < 0) return false;
            var m = _members[i];
            if (!_paths.TryFindStationPath(_state, Size, i, station, doors, false, m.Path)) { m.Goal = null; return false; }
            m.Goal = station; m.Follower = default; m.Stuck = 0f; m.Replans = 0; m.LastX = _state[i].X; m.LastZ = _state[i].Z;
            return true;
        }

        /// <summary>
        /// Advance everybody. A player in <paramref name="atStation"/> holds on there (the bus does not push them) until they steer away.
        /// Players whose walk ends this step are added to <paramref name="arrived"/>.
        /// </summary>
        public void Step(float dt, float accelX, float accelZ, in CrewDoors doors, System.Func<PlayerId, StationId?> atStation, List<(PlayerId, StationId)> arrived)
        {
            for (int i = 0; i < Size; i++)
            {
                var m = _members[i];
                _inputs[i] = default;
                if (m.Player == 0) continue;
                var station = atStation(new PlayerId(m.Player));
                bool steering = m.Wish.MoveX != 0f || m.Wish.MoveZ != 0f;
                _inputs[i] = m.Wish;
                if (m.Goal.HasValue)
                {
                    bool more = m.Follower.TryGetInput(World, _state[i], m.Path, dt, out var input);
                    if (more) _inputs[i] = input;
                    else
                    {
                        if (World.CanUseStation(_state[i], m.Goal.Value)) arrived.Add((new PlayerId(m.Player), m.Goal.Value));
                        m.Goal = null;
                    }
                }
                _state[i].Braced = station.HasValue && !steering && !m.Goal.HasValue;
                if (_state[i].Level == CrewLevel.Cabin && !World.IsOutside(_state[i]))
                    CrowdBump.Filter(ref _inputs[i].MoveX, ref _inputs[i].MoveZ, _state[i].X, _state[i].Z, Riders, ref m.Leaning, dt);
                // somebody who squeezed past keeps doing so until they stand clear of everyone
                if (_state[i].Squeezing && !m.Goal.HasValue && !Overlapping(i)) _state[i].Squeezing = false;
            }

            for (int i = 0; i < Size; i++) { _members[i].PrevX = _state[i].X; _members[i].PrevZ = _state[i].Z; }
            World.Step(_state, _inputs, Size, dt, accelX, accelZ, doors);

            for (int i = 0; i < Size; i++)
            {
                var m = _members[i];
                if (m.Player == 0) continue;
                float mx = _inputs[i].MoveX, mz = _inputs[i].MoveZ;
                // the walk cycle and the facing follow what the body actually did, so pushing against a wall does not skate on the spot
                float dx = _state[i].X - m.PrevX, dz = _state[i].Z - m.PrevZ;
                m.Moving = (mx != 0f || mz != 0f) && (dx * dx + dz * dz) > MinWalkMetresPerSecond * MinWalkMetresPerSecond * dt * dt;
                if (m.Moving) m.Yaw = UnityEngine.Mathf.Atan2(mx, mz) * UnityEngine.Mathf.Rad2Deg;
                if (m.Goal.HasValue) Unstick(i, dt, doors);
            }
        }

        bool Overlapping(int i)
        {
            float min = 2f * World.Radius - CrewWorld.Tolerance;
            for (int j = 0; j < Size; j++)
            {
                if (j == i || _members[j].Player == 0 || _state[j].Level != _state[i].Level) continue;
                float dx = _state[i].X - _state[j].X, dz = _state[i].Z - _state[j].Z;
                if (dx * dx + dz * dz < min * min) return true;
            }
            return false;
        }

        // Somebody is in the way: look for a way round them; if there is none, squeeze past rather than stand for ever.
        void Unstick(int i, float dt, in CrewDoors doors)
        {
            var m = _members[i];
            float dx = _state[i].X - m.LastX, dz = _state[i].Z - m.LastZ;
            if (dx * dx + dz * dz > 0.01f || (_state[i].Events & (CrewEvents.ClimbedUp | CrewEvents.ClimbedDown)) != 0)
            {
                m.LastX = _state[i].X; m.LastZ = _state[i].Z; m.Stuck = 0f;
                return;
            }
            m.Stuck += dt;
            if (m.Stuck < StuckSeconds) return;
            m.Stuck = 0f;
            if (World.CanUseStation(_state[i], m.Goal.Value)) { m.Follower = new CrewPathFollower { Index = m.Path.Count }; return; }
            if (++m.Replans > MaxReplans) { m.Goal = null; return; }
            if (m.Replans == 1 && _paths.TryFindStationPath(_state, Size, i, m.Goal.Value, doors, true, m.Path)) { m.Follower = default; return; }
            _state[i].Squeezing = true;
            if (_paths.TryFindStationPath(_state, Size, i, m.Goal.Value, doors, false, m.Path)) m.Follower = default;
        }

        public void Read(List<CrewSight> into)
        {
            into.Clear();
            for (int i = 0; i < Size; i++)
                if (_members[i].Player != 0)
                    into.Add(new CrewSight { Player = _members[i].Player, Level = _state[i].Level, X = _state[i].X, Z = _state[i].Z, Yaw = _members[i].Yaw, Moving = _members[i].Moving });
        }
    }
}
