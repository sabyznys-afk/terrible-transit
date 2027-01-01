using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    public enum Screen { Title, Garage, Lobby, RouteSelect, Results, Settings, SettingsAudio, SettingsControls, SettingsAccessibility, Quit, ConnectionError, HostLost, Reconnecting, InShift, Join, Levels, Tutorial, Cosmetics, Day, NewGameConfirm, CloudConflict, Upgrades, Company, Fleet, Facilities }

    /// <summary>
    /// Menu architecture (F02). Pure logic: each screen is a UiNavigator with focusables; Confirm on an item navigates, Back pops the stack.
    /// Every interactive element has a target (no dead buttons): Validate() reports any item without behaviour.
    /// All labels are localisation KEYS (no hard-coded text).
    /// </summary>
    public sealed class MenuFlow
    {
        public sealed class Item { public string Id, LabelKey; public Screen? Goto; public Action Do; public bool Back; }
        /// <summary>Screens that are shown by the session (SessionMenuBridge), never by controller navigation from Title.</summary>
        public static bool IsSessionDriven(Screen s) => s == Screen.ConnectionError || s == Screen.HostLost || s == Screen.Reconnecting || s == Screen.InShift || s == Screen.CloudConflict;
        /// <summary>Raised when an item with a session meaning is confirmed (play, ready, start, again, rejoin, endshift). Consumed by SessionMenuBridge.</summary>
        public event Action<string> Command;
        /// <summary>Raised after every screen change (from, to), including Back and forced changes.</summary>
        public event Action<Screen, Screen> ScreenChanged;
        int _shows;
        readonly Dictionary<Screen, List<Item>> _screens = new Dictionary<Screen, List<Item>>(); readonly Stack<Screen> _stack = new Stack<Screen>();
        UiNavigator _nav; public Screen Current { get; private set; }
        public int ReadyToggles { get; private set; } public bool QuitRequested { get; private set; } public string SelectedRoute { get; private set; } = "route.a";
        /// <summary>
        /// The results page of an online shift. Only the host can bring everybody back to the lobby, so a client gets a line that
        /// says so in place of "play again" (first and doing nothing: an Enter pressed by habit must not leave the session).
        /// </summary>
        public static IEnumerable<Item> NetworkResults(IReadOnlyList<Item> defaults, bool host)
        {
            foreach (var item in defaults)
                yield return host || item.Id != "again" ? item : new Item { Id = "waiting", LabelKey = "menu.results.wait_host" };
        }

        public UiNavigator Navigator => _nav; public IReadOnlyList<Item> ItemsOf(Screen s) => _screens[s];

        public MenuFlow()
        {
            Def(Screen.Title, new Item { Id = "play", LabelKey = "menu.title.play", Goto = Screen.Lobby, Do = () => Command?.Invoke("play") }, I("garage", "menu.title.garage", Screen.Garage), I("settings", "menu.title.settings", Screen.Settings), I("join", "menu.title.join", Screen.Join), I("levels", "menu.title.levels", Screen.Levels), I("tutorial", "menu.title.tutorial", Screen.Tutorial), I("cosmetics", "menu.title.cosmetics", Screen.Cosmetics), I("continue", "menu.title.continue", Screen.Day), I("newgame", "menu.title.newgame", Screen.NewGameConfirm), I("quit", "menu.title.quit", Screen.Quit));
            Def(Screen.Levels, Bk("back", "menu.common.back"));
            Def(Screen.Join, A("connect", "menu.join.connect", () => Command?.Invoke("join")), Bk("back", "menu.common.back"));
            Def(Screen.Garage, I("upgrades", "menu.garage.upgrades", Screen.Upgrades), I("company", "menu.garage.company", Screen.Company), Bk("back", "menu.common.back"));
            Def(Screen.Upgrades, Bk("back", "menu.common.back"));
            Def(Screen.Company, I("company-fleet", "menu.head.fleet", Screen.Fleet), I("company-depot", "menu.head.facilities", Screen.Facilities), Bk("back", "menu.common.back")); Def(Screen.Fleet, Bk("back", "menu.common.back")); Def(Screen.Facilities, Bk("back", "menu.common.back"));
            Def(Screen.Lobby, A("ready", "menu.lobby.ready", () => { ReadyToggles++; Command?.Invoke("ready"); }), I("route", "menu.lobby.route", Screen.RouteSelect), I("results", "menu.lobby.finish", Screen.Results), A("start", "menu.lobby.start", () => Command?.Invoke("start")), Bk("leave", "menu.lobby.leave"));
            Def(Screen.RouteSelect, A("route.a", "menu.route.a", () => { SelectedRoute = "route.a"; }, true), A("route.b", "menu.route.b", () => { SelectedRoute = "route.b"; }, true), Bk("back", "menu.common.back"));
            Def(Screen.Results, new Item { Id = "again", LabelKey = "menu.results.again", Goto = Screen.Lobby, Do = () => Command?.Invoke("again") }, I("title", "menu.results.title", Screen.Title));
            Def(Screen.Settings, I("audio", "menu.settings.audio", Screen.SettingsAudio), I("controls", "menu.settings.controls", Screen.SettingsControls), I("access", "menu.settings.accessibility", Screen.SettingsAccessibility), Bk("back", "menu.common.back"));
            Def(Screen.SettingsAudio, Bk("back", "menu.common.back")); Def(Screen.SettingsControls, Bk("back", "menu.common.back")); Def(Screen.SettingsAccessibility, Bk("back", "menu.common.back"));
            Def(Screen.Day, A("start", "menu.day.start", () => Command?.Invoke("startday")), I("levels", "menu.day.levels", Screen.Levels), Bk("back", "menu.common.back"));
            Def(Screen.NewGameConfirm, A("yes", "menu.newgame.yes", () => Command?.Invoke("newgame")), Bk("back", "menu.common.back"));
            Def(Screen.Tutorial, Bk("back", "menu.common.back")); Def(Screen.Cosmetics, Bk("back", "menu.common.back"));
            Def(Screen.Quit, A("quit", "menu.quit.confirm", () => QuitRequested = true), Bk("back", "menu.common.back"));
            Def(Screen.ConnectionError, Bk("ok", "menu.error.ok"));
            Def(Screen.HostLost, A("rejoin", "menu.hostlost.rejoin", () => Command?.Invoke("rejoin")), Bk("leave", "menu.hostlost.leave"));
            Def(Screen.Reconnecting, Bk("leave", "menu.reconnecting.leave"));
            // E07: shown by the game when both copies of the company changed; "later" comes first so that a stray Confirm chooses nothing
            Def(Screen.CloudConflict, Bk("cloud.later", "menu.cloud.later"), A("cloud.local", "menu.cloud.keep_local", () => Command?.Invoke("cloudlocal")), A("cloud.remote", "menu.cloud.keep_remote", () => Command?.Invoke("cloudremote")));
            Def(Screen.InShift, A("end", "menu.shift.end", () => Command?.Invoke("endshift")), Bk("leave", "menu.shift.leave"));
            Show(Screen.Title, false);
        }

        public static Item I(string id, string key, Screen to) => new Item { Id = id, LabelKey = key, Goto = to };
        public static Item A(string id, string key, Action a, bool back = false) => new Item { Id = id, LabelKey = key, Do = a, Back = back };
        public static Item Bk(string id, string key) => new Item { Id = id, LabelKey = key, Back = true };
        void Def(Screen s, params Item[] items) { _screens[s] = new List<Item>(items); }
        /// <summary>A build shapes the graph: replaces what one screen offers. Run Validate() after.</summary>
        public void Define(Screen s, params Item[] items) { Def(s, items); if (s == Current) Show(s, false); }

        void Show(Screen s, bool push)
        {
            var from = Current; _shows++;
            if (push) _stack.Push(Current); Current = s; _nav = new UiNavigator(); var items = _screens[s];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; var f = new Focusable { Id = it.Id, Up = i > 0 ? items[i - 1].Id : items[items.Count - 1].Id, Down = i < items.Count - 1 ? items[i + 1].Id : items[0].Id };
                f.OnConfirm = () => Activate(it); _nav.Add(f);
            }
            if (items.Count > 0) _nav.SetFocus(items[0].Id); _nav.BackRequested += () => GoBack();
            ScreenChanged?.Invoke(from, s);
        }

        void Activate(Item it) { int v = _shows; it.Do?.Invoke(); if (v != _shows) return; if (it.Goto.HasValue) GoTo(it.Goto.Value); else if (it.Back) GoBack(); }
        /// <summary>Forward navigation; going to a screen that is already in the history unwinds to it (no loops in the Back stack).</summary>
        void GoTo(Screen s) { if (s == Current) return; if (new List<Screen>(_stack).Contains(s)) { while (_stack.Count > 0 && _stack.Peek() != s) _stack.Pop(); _stack.Pop(); Show(s, false); } else Show(s, true); }
        /// <summary>Session-driven screen change: history becomes [Title] (or empty for Title), so Back from an error/shift screen lands on Title.</summary>
        public void ShowFromSession(Screen s) { _stack.Clear(); if (s != Screen.Title) _stack.Push(Screen.Title); Show(s, false); }
        public bool GoBack() { if (_stack.Count == 0) return false; var s = _stack.Pop(); Show(s, false); return true; }
        public void Handle(UiAction a) => _nav.Handle(a);

        /// <summary>Every screen must have items, every item behaviour, every non-root screen a Back path, no unresolved neighbours.</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            foreach (var kv in _screens)
            {
                if (kv.Value.Count == 0) issues.Add(kv.Key + ": empty"); bool hasExit = false;
                foreach (var it in kv.Value) { if (string.IsNullOrEmpty(it.LabelKey)) issues.Add(kv.Key + "/" + it.Id + ": no label key"); if (it.Goto == null && it.Do == null && !it.Back) issues.Add(kv.Key + "/" + it.Id + ": dead button"); if (it.Back || it.Goto.HasValue) hasExit = true; }
                if (!hasExit && kv.Key != Screen.Title) issues.Add(kv.Key + ": no way out");
            }
            return issues;
        }
    }
}