using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.Tests
{
    /// <summary>F07: every player action reaches a pad (default button or a recorded reason), and the bumpers shift gears only at the wheel.</summary>
    public class PadControlsTests
    {
        [TearDown] public void Clean() { GameKeys.Reset(); }

        static bool HasPad(KeyBindings.Pair p) => p.Secondary >= KeyCode.JoystickButton0 && p.Secondary <= KeyCode.JoystickButton19;

        [Test] public void Every_Action_Has_A_Default_Pad_Button_Or_A_Recorded_Reason()
        {
            var keys = KeyBindings.Defaults();
            foreach (var a in KeyBindings.Actions)
            {
                bool pad = HasPad(keys.Get(a)), reason = PadCoverage.NoDefaultPadButton.ContainsKey(a);
                Assert.IsTrue(pad || reason, a + " has neither a pad button nor a reason");
                Assert.IsFalse(pad && reason, a + " has a pad button but is also listed as having none");
            }
        }

        [Test] public void The_Reason_List_Names_No_Unknown_Action()
        {
            var all = new System.Collections.Generic.HashSet<string>(KeyBindings.Actions);
            foreach (var a in PadCoverage.NoDefaultPadButton.Keys) Assert.IsTrue(all.Contains(a), a);
        }

        [Test] public void The_Bumpers_Are_LB_And_RB_And_Stay_Out_Of_The_Rebindable_Map()
        {
            Assert.AreEqual(KeyCode.JoystickButton4, PadGearShift.ShiftDownButton); Assert.AreEqual(KeyCode.JoystickButton5, PadGearShift.ShiftUpButton);
            var keys = KeyBindings.Defaults();
            Assert.AreEqual(KeyCode.None, keys.Secondary(KeyBindings.ShiftUp)); Assert.AreEqual(KeyCode.None, keys.Secondary(KeyBindings.ShiftDown));
            Assert.IsEmpty(keys.Conflicts(), "the default map still has no shared key");
            Assert.AreEqual(KeyCode.JoystickButton4, keys.Secondary(KeyBindings.Climb)); Assert.AreEqual(KeyCode.JoystickButton5, keys.Secondary(KeyBindings.NextStation));
        }

        [TestCase(true, true, true)] [TestCase(true, false, false)] [TestCase(false, true, false)] [TestCase(false, false, false)]
        public void Bumpers_Shift_Only_When_Seated_As_Driver_With_The_Manual_Box(bool seated, bool manual, bool claims) => Assert.AreEqual(claims, PadGearShift.Claims(seated, manual));

        [Test] public void Climb_And_Next_Station_Lose_The_Bumpers_Only_While_They_Shift()
        {
            var keys = KeyBindings.Defaults();
            GameKeys.Hold(KeyCode.JoystickButton5);
            Assert.IsTrue(PadGearShift.Held(keys, KeyBindings.NextStation, false), "RB is next station away from the wheel");
            Assert.IsFalse(PadGearShift.Held(keys, KeyBindings.NextStation, true), "RB shifts at the wheel and no longer changes station");
            GameKeys.Release(KeyCode.JoystickButton5); GameKeys.Hold(KeyCode.JoystickButton4);
            Assert.IsTrue(PadGearShift.Held(keys, KeyBindings.Climb, false)); Assert.IsFalse(PadGearShift.Held(keys, KeyBindings.Climb, true));
        }

        [Test] public void A_Keyboard_Key_Of_The_Same_Action_Still_Works_While_The_Bumpers_Shift()
        {
            var keys = KeyBindings.Defaults();
            GameKeys.Hold(KeyCode.Tab);
            Assert.IsTrue(PadGearShift.Held(keys, KeyBindings.NextStation, true));
        }

        [Test] public void Bumpers_Shift_Through_The_Driver_Input_And_Only_When_Claimed()
        {
            bool claimed = false;
            var input = new KeyboardGamepadInput { Bindings = KeyBindings.Defaults(), BumpersShift = () => claimed };
            GameKeys.Hold(KeyCode.JoystickButton5);
            Assert.AreEqual(0f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftUp, default), "not at the wheel");
            claimed = true;
            Assert.AreEqual(1f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftUp, default)); Assert.AreEqual(0f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftDown, default));
            GameKeys.Release(KeyCode.JoystickButton5); GameKeys.Hold(KeyCode.JoystickButton4);
            Assert.AreEqual(1f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftDown, default)); Assert.AreEqual(0f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftUp, default));
        }

        [Test] public void A_Menu_Blocks_The_Bumper_Shift()
        {
            var input = new KeyboardGamepadInput { Bindings = KeyBindings.Defaults(), BumpersShift = () => true, Blocked = () => true };
            GameKeys.Hold(KeyCode.JoystickButton5);
            Assert.AreEqual(0f, input.Axis(TerribleTransit.Stations.DriverActions.ShiftUp, default));
        }
    }
}
