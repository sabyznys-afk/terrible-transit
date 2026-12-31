using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The vehicles near the bus on a two-lane street. Right-hand traffic: the bus's lane is x = +LaneX, the oncoming one
    /// x = -LaneX. Following is the Intelligent Driver Model; the bus, red lights and blocked lanes are things to stop
    /// behind. Engine-free and repeatable from its seed. All figures are modelled.
    /// </summary>
    public sealed class TrafficSim
    {
        public const float LaneX = 1.75f, BehindM = 140f, AheadM = 260f;
        const float StandstillGapM = 2.2f, HardBrake = 9f, ClearOfBusM = 35f, SideM = 0.25f, MoveOverMps = 1.3f;
        const float OvertakeAfterSeconds = 2.5f, OvertakeClearM = 140f, CrashStaysSeconds = 25f, StepSeconds = 0.05f;
        const float WreckGoneSeconds = 90f, StuckGoneSeconds = 60f, StuckFarM = 80f;
        // a bus moving sideways is expected to carry on this long, so that traffic gives way to one pulling out
        const float AnticipateSeconds = 1.5f, JumpAlongM = 12f, JumpAcrossM = 3f, TouchGapM = 1f;

        readonly List<Vehicle> _vehicles = new List<Vehicle>();
        readonly Random _random;
        readonly float _routeLength;
        readonly List<BusContact> _collisions = new List<BusContact>();
        readonly HashSet<int> _touching = new HashSet<int>();
        int _nextId;
        bool _filled;
        float _carry, _busStoppedSeconds, _lastBusS, _lastBusX, _drift;
        bool _sawBus;

        public IReadOnlyList<Vehicle> Vehicles => _vehicles;
        public List<StopLine> StopLines { get; } = new List<StopLine>();
        public List<LaneBlock> Blocks { get; } = new List<LaneBlock>();
        public TrafficDensity Density { get; set; } = TrafficDensity.Normal;
        public float Seconds { get; private set; }
        /// <summary>Off, only what <see cref="Add"/> puts there drives; for tests and staged scenes.</summary>
        public bool Spawning { get; set; } = true;

        public TrafficSim(float routeLengthM, int seed)
        {
            _routeLength = Math.Max(0f, routeLengthM);
            _random = new Random(seed);
        }

        /// <summary>Contacts with the bus since the last call.</summary>
        public void TakeCollisions(List<BusContact> into)
        {
            into.AddRange(_collisions);
            _collisions.Clear();
        }

        /// <summary>A joining client's copy: the host's vehicles as last heard (see <see cref="TrafficWire"/>).</summary>
        internal void Hear(float seconds, List<Vehicle> heard)
        {
            Seconds = seconds; _coasted = 0f;
            _vehicles.Clear(); _vehicles.AddRange(heard);
        }

        float _coasted;
        /// <summary>Between two messages a copy's vehicles roll on; after <see cref="CoastSeconds"/> of silence they stand.</summary>
        public void Coast(float seconds)
        {
            if (seconds <= 0f) return;
            Seconds += seconds;
            float roll = Math.Max(0f, Math.Min(seconds, CoastSeconds - _coasted));
            _coasted += seconds;
            foreach (var v in _vehicles) if (!v.Crashed) v.S += v.Direction * v.Speed * roll;
        }
        public const float CoastSeconds = 0.5f;

        public SignalColour LightAt(in StopLine line) => SignalPlan.At(line.Junction, Seconds);

        /// <summary>Puts a vehicle on the road; for incidents and tests.</summary>
        public Vehicle Add(VehicleKind kind, int direction, float s, float speed = 0f)
        {
            var v = new Vehicle
            {
                Id = _nextId++, Kind = kind, Spec = VehicleSpec.Of(kind), Direction = direction, S = s,
                X = direction * LaneX, Speed = speed, Keenness = 0.88f + (float)_random.NextDouble() * 0.16f
            };
            _vehicles.Add(v);
            return v;
        }

        public void Step(float seconds, in TrafficBus bus)
        {
            Watch(seconds, bus);
            _carry += Math.Min(seconds, 0.5f);
            while (_carry >= StepSeconds)
            {
                _carry -= StepSeconds;
                Tick(StepSeconds, bus);
            }
        }

        // how the bus moves sideways, and whether it was put somewhere else altogether
        void Watch(float seconds, in TrafficBus bus)
        {
            if (seconds <= 0f) return;
            float ds = bus.S - _lastBusS, dx = bus.X - _lastBusX;
            bool jumped = _sawBus && (Math.Abs(ds) > JumpAlongM + Math.Abs(bus.Speed) * seconds || Math.Abs(dx) > JumpAcrossM);
            _drift = !_sawBus || jumped ? 0f : _drift + (dx / seconds - _drift) * Math.Min(1f, seconds * 8f);
            _lastBusS = bus.S; _lastBusX = bus.X; _sawBus = true;
            if (!jumped) return;
            // whatever stands where it landed goes without a crash; a street left far behind is filled afresh
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                var v = _vehicles[i];
                if (Math.Abs(v.S - bus.S) >= (bus.Along + v.Spec.Length) * 0.5f + 8f || !Overlaps(v.X, v.Spec.Width, bus.X, bus.Across)) continue;
                _touching.Remove(v.Id); _vehicles.RemoveAt(i);
            }
            if (Math.Abs(ds) > BehindM) _filled = false;
        }

        void Tick(float dt, in TrafficBus bus)
        {
            Seconds += dt;
            _busStoppedSeconds = Math.Abs(bus.Speed) < 0.3f ? _busStoppedSeconds + dt : 0f;
            Populate(bus);

            foreach (var v in _vehicles)
            {
                if (v.Crashed) { v.Accel = 0f; continue; }
                Overtake(v, bus, dt);
                v.Accel = Accelerate(v, bus);
            }
            foreach (var v in _vehicles)
            {
                if (v.Crashed) { v.Speed = 0f; v.CrashedSeconds += dt; continue; }
                float speed = Math.Max(0f, v.Speed + v.Accel * dt);
                float move = (v.Speed + speed) * 0.5f * dt;
                v.Speed = speed;
                v.S += v.Direction * move;
                float want = (v.Overtaking ? -v.Direction : v.Direction) * LaneX;
                float side = MoveOverMps * dt * Math.Min(1f, speed / 2f + 0.25f);
                v.X += Math.Max(-side, Math.Min(side, want - v.X));
                v.WaitedSeconds = speed < 0.3f ? v.WaitedSeconds + dt : 0f;
            }
            Contacts(bus);
        }

        // ---- following ------------------------------------------------------------------------------------------------

        static bool Overlaps(float x, float width, float otherX, float otherWidth) =>
            Math.Abs(x - otherX) < (width + otherWidth) * 0.5f + SideM;

        // the acceleration the model asks for behind something `gap` metres ahead that moves at `leadSpeed` the same way
        static float Idm(Vehicle v, float free, float gap, float leadSpeed)
        {
            float a = v.Spec.Accel, b = v.Spec.ComfortBrake;
            float wanted = StandstillGapM + Math.Max(0f, v.Speed * v.Spec.HeadwaySeconds
                           + v.Speed * (v.Speed - leadSpeed) / (2f * (float)Math.Sqrt(a * b)));
            float ratio = wanted / Math.Max(0.3f, gap);
            return free - a * ratio * ratio;
        }

        float Accelerate(Vehicle v, in TrafficBus bus)
        {
            float top = v.Spec.TopSpeed * v.Keenness;
            float share = v.Speed / top;
            float free = v.Spec.Accel * (1f - share * share * share * share);
            float a = free;
            int d = v.Direction;
            float front = v.Front;
            // while moving over, both the lane it leaves and the one it goes to count
            float want = (v.Overtaking ? -d : d) * LaneX;

            bool InPath(float x, float width) => Overlaps(v.X, v.Spec.Width, x, width) || Overlaps(want, v.Spec.Width, x, width);

            foreach (var o in _vehicles)
            {
                if (o == v || !InPath(o.X, o.Spec.Width)) continue;
                if ((o.S - v.S) * d <= 0f) continue;
                float gap = (o.S - v.S) * d - (o.Spec.Length + v.Spec.Length) * 0.5f;
                a = Math.Min(a, Idm(v, free, gap, o.Speed * o.Direction * d));
            }

            float soon = bus.X + Math.Max(-2f * LaneX, Math.Min(2f * LaneX, _drift * AnticipateSeconds));
            if ((InPath(bus.X, bus.Across) || InPath(soon, bus.Across)) && (bus.S - v.S) * d > 0f)
            {
                float gap = (bus.S - v.S) * d - (bus.Along + v.Spec.Length) * 0.5f;
                // pulling out to pass: creep up closer than one would queue, so as to move forward while turning
                if (v.Overtaking && Overlaps(v.X, v.Spec.Width, bus.X, bus.Across)) gap += 1.4f;
                a = Math.Min(a, Idm(v, free, gap, bus.Speed * d));
            }
            // the bus drives off beside a car that is passing it and has the legs of it: drop back rather than race it
            if (v.Overtaking && bus.Speed * d > 2f && bus.Speed * d > v.Speed - 0.5f && (bus.S - v.S) * d > 0f
                && (bus.S - v.S) * d < (bus.Along + v.Spec.Length) * 0.5f + 1f)
                a = Math.Min(a, -v.Spec.ComfortBrake);

            foreach (var line in StopLines)
            {
                if (line.Direction != d) continue;
                float gap = (line.S - front) * d;
                if (gap < -0.5f) continue;                                  // already over it
                var light = LightAt(line);
                if (light == SignalColour.Green) continue;
                // amber: only stop if it can be done comfortably
                if (light == SignalColour.Amber && v.Speed * v.Speed / (2f * Math.Max(0.5f, gap)) > v.Spec.ComfortBrake * 1.2f) continue;
                a = Math.Min(a, Idm(v, free, gap + StandstillGapM - 0.6f, 0f));
            }

            foreach (var block in Blocks)
            {
                if (block.Direction != d) continue;
                float near = d > 0 ? block.From : block.To;
                float gap = (near - front) * d;
                if (gap < -0.5f || Math.Abs(v.X - d * LaneX) > 1.5f) continue;
                a = Math.Min(a, Idm(v, free, gap, 0f));
            }
            return Math.Max(-HardBrake, a);
        }

        // ---- overtaking a standing bus, a wreck or a blocked lane ------------------------------------------------------

        void Overtake(Vehicle v, in TrafficBus bus, float dt)
        {
            int d = v.Direction;
            float length = v.Spec.Length, width = v.Spec.Width;
            float toBus = (bus.S - v.S) * d - (bus.Along + length) * 0.5f;        // bumper to bumper, behind it
            if (v.Overtaking)
            {
                foreach (var block in Blocks)
                    if (block.Direction == d && (d > 0 ? v.Rear < block.To + 4f : v.Rear > block.From - 4f)
                        && (d > 0 ? v.S > block.From - 40f : v.S < block.To + 40f))
                        return;
                foreach (var o in _vehicles)
                {
                    if (o == v || !o.Crashed || !Overlaps(d * LaneX, width, o.X, o.Spec.Width)) continue;
                    float near = (o.S - v.S) * d, reach = (o.Spec.Length + length) * 0.5f;
                    if (near > -reach - 4f && near < reach + 15f) return;
                }
                if (Overlaps(d * LaneX, width, bus.X, bus.Across))
                {
                    float past = (v.S - bus.S) * d - (bus.Along + length) * 0.5f;
                    bool beside = past <= 4f && toBus <= 1f;
                    // still pulling out behind it; if the bus drives off first, fall back in behind it
                    bool pullingOut = toBus > 1f && toBus < 20f && Math.Abs(bus.Speed) <= 1f;
                    if (beside || pullingOut) return;
                }
                v.Overtaking = false;
                return;
            }
            if (v.Speed > 1f || v.WaitedSeconds < OvertakeAfterSeconds) return;

            // how far it must go on the other side to be past what stands in front
            float pastM = 0f;
            if (_busStoppedSeconds >= OvertakeAfterSeconds && Overlaps(v.X, width, bus.X, bus.Across) && toBus >= 1.5f && toBus < 15f)
                pastM = toBus + bus.Along + length + 8f;
            foreach (var block in Blocks)
            {
                if (block.Direction != d) continue;
                float to = ((d > 0 ? block.From : block.To) - v.Front) * d;
                if (to >= -0.5f && to < 15f) pastM = Math.Max(pastM, to + (block.To - block.From) + length + 8f);
            }
            foreach (var o in _vehicles)
            {
                if (o == v || !o.Crashed || !Overlaps(v.X, width, o.X, o.Spec.Width)) continue;
                float to = (o.S - v.S) * d - (o.Spec.Length + length) * 0.5f;
                if (to >= -0.5f && to < 15f) pastM = Math.Max(pastM, to + o.Spec.Length + length + 8f);
            }
            if (pastM <= 0f) return;

            // not where the bus stands across the other lane too, not across a junction, and only with that lane empty
            float other = -d * LaneX;
            if (Overlaps(other, width, bus.X, bus.Across) && toBus < pastM && (bus.S - v.S) * d > -(bus.Along + length) * 0.5f) return;
            foreach (var line in StopLines)
            {
                float to = (line.S - v.Front) * d;
                if (to > -12f && to < pastM + 8f) return;
            }
            float obstacleEnd = pastM - 8f - length * 0.5f;
            foreach (var o in _vehicles)
            {
                if (o == v) continue;
                float ahead = (o.S - v.S) * d;
                if (o.Direction != d && ahead > -12f && ahead < pastM + OvertakeClearM) return;
                if (o.Direction == d && o.Overtaking && Math.Abs(ahead) < pastM) return;
                if (Overlaps(other, width, o.X, o.Spec.Width) && ahead > -12f && ahead < pastM) return;
                // somewhere to come back to
                if (o.Direction == d && !o.Crashed && ahead > obstacleEnd && ahead < pastM + 4f) return;
            }
            v.Overtaking = true;
        }

        // ---- contact ---------------------------------------------------------------------------------------------------

        // Separating axes between a vehicle (square to the route) and the bus at its own heading, in the route's plane
        // (s along, x to the right). The result is the shallowest overlap, negative when they are apart, and its axis
        // pointing from the bus to the vehicle.
        static float Overlap(Vehicle v, in TrafficBus bus, out float axisS, out float axisX)
        {
            float cos = (float)Math.Cos(bus.Yaw), sin = (float)Math.Sin(bus.Yaw);
            float ds = v.S - bus.S, dx = v.X - bus.X;
            float least = float.MaxValue, bestS = 1f, bestX = 0f;
            void Axis(float s, float x, in TrafficBus b)
            {
                float mine = Math.Abs(s) * v.Spec.Length * 0.5f + Math.Abs(x) * v.Spec.Width * 0.5f;
                float theirs = Math.Abs(s * cos + x * sin) * b.Length * 0.5f + Math.Abs(x * cos - s * sin) * b.Width * 0.5f;
                float apart = ds * s + dx * x;
                float overlap = mine + theirs - Math.Abs(apart);
                if (overlap >= least) return;
                least = overlap;
                float way = apart < 0f ? -1f : 1f;
                bestS = s * way; bestX = x * way;
            }
            Axis(1f, 0f, bus); Axis(0f, 1f, bus); Axis(cos, sin, bus); Axis(-sin, cos, bus);
            axisS = bestS; axisX = bestX;
            return least;
        }

        void Contacts(in TrafficBus bus)
        {
            float cos = (float)Math.Cos(bus.Yaw), sin = (float)Math.Sin(bus.Yaw);
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var v = _vehicles[i];
                float overlap = Overlap(v, bus, out float axisS, out float axisX);
                if (overlap <= 0f)
                {
                    if (overlap < -TouchGapM) _touching.Remove(v.Id);
                    continue;
                }
                bool news = _touching.Add(v.Id);
                if (news)
                {
                    // the side with the shallower overlap, in the bus's own frame, is the one that was hit
                    float ds = v.S - bus.S, dx = v.X - bus.X;
                    float ahead = ds * cos + dx * sin, right = dx * cos - ds * sin;
                    float long_ = bus.Length * 0.5f + (Math.Abs(cos) * v.Spec.Length + Math.Abs(sin) * v.Spec.Width) * 0.5f;
                    float wide = bus.Width * 0.5f + (Math.Abs(sin) * v.Spec.Length + Math.Abs(cos) * v.Spec.Width) * 0.5f;
                    bool endOn = long_ - Math.Abs(ahead) < wide - Math.Abs(right);
                    var zone = endOn ? (ahead > 0f ? BusZone.Front : BusZone.Rear) : (right > 0f ? BusZone.Right : BusZone.Left);
                    float along = bus.Speed - v.Speed * v.Direction;
                    float closing = Math.Max(Math.Abs(along * axisS + _drift * axisX), 0.3f * Math.Abs(along));
                    _collisions.Add(new BusContact { VehicleId = v.Id, Kind = v.Kind, Zone = zone, ClosingSpeed = closing });
                    v.Crashed = true;
                    v.Overtaking = false;
                    v.Speed = 0f;
                }
                // the bus shoves a wreck aside rather than passing through it
                if (v.Crashed) { v.S += axisS * overlap; v.X += axisX * overlap; }
            }
        }

        // ---- coming and going -------------------------------------------------------------------------------------------

        void Populate(in TrafficBus bus)
        {
            float from = Math.Max(-60f, bus.S - BehindM), to = Math.Min(_routeLength + 60f, bus.S + AheadM);
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                var v = _vehicles[i];
                bool gone = v.S < from - 20f || v.S > to + 20f;
                if (v.Crashed && v.CrashedSeconds > CrashStaysSeconds && Math.Abs(v.S - bus.S) > 20f) gone = true;
                if (v.Crashed && v.CrashedSeconds > WreckGoneSeconds && !_touching.Contains(v.Id)) gone = true;
                // a jam that nothing will undo is cleared where it is far enough off
                if (!v.Crashed && v.WaitedSeconds > StuckGoneSeconds && Math.Abs(v.S - bus.S) > StuckFarM) gone = true;
                // nobody at the wheel: nothing may stand or creep in front of the automatic drive once it moves
                if (!bus.CanAvoid && bus.Speed > 0.3f && v.Direction > 0 && v.S > bus.S && v.S - bus.S < 60f) gone = true;
                if (gone) { _touching.Remove(v.Id); _vehicles.RemoveAt(i); }
            }

            int want = (int)Math.Round(Densities.PerKm(Density) * (to - from) / 1000f);
            foreach (int direction in new[] { 1, -1 })
            {
                int have = 0;
                foreach (var v in _vehicles) if (v.Direction == direction) have++;
                if (!Spawning) return;
            if (!_filled)
                {
                    for (int i = 0; i < want; i++)
                        TrySpawn(direction, from + (to - from) * (i + (float)_random.NextDouble() * 0.8f) / want, bus);
                }
                else if (have < want && _random.NextDouble() < 0.08)
                {
                    // only at the far ends, out of sight
                    float s = direction < 0 || (bus.CanAvoid && _random.NextDouble() < 0.5) ? to : from;
                    TrySpawn(direction, s, bus);
                }
            }
            _filled = true;
        }

        void TrySpawn(int direction, float s, in TrafficBus bus)
        {
            var kind = Densities.Pick(_random, Density);
            var spec = VehicleSpec.Of(kind);
            float reach = (spec.Length + bus.Along) * 0.5f;
            bool inBusLane = Overlaps(direction * LaneX, spec.Width, bus.X, bus.Across);
            if (Math.Abs(s - bus.S) < reach + (inBusLane ? ClearOfBusM : 8f)) return;
            if (direction > 0 && !bus.CanAvoid && s > bus.S) return;
            float speed = spec.TopSpeed * 0.7f;
            foreach (var o in _vehicles)
            {
                if (!Overlaps(direction * LaneX, spec.Width, o.X, o.Spec.Width)) continue;
                float gap = Math.Abs(o.S - s) - (o.Spec.Length + spec.Length) * 0.5f;
                if (gap < 8f + speed * 1.2f) return;
            }
            foreach (var block in Blocks)
                if (block.Direction == direction && s > block.From - 30f && s < block.To + 30f) return;
            Add(kind, direction, s, speed);
        }
    }
}
