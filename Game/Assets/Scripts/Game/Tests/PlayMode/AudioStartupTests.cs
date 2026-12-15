using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>A normal launch is never muted, the startup line tells what the audio is set to, and menus and the depot have a bed of their own.</summary>
    public sealed class AudioStartupTests
    {
        [Test] public void Only_Batch_Mute_And_Tt_Arguments_Silence_The_Game()
        {
            Assert.IsFalse(GameAudio.IsAutomated(new[] { "TerribleTransit.exe" }, false), "a normal launch is heard");
            Assert.IsFalse(GameAudio.IsAutomated(new[] { "TerribleTransit.exe", "-screen-width", "1280", "-popupwindow" }, false));
            Assert.IsFalse(GameAudio.IsAutomated(null, false));
            Assert.IsTrue(GameAudio.IsAutomated(new[] { "TerribleTransit.exe", "-mute" }, false));
            Assert.IsTrue(GameAudio.IsAutomated(new[] { "TerribleTransit.exe", "-ttPerf", "x.json" }, false));
            Assert.IsTrue(GameAudio.IsAutomated(new[] { "TerribleTransit.exe" }, true), "batch mode");
        }

        [Test] public void The_Startup_Line_Names_Listener_Volume_Mixer_And_Device_Settings()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>();
            try
            {
                var line = audio.StateLine("test");
                StringAssert.StartsWith("[audio] test", line);
                foreach (var part in new[] { "listeners=", "listenerVolume=", "listenerPause=", "mixer=", "master=", "config=", "output=", "clips=" }) StringAssert.Contains(part, line);
                StringAssert.DoesNotContain("\n", line, "one line");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void Menus_And_The_Depot_Ask_For_The_Bed_And_The_Shift_Does_Not_And_No_Warning_Is_Logged()
        {
            var go = new GameObject("audio-test"); var audio = go.AddComponent<GameAudio>(); var bus = new GameObject("bus").transform;
            try
            {
                audio.TickIdle(0.02f);
                Assert.IsTrue(audio.BedWanted, "the depot yard has a bed"); Assert.AreEqual(0f, audio.EngineVolume, "and no engine");
                audio.Tick(new ShiftView(), bus, new PlayerId(1), 0.02f, false, 0f);
                Assert.IsTrue(audio.BedWanted, "so has a menu");
                LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"^\[audio\] shift"));   // the one startup line per process, on the first in-shift tick
                audio.Tick(new ShiftView(), bus, new PlayerId(1), 0.02f, true, 0f);
                Assert.IsFalse(audio.BedWanted, "the shift has its own sounds");
                audio.TickIdle(0.02f); audio.TickIdle(0.02f);          // reading the music time without a clip used to log a warning every frame
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.DestroyImmediate(bus.gameObject); Object.DestroyImmediate(go); }
        }

        [Test] public void The_Engine_Is_Clearly_Audible_At_A_Cruise_And_Never_Over_Full_Scale()
        {
            GameAudio.EngineResponse(0f, 0f, false, out _, out float idle);
            GameAudio.EngineResponse(10f, 0f, false, out _, out float cruise);
            GameAudio.EngineResponse(18f, 1f, false, out _, out float flatOut);
            Assert.GreaterOrEqual(idle, 0.35f, "idle is heard"); Assert.GreaterOrEqual(cruise, 0.55f); Assert.LessOrEqual(flatOut, 1f);
        }

        [Test] public void The_Perf_Probe_Runs_The_Day_Only_When_Asked()
        {
            Assert.IsFalse(PerfProbe.DayRequested(), "no -ttPerfDay in the test run");
        }

        [Test] public void The_Menu_Key_Seam_Presses_A_Key_For_One_Frame_Only()
        {
            GameKeys.Reset();
            try
            {
                Assert.IsFalse(GameKeys.Down(KeyCode.Escape));
                GameKeys.Press(KeyCode.Escape);
                Assert.IsFalse(GameKeys.Down(KeyCode.Escape), "it reads as pressed in the next frame, not this one");
            }
            finally { GameKeys.Reset(); }
        }

        [Test] public void A_Passenger_That_Animates_Always_Is_Set_To_Cull_When_Unseen()
        {
            var go = new GameObject("figure-test"); go.SetActive(false);
            try
            {
                var animator = go.AddComponent<Animator>(); animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var figure = go.AddComponent<PassengerFigure>(); figure.Animator = animator;
                go.SetActive(true);
                Assert.AreEqual(AnimatorCullingMode.CullUpdateTransforms, animator.cullingMode);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void Far_Tiles_Behind_The_Viewer_Are_Hidden_And_Tiles_Ahead_Or_Near_Are_Not()
        {
            var view = Vector3.zero; var north = Vector3.forward;
            Assert.IsTrue(CityWorld.IsBehind(new Rect(-64f, -1064f, 128f, 128f), view, north), "a kilometre behind");
            Assert.IsFalse(CityWorld.IsBehind(new Rect(-64f, 936f, 128f, 128f), view, north), "a kilometre ahead");
            Assert.IsFalse(CityWorld.IsBehind(new Rect(-64f, -264f, 128f, 128f), view, north), "behind but close");
            Assert.IsFalse(CityWorld.IsBehind(new Rect(936f, -64f, 128f, 128f), view, north), "to the side");
            Assert.IsFalse(CityWorld.IsBehind(new Rect(-64f, -1064f, 128f, 128f), view, Vector3.up), "looking straight up: nothing is behind");
        }
    }
}
