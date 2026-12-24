using NUnit.Framework;

namespace TerribleTransit.Game.EditModeTests
{
    public sealed class SummaryTitleTests
    {
        [Test] public void End_Of_Route_Title_Tells_Each_Player_What_Comes_Next()
        {
            Assert.AreEqual("game.summary.title", ShiftHud.SummaryTitleKey(false, false));
            Assert.AreEqual("game.summary.title_net", ShiftHud.SummaryTitleKey(true, false), "the host ends the shift from the menu");
            Assert.AreEqual("game.summary.title_client", ShiftHud.SummaryTitleKey(true, true), "a client has no such item and waits");
        }
    }
}
