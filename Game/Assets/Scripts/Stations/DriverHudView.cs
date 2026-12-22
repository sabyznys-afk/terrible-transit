using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Stations
{
    /// <summary>uGUI view bound to DriverHudModel. Built from code (no assets), 1280x800 reference layout, colours and font sizes from UiTokens, every string via ILocalization keys.</summary>
    public sealed class DriverHudView : MonoBehaviour
    {
        public static readonly Vector2 Reference = new Vector2(1280f, 800f);
        /// <summary>Height one warning takes in the compact stack at the bottom right.</summary>
        public const float CompactWarningStep = 52f;
        public sealed class Element { public Text Text; public Func<DriverHudModel, HudLine> Source; public HudLine Current; }

        ILocalization _loc; readonly List<Element> _elements = new List<Element>();
        public Canvas Canvas { get; private set; }
        /// <summary>
        /// Set when another layer already shows the next stop: the handling profile and next-stop lines, which would lie
        /// across its panels, stay hidden, and the rest gets a dark edge to read over pale paving.
        /// </summary>
        public bool Compact
        {
            get => _compact;
            set
            {
                _compact = value;
                foreach (var e in _elements)
                    if (value && e.Text.GetComponent<Outline>() == null) e.Text.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.75f);
                for (int i = FirstWarningElement; value && i < _elements.Count && i < WarningEnd; i++)
                {
                    var t = _elements[i].Text; var rt = t.rectTransform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); rt.sizeDelta = new Vector2(280f, 48f); t.alignment = TextAnchor.MiddleRight;
                    t.resizeTextForBestFit = true; t.resizeTextMinSize = UiTokens.FontSizes[1]; t.resizeTextMaxSize = t.fontSize;
                }
            }
        }
        bool _compact;
        public IReadOnlyList<Element> Elements => _elements;

        static Color Tok(uint argb) => new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));

        /// <param name="overlay">true: screen-space overlay scaled to 1280x800 reference. false: world-space canvas of exactly 1280x800 units (dashboard / tests).</param>
        public static DriverHudView Create(ILocalization loc, Transform parent = null, bool overlay = true)
        {
            var go = new GameObject("DriverHud", typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false);
            var v = go.AddComponent<DriverHudView>(); v._loc = loc ?? throw new ArgumentNullException(nameof(loc));
            var c = go.AddComponent<Canvas>(); v.Canvas = c;
            var rt = (RectTransform)go.transform;
            if (overlay)
            {
                c.renderMode = RenderMode.ScreenSpaceOverlay; var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = Reference; s.matchWidthOrHeight = 0.5f;
            }
            else { c.renderMode = RenderMode.WorldSpace; rt.sizeDelta = Reference; rt.localScale = Vector3.one * 0.001f; }
            v.Build(rt); return v;
        }

        void Build(RectTransform root)
        {
            int[] f = UiTokens.FontSizes; int[] sp = UiTokens.Spacing;
            // bottom-left: speed (big) and limit
            Add(root, new Vector2(0, 0), new Vector2(sp[6], sp[6] + 40), new Vector2(320, 56), f[5], UiTokens.Text, TextAnchor.LowerLeft, m => m.SpeedLine);
            Add(root, new Vector2(0, 0), new Vector2(sp[6], sp[6]), new Vector2(320, 32), f[3], UiTokens.TextMuted, TextAnchor.LowerLeft, m => m.LimitLine);
            // top-left: handling profile; top-right: next stop
            Add(root, new Vector2(0, 1), new Vector2(sp[6], -sp[6]), new Vector2(420, 32), f[3], UiTokens.TextMuted, TextAnchor.UpperLeft, m => m.ProfileLine);
            Add(root, new Vector2(1, 1), new Vector2(-sp[6], -sp[6]), new Vector2(420, 32), f[3], UiTokens.Accent, TextAnchor.UpperRight, m => m.NextStopLine);
            // top-centre warnings
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6]), new Vector2(560, 40), f[4], UiTokens.Danger, TextAnchor.UpperCenter, m => m.OverLimitLine);
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6]), new Vector2(560, 40), f[4], UiTokens.Accent, TextAnchor.UpperCenter, m => m.NearLimitLine);
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6] - 44), new Vector2(560, 40), f[4], UiTokens.Danger, TextAnchor.UpperCenter, m => m.DegradedLine);
            // bottom-left, above the speed card: the gear of a manual box (calm) or the stall / redline alert (same place, only one shows)
            Add(root, new Vector2(0, 0), new Vector2(sp[6], sp[6] + 104), new Vector2(320, 48), f[3], UiTokens.Accent, TextAnchor.LowerLeft, m => m.GearLine);
            Add(root, new Vector2(0, 0), new Vector2(sp[6], sp[6] + 104), new Vector2(320, 48), f[3], UiTokens.Danger, TextAnchor.LowerLeft, m => m.GearAlertLine);
        }

        void Add(RectTransform root, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, uint color, TextAnchor align, Func<DriverHudModel, HudLine> src)
        {
            var go = new GameObject("t" + _elements.Count, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.AddComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = fontSize; t.color = Tok(color); t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            _elements.Add(new Element { Text = t, Source = src });
        }

        const int NextStopElement = 3, FirstWarningElement = 4, WarningEnd = 7;      // elements 4..6 are the warning stack; 7 and 8 are the gear lines

        string Format(HudLine l)
        {
            if (l.IsEmpty) return "";
            var args = (object[])l.Args.Clone();
            if (l.Key == "hud.driver.profile") for (int i = 0; i < args.Length; i++) if (args[i] is string k) args[i] = _loc.T(k);   // profile arg is itself a key
            try { return string.Format(_loc.T(l.Key), args); } catch (FormatException) { return "[" + l.Key + "]"; }
        }

        /// <summary>Refresh from the model. Lines with an empty source (inactive warnings) are hidden.</summary>
        public void Render(DriverHudModel m)
        {
            foreach (var e in _elements)
            {
                e.Current = e.Source(m); bool on = !e.Current.IsEmpty;
                if (_compact && (e.Current.Key == "hud.driver.profile" || e == _elements[NextStopElement])) on = false;
                e.Text.gameObject.SetActive(on);
                if (on) { var s = Format(e.Current); if (e.Text.text != s) e.Text.text = s; }
            }
            for (int i = FirstWarningElement, n = 0; _compact && i < _elements.Count && i < WarningEnd; i++)
                if (_elements[i].Text.gameObject.activeSelf) _elements[i].Text.rectTransform.anchoredPosition = new Vector2(-32f, 24f + CompactWarningStep * n++);
        }
    }
}
