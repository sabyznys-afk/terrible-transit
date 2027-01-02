using System.Collections.Generic;
using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The shift HUD (G01 section 9) as a bus's instruments and a transit company's signs: a destination board top left, the crew
    /// as a line diagram top right, alerts top centre, your own station plate bottom centre, the side board, the key help and the
    /// printed ticket at the end. Reads only a ShiftView, so a host and a client see the same screen. Built once from code, then
    /// only words, colours and fills change; every string is a key.
    /// A played game gets the essentials only (<see cref="Compact"/>): the next stop, what needs doing, warnings and the speed.
    /// The crew, the counts and the level's rules come back on request (<see cref="Details"/>) or for a few seconds when they change.
    /// </summary>
    public sealed class ShiftHud : MonoBehaviour
    {
        public static readonly StationId[] Order = { StationId.Driver, StationId.DoorOperator, StationId.Conductor, StationId.Mechanic, StationId.Entertainer, StationId.Navigator, StationId.RoofOperator, StationId.Supervisor };
        public static readonly string[] Keys = { "driver", "door", "conductor", "mechanic", "entertainer", "navigator", "roof", "supervisor" };
        // role colours in the order above; each also carries its glyph, so colour is never the only cue
        public static readonly uint[] RoleColours = { 0xFFF5F1E6, 0xFF46B35A, 0xFFF5C518, 0xFF1FA7A0, 0xFFA45BD6, 0xFFF2872B, 0xFF4C7CF0, 0xFFEC6FB0 };

        public Canvas Canvas { get; private set; }
        ILocalization _loc;
        const float AlertWidth = 640f, AlertMaxHeight = 210f;          // the tallest alert box still ends above the middle of the windscreen
        const float Margin = 64f, Top = 40f, RouteWidth = 380f, CrewWidth = 264f, PanelGap = 12f;
        const float RouteHeight = 144f, RouteLevelHeight = 188f, StationMax = 520f, StationMin = 340f, StationHeight = 104f, HelpMax = 340f;

        // route card
        RectTransform _routeBox; Text _lineNumber, _distance, _nextCaption, _waiting, _routeEnd, _hint, _level, _limits, _schedule, _timeOfDay;
        Image _lineIcon, _waitingIcon, _hintIcon; GameObject _levelGroup;
        RectTransform _well, _bullet, _bulletFace, _rule; Image _levelMark, _limitMark; readonly Image[] _statMark = new Image[3];
        int _layout = -1, _bad = -1; float _newsUntil, _limitsUntil, _crewUntil, _plateUntil, _chipUntil; string _limitsSeen;
        long _crewSeen; bool _crewKnown, _plateSeen, _moving; StationId? _plateStation;
        RectTransform _chip, _chipCap; Text _chipKey, _chipText; bool _chipStale = true;
        float _alertLeft, _alertRight;
        readonly Text[] _statLabel = new Text[3], _statValue = new Text[3];
        string _route = "", _crowd = "";
        Stamp _routeStamp, _crowdStamp, _hintStamp, _distanceStamp, _statusStamp;
        // crew
        RectTransform _crewBox;
        readonly Text[] _crewState = new Text[8], _crewName = new Text[8]; readonly Image[] _crewRow = new Image[8], _crewBar = new Image[8];
        // alerts
        RectTransform _alertRect; GameObject _alertPanel; Text _alerts; Image _alertBlock, _alertIcon, _alertRim;
        readonly List<string> _alertLines = new List<string>(), _alertWas = new List<string>();
        string _alertText = ""; int _alertLevel = -1; float _alertCanvas;
        // station plate
        RectTransform _stationBox; Image _plate, _plateGlyph, _sash, _ring; GameObject _ringRoot;
        /// <summary>A driver on the move needs the road, not their own plate: it says the speed the dial already shows. Off unless set.</summary>
        public bool DeclutterDriver;
        /// <summary>Your station plate is put away just now.</summary>
        public bool StationQuiet { get; private set; }

        /// <summary>The driving screen of a player: everything that is not needed to drive is put away.</summary>
        public bool Compact;
        /// <summary>The player asked for the rest (the details key).</summary>
        public bool Details;
        bool Full => !Compact || Details;
        /// <summary>Seconds a piece of news (a new crew member, a missed stop, the station you took) stays up.</summary>
        public float PeekSeconds = 6f, PlateSeconds = 6f, ChipSeconds = 20f;
        /// <summary>Seconds left in the level, or -1; the compact card names it when it is running out.</summary>
        public float LevelSecondsLeft = -1f;
        public const float CompactRouteWidth = 300f, UrgentSeconds = 120f, BrakeWorthKph = 12f, CompactStationMax = 440f;
        public bool CrewShown { get; private set; } = true;
        /// <summary>A rider is on the floor: the driver sits with their back to the passengers, so it is said in words too.</summary>
        public bool RiderDown;
        /// <summary>The small card that says which key shows the rest.</summary>
        public bool DetailsChipShown { get; private set; }
        /// <summary>km/h: the plate goes above the first and comes back under the second.</summary>
        public const float QuietAboveKph = 8f, QuietUnderKph = 3f;
        Text _plateNumber, _plateName, _status, _prompt;
        readonly RectTransform[] _caps = new RectTransform[3]; readonly Text[] _capText = new Text[3];
        string _promptFull = "", _statusWords = ""; int _statusFrom = -1; float _stationWidth = -1f; bool _stationRing, _promptKeys;
        // help, side board, ticket
        RectTransform _helpRect; GameObject _helpPanel; Text _help, _helpTitle; string _helpWords; float _helpCanvas;
        HudBoard _board; string _boardString = "";
        HudTicket _ticket; string _summaryTitle = "", _summary = ""; float _summaryCanvas; int _mood, _moodShown = int.MinValue; string _line; bool _covered;
        // the plate behind the driver HUD's speed instrument (that view lives in the Stations assembly)
        DriverHudView _driverHud; RectTransform _speedCard;
        // fuel (DR-0033): the dash gauge above the speed card and a warning among the alerts, set by the game
        RectTransform _fuelCard, _fuelFill; Image _fuelFillImage; Text _fuelText;
        public float FuelFill = -1f; public bool FuelLow; public string FuelLine = "", FuelWarning = "";
        public string FuelGaugeText => _fuelCard != null && _fuelCard.gameObject.activeSelf ? _fuelText.text : "";

        public string RouteText => _route;
        public string CrowdText => _crowd;
        public string StatusText => _statusWords;
        public string PromptText => _promptFull;
        public string AlertText => _alertText;
        public string SummaryText => SummaryShown ? _summaryTitle + "\n" + _summary : "";
        /// <summary>The end-of-shift ticket is up; the other HUD panels are not drawn then.</summary>
        public bool SummaryShown => _ticket != null && _ticket.Root.gameObject.activeSelf;
        /// <summary>For the ticket's mark: 1 the level was passed, -1 failed, 0 neither.</summary>
        public int ResultMood { set => _mood = value; }
        /// <summary>The number on the route card's line bullet; empty shows the bus instead.</summary>
        public string LineNumber
        {
            set
            {
                if (value == _line) return;
                _line = value;
                HudKit.Set(_lineNumber, value ?? "");
                _lineIcon.enabled = string.IsNullOrEmpty(value);
            }
        }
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
        /// <summary>DR-0035: whether the company's bus was made ready, under the company lines; empty for a borrowed one.</summary>
        public string Readiness = "";
        /// <summary>DR-0034: the night's incident report, under everything else on the results ticket.</summary>
        public string Report = "";
        public static readonly string[] SystemKeys = { "engine", "tyres", "brakes", "door", "lights" };
        /// <summary>One per bit of <see cref="TerribleTransit.Sim.BusFault"/>, in order.</summary>
        public static readonly string[] BodyFaultKeys = { "steering", "brakes", "suspension", "engine", "tyres", "cooling", "electrical", "doors" };
        /// <summary>The roof operator stands where the straps are.</summary>
        public bool AtRack;
        /// <summary>What the mechanic's button says when it would pay for bodywork; null for the usual words.</summary>
        public string BodyPrompt;
        /// <summary>Station side board (extra keys, Needs Board, navigator map) set by DemoGame; empty hides it.</summary>
        public string Board = "";
        /// <summary>Level lines under the route (clock and limits), an urgent level warning, and the judged result (title, body). Set by DemoGame.</summary>
        public bool LevelLate;
        public string LevelLine = "", LevelLimits = "", LevelTime = "", LevelSchedule = "", LevelAlert = "", LevelTitle = "", LevelResult = "";
        /// <summary>Levels replace the four stages, so the end-of-shift card names no stage; HideSummary holds the card back between two legs.</summary>
        public bool LevelsMode, HideSummary;
        public string LevelText => _level.text + "\n" + _limits.text + "\n" + _timeOfDay.text + (_schedule.text.Length > 0 ? " · " + _schedule.text : "");
        public string BoardText => _boardString;
        /// <summary>Where the side board goes while a station HUD plate has its place: under the plate, above the lowered map
        /// (1280x800 units from the top left; a shorter plate lets it move up). The height is the most it takes there.</summary>
        public const float DockedBoardTop = 424f, DockedBoardWidth = 336f, DockedBoardHeight = 200f;
        bool _boardDocked;
        /// <summary>A07: moves the side board under the station HUD plate (false puts it back). Render keeps it there.</summary>
        public void DockBoard(bool underPlate) { if (_boardDocked == underPlate) return; _boardDocked = underPlate; PlaceBoard(); }

        float CanvasWidth => ((RectTransform)Canvas.transform).rect.width;
        /// <summary>The free stretch along the top, from x to y in canvas units: between the route card and whatever is top right.</summary>
        public Vector2 TopRoom => new Vector2(Margin + (Full ? RouteWidth : CompactRouteWidth) + PanelGap, CanvasWidth - Margin - PanelGap
            - Mathf.Max(CrewShown ? CrewWidth : 0f, HudKit.TutorialWidth, HudKit.HintWidth, DetailsChipShown ? _chip.sizeDelta.x : 0f, IncidentHud.ShownRight));
        float CanvasHeight => ((RectTransform)Canvas.transform).rect.height;

        void PlaceBoard()
        {
            if (_board == null || _boardString.Length == 0) return;
            float plate = StationHudView.ShownBottom;
            float top = !_boardDocked ? Top + _routeBox.sizeDelta.y + 8f : plate > 0f ? plate + 8f : DockedBoardTop;
            float most = Mathf.Min(_boardDocked ? DockedBoardHeight : 250f, CanvasHeight - top - (_boardDocked ? 16f : 184f));
            _board.Place(_boardString, _loc.T("hud.map.title"), _loc.T("hud.needs.title"), new Vector2(Margin, -top),
                _boardDocked ? DockedBoardWidth : RouteWidth, Mathf.Max(80f, most), _boardDocked ? 14 : 12);          // longer languages shrink instead of being cut
        }

        public string CrewText(StationId id) => _crewState[System.Array.IndexOf(Order, id)].text;

        public static ShiftHud Create(ILocalization loc)
        {
            var go = new GameObject("ShiftHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hud = go.AddComponent<ShiftHud>(); hud._loc = loc;
            hud.Canvas = go.GetComponent<Canvas>(); hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            HudKit.Cover(false); HudKit.RoleColours = RoleColours; HudKit.LeftColumnBottom = HudKit.RightColumnBottom = HudKit.StationTop = HudKit.ArrowTop = HudKit.FuelTop = HudKit.PromptTop = 0f; HudKit.Translate = loc.T;
            HudKit.PlateTop = HudKit.RouteBottom = HudKit.TutorialWidth = HudKit.HintWidth = HudKit.HintBottom = 0f; HudKit.CrewShown = true;
            hud.Build((RectTransform)go.transform);
            HudStage.Attach(hud, loc);
            return hud;
        }

        void OnDestroy() => HudKit.Cover(false);

        // ------------------------------------------------------------ building

        static Text Words(RectTransform parent, float x, float y, float w, float h, UiFace face, int size, uint colour, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = UiKit.Text(parent, UiKit.TopLeft, new Vector2(x, y), new Vector2(w, h), face, size, colour, align);
            t.resizeTextMinSize = Mathf.Max(12, size - 6);      // longer languages shrink instead of being cut
            return t;
        }

        static Image Mark(RectTransform parent, float x, float y, float size, UiIcon icon, uint colour)
            => UiKit.Icon(parent, UiKit.TopLeft, new Vector2(x, y), size, icon, colour);

        void Build(RectTransform root)
        {
            BuildRoute(root);
            BuildCrew(root);
            BuildAlerts(root);
            BuildStation(root);
            BuildHelp(root);
            BuildChip(root);
            _board = new HudBoard(root, "Board");
            _board.Root.gameObject.SetActive(false); _board.Shadow.gameObject.SetActive(false);
            _ticket = new HudTicket(root, "Summary");
            _ticket.Root.gameObject.SetActive(false); _alertPanel.SetActive(false); HudKit.ShadowOf(_alertRect).gameObject.SetActive(false);
        }

        void BuildRoute(RectTransform root)
        {
            _routeBox = HudKit.Card(root, "Route", UiKit.TopLeft, new Vector2(Margin, -Top), new Vector2(RouteWidth, RouteHeight));
            // the destination board: line bullet, distance, what is waiting there
            _well = UiKit.Box(_routeBox, "well", UiKit.TopLeft, new Vector2(8f, -8f), new Vector2(RouteWidth - 16f, 60f), UiPalette.InkSunken, UiMetrics.RadiusMedium);
            var rim = UiKit.Disc(_routeBox, UiKit.TopLeft, new Vector2(14f, -14f), 48f, UiPalette.Cream, "bulletRim");
            var disc = UiKit.Disc(rim.rectTransform, UiKit.Centre, Vector2.zero, 42f, UiPalette.Teal, "bullet");
            _bullet = rim.rectTransform; _bulletFace = disc.rectTransform;
            _lineNumber = UiKit.Text(disc.rectTransform, UiKit.Centre, Vector2.zero, new Vector2(40f, 42f), UiFace.SignHeavy, 30, UiPalette.Cream, TextAnchor.MiddleCenter);
            _lineIcon = UiKit.Icon(disc.rectTransform, UiKit.Centre, Vector2.zero, 26f, UiIcon.Bus, UiPalette.Cream);
            _distance = Words(_routeBox, 72f, -9f, 138f, 58f, UiFace.SignHeavy, 44, UiPalette.Cream);
            _nextCaption = Words(_routeBox, 210f, -14f, 154f, 20f, UiFace.Bold, 14, UiPalette.Muted, TextAnchor.MiddleRight);
            _waiting = Words(_routeBox, 236f, -37f, 128f, 24f, UiFace.Bold, 17, UiPalette.Amber, TextAnchor.MiddleRight);
            _waitingIcon = Mark(_routeBox, 340f, -40f, 18f, UiIcon.People, UiPalette.Amber);
            _routeEnd = Words(_routeBox, 72f, -12f, 290f, 52f, UiFace.Sign, 28, UiPalette.Cream);
            _routeEnd.gameObject.SetActive(false);
            // aboard, delivered, fares
            float[] x = { 12f, 138f, 264f }, w = { 122f, 122f, 108f };
            var icons = new[] { UiIcon.People, UiIcon.Check, UiIcon.Ticket };
            for (int i = 0; i < 3; i++)
            {
                _statMark[i] = Mark(_routeBox, x[i], -82f, 20f, icons[i], UiPalette.Muted);
                _statLabel[i] = Words(_routeBox, x[i] + 26f, -72f, w[i] - 28f, 19f, UiFace.Regular, 14, UiPalette.Muted);
                _statValue[i] = Words(_routeBox, x[i] + 26f, -89f, w[i] - 28f, 25f, UiFace.Bold, 18, UiPalette.Cream);
            }
            _hintIcon = Mark(_routeBox, 12f, -120f, 18f, UiIcon.Info, UiPalette.Cream);
            _hint = Words(_routeBox, 36f, -117f, 334f, 23f, UiFace.Bold, 16, UiPalette.Cream);
            // the level's own rows, as on a departure board
            var group = UiKit.Node(_routeBox, "level", UiKit.TopLeft, new Vector2(0f, -142f), new Vector2(RouteWidth, 46f));
            _levelGroup = group.gameObject;
            _rule = UiKit.Box(group, "rule", UiKit.TopLeft, new Vector2(12f, -1f), new Vector2(RouteWidth - 24f, 1f), UiPalette.Line, 0);
            _levelMark = Mark(group, 13f, -6f, 16f, UiIcon.Clock, UiPalette.Amber);
            _level = Words(group, 36f, -4f, 334f, 21f, UiFace.Bold, 15, UiPalette.Cream);
            _limitMark = Mark(group, 13f, -26f, 16f, UiIcon.Flag, UiPalette.Muted);
            _limits = Words(group, 36f, -24f, 334f, 21f, UiFace.Regular, 15, UiPalette.Muted);
            // a timetabled level: the time of day and the next stop's due time stand at the right of the two rows, the card keeps its height
            _timeOfDay = Words(group, LevelRight - 46f, -4f, 46f, 21f, UiFace.Bold, 15, UiPalette.Amber, TextAnchor.MiddleRight);
            _schedule = Words(group, LevelRight - DueWidth, -24f, DueWidth, 21f, UiFace.Regular, 15, UiPalette.Cream, TextAnchor.MiddleRight);
            _levelGroup.SetActive(false);
        }

        void BuildCrew(RectTransform root)
        {
            _crewBox = HudKit.Card(root, "Crew", UiKit.TopRight, new Vector2(-Margin, -Top), new Vector2(CrewWidth, 8 * 25 + 16));
            UiKit.Box(_crewBox, "line", UiKit.TopLeft, new Vector2(21f, -20f), new Vector2(4f, 7 * 25f), UiPalette.Teal, 0);      // the crew as stops on a line
            for (int i = 0; i < 8; i++)
            {
                _crewRow[i] = UiKit.Box(_crewBox, "Row" + i, UiKit.TopLeft, new Vector2(8f, -8f - i * 25), new Vector2(CrewWidth - 14f, 24f), UiPalette.Cream, UiMetrics.RadiusSmall).GetComponent<Image>();
                _crewRow[i].enabled = false;       // lit only on your own job
                _crewBar[i] = UiKit.Box(_crewBox, "bar" + i, UiKit.TopLeft, new Vector2(1f, -8f - i * 25), new Vector2(5f, 24f), UiPalette.Amber, 2).GetComponent<Image>();
                _crewBar[i].enabled = false;
                UiKit.Disc(_crewBox, UiKit.TopLeft, new Vector2(11f, -8f - i * 25), 24f, UiPalette.InkSunken, "markRim");
                UiStyle.Badge(_crewBox, "Mark" + i, new Vector2(0, 1), new Vector2(12f, -9f - i * 25), 22f, i, RoleColours[i]);
                _crewName[i] = Words(_crewBox, 42f, -8f - i * 25, 126f, 24f, UiFace.Bold, 15, UiPalette.Cream); _crewName[i].text = _loc.T("hud.role." + Keys[i]);
                _crewState[i] = Words(_crewBox, 170f, -8f - i * 25, 84f, 24f, UiFace.Regular, 14, UiPalette.Muted, TextAnchor.MiddleRight);
            }
        }

        void BuildAlerts(RectTransform root)
        {
            _alertRect = HudKit.Card(root, "Alerts", UiKit.Top, new Vector2(0f, -Top), new Vector2(AlertWidth, 44f));
            _alertPanel = _alertRect.gameObject;
            _alertRim = UiKit.Outline(_alertRect, UiTokens.Danger, UiMetrics.RadiusLarge, 2);
            var block = UiKit.Box(_alertRect, "block", UiKit.TopLeft, Vector2.zero, new Vector2(34f, 36f), UiTokens.Danger, UiMetrics.RadiusMedium);
            block.anchorMin = Vector2.zero; block.anchorMax = new Vector2(0f, 1f); block.pivot = new Vector2(0f, 0.5f); block.anchoredPosition = new Vector2(4f, 0f); block.sizeDelta = new Vector2(34f, -8f);
            _alertBlock = block.GetComponent<Image>();
            _alertIcon = UiKit.Icon(block, UiKit.Centre, Vector2.zero, 24f, UiIcon.Warning, UiPalette.Ink);
            _alerts = Words(_alertRect, 46f, -10f, AlertWidth - 56f, 24f, UiFace.Bold, 17, UiPalette.Cream, TextAnchor.UpperCenter);
            _alerts.resizeTextMinSize = 12;
        }

        void BuildStation(RectTransform root)
        {
            _stationBox = HudKit.Card(root, "Station", UiKit.Bottom, new Vector2(0, Top), new Vector2(StationMax, StationHeight));
            _sash = UiKit.Box(_stationBox, "sash", UiKit.Left, new Vector2(4f, 0f), new Vector2(7f, StationHeight - 16f), RoleColours[0], 3).GetComponent<Image>();
            var badge = UiStyle.Badge(_stationBox, "Plate", new Vector2(0, 0.5f), new Vector2(18f, 0), 72f, 0, RoleColours[0]); badge.pivot = new Vector2(0, 0.5f);
            _plate = badge.GetComponent<Image>(); _plateGlyph = badge.GetChild(0).GetComponent<Image>();
            _plateNumber = Words(badge, 0f, -6f, 72f, 60f, UiFace.SignHeavy, 44, UiPalette.Ink, TextAnchor.MiddleCenter);
            _plateName = Words(_stationBox, 102f, -6f, 340f, 36f, UiFace.Sign, 28, UiPalette.Cream);
            _status = Words(_stationBox, 102f, -42f, 340f, 25f, UiFace.Bold, 17, UiPalette.Cream);
            _prompt = Words(_stationBox, 102f, -70f, 340f, 26f, UiFace.Regular, 16, UiPalette.Amber);
            for (int i = 0; i < _caps.Length; i++)
            {
                _caps[i] = UiKit.KeyCap(_stationBox, UiKit.TopLeft, new Vector2(102f, -71f), "0", 24f, "key" + i);
                _capText[i] = _caps[i].GetComponentInChildren<Text>();
                _caps[i].gameObject.SetActive(false);
            }
            _ringRoot = new GameObject("Ring", typeof(RectTransform));
            var rr = (RectTransform)_ringRoot.transform; rr.SetParent(_stationBox, false); rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1, 0.5f); rr.anchoredPosition = new Vector2(-14, 0); rr.sizeDelta = new Vector2(56, 56);
            Fill(rr, UiArt.Ring(70), UiKit.Tok(UiPalette.Line));
            _ring = Fill(rr, UiArt.Ring(70), UiKit.Tok(UiStyle.Good)); _ring.type = Image.Type.Filled; _ring.fillMethod = Image.FillMethod.Radial360; _ring.fillOrigin = (int)Image.Origin360.Top;
        }

        void BuildHelp(RectTransform root)
        {
            _helpRect = HudKit.Card(root, "Help", UiKit.BottomRight, new Vector2(-40f, Top), new Vector2(HelpMax, 200f));
            _helpPanel = _helpRect.gameObject;
            HudKit.SignBand(_helpRect, UiIcon.Gamepad);
            _helpTitle = HudKit.BandText(_helpRect, HelpMax);
            _help = Words(_helpRect, 12f, -40f, HelpMax - 24f, 152f, UiFace.Regular, 14, UiPalette.Cream, TextAnchor.UpperLeft);
            _help.resizeTextMinSize = 12;
        }

        void BuildChip(RectTransform root)
        {
            _chip = HudKit.Card(root, "Details", UiKit.TopRight, new Vector2(-Margin, -Top), new Vector2(150f, 34f));
            _chipCap = UiKit.KeyCap(_chip, UiKit.TopLeft, new Vector2(8f, -5f), "Y", 24f);
            _chipKey = _chipCap.GetComponentInChildren<Text>();
            _chipText = Words(_chip, 40f, -5f, 120f, 24f, UiFace.Bold, 15, UiPalette.Cream);
        }

        void RenderChip()
        {
            if (!DetailsChipShown || !_chipStale) return;
            _chipStale = false;
            _chipKey.text = KeyBindings.Active.Label(KeyBindings.Details);
            float key = Mathf.Max(24f, UiKit.Width(_chipKey) + 14f);
            _chipCap.sizeDelta = new Vector2(key, 24f); _chipKey.rectTransform.sizeDelta = new Vector2(key, 24f);
            _chipText.text = _loc.T("hud.details");
            float words = Mathf.Min(140f, UiKit.Width(_chipText) + 2f);
            _chipText.rectTransform.anchoredPosition = new Vector2(key + 16f, -5f); _chipText.rectTransform.sizeDelta = new Vector2(words, 24f);
            _chip.sizeDelta = new Vector2(key + 16f + words + 10f, 34f);
            UiKit.FitShadow(HudKit.ShadowOf(_chip), _chip);
        }

        /// <summary>Gives the driver HUD's speed instrument its plate. Called once after both are made.</summary>
        public void BackDriverHud(DriverHudView hud)
        {
            _driverHud = hud;
            Canvas.sortingOrder = -10;           // this canvas is drawn first, so the plate lies behind the instrument
            var root = (RectTransform)Canvas.transform;
            _speedCard = HudKit.Card(root, "SpeedCard", UiKit.BottomLeft, DriverHudView.InstrumentRect.position, DriverHudView.InstrumentRect.size);
            var shadow = HudKit.ShadowOf(_speedCard); _speedCard.SetAsFirstSibling(); shadow.SetAsFirstSibling();
            var at = DriverHudView.InstrumentRect;
            _fuelCard = HudKit.Card(root, "FuelCard", UiKit.BottomLeft, new Vector2(at.x, at.yMax + 8f), new Vector2(at.width, 44f));
            _fuelText = Words(_fuelCard, 12f, -3f, at.width - 24f, 22f, UiFace.Bold, 16, UiPalette.Cream);
            var track = UiKit.Box(_fuelCard, "track", UiKit.TopLeft, new Vector2(12f, -28f), new Vector2(at.width - 24f, 9f), UiPalette.InkSunken, 4);
            _fuelFill = UiKit.Box(track, "fill", UiKit.Left, Vector2.zero, new Vector2(at.width - 24f, 9f), UiPalette.Teal, 4);
            _fuelFillImage = _fuelFill.GetComponent<Image>();
        }

        void SyncDriverCards()
        {
            if (_driverHud == null) return;
            bool driving = _driverHud.gameObject.activeSelf;       // only while driving
            HudKit.Active(_speedCard, driving); HudKit.Active(HudKit.ShadowOf(_speedCard), driving);
            var plate = _driverHud.PlateRect;
            Fit(_speedCard, plate.position, plate.size);
            HudKit.PlateTop = driving ? plate.yMax : 0f;
            // a gauge for a player is news only when the tank is: low, a pump ahead, at the pump
            bool fuel = driving && FuelFill >= 0f && (Full || FuelLow || FuelWarning.Length > 0);
            HudKit.Active(_fuelCard, fuel); HudKit.Active(HudKit.ShadowOf(_fuelCard), fuel);
            float width = Compact ? DriverHudView.SmallWarnWidth : plate.width;
            if (fuel) Fit(_fuelCard, new Vector2(plate.x, plate.yMax + 8f), new Vector2(width, 44f));
            HudKit.FuelTop = fuel ? _fuelCard.anchoredPosition.y + _fuelCard.sizeDelta.y : 0f;       // the map stands above it
            if (!fuel) return;
            HudKit.Set(_fuelText, FuelLine);
            _fuelText.rectTransform.sizeDelta = new Vector2(width - 24f, 22f);
            ((RectTransform)_fuelFill.parent).sizeDelta = new Vector2(width - 24f, 9f);
            _fuelFill.sizeDelta = new Vector2((width - 24f) * FuelFill, 9f);
            _fuelFillImage.color = UiKit.Tok(FuelLow ? UiPalette.Amber : UiPalette.Teal);
        }

        static void Fit(RectTransform card, Vector2 at, Vector2 size)
        {
            if (card.anchoredPosition == at && card.sizeDelta == size) return;
            card.anchoredPosition = at; card.sizeDelta = size; UiKit.FitShadow(HudKit.ShadowOf(card), card);
        }

        /// <summary>After a language change; everything else is rewritten by the next Render.</summary>
        public void Relabel()
        {
            for (int i = 0; i < 8; i++) _crewName[i].text = _loc.T("hud.role." + Keys[i]);
            _routeStamp = _crowdStamp = _hintStamp = _distanceStamp = _statusStamp = default;
            _helpWords = null; _promptFull = ""; _stationWidth = -1f; _moodShown = int.MinValue; _alertWas.Clear();
            _layout = -1; _chipStale = true;
        }

        public void ToggleHelp() => ShowHelp(!_helpPanel.activeSelf);
        public void ShowHelp(bool on) { _helpPanel.SetActive(on); HudKit.ShadowOf(_helpRect).gameObject.SetActive(on); _helpWords = null; }
        public bool HelpShown => _helpPanel.activeSelf;

        // ------------------------------------------------------------ redrawing

        /// <summary>Which words and numbers a text was last written from, so that it is formatted again only when they change.</summary>
        struct Stamp
        {
            string _words; int _a, _b, _c, _d; bool _set;
            public bool Changed(string words, int a = 0, int b = 0, int c = 0, int d = 0)
            {
                if (_set && ReferenceEquals(_words, words) && _a == a && _b == b && _c == c && _d == d) return false;
                _set = true; _words = words; _a = a; _b = b; _c = c; _d = d; return true;
            }
        }

        /// <summary>Redraw. you: the station you man or null. names: player names by id (empty offline).</summary>
        public void Render(ShiftView v, PlayerId me, StationId? you, IReadOnlyDictionary<ulong, string> names, int capacity, float doorOpen, string help)
        {
            float now = Time.unscaledTime;
            Watch(v, you, now);
            CrewShown = Full || now < _crewUntil;
            HudKit.CrewShown = CrewShown;
            DetailsChipShown = Compact && !Details && !CrewShown && now < _chipUntil && HudKit.TutorialWidth <= 0f && HudKit.HintWidth <= 0f && IncidentHud.ShownRight <= 0f;
            RenderRoute(v, capacity);
            RenderCrew(v, me, names);
            RenderChip();
            RenderAlerts(v);
            SyncDriverCards();
            RenderStation(v, you, doorOpen);
            _moving = DeclutterDriver && you == StationId.Driver && !v.Parked && v.Door == DoorState.Closed
                && v.SpeedKph > (_moving ? QuietUnderKph : QuietAboveKph);
            // a player is told once what they took; after that the plate is for jobs with something to press
            bool told = Compact && !Details && (!you.HasValue || you == StationId.Driver && v.Door == DoorState.Closed) && now >= _plateUntil;
            StationQuiet = _moving || told;
            HudKit.Visible(_stationBox, !_covered && !StationQuiet); HudKit.Visible(HudKit.ShadowOf(_stationBox), !_covered && !StationQuiet);
            HudKit.StationTop = StationQuiet ? 0f : Top + _stationBox.sizeDelta.y;
            RenderHelp(help);
            _boardString = Board ?? "";
            bool board = _boardString.Length > 0;
            HudKit.Active(_board.Root, board); HudKit.Active(_board.Shadow, board);
            if (board) PlaceBoard();
            HudKit.MapTitleTaken = board && _board.HasListTitle;
            RenderSummary(v);
            HudKit.Visible(_crewBox, !_covered && CrewShown); HudKit.Visible(HudKit.ShadowOf(_crewBox), !_covered && CrewShown);
            HudKit.Visible(_chip, !_covered && DetailsChipShown); HudKit.Visible(HudKit.ShadowOf(_chip), !_covered && DetailsChipShown);
            // the map keeps below whatever stands in the left column
            float column = board ? -_board.Root.anchoredPosition.y + _board.Height : Top + _routeBox.sizeDelta.y;
            HudKit.LeftColumnBottom = Mathf.Max(column, StationHudView.ShownBottom);
        }

        // what has just changed: the station you took, who is aboard the crew
        void Watch(ShiftView v, StationId? you, float now)
        {
            if (!Canvas.enabled) { _plateSeen = false; return; }          // a menu is in the way: say it again afterwards
            if (!_plateSeen || you != _plateStation)
            {
                _plateSeen = true; _plateStation = you;
                _plateUntil = now + PlateSeconds; _chipUntil = now + ChipSeconds; _chipStale = true;
            }
            long crew = 17;
            for (int i = 0; i < 8; i++) crew = crew * 31 + (long)v.Operators[i];
            if (_crewKnown && crew != _crewSeen && Networked) _crewUntil = now + PeekSeconds;
            _crewKnown = true; _crewSeen = crew;
        }

        void RenderRoute(ShiftView v, int capacity)
        {
            bool stop = v.NextStop >= 0;
            int metres = stop ? Mathf.Max(0, Mathf.RoundToInt(v.NextStopDistance)) : -1, waiting = stop ? v.NextStopWaiting : -1;
            string words = _loc.T(stop ? "hud.next_stop" : "game.route_end");
            if (_routeStamp.Changed(words, metres, waiting)) _route = stop ? string.Format(words, metres, waiting) : words;
            HudKit.Active(_distance, stop); HudKit.Active(_nextCaption, stop); HudKit.Active(_waiting, stop); _waitingIcon.enabled = stop; HudKit.Active(_routeEnd, !stop);
            if (stop)
            {
                string unit = _loc.T("hud.route.distance");
                if (_distanceStamp.Changed(unit, metres, waiting, Full ? 1 : 0))
                {
                    _distance.text = string.Format(unit, metres);
                    _nextCaption.text = _loc.T("hud.route.next");
                    _waiting.text = waiting.ToString();
                    _waitingIcon.rectTransform.anchoredPosition = Full ? new Vector2(358f - UiKit.Width(_waiting) - 22f, -40f) : new Vector2(280f - UiKit.Width(_waiting) - 22f, -36f);
                }
            }
            else HudKit.Set(_routeEnd, words);

            string score = _loc.T("game.shift.score");
            if (_crowdStamp.Changed(score, v.Aboard, capacity, v.Delivered, v.Fares))
            {
                _crowd = string.Format(score, v.Aboard, capacity, v.Delivered, v.Fares);
                _statLabel[0].text = _loc.T("hud.route.aboard"); _statLabel[1].text = _loc.T("hud.route.delivered"); _statLabel[2].text = _loc.T("hud.route.fares");
                _statValue[0].text = v.Aboard + "/" + capacity; _statValue[1].text = v.Delivered.ToString(); _statValue[2].text = v.Fares.ToString();
            }

            int kind = v.Boarding ? 0 : v.Docked && v.Door == DoorState.Closed ? 1 : stop && v.NextStopDistance < 60f ? 2 : v.Angry > 0 ? 3 : 4;
            string hint = _loc.T(kind == 0 ? "game.shift.boarding" : kind == 1 ? "game.shift.go" : kind == 2 ? "hud.brake" : kind == 3 ? "game.shift.angry" : "game.shift.lost");
            if (_hintStamp.Changed(hint, kind, kind == 3 ? v.Angry : kind == 4 ? v.Missed : 0, kind == 4 ? v.LeftAngry : 0))
            {
                _hint.text = kind == 3 ? string.Format(hint, v.Angry) : kind == 4 ? string.Format(hint, v.Missed, v.LeftAngry) : hint;
                uint colour = kind == 2 || kind == 3 ? UiTokens.Accent : kind == 1 ? UiStyle.Good : kind == 4 ? UiPalette.Muted : UiPalette.Cream;
                _hint.color = _hintIcon.color = UiKit.Tok(colour);
                _hintIcon.sprite = UiArt.Icon(kind == 0 ? UiIcon.Door : kind == 1 ? UiIcon.Check : kind == 2 || kind == 3 ? UiIcon.Warning : UiIcon.Info);
            }

            bool level = LevelLine.Length > 0;
            if (_levelGroup.activeSelf != level) _levelGroup.SetActive(level);
            HudKit.Set(_level, LevelLine); HudKit.Set(_limits, LevelLimits); HudKit.Set(_timeOfDay, LevelTime); HudKit.Set(_schedule, LevelSchedule);
            _schedule.color = UiKit.Tok(LevelLate ? UiTokens.Accent : UiPalette.Cream);

            // a count that went up is worth a few seconds
            float now = Time.unscaledTime;
            int bad = v.Angry + v.Missed + v.LeftAngry;
            if (_bad >= 0 && bad > _bad) _newsUntil = now + PeekSeconds;
            _bad = bad;
            if (LevelLimits != _limitsSeen)
            {
                if (!string.IsNullOrEmpty(_limitsSeen) && LevelLimits.Length > 0) _limitsUntil = now + PeekSeconds;
                _limitsSeen = LevelLimits;
            }

            bool full = Full;
            bool showHint = full || kind <= 1 || kind == 2 && v.SpeedKph > BrakeWorthKph || kind >= 3 && now < _newsUntil;
            bool showStats = full || v.Boarding || v.Docked;
            bool showClock = level && (full || LevelTime.Length > 0 || LevelSchedule.Length > 0);
            bool showLeft = level && (full || LevelSchedule.Length == 0 || LevelSecondsLeft >= 0f && LevelSecondsLeft <= UrgentSeconds);
            bool showLimits = level && (full || now < _limitsUntil);
            int layout = (full ? 1 : 0) | (showHint ? 2 : 0) | (showStats ? 4 : 0) | (showClock ? 8 : 0) | (showLeft ? 16 : 0) | (showLimits ? 32 : 0) | (level ? 64 : 0);
            if (layout != _layout) { _layout = layout; LayRoute(full, showHint, showStats, showClock, showLeft, showLimits, level); }
            if (full) { Narrow(_level, LevelTime.Length > 0 ? 50f : 0f); Narrow(_limits, LevelSchedule.Length > 0 ? DueWidth + 4f : 0f); }
            HudKit.RouteBottom = Top + _routeBox.sizeDelta.y;
        }

        static void Put(RectTransform rt, float x, float y, float w, float h) { rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); }

        static void Size(Text t, int size) { t.fontSize = size; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(12, size - 6); }

        static void Show(Graphic g, bool on) { if (g.enabled != on) g.enabled = on; }

        /// <summary>The two shapes of the route card: the full board (380 wide, fixed rows) and the small one that has only the rows with something to say.</summary>
        void LayRoute(bool full, bool hint, bool stats, bool clock, bool left, bool limits, bool level)
        {
            float width = full ? RouteWidth : CompactRouteWidth;
            Put(_well, 8f, 8f, width - 16f, full ? 60f : 48f);
            Put(_bullet, 14f, full ? 14f : 12f, full ? 48f : 40f, full ? 48f : 40f);
            _bulletFace.sizeDelta = Vector2.one * (full ? 42f : 34f);
            Size(_lineNumber, full ? 30 : 24); _lineNumber.rectTransform.sizeDelta = full ? new Vector2(40f, 42f) : new Vector2(32f, 34f);
            if (full) Put(_distance.rectTransform, 72f, 9f, 138f, 58f); else Put(_distance.rectTransform, 62f, 7f, 116f, 50f);     // tall enough for the CJK font's line
            Size(_distance, full ? 44 : 34);
            if (full) Put(_nextCaption.rectTransform, 210f, 14f, 154f, 20f); else Put(_nextCaption.rectTransform, 180f, 2f, 106f, 32f);     // two lines where the language needs them
            if (full) Put(_waiting.rectTransform, 236f, 37f, 128f, 24f); else Put(_waiting.rectTransform, 184f, 34f, 102f, 22f);
            if (full) Put(_routeEnd.rectTransform, 72f, 12f, 290f, 52f); else Put(_routeEnd.rectTransform, 62f, 10f, 224f, 44f);

            for (int i = 0; i < 3; i++)
            {
                Show(_statMark[i], stats); HudKit.Active(_statLabel[i], full); HudKit.Active(_statValue[i], stats);
            }
            HudKit.Active(_hint, hint); Show(_hintIcon, hint);
            Show(_levelMark, clock || left); Show(_limitMark, limits);
            HudKit.Active(_timeOfDay, clock); HudKit.Active(_schedule, clock); HudKit.Active(_level, left); HudKit.Active(_limits, limits);
            HudKit.Active(_rule, full);
            var group = (RectTransform)_levelGroup.transform;
            float height;
            if (full)
            {
                float[] x = { 12f, 138f, 264f }, w = { 122f, 122f, 108f };
                for (int i = 0; i < 3; i++)
                {
                    _statMark[i].rectTransform.anchoredPosition = new Vector2(x[i], -82f);
                    Put(_statValue[i].rectTransform, x[i] + 26f, 89f, w[i] - 28f, 25f);
                }
                _hintIcon.rectTransform.anchoredPosition = new Vector2(12f, -120f); Put(_hint.rectTransform, 36f, 117f, 334f, 23f);
                group.anchoredPosition = new Vector2(0f, -142f);
                _levelMark.rectTransform.anchoredPosition = new Vector2(13f, -6f); _limitMark.rectTransform.anchoredPosition = new Vector2(13f, -26f);
                Put(_level.rectTransform, 36f, 4f, 334f, 21f); Put(_limits.rectTransform, 36f, 24f, 334f, 21f);
                Put(_timeOfDay.rectTransform, LevelRight - 46f, 4f, 46f, 21f); Put(_schedule.rectTransform, LevelRight - DueWidth, 24f, DueWidth, 21f);
                _timeOfDay.alignment = TextAnchor.MiddleRight; _schedule.alignment = TextAnchor.MiddleRight;
                height = level ? RouteLevelHeight : RouteHeight;
            }
            else
            {
                float y = 60f;
                if (hint)
                {
                    _hintIcon.rectTransform.anchoredPosition = new Vector2(12f, -(y + 3f)); Put(_hint.rectTransform, 36f, y, width - 46f, 23f);
                    y += 25f;
                }
                if (stats)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 12f + i * 96f;
                        _statMark[i].rectTransform.anchoredPosition = new Vector2(x, -(y + 3f));
                        Put(_statValue[i].rectTransform, x + 26f, y, 64f, 25f);
                    }
                    y += 27f;
                }
                if (level && (clock || left || limits))
                {
                    group.anchoredPosition = new Vector2(0f, -y);
                    float row = 0f;
                    _levelMark.rectTransform.anchoredPosition = new Vector2(13f, -3f);
                    if (clock)
                    {
                        Put(_timeOfDay.rectTransform, 36f, row, 52f, 21f); Put(_schedule.rectTransform, 94f, row, width - 104f, 21f);
                        _timeOfDay.alignment = TextAnchor.MiddleLeft; _schedule.alignment = TextAnchor.MiddleLeft;
                        row += 22f;
                    }
                    if (left) { Put(_level.rectTransform, 36f, row, width - 46f, 21f); row += 22f; }
                    if (limits) { _limitMark.rectTransform.anchoredPosition = new Vector2(13f, -(row + 3f)); Put(_limits.rectTransform, 36f, row, width - 46f, 21f); row += 22f; }
                    y += row;
                }
                height = y + 4f;
            }
            var size = new Vector2(width, height);
            if (_routeBox.sizeDelta != size) { _routeBox.sizeDelta = size; UiKit.FitShadow(HudKit.ShadowOf(_routeBox), _routeBox); }
        }

        const float LevelLeft = 36f, LevelRight = 370f, DueWidth = 128f;
        static void Narrow(Text t, float by)
        {
            var size = new Vector2(LevelRight - LevelLeft - by, t.rectTransform.sizeDelta.y);
            if (t.rectTransform.sizeDelta != size) t.rectTransform.sizeDelta = size;
        }

        void RenderCrew(ShiftView v, PlayerId me, IReadOnlyDictionary<ulong, string> names)
        {
            for (int i = 0; i < 8; i++)
            {
                ulong op = v.Operators[(int)Order[i]];
                bool mine = op != 0 && op == me.Value;
                string who = op == 0 ? _loc.T("hud.auto") : mine ? _loc.T("hud.you") : names != null && names.TryGetValue(op, out var n) ? n : "P" + op;
                HudKit.Set(_crewState[i], who);
                // your own row is a cream sign with a marker: told apart by light and shape, not by colour alone
                _crewRow[i].enabled = mine; _crewBar[i].enabled = mine;
                _crewName[i].color = UiKit.Tok(mine ? UiPalette.Ink : op == 0 ? UiPalette.Muted : UiPalette.Cream);
                var face = mine ? UiFace.Black : op == 0 ? UiFace.Regular : UiFace.Bold;
                if (_crewState[i].font != UiFontSet.Get(face)) UiFontSet.Set(_crewState[i], face);
                _crewState[i].color = UiKit.Tok(mine ? UiPalette.Ink : op == 0 ? UiPalette.Muted : UiPalette.Cream);
            }
        }

        void RenderAlerts(ShiftView v)
        {
            var alerts = _alertLines; alerts.Clear();
            int danger = 0;          // 2 something is broken, 1 something needs a hand, 0 news
            if (v.Door == DoorState.Jammed) { alerts.Add(_loc.T("game.door.jammed")); danger = 2; }
            if (v.FuseBlown) { alerts.Add(_loc.T("game.fault.fuse")); danger = 2; }
            if (v.Overheating) { alerts.Add(_loc.T("game.fault.heat")); danger = 2; }
            if (v.Dispute) { alerts.Add(_loc.T("game.fare.dispute")); danger = Mathf.Max(danger, 1); }
            if (v.Complaints > 0) alerts.Add(F("game.complaints", v.Complaints));
            if (v.Unstrapped > 0) { alerts.Add(F("hud.loose", v.Unstrapped)); danger = Mathf.Max(danger, 1); }
            for (int i = 0; i < SystemKeys.Length; i++) if ((v.Broken & (1 << i)) != 0) { alerts.Add(_loc.T("game.break." + SystemKeys[i])); danger = 2; }
            for (int i = 0; i < BodyFaultKeys.Length; i++)
                if (((int)v.BodyFaults & (1 << i)) != 0) { alerts.Add(_loc.T("game.bodyfault." + BodyFaultKeys[i])); danger = 2; }
            if (FuelWarning.Length > 0) { alerts.Add(FuelWarning); danger = Mathf.Max(danger, FuelLow ? 2 : 1); }
            if (LevelAlert.Length > 0) { alerts.Add(LevelAlert); danger = 2; }
            if (RiderDown) { alerts.Add(_loc.T("hud.alert.rider_down")); danger = Mathf.Max(danger, 1); }
            alerts.AddRange(EventLines);
            if (Notice.Length > 0) alerts.Add(Notice);
            for (int i = alerts.Count - 1; i > 0; i--) if (alerts.IndexOf(alerts[i]) < i) alerts.RemoveAt(i);       // one failure, one line

            bool show = alerts.Count > 0;
            HudKit.Active(_alertRect, show); HudKit.Active(HudKit.ShadowOf(_alertRect), show);
            if (!show) { _alertText = ""; _alertWas.Clear(); return; }
            bool same = alerts.Count == _alertWas.Count;
            for (int i = 0; same && i < alerts.Count; i++) same = alerts[i] == _alertWas[i];
            float canvas = CanvasWidth;
            // what stands at the top: the route card on the left, the crew, a card or nothing on the right
            float corner = Mathf.Max(CrewShown ? CrewWidth : 0f, HudKit.TutorialWidth, HudKit.HintWidth, DetailsChipShown ? _chip.sizeDelta.x : 0f, IncidentHud.ShownRight);
            float left = Margin + (Full ? RouteWidth : CompactRouteWidth) + PanelGap, right = canvas - Margin - corner - PanelGap;
            if (same && danger == _alertLevel && canvas == _alertCanvas && left == _alertLeft && right == _alertRight) return;
            _alertWas.Clear(); _alertWas.AddRange(alerts); _alertCanvas = canvas; _alertLevel = danger; _alertLeft = left; _alertRight = right;
            if (alerts.Count == 1) _alertText = alerts[0];
            else
            {
                var sb = new StringBuilder();
                for (int i = 0; i < alerts.Count; i++) sb.Append(i > 0 ? "\n" : "").Append("• ").Append(alerts[i]);
                _alertText = sb.ToString();
            }
            _alerts.text = _alertText;
            _alerts.alignment = alerts.Count == 1 ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            uint colour = danger == 2 ? UiTokens.Danger : danger == 1 ? UiTokens.Accent : UiPalette.Teal;
            _alertBlock.color = UiKit.Tok(colour);
            _alertRim.color = UiKit.Tok(danger == 0 ? UiPalette.Line : colour);
            _alertIcon.sprite = UiArt.Icon(danger > 0 ? UiIcon.Warning : UiIcon.Info);
            _alertIcon.color = UiKit.Tok(danger == 0 ? UiPalette.Cream : UiPalette.Ink);

            // between the route card and whatever is top right, never over either of them
            float width = Mathf.Min(AlertWidth, right - left);
            // wide enough for the longest orders on one line; whatever still wraps gets the height for its lines at the full size
            var r = _alerts.rectTransform; r.sizeDelta = new Vector2(width - 56f, 26 * alerts.Count);
            float wanted = HudKit.Height(_alerts, width - 56f);
            float height = Mathf.Min(Mathf.Max(24f, wanted + 1f), AlertMaxHeight - 20f);       // beyond that the text shrinks
            float box = Mathf.Max(44f, height + 18f);
            r.sizeDelta = new Vector2(width - 56f, height);
            r.anchoredPosition = new Vector2(46f, -Mathf.Floor((box - height) / 2f));
            _alertRect.sizeDelta = new Vector2(width, box);
            float centre = Compact ? Mathf.Clamp(canvas * 0.5f, left + width * 0.5f, right - width * 0.5f) : (left + right) * 0.5f;
            _alertRect.anchoredPosition = new Vector2(centre - canvas * 0.5f, -Top);
            UiKit.FitShadow(HudKit.ShadowOf(_alertRect), _alertRect);
        }

        /// <summary>The width of the station plate: centred, and clear of the speed instrument on a narrow canvas.</summary>
        float StationWidth => Mathf.Clamp(CanvasWidth - 2f * (DriverHudView.InstrumentRect.xMax + 12f), StationMin, Compact ? CompactStationMax : StationMax);

        void RenderHelp(string help)
        {
            if (!_helpPanel.activeSelf) return;
            float canvasHeight = CanvasHeight, width = Mathf.Clamp((CanvasWidth - StationWidth) / 2f - 48f, 260f, HelpMax);
            float key = canvasHeight * 10000f + width + Mathf.Max(HudKit.RightColumnBottom, NeedsBoardView.ShownBottom, IncidentHud.ShownBottom) * 0.001f;
            if (help == _helpWords && key == _helpCanvas) return;
            _helpWords = help; _helpCanvas = key;
            HudKit.Set(_helpTitle, _loc.T("menu.settings.controls"));
            _help.text = help;
            _help.rectTransform.sizeDelta = new Vector2(width - 24f, 100f);
            float under = Mathf.Max(HudKit.RightColumnBottom, NeedsBoardView.ShownBottom, IncidentHud.ShownBottom);
            float above = Mathf.Max(264f, under + 8f);          // the crew list, or the card under it
            float height = Mathf.Min(HudKit.Height(_help, width - 24f) + 48f, Mathf.Clamp(canvasHeight - Top - above, 150f, 264f));
            _helpRect.sizeDelta = new Vector2(width, height);
            _help.rectTransform.sizeDelta = new Vector2(width - 24f, height - 46f);
            _helpTitle.rectTransform.sizeDelta = new Vector2(width - 46f, HudKit.Band - 6f);
            UiKit.FitShadow(HudKit.ShadowOf(_helpRect), _helpRect);
        }

        void RenderSummary(ShiftView v)
        {
            bool judged = LevelResult.Length > 0, finished = judged || v.Finished && !HideSummary;
            HudKit.Active(_ticket.Root, finished);
            Cover(finished);
            if (!finished) { _moodShown = int.MinValue; return; }
            string title = judged ? LevelTitle : _loc.T(SummaryTitleKey(Networked, Client));
            string body = judged ? LevelResult : string.Join("\n", F("game.summary.delivered", v.Delivered), F("game.summary.fares", v.Fares), F("game.summary.missed", v.Missed),
                F("game.summary.walked", v.LeftAngry), F("game.summary.disputes", v.DisputesLost), F("game.summary.luggage", v.RoofLost), F("game.summary.rulings", v.Upheld, v.Upheld + v.Overruled), Verdict(v)) + (Extra.Length > 0 ? "\n" + Extra : "") + (Readiness.Length > 0 ? "\n" + Readiness : "");
            if (Report.Length > 0) body += "\n" + Report;
            float canvas = CanvasHeight;
            if (title == _summaryTitle && body == _summary && canvas == _summaryCanvas && _mood == _moodShown) return;
            _summaryTitle = title; _summary = body; _summaryCanvas = canvas; _moodShown = _mood;
            // the stars are drawn as shapes: find the line that says their number
            string stars = _loc.T("game.result.stars"), cash = _loc.T("game.result.cash");
            int earned = -1; string starLine = null;
            for (int n = 0; n <= 5 && earned < 0; n++) if (body.Contains(starLine = string.Format(stars, n))) earned = n;
            int hole = cash.IndexOf('{');
            _ticket.Fill(title, body, earned, s => s == starLine, hole > 0 ? cash.Substring(0, hole).Trim() : "", _mood, canvas);
        }

        /// <summary>While the ticket is up the other panels are not drawn; what they say stays as it is.</summary>
        void Cover(bool on)
        {
            if (on == _covered) return;
            _covered = on;
            HudKit.Cover(on);          // the map, the station and needs boards, the tutorial card and the ping wheel
            foreach (var rt in new[] { _routeBox, _crewBox, _chip, _alertRect, _stationBox, _helpRect, _board.Root, _speedCard })
            {
                if (rt == null) continue;
                HudKit.Visible(rt, !on); HudKit.Visible(HudKit.ShadowOf(rt), !on);
            }
            if (_driverHud != null) HudKit.Visible((RectTransform)_driverHud.transform, !on);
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

        static bool ActionPrompt(string key) => key.StartsWith("game.action.") || key == "game.roof.climb" || key == "game.help.take";

        void RenderStation(ShiftView v, StationId? you, float doorOpen)
        {
            string status = "", promptKey = "", prompt = null; float meter = -1f;
            if (!you.HasValue)
            {
                _plate.color = _sash.color = UiKit.Tok(UiPalette.Muted); _plateGlyph.enabled = false;
                HudKit.Set(_plateNumber, "-"); HudKit.Set(_plateName, _loc.T("game.station.none"));
                status = v.Parked ? _loc.T("game.parked") : _loc.T("game.autopilot"); promptKey = "game.help.take";
                _statusFrom = -1;
                SetStation(status, promptKey, _loc.T(promptKey), meter);
                return;
            }
            int i = System.Array.IndexOf(Order, you.Value);
            _plate.color = _sash.color = UiKit.Tok(RoleColours[i]); _plateGlyph.enabled = true; _plateGlyph.sprite = UiStyle.RoleGlyph(i);
            HudKit.Set(_plateNumber, ""); HudKit.Set(_plateName, _loc.T("hud.role." + Keys[i]));
            switch (you.Value)
            {
                case StationId.Driver:
                {
                    string words = _loc.T("hud.speed_now"); int kph = Mathf.RoundToInt(v.SpeedKph);
                    status = _statusStamp.Changed(words, kph) || _statusFrom != i ? string.Format(words, kph) : _statusWords;
                    promptKey = v.Door != DoorState.Closed ? "game.doors_hold" : v.Parked ? "game.parked" : "game.help.drive";
                    break;
                }
                case StationId.DoorOperator:
                    status = _loc.T("game.door." + v.Door.ToString().ToLowerInvariant());
                    promptKey = v.Door == DoorState.Open || v.Door == DoorState.Opening ? "game.action.close" : "game.action.open"; meter = doorOpen;
                    break;
                case StationId.Conductor:
                    status = F("game.fare.queue", v.FareQueue); promptKey = v.Dispute ? "game.action.settle" : "game.action.fare"; meter = 1f - Mathf.Clamp01(v.FareQueue / 8f);
                    break;
                case StationId.Mechanic:
                    status = F("game.engine", Mathf.RoundToInt(v.Heat), Mathf.RoundToInt(v.Fuel), Mathf.RoundToInt(v.Tyres)); promptKey = v.Broken != 0 ? "game.action.fix_damage" : "game.action.repair"; meter = 1f - Mathf.Clamp01(v.Heat / 100f);
                    if (BodyPrompt != null) { promptKey = "game.action.body"; prompt = BodyPrompt; }
                    break;
                case StationId.Entertainer:
                    status = _loc.T("game.music." + v.Music.ToString().ToLowerInvariant()); promptKey = "game.action.music";
                    break;
                case StationId.Navigator:
                    status = v.NextStop >= 0 ? F("game.callout", Mathf.Max(0, Mathf.RoundToInt(v.NextStopDistance)), v.NextStopWaiting) : _loc.T("game.route_end"); promptKey = "hud.navigator";
                    break;
                case StationId.RoofOperator:
                    status = F("game.roof", v.RoofItems, v.Unstrapped, v.RoofLost); promptKey = AtRack ? "game.action.strap" : "game.roof.climb"; meter = v.RoofItems == 0 ? 1f : 1f - (float)v.Unstrapped / v.RoofItems;
                    break;
                case StationId.Supervisor:
                    status = v.Complaints > 0 ? F("game.complaint", Mathf.RoundToInt(v.ComplaintKph), Mathf.RoundToInt(DemoShift.PeeveSpeedMps * 3.6f), v.ComplaintLurch.ToString("0.0"), DemoShift.PeeveLurchMps2.ToString("0.0")) : F("game.complaints", 0);
                    promptKey = v.Complaints > 0 ? "game.action.rule" : "hud.supervisor";
                    if (v.Complaints > 0) prompt = F(promptKey, v.Stamps);
                    break;
            }
            _statusFrom = i;
            SetStation(status, promptKey, prompt ?? _loc.T(promptKey), meter);
        }

        void SetStation(string status, string promptKey, string prompt, float meter)
        {
            _statusWords = status;
            HudKit.Set(_status, status);
            float width = StationWidth;
            bool ring = meter >= 0f;
            bool resized = width != _stationWidth || ring != _stationRing;
            float room = width - 102f - (ring ? 80f : 10f);
            if (resized)
            {
                _stationWidth = width; _stationRing = ring;
                _plateName.rectTransform.sizeDelta = new Vector2(room, 36f); _status.rectTransform.sizeDelta = new Vector2(room, 25f);
                _ringRoot.SetActive(ring);
            }
            if (resized || prompt != _promptFull || ActionPrompt(promptKey) != _promptKeys) LayPrompt(promptKey, prompt, room, width);
            if (!ring) return;
            if (_ring.fillAmount != meter) _ring.fillAmount = meter;
            _ring.color = UiKit.Tok(meter < 0.34f ? UiTokens.Danger : meter < 0.67f ? UiTokens.Accent : UiStyle.Good);
        }

        /// <summary>"Space / Pad 2: take the next fare" is shown as key caps and words; anything else as it stands.</summary>
        void LayPrompt(string key, string prompt, float room, float width)
        {
            _promptFull = prompt; _promptKeys = ActionPrompt(key);
            string words = prompt; int caps = 0; float x = 102f;
            if (_promptKeys)
            {
                int at = prompt.IndexOf('：'); if (at < 0) at = prompt.IndexOf(':');
                if (at > 0 && at <= 28)
                {
                    var keys = prompt.Substring(0, at).Trim().Split(new[] { " / " }, System.StringSplitOptions.RemoveEmptyEntries);
                    for (; caps < keys.Length && caps < _caps.Length; caps++)
                    {
                        _caps[caps].gameObject.SetActive(true);
                        _capText[caps].text = keys[caps];
                        float w = Mathf.Max(24f, UiKit.Width(_capText[caps]) + 14f);
                        _caps[caps].sizeDelta = new Vector2(w, 24f); _capText[caps].rectTransform.sizeDelta = new Vector2(w, 24f);
                        _caps[caps].anchoredPosition = new Vector2(x, -71f);
                        x += w + 6f;
                    }
                    words = prompt.Substring(at + 1).Trim();
                }
            }
            for (int i = caps; i < _caps.Length; i++) _caps[i].gameObject.SetActive(false);
            if (caps > 0) x += 2f;
            _prompt.color = UiKit.Tok(caps > 0 ? UiPalette.Cream : UiPalette.Amber);
            HudKit.Set(_prompt, words);
            // words that do not fit beside their keys (narrow plate, long language) get a line of their own and the plate grows
            float beside = 102f + room - x;
            bool below = UiKit.Width(_prompt) > beside;
            float height = !below ? StationHeight : caps > 0 ? StationHeight + 26f : StationHeight + 20f;
            _prompt.rectTransform.anchoredPosition = !below ? new Vector2(x, -70f) : caps > 0 ? new Vector2(102f, -98f) : new Vector2(102f, -68f);
            _prompt.rectTransform.sizeDelta = !below ? new Vector2(beside, 26f) : caps > 0 ? new Vector2(width - 112f, 26f) : new Vector2(room, 48f);
            if (_stationBox.sizeDelta == new Vector2(width, height)) return;
            _stationBox.sizeDelta = new Vector2(width, height); UiKit.FitShadow(HudKit.ShadowOf(_stationBox), _stationBox);
            _sash.rectTransform.sizeDelta = new Vector2(7f, height - 16f);
        }

        string F(string key, params object[] args) => string.Format(_loc.T(key), args);

        static Image Fill(RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject("fill", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>(); img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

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
