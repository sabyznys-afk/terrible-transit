using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Carries the depot over the lobby session, in the style of the crew roster: the host decides and publishes, clients ask.
    /// Uses the existing message kinds with a tag byte (no contract change): the DepotState goes out as PlayerState (reliable, never
    /// 64 bytes long so the lobby's station table ignores it), everybody's position as ObjectState, a client's own position as
    /// PlayerInput, a client's ready flag as StationOperate [0xD1, 0|1].
    /// Positions are trusted from clients (clamped into the yard by the host): this is a prototype, not anti-cheat.
    /// </summary>
    public sealed class DepotLink : IDisposable
    {
        public const byte ReadyTag = 0xD1;
        const byte PrepareTag = 0xD3;      // second byte: the DepotTask that is finished
        public const float SightInterval = 1f / 15f, StateRepeat = 1f;

        readonly SessionService _session; readonly DepotState _state; readonly DepotWorld _world;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly Dictionary<ulong, DepotSight> _seen = new Dictionary<ulong, DepotSight>();
        readonly List<DepotSight> _list = new List<DepotSight>(), _sent = new List<DepotSight>();
        float _sightTimer, _stateTimer; int _sentVersion = -1;

        public bool IsHost => _session.IsHost;
        public int StatesReceived { get; private set; }
        public int SightsReceived { get; private set; }
        public int ReadyAsksAccepted { get; private set; }
        /// <summary>The others as last heard (the host: from each client; a client: from the host's list without itself).</summary>
        public IReadOnlyDictionary<ulong, DepotSight> Others => _seen;

        public DepotLink(SessionService session, DepotState state, DepotWorld world)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session)); _state = state; _world = world;
            if (session.IsHost)
            {
                _subs.Add(session.Subscribe(NetMessageKind.PlayerInput, OnPosition));
                _subs.Add(session.Subscribe(NetMessageKind.StationOperate, OnAsk));
                session.PlayerLeft += OnLeft;
                SyncRoster();
            }
            else
            {
                _subs.Add(session.Subscribe(NetMessageKind.PlayerState, OnState));
                _subs.Add(session.Subscribe(NetMessageKind.ObjectState, OnSights));
            }
        }

        public void Dispose()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear(); _session.PlayerLeft -= OnLeft;
        }

        /// <summary>Client: tell the host whether we are ready (and keep the session's own flag the same, as the lobby shows it).</summary>
        public void AskReady(bool ready)
        {
            if (_session.IsHost) { _state.SetReady(_session.LocalPlayer.Value, ready); return; }
            _session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { ReadyTag, (byte)(ready ? 1 : 0) });
            _session.SetReady(ready);
        }

        /// <summary>This player has finished a job on the bus. The host believes it only of somebody standing there.</summary>
        public void AskPrepare(DepotTask job)
        {
            if (_session.IsHost) { _state.Prepare(_session.LocalPlayer.Value, job); return; }
            _session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { PrepareTag, (byte)job });
        }

        bool StandsAt(ulong player, DepotTask job)
        {
            if (!_seen.TryGetValue(player, out var at)) return false;
            foreach (var spot in _world.Spots)
                if (DepotController.TaskOf(spot.Kind) == job)
                {
                    float dx = at.X - spot.X, dz = at.Z - spot.Z, reach = spot.Radius + 1f;      // the last position heard is a moment old
                    return dx * dx + dz * dz <= reach * reach;
                }
            return false;
        }

        void OnLeft(PlayerId player, LeaveReason reason) { _state.Remove(player.Value); _seen.Remove(player.Value); }

        void OnAsk(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (payload.Count != 2 || !_state.Has(from.Value)) return;
            if (payload.Array[payload.Offset] == PrepareTag)
            {
                var job = (DepotTask)payload.Array[payload.Offset + 1];
                if (job != DepotTask.None && StandsAt(from.Value, job)) _state.Prepare(from.Value, job);
                return;
            }
            if (payload.Array[payload.Offset] != ReadyTag) return;
            byte v = payload.Array[payload.Offset + 1]; if (v > 1) return;
            _state.SetReady(from.Value, v == 1); ReadyAsksAccepted++;
        }

        void OnPosition(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (!_state.Has(from.Value) || !DepotWire.DecodeOne(bytes, out float x, out float z, out float yaw, out bool moving)) return;
            var at = _world.Clamp(x, z);
            _seen[from.Value] = new DepotSight { Player = from.Value, X = at.x, Z = at.z, Yaw = yaw, Moving = moving };
            SightsReceived++;
        }

        void OnState(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (!_state.Decode(bytes)) return;
            StatesReceived++;
            // a changed choice sent everybody back to "not ready": the session's flag has to follow or the lobby would lie
            var me = _session.LocalPlayer;
            foreach (var p in _session.Players) if (p.Id == me && p.Ready && !_state.IsReady(me.Value)) _session.SetReady(false);
        }

        void OnSights(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (!DepotWire.DecodeAll(bytes, _list)) return;
            SightsReceived++;
            _seen.Clear();
            foreach (var s in _list) if (s.Player != _session.LocalPlayer.Value && _state.Has(s.Player)) _seen[s.Player] = s;
        }

        /// <summary>Host: who is in the session is who is in the depot.</summary>
        void SyncRoster()
        {
            foreach (var p in _session.Players) if (p.IsHost && p.Connected) _state.Add(p.Id.Value, true);
            foreach (var p in _session.Players) if (!p.IsHost && p.Connected) _state.Add(p.Id.Value, false);
            foreach (var id in new List<ulong>(_state.Players))
            {
                bool here = false;
                foreach (var p in _session.Players) if (p.Id.Value == id && p.Connected) here = true;
                if (!here) { _state.Remove(id); _seen.Remove(id); }
            }
        }

        /// <summary>Call once per frame with the local body.</summary>
        public void Tick(float dt, in DepotBody mine)
        {
            if (_session.State != SessionState.Lobby) return;
            _sightTimer += dt; _stateTimer += dt;
            bool sight = _sightTimer >= SightInterval; if (sight) _sightTimer = 0f;
            if (!_session.IsHost)
            {
                if (sight) _session.Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.UnreliableSequenced, DepotWire.EncodeOne(mine.X, mine.Z, mine.Yaw, mine.Moving));
                return;
            }
            SyncRoster();
            if (_state.Version != _sentVersion || _stateTimer >= StateRepeat)
            {
                _sentVersion = _state.Version; _stateTimer = 0f;
                _session.Send(PlayerId.None, NetMessageKind.PlayerState, NetChannel.ReliableOrdered, _state.Encode());
            }
            if (!sight) return;
            _sent.Clear();
            _sent.Add(new DepotSight { Player = _session.LocalPlayer.Value, X = mine.X, Z = mine.Z, Yaw = mine.Yaw, Moving = mine.Moving });
            foreach (var s in _seen.Values) if (_sent.Count < DepotState.MaxPlayers && _state.Has(s.Player)) _sent.Add(s);
            _session.Send(PlayerId.None, NetMessageKind.ObjectState, NetChannel.Unreliable, DepotWire.EncodeAll(_sent));
        }
    }
}
