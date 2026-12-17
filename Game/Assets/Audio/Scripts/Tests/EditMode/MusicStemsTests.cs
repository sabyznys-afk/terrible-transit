using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TerribleTransit.Audio.Tests
{
    /// <summary>
    /// H03: the real stem manifest (Documentation/AUDIO_MUSIC_STEMS_MANIFEST.json, written by Tools/Audio/make_music.py) driven through the real MusicDirector.
    /// The audio itself is a CANDIDATE nobody has listened to; these tests prove the wiring facts: grid, thresholds, files, and that the director's
    /// layer gains pick exactly the manifest stems the chaos level asks for. Runs in Unity EditMode and on a plain .NET runner (Tests/Music.DotNet).
    /// </summary>
    public class MusicStemsTests
    {
        const float Dt = 1f / 60f;
        static readonly string[] LayerNames = { "base", "rhythm", "tension", "chaos" };

        sealed class Stem { public string Theme, Id, Name, File; public int Layer; }
        sealed class Manifest { public float Bpm; public int BeatsPerBar, Bars, LoopSamples, Rate; public float[] Thresholds; public List<Stem> Stems = new List<Stem>(); public string Root; }

        static string RepoRoot()
        {
#if UNITY_2017_1_OR_NEWER
            return Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", ".."));
#else
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Game", "Assets"))) d = d.Parent;
            if (d == null) throw new InvalidOperationException("repository root not found above " + AppContext.BaseDirectory);
            return d.FullName;
#endif
        }

        static Manifest Load()
        {
            string root = RepoRoot(); string txt = File.ReadAllText(Path.Combine(root, "Documentation", "AUDIO_MUSIC_STEMS_MANIFEST.json"));
            var m = new Manifest { Root = root };
            m.Bpm = float.Parse(Regex.Match(txt, "\"bpm\": ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
            m.BeatsPerBar = int.Parse(Regex.Match(txt, "\"beats_per_bar\": (\\d+)").Groups[1].Value); m.Bars = int.Parse(Regex.Match(txt, "\"bars\": (\\d+)").Groups[1].Value);
            m.LoopSamples = int.Parse(Regex.Match(txt, "\"loop_samples\": (\\d+)").Groups[1].Value); m.Rate = int.Parse(Regex.Match(txt, "\"sample_rate\": (\\d+)").Groups[1].Value);
            var th = Regex.Match(txt, "\"chaos_thresholds\": \\[([^\\]]*)\\]").Groups[1].Value.Split(new[] { ',', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            m.Thresholds = new float[th.Length]; for (int i = 0; i < th.Length; i++) m.Thresholds[i] = float.Parse(th[i], CultureInfo.InvariantCulture);
            foreach (Match s in Regex.Matches(txt, "\"theme\": \"(\\w+)\", \"id\": \"(\\w+)\", \"layer\": (\\d+), \"name\": \"(\\w+)\", \"file\": \"([^\"]+)\""))
                m.Stems.Add(new Stem { Theme = s.Groups[1].Value, Id = s.Groups[2].Value, Layer = int.Parse(s.Groups[3].Value), Name = s.Groups[4].Value, File = s.Groups[5].Value });
            return m;
        }

        static long RealOrPointerSize(string path)
        {   // a checkout without Git LFS holds a pointer file whose "size" line is the real size
            var b = new byte[200]; int n; using (var f = File.OpenRead(path)) n = f.Read(b, 0, b.Length); string head = System.Text.Encoding.ASCII.GetString(b, 0, n);
            if (!head.StartsWith("version https://git-lfs")) return new FileInfo(path).Length;
            return long.Parse(Regex.Match(head, "size (\\d+)").Groups[1].Value);
        }

        static MusicTheme ThemeOf(string name) => (MusicTheme)Enum.Parse(typeof(MusicTheme), name);
        static Stem StemFor(Manifest m, MusicTheme t, int layer) => m.Stems.Find(s => s.Theme == t.ToString() && s.Layer == layer);
        static bool Complete(Manifest m, MusicTheme t) { for (int l = 0; l < MusicDirector.LayerCount; l++) { var s = StemFor(m, t, l); if (s == null || !File.Exists(Path.Combine(m.Root, s.File))) return false; } return true; }
        static void Run(MusicDirector d, float sec, float chaos) { for (int i = 0; i < (int)(sec * 60); i++) d.Update(Dt, chaos); }

        /// <summary>Stems whose effective gain is above 0.5, as manifest file names: what the engine side would actually hear.</summary>
        static HashSet<string> Audible(MusicDirector d, Manifest m)
        {
            var set = new HashSet<string>(); var mix = d.Mix();
            foreach (var s in m.Stems) if (ThemeOf(s.Theme) == mix.Current && d.StemGain(false, s.Layer, 1f) > 0.5f) set.Add(s.File);
            return set;
        }

        [Test] public void Manifest_Matches_Director_Grid_And_Thresholds()
        {
            var m = Load();
            Assert.AreEqual(MusicDirector.Bpm, m.Bpm, 1e-4f); Assert.AreEqual(MusicDirector.BeatsPerBar, m.BeatsPerBar);
            Assert.AreEqual(MusicDirector.LayerCount, m.Thresholds.Length); for (int i = 0; i < m.Thresholds.Length; i++) Assert.AreEqual(MusicDirector.ChaosThresholds[i], m.Thresholds[i], 1e-6f, "threshold " + i);
            Assert.AreEqual(44100, m.Rate);
            double exact = m.Bars * MusicDirector.BarSeconds * m.Rate; Assert.LessOrEqual(Math.Abs(m.LoopSamples - exact), 1.0, "loop length must be a whole number of bars (to within one sample)");
        }

        [Test] public void Every_Music_Theme_Has_Four_Aligned_Stem_Files_Of_One_Loop_Length()
        {
            var m = Load();
            foreach (MusicTheme t in Enum.GetValues(typeof(MusicTheme)))
            {
                if (t == MusicTheme.Silent) { Assert.IsNull(StemFor(m, t, 0)); continue; }
                for (int l = 0; l < MusicDirector.LayerCount; l++)
                {
                    var s = StemFor(m, t, l); Assert.IsNotNull(s, t + " layer " + l); Assert.AreEqual(LayerNames[l], s.Name); string p = Path.Combine(m.Root, s.File); Assert.IsTrue(File.Exists(p), p);
                    Assert.AreEqual(44L + 2L * m.LoopSamples, RealOrPointerSize(p), s.File + ": 44-byte WAV header + 16-bit mono loop of exactly the bar grid");
                }
            }
            Assert.AreEqual(5 * MusicDirector.LayerCount, m.Stems.Count, "garage, results and three regions, 4 layers each");
        }

        [Test] public void Director_Picks_The_Manifest_Stems_That_The_Chaos_Level_Asks_For()
        {
            var m = Load();
            foreach (MusicTheme t in Enum.GetValues(typeof(MusicTheme)))
            {
                if (t == MusicTheme.Silent) continue;
                var d = new MusicDirector(x => Complete(m, x)); d.RequestTheme(t); Assert.AreEqual(t, d.Current, "all stems exist so the theme starts");
                foreach (float chaos in new[] { 0f, 0.1f, 0.24f, 0.26f, 0.3f, 0.49f, 0.51f, 0.74f, 0.76f, 1f })     // rising staircase
                {
                    Run(d, 3f, chaos); var expect = new HashSet<string>(); for (int l = 0; l < 4; l++) if (chaos >= m.Thresholds[l]) expect.Add(StemFor(m, t, l).File);
                    CollectionAssert.AreEquivalent(expect, Audible(d, m), t + " at chaos " + chaos);
                }
                Run(d, 3f, 0.7f); Assert.IsTrue(Audible(d, m).Contains(StemFor(m, t, 3).File), "0.7 is inside the hysteresis band of the chaos stem, it stays on");
                foreach (float chaos in new[] { 0.6f, 0.45f, 0.2f, 0f })                                              // falling staircase: gone once below threshold - hysteresis
                {
                    Run(d, 3f, chaos); var expect = new HashSet<string>(); for (int l = 0; l < 4; l++) if (l == 0 || chaos >= m.Thresholds[l] - MusicDirector.Hysteresis - 1e-4f) expect.Add(StemFor(m, t, l).File);
                    CollectionAssert.AreEquivalent(expect, Audible(d, m), t + " falling to chaos " + chaos);
                }
                Assert.AreEqual(1, Audible(d, m).Count, "calm: only the base bed");
            }
        }

        [Test] public void A_Layer_Fades_In_Rather_Than_Cutting_When_Chaos_Rises()
        {
            var m = Load(); var d = new MusicDirector(x => Complete(m, x)); d.RequestTheme(MusicTheme.RegionUrban); Run(d, 3f, 0.1f);
            float before = d.StemGain(false, 1, 1f); Assert.AreEqual(0f, before); d.Update(Dt, 0.4f); float first = d.StemGain(false, 1, 1f); Assert.Greater(first, 0f); Assert.Less(first, 0.05f, "first frame after the threshold: a ramp, not a cut");
        }

        [Test] public void Theme_Without_Complete_Stems_Is_Reported_Missing_Not_Played()
        {
            var m = Load(); m.Stems.RemoveAll(s => s.Id == "coast" && s.Layer == 3); var d = new MusicDirector(x => Complete(m, x)); var missing = new List<MusicTheme>(); d.MissingClip += missing.Add;
            d.RequestTheme(MusicTheme.RegionHighway); Assert.AreEqual(MusicTheme.Silent, d.Current); CollectionAssert.AreEqual(new[] { MusicTheme.RegionHighway }, missing);
            d.RequestTheme(MusicTheme.RegionHills); Assert.AreEqual(MusicTheme.RegionHills, d.Current);
        }

        [Test] public void Region_Themes_Cover_City_Coast_And_Highland_Routes()
        {
            string txt = File.ReadAllText(Path.Combine(RepoRoot(), "Documentation", "AUDIO_MUSIC_STEMS_MANIFEST.json"));
            StringAssert.Contains("\"id\": \"city\", \"music_theme\": \"RegionUrban\"", txt); StringAssert.Contains("\"id\": \"coast\", \"music_theme\": \"RegionHighway\"", txt); StringAssert.Contains("\"id\": \"highland\", \"music_theme\": \"RegionHills\"", txt);
            StringAssert.Contains("Stage2/RouteC_Harbour", txt); StringAssert.Contains("Stage2/RouteD_Ridge", txt); StringAssert.Contains("Stage1/RouteA_DowntownLoop", txt);
        }
    }
}
