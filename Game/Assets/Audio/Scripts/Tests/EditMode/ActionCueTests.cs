using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Audio.Tests
{
    public class ActionCueTests
    {
        static HashSet<string> CatalogueIds()
        {
            var file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Documentation", "AUDIO_ACTION_CATALOGUE.json"));
            var ids = new HashSet<string>();
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"id\": \"([a-z0-9_.]+)\"")) ids.Add(m.Groups[1].Value);
            return ids;
        }

        static CueSnapshot Base() => new CueSnapshot { Heat = 60f, Fuel = 100f, Tyres = 100f, Stamps = 5, NextStop = 0 };

        /// <summary>Read the baseline, change the snapshot, read again.</summary>
        static List<string> After(Action<CueSnapshot> change, Action<CueSnapshot> before = null)
        {
            var reader = new ActionCueReader(); var s = Base(); before?.Invoke(s);
            var cues = new List<ActionCue>();
            reader.Read(s, 0.02f, cues); Assert.AreEqual(0, cues.Count, "the first view is silent");
            change(s); reader.Read(s, 0.02f, cues);
            var ids = new List<string>(); foreach (var c in cues) ids.Add(c.Id);
            var known = CatalogueIds(); foreach (var id in ids) Assert.IsTrue(known.Contains(id), "not a catalogue id: " + id);
            return ids;
        }

        static void Only(string id, Action<CueSnapshot> change, Action<CueSnapshot> before = null) => CollectionAssert.AreEqual(new[] { id }, After(change, before), id);

        [Test] public void Each_Change_Of_The_View_Makes_Its_Own_Action_Sound()
        {
            Only("sfx.road.low_bridge.warn", s => { s.RoadWarnings = 1; s.LastWarnKind = "LowBridge"; });
            Only("sfx.road.pothole.hit", s => { s.RoadHits = 1; s.LastHitKind = "Pothole"; });
            Only("sfx.road.rush_hour.avoid", s => { s.RoadAvoids = 1; s.LastHitKind = "RushHour"; });
            Only("sfx.station.door.jammed", s => s.DoorJammed = true);
            Only("sfx.station.conductor.ticket_serve", s => s.FareQueue = 1, s => s.FareQueue = 2);
            Only("sfx.station.conductor.dispute_open", s => s.Dispute = true);
            Only("sfx.station.conductor.dispute_resolve", s => { s.Dispute = false; s.FareQueue = 0; }, s => { s.Dispute = true; s.FareQueue = 1; });
            Only("sfx.station.conductor.dispute_escalate", s => { s.Dispute = false; s.DisputesLost = 1; }, s => s.Dispute = true);
            Only("sfx.station.mechanic.fault_fuse", s => s.FuseBlown = true);
            Only("sfx.station.mechanic.replace_fuse", s => s.FuseBlown = false, s => s.FuseBlown = true);
            Only("sfx.station.mechanic.fault_overheat", s => s.Overheating = true);
            Only("sfx.station.mechanic.cool", s => s.Heat = 30f);
            Only("sfx.station.mechanic.refuel", s => s.Fuel = 100f, s => s.Fuel = 20f);
            Only("sfx.station.mechanic.fault_tyre", s => s.Tyres = 0f);
            Only("sfx.station.mechanic.replace_tyre", s => s.Tyres = 100f, s => s.Tyres = 0f);
            Only("sfx.station.roof.load", s => s.RoofItems = 1);
            Only("sfx.station.roof.strap", s => s.Unstrapped = 0, s => { s.RoofItems = 1; s.Unstrapped = 1; });
            Only("sfx.station.roof.unload", s => s.RoofItems = 0, s => s.RoofItems = 1);
            Only("sfx.station.roof.item_lost", s => { s.RoofItems = 0; s.RoofLost = 1; }, s => s.RoofItems = 1);
            Only("sfx.station.entertainer.mode_radio", s => s.Music = 1);
            Only("sfx.station.entertainer.mode_karaoke", s => s.Music = 2);
            Only("sfx.station.entertainer.mode_pa", s => s.Music = 3);
            Only("sfx.station.entertainer.mode_off", s => s.Music = 0, s => s.Music = 2);
            CollectionAssert.IsEmpty(After(s => s.Music = 0, s => s.Music = 3), "a PA announcement that ends is not a switch-off");
            Only("sfx.station.supervisor.stamps_out", s => s.Stamps = 0);
            Only("sfx.station.crew.take_station", s => s.CrewedStations = 4);
            Only("sfx.station.navigator.callout", s => s.NextStop = 1);
            Only("sfx.level.stars_1", s => s.Stars = 2);
            Only("sfx.level.stars_2", s => s.Stars = 4);
            Only("sfx.level.stars_3", s => s.Stars = 5);
            CollectionAssert.IsEmpty(After(s => { s.Stars = 1; s.Failed = true; }), "a failed level has no star sound");
            Only("sfx.level.promoted", s => s.Promoted = true);
            // a client is not told of a restart: a counter going back is, and the new shift's full tank is no refuelling
            CollectionAssert.IsEmpty(After(s => { s.Stars = 0; s.Fuel = 100f; }, s => { s.Stars = 3; s.Fuel = 20f; }));
            CollectionAssert.IsEmpty(After(s => { s.RoadHits = 0; s.Heat = 30f; }, s => s.RoadHits = 2));
        }

        [Test] public void Passengers_Board_Move_Get_Off_And_Bark_With_Their_Own_Archetype_Spaced_Out()
        {
            var known = CatalogueIds();
            var reader = new ActionCueReader(); var s = Base(); var cues = new List<ActionCue>();
            s.Passengers.Add(new CuePassenger { Id = 7, Archetype = "karen", State = 0, Aboard = false });
            s.Passengers.Add(new CuePassenger { Id = 8, Archetype = "zed", State = 0, Aboard = false });
            reader.Read(s, 0.02f, cues);
            List<string> Step(float dt)
            {
                cues.Clear(); reader.Read(s, dt, cues);
                var ids = new List<string>(); foreach (var c in cues) { Assert.IsTrue(known.Contains(c.Id), c.Id); ids.Add(c.Id); }
                return ids;
            }
            void Put(int at, int state, bool aboard) { var p = s.Passengers[at]; p.State = state; p.Aboard = aboard; s.Passengers[at] = p; }

            Put(0, 0, true); Put(1, 0, true);
            CollectionAssert.AreEqual(new[] { "sfx.passenger.board", "bark.karen" }, Step(0.02f), "one board sound and one voice, though two got on");
            Assert.AreEqual(7, cues[1].Passenger);
            Put(0, 1, true); CollectionAssert.AreEqual(new[] { "sfx.passenger.sit" }, Step(0.02f));
            Put(0, 2, true); CollectionAssert.AreEqual(new[] { "sfx.passenger.stand" }, Step(0.02f));
            Put(1, 3, true); CollectionAssert.AreEqual(new[] { "sfx.passenger.agitated" }, Step(0.02f), "too soon after the last bark");
            Put(1, 1, true); Step(ActionCueReader.BarkGapSeconds);
            Put(1, 3, true); CollectionAssert.AreEqual(new[] { "sfx.passenger.agitated", "bark.zed" }, Step(0.02f));
            s.BagKnocks = 1; s.LastKnockId = 7; Step(0.02f).ForEach(id => Assert.AreEqual("sfx.passenger.knocked", id));
            s.Passengers.RemoveAt(0); CollectionAssert.AreEqual(new[] { "sfx.passenger.alight" }, Step(0.02f));
            s.Passengers.Add(new CuePassenger { Id = 9, Archetype = "ian", State = 0, Aboard = true }); Step(ActionCueReader.BarkGapSeconds).ForEach(id => Assert.That(id, Is.EqualTo("sfx.passenger.board").Or.EqualTo("bark.ian")));
            Assert.AreEqual(2, cues.Count, "somebody not seen waiting still boards");
            reader.Reset(); CollectionAssert.IsEmpty(Step(0.02f), "a new shift starts silently");
        }

        [Test] public void Every_Archetype_Has_Three_Bark_Clips_In_The_Folder_The_Game_Loads()
        {
            int sets = 0;
            foreach (var id in CatalogueIds())
            {
                if (!id.StartsWith("bark.")) continue;
                sets++; Assert.AreEqual("bark", AudioActionIds.Folder(id));
                for (int v = 1; v <= BarkNameMap.Variants; v++)
                    Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Audio", "Candidates", "bark", AudioActionIds.BarkFileStem(id.Substring(5), v) + ".wav")), id);
            }
            Assert.AreEqual(16, sets);
        }

        [Test] public void Every_Id_Resolves_To_A_File_In_The_Folder_The_Game_Loads()
        {
            foreach (var id in CatalogueIds())
                if (!id.StartsWith("bark."))
                    Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Audio", "Candidates", AudioActionIds.Folder(id), AudioActionIds.FileStem(id) + ".wav")), id);
        }
    }

    /// <summary>H01: the mixer's groups and ducking, rendered to numbers over a test scene (the candidate files when they are there).</summary>
    public class MixerRenderTests
    {
        const int Rate = 44100;

        /// <summary>16 bit mono samples of a candidate file, or a sine when the file is a Git LFS pointer (CI checks out without LFS).</summary>
        static float[] Sound(string relative, float hz)
        {
            var path = Path.Combine(Application.dataPath, "Audio", "Candidates", relative);
            var bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            if (bytes.Length > 1000 && bytes[0] == 'R')
                for (int pos = 12; pos + 8 <= bytes.Length; pos += 8 + BitConverter.ToInt32(bytes, pos + 4))
                {
                    if (bytes[pos] != 'd' || bytes[pos + 1] != 'a') continue;
                    var x = new float[Math.Min(BitConverter.ToInt32(bytes, pos + 4), bytes.Length - pos - 8) / 2];
                    for (int i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(bytes, pos + 8 + 2 * i) / 32768f;
                    return x;
                }
            var sine = new float[Rate]; for (int i = 0; i < sine.Length; i++) sine[i] = 0.25f * (float)Math.Sin(2 * Math.PI * hz * i / Rate);
            return sine;
        }

        /// <summary>RMS in dBFS of the scene (music, engine, ambience looping) through the mixer, with somebody speaking from voiceOn to voiceOff.</summary>
        static float Render(GameMixer mixer, float from, float to, float voiceOn, float voiceOff)
        {
            var scene = new[]
            {
                (Sound("music/music_city_base.wav", 220f), AudioBusId.Music),
                (Sound("game/loop_game_engine.wav", 90f), AudioBusId.Sfx),
                (Sound("game/loop_game_ambience.wav", 300f), AudioBusId.Ambience),
            };
            double sum = 0; long n = 0;
            const int Block = 441;
            for (int start = 0; start < to * Rate; start += Block)
            {
                float t = start / (float)Rate;
                mixer.Update(t >= voiceOn && t < voiceOff, Block / (float)Rate);
                if (t < from) continue;
                for (int i = start; i < start + Block; i++)
                {
                    double v = 0; foreach (var (clip, bus) in scene) v += clip[i % clip.Length] * mixer.Gain(bus);
                    sum += v * v; n++;
                }
            }
            return 10f * (float)Math.Log10(Math.Max(1e-12, sum / n));
        }

        [Test] public void The_Scene_Is_Turned_Down_Twelve_Db_While_Somebody_Speaks_And_Comes_Back()
        {
            // the same stretch of the same loops, rendered with and without a voice, so only the ducking differs
            float quiet = Render(new GameMixer(), 2f, 4f, 99f, 99f), ducked = Render(new GameMixer(), 2f, 4f, 1f, 4f);
            Assert.AreEqual(AudioDefaults.DuckDepthDb, ducked - quiet, 0.2f);
            float after = Render(new GameMixer(), 7f, 9f, 1f, 4f), never = Render(new GameMixer(), 7f, 9f, 99f, 99f);
            Assert.AreEqual(0f, after - never, 0.2f, "released three seconds after the voice stopped");
        }

        [Test] public void Groups_Have_Their_Own_Volume_Under_The_Master_And_The_Interface_Is_Never_Ducked()
        {
            var m = new GameMixer();
            m.SetVolume(AudioBusId.Master, 0.5f); m.SetVolume(AudioBusId.Music, 0.5f); m.SetVolume(AudioBusId.Sfx, float.NaN); m.SetVolume(AudioBusId.Ambience, 3f);
            Assert.AreEqual(0.25f, m.Gain(AudioBusId.Music), 1e-6f); Assert.AreEqual(0f, m.Gain(AudioBusId.Sfx)); Assert.AreEqual(0.5f, m.Gain(AudioBusId.Ambience), 1e-6f);
            for (int i = 0; i < 100; i++) m.Update(true, 0.02f);
            Assert.AreEqual(0.5f, m.Gain(AudioBusId.Ui), 1e-6f); Assert.AreEqual(0.5f, m.Gain(AudioBusId.VoiceChat), 1e-6f); Assert.AreEqual(0.5f, m.Gain(AudioBusId.Master), 1e-6f);
            Assert.Less(m.Gain(AudioBusId.Music), 0.07f);
        }
    }
}
