using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// DR-0034: the list of what is wrong on board and what can be done about it: a small card at the right edge, under the crew list
    /// when that is up, clear of the road. Drawn only while there is something to say.
    /// </summary>
    public sealed class IncidentHud : MonoBehaviour
    {
        const float Width = 320f, Margin = 16f, UnderCrew = 264f, BarHeight = 8f;
        RectTransform _card, _shadow, _track, _fill;
        Text _title, _body;
        Canvas _canvas;
        static IncidentHud _last;

        /// <summary>How far down the card reaches, from the top of the screen; 0 when it is not shown.</summary>
        public static float ShownBottom => _last != null && _last._canvas.enabled ? -_last._card.anchoredPosition.y + _last._card.sizeDelta.y : 0f;

        /// <summary>How much of the top right corner the card takes from the alerts (measured from the HUD's own margin); 0 when it is lower down or not shown.</summary>
        public static float ShownRight => _last != null && _last._canvas.enabled && -_last._card.anchoredPosition.y < 250f ? Width + Margin - 64f : 0f;

        /// <summary>What the card says now; empty when it is not shown.</summary>
        public string Shown => _canvas.enabled ? _body.text : "";

        public static IncidentHud Create(Transform parent)
        {
            var root = HudUi.CreateCanvas("IncidentList", parent, true, 7, out var canvas);
            var v = root.gameObject.AddComponent<IncidentHud>();
            v._canvas = canvas;
            v._card = HudKit.Card(root, "Incidents", UiKit.TopRight, new Vector2(-Margin, -UnderCrew), new Vector2(Width, 100f));
            v._shadow = HudKit.ShadowOf(v._card);
            HudKit.SignBand(v._card, UiIcon.Warning);
            v._title = HudKit.BandText(v._card, Width);
            v._track = UiKit.Box(v._card, "track", UiKit.TopLeft, new Vector2(12f, -(HudKit.Band + 6f)), new Vector2(Width - 24f, BarHeight), UiPalette.InkSunken, 3);
            v._fill = UiKit.Box(v._track, "fill", UiKit.TopLeft, Vector2.zero, new Vector2(1f, BarHeight), UiTokens.Danger, 3);
            v._body = UiKit.Text(v._card, UiKit.TopLeft, new Vector2(12f, -(HudKit.Band + 20f)), new Vector2(Width - 24f, 100f), UiFace.Regular, 16, UiPalette.Cream, TextAnchor.UpperLeft, true, "body");
            v._body.resizeTextForBestFit = false; v._body.supportRichText = true;
            v._canvas.enabled = false;
            HudKit.Coverable(root.gameObject);
            _last = v;
            return v;
        }

        /// <summary>level 0 to 1 draws the bar of how bad it is; below 0 there is no bar.</summary>
        public void Render(string title, string body, float level)
        {
            _canvas.enabled = body.Length > 0;
            if (body.Length == 0) return;
            HudKit.Set(_title, title);
            bool bar = level >= 0f;
            HudKit.Active(_track, bar);
            if (bar) _fill.sizeDelta = new Vector2(Mathf.Max(4f, (Width - 24f) * Mathf.Clamp01(level)), BarHeight);
            float top = HudKit.Band + (bar ? 20f : 6f);
            _body.rectTransform.anchoredPosition = new Vector2(12f, -top);
            HudKit.Set(_body, body);
            float height = HudKit.Height(_body, Width - 24f);
            _body.rectTransform.sizeDelta = new Vector2(Width - 24f, height);
            _card.sizeDelta = new Vector2(Width, top + height + 10f);
            float under = Mathf.Max(HudKit.RightColumnBottom, HudKit.HintBottom, NeedsBoardView.ShownBottom);
            _card.anchoredPosition = new Vector2(-Margin, -Mathf.Max(HudKit.CrewShown ? UnderCrew : 40f, under + 8f));
            UiKit.FitShadow(_shadow, _card);
        }
    }
}
