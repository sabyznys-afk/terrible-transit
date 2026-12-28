using System;
using System.Collections.Generic;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>
        /// The main menu as a line diagram: a full-height station pillar on the left with the company's destination sign, the
        /// choices as stops along one route line (the bus stands at the chosen one), and the live city to the right.
        /// </summary>
        sealed class TitlePage : MenuPage
        {
            Action _follow;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                M._shade.color = Color.clear;
                float wide = Mathf.Min(468f, W * 0.42f);
                var pillar = At(Decor, "Pillar", 0f, 0f, wide, H, UiKit.Alpha(UiPalette.Ink, 0.95f), 0);
                At(pillar, "Edge", wide, 0f, 6f, H, UiPalette.Amber, 0);
                var fade = UiKit.Node(Decor, "Fade", UiKit.TopLeft, new Vector2(wide + 6f, 0f), new Vector2(Mathf.Min(220f, W - wide - 6f), H)).gameObject.AddComponent<Image>();
                fade.sprite = UiArt.Fade(true); fade.color = UiKit.Tok(UiKit.Alpha(UiPalette.InkSunken, 0.55f)); fade.raycastTarget = false;

                bool tight = H < 700f;
                float signHeight = tight ? 108f : 164f, top = tight ? 14f : 28f;
                Wordmark(28f, top, wide - 56f, signHeight);

                float rowsTop = top + signHeight + (tight ? 14f : 24f), rowsHeight = H - rowsTop - (tight ? 42f : 56f);
                float most = 48f, least = 30f;
                float step = Mathf.Clamp(rowsHeight / Mathf.Max(1, items.Count), least, most);
                float line = Mathf.Min(step * items.Count, rowsHeight) - step;
                At(Decor, "RouteLine", 47f, rowsTop + step * 0.5f - 3f, 8f, Mathf.Max(0f, line), UiPalette.Teal, 2);
                _follow = Column(items, 32f, rowsTop, wide - 52f, rowsHeight, most, least, Stop);

                Hints(28f, H - (tight ? 34f : 44f), wide - 40f);

                // the company's notice, over the city
                float noticeWidth = Mathf.Min(372f, W - wide - 72f);
                var notice = Card("Notice", W - noticeWidth - 28f, H - 132f, noticeWidth, 108f);
                UiKit.Box(notice, "Flag", UiKit.TopLeft, new Vector2(0f, -14f), new Vector2(5f, 80f), UiPalette.Teal, 2);
                M.Show(M._body, W - noticeWidth - 28f + 20f, H - 132f + 12f, noticeWidth - 36f, 96f);      // four Chinese lines stand taller than four Latin ones
            }

            // the stop on the line: a ring, and the bus when the row is chosen
            void Stop(Row row, int index)
            {
                row.Rest = UiKit.Alpha(UiPalette.Ink, 0f);
                var lip = row.Go.GetComponent<Shadow>(); if (lip != null) lip.enabled = false;
                float h = row.Rect.sizeDelta.y;
                int font = index == 0 ? UiTypeScale.Title + 2 : h >= 36f ? 20 : UiTypeScale.Label;
                row.Label.fontSize = font; row.Label.resizeTextMaxSize = font; row.Label.resizeTextMinSize = 12;
                row.Label.rectTransform.anchoredPosition = new Vector2(48f, 0f);
                row.Label.rectTransform.sizeDelta = new Vector2(row.Rect.sizeDelta.x - 58f, h);
                float size = Mathf.Min(26f, h - 4f);
                var ring = UiKit.Disc(row.Rect, UiKit.Left, new Vector2(19f - size / 2f, 0f), size, UiPalette.Cream, "Stop");
                var hole = UiKit.Disc(ring.rectTransform, UiKit.Centre, Vector2.zero, size * 0.5f, UiPalette.Ink, "Hole");
                var bus = UiKit.Icon(ring.rectTransform, UiKit.Centre, Vector2.zero, size * 0.82f, UiIcon.Bus, UiPalette.Amber, "Bus");
                row.Paint = focused =>
                {
                    ring.color = UiKit.Tok(focused ? UiPalette.Ink : UiPalette.Cream);
                    hole.enabled = !focused; bus.enabled = focused;
                };
            }

            /// <summary>The company sign: "TERRIBLE" on the amber board, "TRANSIT" on the ink plate below (menu.head.title split at its space).</summary>
            void Wordmark(float x, float y, float w, float h)
            {
                var sign = Own(At(M._panel, "Wordmark", x, y, w, h, UiPalette.Amber, UiMetrics.RadiusLarge));
                string name = T("menu.head.title"); int space = name.IndexOf(' ');
                string first = (space > 0 ? name.Substring(0, space) : name).ToUpperInvariant(), rest = (space > 0 ? name.Substring(space + 1) : "").ToUpperInvariant();
                float upper = Mathf.Round(h * 0.56f), lower = h - upper - 10f;
                var top = Words(sign, 12f, 0f, w - 24f, upper, UiFace.SignHeavy, Mathf.RoundToInt(upper * 0.9f), UiPalette.Ink, TextAnchor.MiddleCenter);
                top.text = first;
                var plate = At(sign, "Plate", 10f, upper, w - 20f, lower, UiPalette.Ink, UiMetrics.RadiusMedium);
                var bottom = Words(plate, 8f, 0f, w - 36f, lower, UiFace.Sign, Mathf.RoundToInt(lower * 0.82f), UiPalette.Cream, TextAnchor.MiddleCenter);
                bottom.text = rest;
                foreach (float bx in new[] { 12f, w - 22f }) UiKit.Disc(sign, UiKit.TopLeft, new Vector2(bx, -12f), 10f, UiPalette.Ink, "Bolt");
            }

            public override void Refresh() => _follow?.Invoke();
        }
    }
}
