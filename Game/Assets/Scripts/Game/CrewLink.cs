using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    public enum CrewCommand : byte { Take = 0, Release = 1, Action = 2, SecondAction = 3, Pa = 4, Genre = 5, Rest = 6, HotSeat = 7, Swap = 8, BackToRoad = 9, Doors = 10, Gear = 11, Service = 12 }

    /// <summary>
    /// Carries one shift over a session (host authoritative). Clients send only what they want to do: a station to take or swap,
    /// its buttons, driving axes and what they wear. The host runs the whole simulation and sends back the ShiftView everybody
    /// draws; the messages added by DR-0015 are described in NetExtras.
    /// </summary>
    public sealed class CrewLink : IDisposable
    {
        public const float StateInterval = 0.05f, PassengerInterval = 0.1f, InputInterval = 1f / 30f, InputTimeout = 0.5f;

        /// <summary>A remote driver's controls as the host last heard them.</summary>
        sealed class RemoteDriver : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer, Age;
            public uint Sequence; public float HeardAt;       // A04: the newest input and the physics time it came in
            public DriverInputAdapter Adapter;
            public float Axis(string action, PlayerId p) => action == DriverActions.Throttle ? Throttle : action == DriverActions.Brake ? Brake : action == DriverActions.Steer ? Steer : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }

        readonly ISessionService _session; readonly DemoGame _game;
        readonly StateEpoch _epoch;
        /// <summary>In-shift messages refused because they belonged to an earlier shift or leg.</summary>
        public int StaleRejected => _epoch.Rejected;
        readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        readonly Dictionary<ulong, RemoteDriver> _drivers = new Dictionary<ulong, RemoteDriver>();
        readonly Dictionary<ulong, float> _walkAge = new Dictionary<ulong, float>();
        readonly List<ulong> _silent = new List<ulong>();
        float _stateTimer, _passengerTimer, _inputTimer;
        uint _inputNumber;
        // counted per receiver and kept for the link's life: a client only takes numbers that move forward
        readonly Dictionary<ulong, ushort> _ackNumbers = new Dictionary<ulong, ushort>();
        public int CrewStatesReceived { get; private set; }

        public bool IsHost => _session.IsHost;
        /// <summary>Snapshots received (client) or commands accepted (host); for diagnostics and tests.</summary>
        public int StatesReceived { get; private set; }
        public int PassengerStatesReceived { get; private set; }
        public int CommandsAccepted { get; private set; }

        public CrewLink(ISessionService session, DemoGame game)
        {
            // A17: everything on this link carries the state epoch; the host starts a new one with every shift
            var stamped = new EpochSession(session); _epoch = stamped.Epoch; _session = session = stamped; _game = game;
            if (session.IsHost) _epoch.Advance();
            if (session.IsHost)
            {
                _subscriptions.Add(session.Subscribe(NetMessageKind.StationOperate, OnCommand));
                _subscriptions.Add(session.Subscribe(NetMessageKind.PlayerInput, OnInput));
                _subscriptions.Add(session.Subscribe(NetMessageKind.GrabIntent, OnGrab));
                _subscriptions.Add(session.Subscribe(NetMessageKind.ThrowIntent, OnThrow));
                _subscriptions.Add(session.Subscribe(NetExtras.ClientKind, OnClientExtra));
                session.PlayerLeft += OnPlayerLeft;
            }
            else
            {
                _subscriptions.Add(session.Subscribe(NetMessageKind.BusState, OnState));
                _subscriptions.Add(session.Subscribe(NetMessageKind.PassengerState, OnPassengers));
                _subscriptions.Add(session.Subscribe(NetMessageKind.ObjectState, OnCrew));
                _subscriptions.Add(session.Subscribe(NetMessageKind.BagState, OnBags));
                _subscriptions.Add(session.Subscribe(NetMessageKind.StationOperate, OnDenied));
                _subscriptions.Add(session.Subscribe(NetExtras.HostKind, OnHostExtra));
            }
            game.Attach(this, session.LocalPlayer);
        }

        public void Dispose()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
            _session.PlayerLeft -= OnPlayerLeft;
            _game.Attach(null, DemoGame.LocalPlayer);
        }

        /// <summary>Host: the bus was replaced (a level's next leg); remote drivers are wired to the new wheel on their next input.</summary>
        public void ForgetDrivers() { _drivers.Clear(); _epoch.Advance(); }

        /// <summary>Host: the verdict of the shift, for one player's own company.</summary>
        public void SendReceipt(PlayerId to, in ShiftReceipt receipt)
        {
            if (IsHost) _session.Send(to, NetExtras.HostKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.Receipt, ++_noticeNumber, receipt.Encode()));
        }

        /// <summary>A client's ping, for the host to hand on to the crew.</summary>
        public void SendPing(TerribleTransit.UI.PingKind kind) =>
            _session.Send(PlayerId.None, NetExtras.ClientKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.Ping, ++_myLookNumber, new[] { (byte)kind }));

        /// <summary>Client: ask the host for something.</summary>
        public void Send(CrewCommand command, StationId station = StationId.Driver) =>
            _session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { (byte)command, (byte)station });

        /// <summary>Client: G (pick up / put down) or T (throw). The host decides; the result comes back in the bag list.</summary>
        public void SendBag(bool throwIt) =>
            _session.Send(PlayerId.None, throwIt ? NetMessageKind.ThrowIntent : NetMessageKind.GrabIntent, NetChannel.ReliableOrdered, new byte[] { 1 });

        /// <summary>Host: tell one player that what they asked for went to somebody else (A15).</summary>
        public void Deny(PlayerId player, ClaimKind kind, int id) => ClaimDenial.Send(_session, player, kind, id);

        void OnDenied(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (_session.State == SessionState.InShift && ClaimDenial.TryDecode(payload, out var kind, out int id)) _game.ShowDenied(kind, id);
        }

        public int BagIntentsAccepted { get; private set; }
        public int BagStatesReceived { get; private set; }

        void OnGrab(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (payload.Count != 1 || !_game.Roster.Has(from)) return;
            bool had = _game.Bags.Carrying(from.Value) != null;
            _game.GrabOrDropBagFor(from); BagIntentsAccepted++;
            if (!had && _game.Bags.Carrying(from.Value) == null) Deny(from, ClaimKind.Bag, 0);
        }

        void OnThrow(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (payload.Count != 1 || !_game.Roster.Has(from)) return;
            _game.ThrowBagFor(from); BagIntentsAccepted++;
        }

        void OnBags(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (_game.Bags.Decode(bytes)) BagStatesReceived++;
        }

        /// <summary>Two bytes, a command and a station this build knows; anything else is refused.</summary>
        public static bool TryCommand(ArraySegment<byte> payload, out CrewCommand command, out StationId station)
        {
            command = default; station = default;
            if (payload.Count != 2) return false;
            byte c = payload.Array[payload.Offset], s = payload.Array[payload.Offset + 1];
            // the second byte is a station, except for the gear selector, where it is the gear (DR-0023)
            int most = c == (byte)CrewCommand.Gear ? ShiftView.GearBoxMax : (byte)StationId.Supervisor;
            // for a service point it is the point's code (DR-0033), whatever it is: an unknown one finds nothing to do
            if (c == (byte)CrewCommand.Service) most = byte.MaxValue;
            if (c > (byte)CrewCommand.Service || s > most) return false;
            command = (CrewCommand)c; station = (StationId)s;
            return true;
        }

        void OnCommand(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (!TryCommand(payload, out var command, out var station)) return;
            if (!_game.Roster.Has(from)) return;             // not aboard yet
            switch (command)
            {
                case CrewCommand.Take: _game.GoToStationFor(from, station); break;      // they have to walk there
                case CrewCommand.Release: _game.TakeStationFor(from, null); break;
                case CrewCommand.Action: Answer(from, _game.StationActionFor(from), true); break;
                case CrewCommand.SecondAction: _game.StationSecondActionFor(from); break;
                case CrewCommand.Pa: Answer(from, _game.StationExtraActionFor(from, DemoGame.ExtraButton.Pa)); break;
                case CrewCommand.Genre: Answer(from, _game.StationExtraActionFor(from, DemoGame.ExtraButton.Genre)); break;
                case CrewCommand.Rest: Answer(from, _game.StationExtraActionFor(from, DemoGame.ExtraButton.Rest)); break;
                case CrewCommand.HotSeat: _game.StartHotSeat(); break;
                case CrewCommand.Swap: _game.RequestSwap(from, station); break;
                case CrewCommand.BackToRoad: _game.ReturnToRoadFor(from); break;
                case CrewCommand.Doors: Answer(from, _game.DoorButtonFor(from)); break;
                case CrewCommand.Gear: Answer(from, _game.SelectGearFor(from, (int)station + DemoGame.GearAuto)); break;
                case CrewCommand.Service: _game.RequestService(from, (byte)station); break;
            }
            CommandsAccepted++;
        }

        // only the host knows whether a button did anything: the player is told either way (a line, or the tutorial moves on)
        void Answer(PlayerId to, Result? done, bool mainAction = false)
        {
            // the tutorial counts the main button only, as on the host
            if (TryAnswer(done, _game.NetActionStation(to), out var notice) && (mainAction || notice.Code == NetNoticeCode.ActionFailed)) Notify(to, notice);
        }

        public static bool TryAnswer(Result? done, StationId? station, out NetNotice notice)
        {
            notice = default;
            if (!done.HasValue || !station.HasValue) return false;
            notice = new NetNotice { Code = done.Value.IsOk ? NetNoticeCode.ActionDone : NetNoticeCode.ActionFailed, Station = (byte)station.Value };
            return true;
        }

        /// <summary>Host: a line for one player's HUD.</summary>
        public void Notify(PlayerId to, NetNotice notice)
        {
            if (IsHost) _session.Send(to, NetExtras.HostKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.Notice, ++_noticeNumber, notice.Encode()));
        }

        // ------------------------------------------------------------ DR-0015 status, board, looks
        public const float StatusInterval = 0.2f, BoardInterval = 0.5f, LooksInterval = 1f, MyLookInterval = 2f;
        float _statusTimer, _boardTimer, _looksTimer, _myLookTimer = MyLookInterval;
        ushort _statusNumber, _boardNumber, _looksNumber, _noticeNumber, _myLookNumber;
        ushort _eventsNumber; int _sentNight;
        const int EmptyNight = 4;       // NightWire with nothing in it: three counts and a flag
        /// <summary>Client: ask the host to answer the serious incident (DR-0034).</summary>
        public void SendNightAction(byte serial, byte action) =>
            _session.Send(PlayerId.None, NetExtras.ClientKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.IncidentAnswer, ++_myLookNumber, new[] { serial, action }));
        readonly SequenceGate _order = new SequenceGate();
        readonly Dictionary<ulong, PlayerLook> _theirLooks = new Dictionary<ulong, PlayerLook>();
        readonly List<PlayerLook> _heardLooks = new List<PlayerLook>();
        byte[] _sentLook;
        public int StatusesReceived { get; private set; }
        public int BoardsReceived { get; private set; }
        public int FuelStatesReceived { get; private set; }
        ushort _fuelNumber;
        ushort _conditionNumber;
        const float BodyInterval = 5f;
        float _bodyTimer; ushort _bodyNumber; byte[] _sentBody;
        ushort _worldJobNumber; byte[] _sentWorldJob;

        static byte[] Copy(ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            return bytes;
        }

        void OnHostExtra(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (!NetExtras.TryUnframe(Copy(payload), out byte tag, out ushort number, out var body)) return;
            if (tag == NetExtras.Notice) { if (NetNotice.TryDecode(body, out var notice)) _game.ShowNetNotice(notice); return; }
            if (tag == NetExtras.Resync) { if (SyncStamp.TryDecode(body, out var road)) _game.OnNetResync(road); return; }
            if (tag == NetExtras.Receipt) { if (ShiftReceipt.TryDecode(body, out var receipt)) _game.BookReceipt(receipt); return; }
            if (!_order.Accept(tag, number)) return;      // older than what is on screen
            switch (tag)
            {
                case NetExtras.Status: if (_game.View.DecodeStatus(body)) { StatusesReceived++; _game.OnNetStatus(); } break;
                case NetExtras.Board: if (_game.View.DecodeBoard(body)) BoardsReceived++; break;
                case NetExtras.Fuel: if (_game.OnNetFuel(body)) FuelStatesReceived++; break;
                case NetExtras.Condition: _game.OnNetCondition(body); break;
                case NetExtras.WorldJob: _game.OnNetWorldJob(body); break;
                case NetExtras.Body: _game.OnNetBody(body); break;
                case NetExtras.Traffic: _game.OnNetTraffic(body); break;
                case NetExtras.Hash: if (SyncStamp.TryDecode(body, out var stamp)) CheckSync(stamp); break;
                case NetExtras.Events: _game.OnNetNight(body); break;
                case NetExtras.Driver: if (DriverAck.TryDecode(body, out var ack)) _game.OnNetDriverAck(ack); break;
                case NetExtras.Looks:
                    if (!LookWire.Decode(body, _heardLooks)) break;
                    _game.Looks.Clear();
                    foreach (var look in _heardLooks) _game.Looks.Add(LookWire.Sanitize(Cosmetics.CosmeticCatalog.Default, look));
                    break;
            }
        }

        void OnClientExtra(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (!NetExtras.TryUnframe(Copy(payload), out byte tag, out _, out var body)) return;
            if (tag == NetExtras.AskResync) { if (body.Length == 0 && _game.Roster.Has(from) && _resyncs.Allow(from.Value, Time.realtimeSinceStartupAsDouble)) SendEverything(from); return; }
            if (tag == NetExtras.IncidentAnswer)
            {
                if (body.Length == 2 && _game.Roster.Has(from)) _game.NightActFor(from, body[0], body[1]);
                return;
            }
            if (tag == NetExtras.Ping)
            {
                if (NetExtras.TryReadPing(body, out var kind) && _game.Roster.Has(from) && _pings.Allow(from.Value, Time.realtimeSinceStartupAsDouble))
                    _game.PingFrom(from, kind);
                return;
            }
            if (tag == NetExtras.MyLook && LookWire.Decode(body, _heardLooks) && _heardLooks.Count == 1)
            {
                var look = LookWire.Sanitize(Cosmetics.CosmeticCatalog.Default, _heardLooks[0]);
                look.Player = from.Value;                  // whoever sent it, whatever it says
                _theirLooks[from.Value] = look;
                _looksTimer = LooksInterval;               // everybody hears of a change at once
            }
        }

        // ------------------------------------------------------------ A13 desync and resync
        public const float HashInterval = 1f;
        float _hashTimer; ushort _hashNumber, _resyncNumber;
        readonly DesyncWatch _watch = new DesyncWatch();
        readonly ResyncLimiter _resyncs = new ResyncLimiter(), _pings = new ResyncLimiter(NetExtras.PingMinSeconds);
        /// <summary>Requests for a full resend: made (client) or answered (host).</summary>
        public int Resyncs { get; private set; }

        void SendHash(float dt)
        {
            _hashTimer += dt;
            if (_hashTimer < HashInterval || _session.State != SessionState.InShift) return;
            _hashTimer = 0f;
            _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Hash, ++_hashNumber, _game.NetStamp().Encode()));
        }

        void CheckSync(in SyncStamp host)
        {
            if (_session.State != SessionState.InShift) return;
            if (_game.RouteDiffers(host)) return;
            var verdict = _watch.Check(host, _game.NetStamp(), Time.realtimeSinceStartupAsDouble);
            if (verdict == DesyncWatch.Verdict.GiveUp) _game.NoteDesync(true);
            if (verdict != DesyncWatch.Verdict.Ask) return;
            Resyncs++;
            _order.Reset(); _crewHeard = false;       // whatever made us refuse newer messages is forgotten
            _session.Send(PlayerId.None, NetExtras.ClientKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.AskResync, ++_myLookNumber, null));
            _myLookTimer = MyLookInterval;
            _game.NoteDesync(false);
        }

        // the road first, so that a client on the wrong one rebuilds before the rest lands in the new view
        void SendEverything(PlayerId to)
        {
            Resyncs++;
            _game.FillNetStatus(); _game.FillNetBoard();
            void Reliably(NetMessageKind kind, byte[] data) => _session.Send(to, kind, NetChannel.ReliableOrdered, data);
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Resync, ++_resyncNumber, _game.NetStamp().Encode()));
            Reliably(NetMessageKind.BusState, _game.View.EncodeScalars());
            Reliably(NetMessageKind.ObjectState, CrewMessage());
            Reliably(NetMessageKind.PassengerState, _game.View.EncodePassengers());
            Reliably(NetMessageKind.BagState, _game.Bags.Encode());
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Status, ++_statusNumber, _game.View.EncodeStatus()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Board, ++_boardNumber, _game.View.EncodeBoard()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Fuel, ++_fuelNumber, _game.Fuel.Encode()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Condition, ++_conditionNumber, _game.Condition.Encode()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Body, ++_bodyNumber, _game.EncodeBody()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.Events, ++_eventsNumber, _game.EncodeNight()));
            Reliably(NetExtras.HostKind, NetExtras.Frame(NetExtras.WorldJob, ++_worldJobNumber, _game.EncodeWorldJob()));
            _looksTimer = LooksInterval;
        }

        const float TrafficInterval = 0.1f;
        float _trafficTimer; ushort _trafficNumber;

        void SendTraffic(float dt)
        {
            if ((_trafficTimer += dt) < TrafficInterval) return;
            _trafficTimer = 0f;
            var cars = _game.EncodeTraffic();
            if (cars != null) _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Traffic, ++_trafficNumber, cars));
        }

        void SendStatus(float dt)
        {
            _statusTimer += dt; _boardTimer += dt; _looksTimer += dt;
            if (_statusTimer >= StatusInterval)
            {
                _statusTimer = 0f; _game.FillNetStatus();
                _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Status, ++_statusNumber, _game.View.EncodeStatus()));
                if (_game.Fuel.Metered) _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Fuel, ++_fuelNumber, _game.Fuel.Encode()));
                if (_game.Condition.Active) _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Condition, ++_conditionNumber, _game.Condition.Encode()));
                SendWorldJob();
                // crash damage: at once when it changes, and now and then for whoever missed the start
                var bent = _game.EncodeBody();
                if ((_bodyTimer += StatusInterval) >= BodyInterval || !Same(bent, _sentBody))
                {
                    _bodyTimer = 0f; _sentBody = bent;
                    _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.Body, ++_bodyNumber, bent));
                }
                // events and the night incident: only when there is something, or it has just gone
                var night = _game.EncodeNight();
                if (night.Length > EmptyNight || _sentNight > EmptyNight)
                    _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Events, ++_eventsNumber, night));
                _sentNight = night.Length;
            }
            if (_boardTimer >= BoardInterval)
            {
                _boardTimer = 0f; _game.FillNetBoard();
                _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Board, ++_boardNumber, _game.View.EncodeBoard()));
            }
            // the host's own list is kept current every frame, it is sent now and then
            _game.Looks.Clear(); _game.Looks.Add(_game.MyLook());
            foreach (var p in _session.Players) if (p.Connected && !p.IsHost && _theirLooks.TryGetValue(p.Id.Value, out var theirs)) _game.Looks.Add(theirs);
            var now = LookWire.Encode(_game.Looks);
            if (_looksTimer < LooksInterval && Same(now, _sentLook)) return;
            _looksTimer = 0f; _sentLook = now;
            _session.Send(PlayerId.None, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Looks, ++_looksNumber, now));
        }

        void SendMyLook(float dt)
        {
            _myLookTimer += dt;
            var now = LookWire.Encode(new[] { _game.MyLook() });
            if (_myLookTimer < MyLookInterval && Same(now, _sentLook)) return;
            _myLookTimer = 0f; _sentLook = now;
            _session.Send(PlayerId.None, NetExtras.ClientKind, NetChannel.ReliableOrdered, NetExtras.Frame(NetExtras.MyLook, ++_myLookNumber, now));
        }

        // the job done on foot: reliably when it changes, and again while it runs for whoever missed the start
        void SendWorldJob()
        {
            var job = _game.EncodeWorldJob();
            bool changed = !Same(job, _sentWorldJob);
            if (_sentWorldJob == null && job[0] == DemoGame.NoWorldJob || !changed && job[0] == DemoGame.NoWorldJob) return;
            _sentWorldJob = job;
            _session.Send(PlayerId.None, NetExtras.HostKind, changed ? NetChannel.ReliableOrdered : NetChannel.Unreliable, NetExtras.Frame(NetExtras.WorldJob, ++_worldJobNumber, job));
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void OnInput(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            var r = new ByteReader(bytes);
            uint sequence = unchecked((uint)r.I32());
            float throttle = r.F32(), brake = r.F32(), steer = r.F32(), moveX = r.F32(), moveZ = r.F32(); byte keys = r.U8();
            if (!r.Ok || !r.AtEnd) return;
            _walkAge[from.Value] = 0f;
            if (_seats.Heard(from) && _seats.TryTakeBack(from, out var back)) _game.TakeStationFor(from, back);
            _game.WalkWishFor(from, new TerribleTransit.Crew.CrewInput { MoveX = DriverInputAdapter.Sanitize(moveX), MoveZ = DriverInputAdapter.Sanitize(moveZ), Climb = (keys & 1) != 0, Sprint = (keys & 2) != 0 });
            if (!_drivers.TryGetValue(from.Value, out var d))
            {
                d = new RemoteDriver();
                d.Adapter = new DriverInputAdapter(d, from, _game.Cockpit.Station, _game.Bus.PushInput, _game.Bus.ClearInput);
                _drivers[from.Value] = d;
            }
            d.Throttle = Mathf.Clamp01(DriverInputAdapter.Sanitize(throttle)); d.Brake = Mathf.Clamp01(DriverInputAdapter.Sanitize(brake)); d.Steer = DriverInputAdapter.Sanitize(steer); d.Age = 0f;
            d.Sequence = sequence; d.HeardAt = Time.fixedTime;
        }

        const float BoardWaitSeconds = 6f;
        readonly Dictionary<ulong, float> _boardWait = new Dictionary<ulong, float>();

        // the station of somebody whose link was lost or went silent; they get it back on return if nobody took it meanwhile
        readonly SeatKeeper _seats = new SeatKeeper();
        readonly List<PlayerId> _wentSilent = new List<PlayerId>();

        void OnPlayerLeft(PlayerId player, LeaveReason reason)
        {
            _seats.Left(player, reason, _game.StationOf(player));
            _game.NoteLeftShift(player);
            _game.TakeStationFor(player, null);              // their station falls back to Clunky Auto
            _game.RemoveCrew(player);
            _drivers.Remove(player.Value); _walkAge.Remove(player.Value); _boardWait.Remove(player.Value);
            _theirLooks.Remove(player.Value); _game.ForgetSwaps(player); _resyncs.Forget(player.Value);
        }

        void OnState(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (_game.View.DecodeScalars(bytes)) StatesReceived++;
        }

        void OnPassengers(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            if (_game.View.DecodePassengers(bytes)) PassengerStatesReceived++;
        }

        void OnCrew(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (payload.Count < 2) return;
            ushort number = (ushort)(payload.Array[payload.Offset] | (payload.Array[payload.Offset + 1] << 8));
            if (_crewHeard && (short)(number - _crewSeen) <= 0) return;                  // older than what is on screen
            var bytes = new byte[payload.Count - 2]; Buffer.BlockCopy(payload.Array, payload.Offset + 2, bytes, 0, bytes.Length);
            if (_game.View.DecodeCrew(bytes)) { _crewSeen = number; _crewHeard = true; CrewStatesReceived++; _game.HostCrewArrived(); }
        }

        // The transport keeps one order for its whole sequenced channel, so only one kind of state may use it
        // (the bus). The crew goes unordered and carries its own number.
        ushort _crewNumber, _crewSeen; bool _crewHeard;

        byte[] CrewMessage()
        {
            var body = _game.View.EncodeCrew();
            var message = new byte[body.Length + 2];
            _crewNumber++;
            message[0] = (byte)_crewNumber; message[1] = (byte)(_crewNumber >> 8);
            Buffer.BlockCopy(body, 0, message, 2, body.Length);
            return message;
        }

        // A04: whoever remote is at the wheel is told what the host has had from them and where the bus is after it
        void SendDriverAck()
        {
            foreach (var pair in _drivers)
            {
                var player = new PlayerId(pair.Key);
                if (!_game.TryDriverAck(player, pair.Value.Sequence, Time.fixedTime - pair.Value.HeardAt, out var ack)) continue;
                _ackNumbers.TryGetValue(pair.Key, out var number); _ackNumbers[pair.Key] = ++number;
                _session.Send(player, NetExtras.HostKind, NetChannel.Unreliable, NetExtras.Frame(NetExtras.Driver, number, ack.Encode()));
            }
        }

        /// <summary>Call once per frame.</summary>
        public void Tick(float dt, IInputService localInput)
        {
            if (_session.State == SessionState.Lobby) return;      // the shift is over: nothing of it goes into the lobby
            if (IsHost)
            {
                // newcomers climb aboard while the bus stands (F-020), or after BoardWaitSeconds if it never does (nobody at the wheel);
                // somebody who dropped has no body even if the seat is kept
                foreach (var p in _session.Players)
                {
                    if (!p.Connected || _game.Roster.Has(p.Id)) { _boardWait.Remove(p.Id.Value); continue; }
                    _boardWait.TryGetValue(p.Id.Value, out float waited); waited += dt; _boardWait[p.Id.Value] = waited;
                    if (!_game.Doors.BusStopped && waited <= BoardWaitSeconds) continue;
                    _game.AddCrew(p.Id);
                    if (_game.Roster.Has(p.Id) && _seats.TryTakeBack(p.Id, out var kept)) _game.TakeStationFor(p.Id, kept);
                }
                _wentSilent.Clear(); _seats.Tick(dt, _wentSilent);
                foreach (var quiet in _wentSilent)
                    if (_game.StationOf(quiet) is StationId held) { _seats.Keep(quiet, held); _game.TakeStationFor(quiet, null); }
                _silent.Clear();
                foreach (var key in _walkAge.Keys) _silent.Add(key);
                foreach (var key in _silent)
                {
                    float age = _walkAge[key] + dt; _walkAge[key] = age;
                    if (age > InputTimeout) { _game.WalkWishFor(new PlayerId(key), default); _walkAge.Remove(key); }      // silent player: stand still
                }
                foreach (var d in _drivers.Values)
                {
                    d.Age += dt;
                    if (d.Age > InputTimeout) { d.Throttle = 0f; d.Steer = 0f; }      // silent driver: roll, do not accelerate
                    d.Adapter.Update(dt);
                }
                _stateTimer += dt; _passengerTimer += dt;
                if (_stateTimer >= StateInterval)
                {
                    _stateTimer = 0f;
                    _session.Send(PlayerId.None, NetMessageKind.BusState, NetChannel.UnreliableSequenced, _game.View.EncodeScalars());
                    _session.Send(PlayerId.None, NetMessageKind.ObjectState, NetChannel.Unreliable, CrewMessage());
                    _session.Send(PlayerId.None, NetMessageKind.BagState, NetChannel.Unreliable, _game.Bags.Encode());
                    SendDriverAck();
                }
                if (_passengerTimer >= PassengerInterval) { _passengerTimer = 0f; _session.Send(PlayerId.None, NetMessageKind.PassengerState, NetChannel.Unreliable, _game.View.EncodePassengers()); }
                SendStatus(dt);
                SendTraffic(dt);
                SendHash(dt);
                _game.TickResults(dt);
                return;
            }
            SendMyLook(dt);
            _inputTimer += dt;
            if (_inputTimer < InputInterval) return;
            _inputTimer = 0f;
            var axes = _game.Station == StationId.Driver ? localInput as IAxisInputSource : null;
            var walk = _game.LocalWalk();
            var w = new ByteWriter();
            float throttle = axes?.Axis(DriverActions.Throttle, _session.LocalPlayer) ?? 0f, brake = axes?.Axis(DriverActions.Brake, _session.LocalPlayer) ?? 0f, steer = axes?.Axis(DriverActions.Steer, _session.LocalPlayer) ?? 0f;
            _game.OnNetInputSent(++_inputNumber, throttle, brake, steer);
            w.I32(unchecked((int)_inputNumber)); w.F32(throttle); w.F32(brake); w.F32(steer);
            w.F32(walk.MoveX); w.F32(walk.MoveZ); w.U8((byte)((walk.Climb ? 1 : 0) | (walk.Sprint ? 2 : 0)));
            _session.Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.UnreliableSequenced, w.ToArray());
        }
    }
}
