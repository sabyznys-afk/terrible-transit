using NUnit.Framework;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>The owner's playtest: a played bus's doors move only when somebody presses, and never on a passenger.</summary>
    public class ManualDoorTests
    {
        const float Dt = 0.02f;
        static readonly float[] Stops = { 0f, 200f, 400f };

        static void Stand(DemoShift shift, float seconds) { for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, 0f, 0f, null); }

        [Test] public void With_Automatic_Doors_Off_A_Stop_Waits_For_Somebody_To_Press()
        {
            var shift = new DemoShift(Stops) { AutoDoors = false };
            Stand(shift, 30f);
            Assert.AreEqual(DoorState.Closed, shift.Door.State);
            Assert.AreEqual(0, shift.Aboard);
        }

        [Test] public void A_Pressed_Door_Stays_Open_Until_It_Is_Pressed_Again()
        {
            var shift = new DemoShift(Stops) { AutoDoors = false };
            Stand(shift, 1f);
            Assert.IsTrue(shift.DoorAction(0f).IsOk);
            Stand(shift, 60f);
            Assert.AreEqual(DoorState.Open, shift.Door.State, "nothing shuts it");
            Assert.Greater(shift.Aboard, 0, "people got on");
            Assert.IsTrue(shift.DoorAction(0f).IsOk);
            Stand(shift, 10f);
            Assert.AreEqual(DoorState.Closed, shift.Door.State);
        }

        [Test] public void The_Door_Will_Not_Shut_While_Somebody_Is_In_The_Doorway()
        {
            bool inTheWay = false;
            var shift = new DemoShift(Stops) { AutoDoors = false };
            shift.DoorwayOccupied = () => inTheWay;
            Stand(shift, 1f); shift.DoorAction(0f); Stand(shift, 60f);
            inTheWay = true;
            Assert.IsFalse(shift.DoorAction(0f).IsOk);
            Stand(shift, 2f);
            Assert.AreEqual(DoorState.Open, shift.Door.State);
            inTheWay = false;
            Assert.IsTrue(shift.DoorAction(0f).IsOk);
            Stand(shift, 10f);
            Assert.AreEqual(DoorState.Closed, shift.Door.State);
        }

        [Test] public void Somebody_Stepping_Into_A_Closing_Door_Sends_It_Back()
        {
            bool inTheWay = false;
            var shift = new DemoShift(Stops) { AutoDoors = false };
            shift.DoorwayOccupied = () => inTheWay;
            Stand(shift, 1f); shift.DoorAction(0f); Stand(shift, 60f);
            Assert.IsTrue(shift.DoorAction(0f).IsOk);
            inTheWay = true;
            Stand(shift, 0.2f);
            Assert.AreNotEqual(DoorState.Closed, shift.Door.State);
            Stand(shift, 30f);
            Assert.AreEqual(DoorState.Open, shift.Door.State);
        }

        [Test] public void The_Automatic_Door_Of_Unmanned_Runs_Waits_For_The_Doorway_Too()
        {
            bool inTheWay = false;
            var shift = new DemoShift(Stops);
            shift.DoorwayOccupied = () => inTheWay;
            Stand(shift, 1.5f);
            inTheWay = true;
            Stand(shift, 60f);
            Assert.AreEqual(DoorState.Open, shift.Door.State);
            inTheWay = false;
            Stand(shift, 10f);
            Assert.AreEqual(DoorState.Closed, shift.Door.State);
        }
    }
}
