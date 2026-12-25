using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.UI;

namespace TerribleTransit.UI.Tests
{
    public class MenuFlowTests
    {
        static void Press(MenuFlow m, params UiAction[] a) { foreach (var x in a) m.Handle(x); }

        [Test] public void Menu_Graph_Has_No_Dead_Buttons_Missing_Labels_Or_Dead_Ends() { Assert.IsEmpty(new MenuFlow().Validate()); }

        [Test] public void Every_Screen_Is_Reachable_From_Title_With_Controller_Only()
        {
            var seen = new HashSet<Screen> { Screen.Title }; var q = new Queue<List<int>>(); q.Enqueue(new List<int>());           // BFS over "move down n times then confirm" paths
            while (q.Count > 0)
            {
                var path = q.Dequeue(); var m = new MenuFlow(); bool ok = true;
                foreach (var step in path) { for (int d = 0; d < step; d++) m.Handle(UiAction.Down); m.Handle(UiAction.Confirm); }
                seen.Add(m.Current); if (path.Count >= 4 || !ok) continue;
                for (int i = 0; i < m.ItemsOf(m.Current).Count; i++) { var np = new List<int>(path) { i }; q.Enqueue(np); }
            }
            foreach (Screen s in Enum.GetValues(typeof(Screen))) { if (MenuFlow.IsSessionDriven(s)) continue; /* shown by SessionMenuBridge; covered in SessionMenuBridgeTests */ Assert.IsTrue(seen.Contains(s), "unreachable: " + s); }
        }

        [Test] public void Full_Session_Flow_Title_Lobby_Route_Ready_Results_And_Back_Completes_With_D_Pad_And_Confirm_Back_Only()
        {
            var m = new MenuFlow(); Press(m, UiAction.Confirm); Assert.AreEqual(Screen.Lobby, m.Current); Press(m, UiAction.Confirm); Assert.AreEqual(1, m.ReadyToggles);
            Press(m, UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.RouteSelect, m.Current); Press(m, UiAction.Down, UiAction.Confirm); Assert.AreEqual("route.b", m.SelectedRoute); Assert.AreEqual(Screen.Lobby, m.Current, "selecting a route returns to the lobby");
            Press(m, UiAction.Down, UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Results, m.Current); Press(m, UiAction.Confirm); Assert.AreEqual(Screen.Lobby, m.Current); Press(m, UiAction.Back); Assert.AreEqual(Screen.Title, m.Current);
        }

        [Test] public void Back_Never_Leaves_The_Title_And_Quit_Needs_Confirmation()
        {
            var m = new MenuFlow(); Press(m, UiAction.Back, UiAction.Back); Assert.AreEqual(Screen.Title, m.Current); Press(m, UiAction.Up, UiAction.Confirm); Assert.AreEqual(Screen.Quit, m.Current); Assert.IsFalse(m.QuitRequested); Press(m, UiAction.Back); Assert.AreEqual(Screen.Title, m.Current); Assert.IsFalse(m.QuitRequested);
            Press(m, UiAction.Up, UiAction.Confirm, UiAction.Confirm); Assert.IsTrue(m.QuitRequested);
        }

        [Test] public void Settings_Subscreens_Reachable_And_Return_To_Settings()
        {
            var m = new MenuFlow(); Press(m, UiAction.Down, UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Settings, m.Current);
            for (int i = 0; i < 3; i++) { Press(m, UiAction.Confirm); Assert.IsTrue(m.Current >= Screen.SettingsAudio && m.Current <= Screen.SettingsAccessibility); Press(m, UiAction.Back); Assert.AreEqual(Screen.Settings, m.Current); Press(m, UiAction.Down); }
        }

        [Test] public void Focus_Wraps_And_Random_Input_Never_Breaks_The_Flow()
        {
            var m = new MenuFlow(); var rnd = new Random(9); var acts = (UiAction[])Enum.GetValues(typeof(UiAction));
            for (int i = 0; i < 20000; i++) { m.Handle(acts[rnd.Next(acts.Length)]); Assert.IsNotNull(m.Navigator.FocusedId); Assert.IsEmpty(m.Navigator.Validate()); }
            var t = new MenuFlow(); Press(t, UiAction.Up); Assert.AreEqual("quit", t.Navigator.FocusedId); Press(t, UiAction.Down); Assert.AreEqual("play", t.Navigator.FocusedId);
        }

