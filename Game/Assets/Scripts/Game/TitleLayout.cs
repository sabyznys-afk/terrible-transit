using System.Collections.Generic;

namespace TerribleTransit.Game
{
    /// <summary>Which rows open the title: the days (Continue, New game, Levels) or the old single "solo" row. Pure, so it is tested without a scene.</summary>
    public static class TitleLayout
    {
        /// <summary>Days replace "solo" only in a game with levels. Automated runs (levels off) and the demo keep "solo".</summary>
        public static bool UsesDays(bool levelsOn, bool demo) => levelsOn && !demo;

        /// <summary>Ids of the first title rows.</summary>
        public static string[] FirstRows(bool levelsOn, bool demo, bool hasCampaign)
        {
            if (!UsesDays(levelsOn, demo)) return new[] { "solo" };
            var rows = new List<string>();
            if (hasCampaign) rows.Add("continue");
            rows.Add("newgame"); rows.Add("levels");
            return rows.ToArray();
        }
    }
}
