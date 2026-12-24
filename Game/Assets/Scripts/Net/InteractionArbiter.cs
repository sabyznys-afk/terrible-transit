using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    public enum ClaimKind : byte { Station = 1, Bag = 2 }

    /// <summary>One thing only one player can have: a station (which is also the crew seat and the door controls) or a suitcase.</summary>
    public readonly struct ClaimKey : IEquatable<ClaimKey>
    {
        public readonly ClaimKind Kind; public readonly int Id;
        public ClaimKey(ClaimKind kind, int id) { Kind = kind; Id = id; }
        public static ClaimKey Station(int id) => new ClaimKey(ClaimKind.Station, id);
        public bool Equals(ClaimKey o) => Kind == o.Kind && Id == o.Id;
        public override bool Equals(object o) => o is ClaimKey k && Equals(k);
        public override int GetHashCode() => (int)Kind * 397 ^ Id;
    }

    /// <summary>
    /// A15: host-side leases. The host calls this in the order requests arrive, so two requests for one thing in the same tick
    /// give one owner and one refusal. A player holds at most one claim of each kind. The clock is the caller's, in seconds.
    /// </summary>
    public sealed class InteractionArbiter
    {
        readonly Dictionary<ClaimKey, (PlayerId Who, double Until)> _claims = new Dictionary<ClaimKey, (PlayerId, double)>();
        readonly List<ClaimKey> _drop = new List<ClaimKey>();

        public Result TryClaim(PlayerId who, ClaimKey key, double now, double leaseSeconds)
        {
            if (who.IsNone) return Result.Fail(ErrorCode.InvalidArgument, "player");
            if (_claims.TryGetValue(key, out var c) && c.Who != who && now < c.Until) return Result.Fail(ErrorCode.Conflict, "claimed");
            Retain((k, holder) => k.Kind != key.Kind || holder != who);
            _claims[key] = (who, now + leaseSeconds);
            return Result.Ok;
        }

        public PlayerId HolderOf(ClaimKey key, double now) => _claims.TryGetValue(key, out var c) && now < c.Until ? c.Who : PlayerId.None;

        public bool Release(PlayerId who, ClaimKey key) => _claims.TryGetValue(key, out var c) && c.Who == who && _claims.Remove(key);

        /// <summary>Drop every claim the predicate no longer vouches for (its holder gave up, finished or left).</summary>
        public void Retain(Func<ClaimKey, PlayerId, bool> stillWanted)
        {
            _drop.Clear();
            foreach (var kv in _claims) if (!stillWanted(kv.Key, kv.Value.Who)) _drop.Add(kv.Key);
            foreach (var k in _drop) _claims.Remove(k);
        }
    }

    /// <summary>
    /// The host's "no" to one player. Carried as StationOperate from the host: four bytes, so it cannot be mistaken for the
    /// two-byte requests clients send with the same kind (the message kinds are frozen).
    /// </summary>
    public static class ClaimDenial
    {
        const byte Tag = 0xDE;

        public static Result Send(ISessionService session, PlayerId to, ClaimKind kind, int id) =>
            session.Send(to, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { Tag, (byte)kind, (byte)id, (byte)(id >> 8) });

        public static bool TryDecode(ArraySegment<byte> payload, out ClaimKind kind, out int id)
        {
            kind = default; id = 0;
            if (payload.Count != 4 || payload.Array[payload.Offset] != Tag) return false;
            kind = (ClaimKind)payload.Array[payload.Offset + 1];
            id = payload.Array[payload.Offset + 2] | (payload.Array[payload.Offset + 3] << 8);
            return kind == ClaimKind.Station || kind == ClaimKind.Bag;
        }
    }
}
