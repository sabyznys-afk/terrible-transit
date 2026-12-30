using System.Collections.Generic;
using TerribleTransit.Levels;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A13: what the host and a client should agree on: the road being driven (level, leg, line, bus) and a hash of the slow,
    /// countable part of the view. Positions, moods and timers are left out, they are never the same at both ends at once.
    /// </summary>
    public struct SyncStamp
    {
        public byte Level, Leg, Route, Bus;
        public uint Content;
        /// <summary>A generated line (DR-0029): the route seed and the hashes of the road graph and the route; all 0 on other lines.</summary>
        public int Seed;
        public ulong GraphHash, RouteHash;

        public bool SameRoad(in SyncStamp o) => Level == o.Level && Leg == o.Leg && Route == o.Route && Bus == o.Bus && Seed == o.Seed;

        /// <summary>The same road asked for, but another one built: the two games differ.</summary>
        public bool OtherRoute(in SyncStamp o) => SameRoad(o) && (GraphHash != o.GraphHash || RouteHash != o.RouteHash);

        public byte[] Encode() { var w = new ByteWriter(); w.U8(Level); w.U8(Leg); w.U8(Route); w.U8(Bus); w.I32(unchecked((int)Content)); w.I32(Seed); w.U64(GraphHash); w.U64(RouteHash); return w.ToArray(); }

        public static bool TryDecode(byte[] data, out SyncStamp stamp)
        {
            var r = new ByteReader(data);
            stamp = new SyncStamp { Level = r.U8(), Leg = r.U8(), Route = r.U8(), Bus = r.U8(), Content = unchecked((uint)r.I32()), Seed = r.I32(), GraphHash = r.U64(), RouteHash = r.U64() };
            return r.Ok && r.AtEnd && stamp.Level <= LevelTable.Count;
        }

        /// <summary>FNV-1a. The host must pass a view that went through its own encoders, so that both sides hash what can be sent.</summary>
        public static uint ContentOf(ShiftView v, int bags)
        {
            uint h = 2166136261u;
            void Add(ulong value) { for (int i = 0; i < 8; i++) { h = unchecked((h ^ (byte)(value >> (8 * i))) * 16777619u); } }
            foreach (var o in v.Operators) Add(o);
            Add((ulong)v.Delivered); Add((ulong)v.Fares); Add((ulong)v.Missed); Add((ulong)v.LeftAngry);
            Add((ulong)v.Passengers.Count); foreach (var p in v.Passengers) { Add((ulong)p.Id); Add((ulong)(p.Stop + 1)); }
            Add((ulong)v.Crew.Count); foreach (var c in v.Crew) Add(c.Player);
            Add((ulong)bags);
            return h;
        }
    }

    /// <summary>
    /// Client: messages arrive at different times, so one difference means nothing. The same difference three times running
    /// (or the wrong road three times running) asks the host for everything again, at most a few times.
    /// </summary>
    public sealed class DesyncWatch
    {
        public const int Strikes = 3, MaxAsks = 3;
        public const double CooldownSeconds = 5;
        public enum Verdict { Fine, Wait, Ask, GiveUp }

        uint _hostContent; int _content, _road, _asks; double _askedAt = double.MinValue; bool _gaveUp;

        public Verdict Check(in SyncStamp host, in SyncStamp mine, double now)
        {
            bool road = !host.SameRoad(mine), content = host.Content != mine.Content;
            if (!road && !content) { _content = _road = _asks = 0; _gaveUp = false; return Verdict.Fine; }
            _road = road ? _road + 1 : 0;
            _content = !content ? 0 : _content > 0 && host.Content == _hostContent ? _content + 1 : 1;
            _hostContent = host.Content;
            if (_road < Strikes && _content < Strikes || now - _askedAt < CooldownSeconds) return Verdict.Wait;
            if (_asks >= MaxAsks)
            {
                if (_gaveUp) return Verdict.Wait;
                _gaveUp = true; return Verdict.GiveUp;
            }
            _asks++; _askedAt = now; _content = _road = 0;
            return Verdict.Ask;
        }
    }

    /// <summary>Host: a full resend costs more than a request, so each player gets one at a time.</summary>
    public sealed class ResyncLimiter
    {
        public const double MinSeconds = 2;
        readonly Dictionary<ulong, double> _last = new Dictionary<ulong, double>();
        readonly double _gap;
        public ResyncLimiter(double gapSeconds = MinSeconds) { _gap = gapSeconds; }

        public bool Allow(ulong player, double now)
        {
            if (_last.TryGetValue(player, out var at) && now - at < _gap) return false;
            _last[player] = now;
            return true;
        }

        public void Forget(ulong player) => _last.Remove(player);
    }
}
