using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Crew;
using TerribleTransit.Game;
using TerribleTransit.Net;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    static class Repo
    {
        /// <summary>A file of the repository, found from wherever the test runner stands.</summary>
        public static string File(string path)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    var full = Path.Combine(d.FullName, path);
                    if (System.IO.File.Exists(full)) return full;
                }
            throw new FileNotFoundException(path);
        }
    }

    /// <summary>
    /// A host and its clients playing one shift over the in-memory transport, without Unity: the real SessionService, epoch stamps,
    /// seat keeper, shift, crew walking, station cores, suitcases and shift view. What it does NOT run is the MonoBehaviour glue
    /// (CrewLink, DemoGame): this class does their wiring again, in the same order, so a fault in that glue is not seen here.
    /// </summary>
    sealed class ShiftRig
    {
        public const float Dt = 0.1f;
        public const string Build = "rig";

        public sealed class Node
        {
            public LoopbackTransport Transport; public SessionService Session; public EpochSession Wire;
            public readonly ShiftView View = new ShiftView(); public LooseBags Bags;
            public int States, PassengerStates, Bytes;
            public bool Alive = true;
            public RejoinToken? Token;
        }

        public readonly LoopbackNetwork Net = new LoopbackNetwork { MsPerPoll = 100 };
        public long NowMs = 1_000_000;
        public readonly Node Host;
        public readonly List<Node> Clients = new List<Node>();
        public readonly DemoShift Shift;
        public readonly CrewWorld World;
        public readonly CrewRoster Roster;
        public readonly LooseBags Bags;
        public readonly SeatKeeper Seats = new SeatKeeper();
        public readonly StationCore[] Stations = new StationCore[8];
        /// <summary>Where the bus is along the route and how fast it goes; the tests drive it by hand.</summary>
        public float BusDistance = 100f, Speed;

        readonly List<(PlayerId, StationId)> _arrived = new List<(PlayerId, StationId)>();
        readonly List<PlayerId> _silent = new List<PlayerId>();
        int _nodes, _step;

        static readonly string Layout = File.ReadAllText(Repo.File("Game/Assets/Layout/city_bus_layout.json"));

        public ShiftRig(int players, ulong seed = 1, int waiting = 6, float[] stops = null)
        {
            World = new CrewWorld(CrewLayoutJson.Parse(Layout));
            Roster = new CrewRoster(World); Bags = new LooseBags(World);
            var registry = new StationRegistry();
            for (int i = 0; i < 8; i++) Stations[i] = new StationCore((StationId)i, registry);
            Shift = new DemoShift(stops ?? new[] { 100f, 400f, 700f }, seed, false, waiting, waiting, 32, 48);
            Host = NewNode("Host");
            Ok(Host.Session.CreateSession(new SessionOptions { MaxPlayers = 8, InviteOnly = true, CompanyId = "co", BuildId = Build }));
            for (int i = 1; i < players; i++) Join();
            Ok(Host.Session.SetReady(true));
            foreach (var c in Clients) Ok(c.Session.SetReady(true));
            Pump(6);
            Ok(Host.Session.StartShift(default));
            HostLink();
            Roster.Place(Host.Session.LocalPlayer, StationId.Driver); Claim(Host.Session.LocalPlayer, StationId.Driver);
            Run(5);
        }

        static void Ok(Result r) { if (!r.IsOk) throw new InvalidOperationException(r.Code + " " + r.Detail); }

        Node NewNode(string name)
        {
            var n = new Node { Transport = Net.CreateEndpoint() };
            n.Session = new SessionService(n.Transport, name, () => NowMs, (ulong)(++_nodes * 7919));
            n.Session.SetBuildId(Build);
            return n;
        }

        public Node Join(string name = "P")
        {
            var c = NewNode(name + _nodes);
            Ok(c.Session.Join(Host.Session.HostAddress.ToString()));
            Clients.Add(c); Pump(6);
            return c;
        }

        /// <summary>A new session that comes back with the token of a dropped one.</summary>
        public Node Rejoin(RejoinToken token)
        {
            var c = NewNode("back");
            Ok(c.Session.Rejoin(Host.Session.HostAddress.ToString(), token));
            Clients.Add(c); Pump(6);
            return c;
        }

        public void Leave(Node c) { c.Token = c.Session.MyRejoinToken; c.Session.Leave(LeaveReason.Local); c.Alive = false; Pump(3); }

        /// <summary>The process dies: nothing is said, the transports find out by silence.</summary>
        public void Crash(Node c) { c.Token = c.Session.MyRejoinToken; c.Transport.SimulateCrash(); c.Alive = false; }

        public IEnumerable<Node> Live => Clients.Where(c => c.Alive);
        public IEnumerable<Node> All => new[] { Host }.Concat(Live);
        public bool InRoster(PlayerId p) => Host.Session.Players.Any(x => x.Id == p && x.Connected);

        public void Pump(int n) { for (int i = 0; i < n; i++) { foreach (var x in All) x.Transport.Poll(); } }

        // ------------------------------------------------------------ the host's side of CrewLink and DemoGame
        public StationId? StationOf(PlayerId p) { foreach (var s in Stations) if (s.Operator == p && !p.IsNone) return s.Id; return null; }

        public bool Claim(PlayerId p, StationId? wanted)
        {
            var now = StationOf(p);
            if (now == wanted) return false;
            if (wanted.HasValue && !Stations[(int)wanted.Value].Operator.IsNone) return false;
            if (now.HasValue) Stations[(int)now.Value].SetOperator(PlayerId.None);
            return !wanted.HasValue || Stations[(int)wanted.Value].SetOperator(p).IsOk;
        }

        void Seat(PlayerId p, StationId wanted) { if (Claim(p, wanted)) Roster.Place(p, wanted); }

        void HostLink()
        {
            var wire = Host.Wire = new EpochSession(Host.Session);
            wire.Epoch.Advance();
            wire.Subscribe(NetMessageKind.StationOperate, (PlayerId from, in NetEnvelope h, ArraySegment<byte> data) =>
            {
                if (data.Count != 2 || !Roster.Has(from)) return;
                if (data.Array[0] > (byte)CrewCommand.SecondAction || data.Array[1] > (byte)StationId.Supervisor) return;
                var command = (CrewCommand)data.Array[0]; var station = (StationId)data.Array[1];
                if (command == CrewCommand.Release) { Claim(from, null); return; }
                if (command != CrewCommand.Take || StationOf(from) == station || !Stations[(int)station].Operator.IsNone) return;
                Claim(from, null);
                Roster.WalkTo(from, station, CrewDoors.Moving);
            });
            wire.Subscribe(NetMessageKind.PlayerInput, (PlayerId from, in NetEnvelope h, ArraySegment<byte> data) =>
            {
                if (Seats.Heard(from) && Seats.TryTakeBack(from, out var back)) Seat(from, back);
            });
            wire.Subscribe(NetMessageKind.GrabIntent, (PlayerId from, in NetEnvelope h, ArraySegment<byte> data) =>
            {
                if (StationOf(from) == null && Roster.TryGet(from, out var me) && !Bags.Grab(from.Value, me)) Bags.Drop(from.Value, me, 0f, CrewDoors.Moving);
            });
            wire.Subscribe(NetMessageKind.ThrowIntent, (PlayerId from, in NetEnvelope h, ArraySegment<byte> data) =>
            {
                if (StationOf(from) == null && Roster.TryGet(from, out var me)) Bags.Throw(from.Value, me, 0f);
            });
            Host.Session.PlayerLeft += (p, why) => { Seats.Left(p, why, StationOf(p)); Claim(p, null); Roster.Remove(p); };
        }

        void ClientLink(Node c)
        {
            c.Wire = new EpochSession(c.Session); c.Bags = new LooseBags(World);
            c.Wire.Subscribe(NetMessageKind.BusState, (PlayerId f, in NetEnvelope h, ArraySegment<byte> d) => { c.Bytes += d.Count; if (c.View.DecodeScalars(d.ToArray())) c.States++; });
            c.Wire.Subscribe(NetMessageKind.PassengerState, (PlayerId f, in NetEnvelope h, ArraySegment<byte> d) => { c.Bytes += d.Count; if (c.View.DecodePassengers(d.ToArray())) c.PassengerStates++; });
            c.Wire.Subscribe(NetMessageKind.ObjectState, (PlayerId f, in NetEnvelope h, ArraySegment<byte> d) => { c.Bytes += d.Count; c.View.DecodeCrew(d.ToArray()); });
            c.Wire.Subscribe(NetMessageKind.BagState, (PlayerId f, in NetEnvelope h, ArraySegment<byte> d) => { c.Bytes += d.Count; c.Bags.Decode(d.ToArray()); });
        }

        // ------------------------------------------------------------ playing
        public void Run(int steps, Func<bool> until = null)
        {
            for (int i = 0; i < steps; i++) { Step(); if (until != null && until()) return; }
        }

        public void Step()
        {
            _step++; NowMs += (long)(Dt * 1000);
            foreach (var x in All) x.Transport.Poll();
            foreach (var c in Live)
            {
                if (c.Wire == null && c.Session.State == SessionState.InShift) ClientLink(c);
                if (c.Wire != null && c.Session.State == SessionState.InShift)
                    c.Wire.Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.UnreliableSequenced, new byte[21]);
            }
            foreach (var p in Host.Session.Players)
            {
                if (!p.Connected || Roster.Has(p.Id)) continue;
                Roster.Add(p.Id);
                if (Seats.TryTakeBack(p.Id, out var kept)) Seat(p.Id, kept);
            }
            _silent.Clear(); Seats.Tick(Dt, _silent);
            foreach (var quiet in _silent) if (StationOf(quiet) is StationId held) { Seats.Keep(quiet, held); Claim(quiet, null); }

            foreach (var s in Stations) Shift.SetCrew(s.Id, s.Operator);
            Shift.Tick(Dt, BusDistance, Speed, null, Stations[(int)StationId.DoorOperator].IsManned, Stations[(int)StationId.Conductor].IsManned);
            _arrived.Clear();
            Roster.Step(Dt, 0f, 0f, CrewDoors.Moving, StationOf, _arrived);
            foreach (var (player, station) in _arrived) Claim(player, station);
            Bags.Step(0.05f, 0f, 0f, CrewDoors.Moving, id => Roster.TryGet(new PlayerId(id), out var c) ? (true, c.X, c.Z) : (false, 0f, 0f));
            SendState();
        }

        public void SendState()
        {
            var view = Host.View;
            view.Read(Shift, BusDistance);
            for (int i = 0; i < 8; i++) view.Operators[i] = Stations[i].Operator.Value;
            Roster.Read(view.Crew);
            var wire = Host.Wire;
            wire.Send(PlayerId.None, NetMessageKind.BusState, NetChannel.UnreliableSequenced, view.EncodeScalars());
            wire.Send(PlayerId.None, NetMessageKind.ObjectState, NetChannel.Unreliable, view.EncodeCrew());
            wire.Send(PlayerId.None, NetMessageKind.BagState, NetChannel.Unreliable, Bags.Encode());
            if (_step % 2 == 0) wire.Send(PlayerId.None, NetMessageKind.PassengerState, NetChannel.Unreliable, view.EncodePassengers());
        }

        // ------------------------------------------------------------ checks
        /// <summary>Deliver the passengers as the host has them now, before comparing screens.</summary>
        public void Flush()
        {
            Host.Wire.Send(PlayerId.None, NetMessageKind.PassengerState, NetChannel.Unreliable, Host.View.EncodePassengers());
            Pump(3);
        }

        /// <summary>Every passenger the shift ever made is in exactly one place, and the boarding log agrees where.</summary>
        public string Conservation(int expected)
        {
            var seen = new Dictionary<int, Passengers.Berth>(); string wrong = null;
            void See(int id, Passengers.Berth b) { if (seen.ContainsKey(id)) wrong = "passenger " + id + " twice"; else seen[id] = b; }
            for (int s = 0; s < Shift.StopCount; s++) foreach (var a in Shift.Waiting(s)) See(a.Id, Passengers.Berth.Waiting);
            foreach (var a in Shift.Pending) See(a.Id, Passengers.Berth.Boarding);
            foreach (var a in Shift.Sim.Agents) See(a.Id, a.State == Passengers.PassengerState.Alighted ? Passengers.Berth.Alighted : Passengers.Berth.Aboard);
            if (wrong != null) return wrong;
            if (seen.Count != expected) return "there are " + seen.Count + " passengers, not " + expected;
            if (Shift.Boardings.Count != expected) return "the log knows " + Shift.Boardings.Count;
            foreach (var kv in seen)
                if (!Shift.Boardings.TryGet(kv.Key, out var t) || t.To != kv.Value) return "the log disagrees about passenger " + kv.Key;
            return null;
        }

        /// <summary>Does this client show the same passengers in the same places as the host?</summary>
        public string Mismatch(Node c)
        {
            var mine = c.View.Passengers.Select(p => p.Id + "/" + p.Stop).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var theirs = Host.View.Passengers.Select(p => p.Id + "/" + p.Stop).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (c.View.Passengers.Select(p => p.Id).Distinct().Count() != c.View.Passengers.Count) return "a passenger is listed twice";
            return mine.SequenceEqual(theirs) ? null : "client has " + mine.Count + ", host " + theirs.Count;
        }
    }
}
