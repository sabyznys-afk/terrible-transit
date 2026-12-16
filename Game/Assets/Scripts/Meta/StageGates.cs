using System;
using System.Collections.Generic;

namespace TerribleTransit.Meta
{
    /// <summary>What a company must reach inside one stage before it moves up.</summary>
    public readonly struct StageGate
    {
        public readonly int MinShifts, Income, CashGate, StarsNeeded;
        public StageGate(int minShifts, int income, int cashGate, int starsNeeded) { MinShifts = minShifts; Income = income; CashGate = cashGate; StarsNeeded = starsNeeded; }
    }

    /// <summary>
    /// Stage gates S1 to S4 (F-094). The numbers are PROVISIONAL: they repeat Tools/Simulation/economy_tables.json (DR-0007,
    /// not approved by the owner); a test fails when the two differ. The star rule is DR-0006: 3 of the last 5 shifts.
    /// Stages are 0-based here; the last one has nothing to move up to.
    /// </summary>
    public static class StageGates
    {
        public const int Window = 5, GoodShiftsNeeded = 3;

        private static readonly StageGate[] Table =
        {
            new StageGate(7, 200, 1200, 2),
            new StageGate(12, 400, 5000, 3),
            new StageGate(13, 900, 12000, 3),
            new StageGate(12, 2000, 0, 5),
        };

        public static int Count => Table.Length;
        public static StageGate Get(int stage) => Table[stage];

        /// <summary>Whether a company with these totals in <paramref name="stage"/> moves up. Stars are oldest first.</summary>
        public static bool CanAdvance(int stage, int shifts, int cashInStage, IReadOnlyList<int> recentStars)
        {
            if (stage < 0 || stage >= Table.Length - 1 || recentStars == null || recentStars.Count < Window) return false;
            var gate = Table[stage];
            if (shifts < gate.MinShifts || cashInStage < gate.CashGate) return false;
            int good = 0;
            for (int i = recentStars.Count - Window; i < recentStars.Count; i++)
                if (recentStars[i] >= gate.StarsNeeded) good++;
            return good >= GoodShiftsNeeded;
        }
    }
}
