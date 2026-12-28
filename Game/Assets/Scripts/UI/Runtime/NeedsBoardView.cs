using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03 / F-080: uGUI Needs Board on the right of the screen as a station sign: header band, up to NeedsBoardModel.MaxRows rows
    /// (passenger and need, who can help), "+N more" and an empty line. A row for the local player's station has an arrow and the
    /// accent colour, an urgent one a warning sign. The card is as tall as what it says.
    /// </summary>
    public sealed class NeedsBoardView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public NeedsBoardModel Model { get; private set; }
        Func<string, string> _t; int _seen = -1; ColorVisionMode _seenVision;
        Text _title, _empty, _more; readonly Text[] _main = new Text[NeedsBoardModel.MaxRows], _sub = new Text[NeedsBoardModel.MaxRows];
        readonly Image[] _marks = new Image[NeedsBoardModel.MaxRows];
        Image _emptyMark;
        RectTransform _plate, _shadow;
        HudRect _box;
        static NeedsBoardView _last;

        /// <summary>How far down the board on screen reaches, from the top of the screen; 0 when it is not shown.</summary>
        public static float ShownBottom => _last != null && _last.Canvas.enabled && _last.isActiveAndEnabled ? _last._box.Y + _last._plate.sizeDelta.y : 0f;

        public static NeedsBoardView Create(Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            var panel = HudCatalogue.NeedsBoard;
            var root = HudUi.CreateCanvas("NeedsBoard", parent, overlay, 7, out var canvas);
            var v = root.gameObject.AddComponent<NeedsBoardView>(); v.Canvas = canvas; v._t = translate ?? throw new ArgumentNullException(nameof(translate)); v.Model = new NeedsBoardModel();
            v.Build(root, panel);
            HudKit.Coverable(root.gameObject);
            _last = v;
            v._title.text = v._t("hud.needs.title"); v.Refresh(); return v;
        }

        void Build(RectTransform root, HudPanelSpec panel)
        {
            _box = panel.Plate;
            float right = HudUi.Reference.x - _box.X - _box.W;          // the board sits on the right: keep it there on a narrow screen
            _plate = HudKit.Card(root, "Plate", UiKit.TopRight, new Vector2(-right, -_box.Y), new Vector2(_box.W, _box.H));
            _shadow = HudKit.ShadowOf(_plate);
            HudKit.SignBand(_plate, UiIcon.People);
            foreach (var e in panel.Elements)
            {
                var t = HudUi.AddText(root, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleLeft);
                HudUi.PlaceRight(t.rectTransform, e.Rect);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = t.fontSize;
                if (e.Id == "needs.title") { _title = t; UiFontSet.Set(t, UiFace.Sign); t.fontSize = t.resizeTextMaxSize = 21; }
                else if (e.Id == "needs.empty") { _empty = t; _emptyMark = Mark(root, e.Rect, UiIcon.Check, UiPalette.Muted, "emptyMark"); }
                else if (e.Id == "needs.more") _more = t;
                else for (int i = 0; i < NeedsBoardModel.MaxRows; i++)
                {
                    if (e.Id == "needs.row" + i + ".main") { _main[i] = t; UiFontSet.Set(t, UiFace.Bold); _marks[i] = Mark(root, e.Rect, UiIcon.Warning, UiPalette.Cream, "mark" + i); }
                    else if (e.Id == "needs.row" + i + ".sub") _sub[i] = t;
                }
            }
        }

        static Image Mark(RectTransform root, HudRect row, UiIcon icon, uint colour, string name)
        {
            var img = UiKit.Icon(root, UiKit.TopLeft, Vector2.zero, 18f, icon, colour, name);
            HudUi.PlaceRight(img.rectTransform, new HudRect((int)row.X - 24, (int)row.Y + 3, 18, 18));
            return img;
        }

        /// <summary>Call after Model.Update(...) (or every frame; it only redraws when the model changed).</summary>
        public void Refresh()
        {
            if (_seen == Model.Version && _seenVision == ColorVisionPalette.Mode) return; _seen = Model.Version; _seenVision = ColorVisionPalette.Mode;
            _empty.gameObject.SetActive(Model.IsEmpty); _emptyMark.gameObject.SetActive(Model.IsEmpty); if (Model.IsEmpty) _empty.text = _t("hud.needs.empty");
            float bottom = _empty.rectTransform.sizeDelta.y - _empty.rectTransform.anchoredPosition.y;
            for (int i = 0; i < NeedsBoardModel.MaxRows; i++)
            {
                bool on = i < Model.Rows.Count; _main[i].gameObject.SetActive(on); _sub[i].gameObject.SetActive(on);
                _marks[i].gameObject.SetActive(on && (Model.Rows[i].ForMyStation || Model.Rows[i].Urgency == NeedsUrgency.High));
                if (!on) continue;
                var r = Model.Rows[i];
                _main[i].text = (r.Urgency == NeedsUrgency.High && ColorVisionPalette.WantsNonColourCues ? ColorVisionPalette.UrgentMark : "") + string.Format(_t("hud.needs.row"), r.PassengerId, _t(r.NeedLabelKey));   // F05: urgent is not colour alone in a colour-blind mode
                _main[i].color = HudUi.Tok(r.ForMyStation ? UiTokens.Accent : r.Urgency == NeedsUrgency.High ? UiTokens.Danger : UiTokens.Text);
                _marks[i].sprite = UiArt.Icon(r.Urgency == NeedsUrgency.High ? UiIcon.Warning : UiIcon.Right);
                _marks[i].color = _main[i].color;
                _sub[i].text = string.Format(_t("hud.needs.helper"), _t(r.HelperRoleKey));
                bottom = _sub[i].rectTransform.sizeDelta.y - _sub[i].rectTransform.anchoredPosition.y;
            }
            _more.gameObject.SetActive(Model.Overflow > 0);
            if (Model.Overflow > 0) { _more.text = string.Format(_t("hud.needs.more"), Model.Overflow); bottom = _more.rectTransform.sizeDelta.y - _more.rectTransform.anchoredPosition.y; }
            _plate.sizeDelta = new Vector2(_box.W, bottom + 10f - _box.Y);
            UiKit.FitShadow(_shadow, _plate);
        }
    }
}
