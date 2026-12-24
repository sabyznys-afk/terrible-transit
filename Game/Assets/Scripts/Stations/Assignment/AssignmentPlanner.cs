using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>One Chaos Stamp grant earned in a Hot-Seat challenge. RewardId is unique per grant: pass it to CompanyEconomy.Award(RewardId, Currency.ChaosStamps, Stamps).</summary>
    public readonly struct StampAward
    {
        public readonly PlayerId Player; public readonly int Stamps; public readonly string RewardId;
        public StampAward(PlayerId player, int stamps, string rewardId) { Player = player; Stamps = stamps; RewardId = rewardId; }
    }

    public enum HotSeatState { Idle, Active, Completed, Expired, Cancelled }

    /// <summary>
    /// C05: who staffs which of the eight stations for a crew of 1..8, double-hatting, swaps and the Hot-Seat challenge (F-039, F-040).
    /// Host-side, deterministic, no UnityEngine, no clock of its own (time is passed in as seconds). The matrix is StationMatrix (PROVISIONAL, DR-0013).
    /// Every number here is PROVISIONAL until a playtest.
    /// </summary>
    public sealed class AssignmentPlanner
    {
        public const double SwapCooldownSeconds = StationDefaults.SwapCooldownSeconds;      // PROVISIONAL
        public const double HotSeatWindowSeconds = StationDefaults.HotSeatWindowSeconds;     // PROVISIONAL
        public const int StampsPerSeatChange = StationDefaults.StampsPerSeatChange;            // PROVISIONAL
        public const int StampsCompletionBonus = StationDefaults.StampsCompletionBonus;          // PROVISIONAL, paid to every crew member when all of them changed seat in time

        readonly List<PlayerId> _crew = new List<PlayerId>();
        readonly Dictionary<PlayerId, int> _group = new Dictionary<PlayerId, int>();
        readonly Dictionary<PlayerId, double> _lastSwap = new Dictionary<PlayerId, double>();
        readonly HashSet<PlayerId> _moved = new HashSet<PlayerId>();
        readonly List<StampAward> _awards = new List<StampAward>();
        double _hotSeatEnds; int _challengeNo;
        // the wallet remembers paid ids for good, and there is a new planner for every shift and leg: its ids must not repeat an older planner's
        readonly string _run = Guid.NewGuid().ToString("N").Substring(0, 12);

        public IReadOnlyList<PlayerId> Crew => _crew;
        public int CrewSize => _crew.Count;
        public HotSeatState HotSeat { get; private set; } = HotSeatState.Idle;
        public bool IsHotSeatActive => HotSeat == HotSeatState.Active;

        /// <summary>True when at least one player holds two stations (the host must then allow double-hatting in the StationRegistry).</summary>
        public bool AnyDoubleHat
        {
            get { foreach (var p in _crew) if (StationsOf(p).Count > 1) return true; return false; }
        }

        /// <summary>
        /// Sets the crew (join order matters: it breaks ties) and plans it. Players already seated keep their main station when the new table still has it
        /// (late join and disconnect therefore move as few people as possible); newcomers, and anyone whose group vanished, take the most important free group.
        /// An optional preference map lets players ask for a station. A running Hot-Seat challenge is cancelled because seats are reshuffled.
        /// </summary>
        public Result SetCrew(IReadOnlyList<PlayerId> crew, IReadOnlyDictionary<PlayerId, StationId> preferred = null)
        {
            if (crew == null) return Result.Fail(ErrorCode.InvalidArgument, "crew is null");
            if (!StationMatrix.IsSupportedCrew(crew.Count)) return Result.Fail(ErrorCode.InvalidArgument, "crew size must be 1..8");
            var seen = new HashSet<PlayerId>();
            foreach (var p in crew)
            {
                if (p.IsNone) return Result.Fail(ErrorCode.InvalidArgument, "player id none");
                if (!seen.Add(p)) return Result.Fail(ErrorCode.Duplicate, "player listed twice");
            }

            var wants = new Dictionary<PlayerId, StationId>();
            foreach (var p in crew)
            {
                if (preferred != null && preferred.TryGetValue(p, out var asked)) wants[p] = asked;
                else if (_group.TryGetValue(p, out var g)) wants[p] = StationMatrix.Groups(_crew.Count)[g][0];
            }

            int n = crew.Count; var groups = StationMatrix.Groups(n);
            var taken = new bool[groups.Count]; var next = new Dictionary<PlayerId, int>();
            foreach (var p in crew)                                             // pass 1: whoever asked for something that is still free
            {
                if (!wants.TryGetValue(p, out var w)) continue;
                int gi = StationMatrix.GroupIndexOf(n, w);
                if (gi >= 0 && !taken[gi]) { taken[gi] = true; next[p] = gi; }
            }
            foreach (var p in crew)                                             // pass 2: everyone else, most important free group
            {
                if (next.ContainsKey(p)) continue;
                for (int gi = 0; gi < taken.Length; gi++) if (!taken[gi]) { taken[gi] = true; next[p] = gi; break; }
            }

            var gone = new List<PlayerId>();
            foreach (var p in _lastSwap.Keys) if (!seen.Contains(p)) gone.Add(p);
            foreach (var p in gone) _lastSwap.Remove(p);
            _crew.Clear(); _crew.AddRange(crew); _group.Clear();
            foreach (var kv in next) _group[kv.Key] = kv.Value;
            if (HotSeat == HotSeatState.Active) EndHotSeat(HotSeatState.Cancelled);
            return Result.Ok;
        }

        public bool InCrew(PlayerId p) => !p.IsNone && _group.ContainsKey(p);

        /// <summary>The stations this player holds (empty when not in the crew). One entry normally, two when double-hatting; first entry is the main station.</summary>
        public IReadOnlyList<StationId> StationsOf(PlayerId p) =>
            _group.TryGetValue(p, out var g) ? StationMatrix.Groups(_crew.Count)[g] : Array.Empty<StationId>();

        /// <summary>Who staffs the station; None means Clunky Auto.</summary>
        public PlayerId OperatorOf(StationId s)
        {
            if (_crew.Count == 0) return PlayerId.None;
            int gi = StationMatrix.GroupIndexOf(_crew.Count, s);
            if (gi < 0) return PlayerId.None;
            foreach (var kv in _group) if (kv.Value == gi) return kv.Key;
            return PlayerId.None;
        }

        public bool IsClunkyAuto(StationId s) => OperatorOf(s).IsNone;

        /// <summary>Operator of every station, None for Clunky Auto.</summary>
        public Dictionary<StationId, PlayerId> Operators()
        {
            var d = new Dictionary<StationId, PlayerId>();
            foreach (var s in StationMatrix.BusOrder) d[s] = OperatorOf(s);
            return d;
        }

        /// <summary>Seconds until this player may swap again (0 when free, or during Hot-Seat).</summary>
        public double SwapCooldownLeft(PlayerId p, double now)
        {
            if (IsHotSeatActive || !_lastSwap.TryGetValue(p, out var t)) return 0.0;
            return Math.Max(0.0, t + StationTuning.Active.SwapCooldownSeconds - now);
        }

        /// <summary>Two crew members trade their whole hat groups. Fails with RateLimited while either is cooling down (not during Hot-Seat).</summary>
        public Result Swap(PlayerId a, PlayerId b, double now)
        {
            if (!IsFinite(now)) return Result.Fail(ErrorCode.InvalidArgument, "clock is not finite");
            if (a == b) return Result.Fail(ErrorCode.InvalidArgument, "cannot swap with yourself");
            if (!InCrew(a) || !InCrew(b)) return Result.Fail(ErrorCode.NotFound, "both players must be in the crew");
            if (SwapCooldownLeft(a, now) > 0.0 || SwapCooldownLeft(b, now) > 0.0) return Result.Fail(ErrorCode.RateLimited, "swap cooldown");
            int ga = _group[a]; _group[a] = _group[b]; _group[b] = ga;
            _lastSwap[a] = now; _lastSwap[b] = now;
            if (IsHotSeatActive) CountSeatChange(a, b);
            return Result.Ok;
        }

        /// <summary>Opens a Hot-Seat challenge: for the window every swap is free of cooldown and pays Stamps (F-040).</summary>
        static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        public Result StartHotSeat(double now)
        {
            if (!IsFinite(now)) return Result.Fail(ErrorCode.InvalidArgument, "clock is not finite");
            if (_crew.Count < StationMatrix.SupportedMinCrew) return Result.Fail(ErrorCode.InvalidState, "Hot-Seat needs at least two players");
            if (IsHotSeatActive) return Result.Fail(ErrorCode.InvalidState, "Hot-Seat already running");
            _moved.Clear(); _challengeNo++; _hotSeatEnds = now + StationTuning.Active.HotSeatWindowSeconds; HotSeat = HotSeatState.Active;
            return Result.Ok;
        }

        public double HotSeatTimeLeft(double now) => IsHotSeatActive ? Math.Max(0.0, _hotSeatEnds - now) : 0.0;

        /// <summary>Call every frame or tick with the host clock. Ends an expired challenge.</summary>
        public void Tick(double now)
        {
            if (IsHotSeatActive && now >= _hotSeatEnds) EndHotSeat(HotSeatState.Expired);
        }

        /// <summary>Grants earned since the last call. The caller pays them (CompanyEconomy.Award dedupes by RewardId).</summary>
        public List<StampAward> TakeAwards() { var l = new List<StampAward>(_awards); _awards.Clear(); return l; }

        void CountSeatChange(PlayerId a, PlayerId b)
        {
            foreach (var p in new[] { a, b })
                if (_moved.Add(p)) _awards.Add(new StampAward(p, StationTuning.Active.StampsPerSeatChange, "hotseat:" + _run + ":" + _challengeNo + ":" + p.Value + ":change"));
            if (_moved.Count == _crew.Count)
            {
                foreach (var p in _crew) _awards.Add(new StampAward(p, StationTuning.Active.StampsCompletionBonus, "hotseat:" + _run + ":" + _challengeNo + ":" + p.Value + ":complete"));
                EndHotSeat(HotSeatState.Completed);
            }
        }

        void EndHotSeat(HotSeatState outcome) { HotSeat = outcome; _moved.Clear(); }

        /// <summary>
        /// Writes the plan into the station components: clears every station first, then sets the operators, and sets
        /// registry.AllowDoubleHat to match. Stops at the first failure and returns it.
        /// </summary>
        public Result ApplyTo(StationRegistry registry, IReadOnlyDictionary<StationId, StationCore> cores)
        {
            if (registry == null || cores == null) return Result.Fail(ErrorCode.InvalidArgument, "registry and cores are required");
            registry.AllowDoubleHat = AnyDoubleHat;
            foreach (var s in StationMatrix.BusOrder)
                if (cores.TryGetValue(s, out var c)) { var r = c.SetOperator(PlayerId.None); if (!r.IsOk) return r; }
            foreach (var s in StationMatrix.BusOrder)
                if (cores.TryGetValue(s, out var c)) { var r = c.SetOperator(OperatorOf(s)); if (!r.IsOk) return r; }
            return Result.Ok;
        }
    }
}
