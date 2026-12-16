using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;

namespace TerribleTransit.UI
{
    /// <summary>
    /// A02 integration: maps SessionService state/events onto MenuFlow screens. SessionService is the single source of truth:
    /// the bridge keeps no copy of state/roster (it reads the service on demand); it only remembers presentation data
    /// (status key of the shown screen, a rejoin token the app offered, and that a join is in flight).
    /// Rules: session state decides which screens are legal; Back/Leave to Title while in a session leaves the session;
    /// a session that ends unexpectedly shows a reason-specific screen (ConnectionError or HostLost), local leaves show Title.
    /// Caller pumps the transport and then calls Tick() (a refused/timed-out Join produces no state change in SessionService).
    /// This is logic only: TerribleTransit.Game.MenuController draws it.
    /// </summary>
    public sealed class SessionMenuBridge : IDisposable
    {
        public const string KeyVersion = "menu.error.version", KeyFull = "menu.error.full", KeyKicked = "menu.error.kicked", KeyHostLost = "menu.error.host_lost",
            KeyTimeout = "menu.error.timeout", KeyGeneric = "menu.error.generic", KeyRejoinFailed = "menu.error.rejoin_failed";

        readonly MenuFlow _menu; readonly SessionService _svc; readonly SessionOptions _hostOptions;
        bool _applying, _localLeave, _joining, _suppressEnd; SessionState _lastLive = SessionState.None; RejoinToken? _offer;

        /// <summary>Localisation key describing why the current session-driven screen is shown (null when not applicable).</summary>
        public string StatusKey { get; private set; }
        /// <summary>Raised when the roster or player count changed (Lobby UI refresh).</summary>
        public event Action RosterChanged;

        // roster exposure: always read from the service
        public SessionState State => _svc.State;
        public IReadOnlyList<PlayerInfo> Players => _svc.Players;
        public int PlayerCount => _svc.PlayerCount;
        public int MaxPlayers => _svc.MaxPlayers;
        public bool IsHost => _svc.IsHost;
        public PlayerId LocalPlayer => _svc.LocalPlayer;
        public bool HasRejoinOffer => _offer.HasValue;

        public SessionMenuBridge(MenuFlow menu, SessionService service, SessionOptions hostOptions)
        {
            _menu = menu ?? throw new ArgumentNullException(nameof(menu)); _svc = service ?? throw new ArgumentNullException(nameof(service)); _hostOptions = hostOptions;
            _svc.StateChanged += OnState; _svc.PlayerCountChanged += OnCount; _svc.PlayerJoined += OnJoined; _svc.PlayerLeft += OnLeft; _svc.ProtocolViolation += OnViolation;
            _menu.Command += OnCommand; _menu.ScreenChanged += OnScreen;
        }

        public void Dispose()
        {
            _svc.StateChanged -= OnState; _svc.PlayerCountChanged -= OnCount; _svc.PlayerJoined -= OnJoined; _svc.PlayerLeft -= OnLeft; _svc.ProtocolViolation -= OnViolation;
            _menu.Command -= OnCommand; _menu.ScreenChanged -= OnScreen;
        }

        // ------------------------------------------------------------ app-facing API
        public Result Join(string ticket, string buildId)
        {
            var r = _svc.Join(ticket, buildId); if (!r.IsOk) { Fail(KeyGeneric); return r; }
            _joining = true; return r;
        }
        /// <summary>The app delivers a rejoin token (issued by the host, out of band). Offered until used or the user returns to Title.</summary>
        public void OfferRejoin(RejoinToken token) { _offer = token; }
        public Result Leave() { Result r; _localLeave = true; try { r = _svc.Leave(LeaveReason.Local); } finally { _localLeave = false; } _offer = null; ShowTitle(); return r; }
        /// <summary>Call after pumping the transport: detects a Join that was refused or never connected.</summary>
        public void Tick() { CheckJoinFailure(); }
        /// <summary>The app called SessionService.Join itself: watch that attempt for refusal.</summary>
        public void ExpectJoin() { _joining = true; }

        // ------------------------------------------------------------ menu -> session
        void OnCommand(string id)
        {
            switch (id)
            {
                case "play": { var r = _svc.CreateSession(_hostOptions); if (!r.IsOk) Fail(KeyGeneric); return; }
                case "ready": { int me = IndexOfLocal(); if (me >= 0) _svc.SetReady(!_svc.Players[me].Ready); return; }
                case "start": _svc.StartShift(new ShiftStartParams()); return;
                case "endshift": _svc.EndShift(); return;
                case "again": if (_svc.State == SessionState.Results && _svc.IsHost) _svc.ReturnToLobby(); return;      // clients wait for the host: OnScreen bounces them back
                case "rejoin": Rejoin(); return;
            }
        }

        int IndexOfLocal() { var p = _svc.Players; for (int i = 0; i < p.Count; i++) if (p[i].Id == _svc.LocalPlayer) return i; return -1; }

