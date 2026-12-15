using System;
using System.Collections.Generic;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The depot's own screen, apart from the main menu: a small status panel, the "press E" prompt, and one list that opens at the
    /// route board, the bus bay and the dispatcher. It only draws and reports choices; DepotController decides what they mean.
    /// </summary>
    public sealed class DepotScreen
    {
        public sealed class Item
        {
            public string Label, Detail; public bool Enabled = true, Chosen;
            public Func<bool> Do;       // true closes the list
        }

        sealed class Row { public Image Back; public Text Label; public GameObject Go; }

        public Canvas Canvas { get; private set; }
        public bool Modal { get; private set; }
        public string Heading => _heading.text;
        public string Detail => _detail.text;
        public string Prompt => _prompt.text;
        public string Info => _info.text;
        public int Focus { get; private set; }
        public IReadOnlyList<Item> Items => _items;
        public string NoticeText => _notice.text;

        RectTransform _root, _panel; Text _heading, _detail, _footer, _info, _prompt, _notice;
        GameObject _infoBox, _promptBox, _noticeBox;
        readonly List<Row> _rows = new List<Row>();
        List<Item> _items = new List<Item>();
        float _noticeFor;

        static Color Tok(uint c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));
        const uint Ink = 0xFF15222B, Panel = 0xF215222B, Row0 = 0xFF24404D, Amber = 0xFFFAA614, Cream = 0xFFF5F1E6, Muted = 0xFFB9C4C9;

        public void Build(Transform parent)
        {
            var go = new GameObject("Depot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 8;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(parent, false);

            var info = Block(_root, "Info", new Vector2(24, -24), new Vector2(430, 190), Tok(0xC815222B), new Vector2(0, 1));
            _infoBox = info.gameObject;
            _info = Label(info, new Vector2(18, -12), new Vector2(394, 168), 20, Cream);
            var prompt = Block(_root, "Prompt", new Vector2(0, 150), new Vector2(520, 54), Tok(Amber), new Vector2(0.5f, 0));
            _promptBox = prompt.gameObject;
            _prompt = Label(prompt, new Vector2(14, -8), new Vector2(492, 40), 26, Ink); _prompt.alignment = TextAnchor.MiddleCenter; _prompt.fontStyle = FontStyle.Bold;
            var notice = Block(_root, "Notice", new Vector2(0, 220), new Vector2(760, 50), Tok(0xDD15222B), new Vector2(0.5f, 0));
            _noticeBox = notice.gameObject;
            _notice = Label(notice, new Vector2(14, -6), new Vector2(732, 38), 22, Cream); _notice.alignment = TextAnchor.MiddleCenter;

            var shade = Block(_root, "Shade", Vector2.zero, Vector2.zero, Tok(0x8803090B), new Vector2(0.5f, 0.5f));
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
            shade.GetComponent<Image>().raycastTarget = true;
            _panel = shade;
            var box = Block(shade, "Box", Vector2.zero, new Vector2(900, 560), Tok(Panel), new Vector2(0.5f, 0.5f));
            Block(box, "Stripe", new Vector2(0, 277), new Vector2(900, 6), Tok(Amber), new Vector2(0.5f, 0.5f));
            _heading = Label(box, new Vector2(34, -26), new Vector2(830, 46), 34, Cream); _heading.fontStyle = FontStyle.Bold;
            _detail = Label(box, new Vector2(500, -96), new Vector2(370, 380), 19, Muted);
            _footer = Label(box, new Vector2(34, -508), new Vector2(830, 34), 17, Muted);
            _boxRt = box;
            shade.gameObject.SetActive(false);
            _infoBox.SetActive(true); _promptBox.SetActive(false); _noticeBox.SetActive(false);
        }

        RectTransform _boxRt;

        public void Show(bool visible) { if (Canvas != null && Canvas.enabled != visible) Canvas.enabled = visible; }

        public void SetInfo(string text) { if (_info.text != text) _info.text = text; }

        public void SetPrompt(string text)
        {
            bool on = !Modal && !string.IsNullOrEmpty(text);
            if (_promptBox.activeSelf != on) _promptBox.SetActive(on);
            if (on && _prompt.text != text) _prompt.text = text;
        }

        public void Say(string text, float seconds = 3.5f)
        {
            _notice.text = text; _noticeFor = seconds; _noticeBox.SetActive(!string.IsNullOrEmpty(text));
        }

        public void Tick(float dt)
        {
            if (_noticeFor <= 0f) return;
            _noticeFor -= dt;
            if (_noticeFor <= 0f) { _notice.text = ""; _noticeBox.SetActive(false); }
        }

        /// <summary>Open the list (or refresh it while it is open: the focus stays where it was).</summary>
        public void Open(string heading, string footer, List<Item> items)
        {
            bool fresh = !Modal;
            Modal = true; _panel.gameObject.SetActive(true); _promptBox.SetActive(false);
            _heading.text = heading; _footer.text = footer; _items = items;
            if (fresh) { Focus = 0; for (int i = 0; i < items.Count; i++) if (items[i].Chosen) Focus = i; }
            Focus = Mathf.Clamp(Focus, 0, Mathf.Max(0, items.Count - 1));
            Rebuild();
        }

        public void Close() { Modal = false; if (_panel != null) _panel.gameObject.SetActive(false); }

        void Rebuild()
        {
            if (_rows.Count != _items.Count)
            {
                foreach (var r in _rows) UnityEngine.Object.Destroy(r.Go);
                _rows.Clear();
                float step = Mathf.Min(62f, 400f / Mathf.Max(1, _items.Count));
                for (int i = 0; i < _items.Count; i++)
                {
                    var rt = Block(_boxRt, "Row" + i, Vector2.zero, new Vector2(440, step - 8f), Tok(Row0), new Vector2(0, 1));
                    rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.anchoredPosition = new Vector2(34, -96 - i * step);
                    var img = rt.GetComponent<Image>(); img.raycastTarget = true;
                    var label = Label(rt, new Vector2(14, -2), new Vector2(414, step - 12f), 21, Cream); label.alignment = TextAnchor.MiddleLeft;
                    int at = i;
                    var button = rt.gameObject.AddComponent<Button>(); button.targetGraphic = img; button.transition = Selectable.Transition.None;
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    button.onClick.AddListener(() => { EventSystem.current?.SetSelectedGameObject(null); Focus = at; Confirm(); });
                    var hover = rt.gameObject.AddComponent<EventTrigger>();
                    var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; enter.callback.AddListener(_ => { Focus = at; Paint(); });
                    hover.triggers.Add(enter);
                    _rows.Add(new Row { Back = img, Label = label, Go = rt.gameObject });
                }
            }
            Paint();
        }

        void Paint()
        {
            for (int i = 0; i < _rows.Count && i < _items.Count; i++)
            {
                bool focused = i == Focus; var item = _items[i];
                _rows[i].Back.color = Tok(focused ? Amber : item.Chosen ? 0xFF2F5D50 : Row0);
                _rows[i].Label.color = Tok(focused ? Ink : item.Enabled ? Cream : 0xFF8393A0);
                if (_rows[i].Label.text != item.Label) _rows[i].Label.text = item.Label;
            }
            string detail = Focus >= 0 && Focus < _items.Count ? _items[Focus].Detail : "";
            if (_detail.text != detail) _detail.text = detail;
        }

        public void Move(int delta)
        {
            if (!Modal || _items.Count == 0) return;
            Focus = (Focus + delta + _items.Count) % _items.Count; Paint();
        }

        /// <summary>Press the focused row. Returns false when nothing is open.</summary>
        public bool Confirm()
        {
            if (!Modal || Focus < 0 || Focus >= _items.Count) return false;
            var item = _items[Focus];
            if (item.Do != null && item.Do()) Close();
            return true;
        }

        static RectTransform Block(RectTransform parent, string name, Vector2 at, Vector2 size, Color colour, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = at; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = colour; img.raycastTarget = false;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 at, Vector2 size, int font, uint colour)
        {
            var go = new GameObject("text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = at; rt.sizeDelta = size;
            var t = go.AddComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = font; t.color = Tok(colour);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, font - 7); t.resizeTextMaxSize = font;
            return t;
        }

        public void Dispose() { if (Canvas != null) UnityEngine.Object.Destroy(Canvas.gameObject); }
    }
}
