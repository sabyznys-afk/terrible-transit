using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    public enum ReceiptKind : byte { Shift = 0, Level = 1, Contract = 2 }

    /// <summary>
    /// The host's verdict on a shift, as a connected player books it into its own company (DR-0011, client rewards).
    /// Money and stars are claimed in the wallet under the host's shift id, the same ids the host uses, so hearing it again books nothing.
    /// </summary>
    public struct ShiftReceipt
    {
        const int IdLength = 32, MostCash = 10000000;

        public string ShiftId; public ReceiptKind Kind;
        /// <summary>This player worked in the shift; somebody who only looked in at the results is told and not paid.</summary>
        public bool Pay;
        public bool Passed; public byte Level, Stars, Crew, Vips;
        public int Cash, Bonus, Angry, Delivered, Lost, Missed; public float TimeSec;

        /// <summary>True when this call booked it; false for a repeat, or a player who is not paid.</summary>
        public bool Book(CompanyEconomy wallet, Company company, LevelProgress levels)
        {
            if (!Pay) return false;
            var paid = wallet.AwardFare((Kind == ReceiptKind.Shift ? "shift:" : "level:") + ShiftId, Cash, Bonus);
            if (!paid.IsOk || paid.Value.WasDuplicate) return false;
            if (Passed)
            {
                wallet.Award("rep:" + ShiftId, Currency.Reputation, Ranks.ReputationForShift(Stars));
                wallet.RecordStars(ShiftId, Stars);
                wallet.Rank = Ranks.For(wallet.Get(Currency.Reputation));
            }
            // a plain shift that did not pass is a night shift too short to count: its fares are paid above and no more
            if (Kind == ReceiptKind.Shift) { if (Passed) company.Record(Stars, Cash); }
            else if (Kind == ReceiptKind.Level) levels.Credit(Level, Passed, TimeSec, Angry, Stars, Cash);
            return true;
        }

        public byte[] Encode()
        {
            var w = new ByteWriter();
            w.Str(ShiftId, IdLength); w.U8((byte)Kind); w.Bool(Pay); w.Bool(Passed); w.U8(Level); w.U8(Stars); w.U8(Crew); w.U8(Vips);
            w.I32(Cash); w.I32(Bonus); w.I32(Angry); w.I32(Delivered); w.I32(Lost); w.I32(Missed); w.F32(TimeSec);
            return w.ToArray();
        }

        public static bool TryDecode(byte[] data, out ShiftReceipt receipt)
        {
            var r = new ByteReader(data);
            receipt = new ShiftReceipt
            {
                ShiftId = r.Str(), Kind = (ReceiptKind)r.U8(), Pay = r.Bool(), Passed = r.Bool(), Level = r.U8(), Stars = r.U8(), Crew = r.U8(), Vips = r.U8(),
                Cash = r.I32(), Bonus = r.I32(), Angry = r.I32(), Delivered = r.I32(), Lost = r.I32(), Missed = r.I32(), TimeSec = r.F32()
            };
            var v = receipt;
            bool level = v.Kind == ReceiptKind.Level ? v.Level >= 1 && v.Level <= LevelTable.Count : v.Level == 0;
            return r.Ok && r.AtEnd && v.ShiftId.Length > 0 && v.Kind <= ReceiptKind.Contract && level && v.Stars >= 1 && v.Stars <= 5 &&
                v.Cash >= 0 && v.Cash <= MostCash && v.Bonus >= 0 && v.Bonus <= MostCash && v.Angry >= 0 && v.Delivered >= 0 && v.Lost >= 0 && v.Missed >= 0 &&
                v.TimeSec >= 0f && v.TimeSec < float.MaxValue;
        }
    }

    /// <summary>Host: who has worked in the running shift - everybody aboard at the verdict and everybody who left before it.</summary>
    public sealed class ShiftCrewRoll
    {
        readonly HashSet<ulong> _players = new HashSet<ulong>();
        bool _judged;

        public void NewShift() { _players.Clear(); _judged = false; }

        /// <summary>Somebody left; it counts only while the shift still runs.</summary>
        public void Note(ulong player) { if (!_judged) _players.Add(player); }

        public void Judged(IEnumerable<ulong> aboard) { foreach (var p in aboard) Note(p); _judged = true; }

        public bool Worked(ulong player) => _players.Contains(player);
    }
}
