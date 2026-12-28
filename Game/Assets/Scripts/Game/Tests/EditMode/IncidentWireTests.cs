using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The host's incidents in the status message, so that every screen shows the same ones.</summary>
    public class IncidentWireTests
    {
        static ShiftView Full()
        {
            var v = new ShiftView { LevelNumber = 20, Legs = 3, Leg = 1 };
            v.IncidentSights.Add(new IncidentSight { Kind = IncidentKind.Sick, PassengerId = 70000, SecondsLeft = 34, Urgent = false });
            v.IncidentSights.Add(new IncidentSight { Kind = IncidentKind.Smoking, PassengerId = 2, SecondsLeft = 0, Urgent = true });
            v.IncidentSights.Add(new IncidentSight { Kind = IncidentKind.NeedsHelp, PassengerId = 3, SecondsLeft = 60, Urgent = false });
            v.IncidentsDone = 7; v.LastDoneKind = IncidentKind.Argument;
            return v;
        }

        [Test] public void They_Arrive_As_They_Were_Sent_And_The_Message_Still_Fits()
        {
            var bytes = Full().EncodeStatus();
            Assert.LessOrEqual(bytes.Length, ShiftView.StatusLimit);
            var got = new ShiftView();
            Assert.IsTrue(got.DecodeStatus(bytes));
            CollectionAssert.AreEqual(Full().IncidentSights.Select(i => (i.Kind, i.PassengerId, i.SecondsLeft, i.Urgent)), got.IncidentSights.Select(i => (i.Kind, i.PassengerId, i.SecondsLeft, i.Urgent)));
            Assert.AreEqual((byte)7, got.IncidentsDone); Assert.AreEqual(IncidentKind.Argument, got.LastDoneKind);
            Assert.IsTrue(got.DecodeStatus(new ShiftView().EncodeStatus()));
            Assert.IsEmpty(got.IncidentSights, "gone when the host says so");
        }

        [Test] public void Nonsense_Is_Refused_And_Changes_Nothing()
        {
            var bytes = Full().EncodeStatus();
            var got = new ShiftView();
            Assert.IsFalse(got.DecodeStatus(bytes.Take(bytes.Length - 1).ToArray()));
            var bad = new ShiftView(); bad.IncidentSights.Add(new IncidentSight { Kind = (IncidentKind)200, PassengerId = 1 });
            Assert.IsFalse(got.DecodeStatus(bad.EncodeStatus()));
            Assert.IsEmpty(got.IncidentSights);
        }
    }
}
