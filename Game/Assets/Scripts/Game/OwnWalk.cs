using System.Collections.Generic;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A joined player's own body: your steps show at once instead of one round trip later. Only the picture is predicted;
    /// the host still decides. While you steer, the same walking rules run here. When you let go (or the host walks you to a
    /// station) the picture eases onto what the host says, and a large disagreement jumps there. The ladder is not predicted.
    /// All three numbers are PROVISIONAL.
    /// </summary>
    public sealed class OwnWalk
    {
        const float Hold = 0.4f;       // s after letting go before the host's answer is trusted again
        const float Follow = 12f;      // 1/s, how fast the picture eases onto the host's position
        const float MaxError = 1.5f;   // m

        readonly CrewWorld _world;
        readonly CrewState[] _state = new CrewState[CrewRoster.Size];
        readonly CrewInput[] _inputs = new CrewInput[CrewRoster.Size];
        CrewSight _host, _shown; bool _heard; float _sinceSteering = Hold, _leaning;

        public OwnWalk(CrewWorld world) { _world = world; }

        public void Forget() { _heard = false; _sinceSteering = Hold; }

        /// <summary>The host's latest word about this player.</summary>
        public void Heard(in CrewSight host)
        {
            if (!_heard) _shown = host;
            _host = host; _heard = true;
        }

        /// <summary>Replace this player's entry in the list with where they should be drawn.</summary>
        public void Apply(float dt, in CrewInput input, List<CrewSight> crew, in CrewDoors doors, IReadOnlyList<(float x, float z)> riders = null)
        {
            if (!_heard) return;
            int mine = -1;
            for (int i = 0; i < crew.Count; i++) if (crew[i].Player == _host.Player) mine = i;
            if (mine < 0) return;

            bool steering = input.MoveX != 0f || input.MoveZ != 0f;
            _sinceSteering = steering ? 0f : _sinceSteering + dt;
            float error = new Vector2(_shown.X - _host.X, _shown.Z - _host.Z).magnitude;
            if (_shown.Level != _host.Level || error > MaxError) _shown = _host;
            else if (steering) Step(dt, input, crew, mine, doors, riders);
            else if (_sinceSteering >= Hold)
            {
                float k = 1f - Mathf.Exp(-Follow * dt);
                _shown.X = Mathf.Lerp(_shown.X, _host.X, k); _shown.Z = Mathf.Lerp(_shown.Z, _host.Z, k);
                _shown.Yaw = Mathf.LerpAngle(_shown.Yaw, _host.Yaw, k); _shown.Moving = _host.Moving;
            }
            else _shown.Moving = false;
            crew[mine] = _shown;
        }

        void Step(float dt, in CrewInput input, List<CrewSight> crew, int mine, in CrewDoors doors, IReadOnlyList<(float x, float z)> riders)
        {
            int count = 1;
            _state[0] = new CrewState { Active = true, Level = _shown.Level, X = _shown.X, Z = _shown.Z };
            _inputs[0] = new CrewInput { MoveX = input.MoveX, MoveZ = input.MoveZ, Sprint = input.Sprint };
            if (_shown.Level == CrewLevel.Cabin)        // the same rule as the host's, so the picture does not walk through people
                CrowdBump.Filter(ref _inputs[0].MoveX, ref _inputs[0].MoveZ, _shown.X, _shown.Z, riders, ref _leaning, dt);
            for (int i = 0; i < crew.Count && count < _state.Length; i++)
            {
                if (i == mine) continue;
                _state[count] = new CrewState { Active = true, Braced = true, Level = crew[i].Level, X = crew[i].X, Z = crew[i].Z };
                _inputs[count++] = default;
            }
            _world.Step(_state, _inputs, count, dt, 0f, 0f, doors);
            _shown.X = _state[0].X; _shown.Z = _state[0].Z;
            _shown.Yaw = Mathf.Atan2(input.MoveX, input.MoveZ) * Mathf.Rad2Deg; _shown.Moving = true;
        }
    }
}
