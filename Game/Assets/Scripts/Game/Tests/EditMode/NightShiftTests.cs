using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The night shift's rules: fewer people, no end at the terminus, stops fill again, pay only for calls.</summary>
    public class NightShiftTests
    {
        const float Dt = 0.02f;
        static readonly float[] Stops = { 100f, 300f, 500f };

        sealed class At : IBusState
        {
            public Float3 Position { get; set; }
            public Float3 Velocity => default; public Float3 LocalAcceleration => default; public Float3 LocalVelocity => default;
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        static Float3[] Spots() => new[] { new Float3(0f, 0f, 100f), new Float3(0f, 0f, 300f), new Float3(0f, 0f, 500f) };

        static DemoShift Night(float density = 1f, float quiet = 60f, ulong seed = 1) =>
            new DemoShift(Stops, seed, night: new NightRules { Density = density, QuietMinSec = quiet, QuietMaxSec = quiet }) { StopSpots = Spots() };

        static void Stand(DemoShift shift, float z, float seconds = 30f)
        {
            var bus = new At { Position = new Float3(0f, 0f, z) };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, z, 0f, bus);
        }

        static void Away(DemoShift shift, float seconds) => Stand(shift, 5000f, seconds);

        static int Waiting(DemoShift shift) { int n = 0; for (int i = 0; i < shift.StopCount; i++) n += shift.Waiting(i).Count; return n; }

        [Test] public void About_Forty_Percent_Of_A_Day_Shifts_People_Wait()
        {
            int day = 0, night = 0;
            for (ulong seed = 1; seed <= 300; seed++) { day += Waiting(new DemoShift(Stops, seed)); night += Waiting(Night(new NightRules().Density, seed: seed)); }
            Assert.That(night / (float)day, Is.InRange(0.35f, 0.45f));
        }

        [Test] public void The_Last_Stop_Lets_People_Off_And_Ends_Nothing()
        {
            var shift = Night();
            Stand(shift, 100f);
            Assert.Greater(shift.Aboard, 0, "somebody got on");
            Stand(shift, 500f);
            Assert.AreEqual(0, shift.Aboard);
            Assert.IsFalse(shift.Finished);
            Assert.AreEqual(0, shift.Missed);
        }

        [Test] public void With_Every_Stop_Served_The_Shift_Still_Runs()
        {
            var shift = Night(quiet: 600f);      // long enough that the first stop is still closed when the last is reached
            Stand(shift, 100f); Stand(shift, 300f); Stand(shift, 500f);
            Assert.AreEqual(3, shift.DoneCount);
            Assert.IsFalse(shift.Finished);
            Assert.GreaterOrEqual(shift.TargetStop(default), 0, "there is still somewhere to head for");
        }

        [Test] public void A_Served_Stop_Fills_Again_After_Its_Quiet_Time()
        {
            var shift = Night(quiet: 60f);
            Stand(shift, 100f);
            int calls = shift.Calls;
            Away(shift, 20f);
            Assert.IsTrue(shift.Served(0), "still quiet");
            Away(shift, 60f);
            Assert.IsFalse(shift.Served(0));
            Assert.Greater(shift.Waiting(0).Count, 0);
            Stand(shift, 100f);
            Assert.AreEqual(calls + 1, shift.Calls);
        }

        [Test] public void Standing_At_A_Stop_Does_Not_Fill_It_Again()
        {
            var shift = Night(quiet: 10f);
            Stand(shift, 100f, 120f);
            Assert.IsTrue(shift.Served(0));
            Assert.AreEqual(1, shift.Calls);
        }

        [Test] public void The_Autopilot_Passing_A_Stop_Misses_Nothing()
        {
            var shift = Night();
            var away = new At { Position = new Float3(50f, 0f, 0f) };
            foreach (float at in new[] { 50f, 600f }) { shift.AutoAtM = at; shift.Tick(Dt, 600f, 9f, away); }
            Assert.AreEqual(0, shift.Missed);
            Assert.IsFalse(shift.Finished);
        }

        [Test] public void Ended_By_Hand_It_Is_Over_With_Nothing_Missed_And_Nothing_Reopens()
        {
            var shift = Night(quiet: 10f);
            Stand(shift, 100f);
            shift.EndShift();
            Assert.IsTrue(shift.Finished);
            Assert.AreEqual(0, shift.Missed);
            Away(shift, 30f);
            Assert.AreEqual(3, shift.DoneCount);
        }

        [Test] public void Judged_On_Calls_Not_On_Stops_Left_Or_Riders_Still_Aboard()
        {
            var shift = Night();
            Stand(shift, 100f);
            shift.EndShift();
            var stats = NightRules.Stats(shift);
            Assert.AreEqual(1, stats.Stops);
            Assert.AreEqual(0, stats.Missed);
            Assert.AreEqual(shift.LeftAngry, stats.LeftAngry, "whoever still sits aboard is not counted against the driver");
        }

        [Test] public void Many_Calls_At_Two_Stops_Are_Not_Every_Stop()
        {
            var shift = Night(quiet: 10f);
            for (int k = 0; k < 3; k++) { Stand(shift, 100f); Stand(shift, 300f); Away(shift, 15f); }
            Assert.Greater(shift.Calls, shift.StopCount);
            Assert.IsFalse(shift.EveryStopServed);
            Stand(shift, 500f);
            Assert.IsTrue(shift.EveryStopServed);
        }

        [Test] public void The_Terminus_Is_Pointed_To_Only_While_Somebody_Rides()
        {
            var near = new Float3(0f, 0f, 480f);
            var shift = Night(quiet: 600f);
            Assert.AreEqual(1, shift.TargetStop(near), "nobody aboard: nobody boards at the terminus, so no reason to go");
            Stand(shift, 100f);
            Assert.Greater(shift.Aboard, 0);
            Assert.AreEqual(2, shift.TargetStop(near), "riders with no stop of their own get off only there");
        }

        [Test] public void Stars_And_Progress_Need_A_Routes_Worth_Of_Calls()
        {
            Assert.IsFalse(NightRules.CountsAsShift(1, 10));
            Assert.IsFalse(NightRules.CountsAsShift(9, 10));
            Assert.IsTrue(NightRules.CountsAsShift(10, 10));
        }

        [Test] public void Pay_Follows_The_Work_Done()
        {
            Assert.AreEqual(0, NightRules.Pay(100, 0, 10));
            Assert.AreEqual(50, NightRules.Pay(100, 5, 10));
            Assert.AreEqual(100, NightRules.Pay(100, 10, 10));
            Assert.AreEqual(200, NightRules.Pay(100, 20, 10));
        }
    }
}
