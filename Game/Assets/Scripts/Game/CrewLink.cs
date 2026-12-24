using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    public enum CrewCommand : byte { Take = 0, Release = 1, Action = 2, SecondAction = 3 }

    /// <summary>
    /// Carries one shift over a session (host authoritative). Clients send only what they want to do: a station to take, its
    /// two buttons, and driving axes. The host runs the whole simulation and sends back the ShiftView everybody draws.
    /// </summary>
    public sealed class CrewLink : IDisposable
    {
        public const float StateInterval = 0.05f, PassengerInterval = 0.1f, InputInterval = 1f / 30f, InputTimeout = 0.5f;

        /// <summary>A remote driver's controls as the host last heard them.</summary>
        sealed class RemoteDriver : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer, Age;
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
                session.PlayerLeft += OnPlayerLeft;
            }
            else
            {
                _subscriptions.Add(session.Subscribe(NetMessageKind.BusState, OnState));
                _subscriptions.Add(session.Subscribe(NetMessageKind.PassengerState, OnPassengers));
                _subscriptions.Add(session.Subscribe(NetMessageKind.ObjectState, OnCrew));
                _subscriptions.Add(session.Subscribe(NetMessageKind.BagState, OnBags));
                _subscriptions.Add(session.Subscribe(NetMessageKind.StationOperate, OnDenied));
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

        void OnCommand(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            if (payload.Count != 2) return;
            byte command = payload.Array[payload.Offset], station = payload.Array[payload.Offset + 1];
            if (command > (byte)CrewCommand.SecondAction || station > (byte)StationId.Supervisor) return;
            if (!_game.Roster.Has(from)) return;             // not aboard yet
            switch ((CrewCommand)command)
            {
                case CrewCommand.Take: _game.GoToStationFor(from, (StationId)station); break;      // they have to walk there
                case CrewCommand.Release: _game.TakeStationFor(from, null); break;
                case CrewCommand.Action: _game.StationActionFor(from); break;
                case CrewCommand.SecondAction: _game.StationSecondActionFor(from); break;
            }
            CommandsAccepted++;
        }

        void OnInput(PlayerId from, in NetEnvelope header, ArraySegment<byte> payload)
        {
            var bytes = new byte[payload.Count]; Buffer.BlockCopy(payload.Array, payload.Offset, bytes, 0, payload.Count);
            var r = new ByteReader(bytes);
            float throttle = r.F32(), brake = r.F32(), steer = r.F32(), moveX = r.F32(), moveZ = r.F32(); byte climb = r.U8();
            if (!r.Ok || !r.AtEnd) return;
            _walkAge[from.Value] = 0f;
            if (_seats.Heard(from) && _seats.TryTakeBack(from, out var back)) _game.TakeStationFor(from, back);
            _game.WalkWishFor(from, new TerribleTransit.Crew.CrewInput { MoveX = DriverInputAdapter.Sanitize(moveX), MoveZ = DriverInputAdapter.Sanitize(moveZ), Climb = climb != 0 });
            if (!_drivers.TryGetValue(from.Value, out var d))
            {
                d = new RemoteDriver();
                d.Adapter = new DriverInputAdapter(d, from, _game.Cockpit.Station, _game.Bus.PushInput, _game.Bus.ClearInput);
                _drivers[from.Value] = d;
            }
            d.Throttle = Mathf.Clamp01(DriverInputAdapter.Sanitize(throttle)); d.Brake = Mathf.Clamp01(DriverInputAdapter.Sanitize(brake)); d.Steer = DriverInputAdapter.Sanitize(steer); d.Age = 0f;
        }

        const float BoardWaitSeconds = 6f;
        readonly Dictionary<ulong, float> _boardWait = new Dictionary<ulong, float>();

        // the station of somebody whose link was lost or went silent; they get it back on return if nobody took it meanwhile
        readonly SeatKeeper _seats = new SeatKeeper();
        readonly List<PlayerId> _wentSilent = new List<PlayerId>();

        void OnPlayerLeft(PlayerId player, LeaveReason reason)
        {
            _seats.Left(player, reason, _game.StationOf(player));
            _game.TakeStationFor(player, null);              // their station falls back to Clunky Auto
            _game.RemoveCrew(player);
            _drivers.Remove(player.Value); _walkAge.Remove(player.Value); _boardWait.Remove(player.Value);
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
            if (CrewStatesReceived > 0 && (short)(number - _crewSeen) <= 0) return;      // older than what is on screen
            var bytes = new byte[payload.Count - 2]; Buffer.BlockCopy(payload.Array, payload.Offset + 2, bytes, 0, bytes.Length);
            if (_game.View.DecodeCrew(bytes)) { _crewSeen = number; CrewStatesReceived++; _game.HostCrewArrived(); }
        }

        // The transport keeps one order for its whole sequenced channel, so only one kind of state may use it
        // (the bus). The crew goes unordered and carries its own number.
        ushort _crewNumber, _crewSeen;

        byte[] CrewMessage()
        {
            var body = _game.View.EncodeCrew();
            var message = new byte[body.Length + 2];
            _crewNumber++;
            message[0] = (byte)_crewNumber; message[1] = (byte)(_crewNumber >> 8);
            Buffer.BlockCopy(body, 0, message, 2, body.Length);
            return message;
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
                }
                if (_passengerTimer >= PassengerInterval) { _passengerTimer = 0f; _session.Send(PlayerId.None, NetMessageKind.PassengerState, NetChannel.Unreliable, _game.View.EncodePassengers()); }
                return;
            }
            _inputTimer += dt;
            if (_inputTimer < InputInterval) return;
            _inputTimer = 0f;
            var axes = _game.Station == StationId.Driver ? localInput as IAxisInputSource : null;
            var walk = _game.LocalWalk();
            var w = new ByteWriter();
            w.F32(axes?.Axis(DriverActions.Throttle, _session.LocalPlayer) ?? 0f); w.F32(axes?.Axis(DriverActions.Brake, _session.LocalPlayer) ?? 0f); w.F32(axes?.Axis(DriverActions.Steer, _session.LocalPlayer) ?? 0f);
            w.F32(walk.MoveX); w.F32(walk.MoveZ); w.U8((byte)(walk.Climb ? 1 : 0));
            _session.Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.UnreliableSequenced, w.ToArray());
        }
    }
}
