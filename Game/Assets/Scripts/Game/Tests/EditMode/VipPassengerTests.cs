using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>One passenger of a shift is a VIP: delivered in a good mood they tip (DR-0016).</summary>
    public sealed class VipPassengerTests
    {
        static readonly float[] Stops = { 100f, 600f, 1100f, 1600f, 2100f, 2600f };

        static int VipStop(DemoShift s) { for (int i = 0; i < s.StopCount; i++) if (s.Waiting(i).Any(a => a.Id == s.VipId)) return i; return -1; }

        static void Stand(DemoShift s, int stop) { for (int i = 0; i < 2000; i++) s.Tick(0.02f, Stops[stop], 0f, null); }

        static void DriveTheLine(DemoShift s) { for (int i = 0; i < Stops.Length; i++) Stand(s, i); }

        [Test] public void One_Of_The_Waiting_Passengers_Is_The_Vip_And_The_Same_Seed_Picks_The_Same()
        {
            var s = new DemoShift(Stops, 5);
            Assert.GreaterOrEqual(s.VipId, 0);
            Assert.GreaterOrEqual(VipStop(s), 0, "the VIP waits at a stop");
            Assert.AreEqual(s.VipId, new DemoShift(Stops, 5).VipId);
            Assert.AreEqual(0, s.VipsDelivered);
        }

        [Test] public void Different_Seeds_Do_Not_All_Pick_The_Same_Passenger() =>
            Assert.Greater(Enumerable.Range(1, 20).Select(seed => new DemoShift(Stops, (ulong)seed).VipId).Distinct().Count(), 3);

        [Test] public void The_Vip_Taken_To_The_End_Of_The_Line_Counts_Once()
        {
            var s = new DemoShift(Stops, 5);
            DriveTheLine(s);
            Assert.AreEqual(1, s.VipsDelivered);
            DriveTheLine(s);
            Assert.AreEqual(1, s.VipsDelivered);
        }

        [Test] public void A_Vip_Left_At_The_Stop_Does_Not_Count()
        {
            var s = new DemoShift(Stops, 5);
            int at = VipStop(s);
            for (int i = 0; i < Stops.Length; i++) if (i != at) Stand(s, i);
            Assert.AreEqual(0, s.VipsDelivered);
        }

        [Test] public void The_Shift_Says_When_The_Vip_Boards_And_Arrives()
        {
            var s = new DemoShift(Stops, 5);
            int boarded = 0, arrived = 0;
            s.VipBoarded += () => boarded++; s.VipArrived += () => arrived++;
            DriveTheLine(s);
            Assert.AreEqual(1, boarded); Assert.AreEqual(1, arrived);
        }

        // every screen marks the VIP, so the id travels with the host's view
        [Test] public void The_View_Carries_The_Vip_To_A_Client()
        {
            var shift = new DemoShift(Stops, 5);
            var host = new ShiftView(); host.Read(shift, 0f);
            Assert.AreEqual(shift.VipId, host.VipId);
            var bytes = host.EncodeScalars();
            Assert.LessOrEqual(bytes.Length, ShiftView.ScalarLimit);
            var client = new ShiftView();
            Assert.AreEqual(-1, client.VipId);
            Assert.IsTrue(client.DecodeScalars(bytes));
            Assert.AreEqual(shift.VipId, client.VipId);
        }

        [Test] public void A_Resumed_Shift_Remembers_A_Delivered_Vip()
        {
            var was = new DemoShift(Stops, 5);
            DriveTheLine(was);
            var c = new ShiftCheckpoint { ShiftId = "a" };
            was.Capture(c);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(c.Encode(1), out var held));
            var now = new DemoShift(Stops, 5);
            Assert.IsTrue(now.Restore(held));
            Assert.AreEqual(1, now.VipsDelivered);
        }

        // whoever resumes has their own attempt count and crew, so their own shift would pick somebody else
        [Test] public void A_Resumed_Shift_Keeps_The_Same_Vip_Whatever_It_Was_Built_From()
        {
            var was = new DemoShift(Stops, 5);
            var c = new ShiftCheckpoint { ShiftId = "a" };
            was.Capture(c);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(c.Encode(1), out var held));
            for (ulong seed = 6; seed < 12; seed++)
            {
                var now = new DemoShift(Stops, seed, minWaiting: 1, maxWaiting: 2);
                Assert.IsTrue(now.Restore(held));
                Assert.AreEqual(was.VipId, now.VipId, "seed " + seed);
            }
        }
    }
}
