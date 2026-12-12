using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The shift HUD (G01 section 9): route and passengers top left, the crew top right, alerts top centre, your own station
    /// bottom centre. Reads only a ShiftView, so a host and a client see the same screen. Built from code; every string is a key.
    /// </summary>
    public sealed class ShiftHud : MonoBehaviour
    {
        public static readonly StationId[] Order = { StationId.Driver, StationId.DoorOperator, StationId.Conductor, StationId.Mechanic, StationId.Entertainer, StationId.Navigator, StationId.RoofOperator, StationId.Supervisor };
        public static readonly string[] Keys = { "driver", "door", "conductor", "mechanic", "entertainer", "navigator", "roof", "supervisor" };
        // role colours in the order above; each also carries its number, so colour is never the only cue
        public static readonly uint[] RoleColours = { 0xFFF5F1E6, 0xFF46B35A, 0xFFF5C518, 0xFF1FA7A0, 0xFFA45BD6, 0xFFF2872B, 0xFF4C7CF0, 0xFFEC6FB0 };
        const uint Panel = 0xE015222B, Good = 0xFF5FD38A, Ink = 0xFF15222B;

        public Canvas Canvas { get; private set; }
        ILocalization _loc;
        Text _route, _crowd, _hint, _plateNumber, _plateName, _status, _prompt, _alerts, _summary, _help;
        Image _plate, _ring, _ringBack;
        GameObject _alertPanel, _summaryPanel, _helpPanel, _ringRoot, _needsPanel;
        Text _needs;
        /// <summary>The Needs Board: what riders are asking for and who can fix it.</summary>
        public string NeedsText => _needsPanel.activeSelf ? _needs.text : "";
        /// <summary>The need of the passenger this player stands beside, when away from a station.</summary>
        public NeedKind Reachable;
        static readonly NeedKind[] BoardKinds = { NeedKind.SmoothRide, NeedKind.Quiet, NeedKind.Music, NeedKind.Chat };
        static readonly string[] BoardKeys = { "smooth", "quiet", "music", "chat" };
        readonly Text[] _crewState = new Text[8], _crewName = new Text[8]; readonly Image[] _crewMark = new Image[8];
        static Sprite _round, _donut;

        public string RouteText => _route.text;
        public string CrowdText => _crowd.text;
        public string StatusText => _status.text;
        public string PromptText => _prompt.text;
        public string AlertText => _alertPanel.activeSelf ? _alerts.text : "";
        public string SummaryText => _summaryPanel.activeSelf ? _summary.text : "";
        /// <summary>A network shift: R does not restart it.</summary>
        public bool Networked;
        /// <summary>One line about what this player is trying to do; empty when there is nothing to say.</summary>
        public string Notice = "";
        /// <summary>The roof operator stands where the straps are.</summary>
        public bool AtRack;
        public string CrewText(StationId id) => _crewState[System.Array.IndexOf(Order, id)].text;

        static Color Tok(uint c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));

        public static ShiftHud Create(ILocalization loc)
        {
            var go = new GameObject("ShiftHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hud = go.AddComponent<ShiftHud>(); hud._loc = loc;
            hud.Canvas = go.GetComponent<Canvas>(); hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            hud.Build((RectTransform)go.transform);
            return hud;
        }

        void Build(RectTransform root)
        {
            const float mx = 64f, my = 40f;          // 5 % safe margin at the 1280x800 reference
            var route = Box(root, "Route", new Vector2(0, 1), new Vector2(mx, -my), new Vector2(380, 112));
            _route = Line(route, 14, -10, 352, 30, 22, UiTokens.Text);
            _crowd = Line(route, 14, -44, 352, 24, 17, UiTokens.TextMuted);
            _hint = Line(route, 14, -74, 352, 26, 18, UiTokens.Accent);

            var needs = Box(root, "Needs", new Vector2(0, 1), new Vector2(mx, -my - 120), new Vector2(380, 40));
            _needsPanel = needs.gameObject;
            _needs = Line(needs, 14, -8, 352, 24, 17, UiTokens.Text);
            _needsPanel.SetActive(false);

            var crew = Box(root, "Crew", new Vector2(1, 1), new Vector2(-mx, -my), new Vector2(264, 8 * 25 + 16));
            for (int i = 0; i < 8; i++)
            {
                var mark = Box(crew, "Mark" + i, new Vector2(0, 1), new Vector2(10, -9 - i * 25), new Vector2(22, 22)).GetComponent<Image>();
                mark.color = Tok(RoleColours[i]); _crewMark[i] = mark;
                var n = Line((RectTransform)mark.transform, 0, 0, 22, 22, 15, Ink); n.alignment = TextAnchor.MiddleCenter; n.fontStyle = FontStyle.Bold; n.text = (i + 1).ToString();
                var name = Line(crew, 40, -9 - i * 25, 112, 22, 15, UiTokens.Text); _crewName[i] = name; name.text = _loc.T("hud.role." + Keys[i]); name.alignment = TextAnchor.MiddleLeft;
                _crewState[i] = Line(crew, 154, -9 - i * 25, 100, 22, 15, UiTokens.TextMuted); _crewState[i].alignment = TextAnchor.MiddleRight;
                n.rectTransform.anchoredPosition = Vector2.zero;
            }

            _alertPanel = Box(root, "Alerts", new Vector2(0.5f, 1), new Vector2(0, -my), new Vector2(420, 40)).gameObject;
            _alerts = Line((RectTransform)_alertPanel.transform, 12, -6, 396, 28, 19, UiTokens.Danger); _alerts.alignment = TextAnchor.UpperCenter;

            var station = Box(root, "Station", new Vector2(0.5f, 0), new Vector2(0, my), new Vector2(560, 104));
            _plate = Box(station, "Plate", new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(80, 80)).GetComponent<Image>();
            _plateNumber = Line((RectTransform)_plate.transform, 0, -6, 80, 68, 48, Ink); _plateNumber.alignment = TextAnchor.MiddleCenter; _plateNumber.fontStyle = FontStyle.Bold;
            _plateName = Line(station, 106, -10, 360, 28, 22, UiTokens.Text); _plateName.fontStyle = FontStyle.Bold;
            _status = Line(station, 106, -40, 372, 24, 17, UiTokens.TextMuted);
            _prompt = Line(station, 106, -68, 372, 26, 18, UiTokens.Accent);
            _ringRoot = new GameObject("Ring", typeof(RectTransform));
            var rr = (RectTransform)_ringRoot.transform; rr.SetParent(station, false); rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1, 0.5f); rr.anchoredPosition = new Vector2(-14, 0); rr.sizeDelta = new Vector2(60, 60);
            _ringBack = Fill(rr, Donut(), new Color(1f, 1f, 1f, 0.15f));
            _ring = Fill(rr, Donut(), Tok(Good)); _ring.type = Image.Type.Filled; _ring.fillMethod = Image.FillMethod.Radial360; _ring.fillOrigin = (int)Image.Origin360.Top;

            _helpPanel = Box(root, "Help", new Vector2(1, 0), new Vector2(-mx, my + 112), new Vector2(380, 116)).gameObject;
            _help = Line((RectTransform)_helpPanel.transform, 12, -8, 356, 102, 15, UiTokens.TextMuted); _help.alignment = TextAnchor.UpperRight;

            _summaryPanel = Box(root, "Summary", new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(620, 440)).gameObject;
            _summary = Line((RectTransform)_summaryPanel.transform, 20, -16, 580, 408, 23, UiTokens.Text); _summary.alignment = TextAnchor.MiddleCenter;
            _summaryPanel.SetActive(false); _alertPanel.SetActive(false);
        }

        /// <summary>After a language change; everything else is rewritten by the next Render.</summary>
        public void Relabel() { for (int i = 0; i < 8; i++) _crewName[i].text = _loc.T("hud.role." + Keys[i]); }

        public void ToggleHelp() => _helpPanel.SetActive(!_helpPanel.activeSelf);

        /// <summary>Redraw. you: the station you man or null. names: player names by id (empty offline).</summary>
        public void Render(ShiftView v, PlayerId me, StationId? you, IReadOnlyDictionary<ulong, string> names, int capacity, float doorOpen, string help)
        {
            Set(_route, v.NextStop >= 0 ? F("hud.next_stop", Mathf.Max(0, Mathf.RoundToInt(v.NextStopDistance)), v.NextStopWaiting) : _loc.T("game.route_end"));
            Set(_crowd, F("game.shift.score", v.Aboard, capacity, v.Delivered, v.Fares));
            string hint = v.Boarding ? _loc.T("game.shift.boarding") : v.Docked && v.Door == DoorState.Closed ? _loc.T("game.shift.go")
                : v.NextStop >= 0 && v.NextStopDistance < 60f ? _loc.T("hud.brake") : v.Angry > 0 ? F("game.shift.angry", v.Angry) : F("game.shift.lost", v.Missed, v.LeftAngry);
            Set(_hint, hint);

            for (int i = 0; i < 8; i++)
            {
                ulong op = v.Operators[(int)Order[i]];
                string who = op == 0 ? _loc.T("hud.auto") : op == me.Value ? _loc.T("hud.you") : names != null && names.TryGetValue(op, out var n) ? n : "P" + op;
                Set(_crewState[i], who);
                _crewState[i].color = Tok(op == 0 ? UiTokens.TextMuted : op == me.Value ? Good : UiTokens.Text);
            }

            var alerts = new List<string>();
            if (v.Door == DoorState.Jammed) alerts.Add(_loc.T("game.door.jammed"));
            if (v.FuseBlown) alerts.Add(_loc.T("game.fault.fuse"));
            if (v.Overheating) alerts.Add(_loc.T("game.fault.heat"));
            if (v.Dispute) alerts.Add(_loc.T("game.fare.dispute"));
            if (v.Complaints > 0) alerts.Add(F("game.complaints", v.Complaints));
            if (v.Unstrapped > 0) alerts.Add(F("hud.loose", v.Unstrapped));
            if (Notice.Length > 0) alerts.Add(Notice);
            _alertPanel.SetActive(alerts.Count > 0);
            if (alerts.Count > 0)
            {
                Set(_alerts, "▲ " + string.Join("\n▲ ", alerts));
                ((RectTransform)_alertPanel.transform).sizeDelta = new Vector2(420, 14 + 24 * alerts.Count);
                var r = _alerts.rectTransform; r.sizeDelta = new Vector2(396, 26 * alerts.Count);
            }

            RenderNeeds(v);
            RenderStation(v, you, doorOpen);
            Set(_help, help);
            bool finished = v.Finished;
            _summaryPanel.SetActive(finished);
            if (finished)
                Set(_summary, string.Join("\n", _loc.T(Networked ? "game.summary.title_net" : "game.summary.title"), F("game.summary.delivered", v.Delivered), F("game.summary.fares", v.Fares), F("game.summary.missed", v.Missed),
                    F("game.summary.walked", v.LeftAngry), F("game.summary.disputes", v.DisputesLost), F("game.summary.luggage", v.RoofLost), F("game.summary.rulings", v.Upheld, v.Upheld + v.Overruled), Verdict(v)));
        }

        void RenderNeeds(ShiftView v)
        {
            var lines = new List<string>();
            for (int i = 0; i < BoardKinds.Length; i++)
            {
                int n = v.Asking(BoardKinds[i]);
                if (n > 0) lines.Add(F("hud.needs." + BoardKeys[i], n));
            }
            bool show = lines.Count > 0 && !v.Finished;
            _needsPanel.SetActive(show);
            if (!show) return;
            lines.Insert(0, _loc.T("hud.needs.title"));
            Set(_needs, string.Join("\n", lines));
            ((RectTransform)_needsPanel.transform).sizeDelta = new Vector2(380, 16 + 23 * lines.Count);
            _needs.rectTransform.sizeDelta = new Vector2(352, 23 * lines.Count);
        }

        string Verdict(ShiftView v)
        {
            if (v.Stars == 0) return "";
            var stage = Progression.Stages[v.CompanyStage];
            var head = "\n" + F("game.result.stars", v.Stars) + "   " + F("game.result.cash", v.CashEarned) + "\n" + F("game.result.parts", v.PartServed, v.PartKept, v.PartCare, v.PartQuality) + "\n";
            if (v.Promoted) return head + F("game.result.promoted", v.CompanyStage + 1);
            if (v.CompanyStage == Progression.Stages.Length - 1) return head + F("game.result.last", v.CompanyStage + 1, v.CompanyShifts);
            return head + F("game.result.stage", v.CompanyStage + 1, v.CompanyShifts, stage.MinShifts, v.CompanyCash, stage.CashGate) +
                "\n" + F("game.result.rule", stage.StarsNeeded, v.GoodShifts, Progression.GoodShiftsNeeded, Progression.Window);
        }

        void RenderStation(ShiftView v, StationId? you, float doorOpen)
        {
            if (!you.HasValue)
            {
                _plate.color = Tok(UiTokens.TextMuted); Set(_plateNumber, "-"); Set(_plateName, _loc.T("game.station.none"));
                Set(_status, v.Parked ? _loc.T("game.parked") : _loc.T("game.autopilot")); Set(_prompt, _loc.T(Reachable != NeedKind.None ? "hud.need.help" : "game.help.take")); _ringRoot.SetActive(false);
                return;
            }
            int i = System.Array.IndexOf(Order, you.Value);
            _plate.color = Tok(RoleColours[i]); Set(_plateNumber, (i + 1).ToString()); Set(_plateName, _loc.T("hud.role." + Keys[i]));
            string status = "", prompt = ""; float meter = -1f;
            switch (you.Value)
            {
                case StationId.Driver:
                    status = F("hud.speed_now", Mathf.RoundToInt(v.SpeedKph)); prompt = v.Door != DoorState.Closed ? _loc.T("game.doors_hold") : v.Parked ? _loc.T("game.parked") : _loc.T("game.help.drive");
                    break;
                case StationId.DoorOperator:
                    status = _loc.T("game.door." + v.Door.ToString().ToLowerInvariant());
                    prompt = _loc.T(v.Door == DoorState.Open || v.Door == DoorState.Opening ? "game.action.close" : "game.action.open"); meter = doorOpen;
                    break;
                case StationId.Conductor:
                    status = F("game.fare.queue", v.FareQueue); prompt = _loc.T(v.Dispute ? "game.action.settle" : "game.action.fare"); meter = 1f - Mathf.Clamp01(v.FareQueue / 8f);
                    break;
                case StationId.Mechanic:
                    status = F("game.engine", Mathf.RoundToInt(v.Heat), Mathf.RoundToInt(v.Fuel), Mathf.RoundToInt(v.Tyres)); prompt = _loc.T("game.action.repair"); meter = 1f - Mathf.Clamp01(v.Heat / 100f);
                    break;
                case StationId.Entertainer:
                    status = _loc.T("game.music." + v.Music.ToString().ToLowerInvariant()); prompt = _loc.T("game.action.music");
                    break;
                case StationId.Navigator:
                    status = v.NextStop >= 0 ? F("game.callout", Mathf.Max(0, Mathf.RoundToInt(v.NextStopDistance)), v.NextStopWaiting) : _loc.T("game.route_end"); prompt = _loc.T("hud.navigator");
                    break;
                case StationId.RoofOperator:
                    status = F("game.roof", v.RoofItems, v.Unstrapped, v.RoofLost); prompt = _loc.T(AtRack ? "game.action.strap" : "game.roof.climb"); meter = v.RoofItems == 0 ? 1f : 1f - (float)v.Unstrapped / v.RoofItems;
                    break;
                case StationId.Supervisor:
                    status = v.Complaints > 0 ? F("game.complaint", Mathf.RoundToInt(v.ComplaintKph), Mathf.RoundToInt(DemoShift.PeeveSpeedMps * 3.6f), v.ComplaintLurch.ToString("0.0"), DemoShift.PeeveLurchMps2.ToString("0.0")) : F("game.complaints", 0);
                    prompt = v.Complaints > 0 ? F("game.action.rule", v.Stamps) : _loc.T("hud.supervisor");
                    break;
            }
            Set(_status, status); Set(_prompt, prompt);
            _ringRoot.SetActive(meter >= 0f);
            if (meter >= 0f) { _ring.fillAmount = meter; _ring.color = Tok(meter < 0.34f ? UiTokens.Danger : meter < 0.67f ? UiTokens.Accent : Good); }
        }

        string F(string key, params object[] args) => string.Format(_loc.T(key), args);
        static void Set(Text t, string s) { if (t.text != s) t.text = s; }

        static RectTransform Box(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = at; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.sprite = Round(); img.type = Image.Type.Sliced; img.color = Tok(Panel); img.raycastTarget = false;
            return rt;
        }

        static Image Fill(RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject("fill", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>(); img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

        static Text Line(RectTransform parent, float x, float y, float w, float h, int size, uint colour)
        {
            var go = new GameObject("text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = size; t.color = Tok(colour);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, size - 5); t.resizeTextMaxSize = size;      // longer languages shrink instead of being cut
            return t;
        }

        // two small shapes drawn in code: a rounded rectangle (8 px corners) and a ring
        static Sprite Round() => _round != null ? _round : (_round = Shape(24, (x, y) =>
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x - 11.5f) - 3.5f), dy = Mathf.Max(0f, Mathf.Abs(y - 11.5f) - 3.5f);
            return Mathf.Clamp01(8.5f - Mathf.Sqrt(dx * dx + dy * dy));
        }, new Vector4(10, 10, 10, 10)));

        static Sprite Donut() => _donut != null ? _donut : (_donut = Shape(64, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
            return Mathf.Clamp01(31.5f - d) * Mathf.Clamp01(d - 21f);
        }, Vector4.zero));

        static Sprite Shape(int size, System.Func<int, int, float> alpha, Vector4 border)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(x, y)));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
