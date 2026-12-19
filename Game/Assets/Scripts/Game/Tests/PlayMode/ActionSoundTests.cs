using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game.Tests
{
    /// <summary>H02/H04/H01 in the engine: action sounds are candidate audio (nothing while off), and voice ducking turns the groups down.</summary>
    public class ActionSoundTests
    {
        [Test] public void Action_Sounds_And_Barks_Play_Only_With_The_Candidates_On()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>(); var bus = new GameObject("bus").transform;
            try
            {
                var v = new ShiftView(); var me = new PlayerId(1);
                audio.Tick(v, bus, me, 0.02f, true, 0f);
                v.DisputesLost = 1; audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.IsFalse(audio.PlayAction("sfx.station.roof.load"), "off by default");
                Assert.AreEqual(0, audio.ActionsPlayed.Count); Assert.AreEqual(0, audio.CandidatePlays);

                Assume.That(CandidateAudio.Load("station/sfx_station_roof_load.wav") != null, "the candidate files are not in this checkout (Git LFS)");
                audio.SoundCandidates = true;
                audio.Tick(v, bus, me, 0.02f, true, 0f);                 // the baseline
                v.RoofItems = 1; audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.IsTrue(audio.ActionsPlayed.ContainsKey("sfx.station.roof.load"));
                var heard = new System.Collections.Generic.List<GameSound>(); audio.Sounded += heard.Add;
                v.RoadWarnings = 1; v.LastWarnKind = (byte)ShiftEventKind.Pothole; audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.IsTrue(audio.ActionsPlayed.ContainsKey("sfx.road.pothole.warn"));
                CollectionAssert.Contains(heard, GameSound.RoadWarn, "the replaced general sound still reaches the captions");
                audio.NewShift(); v.RoofItems = 2; int before = audio.CandidatePlays; audio.Tick(v, bus, me, 0.02f, true, 0f);
                Assert.AreEqual(before, audio.CandidatePlays, "a new shift's state is not somebody's action");
                Assert.IsTrue(audio.PlayAction("bark.carl", null, 2), "a bark variant loads");
                Assert.LessOrEqual(audio.ActiveVoices, GameAudio.Voices);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(bus.gameObject); }
        }

        [Test] public void Without_A_Voice_The_Group_Gains_Are_The_Settings()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>();
            try
            {
                float music = audio.BusGain(TerribleTransit.Audio.AudioBusId.Music), ui = audio.BusGain(TerribleTransit.Audio.AudioBusId.Ui);
                audio.TickIdle(0.02f);
                Assert.AreEqual(music, audio.BusGain(TerribleTransit.Audio.AudioBusId.Music), 1e-6f, "nobody speaks: nothing changes");
                Assert.AreEqual(1f, audio.DuckGain(TerribleTransit.Audio.AudioBusId.Music), 1e-6f);
                Assert.AreEqual(ui, audio.BusGain(TerribleTransit.Audio.AudioBusId.Ui), 1e-6f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
