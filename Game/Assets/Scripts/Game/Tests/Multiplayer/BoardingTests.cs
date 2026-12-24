using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    /// <summary>A16: the boarding log, what screens are told of boarding passengers, and whose seat is whose.</summary>
    public class BoardingTests
    {
        // a passenger on the way through the door is still a passenger: every screen (and a late joiner) must be told of them
        [Test] public void Passengers_In_The_Door_Are_In_The_Shift_View()
        {
            var shift = new DemoShift(new[] { 100f, 400f }, 3, false, 40, 40, 32, 48);
            var before = View(shift);
            Assert.AreEqual(40, before.Count);
            for (int i = 0; i < 100 && shift.Aboard < 5; i++) shift.Tick(0.2f, 100f, 0f, null);
            Assert.IsTrue(shift.Boarding, "boarding is under way");
            CollectionAssert.AreEquivalent(before, View(shift));
        }

        static List<int> View(DemoShift shift)
        {
            var v = new ShiftView(); v.Read(shift, 100f);
            return v.Passengers.Select(p => p.Id).ToList();
        }
        [Test] public void The_Boarding_Log_Refuses_Skipped_Or_Repeated_Steps_And_A_Snapshot_Catches_Up_By_Deltas()
        {
            var log = new BoardingLog();
            Assert.IsTrue(log.Move(1, Berth.Waiting, 0).IsOk); Assert.IsTrue(log.Move(2, Berth.Waiting, 0).IsOk);
            Assert.IsFalse(log.Move(1, Berth.Aboard, -1).IsOk, "not without going through the door");
            Assert.IsTrue(log.Move(1, Berth.Boarding, 0).IsOk);
            var late = log.Copy();
            Assert.IsTrue(log.Move(1, Berth.Aboard, -1).IsOk);
            Assert.IsFalse(log.Move(1, Berth.Aboard, -1).IsOk, "not twice");
            Assert.IsTrue(log.Move(2, Berth.Boarding, 0).IsOk); Assert.IsTrue(log.Move(2, Berth.Waiting, 0).IsOk);
            var delta = log.Since(late.Seq);
            Assert.IsFalse(late.Apply(delta.GetRange(1, delta.Count - 1)), "a gap");
            Assert.IsTrue(late.Apply(delta)); Assert.IsTrue(late.Apply(delta), "again changes nothing");
            Assert.AreEqual(log.Seq, late.Seq);
            foreach (var t in log.All) { Assert.IsTrue(late.TryGet(t.PassengerId, out var mine)); Assert.AreEqual(t.To, mine.To); }
        }
        [Test] public void Seats_Are_Kept_After_A_Lost_Link_Or_Silence_Only()
        {
            var seats = new SeatKeeper(); var p = new PlayerId(2); var quiet = new List<PlayerId>();
            seats.Left(p, LeaveReason.Timeout, StationId.Conductor);
            Assert.IsTrue(seats.TryTakeBack(p, out var station)); Assert.AreEqual(StationId.Conductor, station);
            Assert.IsFalse(seats.TryTakeBack(p, out _), "once");
            seats.Left(p, LeaveReason.Local, StationId.Conductor);
            Assert.IsFalse(seats.TryTakeBack(p, out _), "leaving on purpose gives it up");
            seats.Tick(100f, quiet); Assert.IsEmpty(quiet, "someone never heard is not silent");
            Assert.IsFalse(seats.Heard(p));
            seats.Tick(100f, quiet); Assert.IsEmpty(quiet, "one long hitch of the host is not their silence");
            for (int i = 0; i < 19; i++) seats.Tick(0.1f, quiet);
            Assert.AreEqual(new[] { p }, quiet.ToArray());
            Assert.IsTrue(seats.Heard(p));
        }
    }
}
