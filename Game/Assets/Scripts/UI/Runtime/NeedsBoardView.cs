using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03 / F-080: uGUI Needs Board on the right of the screen: header, up to NeedsBoardModel.MaxRows rows (passenger and need, who can help),
    /// "+N more" and an empty line. Rows for the local player's station are drawn in the accent colour. CANDIDATE look, awaiting visual approval.
    /// </summary>
    public sealed class NeedsBoardView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public NeedsBoardModel Model { get; private set; }
        Func<string, string> _t; int _seen = -1; ColorVisionMode _seenVision;
        Text _title, _empty, _more; readonly Text[] _main = new Text[NeedsBoardModel.MaxRows], _sub = new Text[NeedsBoardModel.MaxRows];

        public static NeedsBoardView Create(Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            var panel = HudCatalogue.NeedsBoard;
            var root = HudUi.CreateCanvas("NeedsBoard", parent, overlay, 7, out var canvas);
            var v = root.gameObject.AddComponent<NeedsBoardView>(); v.Canvas = canvas; v._t = translate ?? throw new ArgumentNullException(nameof(translate)); v.Model = new NeedsBoardModel();
            var plate = HudUi.AddPlate(root, "Plate", panel.Plate, UiTokens.Surface); HudUi.PlaceRight(plate.rectTransform, panel.Plate);       // the board sits on the right: keep it on a narrow screen
            foreach (var e in panel.Elements)
            {
                var t = HudUi.AddText(root, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleLeft);
                HudUi.PlaceRight(t.rectTransform, e.Rect);
                if (e.Id == "needs.title") v._title = t; else if (e.Id == "needs.empty") v._empty = t; else if (e.Id == "needs.more") v._more = t;
                else for (int i = 0; i < NeedsBoardModel.MaxRows; i++) { if (e.Id == "needs.row" + i + ".main") v._main[i] = t; else if (e.Id == "needs.row" + i + ".sub") v._sub[i] = t; }
            }
            v._title.text = v._t("hud.needs.title"); v.Refresh(); return v;
        }

        /// <summary>Call after Model.Update(...) (or every frame; it only redraws when the model changed).</summary>
        public void Refresh()
        {
            if (_seen == Model.Version && _seenVision == ColorVisionPalette.Mode) return; _seen = Model.Version; _seenVision = ColorVisionPalette.Mode;
            _empty.gameObject.SetActive(Model.IsEmpty); if (Model.IsEmpty) _empty.text = _t("hud.needs.empty");
            for (int i = 0; i < NeedsBoardModel.MaxRows; i++)
            {
                bool on = i < Model.Rows.Count; _main[i].gameObject.SetActive(on); _sub[i].gameObject.SetActive(on);
                if (!on) continue;
                var r = Model.Rows[i];
                _main[i].text = (r.Urgency == NeedsUrgency.High && ColorVisionPalette.WantsNonColourCues ? ColorVisionPalette.UrgentMark : "") + string.Format(_t("hud.needs.row"), r.PassengerId, _t(r.NeedLabelKey));   // F05: urgent is not colour alone in a colour-blind mode
                _main[i].color = HudUi.Tok(r.ForMyStation ? UiTokens.Accent : r.Urgency == NeedsUrgency.High ? UiTokens.Danger : UiTokens.Text);
                _sub[i].text = string.Format(_t("hud.needs.helper"), _t(r.HelperRoleKey));
            }
            _more.gameObject.SetActive(Model.Overflow > 0); if (Model.Overflow > 0) _more.text = string.Format(_t("hud.needs.more"), Model.Overflow);
        }
    }
}
