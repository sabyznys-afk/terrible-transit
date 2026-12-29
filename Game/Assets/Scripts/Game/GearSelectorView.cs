using System;
using System.Collections.Generic;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The gear selector (DR-0023): a small gate over the middle of the screen with R, N, every forward gear of this bus and D for the
    /// automatic, picked with the mouse. It only shows and reports the click; DemoGame decides what the box does with it.
    /// </summary>
    public sealed class GearSelectorView : MonoBehaviour
    {
        const float Key = 76f, Gap = 10f, Pad = 20f;

        public event Action<int> Picked;
        public bool Visible => _canvas != null && _canvas.gameObject.activeSelf;

        Canvas _canvas; RectTransform _panel; Text _title, _hint; int _gears = -1;
        readonly Dictionary<int, Button> _keys = new Dictionary<int, Button>();

        /// <summary>The button of a gear (-1 reverse, 0 neutral, <see cref="DemoGame.GearAuto"/> the automatic); null when this bus has none.</summary>
        public Button ButtonFor(int gear) => _keys.TryGetValue(gear, out var b) ? b : null;

        public void Show(int gearCount, int current, Func<string, string> t, string closeKey)
        {
            if (_canvas == null) Build();
            if (gearCount != _gears) Keys(gearCount);
            _canvas.gameObject.SetActive(true);
            _title.text = t("hud.gear.select.title");
            _hint.text = string.Format(t("hud.gear.select.hint"), closeKey);
            foreach (var pair in _keys)
            {
                bool on = pair.Key == current;
                ((Image)pair.Value.targetGraphic).color = UiKit.Tok(on ? UiPalette.Teal : UiPalette.InkRaised);
                var label = pair.Value.GetComponentInChildren<Text>();
                label.color = UiKit.Tok(UiPalette.Cream);
                label.text = pair.Key == DemoGame.GearAuto ? t("hud.gear.select.auto") : pair.Key < 0 ? "R" : pair.Key == 0 ? "N" : pair.Key.ToString();
            }
        }

        public void Hide() { if (_canvas != null) _canvas.gameObject.SetActive(false); }

        void Build()
        {
            var go = new GameObject("GearSelector", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 9;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = Stations.DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);
            _panel = UiKit.Box((RectTransform)go.transform, "Panel", UiKit.Centre, Vector2.zero, new Vector2(400f, 300f), UiPalette.Ink, UiMetrics.RadiusMedium);
            _title = UiKit.Text(_panel, UiKit.TopLeft, new Vector2(Pad, -Pad), new Vector2(360f, 30f), UiFace.Bold, 22, UiPalette.Cream, TextAnchor.MiddleLeft, false, "Title");
            _hint = UiKit.Text(_panel, UiKit.TopLeft, Vector2.zero, new Vector2(360f, 24f), UiFace.Regular, 16, UiPalette.Muted, TextAnchor.MiddleLeft, false, "Hint");
        }

        // the gate: reverse and the odd gears on top, neutral and the even gears below, the automatic on its own row
        void Keys(int gearCount)
        {
            foreach (var b in _keys.Values) { b.gameObject.name = "_gone"; b.gameObject.SetActive(false); Destroy(b.gameObject); }
            _keys.Clear(); _gears = gearCount;
            int columns = 1 + (gearCount + 1) / 2;
            float width = Mathf.Max(360f, columns * (Key + Gap) - Gap), top = Pad + 40f;
            for (int c = 0; c < columns; c++)
            {
                float x = Pad + c * (Key + Gap);
                int odd = c == 0 ? -1 : 2 * c - 1, even = c == 0 ? 0 : 2 * c;
                Add(odd, new Vector2(x, -top), Key);
                if (even <= gearCount) Add(even, new Vector2(x, -(top + Key + Gap)), Key);
            }
            float autoY = top + 2f * (Key + Gap);
            Add(DemoGame.GearAuto, new Vector2(Pad, -autoY), width);
            _hint.rectTransform.anchoredPosition = new Vector2(Pad, -(autoY + Key + Gap));
            _panel.sizeDelta = new Vector2(width + 2f * Pad, autoY + Key + Gap + 24f + Pad);
        }

        void Add(int gear, Vector2 at, float width)
        {
            var rt = UiKit.Box(_panel, "Gear" + gear, UiKit.TopLeft, at, new Vector2(width, Key), UiPalette.InkRaised, UiMetrics.RadiusMedium);
            var image = rt.GetComponent<Image>(); image.raycastTarget = true;
            var label = UiKit.Text(rt, UiKit.TopLeft, Vector2.zero, new Vector2(width, Key), UiFace.Bold, gear == DemoGame.GearAuto ? 22 : 34, UiPalette.Cream, TextAnchor.MiddleCenter, false, "text");
            label.raycastTarget = false;
            var button = rt.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            int chosen = gear;
            button.onClick.AddListener(() => { EventSystem.current?.SetSelectedGameObject(null); Picked?.Invoke(chosen); });
            _keys[gear] = button;
        }
    }
}
