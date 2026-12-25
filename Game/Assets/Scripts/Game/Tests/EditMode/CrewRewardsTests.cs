using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Levels;
using TerribleTransit.Meta;

namespace TerribleTransit.Game.Tests
{
    /// <summary>A connected player books the host's verdict into its own company, once per shift (DR-0011, client rewards).</summary>
    public class CrewRewardsTests
    {
        const string Id = "0123456789abcdef0123456789abcdef";

        static ShiftReceipt Shift() => new ShiftReceipt { ShiftId = Id, Kind = ReceiptKind.Shift, Pay = true, Passed = true, Stars = 4, Cash = 200, Bonus = 30, Delivered = 12, Lost = 1, Missed = 0, Crew = 3 };

        static ShiftReceipt Level(bool passed) => new ShiftReceipt { ShiftId = Id, Kind = ReceiptKind.Level, Pay = true, Passed = passed, Level = 3, Stars = (byte)(passed ? 5 : 1), Cash = 90, TimeSec = 140f, Angry = 2, Crew = 2 };

        static LevelProgress Open() => new LevelProgress { AllOpen = true };

        [Test] public void A_Shift_Pays_The_Wallet_And_The_Company_Once()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            var r = Shift();
            Assert.IsTrue(r.Book(wallet, company, levels));
            Assert.IsFalse(r.Book(wallet, company, levels), "the host says it again while the results stand");
            Assert.AreEqual(230d, wallet.Get(Currency.Cash), 1e-9);
            Assert.AreEqual(Ranks.ReputationForShift(4), wallet.Get(Currency.Reputation), 1e-9);
            Assert.AreEqual(4f, wallet.StarsRolling);
            Assert.AreEqual(1, company.Shifts); Assert.AreEqual(200, company.Cash);
        }

        [Test] public void It_Stays_Booked_Once_Through_A_Saved_Wallet()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            Assert.IsTrue(Shift().Book(wallet, company, levels));
            Assert.IsTrue(CompanyEconomy.TryParse(wallet.Write(), out var loaded));
            Assert.IsFalse(Shift().Book(loaded, company, levels));
            Assert.AreEqual(1, company.Shifts);
        }

        [Test] public void Whoever_Only_Looked_In_At_The_Results_Is_Not_Paid()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            var r = Shift(); r.Pay = false;
            Assert.IsFalse(r.Book(wallet, company, levels));
            Assert.AreEqual(0d, wallet.Get(Currency.Cash)); Assert.AreEqual(0, company.Shifts);
        }

        [Test] public void A_Passed_Level_Counts_In_The_Players_Own_Campaign()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            Assert.IsTrue(Level(true).Book(wallet, company, levels));
            Assert.IsTrue(levels.Passed(3)); Assert.AreEqual(1, levels.Attempts[2]); Assert.AreEqual(90, levels.Cash);
            Assert.AreEqual(5, levels.Best[2].Stars); Assert.AreEqual(140, levels.Best[2].TimeSec); Assert.AreEqual(2, levels.Best[2].Angry);
            Assert.AreEqual(0, company.Shifts, "a level is not a plain shift");
            Assert.AreEqual(Ranks.ReputationForShift(5), wallet.Get(Currency.Reputation), 1e-9);
        }

        [Test] public void A_Failed_Level_Is_An_Attempt_With_Its_Share_Of_Pay_And_Nothing_Else()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            Assert.IsTrue(Level(false).Book(wallet, company, levels));
            Assert.IsFalse(levels.Passed(3)); Assert.AreEqual(1, levels.Attempts[2]);
            Assert.AreEqual(90d, wallet.Get(Currency.Cash), 1e-9);
            Assert.AreEqual(0d, wallet.Get(Currency.Reputation)); Assert.AreEqual(0f, wallet.StarsRolling);
        }

        [Test] public void A_Contract_Pays_The_Wallet_And_Moves_No_Campaign()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = Open();
            var r = Level(true); r.Kind = ReceiptKind.Contract; r.Level = 0;
            Assert.IsTrue(r.Book(wallet, company, levels));
            Assert.AreEqual(90d, wallet.Get(Currency.Cash), 1e-9);
            Assert.AreEqual(0, levels.PassedCount); Assert.AreEqual(0, company.Shifts);
        }

        [Test] public void It_Crosses_The_Wire_Unchanged()
        {
            var sent = Level(true); sent.Bonus = 7; sent.Delivered = 300; sent.Lost = 4; sent.Missed = 2; sent.Vips = 2;
            Assert.IsTrue(ShiftReceipt.TryDecode(sent.Encode(), out var got));
            Assert.AreEqual(sent.ShiftId, got.ShiftId);
            Assert.AreEqual(sent, got);
        }

        [Test] public void Damaged_Or_Impossible_Messages_Are_Refused()
        {
            var bytes = Shift().Encode();
            Assert.IsFalse(ShiftReceipt.TryDecode(new byte[0], out _));
            var cut = new byte[bytes.Length - 1]; Array.Copy(bytes, cut, cut.Length);
            Assert.IsFalse(ShiftReceipt.TryDecode(cut, out _));
            var longer = new byte[bytes.Length + 1]; Array.Copy(bytes, longer, bytes.Length);
            Assert.IsFalse(ShiftReceipt.TryDecode(longer, out _));
            var r = Shift(); r.Cash = -1; Assert.IsFalse(ShiftReceipt.TryDecode(r.Encode(), out _));
            r = Shift(); r.Stars = 9; Assert.IsFalse(ShiftReceipt.TryDecode(r.Encode(), out _));
            r = Level(true); r.Level = 200; Assert.IsFalse(ShiftReceipt.TryDecode(r.Encode(), out _));
        }

        [Test] public void The_Crew_Is_Whoever_Was_In_This_Shift()
        {
            var crew = new ShiftCrewRoll();
            crew.NewShift();
            crew.Note(2);                       // left before the end
            crew.Judged(new ulong[] { 1, 3 });  // aboard at the verdict
            Assert.IsTrue(crew.Worked(1)); Assert.IsTrue(crew.Worked(2)); Assert.IsTrue(crew.Worked(3));
            Assert.IsFalse(crew.Worked(4), "looked in after the verdict");
            crew.Note(4);
            Assert.IsFalse(crew.Worked(4), "and leaving afterwards does not change that");
            crew.NewShift();
            Assert.IsFalse(crew.Worked(1));
        }
    }
}
