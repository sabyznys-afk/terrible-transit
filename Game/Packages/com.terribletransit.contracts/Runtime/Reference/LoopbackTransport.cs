using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts.Reference
{
    /// <summary>
    /// In-memory network for tests and the A09 emulation harness base. Deterministic: latency is counted in Poll() ticks,
    /// loss uses DeterministicRng. One Poll() = MsPerPoll milliseconds of simulated time (default 33 ms).
    /// Reliable channels are never dropped; Unreliable* channels are dropped with LossPercent.
    /// </summary>
    public sealed class LoopbackNetwork
    {
        public int LatencyPolls = 0;
        public double LossPercent = 0;
        public int MsPerPoll = 33;
        internal readonly DeterministicRng Rng = new DeterministicRng(0xC0FFEE);
        internal readonly Dictionary<ulong, LoopbackTransport> Endpoints = new Dictionary<ulong, LoopbackTransport>();
        private ulong _next = 100;
        internal ulong Register(LoopbackTransport t) { ulong id = _next++; Endpoints[id] = t; return id; }
        internal void Unregister(ulong id) { Endpoints.Remove(id); }
        public LoopbackTransport CreateEndpoint() => new LoopbackTransport(this);
    }

    public sealed class LoopbackTransport : ITransportAdapter
    {
        private enum PK { Connect, Accept, Disconnect, Data, Heartbeat }
        private sealed class Packet { public PK Kind; public ulong From; public NetChannel Channel; public byte[] Data; public DisconnectReason Reason; public int DeliverAtPoll; }
        private sealed class PeerState { public int LastRecvPoll; }

        private readonly LoopbackNetwork _net;
        private readonly List<Packet> _inbox = new List<Packet>();
        private readonly Dictionary<ulong, PeerState> _peers = new Dictionary<ulong, PeerState>();
        private readonly Queue<Action> _events = new Queue<Action>();
        private TransportConfig _cfg;
        private int _poll;
        private bool _crashed;
        private ulong _hostAddress;

        public LoopbackTransport(LoopbackNetwork net) { _net = net; }

        public TransportState State { get; private set; } = TransportState.Idle;
        public ulong LocalPeerId { get; private set; }
        public bool IsHost { get; private set; }
        public int ConnectedPeerCount => _peers.Count;
        public event Action<ulong> PeerConnected;
        public event Action<ulong, DisconnectReason> PeerDisconnected;
        public event Action<ulong, NetChannel, ArraySegment<byte>> DataReceived;

        public Result StartHost(TransportConfig config)
        {
            if (State != TransportState.Idle) return Result.Fail(ErrorCode.InvalidState, "not idle");
            if (config.MaxPeers < 1 || config.MaxPeers > 7) return Result.Fail(ErrorCode.InvalidArgument, "MaxPeers");
            _cfg = config; LocalPeerId = _net.Register(this); IsHost = true; State = TransportState.Running; return Result.Ok;
        }

        public Result Connect(ulong hostAddress, TransportConfig config)
        {
            if (State != TransportState.Idle) return Result.Fail(ErrorCode.InvalidState, "not idle");
            _cfg = config; LocalPeerId = _net.Register(this); IsHost = false; State = TransportState.Starting; _hostAddress = hostAddress;
            if (!_net.Endpoints.TryGetValue(hostAddress, out var host) || !host.IsHost || host.State != TransportState.Running)
            { _events.Enqueue(() => PeerDisconnected?.Invoke(hostAddress, DisconnectReason.TransportError)); _net.Unregister(LocalPeerId); LocalPeerId = 0; State = TransportState.Idle; return Result.Ok; }
            Deliver(hostAddress, new Packet { Kind = PK.Connect });
            return Result.Ok;
        }

        public void Shutdown()
        {
            if (State == TransportState.Idle && _peers.Count == 0) return;
            var reason = IsHost ? DisconnectReason.HostShutdown : DisconnectReason.Local;
            foreach (var p in new List<ulong>(_peers.Keys))
            { Deliver(p, new Packet { Kind = PK.Disconnect, Reason = reason }); ulong peer = p; _events.Enqueue(() => PeerDisconnected?.Invoke(peer, DisconnectReason.Local)); }
            _peers.Clear(); if (LocalPeerId != 0) _net.Unregister(LocalPeerId);
            LocalPeerId = 0; IsHost = false; State = TransportState.Idle;
        }

        /// <summary>Test hook: vanish without telling anyone (process kill / cable pull). Peers detect via IdleTimeoutMs.</summary>
        public void SimulateCrash() { _crashed = true; _net.Unregister(LocalPeerId); _peers.Clear(); State = TransportState.Idle; LocalPeerId = 0; }

        public Result Send(ulong peerId, NetChannel channel, ArraySegment<byte> payload)
        {
            if (State != TransportState.Running) return Result.Fail(ErrorCode.InvalidState, "not running");
            if (!_peers.ContainsKey(peerId)) return Result.Fail(ErrorCode.NotFound, "peer");
            if (payload.Count > _cfg.MaxPacketBytes) return Result.Fail(ErrorCode.Oversize, "payload");
            bool unreliable = channel == NetChannel.Unreliable || channel == NetChannel.UnreliableSequenced;
            if (unreliable && _net.LossPercent > 0 && _net.Rng.NextFloat() * 100.0 < _net.LossPercent) return Result.Ok; // silently lost, like UDP
            var copy = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, copy, 0, payload.Count);
            Deliver(peerId, new Packet { Kind = PK.Data, Channel = channel, Data = copy });
            return Result.Ok;
        }

        public void Disconnect(ulong peerId, DisconnectReason reason)
        {
            if (!_peers.Remove(peerId)) return;
            Deliver(peerId, new Packet { Kind = PK.Disconnect, Reason = reason });
            _events.Enqueue(() => PeerDisconnected?.Invoke(peerId, DisconnectReason.Local));
        }

        public bool TryGetStats(ulong peerId, out TransportStats stats)
        {
            stats = default; if (!_peers.ContainsKey(peerId)) return false;
            stats.RttMs = 2f * _net.LatencyPolls * _net.MsPerPoll; stats.LossPercent = (float)_net.LossPercent; return true;
        }

        public void Poll()
        {
            if (_crashed) return;
            _poll++;
            // deliver due packets in arrival order
            for (int i = 0; i < _inbox.Count;)
            {
                var p = _inbox[i];
                if (p.DeliverAtPoll > _poll) { i++; continue; }
                _inbox.RemoveAt(i);
                Handle(p);
            }
            // heartbeats + idle timeout
            if (State == TransportState.Running)
            {
                if (_poll % 5 == 0) foreach (var peer in _peers.Keys) Deliver(peer, new Packet { Kind = PK.Heartbeat });
                int idlePolls = Math.Max(1, _cfg.IdleTimeoutMs / _net.MsPerPoll);
                foreach (var kv in new List<KeyValuePair<ulong, PeerState>>(_peers))
                    if (_poll - kv.Value.LastRecvPoll > idlePolls) { _peers.Remove(kv.Key); ulong peer = kv.Key; _events.Enqueue(() => PeerDisconnected?.Invoke(peer, DisconnectReason.Timeout)); }
            }
            while (_events.Count > 0) _events.Dequeue().Invoke();
        }

        private void Deliver(ulong to, Packet p)
        {
            if (!_net.Endpoints.TryGetValue(to, out var target)) return;
            p.From = LocalPeerId; p.DeliverAtPoll = target._poll + _net.LatencyPolls + (_net.LatencyPolls == 0 ? 1 : 0);
            target._inbox.Add(p);
        }

        private void Handle(Packet p)
        {
            if (_peers.TryGetValue(p.From, out var ps)) ps.LastRecvPoll = _poll;
            switch (p.Kind)
            {
                case PK.Connect:
                    if (!IsHost || State != TransportState.Running) { Deliver(p.From, new Packet { Kind = PK.Disconnect, Reason = DisconnectReason.TransportError }); break; }
                    if (_peers.Count >= _cfg.MaxPeers) { Deliver(p.From, new Packet { Kind = PK.Disconnect, Reason = DisconnectReason.Remote }); break; }
                    _peers[p.From] = new PeerState { LastRecvPoll = _poll };
                    Deliver(p.From, new Packet { Kind = PK.Accept });
                    ulong newPeer = p.From; _events.Enqueue(() => PeerConnected?.Invoke(newPeer));
                    break;
                case PK.Accept:
                    if (State != TransportState.Starting) break;
                    State = TransportState.Running; _peers[p.From] = new PeerState { LastRecvPoll = _poll };
                    ulong host = p.From; _events.Enqueue(() => PeerConnected?.Invoke(host));
                    break;
                case PK.Disconnect:
                    bool known = _peers.Remove(p.From);
                    if (State == TransportState.Starting) { State = TransportState.Idle; _net.Unregister(LocalPeerId); LocalPeerId = 0; known = true; }
                    if (known) { ulong who = p.From; var r = p.Reason; _events.Enqueue(() => PeerDisconnected?.Invoke(who, r)); }
                    break;
                case PK.Data:
                    if (!_peers.ContainsKey(p.From)) break;
                    ulong from = p.From; var ch = p.Channel; var data = p.Data;
                    _events.Enqueue(() => DataReceived?.Invoke(from, ch, new ArraySegment<byte>(data)));
                    break;
            }
        }
    }
}
