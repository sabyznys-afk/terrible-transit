using NUnit.Framework;
using TerribleTransit.Levels;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>E05: the table that links passed levels to the old rank and garage stages (DR-0009).</summary>
    public class LevelGateMappingTests
    {
        [TestCase(0, 0, 4, 0)]
        [TestCase(0, 4, 4, 0)]
        [TestCase(0, 5, 4, 1)]
        [TestCase(0, 9, 4, 1)]
        [TestCase(0, 10, 4, 2)]
        [TestCase(0, 14, 4, 2)]
        [TestCase(0, 15, 4, 3)]
        [TestCase(0, 20, 4, 3)]   // never past the last stage
        [TestCase(2, 0, 4, 2)]    // a company that is further keeps its stage
        [TestCase(3, 5, 4, 3)]
        [TestCase(1, 10, 4, 2)]
        public void Passed_Levels_Open_The_Stage_Gates(int company, int passed, int stages, int expected) =>
            Assert.AreEqual(expected, DemoGame.StageForLevels(company, passed, stages));

        [Test] public void The_Stage_Never_Falls_When_More_Levels_Are_Passed()
        {
            for (int c = 0; c < 4; c++)
            {
                int last = -1;
                for (int p = 0; p <= LevelTable.Count; p++)
                {
                    int s = DemoGame.StageForLevels(c, p, 4);
                    Assert.GreaterOrEqual(s, last); Assert.GreaterOrEqual(s, c); last = s;
                }
            }
        }

        [Test] public void Levels_Open_In_Order_And_Free_Mode_After_Twenty()
        {
            var p = new LevelProgress();
            Assert.AreEqual(1, p.HighestUnlocked); Assert.IsFalse(p.FreeModeUnlocked);
            p.HighestPassed = LevelTable.Count - 1; Assert.AreEqual(LevelTable.Count, p.HighestUnlocked); Assert.IsFalse(p.FreeModeUnlocked);
            p.HighestPassed = LevelTable.Count; Assert.IsTrue(p.FreeModeUnlocked);
        }
    }
}
