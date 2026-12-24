using System;
using System.Collections.Generic;
using System.Text;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    /// <summary>Tiny bounds-checked binary codec for lobby payloads (never throws on hostile input: Reader.Ok goes false).</summary>
    public sealed class ByteWriter
    {
        readonly List<byte> _b = new List<byte>();
        public void U8(byte v) => _b.Add(v);
        public void Bool(bool v) => _b.Add(v ? (byte)1 : (byte)0);
        public void U64(ulong v) { for (int i = 0; i < 8; i++) _b.Add((byte)(v >> (8 * i))); }
        public void I32(int v) { for (int i = 0; i < 4; i++) _b.Add((byte)(v >> (8 * i))); }
        public void F32(float v) => I32(BitConverter.ToInt32(BitConverter.GetBytes(v), 0));
        public void Str(string s, int maxBytes)
        {
            var e = Encoding.UTF8.GetBytes(s ?? ""); int n = Math.Min(maxBytes, e.Length);
            while (n > 0 && n < e.Length && (e[n] & 0xC0) == 0x80) n--;      // do not cut a UTF-8 sequence
            _b.Add((byte)n); for (int i = 0; i < n; i++) _b.Add(e[i]);
        }
        public byte[] ToArray() => _b.ToArray();
    }

    public sealed class ByteReader
    {
        readonly byte[] _d; int _p; public bool Ok { get; private set; } = true;
        public ByteReader(byte[] d) { _d = d ?? Array.Empty<byte>(); }
        bool Need(int n) { if (!Ok || _p + n > _d.Length) { Ok = false; return false; } return true; }
        public byte U8() => Need(1) ? _d[_p++] : (byte)0;
        public bool Bool() => U8() != 0;
        public ulong U64() { if (!Need(8)) return 0; ulong v = 0; for (int i = 0; i < 8; i++) v |= (ulong)_d[_p++] << (8 * i); return v; }
        public int I32() { if (!Need(4)) return 0; int v = 0; for (int i = 0; i < 4; i++) v |= _d[_p++] << (8 * i); return v; }
        public float F32() => BitConverter.ToSingle(BitConverter.GetBytes(I32()), 0);
        public string Str() { int n = U8(); if (!Need(n)) return ""; var s = Encoding.UTF8.GetString(_d, _p, n); _p += n; return s; }
        public bool AtEnd => _p == _d.Length;
    }

    /// <summary>A transport that can say who is at the other end in a way that survives a reconnect (an address, a platform id).</summary>
    public interface IPeerIdentity { string IdentityOf(ulong peer); }

    /// <summary>
    /// Host-authoritative session layer over ITransportAdapter (A02): lobby create/join/leave, version handshake, ready, kick,
    /// shift start/end, rejoin tokens, host loss, envelope validation, 3-strike malformed disconnect, per-peer rate limit.
    /// Host-migration (Recovering) is NOT implemented: a lost host moves clients to HostLost and the caller leaves.
    /// Rejoin (A07): every client is handed a secret with its HelloAck. If the link is lost the seat is kept for
    /// RejoinToken.RejoinWindowSeconds and that secret, sent from the same or a brand new session, gives the same player id back.
    /// The secret works once; a new one comes with every rejoin. It travels unencrypted, like the rest of this protocol.
    /// The caller pumps the transport (transport.Poll()) on the main thread.
    /// </summary>
    public sealed class SessionService : ISessionService
    {
        public const int MaxNameBytes = 12;
        sealed class Member { public PlayerId Id; public string Name; public bool Host, Ready, Connected; public ulong Peer; public string Secret; public long DroppedMs; }
        sealed class PeerRec { public PlayerId Player; public bool Handshaken; public TokenBucket Bucket, Commands, Votes; public readonly List<double> Strikes = new List<double>(); public string PendingName; }

        readonly ITransportAdapter _t; readonly Func<long> _nowMs; readonly string _localName; readonly RejoinTokenStore _tokens;
        readonly List<Member> _members = new List<Member>(); readonly Dictionary<ulong, PeerRec> _peers = new Dictionary<ulong, PeerRec>();
        readonly Dictionary<NetMessageKind, List<NetMessageHandler>> _handlers = new Dictionary<NetMessageKind, List<NetMessageHandler>>();
        ushort _seq; uint _tick; ulong _nextPlayerId = 1; ulong _hostAddress; SessionState _preReconnect = SessionState.Lobby; string _pendingRejoin;
        readonly VoteKickTracker _votes = new VoteKickTracker(); readonly HashSet<string> _removed = new HashSet<string>();      // A12: kicked from this session
        bool _leaving; SessionOptions _opts; PlayerId _local; RejoinToken? _myToken; bool _hostLostRaised;

        public SessionState State { get; private set; } = SessionState.None;
        public SessionRole Role { get; private set; } = SessionRole.None;
        public bool IsHost => Role == SessionRole.Host;
        public string BuildId { get; private set; }
        public PlayerId LocalPlayer => _local;
        public int PlayerCount { get { int n = 0; foreach (var m in _members) if (m.Connected) n++; return n; } }
        public int MaxPlayers => _opts.MaxPlayers;
        public ulong HostAddress => _t.LocalPeerId;
        public LeaveReason LastLeaveReason { get; private set; }
        public ShiftStartParams LastShift { get; private set; }
        public IReadOnlyList<PlayerInfo> Players { get { var l = new List<PlayerInfo>(_members.Count); foreach (var m in _members) l.Add(Info(m)); return l; } }

        public event Action<SessionState, SessionState> StateChanged;
        public event Action<PlayerInfo> PlayerJoined;
        public event Action<PlayerId, LeaveReason> PlayerLeft;
        public event Action<int> PlayerCountChanged;
        public event Action HostLost;
        public event Action<RejoinToken> RejoinTokenIssued;
        public event Action<ErrorCode, string> ProtocolViolation;
        /// <summary>A vote to remove a player: (target, votes standing, votes needed). The target is not told.</summary>
        public event Action<PlayerId, int, int> VoteKickProgress;

        public SessionService(ITransportAdapter transport, string localName, Func<long> nowUnixMs, ulong tokenSeed = 1)
        {
            _t = transport ?? throw new ArgumentNullException(nameof(transport)); _nowMs = nowUnixMs ?? throw new ArgumentNullException(nameof(nowUnixMs)); _localName = Sanitize(localName); _tokens = new RejoinTokenStore(tokenSeed);
            _t.PeerConnected += OnPeerConnected; _t.PeerDisconnected += OnPeerDisconnected; _t.DataReceived += OnData;
        }

        static string Sanitize(string n) { if (string.IsNullOrWhiteSpace(n)) return "Player"; var sb = new StringBuilder(); foreach (char c in n.Trim()) if (!char.IsControl(c)) sb.Append(c); var s = sb.ToString(); return s.Length == 0 ? "Player" : s; }
        PlayerInfo Info(Member m) { int ping = 0; if (m.Connected && !m.Host && IsHost && _t.TryGetStats(m.Peer, out var st)) ping = (int)st.RttMs; return new PlayerInfo(m.Id, m.Name, m.Host, m.Ready, m.Connected, ping); }
        void SetState(SessionState s) { if (s == State) return; if (!SessionRules.CanTransition(State, s)) { ProtocolViolation?.Invoke(ErrorCode.InvalidState, State + "->" + s); return; } var o = State; State = s; StateChanged?.Invoke(o, s); }

        // ------------------------------------------------------------ public API
        public Result CreateSession(SessionOptions o)
        {
            if (State != SessionState.None) return Result.Fail(ErrorCode.InvalidState, "already in a session");
            if (o.MaxPlayers < 2 || o.MaxPlayers > 8) return Result.Fail(ErrorCode.InvalidArgument, "MaxPlayers 2..8"); if (string.IsNullOrEmpty(o.BuildId)) return Result.Fail(ErrorCode.InvalidArgument, "BuildId");
            var r = _t.StartHost(new TransportConfig { MaxPeers = o.MaxPlayers - 1, MaxPacketBytes = 1200, ConnectTimeoutMs = 10000, IdleTimeoutMs = 10000 }); if (!r.IsOk) return r;
            _opts = o; BuildId = o.BuildId; Role = SessionRole.Host; _members.Clear(); _peers.Clear(); _votes.Clear(); _removed.Clear(); _local = new PlayerId(_nextPlayerId++);
            _members.Add(new Member { Id = _local, Name = _localName, Host = true, Connected = true, Peer = _t.LocalPeerId }); SetState(SessionState.Lobby); PlayerCountChanged?.Invoke(PlayerCount); return Result.Ok;
        }

        public Result Join(string ticket) => JoinInternal(ticket, null);
        public Result Join(string ticket, string buildId) { BuildId = buildId; return JoinInternal(ticket, null); }

        Result JoinInternal(string ticket, string rejoin)
        {
            if (State != SessionState.None) return Result.Fail(ErrorCode.InvalidState, "already in a session");
            if (string.IsNullOrEmpty(BuildId)) return Result.Fail(ErrorCode.InvalidArgument, "set BuildId first (Join(ticket, buildId))");
            if (!ulong.TryParse(ticket, out var host) || host == 0) return Result.Fail(ErrorCode.InvalidArgument, "ticket");
            var r = _t.Connect(host, TransportConfig.Default); if (!r.IsOk) return r;
            _hostAddress = host; Role = SessionRole.Client; _pendingRejoin = rejoin; _myToken = null; _hostLostRaised = false; return Result.Ok;       // state changes on HelloAck
        }

        public Result TryRejoin(RejoinToken token)
        {
            if (State != SessionState.None) return Result.Fail(ErrorCode.InvalidState, "already in a session"); if (string.IsNullOrEmpty(token.Value)) return Result.Fail(ErrorCode.InvalidArgument, "token");
            if (_hostAddress == 0) return Result.Fail(ErrorCode.NotFound, "no previous host");
            var r = JoinInternal(_hostAddress.ToString(), token.Value); if (!r.IsOk) return r; SetState(SessionState.Reconnecting); return Result.Ok;
        }
        /// <summary>Come back with a session that never saw the host (the old one is gone): the ticket says where, the token says who.</summary>
        public Result Rejoin(string ticket, RejoinToken token)
        {
            if (string.IsNullOrEmpty(token.Value)) return Result.Fail(ErrorCode.InvalidArgument, "token");
            return JoinInternal(ticket, token.Value);
        }
        public RejoinToken? MyRejoinToken => _myToken;
        /// <summary>Client: what the host was doing when it let us in. A new session passes through Lobby even into a running shift.</summary>
        public SessionState HostStateAtJoin { get; private set; }
        public void SetBuildId(string id) { if (State == SessionState.None) BuildId = id; }

        public Result Leave(LeaveReason reason)
        {
            if (State == SessionState.None || State == SessionState.Closed) return Result.Ok;
            LastLeaveReason = reason; _leaving = true; _t.Shutdown(); _leaving = false; SetState(SessionState.Closed); _members.Clear(); _peers.Clear(); Role = SessionRole.None; _local = PlayerId.None; SetState(SessionState.None); return Result.Ok;
        }

        public Result Kick(PlayerId player, string reason)
        {
            if (!IsHost) return Result.Fail(ErrorCode.Denied, "host only"); if (!SessionRules.AllowsKick(State)) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            if (player == _local) return Result.Fail(ErrorCode.InvalidArgument, "cannot kick self");
            var m = Find(player); if (m == null || !m.Connected) return Result.Fail(ErrorCode.NotFound, "player");
            if (_t is IPeerIdentity ids && ids.IdentityOf(m.Peer) is string who) _removed.Add(who);
            SendRaw(m.Peer, NetMessageKind.Kick, NetChannel.ReliableOrdered, Enc(w => w.Str(reason ?? "", 64))); _tokens.Revoke(player); RemoveMember(m, LeaveReason.Kicked, false); _t.Disconnect(m.Peer, DisconnectReason.Kicked); Sync(); return Result.Ok;
        }

        /// <summary>Anybody: vote to remove a player other than the host and oneself. The host removes them once enough others agree.</summary>
        public Result VoteKick(PlayerId target)
        {
            if (!SessionRules.AllowsKick(State)) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            if (target == _local) return Result.Fail(ErrorCode.InvalidArgument, "cannot vote against yourself");
            var m = Find(target); if (m == null || !m.Connected) return Result.Fail(ErrorCode.NotFound, "player");
            if (m.Host) return Result.Fail(ErrorCode.Denied, "the host cannot be voted out");
            if (!IsHost) return SendRaw(_hostAddress, NetMessageKind.VoteKick, NetChannel.ReliableOrdered, Enc(w => w.U64(target.Value)));
            CastVote(_local, m); return Result.Ok;
        }

        void CastVote(PlayerId voter, Member target)
        {
            int votes = _votes.Vote(voter, target.Id, _nowMs() / 1000.0), needed = VoteKickTracker.Needed(PlayerCount - 1);
            var note = Enc(w => { w.U64(target.Id.Value); w.U8((byte)votes); w.U8((byte)needed); });
            foreach (var m in _members) if (m.Connected && !m.Host && m != target) SendRaw(m.Peer, NetMessageKind.VoteKick, NetChannel.ReliableOrdered, note);
            VoteKickProgress?.Invoke(target.Id, votes, needed);
            if (votes >= needed) Kick(target.Id, "vote");
        }

        public Result SetReady(bool ready)
        {
            if (!SessionRules.AllowsReady(State)) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            if (IsHost) { Find(_local).Ready = ready; Sync(); return Result.Ok; }
            return SendRaw(_hostAddress, NetMessageKind.Ready, NetChannel.ReliableOrdered, new[] { ready ? (byte)1 : (byte)0 });
        }

        public Result StartShift(ShiftStartParams p)
        {
            if (!IsHost) return Result.Fail(ErrorCode.Denied, "host only"); if (!SessionRules.AllowsStartShift(State)) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            int connected = 0; foreach (var m in _members) if (m.Connected) { connected++; if (!m.Ready) return Result.Fail(ErrorCode.Denied, "not everyone is ready"); }
            if (connected < 1) return Result.Fail(ErrorCode.InvalidState, "no players");
            LastShift = p; SetState(SessionState.Loading); Broadcast(NetMessageKind.StartShift, NetChannel.ReliableOrdered, EncShift(p)); SetState(SessionState.InShift); return Result.Ok;
        }

        public Result EndShift()
        {
            if (!IsHost) return Result.Fail(ErrorCode.Denied, "host only"); if (!SessionRules.AllowsEndShift(State)) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            SetState(SessionState.Results); Broadcast(NetMessageKind.EndShift, NetChannel.ReliableOrdered, null); return Result.Ok;
        }

        /// <summary>Host: Results -> Lobby, clears ready flags (concrete extension, not in the frozen interface).</summary>
        public Result ReturnToLobby()
        {
            if (!IsHost) return Result.Fail(ErrorCode.Denied, "host only"); if (State != SessionState.Results) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            foreach (var m in _members) m.Ready = false; SetState(SessionState.Lobby); Sync(); return Result.Ok;
        }

        public Result Send(PlayerId target, NetMessageKind kind, NetChannel channel, byte[] payload)
        {
            if (State != SessionState.Lobby && State != SessionState.Loading && State != SessionState.InShift && State != SessionState.Results) return Result.Fail(ErrorCode.InvalidState, State.ToString());
            bool mirror = kind == NetMessageKind.HostMirrorCheckpoint && IsHost;       // A08: host to clients only
            if (!mirror && ((ushort)kind < 32 || (ushort)kind >= 96)) return Result.Fail(ErrorCode.Denied, "session/diagnostic kinds are internal");
            if ((payload?.Length ?? 0) > EnvelopeValidator.MaxPayloadFor(kind)) return Result.Fail(ErrorCode.Oversize, "payload");
            if (!IsHost) return SendRaw(_hostAddress, kind, channel, payload);
            if (target.IsNone) { Broadcast(kind, channel, payload); return Result.Ok; }
            var m = Find(target); if (m == null || !m.Connected) return Result.Fail(ErrorCode.NotFound, "player"); return SendRaw(m.Peer, kind, channel, payload);
        }

        public IDisposable Subscribe(NetMessageKind kind, NetMessageHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (!_handlers.TryGetValue(kind, out var l)) _handlers[kind] = l = new List<NetMessageHandler>(); l.Add(handler); return new Unsub(() => l.Remove(handler));
        }
        sealed class Unsub : IDisposable { Action _a; public Unsub(Action a) { _a = a; } public void Dispose() { _a?.Invoke(); _a = null; } }

        // ------------------------------------------------------------ helpers
        Member Find(PlayerId p) { foreach (var m in _members) if (m.Id == p) return m; return null; }
        static byte[] Enc(Action<ByteWriter> f) { var w = new ByteWriter(); f(w); return w.ToArray(); }
        static byte[] EncShift(ShiftStartParams p) => Enc(w => { w.I32(p.ShiftSeed); w.I32(p.Stage); w.I32(p.RouteIndex); w.F32(p.ChaosDial); w.F32(p.FriendlyForce); w.I32((int)p.Bus); });
        static ShiftStartParams DecShift(ByteReader r) => new ShiftStartParams { ShiftSeed = r.I32(), Stage = r.I32(), RouteIndex = r.I32(), ChaosDial = r.F32(), FriendlyForce = r.F32(), Bus = (BusType)r.I32() };

        Result SendRaw(ulong peer, NetMessageKind kind, NetChannel ch, byte[] payload)
        {
            var data = NetEnvelope.Encode(kind, _seq++, _tick++, payload); return _t.Send(peer, ch, new ArraySegment<byte>(data));
        }
        void Broadcast(NetMessageKind kind, NetChannel ch, byte[] payload) { foreach (var m in _members) if (m.Connected && !m.Host) SendRaw(m.Peer, kind, ch, payload); }

        byte[] EncRoster() => Enc(w =>
        {
            w.U8((byte)State); w.U8((byte)_members.Count);
            foreach (var m in _members) { w.U64(m.Id.Value); w.Str(m.Name, MaxNameBytes); w.Bool(m.Host); w.Bool(m.Ready); w.Bool(m.Connected); }
        });
        void Sync() { PlayerCountChanged?.Invoke(PlayerCount); var p = EncRoster(); Broadcast(NetMessageKind.Ready, NetChannel.ReliableOrdered, p); }

        void Violation(ulong peer, ErrorCode code, string why)
        {
            ProtocolViolation?.Invoke(code, why);
            if (!IsHost || !_peers.TryGetValue(peer, out var pr)) return; double now = _nowMs() / 1000.0; pr.Strikes.Add(now); pr.Strikes.RemoveAll(s => now - s > 10.0);
            if (pr.Strikes.Count >= 3) Cut(peer, DisconnectReason.Malformed);
        }
        // Gone at once: what is still queued from this peer then counts as a stranger's and reaches nobody.
        void Cut(ulong peer, DisconnectReason why)
        {
            var m = FindByPeer(peer); _peers.Remove(peer); if (m != null) RemoveMember(m, LeaveReason.Malformed, false);
            _t.Disconnect(peer, why); if (m != null) Sync();
        }
        Member FindByPeer(ulong peer) { foreach (var m in _members) if (m.Connected && !m.Host && m.Peer == peer) return m; return null; }

        void RemoveMember(Member m, LeaveReason why, bool keepSlotForRejoin)
        {
            bool eligible = keepSlotForRejoin && (why == LeaveReason.Timeout || why == LeaveReason.TransportError);
            if (eligible)
            {
                m.Connected = false; m.Ready = false; m.DroppedMs = _nowMs();
                var tok = new RejoinToken(m.Secret, m.DroppedMs, m.DroppedMs + RejoinToken.RejoinWindowSeconds * 1000L, m.Id);      // the window counts from the drop
                RejoinTokenIssued?.Invoke(tok); SendTokenLater = tok;
            }
            else _members.Remove(m);
            _votes.Forget(m.Id);
            PlayerLeft?.Invoke(m.Id, why); PlayerCountChanged?.Invoke(PlayerCount);
        }
        RejoinToken? SendTokenLater;

        // ------------------------------------------------------------ transport events
        void OnPeerConnected(ulong peer)
        {
            if (IsHost) { if (!_peers.ContainsKey(peer)) _peers[peer] = NewPeer(); return; }
            if (Role == SessionRole.Client && peer == _hostAddress)
            {
                if (_pendingRejoin != null) SendRaw(_hostAddress, NetMessageKind.RejoinRequest, NetChannel.ReliableOrdered, Enc(w => { w.Str(BuildId, 60); w.Str(_pendingRejoin, 40); }));
                else SendRaw(_hostAddress, NetMessageKind.Hello, NetChannel.ReliableOrdered, Enc(w => { w.Str(BuildId, 60); w.Str(_localName, MaxNameBytes); }));
            }
        }

        // everything together (a flood disconnects), then commands and votes on their own (the excess is dropped)
        PeerRec NewPeer()
        {
            double now = _nowMs() / 1000.0;
            return new PeerRec { Bucket = new TokenBucket(200, 100, now), Commands = new TokenBucket(10, 20, now), Votes = new TokenBucket(1, 4, now) };
        }

        void OnPeerDisconnected(ulong peer, DisconnectReason reason)
        {
            if (_leaving) return;
            if (IsHost)
            {
                _peers.Remove(peer); var m = FindByPeer(peer); if (m == null) return;
                var why = reason == DisconnectReason.Timeout ? LeaveReason.Timeout : reason == DisconnectReason.Kicked ? LeaveReason.Kicked : reason == DisconnectReason.TransportError ? LeaveReason.TransportError : LeaveReason.Local;
                RemoveMember(m, why, true); Sync(); return;
            }
            if (Role == SessionRole.Client && peer == _hostAddress)
            {
                if (State == SessionState.None || State == SessionState.Reconnecting && _pendingRejoin != null && reason != DisconnectReason.HostShutdown)
                {
                    // A02 (menu bridge): a join refused at transport level (host peer table full => Remote) or never completed must not leave a stale LastLeaveReason. Reject-message reasons (version/full/kicked) are kept.
                    if (State == SessionState.None) { if (reason == DisconnectReason.Remote) LastLeaveReason = LeaveReason.FullSession; else if (reason == DisconnectReason.Timeout) LastLeaveReason = LeaveReason.Timeout; else if (reason == DisconnectReason.TransportError) LastLeaveReason = LeaveReason.TransportError; }
                    _pendingRejoin = null; Role = SessionRole.None; SetState(SessionState.Closed); SetState(SessionState.None); return; }
                if (State == SessionState.Closed) return;
                if (reason == DisconnectReason.Local) return;
                if (_myToken is RejoinToken mine) _myToken = new RejoinToken(mine.Value, _nowMs(), _nowMs() + RejoinToken.RejoinWindowSeconds * 1000L, mine.Player);
                bool struckOut = reason == DisconnectReason.Malformed || reason == DisconnectReason.RateLimited;
                LastLeaveReason = struckOut ? LeaveReason.Malformed : reason == DisconnectReason.Kicked ? LeaveReason.Kicked : reason == DisconnectReason.VersionMismatch ? LeaveReason.VersionMismatch : reason == DisconnectReason.Timeout ? LeaveReason.Timeout : LeaveReason.HostLost;
                if (struckOut || reason == DisconnectReason.Kicked || reason == DisconnectReason.VersionMismatch) { Role = SessionRole.None; SetState(SessionState.Closed); SetState(SessionState.None); _members.Clear(); return; }
                if (!_hostLostRaised) { _hostLostRaised = true; SetState(SessionState.HostLost); HostLost?.Invoke(); }
            }
        }

        void OnData(ulong peer, NetChannel ch, ArraySegment<byte> seg)
        {
            var data = new byte[seg.Count]; Buffer.BlockCopy(seg.Array, seg.Offset, data, 0, seg.Count);
            var p = EnvelopeValidator.Parse(data, 0, data.Length); if (!p.IsOk) { Violation(peer, p.Code, p.Detail); return; }
            var env = p.Value; var payload = new byte[env.PayloadLength]; Buffer.BlockCopy(data, NetEnvelope.HeaderSize, payload, 0, payload.Length);
            if (IsHost) HostReceive(peer, ch, env, payload); else ClientReceive(peer, ch, env, payload);
        }

        void HostReceive(ulong peer, NetChannel ch, NetEnvelope env, byte[] payload)
        {
            if (!_peers.TryGetValue(peer, out var pr)) { ProtocolViolation?.Invoke(ErrorCode.Denied, "unknown peer"); return; }
            if (!pr.Bucket.TryConsume(_nowMs() / 1000.0)) { ProtocolViolation?.Invoke(ErrorCode.RateLimited, "flood from peer " + peer); Cut(peer, DisconnectReason.RateLimited); return; }
            var r = new ByteReader(payload);
            if (env.Kind == NetMessageKind.Hello || env.Kind == NetMessageKind.RejoinRequest)
            {
                if (pr.Handshaken) { Violation(peer, ErrorCode.InvalidState, "duplicate hello"); return; }
                string build = r.Str(); string x = r.Str(); if (!r.Ok || !r.AtEnd) { Violation(peer, ErrorCode.Malformed, "hello"); return; }
                if (build != BuildId) { Reject(peer, LeaveReason.VersionMismatch); return; }
                if (_t is IPeerIdentity ids && ids.IdentityOf(peer) is string who && _removed.Contains(who)) { Reject(peer, LeaveReason.Kicked); return; }
                if (env.Kind == NetMessageKind.Hello)
                {
                    // the results page can stay open for minutes: a newcomer waits there in the lobby (Late join: only the atomic start/end phases block)
                    if (State != SessionState.Lobby && State != SessionState.InShift && State != SessionState.Results) { Reject(peer, LeaveReason.Kicked); return; }
                    // a seat kept for somebody who dropped goes to a newcomer when there is no other (F-020)
                    if (_members.Count >= _opts.MaxPlayers) { int gone = _members.FindIndex(x2 => !x2.Connected); if (gone >= 0) { _tokens.Revoke(_members[gone].Id); _members.RemoveAt(gone); } }
                    if (_members.Count >= _opts.MaxPlayers) { Reject(peer, LeaveReason.FullSession); return; }
                    var m = new Member { Id = new PlayerId(_nextPlayerId++), Name = Sanitize(x), Connected = true, Peer = peer }; _members.Add(m); pr.Player = m.Id; pr.Handshaken = true;
                    AckJoin(peer, m); PlayerJoined?.Invoke(Info(m));
                    if (State == SessionState.InShift) SendRaw(peer, NetMessageKind.StartShift, NetChannel.ReliableOrdered, EncShift(LastShift));
                }
                else
                {
                    var m = x.Length == 0 ? null : _members.Find(x2 => !x2.Host && string.Equals(x2.Secret, x, StringComparison.Ordinal));
                    if (m == null || !m.Connected && _nowMs() - m.DroppedMs > RejoinToken.RejoinWindowSeconds * 1000L) { Reject(peer, LeaveReason.Timeout); return; }
                    if (m.Connected)
                    {
                        // the player is back before the host noticed the old link die: drop that link first
                        ulong old = m.Peer; RemoveMember(m, LeaveReason.TransportError, true); _peers.Remove(old); _t.Disconnect(old, DisconnectReason.Local);
                    }
                    m.Connected = true; m.Peer = peer; pr.Player = m.Id; pr.Handshaken = true; AckJoin(peer, m); PlayerJoined?.Invoke(Info(m));
                    if (State == SessionState.InShift) SendRaw(peer, NetMessageKind.StartShift, NetChannel.ReliableOrdered, EncShift(LastShift));
                }
                Sync(); return;
            }
            if (!pr.Handshaken) { Violation(peer, ErrorCode.Denied, "message before handshake"); return; }
            var mem = Find(pr.Player); if (mem == null || !mem.Connected) { Violation(peer, ErrorCode.Denied, "not in roster"); return; }
            var limit = env.Kind == NetMessageKind.VoteKick ? pr.Votes : env.Kind == NetMessageKind.PlayerInput || env.Kind == NetMessageKind.Heartbeat ? null : pr.Commands;
            if (limit != null && !limit.TryConsume(_nowMs() / 1000.0)) { ProtocolViolation?.Invoke(ErrorCode.RateLimited, "dropped " + env.Kind + " from peer " + peer); return; }
            switch (env.Kind)
            {
                case NetMessageKind.Ready: { bool v = r.Bool(); if (!r.Ok || !r.AtEnd) { Violation(peer, ErrorCode.Malformed, "ready"); return; } if (!SessionRules.AllowsReady(State)) { ProtocolViolation?.Invoke(ErrorCode.InvalidState, "ready in " + State); return; } mem.Ready = v; Sync(); return; }
                case NetMessageKind.Heartbeat: return;
                default:
                    if (ClientCommandRules.IsClientKind(env.Kind))
                    {
                        if (!ClientCommandRules.HasValidShape(env.Kind, new ArraySegment<byte>(payload))) { Violation(peer, ErrorCode.Malformed, env.Kind + " of " + payload.Length + " bytes"); return; }
                        if (env.Kind != NetMessageKind.VoteKick) { Dispatch(mem.Id, env, payload); return; }
                        var target = Find(new PlayerId(r.U64()));       // somebody who just left is no offence
                        if (SessionRules.AllowsKick(State) && target != null && target.Connected && !target.Host && target != mem) CastVote(mem.Id, target);
                        return;
                    }
                    Violation(peer, ErrorCode.Denied, "client sent host-only kind " + env.Kind); return;
            }
        }

        void AckJoin(ulong peer, Member m)
        {
            m.Secret = _tokens.Issue(m.Id, _nowMs()).Value;      // the store only makes the value; who may use it and until when is decided here
            SendRaw(peer, NetMessageKind.HelloAck, NetChannel.ReliableOrdered, Enc(w => { w.U64(m.Id.Value); w.U8((byte)_opts.MaxPlayers); w.U8((byte)State); w.Str(m.Secret, 40); }));
            SendRaw(peer, NetMessageKind.Ready, NetChannel.ReliableOrdered, EncRoster());
        }
        void Reject(ulong peer, LeaveReason why) { SendRaw(peer, NetMessageKind.Reject, NetChannel.ReliableOrdered, new[] { (byte)why }); _t.Disconnect(peer, why == LeaveReason.VersionMismatch ? DisconnectReason.VersionMismatch : DisconnectReason.Kicked); _peers.Remove(peer); }

        void ClientReceive(ulong peer, NetChannel ch, NetEnvelope env, byte[] payload)
        {
            if (peer != _hostAddress) { ProtocolViolation?.Invoke(ErrorCode.Denied, "data from non-host"); return; }
            var r = new ByteReader(payload);
            switch (env.Kind)
            {
                case NetMessageKind.HelloAck:
                {
                    ulong id = r.U64(); int max = r.U8(); var st = (SessionState)r.U8(); if (!r.Ok || id == 0) { ProtocolViolation?.Invoke(ErrorCode.Malformed, "ack"); return; }
                    _local = new PlayerId(id); _opts.MaxPlayers = max; _pendingRejoin = null; HostStateAtJoin = st;
                    string secret = r.AtEnd ? "" : r.Str();
                    _myToken = r.Ok && secret.Length > 0 ? new RejoinToken(secret, _nowMs(), _nowMs() + RejoinToken.RejoinWindowSeconds * 1000L, _local) : (RejoinToken?)null;
                    if (State == SessionState.Reconnecting) { var target = st == SessionState.Loading || st == SessionState.InShift || st == SessionState.Results ? st : SessionState.Lobby; SetState(target); } else SetState(SessionState.Lobby);
                    return;
                }
                case NetMessageKind.Reject: { var why = (LeaveReason)r.U8(); LastLeaveReason = why; return; }          // transport disconnect follows
                case NetMessageKind.Ready: ApplyRoster(r); return;
                case NetMessageKind.VoteKick:
                {
                    var target = new PlayerId(r.U64()); int votes = r.U8(), needed = r.U8();
                    if (!r.Ok || !r.AtEnd) { ProtocolViolation?.Invoke(ErrorCode.Malformed, "vote"); return; }
                    VoteKickProgress?.Invoke(target, votes, needed); return;
                }
                case NetMessageKind.StartShift:
                    LastShift = DecShift(r); if (!r.Ok) { ProtocolViolation?.Invoke(ErrorCode.Malformed, "shift"); return; }
                    if (State == SessionState.Lobby) { SetState(SessionState.Loading); SetState(SessionState.InShift); } return;
                case NetMessageKind.EndShift: if (State == SessionState.InShift) SetState(SessionState.Results); return;
                case NetMessageKind.Kick: LastLeaveReason = LeaveReason.Kicked; return;
                case NetMessageKind.Heartbeat: return;
                case NetMessageKind.HostMirrorCheckpoint: Dispatch(PlayerId.None, env, payload); return;
                default:
                    if ((ushort)env.Kind >= 32 && (ushort)env.Kind < 96) { Dispatch(PlayerId.None, env, payload); return; }
                    ProtocolViolation?.Invoke(ErrorCode.Denied, "unexpected " + env.Kind); return;
            }
        }

        void ApplyRoster(ByteReader r)
        {
            var hostState = (SessionState)r.U8(); int n = r.U8(); var nl = new List<Member>(); if (n > 8) { ProtocolViolation?.Invoke(ErrorCode.Malformed, "roster size"); return; }
            for (int i = 0; i < n; i++) { var m = new Member { Id = new PlayerId(r.U64()), Name = r.Str(), Host = r.Bool(), Ready = r.Bool(), Connected = r.Bool() }; nl.Add(m); }
            if (!r.Ok || !r.AtEnd) { ProtocolViolation?.Invoke(ErrorCode.Malformed, "roster"); return; }
            var old = new Dictionary<ulong, Member>(); foreach (var m in _members) old[m.Id.Value] = m;
            _members.Clear(); _members.AddRange(nl);
            foreach (var m in nl) { if (m.Id == _local) continue; bool wasHere = old.TryGetValue(m.Id.Value, out var o) && o.Connected; if (m.Connected && !wasHere) PlayerJoined?.Invoke(Info(m)); }
            foreach (var kv in old) { if (kv.Value.Id == _local) continue; bool still = nl.Exists(x => x.Id.Value == kv.Key && x.Connected); if (kv.Value.Connected && !still) PlayerLeft?.Invoke(kv.Value.Id, LeaveReason.Local); }
            PlayerCountChanged?.Invoke(PlayerCount);
            if (hostState == SessionState.Lobby && (State == SessionState.Results)) SetState(SessionState.Lobby);
        }

        void Dispatch(PlayerId from, NetEnvelope env, byte[] payload)
        {
            if (!_handlers.TryGetValue(env.Kind, out var l)) return;
            foreach (var h in l.ToArray()) h(from, env, new ArraySegment<byte>(payload));
        }

        /// <summary>Host: the token of the player who dropped last (the player already has it; this is for tests and diagnostics).</summary>
        public RejoinToken? LastIssuedToken => SendTokenLater;
    }
}