using NUnit.Framework;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>Which rows open the title: days in a game with levels, the old "solo" row in automated runs and the demo.</summary>
    public class TitleLayoutTests
    {
        [Test] public void A_Campaign_Offers_Continue_New_Game_And_The_Level_List()
            => CollectionAssert.AreEqual(new[] { "continue", "newgame", "levels" }, TitleLayout.FirstRows(true, false, true));

        [Test] public void No_Campaign_Offers_New_Game_And_The_Level_List()
            => CollectionAssert.AreEqual(new[] { "newgame", "levels" }, TitleLayout.FirstRows(true, false, false));

        [Test] public void The_Demo_Keeps_Play_Alone([Values(true, false)] bool campaign)
            => CollectionAssert.AreEqual(new[] { "solo" }, TitleLayout.FirstRows(true, true, campaign));

        [Test] public void Without_Levels_The_Title_Keeps_Solo_For_The_Existing_Automated_Runs([Values(true, false)] bool demo, [Values(true, false)] bool campaign)
            => CollectionAssert.AreEqual(new[] { "solo" }, TitleLayout.FirstRows(false, demo, campaign));

        [Test] public void UsesDays_Only_With_Levels_Outside_The_Demo()
        {
            Assert.IsTrue(TitleLayout.UsesDays(true, false));
            Assert.IsFalse(TitleLayout.UsesDays(true, true));
            Assert.IsFalse(TitleLayout.UsesDays(false, false));
            Assert.IsFalse(TitleLayout.UsesDays(false, true));
        }
    }
}
