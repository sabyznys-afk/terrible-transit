using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>F05: full remapping - every button action, the groups that may share a key, no lockout, and key help tokens.</summary>
    public class KeyRemapTests
    {
        static readonly KeyCode[] Fixed =
        {
            KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.JoystickButton6, KeyCode.JoystickButton7, KeyCode.Mouse0, KeyCode.Mouse1
        };

        [Test] public void Every_Action_Can_Be_Bound_To_A_New_Key_And_Comes_Back_From_The_Save()
        {
            foreach (var action in KeyBindings.Actions)
            {
                var b = KeyBindings.Defaults();
                Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(action, false, KeyCode.F1, out _), action);
                Assert.AreEqual(KeyCode.F1, b.Primary(action), action);
                Assert.IsEmpty(b.Conflicts(), action);
                Assert.AreEqual(KeyCode.F1, KeyBindings.Parse(b.Serialize()).Primary(action), action + " survives the save");
                Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(action, false, KeyBindings.DefaultOf(action).Primary, out _), action + " back to its default");
                Assert.AreEqual(KeyBindings.DefaultOf(action).Secondary, b.Secondary(action), action + " has its second key again");
            }
        }

        [Test] public void Fixed_Menu_Keys_Can_Never_Be_Taken()
        {
            var b = KeyBindings.Defaults();
            foreach (var action in KeyBindings.Actions)
                foreach (var key in Fixed)
                    Assert.AreEqual(KeyBindings.BindResult.Reserved, b.TryBind(action, false, key, out _), action + " " + key);
            foreach (var action in new[] { KeyBindings.MenuUp, KeyBindings.MenuDown, KeyBindings.MenuConfirm, KeyBindings.MenuBack })
                foreach (var key in new[] { KeyCode.JoystickButton0, KeyCode.JoystickButton1 })
                    Assert.AreEqual(KeyBindings.BindResult.Reserved, b.TryBind(action, true, key, out _), action + " " + key);
        }

        [Test] public void Only_Keys_Never_Read_Together_May_Be_Shared()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual(b.Primary(KeyBindings.Throttle), b.Primary(KeyBindings.WalkForward), "driving and walking share W");
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Throttle, false, KeyCode.I, out _));
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.WalkForward, false, KeyCode.I, out _));
            Assert.AreEqual(KeyBindings.BindResult.Reserved, b.TryBind(KeyBindings.Pa, false, KeyCode.I, out var who), "a station action may not take it");
            Assert.IsNotNull(who);
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.MenuUp, false, KeyCode.I, out _), "a menu key is read in menus only");
            Assert.AreEqual(KeyBindings.BindResult.Reserved, b.TryBind(KeyBindings.MenuDown, false, KeyCode.N, out who), "but not the key that closes the menu");
            Assert.AreEqual(KeyBindings.MenuOpen, who);
            Assert.AreEqual(KeyCode.None, b.Secondary(KeyBindings.Throttle), "the arrow left with the old key");
            Assert.AreEqual(KeyBindings.BindResult.Ok, b.TryBind(KeyBindings.Pa, false, KeyCode.W, out _), "W is free once nothing moves with it");
            Assert.IsEmpty(b.Conflicts());
        }

        [Test] public void A_Saved_Map_That_Already_Holds_Tab_Keeps_It()
        {
            var b = KeyBindings.Parse("hud.help=Tab,None;station.pa=F1,None");     // saved before Tab meant "next station"
            Assert.AreEqual(KeyCode.Tab, b.Primary(KeyBindings.Help));
            Assert.AreEqual(KeyCode.F1, b.Primary(KeyBindings.Pa), "the rest of the map is kept");
            Assert.AreEqual(KeyCode.None, b.Primary(KeyBindings.NextStation));
            Assert.IsEmpty(b.Conflicts());
            var back = KeyBindings.Parse(b.Serialize());
            Assert.AreEqual(b.Serialize(), back.Serialize(), "and it stays so over the next save");
            Assert.AreEqual(KeyCode.Tab, back.Primary(KeyBindings.Help));
        }

        [Test] public void Key_Help_Names_The_Bound_Keys()
        {
            var b = KeyBindings.Defaults();
            Assert.AreEqual("W/A/S/D walks, 1 2 3 4 5 6 7 8", KeyText.Expand("[[walk]] walks, [[stations]]", b));
            Assert.AreEqual("Space / Pad 2: go ({0})", KeyText.Expand("[[station.action]]: go ({0})", b), "number placeholders are left alone");
            b.TryBind(KeyBindings.StationAction, false, KeyCode.F1, out _);
            b.TryBind(KeyBindings.WalkForward, false, KeyCode.I, out _);
            b.TryBind(KeyBindings.GoStations[0], false, KeyCode.F2, out _);
            Assert.AreEqual("F1 / Pad 2 I/A/S/D F2 2 3 4 5 6 7 8", KeyText.Expand("[[station.action]] [[walk]] [[stations]]", b));
        }

        [Test] public void Every_Key_Token_In_Every_Table_Is_Known()
        {
            var tokens = new HashSet<string>(KeyBindings.Actions) { "walk", "drive", "stations", "menu.move" };
            int found = 0;
            foreach (var language in GameSettings.Languages)
            {
                var text = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "UI/Localization/Tables/" + language + ".txt"));
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"\[\[([^\]]*)\]\]"))
                { found++; Assert.IsTrue(tokens.Contains(m.Groups[1].Value), language + ": unknown key token " + m.Value); }
            }
            Assert.Greater(found, 100, "the tables name keys by token");
        }
    }
}
