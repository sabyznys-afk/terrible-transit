using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using UnityEngine;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>
    /// F02: the real menu's flows completed with controller-style keys only (GameKeys seam: arrows, Enter, pad A/B/Start).
    /// Not driven by keys (said honestly): ending the shift (in play the route ends it). The
    /// Host button is pressed with its address set to loopback; the shift end is the session's own event (the pause menu has no
    /// end-shift button). Every other step, including Lobby, Results and back, is a key press.
    /// </summary>
    public class UiFlowPlayModeTests
    {
        readonly MenuDrive _d = new MenuDrive();

        [UnityTearDown] public IEnumerator TearDown() { yield return _d.Unload(); }

        [UnityTest] public IEnumerator Solo_Shift_Pause_Settings_And_Every_Subpage_By_Pad_And_Back_To_Title()
        {
            yield return _d.Load("UiFlowSolo");
            var menu = _d.Menu; var flow = menu.Flow;
            yield return _d.ToTitle();

            yield return _d.Pick("solo", MenuDrive.PadSubmit); yield return null;
            Assert.AreEqual(Screen.InShift, flow.Current);
            Assert.IsFalse(menu.Open, "solo starts the shift with the menu closed");

            yield return MenuDrive.Press(MenuDrive.PadStart);
            Assert.IsTrue(menu.Open, "pad Start pauses"); Assert.AreEqual(Screen.InShift, flow.Current);

            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Settings, flow.Current);

            yield return _d.Pick("audio", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.SettingsAudio, flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Settings, flow.Current);

            yield return _d.Pick("controls", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.SettingsControls, flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Settings, flow.Current);

            yield return _d.Pick("access", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.SettingsAccessibility, flow.Current);
            bool third = _d.Game.Settings.ThirdPerson;
            yield return _d.Pick("cameramode", MenuDrive.PadSubmit);
            Assert.AreEqual(!third, _d.Game.Settings.ThirdPerson, "the camera mode row toggles the setting");
            Assert.AreEqual(Screen.SettingsAccessibility, flow.Current, "a setting row stays on its page");
            yield return MenuDrive.Press(MenuDrive.PadSubmit);
            Assert.AreEqual(third, _d.Game.Settings.ThirdPerson, "and toggles it back");
            yield return _d.Pick("back", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Settings, flow.Current, "the Back row goes back");

            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.InShift, flow.Current, "back out of settings lands on the pause menu");
            Assert.IsTrue(menu.Open);

            yield return _d.Pick("resume", MenuDrive.PadSubmit);
            Assert.IsFalse(menu.Open, "Resume closes the menu");
            yield return MenuDrive.Press(KeyCode.Escape);
            Assert.IsTrue(menu.Open, "Esc pauses again");

            yield return _d.Pick("leave", MenuDrive.PadSubmit); yield return null;
            Assert.AreEqual(Screen.Title, flow.Current, "Leave reaches the title");
            Assert.IsTrue(menu.Open);
        }

        [UnityTest] public IEnumerator Title_Join_And_Quit_Pages_Open_And_Close_By_Keys()
        {
            yield return _d.Load("UiFlowTitle");
            var flow = _d.Menu.Flow;
            yield return _d.ToTitle();
            yield return _d.Pick("join", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Join, flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Title, flow.Current);
            yield return _d.Pick("quit", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Quit, flow.Current);
            yield return _d.Pick("back", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Title, flow.Current);
            Assert.IsFalse(flow.QuitRequested);
        }

        [UnityTest] public IEnumerator Host_Lobby_Role_Start_Shift_Results_Again_And_Leave_By_Keys()
        {
            yield return _d.Load("UiFlowLobby");
            var game = _d.Game; var menu = _d.Menu; var flow = menu.Flow;
            yield return _d.ToTitle();
            menu.HostAddress = IPAddress.Loopback; menu.HostPort = 47851;          // the button itself, on loopback
            yield return _d.Pick("host", MenuDrive.PadSubmit);
            yield return MenuDrive.Until(() => flow.Current == Screen.Lobby, "the host reaches the lobby");
            yield return null; yield return null;

            var station = ShiftHud.Order[0];
            yield return _d.Pick("station." + (int)station, MenuDrive.PadSubmit);
            yield return MenuDrive.Until(() => game.Net.Lobby.Of(game.Net.Session.LocalPlayer) == station, "the station is chosen");

            yield return _d.Pick("start", MenuDrive.PadSubmit);
            yield return MenuDrive.Until(() => game.Link != null && !menu.Open, "the shift begins and the menu closes");

            yield return MenuDrive.Press(MenuDrive.PadStart);
            Assert.IsTrue(menu.Open, "pad Start opens the menu over a network shift"); Assert.AreEqual(Screen.InShift, flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.IsFalse(menu.Open, "pad B resumes, it never leaves");

            Assert.IsTrue(game.Net.Session.EndShift().IsOk, "the shift ends (session event, not a menu button)");
            yield return MenuDrive.Until(() => flow.Current == Screen.Results && menu.Open, "the results page shows");

            yield return _d.Pick("again", MenuDrive.PadSubmit);
            yield return MenuDrive.Until(() => flow.Current == Screen.Lobby && game.Net.Session.State == SessionState.Lobby, "Again returns to the lobby");
            yield return null; yield return null;

            yield return _d.Pick("leave", MenuDrive.PadSubmit);
            yield return MenuDrive.Until(() => flow.Current == Screen.Title && game.Net.Session == null, "Leave reaches the title and ends the session");
        }

        /// <summary>Every screen id the real menu can show is a node of its MenuFlow graph, with items, no dead buttons and a way out.</summary>
        [UnityTest] public IEnumerator Every_Real_Screen_Is_A_MenuFlow_Node()
        {
            yield return _d.Load("UiFlowGraph");
            var game = _d.Game; var flow = _d.Menu.Flow;
            // the lobby page is shaped only in a session, so open one to see the whole graph the game uses
            Assert.IsTrue(game.Net.Host(IPAddress.Loopback, 47852, "Anna"));
            yield return MenuDrive.Until(() => flow.Current == Screen.Lobby, "the host reaches the lobby");

            foreach (Screen s in Enum.GetValues(typeof(Screen)))
            {
                IReadOnlyList<MenuFlow.Item> items = null;
                Assert.DoesNotThrow(() => items = flow.ItemsOf(s), s + " is a MenuFlow node");
                Assert.Greater(items.Count, 0, s + " has items");
                foreach (var it in items)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(it.Id), s + " item without id");
                    if (it.Goto.HasValue) Assert.DoesNotThrow(() => flow.ItemsOf(it.Goto.Value), s + "/" + it.Id + " leads to a defined screen");
                }
                Assert.AreEqual(items.Count, items.Select(i => i.Id).Distinct().Count(), s + " has unique item ids");
            }
            CollectionAssert.IsEmpty(flow.Validate(), "the real menu graph validates");

            // the pages a player reaches from the title by buttons alone
            var reach = new HashSet<Screen> { Screen.Title }; var todo = new Queue<Screen>(reach);
            while (todo.Count > 0) foreach (var it in flow.ItemsOf(todo.Dequeue())) if (it.Goto.HasValue && reach.Add(it.Goto.Value)) todo.Enqueue(it.Goto.Value);
            foreach (var s in new[] { Screen.Join, Screen.Settings, Screen.SettingsAudio, Screen.SettingsControls, Screen.SettingsAccessibility, Screen.Quit })
                Assert.IsTrue(reach.Contains(s), s + " is reachable from the title");
            Assert.IsTrue(flow.ItemsOf(Screen.SettingsAccessibility).Any(i => i.Id == "cameramode"), "the camera mode setting is on the accessibility page");
            game.Net.Leave();
        }
    }
}
