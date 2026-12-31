using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>F05: key map defaults, rebinding, conflicts, reserved keys, reset and the persisted string round trip.</summary>
    public class KeyBindingsTests
    {
        [Test] public void Defaults_AreTodaysKeys_AndHaveNoConflicts()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual(KeyCode.Space, b.Primary(KeyBindings.StationAction)); Assert.AreEqual(KeyCode.JoystickButton2, b.Secondary(KeyBindings.StationAction));
            Assert.AreEqual(KeyCode.F, b.Primary(KeyBindings.StationSecond)); Assert.AreEqual(KeyCode.E, b.Primary(KeyBindings.Seat));
            Assert.AreEqual(KeyCode.G, b.Primary(KeyBindings.Grab)); Assert.AreEqual(KeyCode.T, b.Primary(KeyBindings.Throw));
            Assert.AreEqual(KeyCode.J, b.Primary(KeyBindings.Pa)); Assert.AreEqual(KeyCode.Q, b.Primary(KeyBindings.Gears)); Assert.AreEqual(KeyCode.B, b.Primary(KeyBindings.Genre)); Assert.AreEqual(KeyCode.K, b.Primary(KeyBindings.Rest));
            Assert.AreEqual(KeyCode.H, b.Primary(KeyBindings.Help)); Assert.AreEqual(KeyCode.V, b.Primary(KeyBindings.View)); Assert.AreEqual(KeyCode.C, b.Primary(KeyBindings.Climb));
            Assert.AreEqual(KeyCode.X, b.Primary(KeyBindings.ShiftUp)); Assert.AreEqual(KeyCode.Z, b.Primary(KeyBindings.ShiftDown)); Assert.AreEqual(KeyCode.LeftShift, b.Primary(KeyBindings.Clutch));
            Assert.IsEmpty(b.Conflicts());
            foreach (var a in KeyBindings.Actions) Assert.AreNotEqual(KeyCode.None, b.Primary(a), a);
            Assert.AreEqual("", b.Serialize(), "defaults write nothing");
        }

        [Test] public void Rebind_Works_AndConflictIsRefusedWithItsOwner()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Pa, false, KeyCode.P, out _));
            Assert.AreEqual(KeyCode.P, b.Primary(KeyBindings.Pa));
            Assert.AreEqual(KeyBindings.BindResult.Conflict, b.TryBind(KeyBindings.Pa, false, KeyCode.G, out var who));
            Assert.AreEqual(KeyBindings.Grab, who); Assert.AreEqual(KeyCode.P, b.Primary(KeyBindings.Pa), "a refused bind changes nothing");
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Pa, false, KeyCode.P, out _), "rebinding to its own key is fine");
            Assert.AreEqual(KeyBindings.BindResult.Conflict, b.TryBind(KeyBindings.Pa, true, KeyCode.P, out who), "same key in both slots");
            Assert.AreEqual(KeyBindings.Pa, who);
            Assert.AreEqual(KeyBindings.BindResult.UnknownAction, b.TryBind("nope.action", false, KeyCode.P, out _));
            Assert.IsEmpty(b.Conflicts());
        }

        [Test] public void ReservedKeys_CannotBeBound()
        {
            var b = KeyBindings.Defaults();
            foreach (var k in new[] { KeyCode.Escape, KeyCode.Return, KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Alpha1, KeyCode.N, KeyCode.R, KeyCode.UpArrow, KeyCode.Mouse0 })
                Assert.AreEqual(KeyBindings.BindResult.Reserved, b.TryBind(KeyBindings.Pa, false, k, out _), k.ToString());
            Assert.AreEqual(KeyCode.J, b.Primary(KeyBindings.Pa));
        }

        [Test] public void Reset_RestoresDefaults()
        {
            var b = KeyBindings.Defaults();
            b.TryBind(KeyBindings.Help, false, KeyCode.F1, out _); b.TryBind(KeyBindings.Throw, true, KeyCode.None, out _);
            Assert.AreNotEqual("", b.Serialize());
            b.ResetToDefaults();
            Assert.AreEqual(KeyCode.H, b.Primary(KeyBindings.Help)); Assert.AreEqual(KeyCode.JoystickButton8, b.Secondary(KeyBindings.Throw)); Assert.AreEqual("", b.Serialize());
        }

        [Test] public void Details_Has_A_Key_And_A_Pad_Direction_And_Never_Takes_A_Saved_One()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual(KeyCode.Y, b.Primary(KeyBindings.Details));
            Assert.AreEqual(GameKeys.PadRight, b.Secondary(KeyBindings.Details));
            // a map saved before the action existed, with its key already in use: the player's choice stays, ours gives way
            var old = KeyBindings.Parse(KeyBindings.Help + "=" + KeyCode.Y + "," + GameKeys.PadRight);
            Assert.AreEqual(KeyCode.Y, old.Primary(KeyBindings.Help));
            Assert.AreEqual(KeyCode.None, old.Primary(KeyBindings.Details));
            Assert.AreEqual(KeyCode.None, old.Secondary(KeyBindings.Details));
        }

        [Test] public void Persistence_RoundTrip()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Help, false, KeyCode.F1, out _));
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.StationAction, false, KeyCode.RightControl, out _));
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Throw, true, KeyCode.None, out _));
            var back = KeyBindings.Parse(b.Serialize());
            foreach (var a in KeyBindings.Actions) { Assert.AreEqual(b.Primary(a), back.Primary(a), a); Assert.AreEqual(b.Secondary(a), back.Secondary(a), a); }
            Assert.AreEqual(b.Serialize(), back.Serialize());
        }

        // Left Ctrl became the look-back key after saved maps could already hold it for something else
        [Test] public void A_Saved_Key_On_Left_Control_Stays_The_Players_Own()
        {
            var b = KeyBindings.Parse("station.action=LeftControl,None;hud.help=F1,None");
            Assert.AreEqual(KeyCode.LeftControl, b.Primary(KeyBindings.StationAction), "the player's own binding keeps the key");
            Assert.AreEqual(KeyCode.F1, b.Primary(KeyBindings.Help), "and the rest of the map is not thrown away");
            Assert.AreEqual(KeyCode.None, b.Primary(KeyBindings.LookBack), "looking back is left to bind by hand");
        }

        [Test] public void Parse_IgnoresGarbage_AndFallsBackOnConflict()
        {
            var b = KeyBindings.Parse("junk;nope.action=P,None;hud.help=NotAKey,None;station.pa=Escape,None;bag.throw=123");
            Assert.AreEqual("", b.Serialize(), "nothing usable: all defaults");
            var c = KeyBindings.Parse("station.pa=G,None");     // G is Grab's key
            Assert.AreEqual(KeyCode.J, c.Primary(KeyBindings.Pa)); Assert.IsEmpty(c.Conflicts());
            Assert.AreEqual("", KeyBindings.Parse(null).Serialize());
        }

        [Test] public void KeyNames_AreShort()
        {
            Assert.AreEqual("Pad 2", KeyBindings.KeyName(KeyCode.JoystickButton2)); Assert.AreEqual("Space", KeyBindings.KeyName(KeyCode.Space));
            Assert.AreEqual("9", KeyBindings.KeyName(KeyCode.Alpha9)); Assert.AreEqual("", KeyBindings.KeyName(KeyCode.None));
        }

        [Test] public void Languages_Cycle_ThroughAllTables()
        {
            Assert.AreEqual(8, GameSettings.Languages.Length);
            string l = "en"; for (int i = 0; i < GameSettings.Languages.Length; i++) l = GameSettings.NextLanguage(l);
            Assert.AreEqual("en", l); Assert.AreEqual("en", GameSettings.NextLanguage("xx"));
        }
    }
}
