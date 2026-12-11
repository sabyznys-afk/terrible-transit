using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The sound layer: placeholder clips, the events the view produces, the mixer and the voice limit. No test needs an audio device.</summary>
    public sealed class AudioTests
    {
        [Test] public void Every_Placeholder_Sound_Has_Audible_Finite_Samples_And_The_Loops_Have_No_Seam()
        {
            Assert.IsTrue(PlaceholderSounds.IsPlaceholder);
            foreach (var s in PlaceholderSounds.AllSounds()) Check(s.ToString(), PlaceholderSounds.Samples(s), false);
            foreach (var l in PlaceholderSounds.AllLoops()) Check(l.ToString(), PlaceholderSounds.Samples(l), true);
        }

        static void Check(string name, float[] d, bool loop)
        {
            Assert.Greater(d.Length, 1000, name);
            double sum = 0; float peak = 0f;
            foreach (var v in d) { Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), name); sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
            Assert.Greater(System.Math.Sqrt(sum / d.Length), 0.01, name + " is not silent"); Assert.LessOrEqual(peak, 1f, name);
            if (loop) Assert.Less(Mathf.Abs(d[0] - d[d.Length - 1]), 0.15f, name + ": the loop point must not click");
        }

        static ShiftView View() => new ShiftView();

        [Test] public void Hard_Braking_Hisses_Once_And_A_New_Complaint_Or_Loose_Bag_Warns()
        {
            var cues = new AudioCues(); var v = View(); var got = new List<GameSound>(); v.SpeedKph = 40f; cues.Read(v, got);
            v.Lurch = -3f; cues.Read(v, got); cues.Read(v, got); v.Lurch = 0f; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.BrakeHiss }, got, "one hiss per brake");
            got.Clear(); v.Complaints++; cues.Read(v, got); cues.Read(v, got); v.Unstrapped++; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.Warning, GameSound.Warning }, got);
            got.Clear(); v.SpeedKph = 2f; v.Lurch = -3f; cues.Read(v, got); Assert.IsEmpty(got, "no hiss when nearly stopped");
        }

        [Test] public void The_View_Produces_Each_Event_Once_And_The_First_View_Is_Silent()
        {
            var cues = new AudioCues(); var v = View(); var got = new List<GameSound>();
            v.Delivered = 3; v.Door = DoorState.Open; cues.Read(v, got); Assert.IsEmpty(got, "the baseline makes no sound");
            cues.Read(v, got); Assert.IsEmpty(got, "nothing changed");

            v.Door = DoorState.Closing; cues.Read(v, got); v.Door = DoorState.Closed; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.DoorClose }, got, "closing, then closed: one sound"); got.Clear();
            v.Door = DoorState.Opening; cues.Read(v, got); v.Door = DoorState.Open; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.DoorOpen }, got); got.Clear();

            v.Delivered++; v.Fares++; cues.Read(v, got); v.LeftAngry++; v.Missed++; cues.Read(v, got);
            v.FuseBlown = true; v.Docked = true; cues.Read(v, got); cues.Read(v, got);
            v.Upheld++; v.Finished = true; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.Fare, GameSound.Angry, GameSound.Missed, GameSound.Fuse, GameSound.StopChime, GameSound.Stamp, GameSound.RouteEnd }, got);

            got.Clear(); v.Lurch = 6f; cues.Read(v, got); cues.Read(v, got); v.Lurch = 0f; cues.Read(v, got);
            CollectionAssert.AreEqual(new[] { GameSound.Bump }, got, "one bump per hard lurch");

            got.Clear(); v = View(); cues.Read(v, got);
            Assert.IsEmpty(got, "a new shift (counters back to zero) starts silently");
        }

        [Test] public void The_Host_And_A_Client_Hear_The_Same_Because_They_Read_The_Same_View()
        {
            var host = new AudioCues(); var client = new AudioCues(); var a = new List<GameSound>(); var b = new List<GameSound>();
            var v = View(); host.Read(v, a); client.Read(v, b);
            for (int i = 0; i < 30; i++) { v.Delivered += i % 3 == 0 ? 1 : 0; v.Missed += i % 7 == 0 ? 1 : 0; v.Door = (DoorState)(i % 4); host.Read(v, a); client.Read(v, b); }
            Assert.Greater(a.Count, 5); CollectionAssert.AreEqual(a, b);
        }

        [Test] public void A_Walking_Body_Steps_At_A_Steady_Pace_And_A_Standing_One_Is_Quiet()
        {
            var steps = new FootstepCues(); var v = View(); var who = new List<ulong>();
            v.Crew.Add(new CrewSight { Player = 5, Moving = true }); v.Crew.Add(new CrewSight { Player = 6, Moving = false });
            for (int i = 0; i < 100; i++) steps.Read(v, 0.05f, who);          // five seconds
            Assert.IsTrue(who.All(p => p == 5), "only the walker");
            Assert.AreEqual(Mathf.FloorToInt(5f / FootstepCues.Interval), who.Count, 1);
            who.Clear(); v.Crew.Clear(); steps.Read(v, 0.05f, who); Assert.IsEmpty(who);
        }

        [Test] public void The_Mixer_Multiplies_Bus_And_Master_And_Never_Exceeds_One_Voice_Pool()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>();
            try
            {
                audio.SetVolume(AudioBusId.Master, 0.5f); audio.SetVolume(AudioBusId.Sfx, 0.5f); audio.SetVolume(AudioBusId.Music, 2f); audio.SetVolume(AudioBusId.Ui, float.NaN);
                Assert.AreEqual(0.25f, audio.BusGain(AudioBusId.Sfx), 1e-5f); Assert.AreEqual(0.5f, audio.BusGain(AudioBusId.Music), 1e-5f, "clamped to 1 first");
                Assert.AreEqual(0f, audio.BusGain(AudioBusId.Ui)); Assert.AreEqual(0.5f, audio.BusGain(AudioBusId.Master), 1e-5f);

                for (int i = 0; i < 60; i++) audio.Play(GameSound.Footstep, new Vector3(i, 0, 0));
                Assert.LessOrEqual(audio.ActiveVoices, GameAudio.Voices, "the voice budget holds");
                Assert.IsTrue(audio.Play(GameSound.UiClick), "a more important sound still gets in");
                Assert.AreEqual(1, audio.Played(GameSound.UiClick));
                Assert.AreEqual(0.5f, GameSettings.Volume01(5)); Assert.AreEqual(1f, GameSettings.Volume01(99)); Assert.AreEqual(0f, GameSettings.Volume01(-3));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void Automated_Runs_Are_Always_Silent()
        {
            Assert.IsTrue(GameAudio.AutomatedRun, "tests run in batch mode");
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>();
            try
            {
                AudioListener.volume = 1f;                          // something turned it up
                audio.Tick(View(), go.transform, new PlayerId(1), 0.02f, true, 0f);
                Assert.AreEqual(0f, AudioListener.volume, "the master listener is muted again");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void The_Engine_Rises_With_Speed_Is_Quiet_Outside_A_Shift_And_Follows_The_Entertainer()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>(); var bus = new GameObject("bus").transform;
            try
            {
                var v = View(); var me = new PlayerId(1);
                audio.Tick(v, bus, me, 0.02f, true, 0f); float idlePitch = audio.EnginePitch, idleVolume = audio.EngineVolume;
                v.SpeedKph = 60f; audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.Greater(audio.EnginePitch, idlePitch); Assert.Greater(audio.EngineVolume, idleVolume);
                v.Music = EntertainerMode.Karaoke; audio.Tick(v, bus, me, 0.02f, true, 0f); Assert.AreEqual(GameLoop.Karaoke, audio.MusicPlaying);
                v.Music = EntertainerMode.Off; audio.Tick(v, bus, me, 0.02f, true, 0f); Assert.IsNull(audio.MusicPlaying);
                audio.Tick(v, bus, me, 0.02f, false, 0f); Assert.AreEqual(0f, audio.EngineVolume, "menus have no engine");
                v.Music = EntertainerMode.Radio; audio.Tick(v, bus, me, 0.02f, true, 0f);
                audio.Paused = true; audio.Tick(v, bus, me, 0.02f, true, 0f); Assert.AreEqual(0f, audio.EngineVolume, "paused");
                Assert.AreEqual(GameLoop.Radio, audio.MusicPlaying, "a menu pauses the tune, it does not restart it");
                audio.Paused = false; audio.Tick(v, bus, me, 0.02f, true, 0f); Assert.AreEqual(GameLoop.Radio, audio.MusicPlaying);
            }
            finally { Object.DestroyImmediate(bus.gameObject); Object.DestroyImmediate(go); }
        }
    }
}
