using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Game;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// F05 on the real menu and bus: every button action can be rebound, the game follows, no key map locks a player out, the name
    /// can be typed by pad, and key help names the bound keys. Documentation/ACCESSIBILITY_CHECKLIST.md names these tests.
    /// </summary>
    public class AccessibilityPlayModeTests
    {
        readonly MenuDrive _d = new MenuDrive();
        string _bindings, _name;

        [SetUp] public void Keep() { var s = GameSettings.Load(); _bindings = s.Bindings.Serialize(); _name = s.PlayerName; }

        [UnityTearDown] public IEnumerator TearDown()
        {
            yield return _d.Unload();
            var s = GameSettings.Load(); s.Bindings = KeyBindings.Parse(_bindings); s.PlayerName = _name; s.Save();
            GameSettings.Load();
        }

        IEnumerator OpenControls(string scene)
        {
            yield return _d.Load(scene);
            _d.Game.Depot.Enabled = false; _d.Game.RoadEvents = false;
            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("controls", MenuDrive.PadSubmit);
            yield return _d.Pick("bind.reset", MenuDrive.PadSubmit);
        }

        IEnumerator Rebind(string action, KeyCode key)
        {
            Assert.IsTrue(_d.Menu.Flow.Navigator.SetFocus("bind." + action).IsOk, action);
            yield return null; yield return null;
            Assert.IsTrue(_d.Row("bind." + action).activeInHierarchy, action + " is scrolled into view");
            yield return MenuDrive.Press(MenuDrive.PadSubmit);
            yield return MenuDrive.Press(key);
        }

        [UnityTest] public IEnumerator Every_Action_Can_Be_Rebound_On_The_Controls_Page()
        {
            yield return OpenControls("AccessEveryAction");
            foreach (var action in KeyBindings.Actions)
            {
                yield return Rebind(action, KeyCode.F1);
                Assert.AreEqual(KeyCode.F1, KeyBindings.Active.Primary(action), action);
                yield return Rebind(action, KeyBindings.DefaultOf(action).Primary);
                Assert.AreEqual(KeyBindings.DefaultOf(action).Primary, KeyBindings.Active.Primary(action), action + " back");
            }
            yield return Rebind(KeyBindings.Pa, KeyCode.JoystickButton10);
            var pa = KeyBindings.Active.Get(KeyBindings.Pa);
            Assert.IsTrue(pa.Primary == KeyCode.JoystickButton10 || pa.Secondary == KeyCode.JoystickButton10, "a pad button can be bound");
        }

        [UnityTest] public IEnumerator Walking_Driving_And_Station_Numbers_Follow_The_New_Keys()
        {
            yield return OpenControls("AccessFollow");
            var game = _d.Game;
            yield return Rebind(KeyBindings.WalkForward, KeyCode.I);
            yield return Rebind(KeyBindings.Throttle, KeyCode.I);
            yield return Rebind(KeyBindings.GoStations[2], KeyCode.F2);

            yield return _d.ToTitle();
            yield return _d.Pick("solo", MenuDrive.PadSubmit);
            yield return null; yield return null;

            GameKeys.Hold(KeyCode.W);
            Assert.AreEqual(0f, PlayerAxes.Drive(KeyBindings.Active).y, "the old key no longer drives");
            Assert.AreEqual(0f, PlayerAxes.Walk(KeyBindings.Active).y, "nor walks");
            GameKeys.Release(KeyCode.W);
            GameKeys.Hold(KeyCode.I);
            Assert.AreEqual(1f, PlayerAxes.Walk(KeyBindings.Active).y);
            yield return MenuDrive.Until(() => game.Bus.Controller.Bus.SpeedKph > 3f, "the bus drives with the new key");
            GameKeys.Release(KeyCode.I);

            yield return MenuDrive.Press(KeyCode.F2);
            var wanted = ShiftHud.Order[2];
            Assert.IsTrue(game.Station == wanted || game.Roster.GoalOf(game.Me) == wanted, "the new number key walks to the station");

            game.TakeStationFor(game.Me, null);
            Assert.IsTrue(game.Roster.TryGet(game.Me, out var before));
            float x = before.X, z = before.Z;
            GameKeys.Hold(KeyCode.I);
            yield return new WaitForSeconds(0.6f);
            GameKeys.Release(KeyCode.I);
            Assert.IsTrue(game.Roster.TryGet(game.Me, out var after));
            Assert.Greater((after.X - x) * (after.X - x) + (after.Z - z) * (after.Z - z), 0.04f, "the body walks with the new key");
        }

        [UnityTest] public IEnumerator No_Key_Map_Locks_The_Player_Out_Of_The_Menu()
        {
            yield return OpenControls("AccessNoLockout");
            var flow = _d.Menu.Flow;
            yield return Rebind(KeyBindings.MenuUp, KeyCode.F1);
            yield return Rebind(KeyBindings.MenuDown, KeyCode.F2);
            yield return Rebind(KeyBindings.MenuConfirm, KeyCode.F3);
            yield return Rebind(KeyBindings.MenuBack, KeyCode.F4);
            yield return Rebind(KeyBindings.MenuOpen, KeyCode.F5);
            var view = KeyBindings.Active.Primary(KeyBindings.View);
            foreach (var fixedKey in new[] { KeyCode.UpArrow, KeyCode.DownArrow })
            {
                yield return Rebind(KeyBindings.View, fixedKey);
                Assert.AreEqual(view, KeyBindings.Active.Primary(KeyBindings.View), fixedKey + " cannot be taken");
            }

            yield return _d.ToTitle();
            string first = _d.Focused;
            yield return MenuDrive.Press(KeyCode.F2);
            Assert.AreNotEqual(first, _d.Focused, "the new Down key");
            yield return MenuDrive.Press(KeyCode.F1);
            Assert.AreEqual(first, _d.Focused, "the new Up key");
            yield return MenuDrive.Press(KeyCode.DownArrow);
            Assert.AreNotEqual(first, _d.Focused, "arrows always work");
            yield return MenuDrive.Press(KeyCode.UpArrow);
            yield return _d.Pick("settings", KeyCode.F3);
            Assert.AreEqual(Screen.Settings, flow.Current, "the new Confirm key");
            yield return MenuDrive.Press(KeyCode.F4);
            Assert.AreEqual(Screen.Title, flow.Current, "the new Back key");
            yield return _d.Pick("settings", KeyCode.Return);
            yield return MenuDrive.Press(KeyCode.Escape);
            Assert.AreEqual(Screen.Title, flow.Current, "Esc always works");
        }

        [UnityTest] public IEnumerator The_Name_Can_Be_Typed_By_Pad_Alone()
        {
            yield return _d.Load("AccessName");
            var game = _d.Game;
            yield return _d.ToTitle();
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("name", MenuDrive.PadSubmit);
            foreach (var letter in MenuController.NameCharacters)
                Assert.IsTrue(_d.Menu.Flow.ItemsOf(Screen.Settings).Any(i => i.Id == "char." + letter), letter.ToString());
            for (int i = 0; i < 14; i++) yield return _d.Pick("name.delete", MenuDrive.PadSubmit);
            Assert.AreEqual("", game.Settings.PlayerName);
            foreach (var id in new[] { "char.A", "char.B", "name.space", "char.C", "char.7" }) yield return _d.Pick(id, MenuDrive.PadSubmit);
            Assert.AreEqual("Ab C7", game.Settings.PlayerName);
            Assert.AreEqual("Ab C7", GameSettings.Load().PlayerName, "saved");
            yield return _d.Pick("name.done", MenuDrive.PadSubmit);
            Assert.IsTrue(_d.Menu.Flow.ItemsOf(Screen.Settings).Any(i => i.Id == "language"), "back on the settings rows");
        }

        [UnityTest] public IEnumerator Key_Help_Names_The_Bound_Keys()
        {
            yield return OpenControls("AccessHelp");
            var game = _d.Game;
            yield return Rebind(KeyBindings.StationAction, KeyCode.F6);
            foreach (var key in new[] { "game.help.stations", "game.action.open", "menu.body.controls" })
            {
                StringAssert.Contains("F6", game.Text(key), key);
                StringAssert.DoesNotContain("[[", game.Text(key), key);
            }
            yield return _d.ToTitle();
            yield return _d.Pick("solo", MenuDrive.PadSubmit);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(game.ShiftHud.Canvas.GetComponentsInChildren<Text>(false).Any(t => t.text.Contains("F6")), "the HUD's key help");
        }
    }
}
