using NUnit.Framework;

namespace TerribleTransit.Game.Tests
{
    /// <summary>What the host says about a finished shift is said again while the results stand, so a player who came back hears it.</summary>
    public class ResultRepeatTests
    {
        [Test] public void Says_It_At_Once_Then_Every_Interval_While_The_Results_Stand()
        {
            var repeat = new ResultRepeat(2f);
            Assert.IsFalse(repeat.Due(false, 1f), "a running shift has nothing to say");
            Assert.IsTrue(repeat.Due(true, 0.1f), "the moment the results stand");
            Assert.IsFalse(repeat.Due(true, 1.9f));
            Assert.IsTrue(repeat.Due(true, 0.2f));
            Assert.IsFalse(repeat.Due(true, 0.1f));
        }

        [Test] public void The_Next_Result_Is_Said_At_Once_Again()
        {
            var repeat = new ResultRepeat(2f);
            Assert.IsTrue(repeat.Due(true, 0.1f));
            Assert.IsFalse(repeat.Due(false, 0.1f));
            Assert.IsTrue(repeat.Due(true, 0.1f));
        }
    }
}
