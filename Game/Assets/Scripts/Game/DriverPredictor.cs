using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What the host tells a remote driver: the last input it has from them (the ack), how long it has been driving on it, the
    /// state of the bus after that, and the things that change how the bus answers (doors or parked, faults and damage).
    /// </summary>
    public struct DriverAck
    {
        public uint Sequence;
        public float HeldSeconds, Power, SteerBias, BrakeFactor;
        public bool Hold;
        /// <summary>The host's gearbox, as ShiftViewStatus.GearBox: 0 automatic, else the gear + 2.</summary>
        public byte GearBox;
        public const int GearBoxMax = 10;
        public BusPredictionState Bus;
        BusHandling _handling; bool _damaged;
        /// <summary>What damage does to the way the host's bus drives (the pull, the grip and the rest). Sound until set.</summary>
        public BusHandling Handling { get => _damaged ? _handling : BusHandling.Sound; set { _handling = value; _damaged = true; } }

        public byte[] Encode()
        {
            var w = new ByteWriter();
            w.I32(unchecked((int)Sequence)); w.F32(HeldSeconds); w.F32(Power); w.F32(SteerBias); w.F32(BrakeFactor);
            w.U8((byte)((Hold ? 1 : 0) | (Bus.Free ? 2 : 0) | (Bus.AtEnd ? 4 : 0) | (GearBox << 3)));
            w.I32(Bus.Chunk);
            foreach (var v in new[] { Bus.DistInChunk, Bus.Speed, Bus.Heading, Bus.Steer, Bus.Lateral, Bus.X, Bus.Z, Bus.Velocity, Bus.BrakeHeld, Bus.RouteDistance }) w.F32(v);
            var h = Handling;
            foreach (var v in new[] { h.Power, h.Brakes, h.SteerPullDeg, h.Grip, h.Damping }) w.F32(v);
            return w.ToArray();
        }

        public static bool TryDecode(byte[] data, out DriverAck ack)
        {
            ack = default;
            var r = new ByteReader(data);
            uint seq = unchecked((uint)r.I32());
            float held = r.F32(), power = r.F32(), bias = r.F32(), brake = r.F32();
            int flags = r.U8(), chunk = r.I32();
            var f = new float[15]; for (int i = 0; i < f.Length; i++) f[i] = r.F32();
            if (!r.Ok || !r.AtEnd || flags >> 3 > GearBoxMax || chunk < 0) return false;
            foreach (var v in f) if (float.IsNaN(v) || float.IsInfinity(v)) return false;
            if (!(held >= 0f && held <= 60f) || !(power >= 0f && power <= 1f) || !(bias >= -1f && bias <= 1f) || !(brake >= 0f && brake <= 2f)) return false;
            if (!Unit(f[10]) || !Unit(f[11]) || Math.Abs(f[12]) > 10f || !Unit(f[13]) || !Unit(f[14])) return false;
            ack = new DriverAck
            {
                Sequence = seq, HeldSeconds = held, Power = power, SteerBias = bias, BrakeFactor = brake, Hold = (flags & 1) != 0, GearBox = (byte)(flags >> 3),
                Bus = new BusPredictionState
                {
                    Free = (flags & 2) != 0, AtEnd = (flags & 4) != 0, Chunk = chunk, DistInChunk = f[0], Speed = f[1], Heading = f[2], Steer = f[3],
                    Lateral = f[4], X = f[5], Z = f[6], Velocity = f[7], BrakeHeld = f[8], RouteDistance = f[9]
                },
                Handling = new BusHandling { Power = f[10], Brakes = f[11], SteerPullDeg = f[12], Grip = f[13], Damping = f[14] }
            };
            return true;
        }

        static bool Unit(float v) => v >= 0f && v <= 1f;
    }

    /// <summary>
    /// A04: a client driver's own copy of the bus. It drives at once on the input being sent, and when the host's state arrives it
    /// takes that over and drives the not yet acknowledged steps again (reconciliation). The host stays authoritative.
    /// Pure: the same controller, profile and input shaping as on the host, no engine objects.
    /// </summary>
    public sealed class DriverPredictor
    {
        /// <summary>Two seconds of physics steps: a link slower than that is corrected to the host's state without replay of the older part.</summary>
        public const int HistoryLimit = 120;

        /// <summary>A correction is eased in over about this long; one of more than SnapMetres is shown at once.</summary>
        public const float CorrectionSeconds = 0.15f, SnapMetres = 5f;

        struct Step { public uint Sequence; public DriverInput Input; public float Dt; }
        Float3 _was, _now, _off; float _wasYaw, _nowYaw, _offYaw;

        readonly DrivingController _controller;
        readonly HandlingProfile _profile;
        readonly List<Step> _history = new List<Step>();
        readonly DriverInputSettings _shape = new DriverInputSettings();
        readonly float _speedLimit;
        float _rawThrottle, _rawBrake, _rawSteer, _throttle, _brake, _steer;
        uint _sequence, _acked; bool _hasAck, _hold;
        DrivingController.PedalState _pedalBefore;      // where the throttle was before the oldest step still to be replayed

        /// <summary>The host's state has been taken over at least once; before that there is nothing to predict from.</summary>
        public bool Ready => _hasAck;
        public BusRouteFollower Bus => _controller.Bus;
        public int Pending => _history.Count;

        /// <summary>Where to draw the bus, alpha 0..1 between the last two steps, with what is left of the last correction.</summary>
        public Float3 Position(float alpha) =>
            new Float3(_was.X + (_now.X - _was.X) * alpha + _off.X, _was.Y + (_now.Y - _was.Y) * alpha + _off.Y, _was.Z + (_now.Z - _was.Z) * alpha + _off.Z);
        public float YawDegrees(float alpha) => _wasYaw + Turn(_wasYaw, _nowYaw) * alpha + _offYaw;

        static float Turn(float from, float to) { float d = (to - from) % 360f; return d > 180f ? d - 360f : d < -180f ? d + 360f : d; }

        public DriverPredictor(DrivingController controller, HandlingProfile profile, float speedLimitMps)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _speedLimit = speedLimitMps;
            _controller.ManualAllowed = false;              // automatic until the host says which box this driver has
        }

        /// <summary>The input that has just been sent to the host under this sequence number.</summary>
        public void Sent(uint sequence, float throttle, float brake, float steer)
        {
            _sequence = sequence;
            _rawThrottle = Num.Clamp01(DriverInputAdapter.Sanitize(throttle)); _rawBrake = Num.Clamp01(DriverInputAdapter.Sanitize(brake)); _rawSteer = DriverInputAdapter.Sanitize(steer);
        }

        /// <summary>One physics step ahead of the host.</summary>
        public void Advance(float dt)
        {
            if (!(dt > 0f)) return;
            float k = 1f - (float)Math.Exp(-dt / _shape.SmoothingSeconds);
            _throttle = Approach(_throttle, DriverInputAdapter.ApplyDeadzone(_rawThrottle, _shape.Deadzone), k);
            _brake = Approach(_brake, DriverInputAdapter.ApplyDeadzone(_rawBrake, _shape.Deadzone), k);
            _steer = Approach(_steer, DriverInputAdapter.ApplyDeadzone(_rawSteer, _shape.Deadzone), k);
            var step = new Step { Sequence = _sequence, Dt = dt, Input = new DriverInput { Throttle = _throttle, Brake = _brake, Steer = _steer } };
            _history.Add(step);
            if (_history.Count > HistoryLimit) { Pass(_history[0]); _history.RemoveAt(0); }
            if (!_hasAck) return;
            float left = (float)Math.Exp(-dt / CorrectionSeconds);
            _off = new Float3(_off.X * left, _off.Y * left, _off.Z * left); _offYaw *= left;
            _was = _now; _wasYaw = _nowYaw;
            Drive(step);
            _now = _controller.Bus.Position; _nowYaw = _controller.Bus.YawDegrees;
        }

        /// <summary>
        /// The host's word: drop what it has already driven, take over its state and drive the rest again. False when the message
        /// is older than one already used or does not fit this bus.
        /// </summary>
        public bool Reconcile(in DriverAck ack)
        {
            if (_hasAck && unchecked((int)(ack.Sequence - _acked)) < 0) return false;
            bool first = !_hasAck;
            if (!_controller.Bus.Restore(ack.Bus)) return false;
            _acked = ack.Sequence; _hasAck = true; _hold = ack.Hold;
            _controller.Power = ack.Power; _controller.SteerBias = ack.SteerBias;
            _controller.AdoptGearbox(ack.GearBox);
            _controller.Bus.MaxBrakeMps2 = _profile.MaxBrakeMps2 * ack.BrakeFactor;
            _controller.Bus.Handling = ack.Handling;

            // every step before the acked input, and as many steps on it as the host has already had, are part of the state now
            float held = ack.HeldSeconds;
            int drop = 0;
            while (drop < _history.Count)
            {
                var s = _history[drop];
                int age = unchecked((int)(s.Sequence - ack.Sequence));
                if (age > 0) break;
                if (age == 0) { if (held < s.Dt * 0.5f) break; held -= s.Dt; }
                drop++;
            }
            for (int i = 0; i < drop; i++) Pass(_history[i]);
            _history.RemoveRange(0, drop);
            _controller.Pedal = _pedalBefore;
            for (int i = 0; i < _history.Count; i++) Drive(_history[i]);
            Correct(first);
            return true;
        }

        // a step that will not be replayed: remember where its pedal was
        void Pass(in Step s) => _pedalBefore = new DrivingController.PedalState
        {
            Throttle = s.Input.Throttle, Pressing = s.Input.Throttle > _pedalBefore.Throttle + 0.001f ? DrivingController.PressHoldSec : 0f
        };

        // what was drawn stays where it is for now; the difference to the new state fades out in Advance
        void Correct(bool first)
        {
            Float3 to = _controller.Bus.Position; float toYaw = _controller.Bus.YawDegrees;
            float dx = _now.X - to.X, dy = _now.Y - to.Y, dz = _now.Z - to.Z, turn = Turn(toYaw, _nowYaw);
            _off = new Float3(_off.X + dx, _off.Y + dy, _off.Z + dz); _offYaw = Turn(0f, _offYaw + turn);
            _was = new Float3(_was.X - dx, _was.Y - dy, _was.Z - dz); _wasYaw -= turn;
            _now = to; _nowYaw = toYaw;
            if (first || _off.X * _off.X + _off.Z * _off.Z > SnapMetres * SnapMetres) { _off = Float3.Zero; _offYaw = 0f; _was = to; _wasYaw = toYaw; }
        }

        void Drive(in Step s)
        {
            if (_hold) _controller.Tick(s.Dt, default, 0f, StationRules.ClunkyAutoEfficiency);      // as BusDriveBehaviour holds it
            else _controller.Tick(s.Dt, new DriverCommand { Input = s.Input, AgeSec = 0f, Valid = true }, _speedLimit, 1f);
        }

        static float Approach(float value, float target, float k)
        {
            float next = value + (target - value) * k;
            return Math.Abs(target - next) < DriverInputAdapter.SettledWithin ? target : next;
        }
    }
}
