using System;

namespace TerribleTransit.Contracts
{
    /// <summary>Message kinds. Numeric values are wire format: append only. Ranges: 0-31 session, 32-95 gameplay, 96-127 diagnostics.</summary>
    public enum NetMessageKind : ushort
    {
        Hello = 1, HelloAck = 2, Reject = 3, Ready = 4, StartShift = 5, EndShift = 6, Kick = 7, RejoinRequest = 8, RejoinAck = 9,
        SnapshotChunk = 10, SnapshotRequest = 11, Heartbeat = 12, ChannelAck = 13, HostMirrorCheckpoint = 14,
        PlayerInput = 32, PlayerState = 33, BusState = 34, ObjectState = 35, PassengerState = 36, GrabIntent = 37, ThrowIntent = 38,
        StationOperate = 39, Ping = 40, Reward = 41, EventStarted = 42, EventEnded = 43, VoteKick = 44, Chat = 45, BagState = 46,
        DesyncHash = 96, DiagnosticsDump = 97
    }

    /// <summary>
    /// Fixed 12-byte header (little-endian): magic 'T'(0x54) | protocol(1) | kind(2) | length(2, payload bytes) | seq(2) | tick(4).
    /// Every inbound message MUST pass EnvelopeValidator before any handler sees it (security task A12, F-024).
    /// </summary>
    public readonly struct NetEnvelope
    {
        public const int HeaderSize = 12;
        public const byte Magic = 0x54;
        public readonly byte Protocol;
        public readonly NetMessageKind Kind;
        public readonly ushort PayloadLength;
        public readonly ushort Sequence;
        public readonly uint Tick;
        public NetEnvelope(byte protocol, NetMessageKind kind, ushort len, ushort seq, uint tick)
        { Protocol = protocol; Kind = kind; PayloadLength = len; Sequence = seq; Tick = tick; }

        public static byte[] Encode(NetMessageKind kind, ushort seq, uint tick, byte[] payload)
        {
            payload ??= Array.Empty<byte>();
            if (payload.Length > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(payload));
            var buf = new byte[HeaderSize + payload.Length];
            buf[0] = Magic; buf[1] = ContractVersion.WireProtocol;
            buf[2] = (byte)((ushort)kind & 0xFF); buf[3] = (byte)((ushort)kind >> 8);
            buf[4] = (byte)(payload.Length & 0xFF); buf[5] = (byte)(payload.Length >> 8);
            buf[6] = (byte)(seq & 0xFF); buf[7] = (byte)(seq >> 8);
            buf[8] = (byte)tick; buf[9] = (byte)(tick >> 8); buf[10] = (byte)(tick >> 16); buf[11] = (byte)(tick >> 24);
            Buffer.BlockCopy(payload, 0, buf, HeaderSize, payload.Length);
            return buf;
        }
    }

    /// <summary>Pure validator: never throws on hostile input, never allocates on the failure path beyond the Result string.</summary>
    public static class EnvelopeValidator
    {
        /// <summary>Per-kind maximum payload. Anything not listed is capped at DefaultMaxPayload. Snapshots travel as SnapshotChunk (&lt;= MaxChunkPayload).</summary>
        public const int DefaultMaxPayload = 256;
        public const int MaxChunkPayload = 1100;       // fits MaxPacketBytes 1200 with header
        public const int MaxSnapshotBytes = 250 * 1024; // F-020 late join full-state <= 250 KB

        public static int MaxPayloadFor(NetMessageKind k)
        {
            switch (k)
            {
                case NetMessageKind.SnapshotChunk: return MaxChunkPayload;
                case NetMessageKind.HostMirrorCheckpoint: return MaxChunkPayload;
                case NetMessageKind.PassengerState: return 1000;
                case NetMessageKind.ObjectState: return 1000;
                case NetMessageKind.BagState: return 1000;
                case NetMessageKind.DiagnosticsDump: return 1000;
                case NetMessageKind.Chat: return 200;
                default: return DefaultMaxPayload;
            }
        }

        public static Result<NetEnvelope> Parse(byte[] data, int offset, int count, int maxPacketBytes = 1200)
        {
            if (data == null || count < NetEnvelope.HeaderSize) return Result<NetEnvelope>.Fail(ErrorCode.Malformed, "short");
            if (count > maxPacketBytes) return Result<NetEnvelope>.Fail(ErrorCode.Oversize, "packet");
            if (offset < 0 || offset + count > data.Length) return Result<NetEnvelope>.Fail(ErrorCode.Malformed, "range");
            if (data[offset] != NetEnvelope.Magic) return Result<NetEnvelope>.Fail(ErrorCode.Malformed, "magic");
            if (data[offset + 1] != ContractVersion.WireProtocol) return Result<NetEnvelope>.Fail(ErrorCode.VersionMismatch, "protocol");
            var kind = (NetMessageKind)(ushort)(data[offset + 2] | (data[offset + 3] << 8));
            if (!Enum.IsDefined(typeof(NetMessageKind), kind)) return Result<NetEnvelope>.Fail(ErrorCode.Malformed, "kind");
            ushort len = (ushort)(data[offset + 4] | (data[offset + 5] << 8));
            if (len != count - NetEnvelope.HeaderSize) return Result<NetEnvelope>.Fail(ErrorCode.Malformed, "length");
            if (len > MaxPayloadFor(kind)) return Result<NetEnvelope>.Fail(ErrorCode.Oversize, "payload");
            ushort seq = (ushort)(data[offset + 6] | (data[offset + 7] << 8));
            uint tick = (uint)(data[offset + 8] | (data[offset + 9] << 8) | (data[offset + 10] << 16) | (data[offset + 11] << 24));
            return Result<NetEnvelope>.Ok(new NetEnvelope(data[offset + 1], kind, len, seq, tick));
        }
    }

    /// <summary>Serial-number arithmetic for ushort sequence (RFC 1982 style) so wrap-around is handled; used to drop stale snapshots.</summary>
    public static class SeqMath
    {
        public static bool IsNewer(ushort a, ushort b) => a != b && (ushort)(a - b) < 0x8000;
    }

    /// <summary>Token bucket with injected clock => deterministic tests. One bucket per (peer, kind-class). Exceeding => RateLimited (A12).</summary>
    public sealed class TokenBucket
    {
        private readonly double _ratePerSec, _burst;
        private double _tokens; private double _lastSec;
        public TokenBucket(double ratePerSec, double burst, double nowSec) { _ratePerSec = ratePerSec; _burst = burst; _tokens = burst; _lastSec = nowSec; }
        public bool TryConsume(double nowSec, double cost = 1)
        {
            double dt = nowSec - _lastSec; if (dt < 0) dt = 0; _lastSec = nowSec;
            _tokens = Math.Min(_burst, _tokens + dt * _ratePerSec);
            if (_tokens < cost) return false;
            _tokens -= cost; return true;
        }
    }
}
