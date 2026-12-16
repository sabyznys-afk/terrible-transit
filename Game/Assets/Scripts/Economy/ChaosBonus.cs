using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Economy
{
    /// <summary>
    /// Chaos Bonus earned during one shift (F-091). Repeating the same kind of chaos pays 100 %, then 50 %, then 25 %,
    /// then nothing, and the total never exceeds 35 % of the base fare. The design names the 100/50/25 steps without
    /// saying what repeats; "the same kind within one shift" is the reading recorded in DR-0007.
    /// </summary>
    public sealed class ChaosBonus
    {
        private static readonly double[] Steps = { 1.0, 0.5, 0.25 };
        private readonly Dictionary<string, int> _seen = new Dictionary<string, int>(StringComparer.Ordinal);
        private double _fraction;

        /// <summary>Share of the base fare earned so far, 0 to <see cref="EconomyConstants.ChaosBonusCap"/>.</summary>
        public double Fraction => Math.Min(_fraction, EconomyConstants.ChaosBonusCap);

        /// <summary>Records one chaotic moment worth <paramref name="share"/> of the base fare; returns what it added.</summary>
        public double Add(string kind, double share)
        {
            if (string.IsNullOrEmpty(kind) || !(share > 0) || double.IsInfinity(share)) return 0;
            _seen.TryGetValue(kind, out int count);
            if (count >= Steps.Length) return 0;
            _seen[kind] = count + 1;
            double before = Fraction;
            _fraction += share * Steps[count];
            return Fraction - before;
        }

        /// <summary>The bonus in money for a fare, ready for <see cref="IEconomyService.AwardFare"/>.</summary>
        public double For(double baseFare) => baseFare > 0 ? baseFare * Fraction : 0;

        public void NewShift() { _seen.Clear(); _fraction = 0; }
    }
}
