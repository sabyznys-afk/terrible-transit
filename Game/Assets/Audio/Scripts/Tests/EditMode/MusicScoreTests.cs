using NUnit.Framework;

namespace TerribleTransit.Audio.Tests
{
    /// <summary>H03: game state (events, broken systems, angry riders) to chaos level to music layers, on a fixed time step.</summary>
    public class MusicScoreTests
    {
        [Test] public void Chaos_Adds_Up_Events_Breakdowns_And_Angry_Riders_And_Stays_In_Range()
        {
            Assert.AreEqual(0f, MusicScore.Chaos(0, 0, 0, 0));
            Assert.AreEqual(0.25f, MusicScore.Chaos(1, 0, 0, 10), 1e-6f);
            Assert.AreEqual(0.3f, MusicScore.Chaos(0, 0b101, 0, 10), 1e-6f);
            Assert.AreEqual(0.25f, MusicScore.Chaos(0, 0, 5, 10), 1e-6f);
            Assert.AreEqual(1f, MusicScore.Chaos(9, 0xff, 10, 10));
            Assert.AreEqual(0f, MusicScore.Chaos(-3, 0, 4, 0), "nobody aboard, no share of angry riders");
        }

        [Test] public void Each_Step_Of_Trouble_Triggers_The_Next_Layer()
        {
            var d = new MusicDirector(); d.RequestTheme(MusicTheme.RegionUrban);
            void Expect(float chaos, int layers)
            {
                for (int i = 0; i < 180; i++) d.Update(1f / 60f, chaos);
                for (int l = 0; l < MusicDirector.LayerCount; l++) Assert.AreEqual(l < layers, d.LayerActive(l), "layer " + l + " at chaos " + chaos);
            }
            Expect(MusicScore.Chaos(0, 0, 0, 10), 1);
            Expect(MusicScore.Chaos(1, 0, 0, 10), 2);
            Expect(MusicScore.Chaos(2, 0, 0, 10), 3);
            Expect(MusicScore.Chaos(3, 0, 0, 10), 4);
            Expect(MusicScore.Chaos(0, 0, 0, 10), 1);
        }
    }
}
