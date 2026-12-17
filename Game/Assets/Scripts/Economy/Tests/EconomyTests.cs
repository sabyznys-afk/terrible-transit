using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Economy.Tests
{
    public class EconomyTests
    {
        [Test]
        public void Bonus_Never_Passes_35_Percent_In_A_Million_Random_Fares()
        {
            var random = SeededRng.Create(1234);
            var economy = new CompanyEconomy();
            var bonus = new ChaosBonus();
            for (int i = 0; i < 1_000_000; i++)
            {
                if (random.Next(20) == 0) bonus.NewShift();
                bonus.Add("kind" + random.Next(12), random.NextDouble());
                double fare = random.NextDouble() * 5000;
                double raw = random.Next(2) == 0 ? bonus.For(fare) : (random.NextDouble() - 0.25) * 20000;
                var paid = economy.AwardFare("r" + i, fare, raw).Value;
                Assert.That(bonus.Fraction, Is.InRange(0.0, EconomyConstants.ChaosBonusCap));
                Assert.That(paid.BonusApplied, Is.InRange(0.0, fare * EconomyConstants.ChaosBonusCap));
            }
        }

        [Test]
        public void Repeating_The_Same_Chaos_Pays_100_50_25_Then_Nothing()
        {
            var bonus = new ChaosBonus();
            Assert.That(bonus.Add("swerve", 0.08), Is.EqualTo(0.08).Within(1e-12));
            Assert.That(bonus.Add("swerve", 0.08), Is.EqualTo(0.04).Within(1e-12));
            Assert.That(bonus.Add("swerve", 0.08), Is.EqualTo(0.02).Within(1e-12));
            Assert.That(bonus.Add("swerve", 0.08), Is.Zero);
            Assert.That(bonus.Add("jump", 0.08), Is.EqualTo(0.08).Within(1e-12));
            Assert.That(bonus.Add("jump", double.NaN), Is.Zero);
            Assert.That(bonus.Add("jump", -1), Is.Zero);
            bonus.NewShift();
            Assert.That(bonus.Fraction, Is.Zero);
        }

        [Test]
        public void A_Replayed_Reward_Pays_Once_In_Every_Currency()
        {
            var economy = new CompanyEconomy();
            Assert.That(economy.AwardFare("s1:0:7", 100, 10).Value.Total, Is.EqualTo(110));
            Assert.That(economy.AwardFare("s1:0:7", 100, 10).Value.WasDuplicate, Is.True);
            Assert.That(economy.Award("s1:rep", Currency.Reputation, 5).Value, Is.True);
            Assert.That(economy.Award("s1:rep", Currency.Reputation, 5).Value, Is.False);
            Assert.That(economy.Award("s1:stamp", Currency.ChaosStamps, 1).Value, Is.True);
            Assert.That(economy.Get(Currency.Cash), Is.EqualTo(110));
            Assert.That(economy.Get(Currency.Reputation), Is.EqualTo(5));
            Assert.That(economy.Get(Currency.ChaosStamps), Is.EqualTo(1));
        }

        [Test]
        public void Spending_Never_Goes_Below_Zero_And_Bad_Amounts_Are_Refused()
        {
            var economy = new CompanyEconomy();
            economy.Award("a", Currency.Cash, 50);
            Assert.That(economy.TrySpend(Currency.Cash, 60, "paint").IsOk, Is.False);
            Assert.That(economy.TrySpend(Currency.Cash, -1, "paint").IsOk, Is.False);
            Assert.That(economy.TrySpend(Currency.Cash, double.NaN, "paint").IsOk, Is.False);
            Assert.That(economy.TrySpend(Currency.Cash, 50, "paint").IsOk, Is.True);
            Assert.That(economy.Get(Currency.Cash), Is.Zero);
            Assert.That(economy.Award("b", Currency.Cash, double.PositiveInfinity).IsOk, Is.False);
            Assert.That(economy.Award("c", (Currency)9, 1).IsOk, Is.False);
            Assert.That(economy.AwardFare("d\ne", 1, 0).IsOk, Is.False);
        }

        [Test]
        public void Stars_Average_The_Last_Five_Shifts_Once_Each()
        {
            var economy = new CompanyEconomy();
            Assert.That(economy.StarsRolling, Is.Zero);
            for (int i = 0; i < 7; i++) economy.RecordStars("shift" + i, i < 2 ? 1 : 4);
            economy.RecordStars("shift6", 1);
            Assert.That(economy.StarsRolling, Is.EqualTo(4f));
            Assert.That(economy.RecordStars("x", 6).IsOk, Is.False);
        }

        [Test]
        public void The_Company_Survives_Saving_And_Refuses_Damage()
        {
            var economy = new CompanyEconomy { Rank = 3 };
            economy.AwardFare("fare", 12.5, 2);
            economy.RecordStars("s", 5);
            Assert.That(CompanyEconomy.TryParse(economy.Write(), out var loaded), Is.True);
            Assert.That(loaded.Get(Currency.Cash), Is.EqualTo(14.5));
            Assert.That(loaded.Rank, Is.EqualTo(3));
            Assert.That(loaded.StarsRolling, Is.EqualTo(5f));
            Assert.That(loaded.AwardFare("fare", 12.5, 2).Value.WasDuplicate, Is.True);
            foreach (var bad in new[] { null, "", "2", economy.Write().Replace("14.5", "-1"), economy.Write().Replace("14.5", "NaN"), "1\n0 0\n1\n\n" })
                Assert.That(CompanyEconomy.TryParse(bad, out _), Is.False, bad);
        }
    }
}
