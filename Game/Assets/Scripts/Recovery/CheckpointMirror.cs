using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery
{
    /// <summary>A08: a checkpoint does not fit one packet. Chunk: transfer id (2 bytes) | index | count | data.</summary>
    public static class CheckpointChunks
    {
        public const int HeaderSize = 4, MaxChunks = 64;
        const int MaxData = EnvelopeValidator.MaxChunkPayload - HeaderSize;

        public static List<byte[]> Split(byte[] blob, ushort transfer)
        {
            if (blob == null) throw new ArgumentNullException(nameof(blob));
            int count = Math.Max(1, (blob.Length + MaxData - 1) / MaxData);
            if (count > MaxChunks) throw new ArgumentException("checkpoint too large", nameof(blob));
            var chunks = new List<byte[]>(count);
            for (int i = 0; i < count; i++)
            {
                int length = Math.Min(MaxData, blob.Length - i * MaxData);
                var chunk = new byte[HeaderSize + length];
                chunk[0] = (byte)transfer; chunk[1] = (byte)(transfer >> 8); chunk[2] = (byte)i; chunk[3] = (byte)count;
                Buffer.BlockCopy(blob, i * MaxData, chunk, HeaderSize, length);
                chunks.Add(chunk);
            }
            return chunks;
        }
    }

    /// <summary>A08: the client's copy of the host's last checkpoint. Only a complete and intact one replaces what it holds.</summary>
    public sealed class CheckpointMirror
    {
        byte[][] _parts; int _transfer = -1, _have;

        /// <summary>The newest checkpoint of a shift that was not over; null when there is nothing to resume.</summary>
        public ShiftCheckpoint Latest { get; private set; }

        public void Clear() { Latest = null; _parts = null; _transfer = -1; _have = 0; }

        /// <summary>One received chunk. True when it completed a checkpoint that changed what is held.</summary>
        public bool Accept(byte[] chunk)
        {
            if (chunk == null || chunk.Length < CheckpointChunks.HeaderSize) return false;
            int transfer = chunk[0] | chunk[1] << 8, index = chunk[2], count = chunk[3];
            if (count < 1 || count > CheckpointChunks.MaxChunks || index >= count) return false;
            if (transfer != _transfer || _parts == null || _parts.Length != count) { _transfer = transfer; _parts = new byte[count][]; _have = 0; }
            if (_parts[index] == null) _have++;
            var data = new byte[chunk.Length - CheckpointChunks.HeaderSize];
            Buffer.BlockCopy(chunk, CheckpointChunks.HeaderSize, data, 0, data.Length);
            _parts[index] = data;
            if (_have < count) return false;

            int total = 0; foreach (var part in _parts) total += part.Length;
            var blob = new byte[total];
            int at = 0; foreach (var part in _parts) { Buffer.BlockCopy(part, 0, blob, at, part.Length); at += part.Length; }
            _parts = null;
            if (!ShiftCheckpoint.TryDecode(blob, out var c)) return false;
            if (c.Finished) { bool had = Latest != null; Latest = null; return had; }
            if (Latest != null && Latest.ShiftId == c.ShiftId && c.Sequence <= Latest.Sequence) return false;
            Latest = c;
            return true;
        }
    }

    /// <summary>A08: the two ends of the mirror on a session, over the message kind the contracts reserve for it.</summary>
    public static class CheckpointLink
    {
        /// <summary>Client: feed the mirror from this session.</summary>
        public static IDisposable Listen(ISessionService session, CheckpointMirror mirror)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (mirror == null) throw new ArgumentNullException(nameof(mirror));
            return session.Subscribe(NetMessageKind.HostMirrorCheckpoint, (PlayerId from, in NetEnvelope header, ArraySegment<byte> payload) =>
            {
                var chunk = new byte[payload.Count];
                Array.Copy(payload.Array, payload.Offset, chunk, 0, chunk.Length);
                mirror.Accept(chunk);
            });
        }
    }

    /// <summary>A08: the host sends a checkpoint every few seconds and at once after a stop was served or passed.</summary>
    public sealed class CheckpointSender
    {
        /// <summary>PROVISIONAL.</summary>
        public const float IntervalSec = 5f;

        readonly ISessionService _session;
        float _age = IntervalSec; int _stopsDone = -1; ushort _transfer;

        public CheckpointSender(ISessionService session) { _session = session ?? throw new ArgumentNullException(nameof(session)); }

        /// <summary>The number of the last checkpoint. A resumed shift starts from its checkpoint's number.</summary>
        public int Sequence { get; set; }

        public bool Tick(float dt, int stopsDone, Func<ShiftCheckpoint> capture)
        {
            _age += dt;
            if (_age < IntervalSec && stopsDone == _stopsDone) return false;
            if (!Send(capture())) return false;
            _age = 0f; _stopsDone = stopsDone;
            return true;
        }

        public bool Send(ShiftCheckpoint c)
        {
            if (c == null || !_session.IsHost) return false;
            c.Sequence = ++Sequence;
            foreach (var chunk in CheckpointChunks.Split(c.Encode(0), unchecked(++_transfer)))
                if (!_session.Send(PlayerId.None, NetMessageKind.HostMirrorCheckpoint, NetChannel.ReliableOrdered, chunk).IsOk) return false;
            return true;
        }
    }
}
