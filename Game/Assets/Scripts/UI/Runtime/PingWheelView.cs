using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03 / F-023: uGUI ping wheel, eight labelled sectors around the screen centre, shown while the ping key is held. Square plate (no round sprite yet).
    /// LOCAL only: confirming raises PingWheelModel.Requested; there is no network message (a later unit adds it). CANDIDATE look, awaiting visual approval.
    /// </summary>
    public sealed class PingWheelView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public PingWheelModel Model { get; private set; }
        RectTransform _root; GameObject _wheel; Func<string, string> _t; int _shown = int.MinValue;      // never equal to a state, so the first Refresh hides a closed wheel
        readonly Text[] _labels = new Text[PingWheelModel.Sectors]; readonly Image[] _marks = new Image[PingWheelModel.Sectors];

        public static PingWheelView Create(PingWheelModel model, Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            var panel = HudCatalogue.PingWheel;
            var root = HudUi.CreateCanvas("PingWheel", parent, overlay, 10, out var canvas);
            var v = root.gameObject.AddComponent<PingWheelView>(); v.Canvas = canvas; v._root = root; v.Model = model ?? throw new ArgumentNullException(nameof(model)); v._t = translate ?? throw new ArgumentNullException(nameof(translate));
            var wheel = new GameObject("Wheel", typeof(RectTransform)); wheel.transform.SetParent(root, false); v._wheel = wheel;
            var wrt = (RectTransform)wheel.transform; wrt.anchorMin = Vector2.zero; wrt.anchorMax = Vector2.one; wrt.offsetMin = wrt.offsetMax = Vector2.zero;
            HudUi.AddPlate(wrt, "Plate", panel.Plate, UiTokens.Surface);
            for (int i = 0; i < PingWheelModel.Sectors; i++)
            {
                var e = panel.Elements[i];
                v._marks[i] = HudUi.AddPlate(wrt, "Mark" + i, e.Rect, UiTokens.Accent); v._marks[i].color = new Color(HudUi.Tok(UiTokens.Accent).r, HudUi.Tok(UiTokens.Accent).g, HudUi.Tok(UiTokens.Accent).b, 0f);
                v._labels[i] = HudUi.AddText(wrt, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleCenter);
                v._labels[i].text = v._t(PingWheelModel.LabelKey((PingKind)i));
            }
            v.Refresh(); return v;
        }

        /// <summary>Pointer position in screen pixels -> aim. The wheel centre is found from the canvas scale (overlay canvas).</summary>
        public void AimFromPointer(Vector2 screenPoint)
        {
            float k = Canvas.scaleFactor <= 0f ? 1f : Canvas.scaleFactor;
            var centre = new Vector2(Canvas.pixelRect.width * 0.5f + (HudCatalogue.PingCx - HudUi.Reference.x * 0.5f) * k, Canvas.pixelRect.height * 0.5f - (HudCatalogue.PingCy - HudUi.Reference.y * 0.5f) * k);
            var d = (screenPoint - centre) / (HudCatalogue.PingOuterR * k);
            Model.Aim(d.x, d.y);
        }

        /// <summary>Call every frame; redraws only when the open state or the selection changed.</summary>
        public void Refresh()
        {
            int state = Model.IsOpen ? Model.Selected : -2;
            if (state == _shown) return; _shown = state;
            _wheel.SetActive(Model.IsOpen);
            for (int i = 0; i < PingWheelModel.Sectors; i++)
            {
                var c = HudUi.Tok(UiTokens.Accent); _marks[i].color = new Color(c.r, c.g, c.b, i == Model.Selected ? 0.35f : 0f);
                _labels[i].color = HudUi.Tok(i == Model.Selected ? UiTokens.Accent : UiTokens.Text);
            }
        }
    }
}
