using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Economy.Tests
{
    public class ChaosShiftPropertyTests
    {
        /// <summary>E02 acceptance: the Chaos Bonus stays at or under 35 percent in a million random shifts.</summary>
        [Test]
        public void Bonus_Never_Passes_35_Percent_In_A_Million_Random_Shifts()
        {
            var kinds = new string[24];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = "kind" + i;
            var random = SeededRng.Create(20261216);
            var bonus = new ChaosBonus();
            var economy = new CompanyEconomy();
            int violations = 0, atCap = 0;
            for (int shift = 0; shift < 1_000_000; shift++)
            {
                bonus.NewShift();
                int moments = random.Next(12);
                for (int m = 0; m < moments; m++) bonus.Add(kinds[random.Next(kinds.Length)], random.NextDouble() * 0.2);
                double fare = random.NextDouble() * 5000;
                var paid = economy.AwardFare(shift.ToString(), fare, bonus.For(fare)).Value;
                if (bonus.Fraction < 0 || bonus.Fraction > EconomyConstants.ChaosBonusCap) violations++;
                if (paid.BonusApplied < 0 || paid.BonusApplied > fare * EconomyConstants.ChaosBonusCap) violations++;
                if (paid.Total > fare * (1 + EconomyConstants.ChaosBonusCap) + 1e-9) violations++;
                if (bonus.Fraction == EconomyConstants.ChaosBonusCap) atCap++;
            }
            Assert.AreEqual(0, violations);
            Assert.Greater(atCap, 0, "the random shifts reached the cap, so it was really tested");
        }
    }
}
