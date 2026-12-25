using NUnit.Framework;
using TerribleTransit.Levels;

namespace TerribleTransit.Game.EditModeTests
{
    public sealed class ClientResultSoundTests
    {
        // the stars travel more often than the level's verdict: a client waits for the verdict before it hears them
        [Test] public void A_Client_Hears_No_Stars_Before_The_Level_Is_Judged()
        {
            Assert.IsTrue(DemoGame.StarsAwaitVerdict(true, 3, false, LevelStatus.Running), "nothing heard from the host yet");
            Assert.IsTrue(DemoGame.StarsAwaitVerdict(true, 3, true, LevelStatus.Running));
            Assert.IsFalse(DemoGame.StarsAwaitVerdict(true, 3, true, LevelStatus.Passed));
            Assert.IsFalse(DemoGame.StarsAwaitVerdict(true, 3, true, LevelStatus.Failed), "judged: the failed flag silences the one star");
            Assert.IsFalse(DemoGame.StarsAwaitVerdict(true, 0, true, LevelStatus.Running), "free driving has no verdict");
            Assert.IsFalse(DemoGame.StarsAwaitVerdict(false, 3, false, LevelStatus.Running), "the host judges at once");
        }

        [Test] public void A_Client_Hears_The_Level_End_Once()
        {
            Assert.AreEqual("sfx.level.pass", DemoGame.LevelEndSound(LevelStatus.Running, LevelStatus.Passed, LevelFailReason.None));
            Assert.AreEqual("sfx.level.fail.time_up", DemoGame.LevelEndSound(LevelStatus.Running, LevelStatus.Failed, LevelFailReason.TimeUp));
            Assert.IsNull(DemoGame.LevelEndSound(LevelStatus.Passed, LevelStatus.Passed, LevelFailReason.None));
            Assert.IsNull(DemoGame.LevelEndSound(LevelStatus.Running, LevelStatus.Running, LevelFailReason.None));
        }
    }
}
