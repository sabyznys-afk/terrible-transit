using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>Shared uGUI helpers for the F03 builders: a 1280x800 reference canvas and top-left-origin rectangles from HudRect. Colours and sizes come from UiTokens only.</summary>
    public static class HudUi
    {
        public static readonly Vector2 Reference = new Vector2(HudLegibility.ScreenW, HudLegibility.ScreenH);

        public static Color Tok(uint argb) { argb = ColorVisionPalette.Apply(argb); return new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24)); }   // F05: the colour-blind mode remaps the status colours here

        /// <param name="overlay">true: screen-space overlay scaled to the reference. false: world-space canvas of exactly 1280x800 units (dashboard / tests).</param>
        public static RectTransform CreateCanvas(string name, Transform parent, bool overlay, int sortingOrder, out Canvas canvas)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas)); if (parent != null) go.transform.SetParent(parent, false);
            canvas = go.GetComponent<Canvas>(); var rt = (RectTransform)go.transform;
            if (overlay)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = sortingOrder;
                var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = Reference; s.matchWidthOrHeight = 0.5f;
            }
            else { canvas.renderMode = RenderMode.WorldSpace; rt.sizeDelta = Reference; rt.localScale = Vector3.one * 0.001f; }
            return rt;
        }

        public static RectTransform Place(RectTransform rt, HudRect r)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(r.X, -r.Y); rt.sizeDelta = new Vector2(r.W, r.H); return rt;
        }

        /// <summary>Like <see cref="Place"/>, but fixed to the top-right corner: the gap to the right edge of the 1280 reference stays, whatever the real canvas width is.</summary>
        public static RectTransform PlaceRight(RectTransform rt, HudRect r)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f); rt.anchoredPosition = new Vector2(-(Reference.x - r.X - r.W), -r.Y); rt.sizeDelta = new Vector2(r.W, r.H); return rt;
        }

        public static Image AddPlate(Transform parent, string name, HudRect r, uint argb)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); Place((RectTransform)go.transform, r);
            var img = go.AddComponent<Image>(); img.color = Tok(argb); img.raycastTarget = false; return img;
        }

        /// <summary>One text line. font is a pixel size taken from UiTokens.FontSizes (callers pass UiTokens.FontSizes[i]).</summary>
        public static Text AddText(Transform parent, string name, HudRect r, int font, uint argb, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); Place((RectTransform)go.transform, r);
            var t = go.AddComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = font; t.color = Tok(argb); t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false; return t;
        }

        public static string Format(Func<string, string> translate, HudText line)
        {
            if (line.IsEmpty) return "";
            try { return string.Format(translate(line.Key), line.Args); } catch (FormatException) { return "[" + line.Key + "]"; }
        }
    }
}
