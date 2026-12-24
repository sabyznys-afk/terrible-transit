using System.Linq;
using NUnit.Framework;
using TerribleTransit.Game;
using TerribleTransit.Recovery;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A08: what a resumed shift takes over, and what of the road does not happen twice.</summary>
    public sealed class ShiftResumeTests
    {
        static readonly float[] Stops = { 100f, 600f, 1100f, 1600f, 2100f, 2600f };

        [Test] public void A_Shift_Survives_Capture_Encode_And_Restore()
        {
            var was = new DemoShift(Stops, 5);
            for (int i = 0; i < 1500; i++) was.Tick(0.02f, 100f, 0f, null);     // docked at the first stop
            var first = new ShiftCheckpoint { ShiftId = "a" };
            was.Capture(first);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(first.Encode(1), out var held));

            var now = new DemoShift(Stops, 99);
            Assert.IsTrue(now.Restore(held));

            var again = new ShiftCheckpoint { ShiftId = "a" };
            now.Capture(again);
            CollectionAssert.AreEqual(first.StopDone, again.StopDone);
            CollectionAssert.AreEqual(first.Passengers.Select(p => p.Id + ":" + p.Stop + ":" + p.Archetype).OrderBy(x => x),
                again.Passengers.Select(p => p.Id + ":" + p.Stop + ":" + p.Archetype).OrderBy(x => x));
            Assert.AreEqual(first.Fares, again.Fares);
            Assert.AreEqual(first.Delivered, again.Delivered);
        }

        [Test] public void A_Checkpoint_Of_Another_Line_Changes_Nothing()
        {
            var shift = new DemoShift(Stops, 5);
            int waiting = shift.Waiting(1).Count;
            Assert.IsFalse(shift.Restore(new ShiftCheckpoint { ShiftId = "a", StopDone = new[] { true, true } }));
            Assert.AreEqual(waiting, shift.Waiting(1).Count);
            Assert.AreEqual(0, shift.DoneCount);
        }

        [Test] public void Road_Events_Already_Passed_Do_Not_Land_Again()
        {
            var events = new ShiftEvents(3, Stops);
            Assert.Greater(events.All.Count, 1);
            float resumeAt = events.All[0].At + 1f;
            int landed = 0; events.Happened += e => landed++;
            events.SkipTo(resumeAt);
            events.Tick(resumeAt, 10f, new DemoShift(Stops, 1), false);
            Assert.AreEqual(0, landed);
        }

        [Test] public void Breakdowns_Already_Passed_Do_Not_Happen_Again()
        {
            var shift = new DemoShift(Stops, 1);
            var wear = new Breakdowns(shift.Damage, 3, 2600f);
            var system = wear.SystemOf(0);
            float resumeAt = wear.At(0) + 1f, before = shift.Damage.Wear(system);
            wear.SkipTo(resumeAt);
            wear.Tick(0.02f, resumeAt, 0f, false, 1, TerribleTransit.Stations.DoorState.Closed);
            Assert.AreEqual(before, shift.Damage.Wear(system));
        }
    }
}
