using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Wire format 4 (DR-0015): the messages added so that network clients see and can do what the host can. The contracts are
    /// frozen, so two unused gameplay kinds carry them, one per direction, with a tag as the first payload byte.
    /// </summary>
    public static class NetExtras
    {
        public const NetMessageKind HostKind = NetMessageKind.EventStarted;      // host to client only
        public const NetMessageKind ClientKind = NetMessageKind.EventEnded;      // client to host only
        // host tags
        public const byte Status = 1, Board = 2, Looks = 3, Notice = 4, Driver = 5, Hash = 6, Resync = 7, Receipt = 8, Fuel = 9;
        /// <summary>DR-0034: host tag for director events and the serious night incident (NightWire).</summary>
        public const byte Events = 10;
        /// <summary>Host to client: the bus's condition (litter and inspection, DR-0035).</summary>
        public const byte Condition = 11;
        /// <summary>Host to client: the bus's crash damage, BusBodyDamage.WireBytes long.</summary>
        public const byte Body = 12;
        /// <summary>Host to client: the vehicles around the bus (TrafficWire), ten times a second.</summary>
        public const byte Traffic = 13;
        /// <summary>Host: the job being done on foot.</summary>
        public const byte WorldJob = 14;
        // client tags
        public const byte MyLook = 1, AskResync = 2, Ping = 3;
        /// <summary>DR-0034: a client's answer to the serious incident: its serial and the action.</summary>
        public const byte IncidentAnswer = 4;
        /// <summary>The host's floor between two pings of one player: a little under the wheel's own, so jitter does not eat a ping.</summary>
        public const double PingMinSeconds = 0.8;

        /// <summary>A client's ping: one byte, a sector of the wheel.</summary>
        public static bool TryReadPing(byte[] body, out TerribleTransit.UI.PingKind kind)
        {
            kind = default;
            if (body == null || body.Length != 1 || body[0] >= TerribleTransit.UI.PingWheelModel.Sectors) return false;
            kind = (TerribleTransit.UI.PingKind)body[0];
            return true;
        }
        /// <summary>Tag and sequence number in front of every body.</summary>
        public const int HeaderBytes = 3, BodyLimit = 256 - HeaderBytes - TerribleTransit.Recovery.EpochSession.StampBytes;

        public static byte[] Frame(byte tag, ushort sequence, byte[] body)
        {
            var data = new byte[HeaderBytes + (body?.Length ?? 0)];
            data[0] = tag; data[1] = (byte)sequence; data[2] = (byte)(sequence >> 8);
            if (body != null) System.Buffer.BlockCopy(body, 0, data, HeaderBytes, body.Length);
            return data;
        }

        public static bool TryUnframe(byte[] data, out byte tag, out ushort sequence, out byte[] body)
        {
            tag = 0; sequence = 0; body = null;
            if (data == null || data.Length < HeaderBytes || data.Length > HeaderBytes + BodyLimit) return false;
            tag = data[0]; sequence = (ushort)(data[1] | (data[2] << 8));
            body = new byte[data.Length - HeaderBytes];
            System.Buffer.BlockCopy(data, HeaderBytes, body, 0, body.Length);
            return true;
        }
    }

    /// <summary>Unreliable messages may arrive out of order: each tag only moves forward.</summary>
    public sealed class SequenceGate
    {
        readonly Dictionary<int, ushort> _seen = new Dictionary<int, ushort>();

        public bool Accept(int stream, ushort sequence)
        {
            if (_seen.TryGetValue(stream, out var last) && (short)(sequence - last) <= 0) return false;
            _seen[stream] = sequence;
            return true;
        }

        public void Reset() => _seen.Clear();
    }

    /// <summary>What one player wears and which emote they last started. Slots and emote are catalogue indices; 255 = none.</summary>
    public struct PlayerLook
    {
        public const byte None = 255;
        public ulong Player;
        public byte[] Slots;
        public byte Emote, EmoteSeq;

        public static PlayerLook Empty(ulong player)
        {
            var look = new PlayerLook { Player = player, Slots = new byte[CosmeticCatalog.SlotCount], Emote = None };
            for (int i = 0; i < look.Slots.Length; i++) look.Slots[i] = None;
            return look;
        }
    }

    public static class LookWire
    {
        public const int MaxLooks = 8;

        public static byte IndexOfItem(CosmeticCatalog catalog, string id)
        {
            if (id != null) for (int i = 0; i < catalog.Items.Count && i < PlayerLook.None; i++) if (catalog.Items[i].Id == id) return (byte)i;
            return PlayerLook.None;
        }

        public static byte IndexOfEmote(CosmeticCatalog catalog, string id)
        {
            if (id != null) for (int i = 0; i < catalog.Emotes.Count && i < PlayerLook.None; i++) if (catalog.Emotes[i].Id == id) return (byte)i;
            return PlayerLook.None;
        }

        /// <summary>The item in a slot, or null when the index is none, unknown or belongs to another slot.</summary>
        public static string ItemId(CosmeticCatalog catalog, in PlayerLook look, int slot) =>
            look.Slots != null && slot >= 0 && slot < look.Slots.Length && look.Slots[slot] < catalog.Items.Count && (int)catalog.Items[look.Slots[slot]].Slot == slot
                ? catalog.Items[look.Slots[slot]].Id : null;

        /// <summary>
        /// A client's claim made safe: unknown or misplaced items and emotes become none. Whether the player unlocked them cannot be
        /// checked by the host (progress is on their machine); they only change how they look.
        /// </summary>
        public static PlayerLook Sanitize(CosmeticCatalog catalog, PlayerLook look)
        {
            var safe = PlayerLook.Empty(look.Player);
            for (int s = 0; s < safe.Slots.Length; s++)
                if (ItemId(catalog, look, s) != null) safe.Slots[s] = look.Slots[s];
            if (look.Emote < catalog.Emotes.Count) safe.Emote = look.Emote;
            safe.EmoteSeq = look.EmoteSeq;
            return safe;
        }

        public static byte[] Encode(IReadOnlyList<PlayerLook> looks)
        {
            var w = new ByteWriter();
            int count = looks.Count < MaxLooks ? looks.Count : MaxLooks;
            w.U8((byte)count);
            for (int i = 0; i < count; i++)
            {
                var l = looks[i];
                w.U64(l.Player);
                for (int s = 0; s < CosmeticCatalog.SlotCount; s++) w.U8(l.Slots != null && s < l.Slots.Length ? l.Slots[s] : PlayerLook.None);
                w.U8(l.Emote); w.U8(l.EmoteSeq);
            }
            return w.ToArray();
        }

        public static bool Decode(byte[] data, List<PlayerLook> into)
        {
            var r = new ByteReader(data);
            int count = r.U8();
            if (count > MaxLooks) return false;
            var list = new List<PlayerLook>(count);
            for (int i = 0; i < count && r.Ok; i++)
            {
                var l = PlayerLook.Empty(r.U64());
                for (int s = 0; s < CosmeticCatalog.SlotCount; s++) l.Slots[s] = r.U8();
                l.Emote = r.U8(); l.EmoteSeq = r.U8();
                list.Add(l);
            }
            if (!r.Ok || !r.AtEnd) return false;
            into.Clear(); into.AddRange(list);
            return true;
        }
    }

    public enum NetNoticeCode : byte { ActionFailed = 0, SwapAsked = 1, SwapWanted = 2, SwapCooldown = 3, DoorBlocked = 4, UnmannedNextStop = 5, UnmannedWaiting = 6, StowedCases = 7, BusReturned = 8, BusAutoReturned = 9, Ping = 10, ActionDone = 11, VipAboard = 12, VipArrived = 13 }

    /// <summary>A line for one player's HUD: the host answers what only the host knows.</summary>
    public struct NetNotice
    {
        public NetNoticeCode Code; public ulong Player; public byte Station; public byte Seconds;

        static readonly (NetNoticeCode Code, string Key)[] BusLines =
        {
            (NetNoticeCode.DoorBlocked, "hud.door_blocked"), (NetNoticeCode.UnmannedNextStop, "hud.unmanned.next_stop"),
            (NetNoticeCode.UnmannedWaiting, "hud.unmanned.waiting"), (NetNoticeCode.BusReturned, "hud.free.returned"),
            (NetNoticeCode.BusAutoReturned, "hud.free.auto_returned"),
            (NetNoticeCode.VipAboard, "hud.vip.aboard"), (NetNoticeCode.VipArrived, "hud.vip.arrived")
        };

        /// <summary>The code for a line about the bus that the whole crew should read; false for a line meant for the host.</summary>
        public static bool ForBus(string hudKey, out NetNoticeCode code)
        {
            foreach (var line in BusLines) if (line.Key == hudKey) { code = line.Code; return true; }
            code = default;
            return false;
        }

        /// <summary>The HUD line of a code from <see cref="ForBus"/>, else null.</summary>
        public static string BusKey(NetNoticeCode code)
        {
            foreach (var line in BusLines) if (line.Code == code) return line.Key;
            return null;
        }

        public byte[] Encode() { var w = new ByteWriter(); w.U8((byte)Code); w.U64(Player); w.U8(Station); w.U8(Seconds); return w.ToArray(); }

        public static bool TryDecode(byte[] data, out NetNotice notice)
        {
            var r = new ByteReader(data);
            int code = r.U8(); ulong player = r.U64(); byte station = r.U8(), seconds = r.U8();
            notice = new NetNotice { Code = (NetNoticeCode)code, Player = player, Station = station, Seconds = seconds };
            return r.Ok && r.AtEnd && code <= (int)NetNoticeCode.VipArrived && station <= (int)StationId.Supervisor;
        }
    }

    /// <summary>
    /// Outside a Hot-Seat window nobody is moved without agreeing: asking for a taken seat only tells its holder, and the swap
    /// happens when the holder agrees (or asks for the asker's seat) before the request runs out. Time is passed in.
    /// </summary>
    public sealed class SwapDesk
    {
        public const double ExpirySeconds = 15;
        readonly Dictionary<ulong, KeyValuePair<ulong, double>> _asks = new Dictionary<ulong, KeyValuePair<ulong, double>>();   // asker -> (holder, until)

        public enum Answer { Swap, Asked, AlreadyAsked }

        public Answer Ask(ulong asker, ulong holder, double now)
        {
            if (_asks.TryGetValue(holder, out var theirs) && theirs.Key == asker && now <= theirs.Value) { _asks.Remove(holder); _asks.Remove(asker); return Answer.Swap; }
            if (_asks.TryGetValue(asker, out var mine) && mine.Key == holder && now <= mine.Value) return Answer.AlreadyAsked;
            _asks[asker] = new KeyValuePair<ulong, double>(holder, now + ExpirySeconds);
            return Answer.Asked;
        }

        /// <summary>The holder agrees: who has been waiting for their seat (0: nobody).</summary>
        public ulong Agree(ulong holder, double now)
        {
            ulong found = 0; double best = double.MaxValue;
            foreach (var ask in _asks) if (ask.Value.Key == holder && now <= ask.Value.Value && ask.Value.Value < best) { found = ask.Key; best = ask.Value.Value; }
            if (found != 0) _asks.Remove(found);
            return found;
        }

        public void Forget(ulong player)
        {
            _asks.Remove(player);
            var gone = new List<ulong>();
            foreach (var ask in _asks) if (ask.Value.Key == player) gone.Add(ask.Key);
            foreach (var id in gone) _asks.Remove(id);
        }

        public void Clear() => _asks.Clear();
    }
}
