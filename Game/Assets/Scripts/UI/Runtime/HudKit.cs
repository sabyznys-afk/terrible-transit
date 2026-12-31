using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// What the in-game HUD shares on top of <see cref="UiKit"/>: one card style (ink panel with a teal sign band), role glyph
    /// badges, text measuring, and hiding a panel without switching it off (its text stays readable to the game and to tests).
    /// </summary>
    public static class HudKit
    {
        public const float Alpha = 0.93f;
        /// <summary>Height of the sign band of a card, its 4 px inset included.</summary>
        public const float Band = 34f;

        static readonly Dictionary<int, Sprite> Glyphs = new Dictionary<int, Sprite>();
        static readonly List<CanvasGroup> Others = new List<CanvasGroup>();
        static bool _covered;

        /// <summary>The colours of the eight jobs, in the order of the crew list; the shift HUD hands them over.</summary>
        public static IReadOnlyList<uint> RoleColours;
        /// <summary>How far down the left column (route card, side board, station plate) reaches, from the top of the screen.</summary>
        public static float LeftColumnBottom;
        /// <summary>The bottom of the card standing under the crew list, from the top of the screen; 0 when there is none.</summary>
        public static float RightColumnBottom;
        /// <summary>The top edge of your station plate, from the bottom of the screen; signs above it keep clear.</summary>
        public static float StationTop;
        /// <summary>The top edge of the next-stop arrow sign, from the bottom of the screen; captions keep above it.</summary>
        public static float ArrowTop;
        /// <summary>The top edge of the dash fuel gauge and of the use-key prompt, from the bottom of the screen; 0 when not shown.</summary>
        public static float FuelTop, PromptTop;
        /// <summary>The top edge of the speed instrument's plate, from the bottom of the screen.</summary>
        public static float PlateTop;
        /// <summary>The bottom of the route card, from the top of the screen.</summary>
        public static float RouteBottom;
        /// <summary>The crew list is on screen: what stands in the right column goes under it.</summary>
        public static bool CrewShown = true;
        /// <summary>Widths of the tutorial card and the controls hint while they stand at the top right; 0 when not there.</summary>
        public static float TutorialWidth, HintWidth, HintBottom;
        /// <summary>The side board already carries the map's title, so the map card does without its own.</summary>
        public static bool MapTitleTaken;
        /// <summary>The game's words, for HUD parts that are not handed them; set by the shift HUD.</summary>
        public static System.Func<string, string> Translate;

        /// <summary>A HUD canvas of its own (map, station board, tutorial card, ping wheel) that steps aside for the end-of-shift ticket.</summary>
        public static void Coverable(GameObject canvas)
        {
            var g = canvas.GetComponent<CanvasGroup>();
            if (g == null) g = canvas.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false; g.interactable = false; g.alpha = _covered ? 0f : 1f;
            Others.Add(g);
        }

        /// <summary>Stop (or start again) drawing every <see cref="Coverable"/> canvas; none of them is switched off.</summary>
        public static void Cover(bool on)
        {
            _covered = on;
            for (int i = Others.Count - 1; i >= 0; i--)
                if (Others[i] == null) Others.RemoveAt(i); else Others[i].alpha = on ? 0f : 1f;
        }

        public static RectTransform Card(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
            => UiKit.Panel(parent, name, anchor, at, size, Alpha);

        /// <summary>The soft shadow <see cref="Card"/> put under a card.</summary>
        public static RectTransform ShadowOf(RectTransform card) => card.parent.Find(card.name + "Shadow") as RectTransform;

        /// <summary>A teal sign band across the top of a card with an icon; returns the band. Its title is <see cref="BandText"/>.</summary>
        public static RectTransform SignBand(RectTransform card, UiIcon icon)
        {
            var band = UiKit.Box(card, "band", UiKit.TopLeft, new Vector2(4f, -4f), Vector2.zero, UiPalette.Teal, UiMetrics.RadiusMedium);
            band.anchorMin = new Vector2(0f, 1f); band.anchorMax = new Vector2(1f, 1f); band.sizeDelta = new Vector2(-8f, Band - 4f);
            UiKit.Icon(band, UiKit.Left, new Vector2(8f, 0f), 18f, icon, UiPalette.Cream);
            return band;
        }

        /// <summary>The title of a sign band, in the signage face.</summary>
        public static Text BandText(RectTransform card, float width, string name = "bandText")
        {
            var t = UiKit.Text(card, UiKit.TopLeft, new Vector2(36f, -5f), new Vector2(width - 46f, Band - 6f), UiFace.Sign, 21, UiPalette.Cream, TextAnchor.MiddleLeft, true, name);
            t.resizeTextMinSize = 14;
            return t;
        }

        /// <summary>The glyph of station <paramref name="role"/> (the order of the crew list), white, 96 px.</summary>
        public static Sprite Glyph(int role)
        {
            role = Mathf.Clamp(role, 0, UiShapes.GlyphCount - 1);
            if (Glyphs.TryGetValue(role, out var s) && s != null) return s;
            const int n = 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(UiShapes.GlyphCoverage(role, x, y, n)) * 255f));
            t.SetPixels32(px); t.Apply(false, true);
            return Glyphs[role] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        public static void Set(Text t, string s) { if (t.text != s) t.text = s; }

        public static void Active(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        /// <summary>Height the text wants at its full size in a box of this width.</summary>
        public static float Height(Text t, float width)
        {
            var s = t.GetGenerationSettings(new Vector2(width, 0f));
            s.resizeTextForBestFit = false; s.fontSize = t.fontSize; s.verticalOverflow = VerticalWrapMode.Overflow;
            return Mathf.Ceil(t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, s) / t.pixelsPerUnit) + 1f;
        }

        /// <summary>Draw or do not draw a panel; nothing about its active state changes.</summary>
        public static void Visible(RectTransform panel, bool on)
        {
            if (panel == null) return;
            var g = panel.GetComponent<CanvasGroup>();
            if (g == null) { if (on) return; g = panel.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.interactable = false; }
            float a = on ? 1f : 0f;
            if (g.alpha != a) g.alpha = a;
        }
    }
}
