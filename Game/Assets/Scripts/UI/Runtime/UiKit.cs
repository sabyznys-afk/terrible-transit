using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>What <see cref="UiKit.FitWrapped"/> last did to a text.</summary>
    public sealed class UiWrapFit : MonoBehaviour { public bool On; public string Words; public Vector2 Box; public int Most, Size; public VerticalWrapMode Overflow; public float Scale; }

    /// <summary>
    /// The component kit of "Toybox Transit" (Documentation/UI_DESIGN_SYSTEM.md). Every screen is put together from these; a screen
    /// does not pick its own colours, radii or fonts. Positions are anchored and pivoted at <c>anchor</c>, y upwards as in uGUI
    /// (so from the usual top-left anchor a row lower is a negative y). Nothing here takes pointer events unless the caller says so.
    /// </summary>
    public static class UiKit
    {
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), BottomLeft = new Vector2(0f, 0f),
            BottomRight = new Vector2(1f, 0f), Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f), Centre = new Vector2(0.5f, 0.5f),
            Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f);

        /// <summary>The colour of a token, with the colour-blind mode applied.</summary>
        public static Color Tok(uint argb)
        {
            argb = ColorVisionPalette.Apply(argb);
            return new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));
        }

        public static uint Alpha(uint argb, float a) => (argb & 0x00FFFFFFu) | ((uint)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f) << 24);

        // ------------------------------------------------------------ surfaces
        public static RectTransform Node(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = at; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretch to the parent with insets.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = Centre;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        static Image Paint(RectTransform rt, Sprite sprite, uint colour, Image.Type type)
        {
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = sprite; img.type = type; img.color = Tok(colour); img.raycastTarget = false;
            return img;
        }

        /// <summary>A flat rounded surface. radius 0 is a plain rectangle.</summary>
        public static RectTransform Box(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, uint colour, int radius = UiMetrics.RadiusMedium)
        {
            var rt = Node(parent, name, anchor, at, size);
            Paint(rt, radius > 0 ? UiArt.Rounded(radius) : null, colour, radius > 0 ? Image.Type.Sliced : Image.Type.Simple);
            return rt;
        }

        /// <summary>An outline around <paramref name="of"/>, as its child.</summary>
        public static Image Outline(RectTransform of, uint colour, int radius = UiMetrics.RadiusMedium, int thick = 2, float grow = 0f)
        {
            var rt = Stretch(Node(of, "Outline", Centre, Vector2.zero, Vector2.zero), -grow, -grow, -grow, -grow);
            return Paint(rt, UiArt.Outline(radius + (int)grow, thick), colour, Image.Type.Sliced);
        }

        /// <summary>A soft drop shadow behind <paramref name="card"/>, its previous sibling named "&lt;card&gt;Shadow".</summary>
        public static RectTransform Shadow(RectTransform card, int radius = UiMetrics.RadiusLarge, int blur = 20, float alpha = 0.4f, float drop = 8f)
        {
            var rt = Node((RectTransform)card.parent, card.name + "Shadow", card.anchorMin, Vector2.zero, Vector2.zero);
            FitShadow(rt, card, blur, drop);
            var img = Paint(rt, UiArt.Soft(radius, blur), 0xFF000000u, Image.Type.Sliced); img.color = new Color(0f, 0f, 0f, alpha);
            rt.SetSiblingIndex(card.GetSiblingIndex());
            return rt;
        }

        /// <summary>Keep a shadow made by <see cref="Shadow"/> under its card after the card was moved or resized.</summary>
        public static void FitShadow(RectTransform shadow, RectTransform card, int blur = 20, float drop = 8f)
        {
            shadow.anchorMin = card.anchorMin; shadow.anchorMax = card.anchorMax; shadow.pivot = card.pivot; shadow.localScale = card.localScale;
            shadow.sizeDelta = card.sizeDelta + new Vector2(blur * 2f, blur * 2f);
            shadow.anchoredPosition = card.anchoredPosition + new Vector2((card.pivot.x * 2f - 1f) * blur, (card.pivot.y * 2f - 1f) * blur - drop) * card.localScale.x;
        }

        /// <summary>A dashboard panel: ink, a thin outline and a soft shadow.</summary>
        public static RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, float alpha = 0.94f)
        {
            var rt = Box(parent, name, anchor, at, size, Alpha(UiPalette.Ink, alpha), UiMetrics.RadiusLarge);
            Outline(rt, Alpha(UiPalette.Line, 0.85f), UiMetrics.RadiusLarge, 1);
            Shadow(rt);
            return rt;
        }

        /// <summary>A gradient from one side of <paramref name="parent"/>: dark at the start, clear at the end.</summary>
        public static Image Scrim(RectTransform parent, string name, bool horizontal, bool reversed, float alpha)
        {
            var rt = Stretch(Node(parent, name, Centre, Vector2.zero, Vector2.zero));
            var img = Paint(rt, UiArt.Fade(horizontal), Alpha(UiPalette.InkSunken, alpha), Image.Type.Simple);
            if (reversed) rt.localScale = new Vector3(horizontal ? -1f : 1f, horizontal ? 1f : -1f, 1f);
            return img;
        }

        // ------------------------------------------------------------ text
        /// <summary>One block of text. bestFit lets a longer language shrink (never under 12) instead of being cut.</summary>
        public static Text Text(RectTransform parent, Vector2 anchor, Vector2 at, Vector2 size, UiFace face, int font, uint colour,
            TextAnchor align = TextAnchor.UpperLeft, bool bestFit = true, string name = "text")
        {
            var rt = Node(parent, name, anchor, at, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.fontSize = font; t.color = Tok(colour); t.alignment = align; t.raycastTarget = false; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            if (bestFit) { t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, font * 2 / 3); t.resizeTextMaxSize = font; }
            UiFontSet.Set(t, face);
            return t;
        }

        /// <summary>The height one line of <paramref name="font"/> needs in any of the packaged faces.</summary>
        public static float LineHeight(int font) => Mathf.Ceil(font * 1.34f);

        /// <summary>The width the text wants on one line, at its largest size.</summary>
        public static float Width(Text t)
        {
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false; settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            return Mathf.Ceil(t.cachedTextGeneratorForLayout.GetPreferredWidth(t.text, settings) / t.pixelsPerUnit);
        }

        /// <summary>The height the text wants when wrapped to <paramref name="width"/>, at its largest size.</summary>
        public static float Height(Text t, float width)
        {
            var settings = t.GetGenerationSettings(new Vector2(width, 0f));
            settings.resizeTextForBestFit = false; settings.verticalOverflow = VerticalWrapMode.Overflow;
            return Mathf.Ceil(t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / t.pixelsPerUnit);
        }

        /// <summary>
        /// Best fit takes a Chinese sentence for one long word and shrinks it until it stands on one line. This fits such texts
        /// under <paramref name="root"/> by their height instead: the largest size at which the wrapped words fit the box. Texts
        /// without Chinese characters are left (or put back) as they were. Cheap to call again: a fitted text is measured anew only
        /// when its words, box or largest size changed. <paramref name="scratch"/> is reused by the caller.
        /// </summary>
        public static void FitWrapped(Transform root, System.Collections.Generic.List<Text> scratch)
        {
            root.GetComponentsInChildren(false, scratch);
            foreach (var t in scratch)
            {
                var fit = t.GetComponent<UiWrapFit>();
                bool wanted = (fit != null || t.resizeTextForBestFit) && HasChinese(t.text);
                if (!wanted)
                {
                    if (fit == null || !fit.On) continue;
                    fit.On = false; t.resizeTextForBestFit = true; t.fontSize = t.resizeTextMaxSize; t.verticalOverflow = fit.Overflow;
                    continue;
                }
                if (fit == null) { fit = t.gameObject.AddComponent<UiWrapFit>(); fit.Overflow = t.verticalOverflow; }
                var box = t.rectTransform.rect.size;
                if (fit.On && fit.Words == t.text && fit.Box == box && fit.Most == t.resizeTextMaxSize && fit.Size == t.fontSize && fit.Scale == t.pixelsPerUnit) continue;
                t.resizeTextForBestFit = false;
                int size = t.resizeTextMaxSize;
                for (t.fontSize = size; size > t.resizeTextMinSize && Height(t, box.x) > box.y + 0.5f; t.fontSize = --size) { }
                // a single line a little taller than its box is drawn past it, not left out altogether
                float tall = Height(t, box.x);
                t.verticalOverflow = tall > box.y + 0.5f && tall < size * 2f ? VerticalWrapMode.Overflow : fit.Overflow;
                fit.On = true; fit.Words = t.text; fit.Box = box; fit.Most = t.resizeTextMaxSize; fit.Size = size; fit.Scale = t.pixelsPerUnit;     // lines break differently at another screen size
            }
        }

        static bool HasChinese(string words)
        {
            foreach (char c in words) if (c >= '\u3000') return true;
            return false;
        }

        // ------------------------------------------------------------ marks
        public static Image Icon(RectTransform parent, Vector2 anchor, Vector2 at, float size, UiIcon icon, uint colour, string name = "icon")
            => Paint(Node(parent, name, anchor, at, new Vector2(size, size)), UiArt.Icon(icon), colour, Image.Type.Simple);

        public static Image Disc(RectTransform parent, Vector2 anchor, Vector2 at, float size, uint colour, string name = "disc")
            => Paint(Node(parent, name, anchor, at, new Vector2(size, size)), UiArt.Disc(), colour, Image.Type.Simple);

        /// <summary>A line number on its coloured disc, in the signage face. Returns the text so it can be changed.</summary>
        public static Text Bullet(RectTransform parent, Vector2 anchor, Vector2 at, float size, string label, uint face, uint ink = UiPalette.Ink, string name = "bullet")
        {
            var disc = Disc(parent, anchor, at, size, face, name);
            int font = Mathf.RoundToInt(size * 0.66f);
            var t = Text(disc.rectTransform, Centre, new Vector2(0f, 0f), new Vector2(size, size), UiFace.SignHeavy, font, ink, TextAnchor.MiddleCenter);
            t.text = label;
            return t;
        }

        /// <summary>A small status label. Width follows the text.</summary>
        public static RectTransform Chip(RectTransform parent, Vector2 anchor, Vector2 at, string label, uint back, uint ink, float height = 24f, string name = "chip")
        {
            var rt = Box(parent, name, anchor, at, new Vector2(40f, height), back, UiMetrics.RadiusSmall);
            var t = Text(rt, Centre, Vector2.zero, new Vector2(400f, height), UiFace.Bold, UiTypeScale.Caption, ink, TextAnchor.MiddleCenter, false);
            t.text = label;
            float w = Width(t) + 16f;
            rt.sizeDelta = new Vector2(w, height); t.rectTransform.sizeDelta = new Vector2(w, height);
            return rt;
        }

        /// <summary>A key on the keyboard or a button on the pad. Returns its rect; width follows the label.</summary>
        public static RectTransform KeyCap(RectTransform parent, Vector2 anchor, Vector2 at, string key, float height = 26f, string name = "key")
        {
            var rt = Box(parent, name, anchor, at, new Vector2(height, height), UiPalette.Cream, UiMetrics.RadiusSmall);
            var edge = rt.gameObject.AddComponent<Shadow>(); edge.effectColor = Tok(UiPalette.Line); edge.effectDistance = new Vector2(0f, -2f); edge.useGraphicAlpha = false;
            var t = Text(rt, Centre, Vector2.zero, new Vector2(400f, height), UiFace.Bold, UiTypeScale.Caption, UiPalette.Ink, TextAnchor.MiddleCenter, false);
            t.text = key;
            float w = Mathf.Max(height, Width(t) + 14f);
            rt.sizeDelta = new Vector2(w, height); t.rectTransform.sizeDelta = new Vector2(w, height);
            return rt;
        }

        /// <summary>A switch, on or off; the knob's side says which without colour.</summary>
        public static RectTransform Toggle(RectTransform parent, Vector2 anchor, Vector2 at, bool on, string name = "Toggle")
        {
            var rt = Box(parent, name, anchor, at, new Vector2(48f, 26f), on ? UiPalette.Teal : UiPalette.InkSunken, 12);
            Outline(rt, on ? UiPalette.Cream : UiPalette.Muted, 12, 2);
            Disc(rt, Left, new Vector2(on ? 25f : 5f, 0f), 18f, on ? UiPalette.Cream : UiPalette.Muted, "Knob");
            return rt;
        }

        /// <summary>A stepped slider: <paramref name="value"/> of <paramref name="steps"/> blocks are lit.</summary>
        public static RectTransform Segments(RectTransform parent, Vector2 anchor, Vector2 at, float width, float height, int steps, int value, uint lit, uint unlit, string name = "Segments")
        {
            var rt = Node(parent, name, anchor, at, new Vector2(width, height));
            const float gap = 3f;
            float w = (width - gap * (steps - 1)) / steps;
            for (int i = 0; i < steps; i++) Box(rt, "s" + i, Left, new Vector2(i * (w + gap), 0f), new Vector2(w, height), i < value ? lit : unlit, 2);
            return rt;
        }

        /// <summary>A progress bar filled from the left.</summary>
        public static RectTransform Bar(RectTransform parent, Vector2 anchor, Vector2 at, Vector2 size, float fill, uint colour, uint track = UiPalette.InkSunken, string name = "Bar")
        {
            var rt = Box(parent, name, anchor, at, size, track, Mathf.Max(2, Mathf.RoundToInt(size.y / 2f)));
            Box(rt, "Fill", Left, Vector2.zero, new Vector2(Mathf.Clamp01(fill) * size.x, size.y), colour, Mathf.Max(2, Mathf.RoundToInt(size.y / 2f)));
            return rt;
        }

        /// <summary>Earned stars out of <paramref name="of"/>: filled and outlined shapes, so colour is not needed to read them.</summary>
        public static RectTransform Stars(RectTransform parent, Vector2 anchor, Vector2 at, float size, int earned, int of, uint colour, uint empty, string name = "Stars")
        {
            float gap = Mathf.Round(size * 0.12f);
            var rt = Node(parent, name, anchor, at, new Vector2(of * size + (of - 1) * gap, size));
            for (int i = 0; i < of; i++) Icon(rt, Left, new Vector2(i * (size + gap), 0f), size, i < earned ? UiIcon.Star : UiIcon.StarOutline, i < earned ? colour : empty, "star" + i);
            return rt;
        }

        /// <summary>A dashed line: a perforation, or a stretch of route not yet travelled.</summary>
        public static Image Dashes(RectTransform parent, Vector2 anchor, Vector2 at, float length, uint colour, bool vertical = false, float thick = 2f, int dash = 6, int gap = 5, string name = "dashes")
        {
            var img = Paint(Node(parent, name, anchor, at, vertical ? new Vector2(thick, length) : new Vector2(length, thick)), UiArt.Dash(dash, gap, vertical), colour, Image.Type.Tiled);
            return img;
        }
    }
}
