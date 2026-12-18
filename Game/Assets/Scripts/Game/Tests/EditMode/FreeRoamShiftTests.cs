using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Game.Tests
{
    /// <summary>Stops as places (free driving): any side, any order; the last one ends the shift; nothing is missed for driving elsewhere.</summary>
    public class FreeRoamShiftTests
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

        static DemoShift Shift() => new DemoShift(Stops)
        {
            StopSpots = new[] { new Float3(0f, 0f, 100f), new Float3(0f, 0f, 300f), new Float3(0f, 0f, 500f) }
        };

        static void Stand(DemoShift shift, float x, float z, float progress = 0f, float seconds = 40f)
        {
            var bus = new At { Position = new Float3(x, 0f, z) };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, progress, 0f, bus);
        }

        [Test] public void Served_From_Either_Side_In_Any_Order_And_Nothing_Is_Missed_For_Being_Behind()
        {
            var shift = Shift();
            Stand(shift, -7f, 303f, progress: 303f);
            Assert.IsTrue(shift.Served(1));
            Assert.IsFalse(shift.Served(0));
            Assert.AreEqual(0, shift.Missed);
            Assert.AreEqual(0, shift.TargetStop(new Float3(0f, 0f, 320f)), "the last stop is left until the end");
            Stand(shift, 4f, 95f, progress: 303f);
            Assert.IsTrue(shift.Served(0));
            Assert.AreEqual(0, shift.Missed);
            Assert.IsFalse(shift.Finished);
            Assert.AreEqual(2, shift.TargetStop(default));
        }

        [Test] public void Too_Far_Is_Not_At_The_Stop()
        {
            var shift = Shift();
            Stand(shift, DemoShift.DockRadiusM + 1f, 100f);
            Assert.IsFalse(shift.Served(0));
            Assert.AreEqual(-1, shift.DockedStop);
        }

        [Test] public void The_Last_Stop_Ends_The_Shift_And_The_Rest_Are_Missed()
        {
            var shift = Shift();
            Stand(shift, 0f, 500f, progress: 500f);
            Assert.IsTrue(shift.Finished);
            Assert.AreEqual(2, shift.Missed);
        }

        [Test] public void The_Autopilot_Misses_What_It_Drives_Past_And_Only_That()
        {
            var shift = Shift();
            var away = new At { Position = new Float3(50f, 0f, 0f) };
            foreach (float at in new[] { 200f, 210f }) { shift.AutoAtM = at; shift.Tick(Dt, 400f, 9f, away); }
            Assert.AreEqual(0, shift.Missed, "it was never driven past stop 0 by the autopilot");
            shift.AutoAtM = 320f; shift.Tick(Dt, 400f, 9f, away);
            Assert.AreEqual(1, shift.Missed);
            shift.AutoAtM = float.NaN; shift.Tick(Dt, 600f, 9f, away);
            Assert.AreEqual(1, shift.Missed, "a player driving misses nothing");
            foreach (float at in new[] { 505f, 520f }) { shift.AutoAtM = at; shift.Tick(Dt, 600f, 9f, away); }
            Assert.IsTrue(shift.Finished);
        }

        [Test] public void End_Shift_Misses_Everything_Open()
        {
            var shift = Shift();
            shift.EndShift();
            Assert.IsTrue(shift.Finished);
            Assert.AreEqual(3, shift.Missed);
            Assert.AreEqual(3, shift.DoneCount);
        }
    }
}
