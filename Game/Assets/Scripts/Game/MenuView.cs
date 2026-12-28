using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// F09 the drawing half of the menu: the canvas, the rows (one per <see cref="MenuFlow"/> item, direct children of
    /// <c>Shade/Panel</c>), the heading, the information text and the name and address fields. Where they go on a given screen is
    /// decided by that screen's <see cref="MenuPage"/> (MenuPages*.cs). Coordinates are reference units from the top left corner
    /// of the canvas, y downwards.
    /// </summary>
    public sealed partial class MenuController
    {
        RectTransform _panel, _decor; Image _shade; Text _heading, _body, _nameLabel, _addressLabel; InputField _name, _address;
        readonly List<Row> _rows = new List<Row>();
        readonly List<GameObject> _owned = new List<GameObject>();
        readonly Dictionary<Type, MenuPage> _pages = new Dictionary<Type, MenuPage>();
        MenuPage _page; Screen _builtScreen; Vector2 _builtSize; string _builtSignature;
        List<MenuFlow.Item> _builtItems;
        string _renderedFocus;
        Vector2 _canvasSize;

        sealed class Row
        {
            public MenuFlow.Item Item; public GameObject Go; public RectTransform Rect; public Image Back; public Text Label;
            /// <summary>The row's colour and text colour while it is not focused (focused rows are amber with ink text).</summary>
            public uint Rest = UiPalette.InkRaised, Ink = UiPalette.Cream;
            /// <summary>Repaint the row's own decorations.</summary>
            public Action<bool> Paint;
        }

        // ------------------------------------------------------------ building the canvas
        void Build()
        {
            var go = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 10;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

            var shade = UiKit.Stretch(UiKit.Node((RectTransform)go.transform, "Shade", UiKit.Centre, Vector2.zero, Vector2.zero));
            _shade = shade.gameObject.AddComponent<Image>(); _shade.raycastTarget = false;
            _panel = UiKit.Stretch(UiKit.Node(shade, "Panel", UiKit.Centre, Vector2.zero, Vector2.zero));
            _panel.gameObject.AddComponent<CanvasGroup>();
            _decor = UiKit.Stretch(UiKit.Node(_panel, "Decor", UiKit.Centre, Vector2.zero, Vector2.zero));

            _heading = UiKit.Text(_panel, UiKit.TopLeft, Vector2.zero, new Vector2(400f, 56f), UiFace.SignHeavy, 44, UiPalette.Cream, TextAnchor.MiddleLeft, true, "Heading");
            _body = UiKit.Text(_panel, UiKit.TopLeft, Vector2.zero, new Vector2(400f, 400f), UiFace.Regular, UiTypeScale.Body, UiPalette.Cream, TextAnchor.UpperLeft, true, "Body");
            _nameLabel = UiKit.Text(_panel, UiKit.TopLeft, Vector2.zero, new Vector2(370f, 24f), UiFace.Bold, UiTypeScale.Label, UiPalette.Muted, TextAnchor.LowerLeft, true, "NameLabel");
            _name = Field(_panel, "NameField", 12);
            _addressLabel = UiKit.Text(_panel, UiKit.TopLeft, Vector2.zero, new Vector2(370f, 24f), UiFace.Bold, UiTypeScale.Label, UiPalette.Muted, TextAnchor.LowerLeft, true, "AddressLabel");
            _address = Field(_panel, "AddressField", 15);
            _name.text = _game.Settings.PlayerName; _address.text = _game.Settings.HostAddress;
            _name.onEndEdit.AddListener(v => { _game.Settings.PlayerName = v; _game.Settings.Save(); });
        }

        static InputField Field(RectTransform parent, string name, int limit)
        {
            var rt = UiKit.Box(parent, name, UiKit.TopLeft, Vector2.zero, new Vector2(370f, 44f), UiPalette.Cream, UiMetrics.RadiusMedium);
            var image = rt.GetComponent<Image>(); image.raycastTarget = true;
            var text = UiKit.Text(rt, UiKit.TopLeft, new Vector2(14f, -7f), new Vector2(342f, 30f), UiFace.Bold, 20, UiPalette.Ink, TextAnchor.MiddleLeft, false);
            var field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = image; field.textComponent = text; field.characterLimit = limit;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }

        // ------------------------------------------------------------ drawing
        MenuPage Page<T>() where T : MenuPage, new()
        {
            if (!_pages.TryGetValue(typeof(T), out var page)) _pages[typeof(T)] = page = new T { M = this };
            return page;
        }

        MenuPage PageFor(Screen at)
        {
            switch (at)
            {
                case Screen.Title: return Page<TitlePage>();
                case Screen.Lobby: return Page<LobbyPage>();
                case Screen.Join: return Page<JoinPage>();
                case Screen.Day: return Page<DayPage>();
                case Screen.NewGameConfirm: return Page<NewGamePage>();
                case Screen.Levels: return Page<LevelsPage>();
                case Screen.Results: return Page<ResultsPage>();
                case Screen.InShift: return Page<PausePage>();
                case Screen.ConnectionError: case Screen.HostLost: case Screen.Reconnecting: return Page<ErrorPage>();
                case Screen.Quit: return Page<QuitPage>();
                case Screen.CloudConflict: return Page<CloudPage>();
                case Screen.Garage: return Page<GaragePage>();
                case Screen.Upgrades: return Page<UpgradesPage>();
                case Screen.RouteSelect: return Page<RoutePage>();
                case Screen.Settings: case Screen.SettingsAudio: case Screen.SettingsControls: case Screen.SettingsAccessibility: return Page<SettingsPage>();
                case Screen.Tutorial: return Page<TutorialPage>();
                case Screen.Cosmetics: return Page<CosmeticsPage>();
                default: return Page<DefaultPage>();
            }
        }

        void Render()
        {
            _dirty = false;
            bool open = Open;
            if (Canvas.enabled != open) { Canvas.enabled = open; if (!open) LeavePage(); }
            bool covering = _game.InDepot || open && !Paused && Flow.Current != Screen.InShift;       // full-screen menus hide the shift HUD
            _game.ShiftHud.Canvas.enabled = !covering; _game.Hud.Canvas.enabled = !covering;
            if (!open) return;

            var at = Flow.Current;
            var items = Flow.ItemsOf(at);
            var page = PageFor(at);
            var size = ((RectTransform)Canvas.transform).rect.size;
            string signature = _loc.Language + "|" + ColorVisionPalette.Mode + "|" + page.Signature();
            bool changed = page != _page || at != _builtScreen || _builtItems == null || !_builtItems.SequenceEqual(items);
            if (changed || (size - _builtSize).sqrMagnitude > 1f || signature != _builtSignature)
            {
                bool arriving = page != _page || at != _builtScreen;
                if (_page != null && _page != page) _page.Leave();
                _page = page; _builtScreen = at; _builtSize = size; _builtSignature = signature; _builtItems = items.ToList(); _canvasSize = size;
                Rebuild(items);
                if (arriving) UiMotion.Appear(_panel, Vector2.zero, UiMetrics.MotionFast);
            }
            _renderedFocus = Flow.Navigator.FocusedId;
            Set(_heading, at == Screen.Day ? string.Format(T("menu.head.day"), _game.Day) : T(HeadingKey(at)));
            Set(_body, BodyText(at));
            Set(_nameLabel, T("menu.join.name")); Set(_addressLabel, T("net.address"));
            foreach (var r in _rows) Set(r.Label, Caption(r.Item));
            _page.Refresh();
            foreach (var r in _rows)
            {
                bool focused = _renderedFocus == r.Item.Id;
                r.Back.color = UiKit.Tok(focused ? UiStyle.ButtonFocus : r.Rest);
                r.Label.color = UiKit.Tok(focused ? UiPalette.Ink : r.Ink);
                r.Paint?.Invoke(focused);
            }
            UiKit.FitWrapped(Canvas.transform, _fitting);
        }

        readonly List<Text> _fitting = new List<Text>();

        void LeavePage()
        {
            if (_page != null) _page.Leave();
            _page = null; _builtItems = null;
        }

        static void Discard(GameObject go)
        {
            go.SetActive(false); go.name = "_gone"; Destroy(go);       // Destroy waits for the end of the frame: Find must not see it
        }

        void Rebuild(IReadOnlyList<MenuFlow.Item> items)
        {
            foreach (var r in _rows) Discard(r.Go);
            foreach (var o in _owned) if (o != null) Discard(o);
            for (int i = _decor.childCount - 1; i >= 0; i--) Discard(_decor.GetChild(i).gameObject);
            _rows.Clear(); _owned.Clear();
            foreach (var g in new Component[] { _heading, _body, _nameLabel, _name, _addressLabel, _address }) g.gameObject.SetActive(false);
            _shade.color = UiKit.Tok(UiKit.Alpha(UiPalette.InkSunken, 0.84f));
            _page.Build(items);
            foreach (var g in new Component[] { _heading, _body, _nameLabel, _name, _addressLabel, _address }) g.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------ what pages are built from
        RectTransform AtRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = UiKit.TopLeft; rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        void Show(Text text, float x, float y, float w, float h) { text.gameObject.SetActive(true); AtRect(text.rectTransform, x, y, w, h); }

        void ShowField(InputField field, Text label, float x, float y, float w)
        {
            Show(label, x, y, w, 24f);
            field.gameObject.SetActive(true); AtRect((RectTransform)field.transform, x, y + 28f, w, 44f);
            AtRect(field.textComponent.rectTransform, 14f, 7f, w - 28f, 30f);
        }

        /// <summary>A row for one menu item: the thing that can be focused, hovered and pressed. Its root Image shows the focus.</summary>
        Row AddRow(MenuFlow.Item item, float x, float y, float w, float h, int font = 18, float indent = 16f, bool raised = true, UiFace face = UiFace.Bold)
        {
            var rt = UiKit.Box(_panel, item.Id, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h), UiPalette.InkRaised, UiMetrics.RadiusMedium);
            var row = new Row { Item = item, Go = rt.gameObject, Rect = rt, Back = rt.GetComponent<Image>() };
            row.Back.raycastTarget = true;
            if (raised) { var lip = rt.gameObject.AddComponent<Shadow>(); lip.effectColor = UiKit.Tok(UiPalette.InkSunken); lip.effectDistance = new Vector2(0f, -3f); lip.useGraphicAlpha = true; }
            row.Label = UiKit.Text(rt, UiKit.TopLeft, new Vector2(indent, 0f), new Vector2(w - indent - 10f, h), face, font, UiPalette.Cream, TextAnchor.MiddleLeft, true, "text");
            var button = row.Go.AddComponent<Button>(); button.targetGraphic = row.Back; button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                EventSystem.current?.SetSelectedGameObject(null);        // otherwise Enter would press it a second time
                if (Flow.Navigator.SetFocus(item.Id).IsOk) Handle(UiAction.Confirm);
            });
            var hover = row.Go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { Flow.Navigator.SetFocus(item.Id); _dirty = true; });
            hover.triggers.Add(enter);
            _rows.Add(row);
            return row;
        }

        static readonly string[] VolumeKeys = { "master", "music", "effects", "ambience", "interface", "voice" };

        static bool IsLevelButton(MenuFlow.Item item) => item.Id.StartsWith("level.") && item.Id.Length > 6 && char.IsDigit(item.Id[6]);

        static int StationOfItem(MenuFlow.Item item) => item.Id.StartsWith("station.") ? int.Parse(item.Id.Substring(8)) : -1;

        // ------------------------------------------------------------ pages
        /// <summary>The layout of one screen. One instance per kind lives as long as the menu.</summary>
        abstract class MenuPage
        {
            public MenuController M;
            protected DemoGame Game => M._game;
            protected float W => M._canvasSize.x;
            protected float H => M._canvasSize.y;
            protected RectTransform Decor => M._decor;
            protected string T(string key) => M.T(key);
            protected bool Short => H < 640f;

            /// <summary>Make the decorations (under <see cref="Decor"/>) and one row per item; place the heading, text and fields.</summary>
            public abstract void Build(IReadOnlyList<MenuFlow.Item> items);
            /// <summary>Called after the texts are set, about ten times a second and after every focus change.</summary>
            public virtual void Refresh() { }
            /// <summary>Left or right on a row. True when the page used it.</summary>
            public virtual bool Adjust(int direction) => false;
            /// <summary>The page is no longer shown: stop anything that runs.</summary>
            public virtual void Leave() { }
            /// <summary>A change of this string rebuilds the page.</summary>
            public virtual string Signature() => "";

            protected RectTransform At(RectTransform parent, string name, float x, float y, float w, float h, uint colour, int radius = UiMetrics.RadiusMedium)
                => UiKit.Box(parent, name, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h), colour, radius);

            protected RectTransform Card(string name, float x, float y, float w, float h, float alpha = 0.94f)
                => UiKit.Panel(Decor, name, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h), alpha);

            protected Text Words(RectTransform parent, float x, float y, float w, float h, UiFace face, int font, uint colour, TextAnchor align = TextAnchor.UpperLeft, string name = "words")
                => UiKit.Text(parent, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h), face, font, colour, align, true, name);

            /// <summary>A decoration that must be a direct child of the panel (it is removed with the page).</summary>
            protected RectTransform Own(RectTransform rt) { M._owned.Add(rt.gameObject); return rt; }

            /// <summary>
            /// The standard frame: a destination board with the page's icon and heading, and the key hints below.
            /// Returns the area between them.
            /// </summary>
            protected Rect Frame(UiIcon icon, float contentWidth = 1080f, float contentHeight = 720f)
            {
                float margin = Short ? 16f : 32f;
                float w = Mathf.Min(contentWidth, W - margin * 2f), h = Mathf.Min(contentHeight, H - margin * 2f);
                float x = Mathf.Round((W - w) / 2f), y = Mathf.Round((H - h) / 2f);
                float board = Short ? 56f : 72f, hints = 28f, gap = Short ? 12f : 16f;
                var sign = At(Decor, "Board", x, y, w, board, UiPalette.Teal, UiMetrics.RadiusLarge);
                UiKit.Shadow(sign);
                UiKit.Box(sign, "Stripe", UiKit.BottomLeft, new Vector2(UiMetrics.RadiusLarge, 0f), new Vector2(w - UiMetrics.RadiusLarge * 2f, 4f), UiPalette.Amber, 2);
                float disc = board - 24f;
                var bullet = UiKit.Disc(sign, UiKit.Left, new Vector2(12f, 1f), disc, UiPalette.Cream, "Bullet");
                UiKit.Icon(bullet.rectTransform, UiKit.Centre, Vector2.zero, disc * 0.68f, icon, UiPalette.TealDeep);
                M.Show(M._heading, x + disc + 28f, y + 4f, w - disc - 44f, board - 8f);
                Hints(x, y + h - hints, w);
                return new Rect(x, y + board + gap, w, h - board - gap * 2f - hints);
            }

            /// <summary>The keys that work here, as key caps: move, choose, back.</summary>
            protected void Hints(float x, float y, float width)
            {
                var bar = UiKit.Node(Decor, "Hints", UiKit.TopLeft, new Vector2(x, -y), new Vector2(width, 28f));
                bool pad = Input.GetJoystickNames().Any(n => !string.IsNullOrEmpty(n));
                float left = 0f;
                var up = UiKit.KeyCap(bar, UiKit.TopLeft, new Vector2(left, -1f), "", 26f, "up"); UiKit.Icon(up, UiKit.Centre, Vector2.zero, 16f, UiIcon.Up, UiPalette.Ink); left += 30f;
                var down = UiKit.KeyCap(bar, UiKit.TopLeft, new Vector2(left, -1f), "", 26f, "down"); UiKit.Icon(down, UiKit.Centre, Vector2.zero, 16f, UiIcon.Down, UiPalette.Ink); left += 34f;
                left = Hint(bar, left, null, T("menu.hint.move"));
                left = Hint(bar, left, pad ? "A" : "Enter", T("menu.hint.select"));
                if (Game.Menu.Flow.ItemsOf(Game.Menu.Flow.Current).Any(i => i.Back || i.Id == "resume" || i.Id == "crew.back")) Hint(bar, left, pad ? "B" : "Esc", T("menu.common.back"));
            }

            float Hint(RectTransform bar, float left, string key, string label)
            {
                if (key != null) left += UiKit.KeyCap(bar, UiKit.TopLeft, new Vector2(left, -1f), key).sizeDelta.x + 8f;
                var t = Words(bar, left, 3f, 260f, 22f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.MiddleLeft);
                t.text = label;
                float w = UiKit.Width(t);
                t.rectTransform.sizeDelta = new Vector2(w + 2f, 22f);
                return left + w + 24f;
            }

            /// <summary>
            /// Rows one under another in a column; when they do not all fit, the list follows the focus (rows out of view are
            /// switched off). Returns a function that does the following; call it from Refresh.
            /// </summary>
            protected Action Column(IReadOnlyList<MenuFlow.Item> items, float x, float y, float w, float height, float most = 52f, float least = 38f, Action<Row, int> decorate = null)
            {
                int count = items.Count;
                float step = Mathf.Clamp(count > 0 ? height / count : most, least, most);
                int visible = Mathf.Max(1, Mathf.FloorToInt((height + 6f) / step));
                var rows = new List<Row>(count);
                float cell = step - (step >= 46f ? 8f : 6f);
                for (int i = 0; i < count; i++)
                {
                    var row = M.AddRow(items[i], x, y + i * step, w, cell, cell >= 38f ? UiTypeScale.Body : UiTypeScale.Label);
                    rows.Add(row);
                    decorate?.Invoke(row, i);
                }
                if (count <= visible) return () => { };
                float at = 0f;
                var track = At(Decor, "Track", x + w + 8f, y, 6f, visible * step - 6f, UiPalette.InkSunken, 2);
                var thumb = UiKit.Box(track, "Thumb", UiKit.TopLeft, Vector2.zero, new Vector2(6f, Mathf.Max(24f, (visible * step - 6f) * visible / count)), UiPalette.Muted, 2);
                Action follow = () =>
                {
                    int focus = rows.FindIndex(r => r.Item.Id == M.Flow.Navigator.FocusedId);
                    int first = Mathf.RoundToInt(at);
                    if (focus >= 0) first = Mathf.Clamp(first, focus - visible + 1, focus);
                    first = Mathf.Clamp(first, 0, count - visible);
                    at = first;
                    thumb.anchoredPosition = new Vector2(0f, -(track.sizeDelta.y - thumb.sizeDelta.y) * first / (count - visible));
                    for (int i = 0; i < count; i++)
                    {
                        bool shown = i >= first && i < first + visible;
                        if (rows[i].Go.activeSelf != shown) rows[i].Go.SetActive(shown);
                        if (shown) rows[i].Rect.anchoredPosition = new Vector2(x, -y - (i - first) * step);
                    }
                };
                follow();
                return follow;
            }
        }

        /// <summary>The ordinary page: choices on the left, an information card on the right. Also the on-screen keyboards.</summary>
        class DefaultPage : MenuPage
        {
            protected virtual UiIcon Icon => UiIcon.Info;
            protected virtual float ContentWidth => 1080f;
            protected virtual float ContentHeight => 720f;
            protected virtual float ListWidth => 420f;
            Action _follow;
            RectTransform _info, _infoShadow;
            float _infoTop, _infoMost;
            string _fitted;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(Icon, ContentWidth, ContentHeight);
                var screen = M.Flow.Current;
                bool names = items.Count > 0 && items[0].Id == "char.A";
                bool keypad = items.Any(i => i.Id == "digit.0");
                float listWidth = Mathf.Min(names ? 480f : ListWidth, area.width * 0.55f);
                if (names) { _follow = null; NameKeys(items, area, listWidth); }
                else if (keypad) { _follow = null; Keypad(items, area, listWidth); }
                else _follow = Column(items, area.x, area.y, listWidth - 14f, area.height);

                float left = area.x + listWidth + 24f, width = area.xMax - left;
                _info = Card("Info", left, area.y, width, area.height);
                _infoShadow = (RectTransform)Decor.Find("InfoShadow");
                _infoMost = area.height; _fitted = null;
                float top = area.y + 20f;
                if (screen == Screen.Join || screen == Screen.Settings) { M.ShowField(M._name, M._nameLabel, left + 20f, top, Mathf.Min(370f, width - 40f)); top += 88f; }
                if (screen == Screen.Join) { M.ShowField(M._address, M._addressLabel, left + 20f, top, Mathf.Min(370f, width - 40f)); top += 88f; }
                M.Show(M._body, left + 20f, top, width - 40f, area.yMax - top - 16f);
                _infoTop = top - area.y;
            }

            void NameKeys(IReadOnlyList<MenuFlow.Item> items, Rect area, float width)
            {
                const int columns = 8;
                int count = MenuController.NameCharacters.Length, rows = (count + columns - 1) / columns, rest = items.Count - count;
                float cell = Mathf.Floor(Mathf.Min(width / columns, (area.height - rest * 40f - 8f) / rows));
                for (int i = 0; i < items.Count; i++)
                {
                    bool letter = i < count;
                    var row = letter ? M.AddRow(items[i], area.x + i % columns * cell, area.y + i / columns * cell, cell - 6f, cell - 6f, UiTypeScale.Body, 0f)
                        : M.AddRow(items[i], area.x, area.y + rows * cell + 6f + (i - count) * 40f, columns * cell - 6f, 34f, UiTypeScale.Label);
                    if (letter) row.Label.alignment = TextAnchor.MiddleCenter;
                }
            }

            // 1-9 as on a phone, 0 and the dot below; done, delete and back are full rows
            void Keypad(IReadOnlyList<MenuFlow.Item> items, Rect area, float width)
            {
                float key = Mathf.Floor(Mathf.Min(96f, (area.height - 3 * 46f) / 4f));
                float gridTop = area.y + 46f, gridWidth = key * 3f;
                int below = 0;
                foreach (var item in items)
                {
                    if (item.Id == "done") { M.AddRow(item, area.x, area.y, width - 14f, 38f); continue; }
                    bool digit = item.Id.StartsWith("digit.");
                    if (digit || item.Id == "dot")
                    {
                        int n = digit ? int.Parse(item.Id.Substring(6)) : -1;
                        int column = n > 0 ? (n - 1) % 3 : n == 0 ? 1 : 2, line = n > 0 ? (n - 1) / 3 : 3;
                        var row = M.AddRow(item, area.x + column * key, gridTop + line * key, key - 8f, key - 8f, UiTypeScale.Title, 0f);
                        row.Label.alignment = TextAnchor.MiddleCenter;
                        continue;
                    }
                    M.AddRow(item, area.x, gridTop + 4f * key + below++ * 42f, Mathf.Max(gridWidth - 8f, width - 14f), 36f, UiTypeScale.Label);      // as wide as Done: long words in one line
                }
            }

            // on the two key grids, left and right go to the key beside; up and down stay the list's one order
            public override bool Adjust(int direction)
            {
                string focused = M.Flow.Navigator.FocusedId;
                if (focused == null) return false;
                var items = M.Flow.ItemsOf(M.Flow.Current);
                if (focused.StartsWith("char."))
                {
                    int at = -1;
                    for (int i = 0; i < items.Count; i++) if (items[i].Id == focused) at = i;
                    int to = at + direction;
                    return to >= 0 && to < items.Count && items[to].Id.StartsWith("char.") && M.Flow.Navigator.SetFocus(items[to].Id).IsOk;
                }
                int key = focused == "dot" ? 12 : focused == "digit.0" ? 11 : focused.StartsWith("digit.") ? int.Parse(focused.Substring(6)) : -1;
                if (key < 0 || (key - 1) / 3 != (key + direction - 1) / 3 || key + direction < 1) return false;
                int next = key + direction;
                return next <= 12 && next != 10 && M.Flow.Navigator.SetFocus(next == 11 ? "digit.0" : next == 12 ? "dot" : "digit." + next).IsOk;
            }

            public override void Refresh()
            {
                _follow?.Invoke();
                var screen = M.Flow.Current;
                bool wanted = M._body.text.Length > 0 || screen == Screen.Join || screen == Screen.Settings;
                if (_info == null) return;
                if (_info.gameObject.activeSelf != wanted) { _info.gameObject.SetActive(wanted); _infoShadow.gameObject.SetActive(wanted); }
                // the card is as tall as what it says, not as tall as the screen
                if (!wanted || _fitted == M._body.text) return;
                _fitted = M._body.text;
                M._body.fontSize = M._body.resizeTextMaxSize;          // measured at its full size
                float words = _fitted.Length > 0 ? UiKit.Height(M._body, M._body.rectTransform.sizeDelta.x) : 0f;
                float height = Mathf.Clamp(_infoTop + words + 24f, 96f, _infoMost);
                _info.sizeDelta = new Vector2(_info.sizeDelta.x, height);
                UiKit.FitShadow(_infoShadow, _info);
            }
        }
    }
}
