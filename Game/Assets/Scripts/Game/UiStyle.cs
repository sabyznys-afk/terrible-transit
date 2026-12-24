using System.Collections.Generic;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// G07 "Toybox Transit" interface style, shared by MenuController and ShiftHud: 9-slice rounded sprites generated at run
    /// time (panels, buttons, plates, soft shadow, ring, role glyphs), plus small builders so a screen does not hand-roll them.
    /// Colours and sizes come from UiTokens; this class has no text of its own.
    /// </summary>
    public static class UiStyle
    {
        // Toybox palette (ink, paper, and the warm accent of the bus); UiTokens stays the source for text and danger colours.
        public const uint Ink = 0xFF15222B, Panel = 0xF21A2B36, PanelSoft = 0xE01A2B36, Button = 0xFF2B4A5A, ButtonFocus = 0xFFFAA614, Paper = 0xFFF5F1E6, Lip = 0xFF0F1A21, Good = ColorVisionPalette.Good;
        public const int RadiusSmall = 8, RadiusMedium = 14, RadiusLarge = 24;

        static readonly Dictionary<int, Sprite> Rounded = new Dictionary<int, Sprite>();
        static readonly Dictionary<int, Sprite> Soft = new Dictionary<int, Sprite>();
        static readonly Dictionary<int, Sprite> Glyphs = new Dictionary<int, Sprite>();
        static Sprite _donut, _disc;

        public static Color Tok(uint c) { c = ColorVisionPalette.Apply(c); return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24)); }   // F05: the colour-blind mode remaps the status colours here

        /// <summary>A white 9-slice rounded rectangle; tint it with Image.color.</summary>
        public static Sprite RoundedSprite(int radius)
        {
            if (Rounded.TryGetValue(radius, out var s) && s != null) return s;
            int size = radius * 2 + 4;
            return Rounded[radius] = Make(size, (x, y) => UiShapes.RoundedBox(x + 0.5f, y + 0.5f, size, size, radius), new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        /// <summary>A blurred rounded rectangle for a soft drop shadow; the image should be larger than its card by blur px each side.</summary>
        public static Sprite SoftSprite(int radius, int blur)
        {
            int key = radius * 100 + blur;
            if (Soft.TryGetValue(key, out var s) && s != null) return s;
            int size = (radius + blur) * 2 + 4; float b = blur;
            return Soft[key] = Make(size, (x, y) => UiShapes.SoftBox(x + 0.5f, y + 0.5f, size, size, radius, b), new Vector4(radius + blur + 1, radius + blur + 1, radius + blur + 1, radius + blur + 1));
        }

        public static Sprite Donut() => _donut != null ? _donut : (_donut = Make(64, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
            return Mathf.Clamp01(32f - d) * Mathf.Clamp01(d - 21f);
        }, Vector4.zero));

        public static Sprite Disc() => _disc != null ? _disc : (_disc = Make(48, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 23.5f) * (x - 23.5f) + (y - 23.5f) * (y - 23.5f));
            return Mathf.Clamp01(24f - d);
        }, Vector4.zero));

        /// <summary>The glyph of one station (0..7 in ShiftHud.Order), white on transparent, 96 px.</summary>
        public static Sprite RoleGlyph(int icon)
        {
            icon = Mathf.Clamp(icon, 0, UiShapes.GlyphCount - 1);
            if (Glyphs.TryGetValue(icon, out var s) && s != null) return s;
            return Glyphs[icon] = Make(96, (x, y) => UiShapes.GlyphCoverage(icon, x, y, 96), Vector4.zero);
        }

        static Sprite Make(int size, System.Func<int, int, float> alpha, Vector4 border)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f));
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // ------------------------------------------------------------ builders
        /// <summary>An empty rectangle with a top-left pivot and anchor, as the menu lays its pages out.</summary>
        public static RectTransform Node(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = at; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>A rounded face. lip: a darker 3 px edge underneath, so buttons and plates read as raised toys.</summary>
        public static RectTransform Card(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, uint colour, int radius = RadiusMedium, bool lip = false)
        {
            var rt = Node(parent, name, anchor, at, size);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = RoundedSprite(radius); img.type = Image.Type.Sliced; img.color = Tok(colour); img.raycastTarget = false;
            if (lip) { var shadow = rt.gameObject.AddComponent<Shadow>(); shadow.effectColor = Tok(Lip); shadow.effectDistance = new Vector2(0f, -3f); shadow.useGraphicAlpha = false; }
            return rt;
        }

        /// <summary>A soft shadow behind a card, as its previous sibling; destroy it with the card.</summary>
        public static RectTransform SoftShadow(RectTransform card, int radius = RadiusMedium, int blur = 16, float alpha = 0.45f, float drop = 8f)
        {
            var rt = Node((RectTransform)card.parent, card.name + "Shadow", card.anchorMin, card.anchoredPosition + new Vector2(0f, -drop), card.sizeDelta + new Vector2(blur * 2f, blur * 2f));
            rt.pivot = card.pivot; rt.anchorMin = card.anchorMin; rt.anchorMax = card.anchorMax;
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = SoftSprite(radius, blur); img.type = Image.Type.Sliced; img.color = new Color(0f, 0f, 0f, alpha); img.raycastTarget = false;
            rt.SetSiblingIndex(card.GetSiblingIndex());
            return rt;
        }

        /// <summary>A role glyph image, white tinted by colour.</summary>
        public static Image Glyph(RectTransform parent, int icon, Vector2 at, float size, uint colour)
        {
            var rt = Node(parent, "Glyph", new Vector2(0, 0.5f), at, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = RoleGlyph(icon); img.color = Tok(colour); img.raycastTarget = false;
            return img;
        }

        /// <summary>A round badge in the role colour holding its glyph: the station plate used by the crew room, plate and crew list.</summary>
        public static RectTransform Badge(RectTransform parent, string name, Vector2 anchor, Vector2 at, float size, int icon, uint colour)
        {
            var rt = Node(parent, name, anchor, at, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = Disc(); img.color = Tok(colour); img.raycastTarget = false;
            var g = Node(rt, "Glyph", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.72f, size * 0.72f));
            var gi = g.gameObject.AddComponent<Image>(); gi.sprite = RoleGlyph(icon); gi.color = Tok(Ink); gi.raycastTarget = false;
            return rt;
        }

        public static Text Label(RectTransform parent, Vector2 at, Vector2 size, int font, uint colour, TextAnchor align = TextAnchor.UpperLeft)
        {
            var go = new GameObject("text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = at; rt.sizeDelta = size;
            var t = go.AddComponent<Text>(); t.font = UiFonts.Current; t.fontSize = font; t.color = Tok(colour); t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, font - 6); t.resizeTextMaxSize = font;      // longer languages shrink instead of being cut
            return t;
        }
    }
}
