using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    /// <summary>Where a passenger is. Boarding = admitted at a stop, not through the door yet (the stop still owns them).</summary>
    public enum Berth : byte { Waiting, Boarding, Aboard, Alighted }

    public readonly struct BoardingTxn
    {
        public readonly int Seq, PassengerId, Stop; public readonly Berth To;
        public BoardingTxn(int seq, int passengerId, Berth to, int stop) { Seq = seq; PassengerId = passengerId; To = to; Stop = stop; }
    }

    /// <summary>
    /// A16: the boarding transaction log. A passenger is in exactly one berth; a move that would skip or repeat a step is refused
    /// and changes nothing. <see cref="Since"/> is the delta after a snapshot; <see cref="Copy"/> is the snapshot.
    /// </summary>
    public sealed class BoardingLog
    {
        readonly Dictionary<int, BoardingTxn> _now = new Dictionary<int, BoardingTxn>();
        readonly List<BoardingTxn> _txns = new List<BoardingTxn>();

        /// <summary>Number of the last transaction; 0 before the first.</summary>
        public int Seq { get; private set; }
        public int Count => _now.Count;
        /// <summary>The latest transaction of each passenger.</summary>
        public IEnumerable<BoardingTxn> All => _now.Values;

        public bool TryGet(int passengerId, out BoardingTxn latest) => _now.TryGetValue(passengerId, out latest);

        public int CountIn(Berth berth) { int n = 0; foreach (var t in _now.Values) if (t.To == berth) n++; return n; }

        static bool Allowed(Berth from, Berth to) =>
            from == Berth.Waiting && to == Berth.Boarding || from == Berth.Boarding && (to == Berth.Aboard || to == Berth.Waiting) ||
            from == Berth.Aboard && to == Berth.Alighted;

        /// <summary>A new passenger starts Waiting.</summary>
        public Result Move(int passengerId, Berth to, int stop)
        {
            if (_now.TryGetValue(passengerId, out var last) ? !Allowed(last.To, to) : to != Berth.Waiting)
                return Result.Fail(ErrorCode.InvalidState, "passenger " + passengerId + " cannot become " + to);
            var t = new BoardingTxn(++Seq, passengerId, to, stop);
            _now[passengerId] = t; _txns.Add(t);
            return Result.Ok;
        }

        /// <summary>The transactions after <paramref name="seq"/>, oldest first.</summary>
        public List<BoardingTxn> Since(int seq)
        {
            var list = new List<BoardingTxn>();
            for (int i = seq < 0 ? 0 : seq; i < _txns.Count; i++) list.Add(_txns[i]);      // transaction n is at index n - 1
            return list;
        }

        /// <summary>A snapshot that goes on from here by <see cref="Apply"/>.</summary>
        public BoardingSnapshot Copy() => new BoardingSnapshot(Seq, _now);
    }

    /// <summary>A late joiner's copy of the log: a snapshot, then the deltas.</summary>
    public sealed class BoardingSnapshot
    {
        readonly Dictionary<int, BoardingTxn> _now;
        public int Seq { get; private set; }
        public int Count => _now.Count;
        public BoardingSnapshot(int seq, IDictionary<int, BoardingTxn> now) { Seq = seq; _now = new Dictionary<int, BoardingTxn>(now); }
        public bool TryGet(int passengerId, out BoardingTxn latest) => _now.TryGetValue(passengerId, out latest);

        /// <summary>Takes a delta. Transactions already held are skipped; false (from the gap on, nothing is taken) when one is missing.</summary>
        public bool Apply(IEnumerable<BoardingTxn> delta)
        {
            foreach (var t in delta)
            {
                if (t.Seq <= Seq) continue;
                if (t.Seq != Seq + 1) return false;
                _now[t.PassengerId] = t; Seq = t.Seq;
            }
            return true;
        }
    }
}
