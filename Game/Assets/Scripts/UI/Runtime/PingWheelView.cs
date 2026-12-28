using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03 / F-023: uGUI ping wheel, eight labelled sectors around the screen centre, shown while the ping key is held. The chosen
    /// sector is told apart by its fill, its size and its sign in the hub, not by colour alone.
    /// LOCAL only: confirming raises PingWheelModel.Requested; there is no network message (a later unit adds it).
    /// </summary>
    public sealed class PingWheelView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public PingWheelModel Model { get; private set; }
        const float Radius = 176f, Hub = 0.3f, IconLift = 29f;
        static readonly UiIcon[] Signs = { UiIcon.Flag, UiIcon.Info, UiIcon.Warning, UiIcon.Health, UiIcon.Pin, UiIcon.Check, UiIcon.Clock, UiIcon.Star };
        GameObject _wheel; Func<string, string> _t; int _shown = int.MinValue;      // never equal to a state, so the first Refresh hides a closed wheel
        readonly Text[] _labels = new Text[PingWheelModel.Sectors]; readonly Image[] _marks = new Image[PingWheelModel.Sectors], _icons = new Image[PingWheelModel.Sectors];
        Image _hubIcon;

        public static PingWheelView Create(PingWheelModel model, Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            var panel = HudCatalogue.PingWheel;
            var root = HudUi.CreateCanvas("PingWheel", parent, overlay, 10, out var canvas);
            var v = root.gameObject.AddComponent<PingWheelView>(); v.Canvas = canvas; v.Model = model ?? throw new ArgumentNullException(nameof(model)); v._t = translate ?? throw new ArgumentNullException(nameof(translate));
            var wrt = UiKit.Stretch(UiKit.Node(root, "Wheel", UiKit.Centre, Vector2.zero, Vector2.zero)); v._wheel = wrt.gameObject;
            v.Build(wrt, panel);
            HudKit.Coverable(root.gameObject);
            v.Refresh(); return v;
        }

        /// <summary>A 1280x800 reference point (from the top left) as an offset from the middle of the screen: the wheel stays centred on any shape.</summary>
        static Vector2 FromMiddle(float x, float y) => new Vector2(x - HudUi.Reference.x / 2f, HudUi.Reference.y / 2f - y);

        void Build(RectTransform wheel, HudPanelSpec panel)
        {
            var centre = FromMiddle(HudCatalogue.PingCx, HudCatalogue.PingCy);
            var shadow = UiKit.Node(wheel, "shadow", UiKit.Centre, centre + new Vector2(0f, -8f), new Vector2(Radius * 2f + 40f, Radius * 2f + 40f)).gameObject.AddComponent<Image>();
            shadow.sprite = UiArt.Soft(64, 24); shadow.type = Image.Type.Simple; shadow.color = new Color(0f, 0f, 0f, 0.3f); shadow.raycastTarget = false;
            UiKit.Disc(wheel, UiKit.Centre, centre, Radius * 2f + 8f, UiKit.Alpha(UiPalette.Line, 0.9f), "rim");
            UiKit.Disc(wheel, UiKit.Centre, centre, Radius * 2f, UiKit.Alpha(UiPalette.Ink, HudKit.Alpha), "Plate");
            for (int i = 0; i < PingWheelModel.Sectors; i++)
            {
                var mark = UiKit.Node(wheel, "Mark" + i, UiKit.Centre, centre, new Vector2(Radius * 2f - 8f, Radius * 2f - 8f));
                mark.localRotation = Quaternion.Euler(0f, 0f, 22f - 45f * i);
                var img = mark.gameObject.AddComponent<Image>(); img.sprite = UiArt.Ring((int)(Hub * 100f)); img.raycastTarget = false;
                img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true; img.fillAmount = 44f / 360f;
                _marks[i] = img;
            }
            UiKit.Disc(wheel, UiKit.Centre, centre, 92f, UiPalette.InkSunken, "hub");
            _hubIcon = UiKit.Icon(wheel, UiKit.Centre, centre, 46f, UiIcon.Signal, UiPalette.Cream, "hubIcon");
            for (int i = 0; i < PingWheelModel.Sectors; i++)
            {
                var e = panel.Elements[i];
                var at = FromMiddle(e.Rect.X + e.Rect.W / 2f, e.Rect.Y + e.Rect.H / 2f);
                _icons[i] = UiKit.Icon(wheel, UiKit.Centre, at + new Vector2(0f, IconLift), 24f, Signs[i], UiPalette.Cream, "icon" + i);
                var t = HudUi.AddText(wheel, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleCenter);
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = UiKit.Centre; rt.anchoredPosition = at;
                UiFontSet.Set(t, UiFace.Bold);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = 16; t.fontSize = 16;
                t.text = _t(PingWheelModel.LabelKey((PingKind)i));
                _labels[i] = t;
            }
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
            if (state == _shown) return;
            bool opened = _shown == -2 || _shown == int.MinValue;
            _shown = state;
            _wheel.SetActive(Model.IsOpen);
            if (!Model.IsOpen) return;
            for (int i = 0; i < PingWheelModel.Sectors; i++)
            {
                bool on = i == Model.Selected;
                if (opened) _labels[i].text = _t(PingWheelModel.LabelKey((PingKind)i));          // the language may have changed
                _marks[i].color = UiKit.Tok(on ? UiPalette.Amber : UiPalette.InkRaised);
                _marks[i].rectTransform.localScale = on ? new Vector3(1.05f, 1.05f, 1f) : Vector3.one;
                _labels[i].color = UiKit.Tok(on ? UiPalette.Ink : UiTokens.Text);
                _icons[i].color = UiKit.Tok(on ? UiPalette.Ink : UiPalette.Cream);
            }
            _hubIcon.sprite = UiArt.Icon(Model.Selected < 0 ? UiIcon.Signal : Signs[Model.Selected]);
            _hubIcon.color = UiKit.Tok(Model.Selected < 0 ? UiPalette.Muted : UiPalette.Amber);
        }
    }
}
