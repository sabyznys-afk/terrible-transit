using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TerribleTransit.Audio.Tests
{
    public class MusicDirectorTests
    {
        const float Dt = 1f / 60f;
        static void Run(MusicDirector m, float sec, float chaos) { for (int i = 0; i < (int)(sec * 60); i++) m.Update(Dt, chaos); }

        [Test] public void Layers_Follow_Chaos_Level_With_Hysteresis_And_Fade()
        {
            var m = new MusicDirector(); m.RequestTheme(MusicTheme.RegionUrban); Run(m, 3f, 0.1f); Assert.IsTrue(m.LayerActive(0)); Assert.IsFalse(m.LayerActive(1));
            Run(m, 3f, 0.3f); Assert.IsTrue(m.LayerActive(1)); Assert.IsFalse(m.LayerActive(2)); Run(m, 3f, 0.9f); for (int i = 0; i < 4; i++) { Assert.IsTrue(m.LayerActive(i)); Assert.AreEqual(1f, m.Mix().CurrentLayers[i], 1e-4f); }
            Run(m, 0.2f, 0.72f); Assert.IsTrue(m.LayerActive(3), "0.72 is inside the hysteresis band of the chaos layer"); Run(m, 3f, 0.6f); Assert.IsFalse(m.LayerActive(3)); Assert.AreEqual(0f, m.Mix().CurrentLayers[3], 1e-4f);
        }

        [Test] public void No_Stem_Gain_Ever_Jumps_Abruptly_Over_A_Random_Chaos_And_Theme_Walk()
        {
            // A physical stem is (theme, layer); when a theme moves from the "current" to the "outgoing" slot its gain must stay continuous.
            var m = new MusicDirector(); var rnd = new Random(5); float[] prev = null; float worst = 0; float chaos = 0.3f; var themes = (MusicTheme[])Enum.GetValues(typeof(MusicTheme));
            for (int i = 0; i < 60 * 600; i++)
            {
                if (i % 300 == 0) chaos = (float)rnd.NextDouble(); if (i % 900 == 0) m.RequestTheme(themes[rnd.Next(1, themes.Length)]); m.Update(Dt, chaos);
                var cur = new float[themes.Length * 4]; var mix = m.Mix();
                for (int l = 0; l < 4; l++) { if (mix.Current != MusicTheme.Silent) cur[(int)mix.Current * 4 + l] += m.StemGain(false, l, 1f); if (mix.Outgoing != MusicTheme.Silent) cur[(int)mix.Outgoing * 4 + l] += m.StemGain(true, l, 1f); }
                if (prev != null) for (int k = 0; k < cur.Length; k++) worst = Math.Max(worst, Math.Abs(cur[k] - prev[k])); prev = cur;
            }
            Assert.Less(worst, 0.06f, "largest single-frame gain change of any physical stem (a cut would be ~1.0)");
        }
        [Test] public void Theme_Change_Waits_For_Bar_Boundary_Then_Crossfades_Equal_Power()
        {
            var m = new MusicDirector(); var ch = new List<(MusicTheme, MusicTheme)>(); m.ThemeChanged += (a, b) => ch.Add((a, b)); m.RequestTheme(MusicTheme.Garage); Run(m, 5f, 0.1f); Assert.AreEqual(MusicTheme.Garage, m.Current);
            m.RequestTheme(MusicTheme.RegionUrban); Assert.AreEqual(MusicTheme.Garage, m.Current, "not switched in the middle of a bar"); for (int i = 0; i < 60 * 10 && m.Current != MusicTheme.RegionUrban; i++) m.Update(Dt, 0.1f); Assert.AreEqual(MusicTheme.RegionUrban, m.Current); Assert.AreEqual(MusicTheme.Garage, m.Mix().Outgoing);
            Run(m, 1f, 0.1f); var mix = m.Mix(); Assert.AreEqual(1f, mix.CurrentFade * mix.CurrentFade + mix.OutgoingFade * mix.OutgoingFade, 1e-3f, "equal power"); Run(m, 3f, 0.1f); Assert.AreEqual(MusicTheme.Silent, m.Mix().Outgoing); Assert.AreEqual(2, ch.Count);
        }

        [Test] public void Missing_Clips_Never_Crash_And_Keep_Previous_Theme()
        {
            var have = new HashSet<MusicTheme> { MusicTheme.Garage }; var m = new MusicDirector(t => have.Contains(t)); var missing = new List<MusicTheme>(); m.MissingClip += missing.Add;
            m.RequestTheme(MusicTheme.RegionHills); Assert.AreEqual(MusicTheme.Silent, m.Current); Assert.AreEqual(1, missing.Count); m.RequestTheme(MusicTheme.Garage); Run(m, 2f, 0.2f); m.RequestTheme(MusicTheme.Results); Run(m, 10f, 0.2f);
            Assert.AreEqual(MusicTheme.Garage, m.Current); Assert.AreEqual(2, missing.Count); m.RequestTheme((MusicTheme)99); Assert.AreEqual(MusicTheme.Garage, m.Current); m.RequestTheme(MusicTheme.Silent); Run(m, 10f, 0.2f); Assert.AreEqual(MusicTheme.Silent, m.Current);
        }

        [Test] public void Volume_Duck_And_Bad_Input_Are_Clamped()
        {
            var m = new MusicDirector(); m.RequestTheme(MusicTheme.Garage); Run(m, 5f, 1f); Assert.AreEqual(1f, m.StemGain(false, 0, 1f), 1e-3f); m.UserVolume = 0.5f; Assert.AreEqual(0.5f, m.StemGain(false, 0, 1f), 1e-3f); Assert.AreEqual(0.5f * 0.25f, m.StemGain(false, 0, 0.25f), 1e-3f);
            m.UserVolume = float.NaN; Assert.AreEqual(0f, m.UserVolume); m.UserVolume = 7f; Assert.AreEqual(1f, m.UserVolume); m.UserVolume = -3f; Assert.AreEqual(0f, m.UserVolume);
            m.UserVolume = 1f; m.Update(float.NaN, 0.5f); m.Update(-1f, 0.5f); m.Update(Dt, float.NaN); m.Update(Dt, float.PositiveInfinity); Assert.IsFalse(float.IsNaN(m.StemGain(false, 0, float.NaN)));
        }

        [Test] public void Silence_To_Theme_Fades_In_From_Zero_And_Layers_Respond_To_Chaos_Only_When_Playing()
        {
            var m = new MusicDirector(); Run(m, 2f, 1f); Assert.AreEqual(0f, m.StemGain(false, 3, 1f)); m.RequestTheme(MusicTheme.RegionHighway); m.Update(Dt, 1f); Assert.Less(m.StemGain(false, 0, 1f), 0.05f); Run(m, 4f, 1f); Assert.Greater(m.StemGain(false, 3, 1f), 0.99f);
        }
    }
}