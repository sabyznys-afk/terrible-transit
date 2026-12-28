using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// A station's side board as a departure board: an amber title on a dark strip (when the text has one) and the lines under it;
    /// a list of "name: value" lines is set in two columns. The panel is as tall as its text, up to what the caller allows.
    /// </summary>
    public sealed class HudBoard
    {
        public RectTransform Root { get; }
        public RectTransform Shadow { get; }
        readonly Text _title, _body, _values;
        readonly RectTransform _strip;
        readonly Image _icon;
        string _shown = "";
        float _width = -1f, _height, _wanted;
        bool _headed, _columns;
        int _minFont;

        public HudBoard(RectTransform parent, string name)
        {
            Root = HudKit.Card(parent, name, UiKit.TopLeft, Vector2.zero, new Vector2(380f, 120f));
            Shadow = HudKit.ShadowOf(Root);
            _strip = UiKit.Box(Root, "strip", UiKit.TopLeft, new Vector2(4f, -4f), new Vector2(372f, HudKit.Band - 4f), UiPalette.InkSunken, UiMetrics.RadiusMedium);
            _icon = UiKit.Icon(_strip, UiKit.Left, new Vector2(8f, 0f), 18f, UiIcon.Route, UiPalette.Attention);
            _title = UiKit.Text(Root, UiKit.TopLeft, new Vector2(36f, -5f), new Vector2(330f, HudKit.Band - 6f), UiFace.Sign, 21, UiPalette.Attention, TextAnchor.MiddleLeft, true, "title");
            _title.resizeTextMinSize = 14;
            _body = UiKit.Text(Root, UiKit.TopLeft, new Vector2(12f, -10f), new Vector2(356f, 100f), UiFace.Regular, 15, UiPalette.Cream, TextAnchor.UpperLeft, true, "body");
            _values = UiKit.Text(Root, UiKit.TopRight, new Vector2(-12f, -10f), new Vector2(120f, 100f), UiFace.Bold, 15, UiPalette.Attention, TextAnchor.UpperRight, true, "values");
        }

        /// <summary>Show <paramref name="board"/>. <paramref name="listTitle"/> heads a two column list, <paramref name="otherTitle"/> any other board.</summary>
        public void Place(string board, string listTitle, string otherTitle, Vector2 at, float width, float maxHeight, int minFont)
        {
            bool fresh = board != _shown || width != _width || minFont != _minFont;
            if (fresh)
            {
                _shown = board; _width = width; _minFont = minFont;
                Split(board, listTitle, otherTitle);
                _body.resizeTextMinSize = minFont; _values.resizeTextMinSize = minFont;
                float inner = width - 24f;
                _body.rectTransform.sizeDelta = new Vector2(_columns ? inner - 96f : inner, 100f);
                _values.rectTransform.sizeDelta = new Vector2(92f, 100f);
                _strip.sizeDelta = new Vector2(width - 8f, HudKit.Band - 4f);
                _title.rectTransform.sizeDelta = new Vector2(width - 46f, HudKit.Band - 6f);
                _wanted = (_headed ? HudKit.Band + 4f : 10f) + HudKit.Height(_body, _body.rectTransform.sizeDelta.x) + 12f;
            }
            float height = Mathf.Min(_wanted, maxHeight);
            if (Root.anchoredPosition != at) Root.anchoredPosition = at;
            if (fresh || height != _height)
            {
                _height = height;
                Root.sizeDelta = new Vector2(width, height);
                float top = _headed ? HudKit.Band + 4f : 10f;
                _body.rectTransform.anchoredPosition = new Vector2(12f, -top); _values.rectTransform.anchoredPosition = new Vector2(-12f, -top);
                _body.rectTransform.sizeDelta = new Vector2(_body.rectTransform.sizeDelta.x, height - top - 6f);
                _values.rectTransform.sizeDelta = new Vector2(92f, height - top - 6f);
            }
            UiKit.FitShadow(Shadow, Root);
        }

        /// <summary>The height the panel has now.</summary>
        public float Height => _height;
        /// <summary>The board on show is the two column list under <c>listTitle</c>.</summary>
        public bool HasListTitle => _columns;

        void Split(string board, string listTitle, string otherTitle)
        {
            var lines = board.Split('\n');
            string title = null; var body = new StringBuilder(); var values = new StringBuilder();
            int head = -1;
            for (int i = 0; i < lines.Length && head < 0; i++) if (lines[i] == listTitle || lines[i] == otherTitle) head = i;
            if (head >= 0) title = lines[head];
            bool columns = head >= 0 && title == listTitle;
            for (int i = 0; columns && i < lines.Length; i++) if (i != head && Colon(lines[i]) < 0) columns = false;
            bool first = true;
            for (int i = 0; i < lines.Length; i++)
            {
                if (i == head) continue;
                if (!first) { body.Append('\n'); values.Append('\n'); }
                first = false;
                if (columns) { int c = Colon(lines[i]); body.Append(lines[i], 0, c); values.Append(lines[i].Substring(c + 1).Trim()); }
                else body.Append(lines[i]);
            }
            _headed = title != null; _columns = columns;
            HudKit.Active(_strip, _headed); HudKit.Active(_title, _headed); HudKit.Active(_values, _columns);
            if (_headed) { HudKit.Set(_title, title); _icon.sprite = UiArt.Icon(columns ? UiIcon.Route : UiIcon.People); }
            HudKit.Set(_body, body.ToString());
            if (_columns) HudKit.Set(_values, values.ToString());
        }

        static int Colon(string s)
        {
            int at = s.IndexOf(": ", StringComparison.Ordinal);
            return at >= 0 ? at : s.IndexOf('：');
        }
    }
}
