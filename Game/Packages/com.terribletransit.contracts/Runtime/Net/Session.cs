using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    /// <summary>
    /// Session lifecycle (authoritative; see TECHNICAL_IMPLEMENTATION_BIBLE section 4):
    ///   None -> Lobby -> Loading -> InShift -> Results -> Lobby ...
    ///   Client side only: Lobby/Loading/InShift -> Reconnecting -> (back to previous state) | Closed
    ///   Host loss: client InShift/Results/Lobby -> HostLost -> Recovering (mirror restore, new host) -> Lobby (at last stop) | Closed
    ///   Any -> Closed (Leave, fatal error, kicked). Closed -> None after cleanup.
    /// </summary>
    public enum SessionState { None, Lobby, Loading, InShift, Results, Reconnecting, HostLost, Recovering, Closed }
    public enum SessionRole { None, Host, Client }
    public enum LeaveReason { Local, Kicked, VersionMismatch, HostLost, Timeout, TransportError, FullSession, Malformed }

    public struct SessionOptions
    {
        public int MaxPlayers;          // 2..8
        public bool InviteOnly;
        public string CompanyId;        // identifies the save this session plays
        public string BuildId;          // exact build string; mismatch => VersionMismatch (F-026)
        public static SessionOptions Default(string companyId, string buildId) => new SessionOptions { MaxPlayers = 8, InviteOnly = true, CompanyId = companyId, BuildId = buildId };
    }

    public readonly struct PlayerInfo
    {
        public readonly PlayerId Id; public readonly string Name; public readonly bool IsHost, Ready, Connected; public readonly int PingMs;
        public PlayerInfo(PlayerId id, string name, bool isHost, bool ready, bool connected, int pingMs)
        { Id = id; Name = name; IsHost = isHost; Ready = ready; Connected = connected; PingMs = pingMs; }
    }

    /// <summary>Opaque, host-issued, single-use per issuance, expires after RejoinWindowSeconds (F-019: 5 minutes).</summary>
    public readonly struct RejoinToken
    {
        public const int RejoinWindowSeconds = 300;
        public readonly string Value; public readonly long IssuedUnixMs; public readonly long ExpiresUnixMs; public readonly PlayerId Player;
        public RejoinToken(string v, long issued, long expires, PlayerId p) { Value = v; IssuedUnixMs = issued; ExpiresUnixMs = expires; Player = p; }
    }

    public struct ShiftStartParams { public int ShiftSeed; public int Stage; public int RouteIndex; public float ChaosDial; public float FriendlyForce; public BusType Bus; }

    public delegate void NetMessageHandler(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload);

    /// <summary>
    /// Session layer over ITransportAdapter. HOST-AUTHORITATIVE for roster, rewards, saves, shift lifecycle.
    /// All methods main-thread. Methods return Result; InvalidState when called in a state that forbids it (table in the Bible).
    /// Messages reach handlers only after EnvelopeValidator + rate limit + sender-roster checks pass; failures disconnect with
    /// DisconnectReason.Malformed after 3 strikes within 10 s, or RateLimited, and are logged to diagnostics (never silently ignored).
    /// </summary>
    public interface ISessionService
    {
        SessionState State { get; }
        SessionRole Role { get; }
        bool IsHost { get; }
        string BuildId { get; }
        PlayerId LocalPlayer { get; }
        int PlayerCount { get; }
        int MaxPlayers { get; }
        IReadOnlyList<PlayerInfo> Players { get; }

        Result CreateSession(SessionOptions options);                 // None -> Lobby (host)
        Result Join(string joinTicket);                               // None -> Lobby (client); ticket from IPlatformService.CreateJoinTicket/invite
        Result TryRejoin(RejoinToken token);                          // None -> Reconnecting -> previous state; Expired/Denied/NotFound on failure
        Result Leave(LeaveReason reason);                             // any -> Closed; idempotent
        Result Kick(PlayerId player, string reason);                  // host only, not self
        Result SetReady(bool ready);
        Result StartShift(ShiftStartParams p);                        // host only, Lobby -> Loading -> InShift; requires >=1 player and all Ready
        Result EndShift();                                            // host only, InShift -> Results
        Result Send(PlayerId target, NetMessageKind kind, NetChannel channel, byte[] payload);  // target None => broadcast (host) / to host (client)
        IDisposable Subscribe(NetMessageKind kind, NetMessageHandler handler);

        event Action<SessionState, SessionState> StateChanged;        // (old, new)
        event Action<PlayerInfo> PlayerJoined;
        event Action<PlayerId, LeaveReason> PlayerLeft;
        event Action<int> PlayerCountChanged;
        event Action HostLost;
        event Action<RejoinToken> RejoinTokenIssued;                  // raised on the host for each disconnect that is eligible for rejoin
        event Action<ErrorCode, string> ProtocolViolation;            // diagnostics hook (A09/A12)
    }

    /// <summary>
    /// Pure transition table for SessionState so the rules are testable without a network. SessionService implementations MUST
    /// route every state change through this table; contract tests assert the table, not the implementation.
    /// </summary>
    public static class SessionRules
    {
        public static bool CanTransition(SessionState from, SessionState to)
        {
            if (from == to) return false;
            if (to == SessionState.Closed) return from != SessionState.None && from != SessionState.Closed;
            switch (from)
            {
                case SessionState.None: return to == SessionState.Lobby || to == SessionState.Reconnecting;
                case SessionState.Lobby: return to == SessionState.Loading || to == SessionState.Reconnecting || to == SessionState.HostLost;
                case SessionState.Loading: return to == SessionState.InShift || to == SessionState.Lobby || to == SessionState.Reconnecting || to == SessionState.HostLost;
                case SessionState.InShift: return to == SessionState.Results || to == SessionState.Reconnecting || to == SessionState.HostLost;
                case SessionState.Results: return to == SessionState.Lobby || to == SessionState.Reconnecting || to == SessionState.HostLost;
                case SessionState.Reconnecting: return to == SessionState.Lobby || to == SessionState.Loading || to == SessionState.InShift || to == SessionState.Results || to == SessionState.HostLost;
                case SessionState.HostLost: return to == SessionState.Recovering;
                case SessionState.Recovering: return to == SessionState.Lobby;
                case SessionState.Closed: return to == SessionState.None;
            }
            return false;
        }

        /// <summary>Which calls are legal in which state. Used by implementations to return InvalidState uniformly.</summary>
        public static bool AllowsStartShift(SessionState s) => s == SessionState.Lobby;
        public static bool AllowsEndShift(SessionState s) => s == SessionState.InShift;
        public static bool AllowsKick(SessionState s) => s == SessionState.Lobby || s == SessionState.InShift || s == SessionState.Results || s == SessionState.Loading;
        public static bool AllowsReady(SessionState s) => s == SessionState.Lobby;
    }

    /// <summary>
    /// Host-side rejoin bookkeeping. Rules: one live token per player; issuing a new one revokes the old; a token is consumed on
    /// successful redeem; expiry is checked against the injected clock (never wall clock inside the class).
    /// </summary>
    public sealed class RejoinTokenStore
    {
        private readonly Dictionary<string, RejoinToken> _byValue = new Dictionary<string, RejoinToken>();
        private readonly Dictionary<ulong, string> _byPlayer = new Dictionary<ulong, string>();
        private readonly DeterministicRng _rng;
        public RejoinTokenStore(ulong seed) { _rng = new DeterministicRng(seed); }
        public int LiveCount => _byValue.Count;

        public RejoinToken Issue(PlayerId player, long nowUnixMs)
        {
            if (_byPlayer.TryGetValue(player.Value, out var old)) _byValue.Remove(old);
            string v = _rng.NextUInt64().ToString("x16") + _rng.NextUInt64().ToString("x16");
            var t = new RejoinToken(v, nowUnixMs, nowUnixMs + RejoinToken.RejoinWindowSeconds * 1000L, player);
            _byValue[v] = t; _byPlayer[player.Value] = v; return t;
        }

        public Result<PlayerId> Redeem(string tokenValue, long nowUnixMs)
        {
            if (tokenValue == null || !_byValue.TryGetValue(tokenValue, out var t)) return Result<PlayerId>.Fail(ErrorCode.NotFound, "token");
            if (nowUnixMs > t.ExpiresUnixMs) { Revoke(t.Player); return Result<PlayerId>.Fail(ErrorCode.Expired, "token"); }
            Revoke(t.Player);
            return Result<PlayerId>.Ok(t.Player);
        }

        public void Revoke(PlayerId p)
        {
            if (_byPlayer.TryGetValue(p.Value, out var v)) { _byValue.Remove(v); _byPlayer.Remove(p.Value); }
        }
    }
}
