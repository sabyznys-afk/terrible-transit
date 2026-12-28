using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    /// <summary>
    /// A real network transport over UDP for LAN and development play: connection handshake, the four delivery classes,
    /// retransmission, keep-alive and timeouts. No encryption and no NAT traversal; the shipping transport is Steam (A01).
    /// A peer id of the host is its address: <see cref="Address"/>. Everything happens on the thread that calls Poll().
    /// Statistics: the byte rates are the datagrams of the last full second (this protocol's headers, resends, acks and
    /// keep-alive included; UDP/IP headers not), 0 during the first. LossPercent is the share of our keep-alive pings the peer
    /// did not get, over the last 40 (ten seconds): a sample of the outgoing direction only, 0 until 20 can be judged.
    /// </summary>
    public sealed class UdpTransport : ITransportAdapter, IPeerIdentity
    {
        const byte Magic0 = 0x54, Magic1 = 0x54;
        enum Kind : byte { Connect = 1, Accept = 2, Reject = 3, Data = 4, Ack = 5, Ping = 6, Pong = 7, Bye = 8 }
        const int ProtocolVersion = 2, ResendFloorMs = 60, PingEveryMs = 250, ConnectRetryMs = 200, MaxUnacked = 4096, MaxReorder = 4096;
        const int RateWindowMs = 1000, LossWindowPings = 40, LossMinPings = 20;

        sealed class Pending { public byte[] Packet; public long SentAt; }
        sealed class Peer
        {
            public ulong Id; public IPEndPoint End; public long LastHeard, LastPing; public float Rtt = 50f; public int Retransmits;
            public long RateFrom, SentBytes, RecvBytes; public int SentPerSec, RecvPerSec;
            public uint PingsSent, PingsHeard; public float Loss;
            public readonly Queue<(uint Sent, uint Heard)> Echoes = new Queue<(uint Sent, uint Heard)>();    // what the peer said it had of our pings
            public readonly uint[] SendSeq = new uint[4];
            public readonly Dictionary<uint, Pending>[] Unacked = { new Dictionary<uint, Pending>(), new Dictionary<uint, Pending>() };
            public uint NextOrdered = 1; public readonly Dictionary<uint, byte[]> Early = new Dictionary<uint, byte[]>();
            public uint UnorderedFloor = 1; public readonly HashSet<uint> UnorderedSeen = new HashSet<uint>();
            public uint LastSequenced;
        }

        readonly int _listenPort; readonly IPAddress _advertise; readonly Func<long> _clock;
        readonly Dictionary<ulong, Peer> _peers = new Dictionary<ulong, Peer>();
        readonly Queue<Action> _events = new Queue<Action>();
        readonly byte[] _buffer = new byte[2048];
        Socket _socket; TransportConfig _config; ulong _hostAddress, _nextClientId; long _connectStarted, _connectSent;

        /// <summary>Test hook: share of outgoing datagrams thrown away, 0..1.</summary>
        public float SimulatedLoss; DeterministicRng _loss = new DeterministicRng(7);
        /// <summary>Test hooks: every outgoing datagram waits this long, plus up to the jitter (so datagrams can overtake each other).</summary>
        public int SimulatedDelayMs, SimulatedJitterMs;
        readonly List<(long At, byte[] Packet, IPEndPoint To)> _held = new List<(long, byte[], IPEndPoint)>();
        bool _closing;

        public TransportState State { get; private set; } = TransportState.Idle;
        public ulong LocalPeerId { get; private set; }
        public bool IsHost { get; private set; }
        public int ConnectedPeerCount => _peers.Count;
        /// <summary>UDP port actually bound (useful when asking for port 0).</summary>
        public int Port => _socket == null ? 0 : ((IPEndPoint)_socket.LocalEndPoint).Port;

        public event Action<ulong> PeerConnected;
        public event Action<ulong, DisconnectReason> PeerDisconnected;
        public event Action<ulong, NetChannel, ArraySegment<byte>> DataReceived;

        public UdpTransport(int listenPort = 0, IPAddress advertise = null, Func<long> clockMs = null)
        {
            _listenPort = listenPort; _advertise = advertise ?? IPAddress.Loopback;
            if (clockMs == null) { var watch = Stopwatch.StartNew(); clockMs = () => watch.ElapsedMilliseconds; }
            _clock = clockMs;
        }

        /// <summary>An IPv4 address and port packed into a peer id / session ticket.</summary>
        public static ulong Address(IPAddress ip, int port)
        {
            var b = ip.GetAddressBytes();
            if (b.Length != 4) throw new ArgumentException("IPv4 only", nameof(ip));
            return ((ulong)b[0] << 40) | ((ulong)b[1] << 32) | ((ulong)b[2] << 24) | ((ulong)b[3] << 16) | (ushort)port;
        }

        public static IPEndPoint EndPointOf(ulong address) =>
            new IPEndPoint(new IPAddress(new[] { (byte)(address >> 40), (byte)(address >> 32), (byte)(address >> 24), (byte)(address >> 16) }), (int)(address & 0xFFFF));

        Result Open(int port)
        {
            try
            {
                _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 };
                _socket.Bind(new IPEndPoint(IPAddress.IsLoopback(_advertise) ? IPAddress.Loopback : IPAddress.Any, port));
                return Result.Ok;
            }
            catch (SocketException e) { _socket?.Close(); _socket = null; return Result.Fail(ErrorCode.InvalidState, "socket: " + e.SocketErrorCode); }
        }

        public Result StartHost(TransportConfig config)
        {
            if (State != TransportState.Idle) return Result.Fail(ErrorCode.InvalidState, "not idle");
            if (config.MaxPeers < 1 || config.MaxPeers > 7) return Result.Fail(ErrorCode.InvalidArgument, "MaxPeers");
            var r = Open(_listenPort); if (!r.IsOk) return r;
            _config = config; IsHost = true; LocalPeerId = Address(_advertise, Port); _nextClientId = 1; State = TransportState.Running;
            return Result.Ok;
        }

        public Result Connect(ulong hostAddress, TransportConfig config)
        {
            if (State != TransportState.Idle) return Result.Fail(ErrorCode.InvalidState, "not idle");
            if ((hostAddress & 0xFFFF) == 0) return Result.Fail(ErrorCode.InvalidArgument, "address");
            var r = Open(0); if (!r.IsOk) return r;
            _config = config; IsHost = false; _hostAddress = hostAddress; _connectStarted = _clock(); _connectSent = long.MinValue / 2; State = TransportState.Starting;
            return Result.Ok;
        }

        public void Shutdown()
        {
            if (State == TransportState.Idle) return;
            var reason = IsHost ? DisconnectReason.HostShutdown : DisconnectReason.Local;
            _closing = true; _held.Clear();                       // goodbyes are not held back
            foreach (var p in _peers.Values)
            {
                for (int i = 0; i < 3; i++) Write(p.End, Kind.Bye, new[] { (byte)reason });       // no reply is waited for, so say it three times
                ulong id = p.Id; _events.Enqueue(() => PeerDisconnected?.Invoke(id, DisconnectReason.Local));
            }
            Close();
        }

        void Close()
        {
            _peers.Clear(); _held.Clear(); _closing = false; _socket?.Close(); _socket = null; LocalPeerId = 0; IsHost = false; State = TransportState.Idle;
        }

        public Result Send(ulong peerId, NetChannel channel, ArraySegment<byte> payload)
        {
            if (State != TransportState.Running) return Result.Fail(ErrorCode.InvalidState, "not running");
            if (!_peers.TryGetValue(peerId, out var p)) return Result.Fail(ErrorCode.NotFound, "peer");
            if (payload.Count > _config.MaxPacketBytes) return Result.Fail(ErrorCode.Oversize, "payload");
            int c = (int)channel;
            uint seq = ++p.SendSeq[c];
            var body = new byte[5 + payload.Count];
            body[0] = (byte)channel; Put(body, 1, seq);
            if (payload.Count > 0) Buffer.BlockCopy(payload.Array, payload.Offset, body, 5, payload.Count);
            var packet = Frame(Kind.Data, body);
            if (c < 2)
            {
                if (p.Unacked[c].Count >= MaxUnacked) return Result.Fail(ErrorCode.InvalidState, "send queue full");
                p.Unacked[c][seq] = new Pending { Packet = packet, SentAt = _clock() };
            }
            Raw(p.End, packet);
            return Result.Ok;
        }

        public void Disconnect(ulong peerId, DisconnectReason reason)
        {
            if (!_peers.TryGetValue(peerId, out var p)) return;
            for (int i = 0; i < 3; i++) Write(p.End, Kind.Bye, new[] { (byte)reason });
            _peers.Remove(peerId);
            _events.Enqueue(() => PeerDisconnected?.Invoke(peerId, DisconnectReason.Local));
        }

        /// <summary>The peer's IP address. Null on this machine itself, where every player shares one.</summary>
        public string IdentityOf(ulong peerId) =>
            _peers.TryGetValue(peerId, out var p) && !IPAddress.IsLoopback(p.End.Address) ? p.End.Address.ToString() : null;

        public bool TryGetStats(ulong peerId, out TransportStats stats)
        {
            stats = default;
            if (!_peers.TryGetValue(peerId, out var p)) return false;
            stats.RttMs = p.Rtt; stats.Retransmits = p.Retransmits; stats.QueuedBytes = p.Unacked[0].Count + p.Unacked[1].Count;
            stats.BytesSentPerSec = p.SentPerSec; stats.BytesRecvPerSec = p.RecvPerSec; stats.LossPercent = p.Loss;
            return true;
        }

        public void Poll()
        {
            if (_held.Count > 0) Release();
            if (_socket != null) Receive();
            if (_socket != null) Maintain();
            while (_events.Count > 0) _events.Dequeue().Invoke();
        }

        void Receive()
        {
            for (int guard = 0; guard < 1024 && _socket != null; guard++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try { if (_socket.Available <= 0) return; n = _socket.ReceiveFrom(_buffer, ref from); }
                catch (SocketException) { continue; }          // Windows reports a closed remote port here; the timeout handles it
                if (n < 3 || _buffer[0] != Magic0 || _buffer[1] != Magic1) continue;
                var body = new byte[n - 3]; Buffer.BlockCopy(_buffer, 3, body, 0, body.Length);
                Handle((Kind)_buffer[2], body, (IPEndPoint)from);
            }
        }

        Peer PeerAt(IPEndPoint end)
        {
            foreach (var p in _peers.Values) if (p.End.Equals(end)) return p;
            return null;
        }

        void Handle(Kind kind, byte[] body, IPEndPoint from)
        {
            var peer = PeerAt(from);
            if (kind == Kind.Connect)
            {
                if (!IsHost || body.Length != 1 || body[0] != ProtocolVersion) return;
                if (peer == null)
                {
                    if (_peers.Count >= _config.MaxPeers) { Write(from, Kind.Reject, new byte[0]); return; }
                    peer = new Peer { Id = _nextClientId++, End = from, LastHeard = _clock(), RateFrom = _clock() };
                    _peers[peer.Id] = peer;
                    ulong id = peer.Id; _events.Enqueue(() => PeerConnected?.Invoke(id));
                }
                var accept = new byte[8]; Put(accept, 0, (uint)peer.Id); Put(accept, 4, (uint)(peer.Id >> 32));
                Write(from, Kind.Accept, accept);
                return;
            }
            if (!IsHost && State == TransportState.Starting && (kind == Kind.Accept || kind == Kind.Reject))
            {
                if (!from.Equals(EndPointOf(_hostAddress))) return;
                ulong host = _hostAddress;
                if (kind == Kind.Reject) { Close(); _events.Enqueue(() => PeerDisconnected?.Invoke(host, DisconnectReason.Kicked)); return; }
                if (body.Length != 8) return;
                LocalPeerId = Get(body, 0) | ((ulong)Get(body, 4) << 32); State = TransportState.Running;
                _peers[host] = new Peer { Id = host, End = from, LastHeard = _clock(), RateFrom = _clock() };
                _events.Enqueue(() => PeerConnected?.Invoke(host));
                return;
            }
            if (peer == null) return;                        // strangers are ignored
            peer.LastHeard = _clock(); peer.RecvBytes += body.Length + 3;
            switch (kind)
            {
                case Kind.Ping: OnPing(peer, body); break;
                case Kind.Pong:
                    if (body.Length == 4 || body.Length == 12) peer.Rtt = peer.Rtt * 0.8f + Math.Max(0, (int)((uint)_clock() - Get(body, 0))) * 0.2f;
                    if (body.Length == 12) OnEcho(peer, Get(body, 4), Get(body, 8));
                    break;
                case Kind.Ack: if (body.Length == 5 && body[0] < 2) peer.Unacked[body[0]].Remove(Get(body, 1)); break;
                case Kind.Bye:
                    var why = body.Length == 1 ? (DisconnectReason)body[0] : DisconnectReason.Remote;
                    if (why == DisconnectReason.Local) why = DisconnectReason.Remote;
                    Drop(peer, why); break;
                case Kind.Data: OnData(peer, body); break;
            }
        }

        // a ping is the sender's clock and its number; the answer adds how many of them have arrived here
        void OnPing(Peer p, byte[] body)
        {
            if (body.Length != 8) { Write(p.End, Kind.Pong, body); return; }
            var pong = new byte[12]; Buffer.BlockCopy(body, 0, pong, 0, 8); Put(pong, 8, ++p.PingsHeard);
            Write(p.End, Kind.Pong, pong);
        }

        // both counts only grow, so an answer lost on its way back costs nothing: the next one carries the totals
        static void OnEcho(Peer p, uint sent, uint heard)
        {
            if (sent > p.PingsSent) return;
            uint newest = 0;
            foreach (var e in p.Echoes) newest = e.Sent;
            if (p.Echoes.Count > 0 && sent <= newest) return;          // overtaken on the way
            p.Echoes.Enqueue((sent, heard));
            while (p.Echoes.Count > 1 && sent - p.Echoes.Peek().Sent > LossWindowPings) p.Echoes.Dequeue();
            var first = p.Echoes.Peek();
            long asked = sent - first.Sent, arrived = (long)heard - first.Heard;
            if (asked >= LossMinPings) p.Loss = Math.Min(100f, Math.Max(0f, 100f * (asked - arrived) / asked));
        }

        void OnData(Peer p, byte[] body)
        {
            if (body.Length < 5 || body[0] > 3) return;
            var channel = (NetChannel)body[0]; uint seq = Get(body, 1);
            var data = new byte[body.Length - 5]; Buffer.BlockCopy(body, 5, data, 0, data.Length);
            if (body[0] < 2)
            {
                if (seq >= (channel == NetChannel.ReliableOrdered ? p.NextOrdered : p.UnorderedFloor) + MaxReorder) return;     // too far ahead: no ack, it will come again
                var ack = new byte[5]; ack[0] = body[0]; Put(ack, 1, seq); Write(p.End, Kind.Ack, ack);
            }
            switch (channel)
            {
                case NetChannel.ReliableOrdered:
                    if (seq < p.NextOrdered || p.Early.ContainsKey(seq)) return;
                    p.Early[seq] = data;
                    while (p.Early.TryGetValue(p.NextOrdered, out var next)) { p.Early.Remove(p.NextOrdered); p.NextOrdered++; Deliver(p.Id, channel, next); }
                    break;
                case NetChannel.ReliableUnordered:
                    if (seq < p.UnorderedFloor || seq >= p.UnorderedFloor + MaxReorder || !p.UnorderedSeen.Add(seq)) return;
                    while (p.UnorderedSeen.Remove(p.UnorderedFloor)) p.UnorderedFloor++;
                    Deliver(p.Id, channel, data);
                    break;
                case NetChannel.UnreliableSequenced:
                    if (seq <= p.LastSequenced) return;
                    p.LastSequenced = seq; Deliver(p.Id, channel, data);
                    break;
                default:
                    Deliver(p.Id, channel, data);
                    break;
            }
        }

        void Deliver(ulong id, NetChannel channel, byte[] data) => _events.Enqueue(() => DataReceived?.Invoke(id, channel, new ArraySegment<byte>(data)));

        void Drop(Peer p, DisconnectReason reason)
        {
            if (!_peers.Remove(p.Id)) return;
            ulong id = p.Id; _events.Enqueue(() => PeerDisconnected?.Invoke(id, reason));
            if (!IsHost) Close();
        }

        void Maintain()
        {
            long now = _clock();
            if (State == TransportState.Starting)
            {
                if (now - _connectStarted > _config.ConnectTimeoutMs)
                {
                    ulong host = _hostAddress; Close(); _events.Enqueue(() => PeerDisconnected?.Invoke(host, DisconnectReason.Timeout)); return;
                }
                if (now - _connectSent >= ConnectRetryMs) { _connectSent = now; Write(EndPointOf(_hostAddress), Kind.Connect, new[] { (byte)ProtocolVersion }); }
                return;
            }
            foreach (var p in new List<Peer>(_peers.Values))
            {
                if (now - p.LastHeard > _config.IdleTimeoutMs) { Drop(p, DisconnectReason.Timeout); if (_socket == null) return; continue; }
                long span = now - p.RateFrom;
                if (span >= RateWindowMs)
                {
                    p.SentPerSec = (int)(p.SentBytes * 1000 / span); p.RecvPerSec = (int)(p.RecvBytes * 1000 / span);
                    p.SentBytes = p.RecvBytes = 0; p.RateFrom = now;
                }
                if (now - p.LastPing >= PingEveryMs) { p.LastPing = now; var ping = new byte[8]; Put(ping, 0, (uint)now); Put(ping, 4, ++p.PingsSent); Write(p.End, Kind.Ping, ping); }
                long wait = Math.Max(ResendFloorMs, (long)(p.Rtt * 1.5f));
                foreach (var queue in p.Unacked)
                    foreach (var pending in queue.Values)
                        if (now - pending.SentAt >= wait) { pending.SentAt = now; p.Retransmits++; Raw(p.End, pending.Packet); }
            }
        }

        static byte[] Frame(Kind kind, byte[] body)
        {
            var packet = new byte[3 + body.Length];
            packet[0] = Magic0; packet[1] = Magic1; packet[2] = (byte)kind;
            Buffer.BlockCopy(body, 0, packet, 3, body.Length);
            return packet;
        }

        void Write(IPEndPoint to, Kind kind, byte[] body) => Raw(to, Frame(kind, body));

        void Raw(IPEndPoint to, byte[] packet)
        {
            if (_socket == null) return;
            var peer = PeerAt(to);
            if (peer != null) peer.SentBytes += packet.Length;       // counted whether or not the network then loses it
            if (SimulatedLoss > 0f && _loss.NextFloat() < SimulatedLoss) return;
            if (!_closing && (SimulatedDelayMs > 0 || SimulatedJitterMs > 0))
            {
                _held.Add((_clock() + SimulatedDelayMs + (long)(_loss.NextFloat() * SimulatedJitterMs), packet, to));
                return;
            }
            Put(to, packet);
        }

        void Put(IPEndPoint to, byte[] packet)
        {
            try { _socket.SendTo(packet, to); }
            catch (SocketException) { }                       // full buffer or unreachable: same as a lost datagram
        }

        void Release()
        {
            long now = _clock(); int keep = 0;
            for (int i = 0; i < _held.Count; i++)
            {
                var h = _held[i];
                if (h.At <= now) { if (_socket != null) Put(h.To, h.Packet); }
                else _held[keep++] = h;
            }
            _held.RemoveRange(keep, _held.Count - keep);
        }

        static void Put(byte[] d, int at, uint v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
        static uint Get(byte[] d, int at) => d[at] | ((uint)d[at + 1] << 8) | ((uint)d[at + 2] << 16) | ((uint)d[at + 3] << 24);
    }
}
