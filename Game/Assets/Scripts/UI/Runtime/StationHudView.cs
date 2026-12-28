using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03: uGUI view of one station HUD panel (HudPanelSpec + StationHudModel) as a station sign: the job's badge and name on a
    /// teal band, the reading in the sign face, then the warning and the key hint. Built from code, 1280x800 reference, places and
    /// sizes from HudCatalogue, every string through the translate function (ILocalization.T). Only the lines that have something to
    /// say take room, and the plate is as tall as they are.
    /// </summary>
    public sealed class StationHudView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public StationHudModel Model { get; private set; }
        public IReadOnlyDictionary<string, Text> Texts => _texts;
        readonly Dictionary<string, Text> _texts = new Dictionary<string, Text>(StringComparer.Ordinal);
        Func<string, string> _t; int _seen = -1;

        /// <summary>The panel ids in the order of the crew list (badge glyph and colour).</summary>
        static readonly string[] Roles = { HudCatalogue.DriverId, "door", "conductor", "mechanic", "entertainer", "navigator", "roof", "supervisor" };
        static readonly List<StationHudView> Views = new List<StationHudView>();
        const float Head = 46f;
        RectTransform _plate, _shadow, _warnChip, _hintIcon;
        float _bottom;

        /// <summary>How far down the station plate on screen reaches, from the top of the screen; 0 when none is shown.</summary>
        public static float ShownBottom
        {
            get
            {
                float bottom = 0f;
                for (int i = 0; i < Views.Count; i++)
                    if (Views[i] != null && Views[i].Canvas.enabled && Views[i].isActiveAndEnabled) bottom = Mathf.Max(bottom, Views[i]._bottom);
                return bottom;
            }
        }

        public static StationHudView Create(HudPanelSpec panel, Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            var root = HudUi.CreateCanvas("StationHud." + panel.Id, parent, overlay, 8, out var canvas);
            var v = root.gameObject.AddComponent<StationHudView>(); v.Canvas = canvas; v._t = translate ?? throw new ArgumentNullException(nameof(translate));
            v.Model = new StationHudModel(panel);
            v.Build(root, panel);
            HudKit.Coverable(root.gameObject);
            Views.Add(v);
            v.Render(); return v;
        }

        void OnDestroy() => Views.Remove(this);

        void Build(RectTransform root, HudPanelSpec panel)
        {
            if (panel.HasPlate)
            {
                var p = panel.Plate;
                _plate = HudKit.Card(root, "Plate", UiKit.TopLeft, new Vector2(p.X, -p.Y), new Vector2(p.W, p.H));
                _shadow = HudKit.ShadowOf(_plate);
                UiKit.Box(_plate, "band", UiKit.TopLeft, new Vector2(4f, -4f), new Vector2(p.W - 8f, Head - 6f), UiPalette.Teal, UiMetrics.RadiusMedium);
                int role = Mathf.Max(0, Array.IndexOf(Roles, panel.Id));
                uint colour = HudKit.RoleColours != null ? HudKit.RoleColours[role] : UiPalette.Cream;
                var badge = UiKit.Disc(_plate, UiKit.TopLeft, new Vector2(8f, -6f), 36f, colour, "badge");
                var glyph = UiKit.Node(badge.rectTransform, "glyph", UiKit.Centre, Vector2.zero, new Vector2(26f, 26f)).gameObject.AddComponent<Image>();
                glyph.sprite = HudKit.Glyph(role); glyph.color = UiKit.Tok(UiPalette.Ink); glyph.raycastTarget = false;
            }
            foreach (var e in panel.Elements)
            {
                bool warn = e.Id.EndsWith(".warn", StringComparison.Ordinal), hint = e.Id.EndsWith(".hint", StringComparison.Ordinal);
                if (warn && _plate != null)
                {
                    _warnChip = UiKit.Box(root, "warnChip", UiKit.TopLeft, Vector2.zero, new Vector2(panel.Plate.W - 16f, e.Rect.H), UiPalette.InkSunken, UiMetrics.RadiusMedium);
                    UiKit.Outline(_warnChip, UiTokens.Danger, UiMetrics.RadiusMedium, 2);
                    UiKit.Icon(_warnChip, UiKit.Left, new Vector2(7f, 0f), 22f, UiIcon.Warning, UiTokens.Danger);
                }
                if (hint && _plate != null) _hintIcon = UiKit.Icon(root, UiKit.TopLeft, Vector2.zero, 16f, UiIcon.Info, UiPalette.Muted, "hintIcon").rectTransform;
                var t = HudUi.AddText(root, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleLeft);
                if (e.Id.EndsWith(".title", StringComparison.Ordinal)) { UiFontSet.Set(t, UiFace.Sign); t.fontSize = 25; }          // the condensed sign face reads small
                else if (e.Id.EndsWith(".primary", StringComparison.Ordinal)) UiFontSet.Set(t, UiFace.SignHeavy);
                else if (warn) UiFontSet.Set(t, UiFace.Bold);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = t.fontSize;
                _texts[e.Id] = t;
            }
        }

        /// <summary>Call every frame or after model changes: refreshes only when the model changed.</summary>
        public void Render()
        {
            if (_seen == Model.Version) return; _seen = Model.Version;
            float y = Model.Panel.HasPlate ? Model.Panel.Plate.Y + Head + 2f : 0f;
            foreach (var e in Model.Panel.Elements)
            {
                var line = Model.Line(e.Id); var t = _texts[e.Id];
                bool on = !line.IsEmpty;
                t.gameObject.SetActive(on);
                if (on) { var s = HudUi.Format(_t, line); if (t.text != s) t.text = s; }
                if (_plate == null || e.Id.EndsWith(".title", StringComparison.Ordinal)) continue;
                bool warn = e.Id.EndsWith(".warn", StringComparison.Ordinal), hint = e.Id.EndsWith(".hint", StringComparison.Ordinal);
                if (warn && _warnChip != null) { _warnChip.gameObject.SetActive(on); _warnChip.anchoredPosition = new Vector2(Model.Panel.Plate.X + 8f, -y); }
                if (hint && _hintIcon != null) { _hintIcon.gameObject.SetActive(on); _hintIcon.anchoredPosition = new Vector2(e.Rect.X - 22f, -y - 3f); }
                if (!on) continue;
                t.rectTransform.anchoredPosition = new Vector2(e.Rect.X, -y);
                y += e.Rect.H + 3f;
            }
            if (_plate == null) return;
            _bottom = y + 7f;
            _plate.sizeDelta = new Vector2(Model.Panel.Plate.W, _bottom - Model.Panel.Plate.Y);
            UiKit.FitShadow(_shadow, _plate);
        }
    }
}