        void Rejoin()
        {
            if (!_offer.HasValue) { EndSessionQuietly(); Fail(KeyHostLost); return; }
            var tok = _offer.Value; EndSessionQuietly();
            var r = _svc.TryRejoin(tok); if (!r.IsOk) { Fail(KeyRejoinFailed); return; }
            _offer = null; Apply(_svc.State);
        }

        void EndSessionQuietly() { _suppressEnd = true; _localLeave = true; try { _svc.Leave(LeaveReason.Local); } finally { _localLeave = false; _suppressEnd = false; } }

        void OnScreen(Screen from, Screen to)
        {
            if (_applying) return;
            var st = _svc.State;
            if (st == SessionState.None || st == SessionState.Closed) { if (to == Screen.Title) _offer = null; return; }
            if (to == Screen.Title) { _localLeave = true; try { _svc.Leave(LeaveReason.Local); } finally { _localLeave = false; } _offer = null; return; }
            if (!Allowed(st, to)) Show(DefaultFor(st));
        }

        // ------------------------------------------------------------ session -> menu
        void OnState(SessionState old, SessionState now)
        {
            if (now == SessionState.Closed) return;
            if (now != SessionState.None) { _lastLive = now; if (now == SessionState.Lobby) _joining = false; Apply(now); return; }
            var from = _lastLive; _lastLive = SessionState.None; _joining = false;
            if (_suppressEnd) return;
            if (_localLeave) { ShowTitle(); return; }
            var why = _svc.LastLeaveReason;
            if (from == SessionState.Reconnecting) { Fail(KeyRejoinFailed); return; }
            switch (why)
            {
                case LeaveReason.Kicked: Fail(KeyKicked); break;
                case LeaveReason.VersionMismatch: Fail(KeyVersion); break;
                case LeaveReason.FullSession: Fail(KeyFull); break;
                case LeaveReason.HostLost: ShowLost(KeyHostLost); break;
                case LeaveReason.Timeout: ShowLost(KeyTimeout); break;
                case LeaveReason.TransportError: ShowLost(KeyTimeout); break;
                case LeaveReason.Malformed: Fail(KeyGeneric); break;
                default: ShowTitle(); break;
            }
        }

        void OnViolation(ErrorCode c, string why) { CheckJoinFailure(); }
        void OnCount(int n) { RosterChanged?.Invoke(); }
        void OnJoined(PlayerInfo p) { RosterChanged?.Invoke(); }
        void OnLeft(PlayerId p, LeaveReason r) { RosterChanged?.Invoke(); }

        void CheckJoinFailure()
        {
            if (!_joining || _svc.State != SessionState.None || _svc.Role != SessionRole.None) return;
            _joining = false;
            switch (_svc.LastLeaveReason)
            {
                case LeaveReason.VersionMismatch: Fail(KeyVersion); break;
                case LeaveReason.FullSession: Fail(KeyFull); break;
                case LeaveReason.Kicked: Fail(KeyKicked); break;             // host refuses new players (shift running) or kicked
                default: Fail(KeyTimeout); break;
            }
        }

        // ------------------------------------------------------------ screen rules
        static bool Allowed(SessionState st, Screen s)
        {
            switch (st)
            {
                case SessionState.Lobby: return s == Screen.Lobby || s == Screen.RouteSelect || s == Screen.Levels;
                case SessionState.Loading: case SessionState.InShift: return s == Screen.InShift || s >= Screen.Settings && s <= Screen.SettingsAccessibility;   // settings open over a running shift
                case SessionState.Results: return s == Screen.Results;
                case SessionState.Reconnecting: case SessionState.Recovering: return s == Screen.Reconnecting;
                case SessionState.HostLost: return s == Screen.HostLost;
            }
            return true;
        }
        static Screen DefaultFor(SessionState st)
        {
            switch (st)
            {
                case SessionState.Lobby: return Screen.Lobby;
                case SessionState.Loading: case SessionState.InShift: return Screen.InShift;
                case SessionState.Results: return Screen.Results;
                case SessionState.Reconnecting: case SessionState.Recovering: return Screen.Reconnecting;
                case SessionState.HostLost: return Screen.HostLost;
            }
            return Screen.Title;
        }

        void Apply(SessionState st)
        {
            if (st == SessionState.HostLost) StatusKey = _svc.LastLeaveReason == LeaveReason.Timeout ? KeyTimeout : KeyHostLost; else StatusKey = null;
            if (!Allowed(st, _menu.Current)) Show(DefaultFor(st));
        }
        void Show(Screen s) { _applying = true; try { _menu.ShowFromSession(s); } finally { _applying = false; } }
        void ShowTitle() { StatusKey = null; if (_menu.Current != Screen.Title) Show(Screen.Title); }
        void Fail(string key) { StatusKey = key; Show(Screen.ConnectionError); }
        void ShowLost(string key) { StatusKey = key; Show(Screen.HostLost); }
    }
}
