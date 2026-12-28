using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// The end-of-shift card as a printed ticket: cream paper, a sign band with the verdict, stars as shapes, one aligned row per
    /// "label: value" line, a perforation and a stub with the money. It only lays out the lines it is given.
    /// </summary>
    public sealed class HudTicket
    {
        const float Width = 560f, Side = 28f, Head = 66f, StarRow = 46f, Total = 46f;
        const int Stars = 5;

        sealed class Row { public Text Label, Value; public Image Rule; }

        public RectTransform Root { get; }
        readonly RectTransform _paper, _stub, _stars, _barcode;
        readonly Image _icon, _perforation, _totalRule;
        readonly Text _title, _totalLabel, _totalValue;
        readonly Image[] _star = new Image[Stars], _starRim = new Image[Stars];
        readonly List<Row> _rows = new List<Row>();
        readonly List<string> _top = new List<string>(), _bottom = new List<string>();

        public HudTicket(RectTransform parent, string name)
        {
            Root = UiKit.Node(parent, name, UiKit.Centre, Vector2.zero, new Vector2(Width, 400f));
            var shadow = UiKit.Stretch(UiKit.Node(Root, "TicketShadow", UiKit.Centre, Vector2.zero, Vector2.zero), -24f, -18f, -24f, -30f).gameObject.AddComponent<Image>();
            shadow.sprite = UiArt.Soft(UiMetrics.RadiusLarge, 26); shadow.type = Image.Type.Sliced; shadow.color = new Color(0f, 0f, 0f, 0.55f); shadow.raycastTarget = false;
            _paper = Paper("paper", false); _stub = Paper("stub", true);
            var band = UiKit.Box(_paper, "band", UiKit.TopLeft, new Vector2(10f, -10f), new Vector2(Width - 20f, Head - 8f), UiPalette.Teal, UiMetrics.RadiusMedium);
            _icon = UiKit.Icon(band, UiKit.Left, new Vector2(14f, 0f), 28f, UiIcon.Ticket, UiPalette.Cream);
            _title = UiKit.Text(band, UiKit.TopLeft, new Vector2(52f, -3f), new Vector2(Width - 82f, Head - 14f), UiFace.Sign, 30, UiPalette.Cream, TextAnchor.MiddleLeft, true, "title");
            _title.resizeTextMinSize = 14;
            _stars = UiKit.Node(_paper, "stars", UiKit.Top, new Vector2(0f, -Head - 6f), new Vector2(Stars * 40f - 4f, 36f));
            for (int i = 0; i < Stars; i++)
            {
                _star[i] = UiKit.Icon(_stars, UiKit.Left, new Vector2(i * 40f, 0f), 36f, UiIcon.Star, UiPalette.Amber, "star" + i);
                _starRim[i] = UiKit.Icon(_stars, UiKit.Left, new Vector2(i * 40f, 0f), 36f, UiIcon.StarOutline, UiPalette.Ink, "rim" + i);
            }
            _perforation = UiKit.Dashes(_stub, UiKit.Top, new Vector2(0f, 1f), Width - 36f, UiPalette.MutedOnCream, false, 2f, 8, 6, "perforation");
            _totalLabel = UiKit.Text(_stub, UiKit.TopLeft, new Vector2(Side, -12f), new Vector2(280f, Total - 8f), UiFace.Bold, 20, UiPalette.Ink, TextAnchor.MiddleLeft, true, "totalLabel");
            _totalValue = UiKit.Text(_stub, UiKit.TopRight, new Vector2(-Side, -8f), new Vector2(200f, Total), UiFace.SignHeavy, 36, UiPalette.Ink, TextAnchor.MiddleRight, true, "totalValue");
            _totalRule = UiKit.Box(_stub, "totalRule", UiKit.TopLeft, new Vector2(Side, -12f - Total), new Vector2(Width - 2f * Side, 2f), UiPalette.CreamDim, 0).GetComponent<Image>();
            // the barcode printed at the foot of a ticket: decoration only
            _barcode = UiKit.Node(_stub, "barcode", UiKit.Bottom, new Vector2(0f, 9f), new Vector2(172f, 16f));
            int x = 0;
            foreach (int w in new[] { 3, 1, 1, 2, 4, 1, 2, 1, 3, 1, 1, 2, 2, 4, 1, 1, 3, 2, 1, 1, 4, 1, 2, 3, 1, 1, 2, 1, 3, 1, 2, 1, 1, 3 })
            {
                UiKit.Box(_barcode, "b", UiKit.Left, new Vector2(x, 0f), new Vector2(w + 0.5f, 16f), UiPalette.Ink, 0);
                x += w + 3;
            }
        }

        RectTransform Paper(string name, bool stub)
        {
            var rt = UiKit.Node(Root, name, UiKit.Top, Vector2.zero, new Vector2(Width, 100f));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = UiArt.Ticket(stub); img.type = Image.Type.Sliced; img.color = UiKit.Tok(UiPalette.Cream); img.raycastTarget = false;
            return rt;
        }

        /// <param name="earned">Stars to show as shapes; -1 none. The line that says the same in words is left out.</param>
        /// <param name="isStars">True for a line that only says the number of stars.</param>
        /// <param name="cashStart">What a money-earned line begins with; that line becomes the total on the stub.</param>
        /// <param name="verdict">1 passed, -1 failed, 0 neither.</param>
        public void Fill(string title, string body, int earned, Func<string, bool> isStars, string cashStart, int verdict, float canvasHeight)
        {
            HudKit.Set(_title, title);
            _icon.sprite = UiArt.Icon(verdict > 0 ? UiIcon.Check : verdict < 0 ? UiIcon.Cross : UiIcon.Ticket);

            _top.Clear(); _bottom.Clear(); string total = null; bool after = false;
            foreach (var line in body.Split('\n'))
                foreach (var piece in line.Split(new[] { "   " }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var s = piece.Trim();
                    if (s.Length == 0 || earned >= 0 && isStars(s)) continue;
                    if (total == null && cashStart.Length > 0 && s.StartsWith(cashStart, StringComparison.Ordinal)) { total = s; after = true; continue; }
                    // what follows the money and says no "label: value" goes on the stub
                    if (after && Split(s) < 0) _bottom.Add(s); else _top.Add(s);
                }

            bool stars = earned >= 0;
            _stars.gameObject.SetActive(stars);
            for (int i = 0; stars && i < Stars; i++) { _star[i].enabled = i < earned; _starRim[i].color = UiKit.Tok(i < earned ? UiPalette.Ink : UiPalette.MutedOnCream); }

            // rows shrink on a short canvas instead of leaving it
            int lines = 0; foreach (var s in _top) lines += Lines(s); foreach (var s in _bottom) lines += Lines(s);
            float fixedHeight = Head + (stars ? StarRow : 0f) + 14f + 14f + (total != null ? Total + 6f : 0f) + 30f;
            float step = Mathf.Clamp(Mathf.Floor((canvasHeight - 40f - fixedHeight) / Mathf.Max(1, lines)), 17f, 27f);
            int font = step >= 25f ? 17 : step >= 21f ? 15 : 14;

            int used = 0;
            float y = -Head - (stars ? StarRow : 0f) - 6f;
            foreach (var s in _top) y = Place(used++, _paper, s, y, step, font);
            float paper = -y + 14f;
            float foot = -12f;
            _totalLabel.gameObject.SetActive(total != null); _totalValue.gameObject.SetActive(total != null); _totalRule.gameObject.SetActive(total != null);
            if (total != null)
            {
                int at = Split(total);
                HudKit.Set(_totalLabel, at < 0 ? total : total.Substring(0, at).Trim());
                HudKit.Set(_totalValue, at < 0 ? "" : total.Substring(at + 1).Trim());
                foot -= Total + 6f;
            }
            foreach (var s in _bottom) foot = Place(used++, _stub, s, foot, step, font);
            float stubHeight = -foot + 30f;
            for (int i = used; i < _rows.Count; i++) { _rows[i].Label.gameObject.SetActive(false); _rows[i].Value.gameObject.SetActive(false); _rows[i].Rule.gameObject.SetActive(false); }

            _paper.sizeDelta = new Vector2(Width, paper);
            _stub.sizeDelta = new Vector2(Width, stubHeight); _stub.anchoredPosition = new Vector2(0f, -paper);
            Root.sizeDelta = new Vector2(Width, paper + stubHeight);
        }

        static int Lines(string s) => Split(s) < 0 && s.Length > 52 ? 2 : 1;

        /// <summary>Where the colon of a "label: value" line is; -1 for a sentence.</summary>
        static int Split(string s)
        {
            int at = s.IndexOf(": ", StringComparison.Ordinal);
            if (at >= 0) return at;
            at = s.IndexOf('：');
            return at >= 0 ? at : -1;
        }

        float Place(int i, RectTransform parent, string s, float y, float step, int font)
        {
            if (i == _rows.Count)
                _rows.Add(new Row
                {
                    Label = UiKit.Text(parent, UiKit.TopLeft, Vector2.zero, new Vector2(10f, 10f), UiFace.Regular, 17, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, true, "label"),
                    Value = UiKit.Text(parent, UiKit.TopRight, Vector2.zero, new Vector2(10f, 10f), UiFace.Bold, 17, UiPalette.Ink, TextAnchor.MiddleRight, true, "value"),
                    Rule = UiKit.Box(parent, "rule", UiKit.TopLeft, Vector2.zero, new Vector2(Width - 2f * Side, 1f), UiPalette.CreamDim, 0).GetComponent<Image>()
                });
            var r = _rows[i];
            if (r.Label.transform.parent != parent) { r.Label.transform.SetParent(parent, false); r.Value.transform.SetParent(parent, false); r.Rule.transform.SetParent(parent, false); }
            int at = Split(s);
            float height = step * Lines(s), full = Width - 2f * Side;
            float valueWidth = at < 0 ? 0f : s.Length - at > 16 ? full * 0.45f : full * 0.34f;
            r.Label.gameObject.SetActive(true); r.Value.gameObject.SetActive(at >= 0); r.Rule.gameObject.SetActive(at >= 0);
            r.Label.fontSize = font; r.Label.resizeTextMaxSize = font; r.Label.resizeTextMinSize = 12;
            r.Value.fontSize = font; r.Value.resizeTextMaxSize = font; r.Value.resizeTextMinSize = 12;
            r.Label.alignment = at < 0 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            r.Label.color = UiKit.Tok(at < 0 ? UiPalette.Ink : UiPalette.MutedOnCream);
            r.Label.rectTransform.anchoredPosition = new Vector2(Side, y);
            r.Label.rectTransform.sizeDelta = new Vector2(at < 0 ? full : full - valueWidth - 8f, height);
            HudKit.Set(r.Label, at < 0 ? s : s.Substring(0, at).Trim());
            if (at >= 0)
            {
                r.Value.rectTransform.anchoredPosition = new Vector2(-Side, y); r.Value.rectTransform.sizeDelta = new Vector2(valueWidth, height);
                HudKit.Set(r.Value, s.Substring(at + 1).Trim());
                r.Rule.rectTransform.anchoredPosition = new Vector2(Side, y - height + 1f);
            }
            return y - height;
        }
    }
}
