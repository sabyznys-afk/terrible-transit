using System;
using System.Collections.Generic;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The depot's own screen, apart from the main menu: a small status board, the "press E" prompt, and one list that opens at the
    /// route board, the bus bay and the dispatcher. It only draws and reports choices; DepotController decides what they mean.
    /// F09: built from the Toybox Transit kit like the menu; the status board steps aside while a list is open.
    /// </summary>
    public sealed class DepotScreen
    {
        public sealed class Item
        {
            public string Label, Detail; public bool Enabled = true, Chosen;
            public Func<bool> Do;       // true closes the list
        }

        sealed class Row { public Image Back, Mark; public Text Label; public GameObject Go; public RectTransform Rect; }

        const int InfoLines = 5;
        const float InfoWidth = 420f, InfoHead = 44f;

        public Canvas Canvas { get; private set; }
        public bool Modal { get; private set; }
        public string Heading => _heading.text;
        public string Detail => _detail.text;
        public string Prompt => _promptSays;
        public string Info => _infoSays;
        public int Focus { get; private set; }
        public IReadOnlyList<Item> Items => _items;
        public string NoticeText => _noticeSays;

        RectTransform _root, _shade, _box, _infoBox, _infoShadow, _promptBox, _promptShadow, _keyCap, _noticeBox, _noticeShadow, _detailBox;
        Text _title, _hint, _key, _prompt, _notice, _heading, _detail, _footer;
        Image _footerMark;
        readonly Text[] _lines = new Text[InfoLines];
        readonly Image[] _marks = new Image[InfoLines];
        readonly List<Row> _rows = new List<Row>();
        readonly List<Text> _fitting = new List<Text>();
        List<Item> _items = new List<Item>();
        string _infoSays = "", _promptSays = "", _noticeSays = "", _footerSays = "";
        float _noticeFor;

        public void Build(Transform parent)
        {
            var go = new GameObject("Depot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            Canvas = go.GetComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 8;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(parent, false);

            BuildInfo();
            BuildPrompt();
            BuildList();

            _infoBox.gameObject.SetActive(false); _infoShadow.gameObject.SetActive(false);
            ShowPrompt(false); ShowNotice(); _shade.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ the status board
        void BuildInfo()
        {
            _infoBox = UiKit.Panel(_root, "Info", UiKit.TopLeft, new Vector2(24f, -24f), new Vector2(InfoWidth, 160f));
            _infoShadow = (RectTransform)_root.Find("InfoShadow");
            var head = UiKit.Box(_infoBox, "Head", UiKit.TopLeft, Vector2.zero, new Vector2(InfoWidth, InfoHead), UiPalette.Teal, UiMetrics.RadiusLarge);
            UiKit.Box(head, "Stripe", UiKit.BottomLeft, new Vector2(UiMetrics.RadiusLarge, 0f), new Vector2(InfoWidth - UiMetrics.RadiusLarge * 2f, 3f), UiPalette.Amber, 2);
            UiKit.Icon(head, UiKit.Left, new Vector2(14f, 1f), 24f, UiIcon.Home, UiPalette.Cream);
            _title = UiKit.Text(head, UiKit.TopLeft, new Vector2(48f, -2f), new Vector2(InfoWidth - 60f, InfoHead - 4f), UiFace.SignHeavy, 26, UiPalette.Cream, TextAnchor.MiddleLeft, true, "Title");
            for (int i = 0; i < InfoLines; i++)
            {
                _marks[i] = UiKit.Icon(_infoBox, UiKit.TopLeft, Vector2.zero, 18f, i == 0 ? UiIcon.Bus : i == 1 ? UiIcon.Route : UiIcon.Info, UiPalette.Amber);
                _lines[i] = UiKit.Text(_infoBox, UiKit.TopLeft, Vector2.zero, new Vector2(InfoWidth - 54f, 22f), UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.UpperLeft, true, "Line" + i);
            }
            _hint = UiKit.Text(_infoBox, UiKit.TopLeft, Vector2.zero, new Vector2(InfoWidth - 28f, 40f), UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.UpperLeft, true, "Hint");
        }

        /// <summary>The board's words, one per line: its name, what is chosen and who is ready, and how to get about.</summary>
        public void SetInfo(string text)
        {
            text ??= "";
            if (text == _infoSays) return;
            _infoSays = text;
            var parts = text.Split('\n');
            _title.text = parts[0];
            float y = InfoHead + 10f;
            for (int i = 0; i < InfoLines; i++)
            {
                bool on = i + 2 < parts.Length;          // the first line is the name, the last one the hint
                _marks[i].gameObject.SetActive(on); _lines[i].gameObject.SetActive(on);
                if (!on) continue;
                var line = _lines[i];
                line.text = parts[i + 1]; line.fontSize = line.resizeTextMaxSize;
                float h = Mathf.Clamp(UiKit.Height(line, InfoWidth - 54f), 22f, 62f) + 2f;
                _marks[i].rectTransform.anchoredPosition = new Vector2(14f, -y - 2f);
                line.rectTransform.anchoredPosition = new Vector2(42f, -y); line.rectTransform.sizeDelta = new Vector2(InfoWidth - 54f, h);
                y += h + 4f;
            }
            _hint.text = parts.Length > 1 ? parts[parts.Length - 1] : ""; _hint.fontSize = _hint.resizeTextMaxSize;
            float tall = Mathf.Clamp(UiKit.Height(_hint, InfoWidth - 28f), 0f, 72f) + 4f;
            _hint.rectTransform.anchoredPosition = new Vector2(14f, -y - 4f); _hint.rectTransform.sizeDelta = new Vector2(InfoWidth - 28f, tall);
            _infoBox.sizeDelta = new Vector2(InfoWidth, y + 4f + tall + 8f);
            UiKit.FitShadow(_infoShadow, _infoBox);
            ShowInfo();
            UiKit.FitWrapped(_root, _fitting);
        }

        // a list covers the board: two pages of words must not stand over one another
        void ShowInfo()
        {
            bool on = !Modal && _infoSays.Length > 0;
            if (_infoBox.gameObject.activeSelf != on) { _infoBox.gameObject.SetActive(on); _infoShadow.gameObject.SetActive(on); }
        }

        // ------------------------------------------------------------ the prompt and the short notices
        void BuildPrompt()
        {
            _promptBox = UiKit.Panel(_root, "Prompt", UiKit.Bottom, new Vector2(0f, 150f), new Vector2(520f, 56f), 0.96f);
            _promptShadow = (RectTransform)_root.Find("PromptShadow");
            UiKit.Box(_promptBox, "Stripe", UiKit.Bottom, Vector2.zero, new Vector2(480f, 4f), UiPalette.Amber, 2);
            _keyCap = UiKit.Box(_promptBox, "Key", UiKit.Left, new Vector2(14f, 2f), new Vector2(34f, 34f), UiPalette.Cream, UiMetrics.RadiusSmall);
            var edge = _keyCap.gameObject.AddComponent<Shadow>(); edge.effectColor = UiKit.Tok(UiPalette.Line); edge.effectDistance = new Vector2(0f, -3f); edge.useGraphicAlpha = false;
            _key = UiKit.Text(_keyCap, UiKit.Centre, Vector2.zero, new Vector2(34f, 34f), UiFace.Black, UiTypeScale.Body, UiPalette.Ink, TextAnchor.MiddleCenter, true, "KeyName");
            _prompt = UiKit.Text(_promptBox, UiKit.Left, new Vector2(60f, 2f), new Vector2(440f, 40f), UiFace.Bold, UiTypeScale.Title, UiPalette.Cream, TextAnchor.MiddleLeft, true, "PromptText");

            _noticeBox = UiKit.Panel(_root, "Notice", UiKit.Bottom, new Vector2(0f, 220f), new Vector2(720f, 56f), 0.96f);
            _noticeShadow = (RectTransform)_root.Find("NoticeShadow");
            UiKit.Icon(_noticeBox, UiKit.Left, new Vector2(16f, 0f), 24f, UiIcon.Info, UiPalette.Attention);
            _notice = UiKit.Text(_noticeBox, UiKit.Left, new Vector2(52f, 0f), new Vector2(650f, 48f), UiFace.Bold, UiTypeScale.Body, UiPalette.Cream, TextAnchor.MiddleLeft, true, "NoticeText");
        }

        void ShowPrompt(bool on)
        {
            if (_promptBox.gameObject.activeSelf != on) { _promptBox.gameObject.SetActive(on); _promptShadow.gameObject.SetActive(on); }
        }

        /// <summary>"[E]  Choose the bus": the key as a key cap, the rest beside it.</summary>
        public void SetPrompt(string text)
        {
            bool on = !Modal && !string.IsNullOrEmpty(text);
            ShowPrompt(on);
            if (!on || text == _promptSays) return;
            _promptSays = text;
            int close = text.StartsWith("[", StringComparison.Ordinal) ? text.IndexOf(']') : -1;
            string key = close > 1 ? text.Substring(1, close - 1) : "", words = close > 1 ? text.Substring(close + 1).Trim() : text;
            _keyCap.gameObject.SetActive(key.Length > 0);
            _key.text = key; _prompt.text = words; _prompt.fontSize = _prompt.resizeTextMaxSize;
            float cap = key.Length > 0 ? Mathf.Max(34f, UiKit.Width(_key) + 16f) : 0f;
            _keyCap.sizeDelta = new Vector2(cap, 34f); _key.rectTransform.sizeDelta = new Vector2(cap, 34f);
            float left = key.Length > 0 ? 14f + cap + 14f : 18f;
            float wide = Mathf.Min(UiKit.Width(_prompt) + 4f, CanvasSize.x - left - 66f);
            _prompt.rectTransform.anchoredPosition = new Vector2(left, 2f); _prompt.rectTransform.sizeDelta = new Vector2(wide, 40f);
            _promptBox.sizeDelta = new Vector2(left + wide + 18f, 56f);
            var stripe = (RectTransform)_promptBox.Find("Stripe"); stripe.sizeDelta = new Vector2(_promptBox.sizeDelta.x - 40f, 4f);
            UiKit.FitShadow(_promptShadow, _promptBox);
        }

        public void Say(string text, float seconds = 3.5f)
        {
            _noticeSays = text ?? ""; _noticeFor = seconds;
            ShowNotice();
        }

        public void Tick(float dt)
        {
            if (_noticeFor <= 0f) return;
            _noticeFor -= dt;
            if (_noticeFor <= 0f) { _noticeSays = ""; ShowNotice(); }
        }

        // at the foot of the screen, or in the foot of the list while one is open
        void ShowNotice()
        {
            bool said = _noticeSays.Length > 0, on = said && !Modal;
            if (_noticeBox.gameObject.activeSelf != on) { _noticeBox.gameObject.SetActive(on); _noticeShadow.gameObject.SetActive(on); }
            if (on && _notice.text != _noticeSays)
            {
                _notice.text = _noticeSays; _notice.fontSize = _notice.resizeTextMaxSize;
                float wide = Mathf.Min(UiKit.Width(_notice) + 4f, Mathf.Min(720f, CanvasSize.x - 48f) - 70f);
                _notice.rectTransform.sizeDelta = new Vector2(wide, 48f);
                _noticeBox.sizeDelta = new Vector2(wide + 70f, 56f);
                UiKit.FitShadow(_noticeShadow, _noticeBox);
            }
            if (!Modal) return;
            string foot = said ? _noticeSays : _footerSays;
            if (_footer.text != foot) _footer.text = foot;
            _footer.color = UiKit.Tok(said ? UiPalette.Attention : UiPalette.Muted);
            _footerMark.gameObject.SetActive(said);
        }

        Vector2 CanvasSize => _root.rect.width > 1f ? _root.rect.size : DriverHudView.Reference;

        // ------------------------------------------------------------ the list
        void BuildList()
        {
            _shade = UiKit.Stretch(UiKit.Box(_root, "Shade", UiKit.Centre, Vector2.zero, Vector2.zero, UiKit.Alpha(UiPalette.InkSunken, 0.72f), 0));
            _shade.GetComponent<Image>().raycastTarget = true;
            _box = UiKit.Panel(_shade, "Box", UiKit.Centre, Vector2.zero, new Vector2(940f, 580f), 0.98f);
            var head = UiKit.Box(_box, "Head", UiKit.TopLeft, Vector2.zero, new Vector2(940f, 64f), UiPalette.Teal, UiMetrics.RadiusLarge);
            UiKit.Box(head, "Stripe", UiKit.BottomLeft, new Vector2(UiMetrics.RadiusLarge, 0f), new Vector2(940f - UiMetrics.RadiusLarge * 2f, 4f), UiPalette.Amber, 2);
            UiKit.Icon(head, UiKit.Left, new Vector2(20f, 2f), 30f, UiIcon.Home, UiPalette.Cream);
            _heading = UiKit.Text(head, UiKit.TopLeft, new Vector2(62f, -4f), new Vector2(850f, 56f), UiFace.SignHeavy, 36, UiPalette.Cream, TextAnchor.MiddleLeft, true, "Heading");
            _detailBox = UiKit.Box(_box, "About", UiKit.TopLeft, Vector2.zero, new Vector2(380f, 400f), UiPalette.InkSunken, UiMetrics.RadiusMedium);
            _detail = UiKit.Text(_detailBox, UiKit.TopLeft, new Vector2(16f, -14f), new Vector2(348f, 372f), UiFace.Regular, UiTypeScale.Body, UiPalette.Cream, TextAnchor.UpperLeft, true, "Detail");
            _footerMark = UiKit.Icon(_box, UiKit.BottomLeft, new Vector2(20f, 14f), 20f, UiIcon.Info, UiPalette.Attention);
            _footer = UiKit.Text(_box, UiKit.BottomLeft, new Vector2(48f, 6f), new Vector2(870f, 36f), UiFace.Bold, UiTypeScale.Label, UiPalette.Muted, TextAnchor.MiddleLeft, true, "Footer");
        }

        public void Show(bool visible) { if (Canvas != null && Canvas.enabled != visible) Canvas.enabled = visible; }

        /// <summary>Open the list (or refresh it while it is open: the focus stays where it was).</summary>
        public void Open(string heading, string footer, List<Item> items)
        {
            bool fresh = !Modal;
            Modal = true; _shade.gameObject.SetActive(true); ShowPrompt(false); ShowInfo();
            _heading.text = heading; _footerSays = footer ?? ""; _items = items;
            if (fresh) { Focus = 0; for (int i = 0; i < items.Count; i++) if (items[i].Chosen) Focus = i; }
            Focus = Mathf.Clamp(Focus, 0, Mathf.Max(0, items.Count - 1));
            Rebuild();
            ShowNotice();
        }

        public void Close()
        {
            Modal = false;
            if (_shade == null) return;
            _shade.gameObject.SetActive(false);
            ShowInfo(); ShowNotice();
        }

        void Rebuild()
        {
            if (_rows.Count != _items.Count)
            {
                foreach (var r in _rows) { r.Go.SetActive(false); r.Go.name = "_gone"; UnityEngine.Object.Destroy(r.Go); }
                _rows.Clear();
                for (int i = 0; i < _items.Count; i++) _rows.Add(MakeRow(i));
            }
            Layout();
            Paint();
        }

        Row MakeRow(int at)
        {
            var rt = UiKit.Box(_box, "Row" + at, UiKit.TopLeft, Vector2.zero, new Vector2(500f, 48f), UiPalette.InkRaised, UiMetrics.RadiusMedium);
            var image = rt.GetComponent<Image>(); image.raycastTarget = true;
            var lip = rt.gameObject.AddComponent<Shadow>(); lip.effectColor = UiKit.Tok(UiPalette.InkSunken); lip.effectDistance = new Vector2(0f, -3f);
            var label = UiKit.Text(rt, UiKit.Left, new Vector2(16f, 0f), new Vector2(440f, 40f), UiFace.Bold, UiTypeScale.Body, UiPalette.Cream, TextAnchor.MiddleLeft, true, "text");
            var mark = UiKit.Icon(rt, UiKit.Right, new Vector2(-14f, 0f), 20f, UiIcon.Check, UiPalette.Cream);
            var button = rt.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { EventSystem.current?.SetSelectedGameObject(null); Focus = at; Confirm(); });
            var hover = rt.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; enter.callback.AddListener(_ => { Focus = at; Paint(); });
            hover.triggers.Add(enter);
            return new Row { Back = image, Label = label, Mark = mark, Go = rt.gameObject, Rect = rt };
        }

        // the box fits the canvas it is on and is as tall as the longer of its two halves; the list on the left, what the
        // pointed-at entry means on the right
        void Layout()
        {
            var screen = CanvasSize;
            float w = Mathf.Min(940f, screen.x - 32f), most = Mathf.Min(580f, screen.y - 32f);
            float top = 80f, list = Mathf.Round((w - 48f) * 0.6f);      // a bus, its price or what unlocks it: on one line
            float step = Mathf.Min(62f, Mathf.Floor((most - top - 52f + 8f) / Mathf.Max(1, _rows.Count)));
            float need = Mathf.Max(220f, _rows.Count * step - 8f);
            _detail.rectTransform.sizeDelta = new Vector2(w - list - 80f, most);
            _detail.fontSize = _detail.resizeTextMaxSize;          // measured at its full size
            foreach (var item in _items)
            {
                _detail.text = item.Detail ?? "";          // Paint puts the pointed-at one back
                need = Mathf.Max(need, UiKit.Height(_detail, w - list - 80f) + 32f);
            }
            float h = Mathf.Min(most, top + need + 52f);
            _box.sizeDelta = new Vector2(w, h);
            UiKit.FitShadow((RectTransform)_shade.Find("BoxShadow"), _box);
            var head = (RectTransform)_box.Find("Head"); head.sizeDelta = new Vector2(w, 64f);
            ((RectTransform)head.Find("Stripe")).sizeDelta = new Vector2(w - UiMetrics.RadiusLarge * 2f, 4f);
            _heading.rectTransform.sizeDelta = new Vector2(w - 80f, 56f);
            float room = h - top - 52f;
            _detailBox.anchoredPosition = new Vector2(16f + list + 16f, -top); _detailBox.sizeDelta = new Vector2(w - list - 48f, room);
            _detail.rectTransform.sizeDelta = new Vector2(w - list - 80f, room - 28f);
            _footer.rectTransform.sizeDelta = new Vector2(w - 68f, 36f);
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                float tall = step - (step >= 46f ? 8f : 6f);
                row.Rect.anchoredPosition = new Vector2(16f, -top - i * step); row.Rect.sizeDelta = new Vector2(list, tall);
                row.Label.rectTransform.sizeDelta = new Vector2(list - 56f, tall);
            }
        }

        void Paint()
        {
            for (int i = 0; i < _rows.Count && i < _items.Count; i++)
            {
                bool focused = i == Focus; var item = _items[i]; var row = _rows[i];
                row.Back.color = UiKit.Tok(focused ? UiPalette.Amber : item.Chosen ? UiPalette.TealDeep : UiPalette.InkRaised);
                var ink = UiKit.Tok(focused ? UiPalette.Ink : item.Enabled ? UiPalette.Cream : UiPalette.Muted);
                row.Label.color = ink; row.Mark.color = ink;
                if (row.Label.text != item.Label) row.Label.text = item.Label;
                // chosen is a tick, not open is a lock: neither is told by colour alone
                bool marked = item.Chosen || !item.Enabled;
                if (row.Mark.gameObject.activeSelf != marked) row.Mark.gameObject.SetActive(marked);
                var sprite = UiArt.Icon(item.Enabled ? UiIcon.Check : UiIcon.Lock);
                if (row.Mark.sprite != sprite) row.Mark.sprite = sprite;
            }
            string detail = Focus >= 0 && Focus < _items.Count ? _items[Focus].Detail : "";
            if (_detail.text != detail) _detail.text = detail;
            if (_detailBox.gameObject.activeSelf != !string.IsNullOrEmpty(detail)) _detailBox.gameObject.SetActive(!string.IsNullOrEmpty(detail));
            UiKit.FitWrapped(_root, _fitting);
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

        public void Dispose() { if (Canvas != null) UnityEngine.Object.Destroy(Canvas.gameObject); }
    }
}
