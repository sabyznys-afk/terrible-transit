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
    /// Hosting and joining a shift over UDP (LAN or the same machine), its small menu (N or the gamepad's Back button), and the
    /// command-line switches the automated multi-process test uses.
    /// </summary>
    public sealed class NetPlay : MonoBehaviour
    {
        public const int DefaultPort = 47700;
        public DemoGame Game;
        public SessionService Session { get; private set; }
        public CrewLink Link { get; private set; }
        public bool MenuOpen { get; private set; }
        /// <summary>Fraction of outgoing packets thrown away; only for the automated checks (-ttLoss).</summary>
        public float Loss;
        string _address = "127.0.0.1", _message = "";
        UdpTransport _transport;

        static string Build => "tt-demo-" + Application.version;
        static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>The first IPv4 address of this machine that others on the network can reach, or loopback.</summary>
        public static IPAddress LocalAddress()
        {
            try { return Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) ?? IPAddress.Loopback; }
            catch (SocketException) { return IPAddress.Loopback; }
        }

        public bool Host(IPAddress advertise, int port, string name = "Host")
        {
            Leave();
            _transport = new UdpTransport(port, advertise) { SimulatedLoss = Loss };
            Session = new SessionService(_transport, name, Now, (ulong)Now()); Session.SetBuildId(Build);
            var r = Session.CreateSession(SessionOptions.Default("demo", Build));
            if (!r.IsOk) { _message = r.Detail; Leave(); return false; }
            Hook(); _message = "";
            return true;
        }

        public bool Join(string address, int port, string name = "Player")
        {
            Leave();
            if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) { _message = Game.Text("net.bad_address"); return false; }
            _transport = new UdpTransport(0, IPAddress.IsLoopback(ip) ? IPAddress.Loopback : IPAddress.Any) { SimulatedLoss = Loss };
            Session = new SessionService(_transport, name, Now, (ulong)Now()); Session.SetBuildId(Build);
            var r = Session.Join(UdpTransport.Address(ip, port).ToString(CultureInfo.InvariantCulture));
            if (!r.IsOk) { _message = r.Detail; Leave(); return false; }
            Hook(); _message = Game.Text("net.connecting");
            return true;
        }

        void Hook()
        {
            Application.runInBackground = true;      // a host who switches windows must not freeze everybody's game
            var session = Session;
            session.StateChanged += (was, now) =>
            {
                if (session != Session) return;
                if (now == SessionState.Lobby && !session.IsHost) { _message = ""; session.SetReady(true); }
                if (now == SessionState.InShift) Begin();
                if (now == SessionState.HostLost) { _message = Game.Text("net.host_lost"); _drop = true; }
                if (now == SessionState.None && Link == null && _message == Game.Text("net.connecting")) _message = Game.Text("net.refused") + " (" + session.LastLeaveReason + ")";
            };
        }

        bool _drop;

        public bool StartShift()
        {
            if (Session == null || !Session.IsHost) return false;
            Session.SetReady(true);
            var r = Session.StartShift(new ShiftStartParams { ShiftSeed = 1, Bus = BusType.CityBus });
            if (!r.IsOk) _message = r.Detail;
            return r.IsOk;
        }

        void Begin()
        {
            Game.Restart();
            Link = new CrewLink(Session, Game);
            MenuOpen = false;
        }

        public void Leave()
        {
            bool wasPlaying = Link != null;
            Link?.Dispose(); Link = null;
            if (Session != null) { var s = Session; Session = null; s.Leave(LeaveReason.Local); }
            _transport?.Shutdown(); _transport = null;
            if (wasPlaying) Game.Restart();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton6)) MenuOpen = !MenuOpen;
            _transport?.Poll();
            if (_drop) { _drop = false; Leave(); MenuOpen = true; }
            Link?.Tick(Time.unscaledDeltaTime, Game.LocalInput);
            Automate(Time.unscaledDeltaTime);
        }

        // quitting: tell the others we are gone, but do not touch scene objects that may already be destroyed
        void OnDestroy()
        {
            Link = null;
            if (Session != null) { var s = Session; Session = null; s.Leave(LeaveReason.Local); }
            _transport?.Shutdown();
        }

        void OnGUI()
        {
            if (!MenuOpen) return;
            float scale = Mathf.Max(1f, Screen.height / 800f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var area = new Rect(Screen.width / scale / 2f - 180f, 120f, 360f, 420f);
            GUILayout.BeginArea(area, GUI.skin.box);
            GUILayout.Label(Game.Text("net.title"));
            if (Session == null)
            {
                if (GUILayout.Button(Game.Text("net.host"), GUILayout.Height(36))) Host(LocalAddress(), DefaultPort);
                GUILayout.Space(10);
                GUILayout.Label(Game.Text("net.address"));
                _address = GUILayout.TextField(_address, 15, GUILayout.Height(28));
                if (GUILayout.Button(Game.Text("net.join"), GUILayout.Height(36))) Join(_address, DefaultPort);
            }
            else
            {
                if (Session.IsHost) GUILayout.Label(string.Format(Game.Text("net.hosting"), UdpTransport.EndPointOf(Session.HostAddress).Address));
                foreach (var p in Session.Players) GUILayout.Label((p.IsHost ? "★ " : "• ") + p.Name + (p.Connected ? "" : " …"));
                if (Session.IsHost && Session.State == SessionState.Lobby && GUILayout.Button(Game.Text("net.start"), GUILayout.Height(36))) StartShift();
                if (GUILayout.Button(Game.Text("net.leave"), GUILayout.Height(30))) Leave();
            }
            GUILayout.Label(_message);
            if (GUILayout.Button(Game.Text("net.close"), GUILayout.Height(26))) MenuOpen = false;
            GUILayout.EndArea();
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
            if (_args == null) _args = Arguments();
            if (_done || !_args.TryGetValue("Net", out var role) || Game.Bus == null) return;
            _age += dt;
            int port = int.Parse(Arg("Port", DefaultPort.ToString()), CultureInfo.InvariantCulture);
            if (_step == 0)
            {
                Loss = float.Parse(Arg("Loss", "0"), CultureInfo.InvariantCulture);
                if (role == "host") Host(IPAddress.Loopback, port); else Join(Arg("Address", "127.0.0.1"), port, Arg("Name", "Bot"));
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
                    Game.TakeStation(want);
                    if (want == StationId.Driver) Game.LocalInput = new ScriptedDrive();
                }
                else if (_step == 3 && Game.Station != want && _inShift > _nextTry && _inShift < 8f) { _nextTry = _inShift + 1f; Game.TakeStation(want); }
                if (_inShift > 10f && _step == 3) { _step = 4; if (want == StationId.Entertainer || want == StationId.Mechanic) Game.StationAction(); }
            }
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
                $"\"commands\":{(Link == null ? 0 : Link.CommandsAccepted)}"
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
