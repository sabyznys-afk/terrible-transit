using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery
{
    /// <summary>
    /// The session as an in-shift link sees it: everything sent is stamped with the <see cref="StateEpoch"/>, and a handler only
    /// gets what is current, without the stamp. Lobby and depot traffic goes over the plain session and is not stamped.
    /// </summary>
    public sealed class EpochSession : ISessionService
    {
        public const int StampBytes = 4;
        /// <summary>First byte of every stamp: lobby and depot messages share the kinds and must never be read as an epoch.</summary>
        public const byte Mark = 0xE7;
        readonly ISessionService _inner;
        public StateEpoch Epoch { get; }

        public EpochSession(ISessionService inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            Epoch = StateEpoch.For(inner);
        }

        public static byte[] Stamp(uint epoch, byte[] payload)
        {
            int n = payload?.Length ?? 0;
            var data = new byte[StampBytes + n];
            data[0] = Mark;
            for (int i = 1; i < StampBytes; i++) data[i] = (byte)(epoch >> (8 * (i - 1)));
            if (n > 0) Buffer.BlockCopy(payload, 0, data, StampBytes, n);
            return data;
        }

        public Result Send(PlayerId target, NetMessageKind kind, NetChannel channel, byte[] payload) =>
            _inner.Send(target, kind, channel, Stamp(Epoch.Current, payload));

        public IDisposable Subscribe(NetMessageKind kind, NetMessageHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            return _inner.Subscribe(kind, (PlayerId from, in NetEnvelope header, ArraySegment<byte> payload) =>
            {
                // no shift traffic in the lobby, whatever an earlier shift's link still hears there
                if (_inner.State == SessionState.Lobby || payload.Count < StampBytes || payload.Array[payload.Offset] != Mark) { Epoch.Refuse(); return; }
                uint stamp = 0;
                for (int i = 1; i < StampBytes; i++) stamp |= (uint)payload.Array[payload.Offset + i] << (8 * (i - 1));
                if (!Epoch.Accept(stamp, !_inner.IsHost)) return;
                var body = new byte[payload.Count - StampBytes];
                Buffer.BlockCopy(payload.Array, payload.Offset + StampBytes, body, 0, body.Length);
                handler(from, header, new ArraySegment<byte>(body));
            });
        }

        public SessionState State => _inner.State;
        public SessionRole Role => _inner.Role;
        public bool IsHost => _inner.IsHost;
        public string BuildId => _inner.BuildId;
        public PlayerId LocalPlayer => _inner.LocalPlayer;
        public int PlayerCount => _inner.PlayerCount;
        public int MaxPlayers => _inner.MaxPlayers;
        public IReadOnlyList<PlayerInfo> Players => _inner.Players;
        public Result CreateSession(SessionOptions options) => _inner.CreateSession(options);
        public Result Join(string ticket) => _inner.Join(ticket);
        public Result TryRejoin(RejoinToken token) => _inner.TryRejoin(token);
        public Result Leave(LeaveReason reason) => _inner.Leave(reason);
        public Result Kick(PlayerId player, string reason) => _inner.Kick(player, reason);
        public Result SetReady(bool ready) => _inner.SetReady(ready);
        public Result StartShift(ShiftStartParams p) => _inner.StartShift(p);
        public Result EndShift() => _inner.EndShift();
        public event Action<SessionState, SessionState> StateChanged { add => _inner.StateChanged += value; remove => _inner.StateChanged -= value; }
        public event Action<PlayerInfo> PlayerJoined { add => _inner.PlayerJoined += value; remove => _inner.PlayerJoined -= value; }
        public event Action<PlayerId, LeaveReason> PlayerLeft { add => _inner.PlayerLeft += value; remove => _inner.PlayerLeft -= value; }
        public event Action<int> PlayerCountChanged { add => _inner.PlayerCountChanged += value; remove => _inner.PlayerCountChanged -= value; }
        public event Action HostLost { add => _inner.HostLost += value; remove => _inner.HostLost -= value; }
        public event Action<RejoinToken> RejoinTokenIssued { add => _inner.RejoinTokenIssued += value; remove => _inner.RejoinTokenIssued -= value; }
        public event Action<ErrorCode, string> ProtocolViolation { add => _inner.ProtocolViolation += value; remove => _inner.ProtocolViolation -= value; }
    }
}
