using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>The use-key prompt of a service point and the panel at the pump. Built in code like the rest of the HUD.</summary>
    public sealed class ServiceHud
    {
        const float PanelWidth = 340f, PromptWidth = 460f, BarWidth = PanelWidth - 28f;

        public Canvas Canvas { get; private set; }
        RectTransform _prompt, _panel, _fill;
        Text _promptText, _title, _body;
        Image _fillImage;

        public string PromptText => _prompt.gameObject.activeSelf ? _promptText.text : "";
        public string PanelText => _panel.gameObject.activeSelf ? _body.text : "";

        public static ServiceHud Create(Transform parent)
        {
            var go = new GameObject("ServiceHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var hud = new ServiceHud { Canvas = go.GetComponent<Canvas>() };
            hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; hud.Canvas.sortingOrder = 5;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = TerribleTransit.Stations.DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            HudKit.Coverable(go);
            var root = (RectTransform)go.transform;

            hud._prompt = HudKit.Card(root, "PromptCard", UiKit.Bottom, new Vector2(0f, 150f), new Vector2(PromptWidth, 40f));
            hud._promptText = UiKit.Text(hud._prompt, UiKit.Centre, Vector2.zero, new Vector2(PromptWidth - 20f, 30f), UiFace.Bold, 19, UiPalette.Cream, TextAnchor.MiddleCenter);

            hud._panel = HudKit.Card(root, "FuelPanel", UiKit.Right, new Vector2(-16f, -40f), new Vector2(PanelWidth, 270f));
            HudKit.SignBand(hud._panel, UiIcon.Power);
            hud._title = HudKit.BandText(hud._panel, PanelWidth);
            var bar = UiKit.Box(hud._panel, "bar", UiKit.TopLeft, new Vector2(14f, -44f), new Vector2(BarWidth, 14f), UiPalette.InkSunken, 6);
            hud._fill = UiKit.Box(bar, "fill", UiKit.Left, Vector2.zero, new Vector2(BarWidth, 14f), UiPalette.Teal, 6);
            hud._fillImage = hud._fill.GetComponent<Image>();
            hud._body = UiKit.Text(hud._panel, UiKit.TopLeft, new Vector2(14f, -68f), new Vector2(PanelWidth - 28f, 192f), UiFace.Regular, 17, UiPalette.Cream, TextAnchor.UpperLeft);
            hud.ShowPrompt(null); hud.HidePanel();
            return hud;
        }

        static void Show(RectTransform card, bool on)
        {
            HudKit.Active(card, on);
            var shadow = HudKit.ShadowOf(card); if (shadow != null) HudKit.Active(shadow, on);
        }

        public void ShowPrompt(string text)
        {
            Show(_prompt, text != null);
            HudKit.PromptTop = 0f;
            if (text == null) return;
            HudKit.Set(_promptText, text);
            float lift = Mathf.Max(150f, HudKit.ArrowTop + 8f);      // above the next-stop sign
            if (_prompt.anchoredPosition.y != lift)
            {
                _prompt.anchoredPosition = new Vector2(0f, lift);
                var shadow = HudKit.ShadowOf(_prompt); if (shadow != null) UiKit.FitShadow(shadow, _prompt);
            }
            HudKit.PromptTop = lift + _prompt.sizeDelta.y;
        }

        public void HidePanel() => Show(_panel, false);

        public void ShowPanel(string title, float fill01, bool low, string body)
        {
            Show(_panel, true);
            HudKit.Set(_title, title); HudKit.Set(_body, body);
            _fill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(fill01), 14f);
            _fillImage.color = UiKit.Tok(low ? UiPalette.Amber : UiPalette.Teal);
        }
    }
}
