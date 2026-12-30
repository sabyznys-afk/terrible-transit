using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F05 HUD line for <see cref="SubtitleCaptions"/>: a dark strip low in the middle of the screen with a speaker sign and the
    /// current captions. Builds its own overlay canvas. Create with <see cref="Create"/>; the game feeds <see cref="Captions"/>
    /// (OnSound/OnBark) and keeps <see cref="SubtitleCaptions.Enabled"/> equal to the Captions setting. Reads unscaled time, so a
    /// paused menu does not freeze it.
    /// </summary>
    public sealed class CaptionHud : MonoBehaviour
    {
        public SubtitleCaptions Captions { get; private set; }
        public Canvas Canvas { get; private set; }
        public string Shown => _text != null ? _text.text : "";
        const float MaxWidth = 430f, MinWidth = 260f, MaxHeight = 104f;
        Text _text; RectTransform _strip; float _width;

        public static CaptionHud Create(Func<string, string> translate, Vector2 referenceResolution)
        {
            var go = new GameObject("Captions", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hud = go.AddComponent<CaptionHud>();
            hud.Captions = new SubtitleCaptions(translate);
            hud.Canvas = go.GetComponent<Canvas>(); hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; hud.Canvas.sortingOrder = 9;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = referenceResolution; scaler.matchWidthOrHeight = 0.5f;

            // between the side panels, above the next-stop arrow
            var rt = UiKit.Box((RectTransform)go.transform, "Strip", UiKit.Bottom, new Vector2(0f, 248f), new Vector2(MaxWidth, 48f), UiKit.Alpha(UiPalette.InkSunken, 0.86f), UiMetrics.RadiusLarge);
            hud._strip = rt;
            UiKit.Icon(rt, UiKit.Left, new Vector2(12f, 0f), 22f, UiIcon.Speaker, UiPalette.Amber);
            hud._text = UiKit.Text(rt, UiKit.Centre, new Vector2(14f, 0f), new Vector2(MaxWidth - 52f, 36f), UiFace.Regular, 22, UiPalette.Cream, TextAnchor.MiddleCenter, true, "Text");
            hud._text.resizeTextMinSize = 12;
            rt.gameObject.SetActive(false);
            return hud;
        }

        void Update()
        {
            if (Captions == null) return;
            string s = Captions.Render(Time.unscaledTimeAsDouble);
            bool show = s.Length > 0;
            float width = Mathf.Clamp(((RectTransform)Canvas.transform).rect.width - 816f, MinWidth, MaxWidth);
            if (_text.text != s || width != _width)
            {
                _text.text = s; _width = width;
                if (show) Fit(width);
            }
            float lift = Mathf.Max(248f, Mathf.Max(HudKit.ArrowTop, HudKit.PromptTop) + 8f);
            if (_strip.anchoredPosition.y != lift) _strip.anchoredPosition = new Vector2(0f, lift);
            if (_strip.gameObject.activeSelf != show) _strip.gameObject.SetActive(show);
        }

        /// <summary>The strip is as tall as the lines it holds; more than fit shrink the letters.</summary>
        void Fit(float width)
        {
            float inner = width - 52f;
            _text.rectTransform.sizeDelta = new Vector2(inner, 36f);
            float height = Mathf.Clamp(HudKit.Height(_text, inner) + 14f, 44f, MaxHeight);
            _strip.sizeDelta = new Vector2(width, height);
            _text.rectTransform.sizeDelta = new Vector2(inner, height - 10f);
        }
    }
}
