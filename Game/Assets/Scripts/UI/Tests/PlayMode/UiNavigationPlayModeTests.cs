using System.Collections;
using NUnit.Framework;
using TerribleTransit.Game;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// F01: keyboard, gamepad buttons and mouse move focus and press buttons on the real menu (title and settings pages).
    /// Input note: the project runs the legacy Input Manager (activeInputHandler 0) and the menu reads it through MenuController.MenuKeys,
    /// so keys and pad buttons are pressed through the GameKeys seam (the same read the player's key takes), not the Input System
    /// InputTestFixture. The pad D-pad and stick are axes in the legacy manager and cannot be injected; up/down here are the arrow keys.
    /// The menu keeps its own focus (MenuFlow.Navigator) and turns EventSystem navigation off on its rows, so focus is checked there and
    /// on the drawn row colour, not on EventSystem.currentSelectedGameObject.
    /// </summary>
    public class UiNavigationPlayModeTests
    {
        readonly MenuDrive _d = new MenuDrive();

        [UnityTearDown] public IEnumerator TearDown() { yield return _d.Unload(); }

        void AssertDrawnFocus(string id)
        {
            var focus = UiStyle.Tok(UiStyle.ButtonFocus);
            Assert.AreEqual(focus, _d.Row(id).GetComponent<Image>().color, "row '" + id + "' is drawn focused");
            foreach (var item in _d.Menu.Flow.ItemsOf(_d.Menu.Flow.Current))
                if (item.Id != id) Assert.AreNotEqual(focus, _d.Row(item.Id).GetComponent<Image>().color, "row '" + item.Id + "' is not drawn focused");
        }

        [UnityTest] public IEnumerator Keyboard_Arrows_Move_Focus_And_Enter_Space_Escape_Press_Buttons()
        {
            yield return _d.Load("UiNavKeyboard");
            yield return _d.ToTitle();
            var items = _d.Menu.Flow.ItemsOf(Screen.Title);
            Assert.AreEqual(items[0].Id, _d.Focused, "focus starts on the first button");
            AssertDrawnFocus(items[0].Id);

            yield return MenuDrive.Press(KeyCode.DownArrow);
            Assert.AreEqual(items[1].Id, _d.Focused, "Down moves to the next button"); AssertDrawnFocus(items[1].Id);
            yield return MenuDrive.Press(KeyCode.UpArrow);
            Assert.AreEqual(items[0].Id, _d.Focused, "Up moves back"); AssertDrawnFocus(items[0].Id);
            yield return MenuDrive.Press(KeyCode.UpArrow);
            Assert.AreEqual(items[items.Count - 1].Id, _d.Focused, "Up from the top wraps to the bottom");
            yield return MenuDrive.Press(KeyCode.DownArrow);
            Assert.AreEqual(items[0].Id, _d.Focused, "Down from the bottom wraps to the top");

            yield return _d.FocusWith("settings");
            yield return MenuDrive.Press(KeyCode.Return);
            Assert.AreEqual(Screen.Settings, _d.Menu.Flow.Current, "Enter presses Settings");
            yield return MenuDrive.Press(KeyCode.Escape);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current, "Esc goes back");

            yield return _d.FocusWith("join");
            yield return MenuDrive.Press(KeyCode.Space);
            Assert.AreEqual(Screen.Join, _d.Menu.Flow.Current, "Space presses Join");
            yield return MenuDrive.Press(KeyCode.Escape);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current);

            yield return _d.FocusWith("quit");
            yield return MenuDrive.Press(KeyCode.KeypadEnter);
            Assert.AreEqual(Screen.Quit, _d.Menu.Flow.Current, "keypad Enter presses Quit (the confirm page, nothing quits)");
            Assert.IsFalse(_d.Menu.Flow.QuitRequested);
            yield return MenuDrive.Press(KeyCode.Escape);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current);
        }

        [UnityTest] public IEnumerator Gamepad_South_Presses_And_East_Goes_Back()
        {
            yield return _d.Load("UiNavPad");
            yield return _d.ToTitle();
            yield return _d.FocusWith("settings");
            yield return MenuDrive.Press(MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Settings, _d.Menu.Flow.Current, "pad A presses Settings");
            yield return _d.FocusWith("access");
            yield return MenuDrive.Press(MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.SettingsAccessibility, _d.Menu.Flow.Current, "pad A opens a subpage");
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Settings, _d.Menu.Flow.Current, "pad B goes back one page");
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current, "pad B again reaches the title");
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current, "Back on the title stays there");
            Assert.IsTrue(_d.Menu.Open);
        }

        [UnityTest] public IEnumerator Mouse_Hover_Focuses_And_Click_Presses_The_Row_Button()
        {
            yield return _d.Load("UiNavMouse");
            yield return _d.ToTitle();
            _d.Hover("quit"); yield return null;
            Assert.AreEqual("quit", _d.Focused, "hover moves the focus"); AssertDrawnFocus("quit");
            _d.Click("settings"); yield return null;
            Assert.AreEqual(Screen.Settings, _d.Menu.Flow.Current, "a click presses the row it is on, not the focused one");
            _d.Click("back"); yield return null;
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current, "clicking Back goes back");
            // the keyboard carries on from where the mouse left the focus
            _d.Hover("join"); yield return null;
            yield return MenuDrive.Press(KeyCode.Return);
            Assert.AreEqual(Screen.Join, _d.Menu.Flow.Current, "Enter presses the row the mouse focused");
        }
    }
}
