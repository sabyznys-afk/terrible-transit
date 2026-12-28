using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;

namespace TerribleTransit.Game.Tests
{
    /// <summary>
    /// Where riders get off. At night always at a stop ahead of where they got on. By day only at their archetype's own stop or at
    /// the end of the line, as the campaign levels are tuned.
    /// </summary>
    public class DestinationTests
    {
        const float Dt = 0.05f;
        const int Count = 16, First = 1000;

        sealed class At : IBusState
        {
            public Float3 Position { get; set; }
            public Float3 Velocity => default; public Float3 LocalAcceleration => default; public Float3 LocalVelocity => default;
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        static float Metres(int stop) => 100f + 200f * stop;

        static float[] Line() { var line = new float[Count]; for (int i = 0; i < Count; i++) line[i] = Metres(i); return line; }

        static Float3[] Spots() { var spots = new Float3[Count]; for (int i = 0; i < Count; i++) spots[i] = new Float3(0f, 0f, Metres(i)); return spots; }

        static bool[] Served(params int[] stops) { var done = new bool[Count]; foreach (var s in stops) done[s] = true; return done; }

        // the shift with these stops served and these people: waiting at the stop, or aboard when it is -1
        static void Set(DemoShift shift, bool[] done, int at, params string[] types)
        {
            var c = new ShiftCheckpoint { StopDone = done };
            if (shift.Night != null) { c.Night = true; c.EverServed = new bool[Count]; c.Called = new bool[Count]; c.ReopenIn = new float[Count]; }
            for (int i = 0; i < types.Length; i++) c.Passengers.Add(new CheckpointPassenger { Id = First + i, Archetype = types[i], Stop = at, Mood = 0.9f });
            Assert.IsTrue(shift.Restore(c));
        }

        static void Stand(DemoShift shift, int stop, float seconds = 30f)
        {
            var bus = shift.StopSpots == null ? null : new At { Position = shift.StopSpots[stop] };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, Metres(stop), 0f, bus);
        }

        // on the road, away from every stop
        static void Drive(DemoShift shift, float metres, float seconds)
        {
            var bus = shift.StopSpots == null ? null : new At { Position = new Float3(500f, 0f, metres) };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, metres, 9f, bus);
        }

        static DemoShift Night() =>
            new DemoShift(Line(), night: new NightRules { Density = 0f, QuietMinSec = 60f, QuietMaxSec = 60f }) { StopSpots = Spots() };

        static bool Off(DemoShift shift, int id)
        {
            foreach (var a in shift.Sim.Agents) if (a.Id == id) return a.State == PassengerState.Alighted;
            Assert.Fail("passenger " + id + " never got on");
            return false;
        }

        // the campaign levels are tuned to this; letting them off earlier by day failed the level balance gate with 61 misses
        [Test] public void By_Day_A_Rider_Who_Boards_Past_Their_Stop_Stays_Aboard()
        {
            var shift = new DemoShift(Line());
            Set(shift, Served(0, 1, 2, 3, 4), 5, "chad", "brad", "carl", "stan");      // their stops are 1, 2, 3 and 4
            Stand(shift, 5);
            for (int stop = 6; stop <= 9; stop++) Stand(shift, stop);
            Assert.AreEqual(4, shift.Aboard, "nobody has a stop of their own left before the end of the line");
        }

        [Test] public void At_Night_Riders_Who_Board_Past_Their_Stop_Get_Off_Further_Along()
        {
            var shift = Night();
            Set(shift, Served(0, 1, 2, 3, 4), 5, "chad", "brad", "carl", "stan");      // their stops are 1, 2, 3 and 4
            Stand(shift, 5);
            Assert.AreEqual(4, shift.Aboard, "all four got on at stop 5");
            var off = new int[4];
            for (int stop = 6; stop < Count; stop++)
            {
                Stand(shift, stop);
                for (int i = 0; i < off.Length; i++) if (off[i] == 0 && Off(shift, First + i)) off[i] = stop;
            }
            CollectionAssert.AreEqual(new[] { 6, 7, 8, 9 }, off);
        }

        [Test] public void A_Rider_Who_Boards_Before_Their_Stop_Still_Gets_Off_There()
        {
            var shift = new DemoShift(Line());
            Set(shift, Served(0), 1, "carl");
            Stand(shift, 1); Stand(shift, 2);
            Assert.IsFalse(Off(shift, First));
            Stand(shift, 3);
            Assert.IsTrue(Off(shift, First));
        }

        [Test] public void On_A_Free_Drive_By_Day_A_Rider_Past_Their_Stop_Stays_Aboard_Too()
        {
            var shift = new DemoShift(Line()) { StopSpots = Spots() };
            Set(shift, Served(), 5, "carl");                        // his stop is 3, behind him
            Stand(shift, 5); Stand(shift, 8); Stand(shift, 9);
            Assert.IsFalse(Off(shift, First));
        }

        [Test] public void At_Night_A_Closed_Destination_Is_Reached_When_It_Opens_Again()
        {
            var shift = Night();
            Set(shift, Served(), 5, "carl");
            Stand(shift, 8, 10f);                                   // served with nobody aboard: closed for a while
            Stand(shift, 5, 10f);
            Stand(shift, 8, 10f);
            Assert.IsFalse(Off(shift, First), "still closed");
            Drive(shift, 5000f, 70f);
            Stand(shift, 8, 10f);
            Assert.IsTrue(Off(shift, First), "three stops past where he got on");
        }

        [Test] public void A_Resumed_Day_Shift_Gives_Nobody_A_New_Destination()
        {
            var shift = new DemoShift(Line());
            Set(shift, Served(0, 1, 2, 3, 4, 5), -1, "carl");       // aboard, past stop 3; where he got on is not saved
            Drive(shift, Metres(5) + 100f, 5f);
            Stand(shift, 6); Stand(shift, 7); Stand(shift, 8);
            Assert.IsFalse(Off(shift, First), "as before the resume, he rides to the end of the line");
        }
    }
}
