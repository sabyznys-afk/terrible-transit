using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;

namespace TerribleTransit.Game.Tests
{
    /// <summary>What of a night shift reaches the crew: the served stops in the replicated view and the night in a checkpoint.</summary>
    public class NightShiftWireTests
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

        static DemoShift Night(ulong seed = 1) =>
            new DemoShift(Stops, seed, night: new NightRules { Density = 1f, QuietMinSec = 60f, QuietMaxSec = 60f }) { StopSpots = Spots() };

        static void Stand(DemoShift shift, float z, float seconds)
        {
            var bus = new At { Position = new Float3(0f, 0f, z) };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, z, 0f, bus);
        }

        static ShiftCheckpoint Sent(DemoShift shift)
        {
            var c = new ShiftCheckpoint();
            shift.Capture(c);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(c.Encode(0), out var heard));
            return heard;
        }

        [Test] public void The_View_Carries_Which_Stops_Are_Served()
        {
            var shift = Night();
            Stand(shift, 300f, 30f);
            var host = new ShiftView(); host.Read(shift, 300f);
            var client = new ShiftView();
            Assert.IsTrue(client.DecodeScalars(host.EncodeScalars()));
            CollectionAssert.AreEqual(new[] { false, true, false }, client.ServedStops);
        }

        [Test] public void A_Client_Marks_Every_Open_Stop_And_No_Served_One()
        {
            var view = new ShiftView { NextStop = 2, ServedStops = new[] { false, true, false } };
            view.Passengers.Add(new PassengerSight { Id = 1, Stop = 1 });         // left behind at a served stop
            Assert.IsTrue(DemoGame.MarkedFromView(view, 0), "open, nobody there, not the next one");
            Assert.IsFalse(DemoGame.MarkedFromView(view, 1));
            Assert.IsTrue(DemoGame.MarkedFromView(view, 2));
        }

        [Test] public void A_Night_Is_Resumed_With_Its_Calls_And_Closed_Stops()
        {
            var old = Night();
            Stand(old, 300f, 30f);
            Stand(old, 5000f, 20f);                                   // 20 of the 60 quiet seconds gone, more or less
            var heard = Sent(old);

            var shift = Night(seed: 7);
            Assert.IsTrue(shift.Restore(heard));
            Assert.AreEqual(1, shift.Calls);
            Assert.AreEqual(2, shift.NeverServed);
            Assert.IsTrue(shift.Served(1), "still closed");
            Stand(shift, 5000f, 10f);
            Assert.IsTrue(shift.Served(1), "its quiet time was kept, not started again nor skipped");
            Stand(shift, 5000f, 40f);
            Assert.IsFalse(shift.Served(1), "and it opens when that time is up");
        }

        [Test] public void A_Night_Rider_Keeps_Their_Destination_Through_A_Resume()
        {
            var old = Night();
            var line = new ShiftCheckpoint { Night = true, StopDone = new bool[3], EverServed = new bool[3], Called = new bool[3], ReopenIn = new float[3] };
            line.Passengers.Add(new CheckpointPassenger { Id = 900, Archetype = "carl", Stop = -1, Mood = 0.9f, Bound = 2 + 1 });
            Assert.IsTrue(old.Restore(line));

            var shift = Night(seed: 7);
            Assert.IsTrue(shift.Restore(Sent(old)));
            foreach (var a in shift.Sim.Agents) if (a.Id == 900) { Assert.AreEqual(2, a.Destination); return; }
            Assert.Fail("the rider is not aboard");
        }

        [Test] public void A_Day_Checkpoint_And_A_Night_Shift_Do_Not_Mix()
        {
            var day = new DemoShift(Stops);
            var night = Night();
            Assert.IsFalse(Night(seed: 7).Restore(Sent(day)), "a day into a night");
            Assert.IsFalse(new DemoShift(Stops).Restore(Sent(night)), "a night into a day");
        }
    }
}
