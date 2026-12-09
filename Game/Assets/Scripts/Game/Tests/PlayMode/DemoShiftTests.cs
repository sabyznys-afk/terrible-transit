using NUnit.Framework;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game.PlayModeTests
{
    public class DemoShiftTests
    {
        static readonly float[] Stops = { 100f, 300f, 500f };
        static void Hold(DemoShift s, float at, float speed, float seconds) { for (float t = 0; t < seconds; t += 0.1f) s.Tick(0.1f, at, speed, null); }

        [Test] public void Halting_At_A_Stop_Boards_The_Waiting_Passengers_One_By_One_And_Collects_Fares()
        {
            var s = new DemoShift(Stops); int waiting = s.Waiting(0).Count;
            Assert.That(waiting, Is.InRange(DemoShift.MinWaiting, DemoShift.MaxWaiting));
            s.Tick(0.1f, 100f, 0f, null); Assert.AreEqual(0, s.DockedStop); Assert.Less(s.Aboard, waiting, "boarding takes time");
            Hold(s, 100f, 0f, 20f);
            Assert.AreEqual(waiting, s.Aboard); Assert.AreEqual(waiting * DemoShift.Fare, s.Fares); Assert.AreEqual(0, s.Waiting(0).Count); Assert.AreEqual(1, s.NextStop);
        }

        [Test] public void Driving_Past_A_Stop_Counts_It_As_Missed_And_Leaves_People_Waiting()
        {
            var s = new DemoShift(Stops); int waiting = s.Waiting(0).Count;
            Hold(s, 100f, 10f, 1f); Assert.AreEqual(0, s.Aboard, "moving bus takes nobody");
            Hold(s, 150f, 10f, 1f); Assert.AreEqual(1, s.Missed); Assert.AreEqual(waiting, s.Waiting(0).Count);
        }

        [Test] public void Driving_Off_During_Boarding_Leaves_The_Rest_Behind()
        {
            var s = new DemoShift(Stops); int waiting = s.Waiting(0).Count;
            s.Tick(0.1f, 100f, 0f, null); s.Tick(0.1f, 101f, 3f, null);
            Assert.AreEqual(-1, s.DockedStop); Assert.IsFalse(s.Boarding); Assert.AreEqual(waiting, s.Aboard + s.Waiting(0).Count, "nobody vanishes");
        }

        [Test] public void At_The_Terminus_Everybody_Gets_Off()
        {
            var s = new DemoShift(Stops);
            Hold(s, 100f, 0f, 20f); Hold(s, 300f, 0f, 20f); int boarded = s.Fares / DemoShift.Fare;
            Hold(s, 500f, 0f, 5f);
            Assert.AreEqual(0, s.Aboard); Assert.AreEqual(boarded, s.Delivered + s.LeftAngry); Assert.AreEqual(-1, s.NextStop);
        }

        [Test] public void Speeding_Makes_Passengers_Angry()
        {
            var s = new DemoShift(Stops);
            Hold(s, 100f, 0f, 20f); Assert.AreEqual(0, s.Angry);
            Hold(s, 120f, DemoShift.PeeveSpeedMps + 3f, 8f);
            Assert.Greater(s.Angry + s.LeftAngry, 0);
        }
    }
}
