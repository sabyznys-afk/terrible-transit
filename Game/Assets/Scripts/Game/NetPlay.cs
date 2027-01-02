using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Hosting and joining a shift over UDP (LAN or the same machine) and the command-line switches the automated
    /// multi-process test uses. The screens are MenuController's.
    /// </summary>
    public sealed class NetPlay : MonoBehaviour
    {
        public const int DefaultPort = 47700;
        public DemoGame Game;
        public SessionService Session { get; private set; }
        public CrewLink Link { get; private set; }
        public LobbyCrew Lobby { get; private set; }
        /// <summary>Why the last host or join attempt did not work; empty when it did.</summary>
        public string Message => _message;
        /// <summary>A new session object exists and nothing has happened on it yet.</summary>
        public event Action<SessionService> Created;
        /// <summary>The session is over; true when we did not ask for that (refused, host gone).</summary>
        public event Action<bool> Left;
        /// <summary>The scene is being torn down: stop listening, nothing may be rebuilt.</summary>
        public event Action Closing;
        /// <summary>Raised each frame after the transport was read.</summary>
        public event Action Polled;
        /// <summary>Fraction of outgoing packets thrown away; only for the automated checks (-ttLoss).</summary>
        public float Loss;
        /// <summary>Added one-way delay and jitter of outgoing packets, milliseconds; only for the automated checks (-ttDelay, -ttJitter).</summary>
        public int DelayMs, JitterMs;
        float _asked = -1f; int _responseMs = -1; CrewSight _from;
        string _message = "";
        UdpTransport _transport;

        /// <summary>Raise when a message changes shape, so older builds are refused instead of misreading it (3: suitcase hits; 5: state epoch and DR-0015 network parity together; 6: new notices, ping and back-to-road; 7: the shift receipt for the crew; 8: served stops in the shift view and the night in the checkpoint, DR-0019; 9: incidents in the status message; 11: fuel (tag 9, the service command, DR-0033) and director events and night incidents (tag 10, DR-0034); 12: the bus's condition (tag 11, DR-0035) and who is down in the passenger state byte (DR-0036); 13: traffic (tag 13)).</summary>
        const int WireFormat = 14;
        static string Build => "tt-demo-" + Application.version + "-w" + WireFormat;
        static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>The first IPv4 address of this machine that others on the network can reach, or loopback.</summary>
        public static IPAddress LocalAddress()
        {
            try { return Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) ?? IPAddress.Loopback; }
            catch (SocketException) { return IPAddress.Loopback; }
        }

        // what is needed to come back after the link to the host was lost or the game was killed
        SavedSeatStore _seats; float _keptAt;
        const float KeepSeatEverySeconds = 5f;
        string _joinedAddress = ""; int _joinedPort; string _joinedName = "";

        /// <summary>A played game keeps its seat in the player's folder; unattended, test and smoke runs in memory only. Tests may pass their own.</summary>
        public SavedSeatStore Seats
        {
            get => _seats ??= new SavedSeatStore(Game.KeepProgress && !DemoGame.Unattended && SmokeRun.RequestedFolder() == null
                ? Path.Combine(Application.persistentDataPath, "Rejoin") : null);
            set { _seats?.Dispose(); _seats = value; }
        }
        /// <summary>We are in a session as a player of it (not merely connecting, and not after it was lost).</summary>
        bool Seated => Session != null && (Session.State == SessionState.Lobby || Session.State == SessionState.Loading
            || Session.State == SessionState.InShift || Session.State == SessionState.Results);
        /// <summary>We are out of a session and the host still keeps our seat (as far as we know).</summary>
        public bool CanRejoin => !Seated && Seats.TryGet(Now(), out _);

        public bool Host(IPAddress advertise, int port, string name = "Host")
        {
            Leave();
            try { _transport = new UdpTransport(port, advertise) { SimulatedLoss = Loss, SimulatedDelayMs = DelayMs, SimulatedJitterMs = JitterMs }; }
            catch (SocketException e) { _message = e.Message; return false; }
            Open(name);
            var r = Session.CreateSession(SessionOptions.Default("demo", Build));
            if (!r.IsOk) { _message = r.Detail; Leave(); return false; }
            _message = "";
            return true;
        }

        /// <summary>Join a host. A seat still kept at that address (the game was killed and started again) is taken back.</summary>
        public bool Join(string address, int port, string name = "Player")
        {
            if (!Seated && Seats.TryGet(Now(), out var seat) && seat.Address == address && seat.Port == port)
                return _rejoining = _fromSaved = Connect(address, port, name, seat.Token);
            return Connect(address, port, name, null);
        }

        /// <summary>Back into the session we lost, as the same player.</summary>
        public bool Rejoin() => !Seated && Seats.TryGet(Now(), out var seat) && (_rejoining = Connect(seat.Address, seat.Port, seat.Name, seat.Token));
        bool _rejoining;       // the connection being made is a return to a lost seat
        bool _fromSaved;       // the player only asked to join: should the host not know the seat, join as a new player
        bool _saidNo;          // the host was reached and turned us away
        string _ticket = "";

        /// <summary>Only for automated checks: throw away this fraction of our outgoing packets from now on.</summary>
        public void SimulateLink(float loss) { if (_transport != null) _transport.SimulatedLoss = loss; }

        bool Connect(string address, int port, string name, RejoinToken? token)
        {
            Leave();
            if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) { _message = Game.Text("net.bad_address"); return false; }
            _transport = new UdpTransport(0, IPAddress.IsLoopback(ip) ? IPAddress.Loopback : IPAddress.Any) { SimulatedLoss = Loss, SimulatedDelayMs = DelayMs, SimulatedJitterMs = JitterMs };
            var transport = _transport; bool reached = false; _saidNo = false;
            transport.PeerConnected += _ => reached = true;
            // a full host turns a stranger away before there is a link: that says nothing about our seat
            transport.PeerDisconnected += (_, why) => { if (reached && transport == _transport && why == DisconnectReason.Kicked) _saidNo = true; };
            Open(name);
            _joinedAddress = address; _joinedPort = port; _joinedName = name;
            _ticket = UdpTransport.Address(ip, port).ToString(CultureInfo.InvariantCulture);
            var r = token is RejoinToken t ? Session.Rejoin(_ticket, t) : Session.Join(_ticket);
            if (!r.IsOk) { _message = r.Detail; Leave(); return false; }
            _message = Game.Text("net.connecting");
            return true;
        }

        void Open(string name)
        {
            Session = new SessionService(_transport, name, Now, (ulong)Now()); Session.SetBuildId(Build);
            Lobby = new LobbyCrew(Session);
            Created?.Invoke(Session);          // the menu listens first, then our own rules below
            Hook();
        }

        void Hook()
        {
            Application.runInBackground = true;      // a host who switches windows must not freeze everybody's game
            var session = Session;
            session.StateChanged += (was, now) =>
            {
                if (session != Session) return;
                if (now == SessionState.Lobby && !session.IsHost) { _message = ""; _fromSaved = false; KeepSeat(); if (_automated) session.SetReady(true); }
                if (now == SessionState.Lobby) Game.Depot?.EnterSession(session);       // the lobby is the depot (a no-op in automated runs)
                if (now == SessionState.InShift) Begin();
                // after Begin, which builds the new shift; only a client can have lost its link
                // the Lobby passed through on the way into a running shift is not yet the return: InShift follows
                if (_rejoining && !session.IsHost && (now == SessionState.InShift || now == SessionState.Results
                    || now == SessionState.Lobby && session.HostStateAtJoin != SessionState.InShift))
                {
                    _rejoining = false; Game.NoteRejoined(now == SessionState.InShift);
                }
                // ending the session's shift ends a night shift too: book it first, while the crew is still in it
                if (session.IsHost && was == SessionState.InShift && now == SessionState.Results) Game.EndNightShift();
                if (session.IsHost && (now == SessionState.Results || now == SessionState.Lobby)) Game.AbandonLevel();      // the host ended the shift early
                if (now == SessionState.HostLost)
                {
                    bool link = session.LastLeaveReason == LeaveReason.Timeout || session.LastLeaveReason == LeaveReason.TransportError;
                    if (link) KeepSeat(); else if (!session.IsHost) Seats.Forget();      // the host ended it: there is no seat to come back to
                    _message = Game.Text(CanRejoin ? "net.link_lost" : "net.host_lost"); _drop = true;
                }
                if (now == SessionState.None && !session.IsHost)
                {
                    if (session.LastLeaveReason == LeaveReason.Kicked) Seats.Forget();
                    _message = Game.Text("net.refused") + " (" + session.LastLeaveReason + ")"; _drop = true;
                }
            };
        }

        // written while the link is up: a game that is killed gets no chance to write it later
        void KeepSeat()
        {
            if (Session == null || Session.IsHost || !(Session.MyRejoinToken is RejoinToken mine)) return;
            Seats.Keep(mine, _joinedAddress, _joinedPort, _joinedName, Now());
            _keptAt = Time.realtimeSinceStartup;
        }

        // leaving or quitting on purpose says goodbye, and the host frees the seat at once
        void GiveUpSeat() { if (Seated && !Session.IsHost) _seats?.Forget(); }

        bool _drop, _automated;

        /// <summary>This screen cannot take part in the shift: it says why and leaves (at the next frame, not inside a message).</summary>
        public void Fail(string why) { _message = why; _drop = true; }

        public bool StartShift()
        {
            if (Session == null || !Session.IsHost) return false;
            var depot = Game.Depot; bool inDepot = depot != null && depot.Active;
            if (inDepot && !depot.State.CanStart) { _message = Game.Text(DepotController.WhyKey(depot.State.Check)); depot.Screen.Say(_message); return false; }
            Session.SetReady(true);
            var start = Game.WithLevel(inDepot ? depot.State.ToShift() : new ShiftStartParams { ShiftSeed = 1, Bus = DepotCatalog.AllBuses[Game.ShiftBus].Wire, RouteIndex = Game.ShiftRoute });
            if (!Game.SealRoute(ref start)) { _message = Game.RouteRefused; if (inDepot) depot.Screen.Say(_message); return false; }
            var r = Session.StartShift(start);
            if (!r.IsOk) _message = r.Detail;
            return r.IsOk;
        }

        void Begin()
        {
            Link?.Dispose(); Link = null;       // the previous shift's link must not go on answering beside the new one
            Game.ApplyShiftParams(Session.LastShift);        // the bus and the line the host chose in the depot (a default shift: city bus, full line)
            bool fromDepot = Game.Depot != null && Game.Depot.Active;
            Game.Depot?.Exit();
            Game.Restart();
            Link = new CrewLink(Session, Game);
            if (Session.IsHost) Game.AssignStations(Lobby.Picks);
            if (Session.IsHost && fromDepot) Game.BoardFromDepot();        // the picks are where to walk to
        }

        public void Leave() { GiveUpSeat(); _rejoining = _fromSaved = false; Close(false); }

        void Close(bool dropped)
        {
            _drop = false;
            if (Session == null && _transport == null) return;
            var s = Session; Session = null;
            Left?.Invoke(dropped);
            bool wasPlaying = Link != null, guest = s != null && !s.IsHost;
            Link?.Dispose(); Link = null;
            Lobby?.Dispose(); Lobby = null;
            s?.Leave(LeaveReason.Local);
            _transport?.Shutdown(); _transport = null;
            if (wasPlaying) { if (guest) Game.UseCompanyBus(); Game.Restart(); }
        }

        void Update()
        {
            _transport?.Poll();
            // the host restarted or gave the kept seat away: the player only asked to join, so join as a new one
            if (_fromSaved && _saidNo && Session != null && Session.Role == SessionRole.None)
            {
                _fromSaved = _rejoining = _saidNo = false; Seats.Forget();
                var again = Session.Join(_ticket);
                if (again.IsOk) _message = Game.Text("net.connecting");
            }
            Polled?.Invoke();
            // a join that is refused or never answered ends without any state change: only the role goes back to none
            if (Session != null && !Session.IsHost && Session.Role == SessionRole.None) { _message = Game.Text("net.refused") + " (" + Session.LastLeaveReason + ")"; _drop = true; }
            if (_drop) Close(true);
            if (Seated && !Session.IsHost && Time.realtimeSinceStartup - _keptAt >= KeepSeatEverySeconds) KeepSeat();
            Link?.Tick(Time.unscaledDeltaTime, Game.LocalInput);
            Automate(Time.unscaledDeltaTime);
        }

        // quitting: tell the others we are gone, but do not touch scene objects that may already be destroyed
        void OnDestroy()
        {
            Closing?.Invoke();
            GiveUpSeat();
            Link = null;
            if (Session != null) { var s = Session; Session = null; s.Leave(LeaveReason.Local); }
            _transport?.Shutdown();
            _seats?.Dispose();
        }

        // ------------------------------------------------------------ automated multi-process check
        Dictionary<string, string> _args; float _age, _inShift, _nextTry; int _step; bool _done;

        static Dictionary<string, string> Arguments()
        {
            var all = Environment.GetCommandLineArgs(); var map = new Dictionary<string, string>();
            for (int i = 0; i + 1 < all.Length; i++) if (all[i].StartsWith("-tt")) map[all[i].Substring(3)] = all[i + 1];
            return map;
        }

        string Arg(string name, string fallback) => _args.TryGetValue(name, out var v) ? v : fallback;

        void Automate(float dt)
        {
            if (Game.DemoMode) return;      // K08: a demo is played alone, -ttNet is not obeyed
            if (_args == null) _args = Arguments();
            if (_done || !_args.TryGetValue("Net", out var role) || Game.Bus == null) return;
            _automated = true;
            _age += dt;
            int port = int.Parse(Arg("Port", DefaultPort.ToString()), CultureInfo.InvariantCulture);
            if (_step == 0)
            {
                Loss = float.Parse(Arg("Loss", "0"), CultureInfo.InvariantCulture);
                DelayMs = int.Parse(Arg("Delay", "0"), CultureInfo.InvariantCulture); JitterMs = int.Parse(Arg("Jitter", "0"), CultureInfo.InvariantCulture);
                if (role == "host") Host(IPAddress.Parse(Arg("Address", "127.0.0.1")), port, Arg("Name", "Host")); else Join(Arg("Address", "127.0.0.1"), port, Arg("Name", "Bot"));
                _step = 1;
            }
            if (_step == 1 && role == "host" && Session != null && Session.PlayerCount >= int.Parse(Arg("Players", "2"), CultureInfo.InvariantCulture) && Session.Players.All(p => p.IsHost || p.Ready))
            {
                if (StartShift()) _step = 2;
            }
            if (Link != null)
            {
                _inShift += dt;
                var take = Arg("Take", "none");
                StationId? want = take == "none" ? (StationId?)null : (StationId)Enum.Parse(typeof(StationId), take);
                // The host moves at once; a client asks after a second and, like a player, asks again if the station was still taken.
                if (_step < 3 && (role == "host" || _inShift > 1f))
                {
                    _step = 3; _nextTry = _inShift + 1f;
                    if (Game.View.TryCrew(Game.Me.Value, out _from)) _asked = Time.realtimeSinceStartup;
                    Game.TakeStation(want);
                    if (want == StationId.Driver) Game.LocalInput = new ScriptedDrive();
                }
                else if (_step == 3 && Game.Station != want && _inShift > _nextTry && _inShift < 8f) { _nextTry = _inShift + 1f; Game.TakeStation(want); }
                if (_inShift > 10f && _step == 3 && Game.Station == want) { _step = 4; if (want == StationId.Entertainer || want == StationId.Mechanic) Game.StationAction(); }
            }
            // how long from asking to seeing your own body move: the delay a player feels
            if (_asked >= 0f && _responseMs < 0 && Game.View.TryCrew(Game.Me.Value, out var body) && (Mathf.Abs(body.X - _from.X) > 0.02f || Mathf.Abs(body.Z - _from.Z) > 0.02f))
                _responseMs = Mathf.RoundToInt((Time.realtimeSinceStartup - _asked) * 1000f);
            float length = float.Parse(Arg("Seconds", "20"), CultureInfo.InvariantCulture);
            if (_inShift < length && _age < length + 60f) return;
            _done = true;
            var v = Game.View;
            var text = "{" + string.Join(",", new[]
            {
                $"\"role\":\"{role}\"", $"\"name\":\"{Arg("Name", "Host")}\"", $"\"inShift\":{_inShift.ToString("0.0", CultureInfo.InvariantCulture)}",
                $"\"players\":{(Session == null ? 0 : Session.PlayerCount)}", $"\"me\":{(Session == null ? 0 : (long)Session.LocalPlayer.Value)}",
                $"\"station\":\"{(Game.Station.HasValue ? Game.Station.Value.ToString() : "none")}\"",
                $"\"operators\":[{string.Join(",", v.Operators)}]", $"\"busDistance\":{v.BusDistance.ToString("0.0", CultureInfo.InvariantCulture)}",
                $"\"passengers\":{v.Passengers.Count}", $"\"music\":\"{v.Music}\"",
                $"\"states\":{(Link == null ? 0 : Link.StatesReceived)}", $"\"passengerStates\":{(Link == null ? 0 : Link.PassengerStatesReceived)}",
                $"\"commands\":{(Link == null ? 0 : Link.CommandsAccepted)}", $"\"responseMs\":{_responseMs}"
            }) + "}";
            if (_args.TryGetValue("Report", out var path)) File.WriteAllText(path, text);
            Debug.Log("ttNet report " + text);
            Application.Quit();
        }

        sealed class ScriptedDrive : TerribleTransit.Contracts.IInputService, TerribleTransit.Stations.IAxisInputSource
        {
            public float Axis(string action, PlayerId p) => action == TerribleTransit.Stations.DriverActions.Throttle ? 0.6f : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }
    }
}
