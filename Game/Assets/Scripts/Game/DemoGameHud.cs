using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Recovery;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A07 / F03: the station HUD plates, the Needs Board and the local ping wheel on the shift HUD. CANDIDATE look (HudCatalogue layout, UiTokens colours),
    /// awaiting a visual review. The plates read the shift view (the host fills its readouts from its DemoShift, a client is sent them) and the Needs Board
    /// reads the shift on the host and the board message on a client. A confirmed ping goes to the whole crew (DemoGameNet).
    /// Switched on by <see cref="StationHuds"/> (default: on in a played game, off in automated runs).
    /// A played game (<see cref="TidyHud"/>) shows the essentials; the details key (<see cref="ToggleDetails"/>) brings the rest.
    /// </summary>
    public sealed partial class DemoGame
    {
        public bool StationHuds { get; set; }
        bool _tidyHud;
        /// <summary>
        /// The layout a player gets (default: on in a played game, off in automated runs): the old key help starts hidden (H shows it),
        /// one controls hint stands at a time, and the team layers (ping wheel, station plates, Needs Board) wait for a second player.
        /// </summary>
        public bool TidyHud { get => _tidyHud; set { _tidyHud = value; if (ShiftHud != null) { ShiftHud.ShowHelp(!value); ShiftHud.DeclutterDriver = value; LayHud(); } } }
        /// <summary>The player asked for what the driving screen leaves out: crew, map, counts, the level's rules, fuel.</summary>
        public bool DetailsShown { get; private set; }
        public void ToggleDetails() { DetailsShown = !DetailsShown; LayHud(); }
        /// <summary>A doorway is of interest when the bus stands at a stop.</summary>
        const float DoorStopM = 25f, DoorStopKph = 5f;

        // which shape each part of the screen has; cheap, so it is simply said again with every redraw
        void LayHud()
        {
            if (ShiftHud != null) { ShiftHud.Compact = TidyHud; ShiftHud.Details = DetailsShown; ShiftHud.RiderDown = TidyHud && AnyRiderDown(); }
            if (RoamHud != null) { RoamHud.Compact = TidyHud; RoamHud.Details = DetailsShown; }
            if (_tutorialHud != null) _tutorialHud.Compact = TidyHud;
            if (Hud != null)
            {
                Hud.Small = TidyHud;
                Hud.ClosedDoorShown = !TidyHud || DetailsShown || Shift != null && View.SpeedKph < DoorStopKph && (View.Docked || View.NextStop >= 0 && View.NextStopDistance < DoorStopM);
            }
        }
        /// <summary>The ping wheel, the plates and the board are for a crew; alone, the shift HUD already says it all.</summary>
        bool TeamHud => StationHuds && (!TidyHud || Net?.Session != null && Net.Session.PlayerCount > 1);
        readonly Dictionary<StationId, StationHudView> _stationViews = new Dictionary<StationId, StationHudView>();
        readonly List<NeedsBoardItem> _needItems = new List<NeedsBoardItem>();
        readonly List<StationId> _myStations = new List<StationId>();
        public NeedsBoardView NeedsBoardHud { get; private set; }
        public PingWheelView PingHud { get; private set; }
        public PingWheelModel PingModel { get; private set; }
        /// <summary>The station whose plate is on screen, or null.</summary>
        public StationId? StationHudShown { get; private set; }
        /// <summary>Test seam: while set, this aims the ping wheel instead of the stick and the mouse (x right, y up, 1 = the rim).</summary>
        public System.Func<Vector2> PingAim { get; set; }
        Vector2 _pingStick;

        /// <summary>The views' canvases that exist now (they follow the interface-size setting).</summary>
        public IEnumerable<Canvas> HudCanvases()
        {
            foreach (var v in _stationViews.Values) if (v != null) yield return v.Canvas;
            if (NeedsBoardHud != null) yield return NeedsBoardHud.Canvas;
            if (PingHud != null) yield return PingHud.Canvas;
            if (_tutorialHud != null) yield return _tutorialHud.Canvas;
            if (RoamHud != null) yield return RoamHud.Canvas;
            if (StartHintCanvas != null) yield return StartHintCanvas;
        }

        StationHudView ViewFor(StationId station)
        {
            if (_stationViews.TryGetValue(station, out var v) && v != null) return v;
            var panel = HudCatalogue.PanelFor(station);
            if (panel == null || panel.External) return null;
            v = StationHudView.Create(panel, _loc.T, transform);
            v.Canvas.enabled = false; _stationViews[station] = v; ApplyScaleToHudCanvas(v.Canvas);
            return v;
        }

        void ApplyScaleToHudCanvas(Canvas canvas)
        {
            if (canvas != null && Settings != null && canvas.TryGetComponent<UnityEngine.UI.CanvasScaler>(out var scaler)) scaler.referenceResolution = DriverHudView.Reference / GameSettings.UiScales[Settings.UiScale];
        }

        /// <summary>Every frame in a shift: opens, aims and confirms the ping wheel.</summary>
        void UpdatePing()
        {
            if (!TeamHud || InDepot) { if (PingModel != null) { if (PingModel.IsOpen) PingModel.Cancel(); PingHud.Refresh(); } return; }
            if (PingModel == null)
            {
                PingModel = new PingWheelModel(Me);
                PingModel.Requested += req =>
                {
                    Notice = string.Format(_loc.T("hud.ping.sent"), _loc.T(PingWheelModel.LabelKey(req.Kind))); _noticeFor = NoticeSeconds;
                    LastPing = req;
                    SendPing(req.Kind);
                };
                PingHud = PingWheelView.Create(PingModel, _loc.T, transform); ApplyScaleToHudCanvas(PingHud.Canvas);
            }
            var keys = KeyBindings.Active;
            bool blocked = Menu != null && Menu.Blocking;
            if (blocked) { if (PingModel.IsOpen) PingModel.Cancel(); PingHud.Refresh(); return; }
            if ((keys.Down(KeyBindings.Ping) || keys.Held(KeyBindings.Ping)) && !PingModel.IsOpen) { PingModel.Open(); _pingStick = Vector2.zero; }
            if (PingModel.IsOpen)
            {
                if (PingAim != null) { var a = PingAim(); PingModel.Aim(a.x, a.y); }
                else
                {
                    var stick = new Vector2(PlayerAxes.Stick("Stick X"), PlayerAxes.Stick("Stick Y"));
                    if (stick.sqrMagnitude > 0.01f) _pingStick = stick;
                    else { _pingStick += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 0.2f; if (_pingStick.sqrMagnitude > 1f) _pingStick.Normalize(); }
                    PingModel.Aim(_pingStick.x, _pingStick.y);
                }
                if (GameKeys.Down(KeyCode.RightArrow)) PingModel.Step(1);
                if (GameKeys.Down(KeyCode.LeftArrow)) PingModel.Step(-1);
                if (!keys.Held(KeyBindings.Ping)) PingModel.Confirm(Time.unscaledTimeAsDouble);
            }
            PingHud.Refresh();
        }

        /// <summary>The last ping the local player sent (local only: nobody else sees it).</summary>
        public PingRequest? LastPing { get; private set; }

        /// <summary>Ten times a second: shows the plate of the station this player holds, and the Needs Board.</summary>
        bool AnyRiderDown()
        {
            if (Crowd == null) return false;
            foreach (var r in Crowd.Riders) if (r.Aboard && r.Down) return true;
            return false;
        }

        void UpdateStationHuds()
        {
            LayHud();
            bool live = TeamHud && Bus != null && !InDepot && Shift != null && (Menu == null || !Menu.Open);
            StationId? want = live ? Station : null;
            if (want.HasValue && ViewFor(want.Value) == null) want = null;          // the driver's panel is the driver HUD itself
            StationHudShown = want;
            foreach (var pair in _stationViews) if (pair.Value != null) pair.Value.Canvas.enabled = want == pair.Key;
            ShiftHud.DockBoard(want.HasValue && (want == StationId.Entertainer || want == StationId.Supervisor || want == StationId.Navigator));
            if (RoamHud != null) RoamHud.Lowered = want.HasValue;          // a player with a plate is not driving: the speed card is gone, the map can go down
            if (want.HasValue) { var v = _stationViews[want.Value]; FeedStationHud(want.Value, v.Model); v.Render(); }

            // one card at a time in the right column: the tutorial strip, the key help and the start hint all stand where the board does
            bool covered = _tutorialHud != null && _tutorialHud.Canvas.enabled || TidyHud && (ShiftHud.HelpShown || StartHintShown);
            bool needs = live && (!Replica || View.BoardReceived);
            if (needs && NeedsBoardHud == null) { NeedsBoardHud = NeedsBoardView.Create(_loc.T, transform); ApplyScaleToHudCanvas(NeedsBoardHud.Canvas); }
            if (NeedsBoardHud != null)
            {
                NeedsBoardHud.Canvas.enabled = needs && !covered;           // still fed while covered, so it is current when it returns
                if (needs)
                {
                    _needItems.Clear(); _myStations.Clear();
                    foreach (var e in NeedsTriage.Rank(Replica ? View.BoardRows() : Shift.NeedsBoard())) _needItems.Add(new NeedsBoardItem(e.PassengerId, e.LabelKey, e.Helper, e.Urgency));
                    MyStations(_myStations);
                    NeedsBoardHud.Model.Update(_needItems, _myStations); NeedsBoardHud.Refresh();
                    // a player's screen carries the board while it asks something of them
                    if (TidyHud && !DetailsShown) NeedsBoardHud.Canvas.enabled = !covered && NeedsMine();
                }
            }
        }

        bool NeedsMine()
        {
            var rows = NeedsBoardHud.Model.Rows;
            for (int i = 0; i < rows.Count; i++) if (rows[i].ForMyStation) return true;
            return false;
        }

        void FeedStationHud(StationId station, StationHudModel m)
        {
            string p = HudCatalogue.PanelIdFor(station);
            var v = View;
            if (station == StationId.DoorOperator)
            {
                var state = Replica ? v.Door : Shift.Door.State;
                m.Show(p + ".primary", _loc.T("hud.st.door.word." + state.ToString().ToLowerInvariant()));
                if (state == DoorState.Jammed) m.Show(p + ".warn"); else m.Hide(p + ".warn");
            }
            if (Shift == null || Replica && !v.StatusReceived) return;
            if (!Replica) FillReadouts(v);
            switch (station)
            {
                case StationId.Navigator:
                {
                    int next = v.NextStop;
                    if (next < 0) { m.Hide(p + ".primary"); m.Hide(p + ".secondary"); break; }
                    m.Show(p + ".primary", Mathf.Max(0, Mathf.RoundToInt(v.NextStopDistance)));
                    // on a generated line a corner that is near takes the place of the stop count, and leaving the route warns
                    bool corner = Guide != null && (Guide.Against || Guide.Next != null && Guide.Metres <= StationTurnM);
                    m.Show(p + ".secondary", corner ? TurnWords() : (next + 1) + "/" + Shift.StopCount);
                    if (Guide != null && Guide.Off) m.Show(p + ".warn"); else m.Hide(p + ".warn");
                    break;
                }
                case StationId.Conductor:
                    m.Show(p + ".primary", v.Fares); m.Show(p + ".secondary", v.Fares * DemoShift.Fare);
                    if (v.Dispute) m.Show(p + ".warn"); else m.Hide(p + ".warn");
                    break;
                case StationId.DoorOperator: m.Show(p + ".secondary", v.DoorWaiting); break;
                case StationId.Mechanic:
                    m.Show(p + ".primary", v.WearPct.ToString());
                    m.Show(p + ".secondary", Mathf.RoundToInt(Mathf.Clamp01(v.Heat / MechanicLogic.HeatMax) * 100f).ToString());
                    if (v.Overheating) m.Show(p + ".warn"); else m.Hide(p + ".warn");
                    break;
                case StationId.RoofOperator:
                    m.Show(p + ".primary", v.Unstrapped); m.Show(p + ".secondary", v.RoofItems - v.Unstrapped);
                    break;
                case StationId.Entertainer:
                    m.Show(p + ".primary", v.NoisePct.ToString()); m.Show(p + ".secondary", v.MoodPct.ToString());
                    if (v.NoisePct >= 100) m.Show(p + ".warn"); else m.Hide(p + ".warn");
                    break;
                case StationId.Supervisor:
                    m.Show(p + ".primary", v.Complaints); m.Show(p + ".secondary", v.Stamps);
                    break;
            }
        }
    }
}
