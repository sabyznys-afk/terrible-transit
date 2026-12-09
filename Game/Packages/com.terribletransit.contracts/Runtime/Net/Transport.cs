using System;

namespace TerribleTransit.Contracts
{
    public enum TransportState { Idle, Starting, Running, Stopping, Faulted }

    /// <summary>Delivery classes. Every transport must implement all four (Steam: k_nSteamNetworkingSend_*; UTP: pipelines).</summary>
    public enum NetChannel : byte
    {
        ReliableOrdered = 0,     // RPC-like intents, lobby, rewards, saves
        ReliableUnordered = 1,   // events, pings
        UnreliableSequenced = 2, // state snapshots: newer replaces older; stale dropped by receiver
        Unreliable = 3           // voice-adjacent, cosmetic
    }

    public enum DisconnectReason : byte { Local = 0, Remote = 1, Timeout = 2, Kicked = 3, VersionMismatch = 4, TransportError = 5, HostShutdown = 6, Malformed = 7, RateLimited = 8 }

    public struct TransportConfig
    {
        public int MaxPeers;            // remote peers the host accepts (players-1): 1..7
        public int MaxPacketBytes;      // payload MTU; default 1200. Larger messages are fragmented ABOVE the transport (see Protocol.ChunkHeader)
        public int ConnectTimeoutMs;    // default 10_000
        public int IdleTimeoutMs;       // no packets from a peer for this long => PeerDisconnected(Timeout). default 10_000
        public static TransportConfig Default => new TransportConfig { MaxPeers = 7, MaxPacketBytes = 1200, ConnectTimeoutMs = 10000, IdleTimeoutMs = 10000 };
    }

    public struct TransportStats
    {
        public float RttMs;
        public float LossPercent;          // sender-observed, 0..100
        public int BytesSentPerSec;        // payload+protocol overhead as seen by the transport (S-05 needs this, not payload-only)
        public int BytesRecvPerSec;
        public int QueuedBytes;
        public int Retransmits;            // cumulative
    }

    /// <summary>
    /// Raw byte transport. Implementations: UnityTransport (dev/loopback), Steam (S-01 winner), LoopbackTransport (tests).
    /// LIFECYCLE: Idle -> Starting -> Running -> Stopping -> Idle; Faulted is terminal until Shutdown() (which returns to Idle).
    /// THREADING: all methods and events on the Unity main thread. Events are raised ONLY from Poll(); never from a worker thread.
    /// OWNERSHIP: Send() copies the payload before returning (caller may reuse the buffer). The ArraySegment given to
    ///   DataReceived is valid only during the callback; copy it if you need it later.
    /// ERRORS: no exceptions for expected failures; see Result. Send to an unknown/disconnected peer => NotFound. Oversize => Oversize.
    /// </summary>
    public interface ITransportAdapter
    {
        TransportState State { get; }
        /// <summary>0 until Running. Host is always its own peer id (non-zero) and is stable for the session.</summary>
        ulong LocalPeerId { get; }
        bool IsHost { get; }
        int ConnectedPeerCount { get; }

        Result StartHost(TransportConfig config);                       // InvalidState unless Idle
        /// <summary>Begins connecting; success is signalled by PeerConnected(hostPeerId), failure by PeerDisconnected(hostPeerId, reason).</summary>
        Result Connect(ulong hostAddress, TransportConfig config);      // InvalidState unless Idle
        void Shutdown();                                                // idempotent; raises PeerDisconnected(HostShutdown/Local) for each peer
        Result Send(ulong peerId, NetChannel channel, ArraySegment<byte> payload);
        void Disconnect(ulong peerId, DisconnectReason reason);
        void Poll();
        bool TryGetStats(ulong peerId, out TransportStats stats);

        event Action<ulong> PeerConnected;
        event Action<ulong, DisconnectReason> PeerDisconnected;
        event Action<ulong, NetChannel, ArraySegment<byte>> DataReceived;
    }
}
