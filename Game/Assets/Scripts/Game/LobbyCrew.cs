using System;
using TerribleTransit.Contracts;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Who wants which station, chosen in the lobby. Host authoritative like the shift itself: a client asks with
    /// StationOperate, the host refuses a taken station and sends everybody the table (PlayerState, reliable).
    /// </summary>
    public sealed class LobbyCrew : IDisposable
    {
        public const int Stations = 8;
        /// <summary>Player id per StationId, 0 = free.</summary>
        public readonly ulong[] Picks = new ulong[Stations];
        /// <summary>This player asked for a station somebody else got first (A15).</summary>
        public event Action<StationId> Denied;
        readonly SessionService _session;
        readonly IDisposable _a, _b;

        public LobbyCrew(SessionService session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _a = session.Subscribe(NetMessageKind.StationOperate, OnAsk);
            _b = session.Subscribe(NetMessageKind.PlayerState, OnTable);
            session.PlayerJoined += OnJoined; session.PlayerLeft += OnLeft; session.StateChanged += OnState;
        }

        public void Dispose()
        {
            _a.Dispose(); _b.Dispose();
            _session.PlayerJoined -= OnJoined; _session.PlayerLeft -= OnLeft; _session.StateChanged -= OnState;
        }

        public StationId? Of(PlayerId player)
        {
            if (!player.IsNone) for (int i = 0; i < Stations; i++) if (Picks[i] == player.Value) return (StationId)i;
            return null;
        }

        /// <summary>Choose a station; choosing your own again lets it go. Only in the lobby.</summary>
        public void Pick(StationId station)
        {
            if (_session.State != SessionState.Lobby) return;
            if (_session.IsHost) { Apply(_session.LocalPlayer, station); return; }
            _session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { (byte)CrewCommand.Take, (byte)station });
        }

        void Apply(PlayerId player, StationId station)
        {
            int i = (int)station;
            if (Picks[i] == player.Value) Picks[i] = 0;
            else if (Picks[i] != 0)                              // somebody was faster
            {
                if (player == _session.LocalPlayer) Denied?.Invoke(station); else ClaimDenial.Send(_session, player, ClaimKind.Station, i);
                return;
            }
            else { Free(player); Picks[i] = player.Value; }
            Publish();
        }

        void Free(PlayerId player) { for (int i = 0; i < Stations; i++) if (Picks[i] == player.Value) Picks[i] = 0; }

        void Publish()
        {
            if (!_session.IsHost || _session.State != SessionState.Lobby) return;
            var w = new ByteWriter(); foreach (var p in Picks) w.U64(p);
            _session.Send(PlayerId.None, NetMessageKind.PlayerState, NetChannel.ReliableOrdered, w.ToArray());
        }

        void OnAsk(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (_session.State != SessionState.Lobby) return;
            if (!_session.IsHost)
            {
                if (ClaimDenial.TryDecode(payload, out var kind, out int id) && kind == ClaimKind.Station && id < Stations) Denied?.Invoke((StationId)id);
                return;
            }
            if (payload.Count != 2) return;
            byte command = payload.Array[payload.Offset], station = payload.Array[payload.Offset + 1];
            if (command == (byte)CrewCommand.Take && station < Stations) Apply(from, (StationId)station);
        }

        void OnTable(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (_session.IsHost || payload.Count != Stations * 8) return;
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            var r = new ByteReader(bytes);
            for (int i = 0; i < Stations; i++) Picks[i] = r.U64();
        }

        void OnJoined(PlayerInfo player) => Publish();
        // somebody who joined while the results were up was told nothing then
        void OnState(SessionState from, SessionState to) { if (to == SessionState.Lobby) Publish(); }
        void OnLeft(PlayerId player, LeaveReason reason) { if (_session.IsHost) { Free(player); Publish(); } }
    }
}
