using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Levels;
using TerribleTransit.Save;

namespace TerribleTransit.Game
{
    /// <summary>E07: what one copy of the company holds, in the few numbers a player can tell two copies apart by.</summary>
    public struct CloudSide
    {
        /// <summary>Levels passed.</summary>
        public int Days;
        /// <summary>Wallet cash and rank.</summary>
        public int Cash, Rank;
        /// <summary>The company's finished shifts and money in its current stage.</summary>
        public int Shifts, CompanyCash;

        public static CloudSide Of(SaveDocument doc)
        {
            var side = new CloudSide { Rank = 1 };
            if (doc == null) return side;
            if (Company.TryParse(doc.Get(CompanyStorage.Field), out var company)) { side.Shifts = company.Shifts; side.CompanyCash = company.Cash; }
            if (doc.Get("levels") is string levels && LevelProgress.TryParse(levels, out var progress)) side.Days = progress.PassedCount;
            // the economy's lines are stored in one field, separated by the unit separator (DemoGameLive)
            if (doc.Get("economy") is string money && CompanyEconomy.TryParse(money.Replace('\u001f', '\n'), out var economy))
            {
                side.Cash = (int)economy.Get(Currency.Cash); side.Rank = economy.Rank;
            }
            return side;
        }
    }
}