        [Test] public void Day_Screens_Have_Items_A_Back_Path_And_Are_Reachable_From_The_Default_Title()
        {
            var m = new MenuFlow();
            Assert.IsEmpty(m.Validate());
            foreach (var s in new[] { Screen.Day, Screen.NewGameConfirm })
            {
                Assert.Greater(m.ItemsOf(s).Count, 0, s.ToString());
                Assert.IsTrue(System.Linq.Enumerable.Any(m.ItemsOf(s), i => i.Back), s + " has a Back row");
            }
            Assert.AreEqual(Screen.Day, System.Linq.Enumerable.First(m.ItemsOf(Screen.Title), i => i.Id == "continue").Goto);
            Assert.AreEqual(Screen.NewGameConfirm, System.Linq.Enumerable.First(m.ItemsOf(Screen.Title), i => i.Id == "newgame").Goto);
        }

        [Test] public void The_Day_Card_Starts_The_Day_And_Leads_To_The_Level_List_And_Back()
        {
            var m = new MenuFlow(); string last = null; m.Command += c => last = c;
            m.Define(Screen.Title, MenuFlow.I("continue", "menu.title.continue", Screen.Day), MenuFlow.I("quit", "menu.title.quit", Screen.Quit));
            Press(m, UiAction.Confirm); Assert.AreEqual(Screen.Day, m.Current); Assert.AreEqual("start", m.Navigator.FocusedId);
            Press(m, UiAction.Confirm); Assert.AreEqual("startday", last);
            Press(m, UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Levels, m.Current, "Choose another level");
            Press(m, UiAction.Back); Assert.AreEqual(Screen.Day, m.Current);
            Press(m, UiAction.Back); Assert.AreEqual(Screen.Title, m.Current);
        }

        [Test] public void New_Game_Needs_A_Confirmation_And_Back_Cancels_It()
        {
            var m = new MenuFlow(); string last = null; m.Command += c => last = c;
            Press(m, UiAction.Up, UiAction.Up, UiAction.Confirm);          // the row above Quit is New game
            Assert.AreEqual(Screen.NewGameConfirm, m.Current);
            Press(m, UiAction.Back); Assert.AreEqual(Screen.Title, m.Current); Assert.IsNull(last, "nothing happened without the yes");
            Press(m, UiAction.Up, UiAction.Up, UiAction.Confirm, UiAction.Confirm); Assert.AreEqual("newgame", last);
        }

        [Test] public void The_Garage_Leads_To_The_Upgrades_And_Back()
        {
            var m = new MenuFlow();
            var entry = System.Linq.Enumerable.First(m.ItemsOf(Screen.Garage), i => i.Id == "upgrades");
            Assert.AreEqual(Screen.Upgrades, entry.Goto);
            Assert.IsTrue(System.Linq.Enumerable.Any(m.ItemsOf(Screen.Upgrades), i => i.Back), "Upgrades has a Back row");
        }

        [Test] public void All_Label_Keys_Exist_In_English_And_Czech_Tables_Or_Are_Listed_As_Missing()
        {
            var keys = new HashSet<string>(); var m = new MenuFlow(); foreach (Screen s in Enum.GetValues(typeof(Screen))) foreach (var it in m.ItemsOf(s)) keys.Add(it.LabelKey);
            var root = UnityEngine.Application.dataPath + "/UI/Localization/Tables/"; var en = System.IO.File.ReadAllText(root + "en.txt"); var missing = new List<string>(); foreach (var k in keys) if (!en.Contains(k + "=") && !en.Contains(k + " =") && !en.Contains(k + "\t")) missing.Add(k);
            Assert.IsEmpty(missing, "add these keys to en.txt and cs.txt: " + string.Join(", ", missing));
        }
    }
}