using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F05 HUD line for <see cref="SubtitleCaptions"/>: a dark strip low in the middle of the screen with the current captions.
    /// Builds its own overlay canvas. Create with <see cref="Create"/>; the game feeds <see cref="Captions"/> (OnSound/OnBark)
    /// and keeps <see cref="SubtitleCaptions.Enabled"/> equal to the Captions setting. Reads unscaled time, so a paused menu does not freeze it.
    /// </summary>
    public sealed class CaptionHud : MonoBehaviour
    {
        public SubtitleCaptions Captions { get; private set; }
        public Canvas Canvas { get; private set; }
        public string Shown => _text != null ? _text.text : "";
        Text _text; Image _back;

        public static CaptionHud Create(Func<string, string> translate, Vector2 referenceResolution)
        {
            var go = new GameObject("Captions", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hud = go.AddComponent<CaptionHud>();
            hud.Captions = new SubtitleCaptions(translate);
            hud.Canvas = go.GetComponent<Canvas>(); hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; hud.Canvas.sortingOrder = 9;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = referenceResolution; scaler.matchWidthOrHeight = 0.5f;

            var strip = new GameObject("Strip", typeof(RectTransform)); var rt = (RectTransform)strip.transform; rt.SetParent(go.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 248f); rt.sizeDelta = new Vector2(430f, 104f);      // between the side panels, above the next-stop arrow
            hud._back = strip.AddComponent<Image>(); hud._back.color = new Color(0f, 0f, 0f, 0.65f); hud._back.raycastTarget = false;

            var label = new GameObject("Text", typeof(RectTransform)); var lt = (RectTransform)label.transform; lt.SetParent(rt, false);
            lt.anchorMin = Vector2.zero; lt.anchorMax = Vector2.one; lt.offsetMin = new Vector2(16f, 6f); lt.offsetMax = new Vector2(-16f, -6f);
            hud._text = label.AddComponent<Text>(); hud._text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hud._text.fontSize = 24; hud._text.color = Color.white; hud._text.alignment = TextAnchor.MiddleCenter; hud._text.raycastTarget = false;
            hud._text.supportRichText = false;
            hud._text.resizeTextForBestFit = true; hud._text.resizeTextMinSize = 12; hud._text.resizeTextMaxSize = 24;
            strip.SetActive(false);
            return hud;
        }

        void Update()
        {
            if (Captions == null) return;
            string s = Captions.Render(Time.unscaledTimeAsDouble);
            if (_text.text != s) _text.text = s;
            bool show = s.Length > 0;
            if (_back.gameObject.activeSelf != show) _back.gameObject.SetActive(show);
        }
    }
}
