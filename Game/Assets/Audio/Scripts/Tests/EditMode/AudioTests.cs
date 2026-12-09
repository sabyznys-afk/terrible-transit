using System;
using NUnit.Framework;

namespace TerribleTransit.Audio.Tests
{
    public class AudioTests
    {
        [Test] public void Ducking_Under_VoiceChat_Reduces_Music_About_12dB_And_Recovers()
        {
            float baseline = LoudnessRender.RmsDb(0.5f, 99f, 100f, 0.5f, 1.5f);                 // no voice in the window
            float ducked = LoudnessRender.RmsDb(0.5f, 0f, 10f, 1.5f, 2.5f);                    // voice on, measured after attack settled
            Assert.AreEqual(-12f, ducked - baseline, 0.5f, "ducking depth (measured on the synthetic render)");
            float recovered = LoudnessRender.RmsDb(0.5f, 0f, 1f, 3.0f, 4.0f);                  // voice ended at 1 s, 2 s release (>= 5 time constants)
            Assert.AreEqual(0f, recovered - baseline, 0.3f, "music returns to baseline after release");
        }

        [Test] public void Ducking_DoesNotTouch_VoiceChat_Ui_Master()
        {
            var d = new DuckingController(); for (int i = 0; i < 48000; i++) d.Update(true, 1f / 48000);
            Assert.AreEqual(1f, d.GainFor(AudioBusId.VoiceChat)); Assert.AreEqual(1f, d.GainFor(AudioBusId.Ui)); Assert.AreEqual(1f, d.GainFor(AudioBusId.Master));
            Assert.Less(d.GainFor(AudioBusId.Music), 0.3f); Assert.Less(d.GainFor(AudioBusId.Sfx), 0.3f); Assert.Less(d.GainFor(AudioBusId.Ambience), 0.3f);
        }

        [Test] public void Ducking_Attack_IsFasterThan_Release()
        {
            var a = new DuckingController(); a.Update(true, 0.05f); float attack = a.CurrentDb;
            var r = new DuckingController(); for (int i = 0; i < 20; i++) r.Update(true, 0.05f); float deep = r.CurrentDb; r.Update(false, 0.05f);
            Assert.Less(attack, -6f); Assert.Greater(r.CurrentDb - deep, 0f); Assert.Less(r.CurrentDb - deep, 3f, "release is gradual");
        }

        [Test] public void Ducking_BadInput_IsIgnored_Or_Throws()
        {
            var d = new DuckingController(); d.Update(true, 0f); d.Update(true, -1f); d.Update(true, float.NaN); Assert.AreEqual(0f, d.CurrentDb);
            Assert.Throws<ArgumentOutOfRangeException>(() => new DuckingController(+3f));
        }

        [Test] public void VoiceLimiter_NeverExceeds_Capacity_Evicts_LowestPriority_Oldest_First()
        {
            var l = new VoiceLimiter(3); Assert.IsTrue(l.TryStart(1, 5, out _)); Assert.IsTrue(l.TryStart(2, 1, out _)); Assert.IsTrue(l.TryStart(3, 1, out _));
            Assert.IsFalse(l.TryStart(4, 1, out int ev), "tie does not evict"); Assert.AreEqual(-1, ev);
            Assert.IsTrue(l.TryStart(5, 2, out ev)); Assert.AreEqual(2, ev, "oldest of the lowest priority"); Assert.AreEqual(3, l.Active);
            Assert.IsTrue(l.TryStart(5, 9, out ev), "re-start is idempotent"); Assert.AreEqual(-1, ev); Assert.AreEqual(3, l.Active);
            l.Stop(5); l.Stop(5); Assert.AreEqual(2, l.Active);
        }

        [Test] public void VoiceLimiter_Stress_StaysWithinCapacity()
        {
            var l = new VoiceLimiter(AudioDefaults.MaxVoices); var rnd = new Random(7);
            for (int i = 0; i < 5000; i++) { l.TryStart(rnd.Next(0, 200), rnd.Next(0, 10), out _); if (rnd.Next(3) == 0) l.Stop(rnd.Next(0, 200)); Assert.LessOrEqual(l.Active, l.Capacity); }
            Assert.Throws<ArgumentOutOfRangeException>(() => new VoiceLimiter(0));
        }

        [Test] public void Db_Conversions_RoundTrip() { Assert.AreEqual(0.5011872f, DuckingController.DbToLinear(-6f), 1e-4f); Assert.AreEqual(-6f, DuckingController.LinearToDb(DuckingController.DbToLinear(-6f)), 1e-3f); }
    }
}