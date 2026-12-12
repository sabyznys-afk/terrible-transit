using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The placeholder sounds added for ragdoll landings, road events, thrown suitcases and engine load. No test needs an audio device.</summary>
    public sealed class AudioNewSoundTests
    {
        static readonly GameSound[] Added = { GameSound.Thud, GameSound.RoadWarn, GameSound.RoadHit, GameSound.BagWhoosh };

        static ShiftView Baseline(AudioCues cues, List<GameSound> got)
        {
            var v = new ShiftView(); v.SpeedKph = 30f; cues.Read(v, got); Assert.IsEmpty(got, "the baseline makes no sound"); return v;
        }

        [Test] public void The_Enum_Was_Only_Appended_So_Existing_Priorities_Still_Line_Up()
        {
            Assert.AreEqual(13, (int)GameSound.Warning, "the old last value did not move");
            Assert.AreEqual(14, (int)GameSound.Thud); Assert.AreEqual(15, (int)GameSound.RoadWarn); Assert.AreEqual(16, (int)GameSound.RoadHit); Assert.AreEqual(17, (int)GameSound.BagWhoosh);
            Assert.AreEqual(System.Enum.GetValues(typeof(GameSound)).Length, GameAudio.PriorityCount, "one priority per sound");
        }

        [Test] public void Each_New_Sound_Is_Short_Finite_Non_Silent_Non_Clipping_And_Deterministic()
        {
            foreach (var s in Added)
            {
                var a = PlaceholderSounds.Samples(s); var b = PlaceholderSounds.Samples(s);
                Assert.Greater(a.Length, 1000, s.ToString()); Assert.LessOrEqual(a.Length, (int)(0.6f * PlaceholderSounds.Rate), s + " is under 0.6 s");
                double sum = 0; float peak = 0f;
                foreach (var x in a) { Assert.IsFalse(float.IsNaN(x) || float.IsInfinity(x), s.ToString()); sum += x * x; peak = Mathf.Max(peak, Mathf.Abs(x)); }
                Assert.Greater(System.Math.Sqrt(sum / a.Length), 0.05, s + " is not silent");
                Assert.LessOrEqual(peak, 0.95f, s + " does not clip");
                Assert.Less(Mathf.Abs(a[0]), 0.02f, s + " starts at silence"); Assert.Less(Mathf.Abs(a[a.Length - 1]), 0.02f, s + " ends at silence");
                CollectionAssert.AreEqual(a, b, s + ": the same seed gives the same samples");
            }
            for (int i = 0; i < Added.Length; i++) for (int j = i + 1; j < Added.Length; j++)
                Assert.IsFalse(PlaceholderSounds.Samples(Added[i]).SequenceEqual(PlaceholderSounds.Samples(Added[j])), "each new sound sounds different");
        }

        [Test] public void A_Ragdoll_Landing_Thuds_Once_On_The_Rising_Edge()
        {
            var cues = new AudioCues(); var got = new List<GameSound>(); var v = Baseline(cues, got);
            v.Tumbles++; cues.Read(v, got); cues.Read(v, got); cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.Thud }, got, "one thud, not one per frame");
            got.Clear(); v.Tumbles += 3; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.Thud }, got, "a pile-up in one frame is one thud");
            got.Clear(); v.Tumbles = 0; cues.Read(v, got); Assert.IsEmpty(got, "a restart (counter back to zero) is silent");
        }

        [Test] public void A_Road_Event_Warning_And_A_Hit_Have_Their_Own_Stings_Once_Each()
        {
            var cues = new AudioCues(); var got = new List<GameSound>(); var v = Baseline(cues, got);
            v.RoadWarnings++; cues.Read(v, got); cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.RoadWarn }, got); got.Clear();
            v.RoadHits++; cues.Read(v, got); cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.RoadHit }, got, "a hit does not also warn"); got.Clear();
            v.RoadWarnings = 0; v.RoadHits = 0; cues.Read(v, got); Assert.IsEmpty(got, "a restart is silent");
        }

        [Test] public void A_Thrown_Suitcase_Whooshes_Once()
        {
            var cues = new AudioCues(); var got = new List<GameSound>(); var v = Baseline(cues, got);
            v.BagThrows++; cues.Read(v, got); cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.BagWhoosh }, got);
            got.Clear(); v.BagThrows++; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.BagWhoosh }, got, "the next throw whooshes again");
        }

        [Test] public void The_Host_And_A_Client_Reading_The_Same_View_Hear_The_Same_New_Sounds()
        {
            var host = new AudioCues(); var client = new AudioCues(); var a = new List<GameSound>(); var b = new List<GameSound>();
            var v = new ShiftView(); host.Read(v, a); client.Read(v, b);
            for (int i = 0; i < 20; i++) { v.Tumbles += i % 4 == 0 ? 1 : 0; v.RoadWarnings += i % 5 == 0 ? 1 : 0; v.RoadHits += i % 6 == 0 ? 1 : 0; v.BagThrows += i % 7 == 0 ? 1 : 0; host.Read(v, a); client.Read(v, b); }
            Assert.Greater(a.Count, 5); CollectionAssert.AreEqual(a, b);
        }

        [Test] public void Reading_The_View_Allocates_No_Memory_Per_Frame()
        {
            var cues = new AudioCues(); var got = new List<GameSound>(8); var v = Baseline(cues, got);
            v.Tumbles++; v.RoadWarnings++; cues.Read(v, got); got.Clear();                  // warm up: JIT and list capacity
            v.Tumbles++; cues.Read(v, got); got.Clear(); v.BagThrows++; cues.Read(v, got); got.Clear();           // warm up (first call may fill caches)
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++) { v.Tumbles++; cues.Read(v, got); got.Clear(); v.BagThrows++; cues.Read(v, got); got.Clear(); }
            Assert.AreEqual(0L, System.GC.GetAllocatedBytesForCurrentThread() - before, "reading the view for sounds allocates nothing");
        }

        [Test] public void Pushing_The_Engine_Revs_It_Up_And_Braking_Eases_It_Down()
        {
            GameAudio.EngineResponse(10f, 0f, false, out float cruisePitch, out float cruiseVolume);
            GameAudio.EngineResponse(10f, 1f, false, out float pushPitch, out float pushVolume);
            GameAudio.EngineResponse(10f, -1f, false, out float brakePitch, out float brakeVolume);
            Assert.Greater(pushPitch, cruisePitch); Assert.Greater(pushVolume, cruiseVolume);
            Assert.Less(brakePitch, cruisePitch); Assert.LessOrEqual(brakeVolume, cruiseVolume);
            GameAudio.EngineResponse(10f, 1f, true, out _, out float fuseVolume); Assert.AreEqual(0.2f, fuseVolume, 1e-5f, "a blown fuse stays quiet");
            GameAudio.EngineResponse(float.NaN, float.NaN, false, out float p, out float vol);
            Assert.IsFalse(float.IsNaN(p) || float.IsNaN(vol)); Assert.That(p, Is.InRange(0.6f, 2.2f)); Assert.That(vol, Is.InRange(0f, 1f));
        }

        [Test] public void The_Engine_Load_Follows_The_Acceleration_Of_The_View_And_Is_Not_Fooled_By_A_Restart()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>(); var bus = new GameObject("bus").transform;
            try
            {
                var v = new ShiftView(); var me = new PlayerId(1); audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.AreEqual(0f, audio.EngineLoad, "the first frame is only a baseline");
                audio.Tick(v, bus, me, 0.02f, true, 0f); float steadyPitch = audio.EnginePitch;
                for (int i = 1; i <= 50; i++) { v.SpeedKph = 0.5f * i; audio.Tick(v, bus, me, 0.02f, true, 0f); }       // +0.5 kph per 20 ms = 7 m/s2... clamped to full throttle
                Assert.Greater(audio.EngineLoad, 0.5f); float pushed = audio.EnginePitch;
                for (int i = 0; i < 50; i++) audio.Tick(v, bus, me, 0.02f, true, 0f);                                   // steady 25 kph
                Assert.Less(audio.EngineLoad, 0.05f, "constant speed means no load");
                for (int i = 1; i <= 50; i++) { v.SpeedKph = 25f - 0.5f * i; audio.Tick(v, bus, me, 0.02f, true, 0f); }
                Assert.Less(audio.EngineLoad, -0.5f);
                audio.Tick(v, bus, me, 0.02f, false, 0f); Assert.AreEqual(0f, audio.EngineLoad); Assert.AreEqual(0f, audio.EngineVolume);
                v.SpeedKph = 80f; audio.Tick(v, bus, me, 0.02f, true, 0f); Assert.AreEqual(0f, audio.EngineLoad, "coming back from a menu does not read as a jump");
                Assert.Greater(pushed, steadyPitch);
            }
            finally { Object.DestroyImmediate(bus.gameObject); Object.DestroyImmediate(go); }
        }

        [Test] public void New_Sounds_Play_Through_The_Pool_And_Stay_Muted_In_Automated_Runs()
        {
            Assert.IsTrue(GameAudio.AutomatedRun);
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>();
            try
            {
                AudioListener.volume = 1f;
                foreach (var s in Added) { Assert.IsTrue(audio.Play(s), s.ToString()); Assert.AreEqual(1, audio.Played(s), s.ToString()); }
                var v = new ShiftView(); audio.Tick(v, go.transform, new PlayerId(1), 0.02f, true, 0f);
                v.Tumbles++; v.RoadHits++; audio.Tick(v, go.transform, new PlayerId(1), 0.02f, true, 0f);
                Assert.AreEqual(2, audio.Played(GameSound.Thud)); Assert.AreEqual(2, audio.Played(GameSound.RoadHit));
                Assert.AreEqual(0f, AudioListener.volume, "still muted");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
