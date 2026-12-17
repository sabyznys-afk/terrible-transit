using System;

namespace TerribleTransit.Achievements
{
    /// <summary>
    /// Everything an achievement condition can look at. The game reports facts in a <see cref="FactBatch"/> at a natural moment
    /// (shift end, level end, recovery finished). A batch is one event: all clauses of a definition are checked against the SAME batch.
    /// Facts are snapshots, not deltas: totals are the running totals from the save, so replaying a batch can never count twice.
    /// </summary>
    public enum FactId
    {
        // Shift end
        ShiftStars, ShiftsCompleted, PassengersDelivered, PassengersLost, ShiftFareCash, CrewSize, BusDamagePercent,
        EventsSurvived, StarStreak, SecondsToSpare, AllStopsServed,
        // Economy
        CashBalance, LifetimeFares, Rank, ChaosStamps, ChaosBonusCapHit, UpgradesBought, BusesOwned,
        // Stations and events
        StationTypesUsed, EventTypesSeen, EventsTotal, PassengerTypesDelivered, VipDelivered,
        // Level progress
        LevelsPassed, FreeModeUnlocked, LevelFirstTryPasses, LevelAttemptsSingle, StageReached,
        // Recovery and co-op
        RecoveriesTotal, RejoinedMidShift, ShiftFinishedAfterRecovery, CrewAssists
    }

    /// <summary>The legal range of a fact. A definition whose threshold lies outside it could never fire; a test enforces that. PROVISIONAL ranges.</summary>
    public readonly struct FactRange
    {
        public readonly double Min, Max;
        public FactRange(double min, double max) { Min = min; Max = max; }
    }

    public static class Facts
    {
        public static readonly int Count = Enum.GetValues(typeof(FactId)).Length;

        public static FactRange RangeOf(FactId f)
        {
            switch (f)
            {
                case FactId.ShiftStars: return new FactRange(0, 5);
                case FactId.ShiftsCompleted: return new FactRange(0, 100000);
                case FactId.PassengersDelivered: return new FactRange(0, 1000);
                case FactId.PassengersLost: return new FactRange(0, 1000);
                case FactId.ShiftFareCash: return new FactRange(0, 10000000);
                case FactId.CrewSize: return new FactRange(1, 8);
                case FactId.BusDamagePercent: return new FactRange(0, 100);
                case FactId.EventsSurvived: return new FactRange(0, 100);
                case FactId.StarStreak: return new FactRange(0, 1000);
                case FactId.SecondsToSpare: return new FactRange(0, 3600);
                case FactId.AllStopsServed: return new FactRange(0, 1);
                case FactId.CashBalance: return new FactRange(0, 1000000000);
                case FactId.LifetimeFares: return new FactRange(0, 10000000000.0);
                case FactId.Rank: return new FactRange(1, 10);
                case FactId.ChaosStamps: return new FactRange(0, 1000000);
                case FactId.ChaosBonusCapHit: return new FactRange(0, 1);
                case FactId.UpgradesBought: return new FactRange(0, 1000);
                case FactId.BusesOwned: return new FactRange(1, 100);
                case FactId.StationTypesUsed: return new FactRange(0, 64);
                case FactId.EventTypesSeen: return new FactRange(0, 64);
                case FactId.EventsTotal: return new FactRange(0, 100000);
                case FactId.PassengerTypesDelivered: return new FactRange(0, 64);
                case FactId.VipDelivered: return new FactRange(0, 1000);
                case FactId.LevelsPassed: return new FactRange(0, 20);        // 20 = Levels.LevelTable.Count
                case FactId.FreeModeUnlocked: return new FactRange(0, 1);
                case FactId.LevelFirstTryPasses: return new FactRange(0, 20);
                case FactId.LevelAttemptsSingle: return new FactRange(0, 1000000);
                case FactId.StageReached: return new FactRange(0, 3);
                case FactId.RecoveriesTotal: return new FactRange(0, 100000);
                case FactId.RejoinedMidShift: return new FactRange(0, 1);
                case FactId.ShiftFinishedAfterRecovery: return new FactRange(0, 1);
                case FactId.CrewAssists: return new FactRange(0, 1000);
                default: throw new ArgumentOutOfRangeException(nameof(f));
            }
        }
    }

    /// <summary>One event's worth of facts. Unset and NaN facts count as "not reported" and satisfy no clause, not even an at-most clause.</summary>
    public sealed class FactBatch
    {
        readonly double[] _v = new double[Facts.Count];
        readonly bool[] _set = new bool[Facts.Count];

        public FactBatch Set(FactId f, double value)
        {
            int i = (int)f;
            if (i < 0 || i >= Facts.Count) throw new ArgumentOutOfRangeException(nameof(f));
            if (double.IsNaN(value) || double.IsInfinity(value)) { _set[i] = false; return this; }
            _v[i] = value; _set[i] = true; return this;
        }

        public bool TryGet(FactId f, out double value) { int i = (int)f; value = _v[i]; return _set[i]; }
    }
}
