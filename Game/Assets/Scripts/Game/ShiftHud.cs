using System.Collections.Generic;
using TerribleTransit.Contracts;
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
        const uint Panel = UiStyle.PanelSoft, Good = UiStyle.Good, Ink = UiStyle.Ink;

        public Canvas Canvas { get; private set; }
        ILocalization _loc;
        Text _route, _crowd, _hint, _plateNumber, _plateName, _status, _prompt, _alerts, _summary, _help;
        Text _summaryTitle;
        Image _plate, _plateGlyph, _ring, _ringBack;
        GameObject _alertPanel, _summaryPanel, _helpPanel, _ringRoot;
        const float AlertWidth = 640f, AlertMaxHeight = 210f;          // the tallest alert box still ends above the middle of the windscreen
        const float Margin = 64f, RouteWidth = 380f, CrewWidth = 264f, PanelGap = 12f;
        RectTransform _alertRect;
        readonly Text[] _crewState = new Text[8], _crewName = new Text[8]; readonly Image[] _crewMark = new Image[8], _crewRow = new Image[8];
        // cards behind the driver HUD lines (that view lives in the Stations assembly and draws bare text)
        DriverHudView _driverHud; RectTransform _speedCard, _warnCard;

        public string RouteText => _route.text;
        public string CrowdText => _crowd.text;
        public string StatusText => _status.text;
        public string PromptText => _prompt.text;
        public string AlertText => _alertPanel.activeSelf ? _alerts.text : "";
        public string SummaryText => _summaryPanel.activeSelf ? _summaryTitle.text + "\n" + _summary.text : "";
        /// <summary>A network shift: R does not restart it.</summary>
        public bool Networked;
        /// <summary>A player who joined somebody else's shift: only the host can end it.</summary>
        public bool Client;
        public static string SummaryTitleKey(bool networked, bool client) =>
            !networked ? "game.summary.title" : client ? "game.summary.title_client" : "game.summary.title_net";
        /// <summary>One line about what this player is trying to do; empty when there is nothing to say.</summary>
        public string Notice = "";
        /// <summary>The director events that are running, already worded (host and offline; set by DemoGame).</summary>
        public readonly List<string> EventLines = new List<string>();
        /// <summary>Company lines under the end-of-shift tally (wallet, rank); empty hides them.</summary>
        public string Extra = "";
        public static readonly string[] SystemKeys = { "engine", "tyres", "brakes", "door", "lights" };
        /// <summary>The roof operator stands where the straps are.</summary>
        public bool AtRack;
        /// <summary>Station side board (extra keys, Needs Board, navigator map) set by DemoGame; empty hides it.</summary>
        public string Board = "";
        /// <summary>Level lines under the route (clock and limits), an urgent level warning, and the judged result (title, body). Set by DemoGame.</summary>
        public string LevelLine = "", LevelLimits = "", LevelAlert = "", LevelTitle = "", LevelResult = "";
        /// <summary>Levels replace the four stages, so the end-of-shift card names no stage; HideSummary holds the card back between two legs.</summary>
        public bool LevelsMode, HideSummary;
        public string LevelText => _level.text + "\n" + _limits.text;
        Text _level, _limits; RectTransform _routeBox;
        Text _board; GameObject _boardPanel;
        public string BoardText => _boardPanel != null && _boardPanel.activeSelf ? _board.text : "";
        /// <summary>Where the side board goes while a station HUD plate has its place: under the plate, above the lowered map (1280x800 units from the top left).</summary>
        public const float DockedBoardTop = 412f, DockedBoardWidth = 352f, DockedBoardHeight = 180f;
        bool _boardDocked, _boardLevel;
        /// <summary>A07: moves the side board under the station HUD plate (false puts it back). Render keeps it there.</summary>
        public void DockBoard(bool underPlate) { if (_boardDocked == underPlate) return; _boardDocked = underPlate; PlaceBoard(); }

        void PlaceBoard()
        {
            if (_boardPanel == null) return;
            var rt = (RectTransform)_boardPanel.transform;
            float width = _boardDocked ? DockedBoardWidth : 380f, height = _boardDocked ? DockedBoardHeight : 230f;
            rt.anchoredPosition = new Vector2(Margin, _boardDocked ? -DockedBoardTop : _boardLevel ? -216f : -164f);
            rt.sizeDelta = new Vector2(width, height);
            _board.rectTransform.sizeDelta = new Vector2(width - 24f, height - 16f);
            _board.resizeTextMinSize = _boardDocked ? 14 : 12;          // best fit stays on: longer languages shrink instead of being cut
        }

        public string CrewText(StationId id) => _crewState[System.Array.IndexOf(Order, id)].text;

        static Color Tok(uint c) => UiStyle.Tok(c);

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
            const float mx = Margin, my = 40f;          // 5 % safe margin at the 1280x800 reference
            var route = Box(root, "Route", new Vector2(0, 1), new Vector2(mx, -my), new Vector2(RouteWidth, 112), true);
            var pin = UiStyle.Glyph(route, 5, new Vector2(14, -12), 30f, UiTokens.Accent).rectTransform;
            pin.anchorMin = pin.anchorMax = pin.pivot = new Vector2(0, 1); pin.anchoredPosition = new Vector2(14, -14);
            _route = Line(route, 52, -10, 316, 30, 22, UiTokens.Text); _route.resizeTextMinSize = 14;       // the longest translations (ru) need it
            _crowd = Line(route, 52, -44, 316, 24, 17, UiTokens.TextMuted);
            _hint = Line(route, 14, -74, 352, 26, 18, UiTokens.Accent);
            _routeBox = route;
            _level = Line(route, 14, -106, 352, 24, 17, UiTokens.Text); _limits = Line(route, 14, -132, 352, 24, 17, UiTokens.TextMuted);

            var crew = Box(root, "Crew", new Vector2(1, 1), new Vector2(-mx, -my), new Vector2(CrewWidth, 8 * 25 + 16), true);
            for (int i = 0; i < 8; i++)
            {
                var row = UiStyle.Card(crew, "Row" + i, new Vector2(0, 1), new Vector2(5, -7 - i * 25), new Vector2(254, 24), 0xFFFFFFFF, UiStyle.RadiusSmall);
                _crewRow[i] = row.GetComponent<Image>(); _crewRow[i].color = new Color(1f, 1f, 1f, 0f);       // lit only on your own job
                var mark = UiStyle.Badge(crew, "Mark" + i, new Vector2(0, 1), new Vector2(10, -8 - i * 25), 22f, i, RoleColours[i]); mark.pivot = new Vector2(0, 1);
                _crewMark[i] = mark.GetComponent<Image>();
                var name = Line(crew, 40, -9 - i * 25, 112, 22, 15, UiTokens.Text); _crewName[i] = name; name.text = _loc.T("hud.role." + Keys[i]); name.alignment = TextAnchor.MiddleLeft;
                _crewState[i] = Line(crew, 154, -9 - i * 25, 100, 22, 15, UiTokens.TextMuted); _crewState[i].alignment = TextAnchor.MiddleRight;
            }

            _alertPanel = Box(root, "Alerts", new Vector2(0.5f, 1), new Vector2(0, -my), new Vector2(AlertWidth, 40)).gameObject;
            _alertRect = (RectTransform)_alertPanel.transform;
            _alerts = Line(_alertRect, 12, -6, AlertWidth - 24f, 28, 19, UiTokens.Danger); _alerts.alignment = TextAnchor.UpperCenter;

            var station = Box(root, "Station", new Vector2(0.5f, 0), new Vector2(0, my), new Vector2(560, 104), true);
            var badge = UiStyle.Badge(station, "Plate", new Vector2(0, 0.5f), new Vector2(12, 0), 80f, 0, RoleColours[0]); badge.pivot = new Vector2(0, 0.5f);
            _plate = badge.GetComponent<Image>(); _plateGlyph = badge.GetChild(0).GetComponent<Image>();
            _plateNumber = Line(badge, 0, -6, 80, 68, 48, Ink); _plateNumber.alignment = TextAnchor.MiddleCenter; _plateNumber.fontStyle = FontStyle.Bold;
            _plateName = Line(station, 106, -10, 360, 28, 22, UiTokens.Text); _plateName.fontStyle = FontStyle.Bold;
            _status = Line(station, 106, -40, 372, 24, 17, UiTokens.TextMuted);
            _prompt = Line(station, 106, -68, 372, 26, 18, UiTokens.Accent);
            _ringRoot = new GameObject("Ring", typeof(RectTransform));
            var rr = (RectTransform)_ringRoot.transform; rr.SetParent(station, false); rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1, 0.5f); rr.anchoredPosition = new Vector2(-14, 0); rr.sizeDelta = new Vector2(60, 60);
            _ringBack = Fill(rr, Donut(), new Color(1f, 1f, 1f, 0.15f));
            _ring = Fill(rr, Donut(), Tok(Good)); _ring.type = Image.Type.Filled; _ring.fillMethod = Image.FillMethod.Radial360; _ring.fillOrigin = (int)Image.Origin360.Top;

            _helpPanel = Box(root, "Help", new Vector2(1, 0), new Vector2(-mx, 176), new Vector2(360, 200)).gameObject;
            _help = Line((RectTransform)_helpPanel.transform, 12, -7, 336, 186, 15, UiTokens.TextMuted); _help.alignment = TextAnchor.UpperRight;

            // results card: an accent header with the title, the tally below
            var summary = Box(root, "Summary", new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(640, 500), false, UiStyle.RadiusLarge);
            _summaryPanel = summary.gameObject;
            var head = UiStyle.Card(summary, "Header", new Vector2(0, 1), new Vector2(16, -16), new Vector2(608, 64), UiStyle.ButtonFocus, UiStyle.RadiusMedium, true);
            _summaryTitle = Line(head, 16, -6, 576, 52, 24, Ink); _summaryTitle.alignment = TextAnchor.MiddleCenter; _summaryTitle.fontStyle = FontStyle.Bold;
            _summary = Line(summary, 28, -96, 584, 392, 23, UiTokens.Text); _summary.alignment = TextAnchor.UpperCenter;
            _summaryPanel.SetActive(false); _alertPanel.SetActive(false);

            _boardPanel = Box(root, "Board", new Vector2(0, 1), new Vector2(mx, -my - 124), new Vector2(380, 230)).gameObject;
            _board = Line((RectTransform)_boardPanel.transform, 12, -8, 356, 214, 15, UiTokens.Text); _board.alignment = TextAnchor.UpperLeft;
            _boardPanel.SetActive(false);
        }

        /// <summary>Gives the driver HUD's bare text (speed, speed warnings) rounded cards to sit on. Called once after both are made.</summary>
        public void BackDriverHud(DriverHudView hud)
        {
            _driverHud = hud;
            Canvas.sortingOrder = -10;           // this canvas is drawn first, so these cards lie behind the HUD's own text
            var root = (RectTransform)Canvas.transform;
            _speedCard = UiStyle.Card(root, "SpeedCard", new Vector2(0, 0), new Vector2(18, 18), new Vector2(320, 120), Panel, UiStyle.RadiusMedium);
            _warnCard = UiStyle.Card(root, "WarnCard", new Vector2(1, 0), new Vector2(-18, 18), new Vector2(296, 64), Panel, UiStyle.RadiusMedium);
            _speedCard.SetAsFirstSibling(); _warnCard.SetAsFirstSibling(); _warnCard.gameObject.SetActive(false);
        }

        void SyncDriverCards()
        {
            if (_driverHud == null) return;
            var e = _driverHud.Elements;
            _speedCard.gameObject.SetActive(_driverHud.gameObject.activeSelf);       // only while driving
            int lines = 0; for (int i = 4; i < 7 && i < e.Count; i++) if (e[i].Text.gameObject.activeSelf && !e[i].Current.IsEmpty) lines++;
            _warnCard.gameObject.SetActive(lines > 0 && _driverHud.gameObject.activeSelf);
            if (lines > 0) _warnCard.sizeDelta = new Vector2(296, 12 + DriverHudView.CompactWarningStep * lines);
        }

        /// <summary>After a language change; everything else is rewritten by the next Render.</summary>
        public void Relabel() { for (int i = 0; i < 8; i++) _crewName[i].text = _loc.T("hud.role." + Keys[i]); }

        public void ToggleHelp() => _helpPanel.SetActive(!_helpPanel.activeSelf);
        public void ShowHelp(bool on) => _helpPanel.SetActive(on);
        public bool HelpShown => _helpPanel.activeSelf;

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
                _crewRow[i].color = new Color(1f, 1f, 1f, op == me.Value && op != 0 ? 0.14f : 0f);
            }

            var alerts = new List<string>();
            if (v.Door == DoorState.Jammed) alerts.Add(_loc.T("game.door.jammed"));
            if (v.FuseBlown) alerts.Add(_loc.T("game.fault.fuse"));
            if (v.Overheating) alerts.Add(_loc.T("game.fault.heat"));
            if (v.Dispute) alerts.Add(_loc.T("game.fare.dispute"));
            if (v.Complaints > 0) alerts.Add(F("game.complaints", v.Complaints));
            if (v.Unstrapped > 0) alerts.Add(F("hud.loose", v.Unstrapped));
            for (int i = 0; i < SystemKeys.Length; i++) if ((v.Broken & (1 << i)) != 0) alerts.Add(_loc.T("game.break." + SystemKeys[i]));
            if (LevelAlert.Length > 0) alerts.Add(LevelAlert);
            alerts.AddRange(EventLines);
            bool level = LevelLine.Length > 0;
            _level.gameObject.SetActive(level); _limits.gameObject.SetActive(level);
            Set(_level, LevelLine); Set(_limits, LevelLimits);
            _routeBox.sizeDelta = new Vector2(RouteWidth, level ? 164 : 112);
            _boardLevel = level; PlaceBoard();
            var shadow = _routeBox.parent.Find("RouteShadow") as RectTransform;
            if (shadow != null) shadow.sizeDelta = _routeBox.sizeDelta + new Vector2(28f, 28f);
            if (Notice.Length > 0) alerts.Add(Notice);
            _alertPanel.SetActive(alerts.Count > 0);
            if (alerts.Count > 0)
            {
                Set(_alerts, "▲ " + string.Join("\n▲ ", alerts));
                // between the route panel and the crew list, never over either of them
                float canvas = ((RectTransform)Canvas.transform).rect.width;
                float left = Margin + RouteWidth + PanelGap, right = canvas - Margin - CrewWidth - PanelGap, width = Mathf.Min(AlertWidth, right - left);
                // wide enough for the longest orders on one line; whatever still wraps gets the height for its lines at the full size
                var r = _alerts.rectTransform; r.sizeDelta = new Vector2(width - 24f, 26 * alerts.Count);
                var generation = _alerts.GetGenerationSettings(new Vector2(width - 24f, 0f));
                generation.resizeTextForBestFit = false; generation.fontSize = 19;
                float wanted = _alerts.cachedTextGeneratorForLayout.GetPreferredHeight(_alerts.text, generation) / _alerts.pixelsPerUnit;
                float height = Mathf.Min(Mathf.Max(26f * alerts.Count, Mathf.Ceil(wanted) + 2f), AlertMaxHeight - 14f);       // beyond that the text shrinks
                r.sizeDelta = new Vector2(width - 24f, height);
                _alertRect.sizeDelta = new Vector2(width, Mathf.Min(AlertMaxHeight, height + 14f));
                _alertRect.anchoredPosition = new Vector2((left + right - canvas) * 0.5f, -40f);
            }
            SyncDriverCards();

            RenderStation(v, you, doorOpen);
            Set(_help, help);
            bool board = !string.IsNullOrEmpty(Board);
            if (_boardPanel.activeSelf != board) _boardPanel.SetActive(board);
            if (board) Set(_board, Board);
            bool judged = LevelResult.Length > 0, finished = judged || v.Finished && !HideSummary;
            _summaryPanel.SetActive(finished);
            if (judged) { Set(_summaryTitle, LevelTitle); Set(_summary, LevelResult); }
            else if (finished)
            {
                Set(_summaryTitle, _loc.T(SummaryTitleKey(Networked, Client)));
                Set(_summary, string.Join("\n", F("game.summary.delivered", v.Delivered), F("game.summary.fares", v.Fares), F("game.summary.missed", v.Missed),
                    F("game.summary.walked", v.LeftAngry), F("game.summary.disputes", v.DisputesLost), F("game.summary.luggage", v.RoofLost), F("game.summary.rulings", v.Upheld, v.Upheld + v.Overruled), Verdict(v)) + (Extra.Length > 0 ? "\n" + Extra : ""));
            }
        }

        string Verdict(ShiftView v)
        {
            if (v.Stars == 0) return "";
            if (LevelsMode) return "\n" + F("game.result.stars", v.Stars) + "   " + F("game.result.cash", v.CashEarned) + "\n" + F("game.result.parts", v.PartServed, v.PartKept, v.PartCare, v.PartQuality);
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
                _plate.color = Tok(UiTokens.TextMuted); _plateGlyph.enabled = false; Set(_plateNumber, "-"); Set(_plateName, _loc.T("game.station.none"));
                Set(_status, v.Parked ? _loc.T("game.parked") : _loc.T("game.autopilot")); Set(_prompt, _loc.T("game.help.take")); _ringRoot.SetActive(false);
                return;
            }
            int i = System.Array.IndexOf(Order, you.Value);
            _plate.color = Tok(RoleColours[i]); _plateGlyph.enabled = true; _plateGlyph.sprite = UiStyle.RoleGlyph(i); Set(_plateNumber, ""); Set(_plateName, _loc.T("hud.role." + Keys[i]));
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
                    status = F("game.engine", Mathf.RoundToInt(v.Heat), Mathf.RoundToInt(v.Fuel), Mathf.RoundToInt(v.Tyres)); prompt = _loc.T(v.Broken != 0 ? "game.action.fix_damage" : "game.action.repair"); meter = 1f - Mathf.Clamp01(v.Heat / 100f);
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

        static RectTransform Box(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, bool shadow = false, int radius = UiStyle.RadiusMedium)
        {
            var rt = UiStyle.Card(parent, name, anchor, at, size, Panel, radius);
            if (shadow) UiStyle.SoftShadow(rt, radius, 14, 0.38f, 6f);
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
            var t = go.AddComponent<Text>(); t.font = UiFonts.Current; t.fontSize = size; t.color = Tok(colour);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, size - 5); t.resizeTextMaxSize = size;      // longer languages shrink instead of being cut
            return t;
        }

        static Sprite Donut() => UiStyle.Donut();

        /// <summary>
        /// C17/D06 Needs Board text: crew fatigue (most tired first, with the rest call when it is ready) and each passenger's unmet needs.
        /// Pure formatting from keys; DemoGame decides where to show it. At most maxPassengers rows.
        /// </summary>
        public static string NeedsBoardText(ILocalization loc, IReadOnlyList<KeyValuePair<StationId, float>> crewFatigue, bool restReady,
            IReadOnlyList<TerribleTransit.Passengers.NeedsBoardRow> passengers, int maxPassengers = 6)
        {
            if (loc == null) return "";
            var sb = new System.Text.StringBuilder();
            sb.Append(loc.T("hud.needs.title"));
            if (crewFatigue != null)
                foreach (var kv in crewFatigue)
                {
                    int i = System.Array.IndexOf(Order, kv.Key); if (i < 0) continue;
                    sb.Append('\n').Append(string.Format(loc.T("hud.needs.fatigue"), loc.T("hud.role." + Keys[i]), Mathf.RoundToInt(Mathf.Clamp01(kv.Value) * 100f)));
                }
            sb.Append('\n').Append(loc.T(restReady ? "hud.needs.rest_ready" : "hud.needs.rest_cooldown"));
            if (passengers != null)
            {
                int shown = 0;
                foreach (var r in passengers)
                {
                    if (r == null || shown >= maxPassengers) break;
                    string unmet = "";
                    foreach (var n in r.Needs) if (!n.Met) unmet += (unmet.Length > 0 ? ", " : "") + loc.T(n.LabelKey);
                    sb.Append('\n').Append(string.Format(loc.T(unmet.Length > 0 ? "hud.needs.passenger_unmet" : "hud.needs.passenger_ok"), r.PassengerId, Mathf.RoundToInt(Mathf.Clamp01(r.Mood) * 100f), unmet));
                    if (r.ArchetypeId != null) sb.Append(" - ").Append(loc.T("pax.name." + r.ArchetypeId));
                    shown++;
                }
            }
            return sb.ToString();
        }
    }
}
