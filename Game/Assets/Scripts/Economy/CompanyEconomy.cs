using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TerribleTransit.Contracts;

namespace TerribleTransit.Economy
{
    /// <summary>
    /// The shared company's money (F-090): Cash, Reputation and Chaos Stamps, held by the host. Every grant carries a
    /// reward id and pays once, so a reconnect that replays a shift's results changes nothing.
    /// </summary>
    public sealed class CompanyEconomy : IEconomyService
    {
        /// <summary>How many paid reward ids are remembered; far more than one shift can grant.</summary>
        public const int RememberedRewards = 4096;
        /// <summary>Shifts in the rolling Stars average (the same window as the promotion rule, DR-0006).</summary>
        public const int StarWindow = 5;
        private const double Largest = 1e12;

        private readonly double[] _balances = new double[3];
        private readonly HashSet<string> _paid = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _order = new Queue<string>();
        private readonly Queue<int> _stars = new Queue<int>();

        public event Action<Currency, double> Changed;

        public double Get(Currency c) => _balances[(int)c];
        public float StarsRolling => _stars.Count == 0 ? 0f : (float)_stars.Average();
        /// <summary>Set by the progression rules; rank names and thresholds are an open owner decision.</summary>
        public int Rank { get; set; } = 1;

        public Result<FareBreakdown> AwardFare(string rewardId, double baseFare, double chaosBonusRaw)
        {
            if (!ValidId(rewardId) || !Valid(baseFare) || double.IsNaN(chaosBonusRaw))
                return Result<FareBreakdown>.Fail(ErrorCode.InvalidArgument);
            if (!Claim(rewardId)) return Result<FareBreakdown>.Ok(new FareBreakdown(baseFare, 0, 0, 0, true));
            double applied = Math.Max(0, Math.Min(chaosBonusRaw, baseFare * EconomyConstants.ChaosBonusCap));
            double total = baseFare + applied;
            Credit(Currency.Cash, total);
            return Result<FareBreakdown>.Ok(new FareBreakdown(baseFare, applied, Math.Max(0, chaosBonusRaw - applied), total, false));
        }

        /// <summary>Grants any currency once per reward id. Returns false in the value when the id was already paid.</summary>
        public Result<bool> Award(string rewardId, Currency c, double amount)
        {
            if (!ValidId(rewardId) || !Known(c) || !Valid(amount)) return Result<bool>.Fail(ErrorCode.InvalidArgument);
            if (!Claim(rewardId)) return Result<bool>.Ok(false);
            Credit(c, amount);
            return Result<bool>.Ok(true);
        }

        public Result TrySpend(Currency c, double amount, string reason)
        {
            if (!Known(c) || !Valid(amount)) return Result.Fail(ErrorCode.InvalidArgument);
            if (_balances[(int)c] < amount) return Result.Fail(ErrorCode.Denied, "insufficient");
            _balances[(int)c] -= amount;
            Changed?.Invoke(c, _balances[(int)c]);
            return Result.Ok;
        }

        /// <summary>Adds a finished shift's 1 to 5 stars to the rolling average, once per shift.</summary>
        public Result<bool> RecordStars(string shiftId, int stars)
        {
            if (!ValidId(shiftId) || stars < 1 || stars > 5) return Result<bool>.Fail(ErrorCode.InvalidArgument);
            if (!Claim("stars:" + shiftId)) return Result<bool>.Ok(false);
            _stars.Enqueue(stars);
            while (_stars.Count > StarWindow) _stars.Dequeue();
            return Result<bool>.Ok(true);
        }

        public string Write()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join("\n", "1",
                string.Join(" ", _balances.Select(b => b.ToString("R", c))),
                Rank.ToString(c),
                string.Join(" ", _stars.Select(s => s.ToString(c))),
                string.Join("\t", _order));
        }

        /// <summary>Restores a saved company; a damaged or impossible save is refused as a whole.</summary>
        public static bool TryParse(string text, out CompanyEconomy economy)
        {
            economy = null;
            var lines = text?.Split('\n');
            if (lines == null || lines.Length != 5 || lines[0] != "1") return false;
            var c = CultureInfo.InvariantCulture;
            var result = new CompanyEconomy();
            var balances = lines[1].Split(' ');
            if (balances.Length != result._balances.Length) return false;
            for (int i = 0; i < balances.Length; i++)
                if (!double.TryParse(balances[i], NumberStyles.Float, c, out result._balances[i]) || !Valid(result._balances[i])) return false;
            if (!int.TryParse(lines[2], NumberStyles.Integer, c, out int rank) || rank < 1) return false;
            result.Rank = rank;
            foreach (var item in lines[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(item, NumberStyles.Integer, c, out int stars) || stars < 1 || stars > 5) return false;
                result._stars.Enqueue(stars);
            }
            if (result._stars.Count > StarWindow) return false;
            foreach (var id in lines[4].Split(new[] { '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (!result.Claim(id)) return false;
            economy = result;
            return true;
        }

        private bool Claim(string id)
        {
            if (!_paid.Add(id)) return false;
            _order.Enqueue(id);
            while (_order.Count > RememberedRewards) _paid.Remove(_order.Dequeue());
            return true;
        }

        private void Credit(Currency c, double amount)
        {
            _balances[(int)c] = Math.Min(Largest, _balances[(int)c] + amount);
            Changed?.Invoke(c, _balances[(int)c]);
        }

        private static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.IndexOf('\t') < 0 && id.IndexOf('\n') < 0;
        private static bool Valid(double amount) => amount >= 0 && amount <= Largest;
        private static bool Known(Currency c) => c >= Currency.Cash && c <= Currency.ChaosStamps;
    }
}
