using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    public enum Screen { Title, Garage, Lobby, RouteSelect, Results, Settings, SettingsAudio, SettingsControls, SettingsAccessibility, Quit }

    /// <summary>
    /// Menu architecture (F02). Pure logic: each screen is a UiNavigator with focusables; Confirm on an item navigates, Back pops the stack.
    /// Every interactive element has a target (no dead buttons): Validate() reports any item without behaviour.
    /// All labels are localisation KEYS (no hard-coded text).
    /// </summary>
    public sealed class MenuFlow
    {
        public sealed class Item { public string Id, LabelKey; public Screen? Goto; public Action Do; public bool Back; }
        readonly Dictionary<Screen, List<Item>> _screens = new Dictionary<Screen, List<Item>>(); readonly Stack<Screen> _stack = new Stack<Screen>();
        UiNavigator _nav; public Screen Current { get; private set; }
        public int ReadyToggles { get; private set; } public bool QuitRequested { get; private set; } public string SelectedRoute { get; private set; } = "route.a";
        public UiNavigator Navigator => _nav; public IReadOnlyList<Item> ItemsOf(Screen s) => _screens[s];

        public MenuFlow()
        {
            Def(Screen.Title, I("play", "menu.title.play", Screen.Lobby), I("garage", "menu.title.garage", Screen.Garage), I("settings", "menu.title.settings", Screen.Settings), I("quit", "menu.title.quit", Screen.Quit));
            Def(Screen.Garage, Bk("back", "menu.common.back"));
            Def(Screen.Lobby, A("ready", "menu.lobby.ready", () => ReadyToggles++), I("route", "menu.lobby.route", Screen.RouteSelect), I("results", "menu.lobby.finish", Screen.Results), Bk("leave", "menu.lobby.leave"));
            Def(Screen.RouteSelect, A("route.a", "menu.route.a", () => { SelectedRoute = "route.a"; }, true), A("route.b", "menu.route.b", () => { SelectedRoute = "route.b"; }, true), Bk("back", "menu.common.back"));
            Def(Screen.Results, I("again", "menu.results.again", Screen.Lobby), I("title", "menu.results.title", Screen.Title));
            Def(Screen.Settings, I("audio", "menu.settings.audio", Screen.SettingsAudio), I("controls", "menu.settings.controls", Screen.SettingsControls), I("access", "menu.settings.accessibility", Screen.SettingsAccessibility), Bk("back", "menu.common.back"));
            Def(Screen.SettingsAudio, Bk("back", "menu.common.back")); Def(Screen.SettingsControls, Bk("back", "menu.common.back")); Def(Screen.SettingsAccessibility, Bk("back", "menu.common.back"));
            Def(Screen.Quit, A("quit", "menu.quit.confirm", () => QuitRequested = true), Bk("back", "menu.common.back"));
            Show(Screen.Title, false);
        }

        static Item I(string id, string key, Screen to) => new Item { Id = id, LabelKey = key, Goto = to };
        static Item A(string id, string key, Action a, bool back = false) => new Item { Id = id, LabelKey = key, Do = a, Back = back };
        static Item Bk(string id, string key) => new Item { Id = id, LabelKey = key, Back = true };
        void Def(Screen s, params Item[] items) { _screens[s] = new List<Item>(items); }

        void Show(Screen s, bool push)
        {
            if (push) _stack.Push(Current); Current = s; _nav = new UiNavigator(); var items = _screens[s];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; var f = new Focusable { Id = it.Id, Up = i > 0 ? items[i - 1].Id : items[items.Count - 1].Id, Down = i < items.Count - 1 ? items[i + 1].Id : items[0].Id };
                f.OnConfirm = () => Activate(it); _nav.Add(f);
            }
            if (items.Count > 0) _nav.SetFocus(items[0].Id); _nav.BackRequested += () => GoBack();
        }

        void Activate(Item it) { it.Do?.Invoke(); if (it.Goto.HasValue) GoTo(it.Goto.Value); else if (it.Back) GoBack(); }
        /// <summary>Forward navigation; going to a screen that is already in the history unwinds to it (no loops in the Back stack).</summary>
        void GoTo(Screen s) { if (s == Current) return; if (new List<Screen>(_stack).Contains(s)) { while (_stack.Count > 0 && _stack.Peek() != s) _stack.Pop(); _stack.Pop(); Show(s, false); } else Show(s, true); }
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