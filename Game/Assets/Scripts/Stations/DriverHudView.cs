using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Stations
{
    /// <summary>
    /// uGUI view bound to DriverHudModel: a speed instrument at the bottom left (arc dial with a large number, a round speed-limit
    /// sign, the gear, and warnings beside the dial). Built from code, 1280x800 reference layout, every string via ILocalization keys.
    /// In <see cref="Compact"/> mode the instrument's plate is drawn by the shift HUD under it (<see cref="InstrumentRect"/>).
    /// </summary>
    public sealed class DriverHudView : MonoBehaviour
    {
        public static readonly Vector2 Reference = new Vector2(1280f, 800f);
        /// <summary>The instrument's plate, in reference units from the bottom left corner.</summary>
        public static readonly Rect InstrumentRect = new Rect(16f, 16f, 320f, 152f);
        /// <summary>The small instrument a player gets: speed and limit only, wider while a warning stands beside them.</summary>
        public const float SmallWidth = 184f, SmallWarnWidth = 264f, SmallHeight = 108f;
        const float SmallColumnX = 116f, SmallColumnW = 156f, SmallDial = 92f, SmallSign = 48f, SmallDialX = 64f, SmallDialY = 70f;
        /// <summary>Height one warning box and its gap take beside the dial.</summary>
        public const float CompactWarningStep = 68f;
        public sealed class Element { public Text Text; public Func<DriverHudModel, HudLine> Source; public HudLine Current; }

        const int Speed = 0, Limit = 1, Profile = 2, NextStop = 3, Over = 4, Near = 5, Degraded = 6, Gear = 7, GearAlert = 8, Doors = 9;
        static readonly int[] Warnings = { Over, Near, Degraded, GearAlert };
        const float DialX = 92f, DialY = 92f, DialSize = 132f, ColumnX = 168f, ColumnW = 160f, SignSize = 60f;
        const float ArcSpan = 0.75f;          // 270 degrees, open at the bottom
        bool _small; int _warnings;
        RectTransform _dial, _unitRect, _doorPlate; string _doorWords;

        /// <summary>Set for a played game: the instrument takes about half the room, the numbers stay large.</summary>
        public bool Small
        {
            get => _small;
            set { if (_small == value) return; _small = value; Arrange(); }
        }
        /// <summary>False keeps "doors closed" off the screen where the doors are of no interest; any other door state is always shown.</summary>
        public bool ClosedDoorShown = true;
        /// <summary>The plate the instrument needs now, in reference units from the bottom left corner.</summary>
        public Rect PlateRect => !_small ? InstrumentRect
            : new Rect(InstrumentRect.x, InstrumentRect.y, _warnings > 0 ? SmallWarnWidth : SmallWidth, SmallHeight);
        float DialCentreX => _small ? SmallDialX : DialX;
        float DialCentreY => _small ? SmallDialY : DialY;
        float Diameter => _small ? SmallDial : DialSize;
        float SignDiameter => _small ? SmallSign : SignSize;

        ILocalization _loc; readonly List<Element> _elements = new List<Element>();
        readonly string[] _templates = new string[10]; readonly object[][] _args = new object[10][];
        readonly Image[] _backs = new Image[10];
        Image _arc, _card; RectTransform _tick, _sign; Text _unit; string _unitTemplate;
        int _speed = int.MinValue, _limit = int.MinValue; SpeedState _state = (SpeedState)(-1); ColorVisionMode _vision;
        public Canvas Canvas { get; private set; }
        /// <summary>
        /// Set when another layer already shows the next stop: the handling profile and next-stop lines, which would lie
        /// across its panels, stay hidden, and the warnings stand beside the dial on that layer's instrument plate.
        /// </summary>
        public bool Compact
        {
            get => _compact;
            set
            {
                _compact = value;
                _card.enabled = !value;
                foreach (int i in Warnings)
                {
                    if (!value || i >= _elements.Count) continue;
                    var t = _elements[i].Text;
                    t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = Vector2.zero; t.alignment = TextAnchor.MiddleLeft;
                    t.color = UiKit.Tok(UiPalette.Ink); UiFontSet.Set(t, UiFace.Bold);
                    t.fontSize = 15; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 15;
                }
            }
        }
        bool _compact;
        public IReadOnlyList<Element> Elements => _elements;

        /// <param name="overlay">true: screen-space overlay scaled to 1280x800 reference. false: world-space canvas of exactly 1280x800 units (dashboard / tests).</param>
        public static DriverHudView Create(ILocalization loc, Transform parent = null, bool overlay = true)
        {
            var go = new GameObject("DriverHud", typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false);
            var v = go.AddComponent<DriverHudView>(); v._loc = loc ?? throw new ArgumentNullException(nameof(loc));
            var c = go.AddComponent<Canvas>(); v.Canvas = c;
            var rt = (RectTransform)go.transform;
            if (overlay)
            {
                c.renderMode = RenderMode.ScreenSpaceOverlay; var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = Reference; s.matchWidthOrHeight = 0.5f;
            }
            else { c.renderMode = RenderMode.WorldSpace; rt.sizeDelta = Reference; rt.localScale = Vector3.one * 0.001f; }
            v.Build(rt); return v;
        }

        void Build(RectTransform root)
        {
            int[] f = UiTokens.FontSizes; int[] sp = UiTokens.Spacing;
            // the instrument: plate (standalone only), dial track and value arc, the limit mark and the limit sign
            _card = UiKit.Box(root, "Instrument", UiKit.BottomLeft, InstrumentRect.position, InstrumentRect.size, UiKit.Alpha(UiPalette.Ink, HudKit.Alpha), UiMetrics.RadiusLarge).GetComponent<Image>();
            var dial = _dial = UiKit.Node(root, "Dial", UiKit.BottomLeft, new Vector2(DialX - DialSize / 2f, DialY - DialSize / 2f), new Vector2(DialSize, DialSize));
            Arc(dial, "Track", UiPalette.Line).fillAmount = ArcSpan;
            _arc = Arc(dial, "Value", UiPalette.Cream); _arc.fillAmount = 0f;
            _tick = UiKit.Box(dial, "LimitMark", UiKit.Centre, Vector2.zero, new Vector2(4f, 18f), UiPalette.Attention, 0);
            _sign = UiKit.Node(root, "LimitSign", UiKit.BottomLeft, Vector2.zero, new Vector2(SignSize, SignSize));
            UiKit.Disc(_sign, UiKit.Centre, Vector2.zero, SignSize, UiTokens.Danger, "rim");
            UiKit.Disc(_sign, UiKit.Centre, Vector2.zero, SignSize - 14f, UiPalette.Cream, "face");
            _unit = UiKit.Text(root, UiKit.BottomLeft, new Vector2(DialX - 32f, 50f), new Vector2(64f, 20f), UiFace.Bold, 14, UiPalette.Muted, TextAnchor.MiddleCenter, true, "unit");
            _unitRect = _unit.rectTransform;

            // bottom-left: speed (big) and limit
            Add(root, UiKit.BottomLeft, new Vector2(DialX - 50f, 70f), new Vector2(100, 66), UiFace.SignHeavy, 50, UiTokens.Text, TextAnchor.MiddleCenter, m => m.SpeedLine);
            Add(root, UiKit.BottomLeft, Vector2.zero, new Vector2(46, 40), UiFace.SignHeavy, 28, UiPalette.Ink, TextAnchor.MiddleCenter, m => m.LimitLine);
            // one short number each: never dropped for a face with taller lines (the Chinese one is taller than these boxes)
            _elements[Speed].Text.verticalOverflow = _elements[Limit].Text.verticalOverflow = VerticalWrapMode.Overflow;
            // top-left: handling profile; top-right: next stop
            Add(root, new Vector2(0, 1), new Vector2(sp[6], -sp[6]), new Vector2(420, 32), UiFace.Regular, f[3], UiTokens.TextMuted, TextAnchor.UpperLeft, m => m.ProfileLine);
            Add(root, new Vector2(1, 1), new Vector2(-sp[6], -sp[6]), new Vector2(420, 32), UiFace.Regular, f[3], UiTokens.Accent, TextAnchor.UpperRight, m => m.NextStopLine);
            // warnings: top centre when the view stands alone, beside the dial on the shift screen
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6]), new Vector2(560, 40), UiFace.Bold, f[4], UiTokens.Danger, TextAnchor.UpperCenter, m => m.OverLimitLine, UiTokens.Danger);
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6]), new Vector2(560, 40), UiFace.Bold, f[4], UiTokens.Accent, TextAnchor.UpperCenter, m => m.NearLimitLine, UiPalette.Amber);
            Add(root, new Vector2(0.5f, 1), new Vector2(0, -sp[7] - sp[6] - 44), new Vector2(560, 40), UiFace.Bold, f[4], UiTokens.Danger, TextAnchor.UpperCenter, m => m.DegradedLine, UiTokens.Danger);
            // the gear of a manual box in the dial's gap (calm), or the stall / redline alert with the warnings
            Add(root, UiKit.BottomLeft, new Vector2(DialX - 46f, 24f), new Vector2(92, 24), UiFace.Bold, f[2], UiTokens.Accent, TextAnchor.MiddleCenter, m => m.GearLine);
            Add(root, UiKit.BottomLeft, new Vector2(DialX - 46f, 24f), new Vector2(92, 24), UiFace.Bold, f[2], UiTokens.Danger, TextAnchor.MiddleCenter, m => m.GearAlertLine, UiTokens.Danger);
            _doorPlate = UiKit.Box(root, "DoorPlate", UiKit.BottomLeft, Vector2.zero, new Vector2(0f, 28f), UiKit.Alpha(UiPalette.Ink, HudKit.Alpha), UiMetrics.RadiusSmall);
            _doorPlate.gameObject.SetActive(false);
            // the doors, along the bottom edge beside the instrument (the minimap stands above it), outlined so that it reads over the road
            Add(root, UiKit.BottomLeft, new Vector2(InstrumentRect.xMax + 10f, 6f), new Vector2(420f, 26f), UiFace.Bold, f[2], UiTokens.Accent, TextAnchor.LowerLeft, m => m.DoorLine);
            _elements[Doors].Text.verticalOverflow = VerticalWrapMode.Overflow;
            _elements[Doors].Text.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            PlaceSign(true); Scale(0, 0);
        }

        // the two sizes of the instrument: only places and sizes differ
        void Arrange()
        {
            _dial.sizeDelta = new Vector2(Diameter, Diameter);
            _dial.anchoredPosition = new Vector2(DialCentreX - Diameter / 2f, DialCentreY - Diameter / 2f);
            _unitRect.anchoredPosition = new Vector2(DialCentreX - 32f, _small ? 40f : 50f);
            var speed = _elements[Speed].Text;
            speed.rectTransform.anchoredPosition = _small ? new Vector2(SmallDialX - 36f, 56f) : new Vector2(DialX - 50f, 70f);
            speed.rectTransform.sizeDelta = _small ? new Vector2(72f, 44f) : new Vector2(100f, 66f);
            speed.fontSize = _small ? 36 : 50;
            _elements[Limit].Text.fontSize = _small ? 24 : 28;
            _sign.sizeDelta = new Vector2(SignDiameter, SignDiameter);
            foreach (RectTransform part in _sign) part.sizeDelta = Vector2.one * (part.name == "rim" ? SignDiameter : SignDiameter - (_small ? 12f : 14f));
            foreach (int i in new[] { Gear, GearAlert })
                if (!_compact || i == Gear) _elements[i].Text.rectTransform.anchoredPosition = new Vector2(DialCentreX - 46f, _small ? 19f : 24f);
            _elements[Doors].Text.rectTransform.anchoredPosition = new Vector2((_small ? InstrumentRect.x + SmallWarnWidth : InstrumentRect.xMax) + 10f, 6f);
            _speed = int.MinValue;          // the limit mark sits on the dial's new circle
        }

        static Image Arc(RectTransform dial, string name, uint colour)
        {
            var rt = UiKit.Stretch(UiKit.Node(dial, name, UiKit.Centre, Vector2.zero, Vector2.zero));
            rt.localRotation = Quaternion.Euler(0f, 0f, -45f);           // the 270 degrees start at the lower left
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = UiArt.Ring(82); img.color = UiKit.Tok(colour); img.raycastTarget = false;
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Bottom; img.fillClockwise = true;
            return img;
        }

        void Add(RectTransform root, Vector2 anchor, Vector2 pos, Vector2 size, UiFace face, int fontSize, uint color, TextAnchor align, Func<DriverHudModel, HudLine> src, uint? warning = null)
        {
            if (warning.HasValue)
            {
                var brt = UiKit.Box(root, "warn" + _elements.Count, UiKit.BottomLeft, Vector2.zero, new Vector2(ColumnW, CompactWarningStep - 4f), warning.Value, UiMetrics.RadiusMedium);
                UiKit.Icon(brt, UiKit.Left, new Vector2(6f, 0f), 20f, UiIcon.Warning, UiPalette.Ink);
                _backs[_elements.Count] = brt.GetComponent<Image>(); brt.gameObject.SetActive(false);
            }
            var rt = UiKit.Node(root, "t" + _elements.Count, anchor, pos, size);
            var t = rt.gameObject.AddComponent<Text>(); UiFontSet.Set(t, face); t.fontSize = fontSize; t.color = UiKit.Tok(color); t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false; t.supportRichText = false;
            _elements.Add(new Element { Text = t, Source = src });
        }

        /// <summary>The line's text, formatted again only when the words or the numbers changed.</summary>
        void Write(int i, Text t, HudLine l)
        {
            string template = _loc.T(l.Key);
            if (ReferenceEquals(_templates[i], template) && Same(_args[i], l.Args)) return;
            _templates[i] = template; _args[i] = l.Args;
            if (i == Speed || i == Limit) { t.text = l.Args.Length > 0 ? l.Args[0].ToString() : ""; return; }     // the dial and the sign show the number alone
            var args = (object[])l.Args.Clone();
            if (l.Key == "hud.driver.profile") for (int a = 0; a < args.Length; a++) if (args[a] is string k) args[a] = _loc.T(k);   // profile arg is itself a key
            try { t.text = string.Format(template, args); } catch (FormatException) { t.text = "[" + l.Key + "]"; }
        }

        static bool Same(object[] a, object[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!Equals(a[i], b[i])) return false;
            return true;
        }

        void PlaceSign(bool centred)
        {
            var plate = PlateRect;
            var at = new Vector2(_small ? (SmallColumnX + InstrumentRect.x + SmallWidth) / 2f : ColumnX + ColumnW / 2f, centred ? DialCentreY : plate.yMax - 8f - SignDiameter / 2f);
            var sign = at - new Vector2(SignDiameter, SignDiameter) / 2f;
            if (_sign.anchoredPosition == sign) return;
            _sign.anchoredPosition = sign;
            var t = _elements[Limit].Text.rectTransform; t.anchoredPosition = at - t.sizeDelta / 2f;
        }

        void Scale(int speed, int limit)
        {
            float max = limit > 0 ? Mathf.Ceil(limit * 1.5f / 10f) * 10f : 100f;
            _arc.fillAmount = ArcSpan * Mathf.Clamp01(speed / max);
            bool marked = limit > 0;
            if (_tick.gameObject.activeSelf != marked) _tick.gameObject.SetActive(marked);
            if (!marked) return;
            float compass = (225f + 270f * limit / max) * Mathf.Deg2Rad, r = Diameter / 2f - (_small ? 4f : 6f);
            _tick.anchoredPosition = new Vector2(Mathf.Sin(compass), Mathf.Cos(compass)) * r;
            _tick.localRotation = Quaternion.Euler(0f, 0f, -compass * Mathf.Rad2Deg);
        }

        /// <summary>Refresh from the model. Lines with an empty source (inactive warnings) are hidden.</summary>
        public void Render(DriverHudModel m)
        {
            int warnings = 0;
            for (int i = 0; i < _elements.Count; i++)
            {
                var e = _elements[i];
                e.Current = e.Source(m); bool on = !e.Current.IsEmpty;
                if (_compact && (i == Profile || i == NextStop)) on = false;
                if (i == Doors && !ClosedDoorShown && e.Current.Key == "hud.door.closed") on = false;
                if (e.Text.gameObject.activeSelf != on) e.Text.gameObject.SetActive(on);
                if (!on) continue;
                Write(i, e.Text, e.Current);
                if (i == Over || i == Near || i == Degraded || i == GearAlert) warnings++;
            }
            // the door line's plate is as wide as its words
            var door = _elements[Doors].Text;
            HudKit.Active(_doorPlate, door.gameObject.activeSelf);
            if (door.gameObject.activeSelf)
            {
                if (_doorWords != door.text) { _doorWords = door.text; _doorPlate.sizeDelta = new Vector2(Mathf.Min(door.rectTransform.sizeDelta.x, UiKit.Width(door)) + 16f, 28f); }
                var under = door.rectTransform.anchoredPosition + new Vector2(-8f, -3f);
                if (_doorPlate.anchoredPosition != under) _doorPlate.anchoredPosition = under;
            }

            string unit = _loc.T("hud.speed.unit");
            if (!ReferenceEquals(unit, _unitTemplate)) { _unitTemplate = unit; _unit.text = unit; }

            if (m.SpeedKph != _speed || m.SpeedLimitKph != _limit) { _speed = m.SpeedKph; _limit = m.SpeedLimitKph; Scale(_speed, _limit); }
            if (m.SpeedState != _state || _vision != ColorVisionPalette.Mode)
            {
                _state = m.SpeedState; _vision = ColorVisionPalette.Mode;
                _arc.color = UiKit.Tok(_state == SpeedState.Over ? UiTokens.Danger : _state == SpeedState.Near ? UiTokens.Accent : UiTokens.Text);
                _elements[Speed].Text.color = _arc.color;
            }

            // one warning stands under the limit sign; two or more take its place
            _warnings = warnings;
            bool sign = !_compact || warnings < 2;
            if (_sign.gameObject.activeSelf != sign) _sign.gameObject.SetActive(sign);
            if (!sign) _elements[Limit].Text.gameObject.SetActive(false);
            else PlaceSign(!_compact || warnings == 0);
            float height = warnings <= 1 ? (_small ? 40f : CompactWarningStep - 4f) : (PlateRect.height - 16f - (warnings - 1) * 4f) / warnings;
            float columnX = _small ? SmallColumnX : ColumnX, columnW = _small ? SmallColumnW : ColumnW;
            int n = 0;
            foreach (int i in Warnings)
            {
                var t = _elements[i].Text; var back = _backs[i];
                bool shown = _compact && t.gameObject.activeSelf;
                if (back.gameObject.activeSelf != shown) back.gameObject.SetActive(shown);
                if (!shown) continue;
                var at = new Vector2(columnX, InstrumentRect.y + 8f + n++ * (height + 4f));
                if (back.rectTransform.anchoredPosition == at && back.rectTransform.sizeDelta == new Vector2(columnW, height)) continue;
                back.rectTransform.anchoredPosition = at; back.rectTransform.sizeDelta = new Vector2(columnW, height);
                t.rectTransform.anchoredPosition = at + new Vector2(30f, 2f); t.rectTransform.sizeDelta = new Vector2(columnW - 34f, height - 4f);
            }
        }
    }
}
