using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The vehicles near the bus, on one two-lane street or on a <see cref="TrafficNet"/> (the other half of this class).
    /// Right-hand traffic: on a single street the bus's lane is x = +LaneX, the oncoming one x = -LaneX. Following is the Intelligent Driver Model; the bus, red lights and blocked lanes are things to stop
    /// behind. Engine-free and repeatable from its seed. All figures are modelled.
    /// </summary>
    public sealed partial class TrafficSim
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
        int _ticks;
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
            foreach (var v in _vehicles)
            {
                if (v.Crashed) continue;
                if (Net == null) { v.S += v.Direction * v.Speed * roll; continue; }
                v.PosX += (float)Math.Sin(v.Heading) * v.Speed * roll; v.PosZ += (float)Math.Cos(v.Heading) * v.Speed * roll;
            }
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
            if (Net != null) { WatchRoads(seconds, bus); return; }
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
            _ticks++;
            _busStoppedSeconds = Math.Abs(bus.Speed) < 0.3f ? _busStoppedSeconds + dt : 0f;
            if (Net == null) Populate(bus);
            else { PopulateRoads(bus); Junctions(bus); }

            foreach (var v in _vehicles)
            {
                if (v.Crashed) { v.Accel = 0f; continue; }
                // far from the bus a driver only looks every fourth tick
                if (Net != null && (_ticks + v.Id) % 4 != 0 && Apart(v, bus) > NearM) continue;
                Perceive(v, bus);
                Overtake(v);
                v.Accel = Accelerate(v);
            }
            foreach (var v in _vehicles)
            {
                var was = new Held(v);
                if (v.Crashed) { v.Speed = 0f; v.CrashedSeconds += dt; }
                else
                {
                    float speed = Math.Max(0f, v.Speed + v.Accel * dt);
                    float move = (v.Speed + speed) * 0.5f * dt;
                    v.Speed = speed;
                    v.S += v.Direction * move;
                    float want = (v.Overtaking ? -v.Direction : v.Direction) * LaneOf(v);
                    float side = MoveOverMps * dt * Math.Min(1f, speed / 2f + 0.25f);
                    v.X += Math.Max(-side, Math.Min(side, want - v.X));
                    v.WaitedSeconds = speed < 0.3f ? v.WaitedSeconds + dt : 0f;
                }
                if (Net == null) continue;
                Advance(v);
                // Permission to cross is given junction by junction, and a crossroads can be several junctions a few metres
                // apart. So nobody moves into another vehicle: it stays where it was and tries again.
                if (!v.Crashed && MovedInto(v, was)) { was.PutBack(v); v.Speed = 0f; v.WaitedSeconds += dt; }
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

        // Everything a driver goes by, in the vehicle's own frame: metres ahead of its middle, and across as its own X.
        struct Seen
        {
            public Vehicle O;
            public float Ahead, X, Speed, Along, Across, SoonX, SoonAhead;
            public bool SameWay, Oncoming;
        }

        readonly List<Seen> _seen = new List<Seen>();
        /// <summary>Gaps to places it has to stand short of: signals and junctions.</summary>
        readonly List<float> _walls = new List<float>();
        Seen _bus;

        float LaneOf(Vehicle v) => Net == null || v.Arc < 0 ? LaneX : Net.Arcs[v.Arc].Lane;

        bool Applies(in LaneBlock block, Vehicle v) => Net == null ? block.Direction == v.Direction : block.Arc == v.Arc;

        void Perceive(Vehicle v, in TrafficBus bus)
        {
            _seen.Clear(); _walls.Clear();
            if (Net != null) { PerceiveRoads(v, bus); return; }
            int d = v.Direction;
            foreach (var o in _vehicles)
            {
                if (o == v) continue;
                _seen.Add(new Seen
                {
                    O = o, Ahead = (o.S - v.S) * d, X = o.X, SoonX = o.X, Speed = o.Speed * o.Direction * d,
                    Along = o.Spec.Length, Across = o.Spec.Width, SameWay = o.Direction == d, Oncoming = o.Direction != d
                });
            }
            float ahead = (bus.S - v.S) * d;
            float soon = bus.X + Math.Max(-2f * LaneX, Math.Min(2f * LaneX, _drift * AnticipateSeconds));
            _bus = new Seen { Ahead = ahead, SoonAhead = ahead, X = bus.X, SoonX = soon, Speed = bus.Speed * d, Along = bus.Along, Across = bus.Across };
            foreach (var line in StopLines)
            {
                if (line.Direction != d) continue;
                float gap = (line.S - v.Front) * d;
                if (gap < -0.5f) continue;                                  // already over it
                if (MustStop(v, LightAt(line), gap)) _walls.Add(gap + StandstillGapM - 0.6f);
            }
        }

        // amber: only stop if it can be done comfortably
        static bool MustStop(Vehicle v, SignalColour light, float gap) =>
            light == SignalColour.Red
            || light == SignalColour.Amber && v.Speed * v.Speed / (2f * Math.Max(0.5f, gap)) <= v.Spec.ComfortBrake * 1.2f;

        float Accelerate(Vehicle v)
        {
            float top = TopOf(v);
            float share = v.Speed / top;
            float free = v.Spec.Accel * (1f - share * share * share * share);
            float a = Math.Max(free, -v.Spec.ComfortBrake);
            free = a;
            int d = v.Direction;
            // while moving over, both the lane it leaves and the one it goes to count
            float want = (v.Overtaking ? -d : d) * LaneOf(v);

            bool InPath(float x, float width) => Overlaps(v.X, v.Spec.Width, x, width) || Overlaps(want, v.Spec.Width, x, width);

            foreach (var o in _seen)
            {
                if (o.Ahead <= 0f || !InPath(o.X, o.Across)) continue;
                float gap = o.Ahead - (o.Along + v.Spec.Length) * 0.5f;
                a = Math.Min(a, Idm(v, free, gap, o.Speed));
            }

            bool now = InPath(_bus.X, _bus.Across) && _bus.Ahead > 0f;
            if (now || InPath(_bus.SoonX, _bus.Across) && _bus.SoonAhead > 0f)
            {
                float ahead = now ? _bus.Ahead : _bus.SoonAhead;
                float gap = ahead - (_bus.Along + v.Spec.Length) * 0.5f;
                // pulling out to pass: creep up closer than one would queue, so as to move forward while turning
                if (v.Overtaking && Overlaps(v.X, v.Spec.Width, _bus.X, _bus.Across)) gap += 1.4f;
                a = Math.Min(a, Idm(v, free, gap, _bus.Speed));
            }
            // the bus drives off beside a car that is passing it and has the legs of it: drop back rather than race it
            if (v.Overtaking && _bus.Speed > 2f && _bus.Speed > v.Speed - 0.5f && _bus.Ahead > 0f
                && _bus.Ahead < (_bus.Along + v.Spec.Length) * 0.5f + 1f)
                a = Math.Min(a, -v.Spec.ComfortBrake);

            foreach (float gap in _walls) a = Math.Min(a, Idm(v, free, gap, 0f));

            foreach (var block in Blocks)
            {
                if (!Applies(block, v)) continue;
                float near = v.Direction > 0 ? block.From : block.To;
                float gap = (near - v.Front) * d;
                if (gap < -0.5f || Math.Abs(v.X - d * LaneOf(v)) > 1.5f) continue;
                a = Math.Min(a, Idm(v, free, gap, 0f));
            }
            if (Net != null) a = Math.Min(a, SlowForTurn(v));
            return Math.Max(-HardBrake, a);
        }

        // ---- overtaking a standing bus, a wreck or a blocked lane ------------------------------------------------------

        void Overtake(Vehicle v)
        {
            int d = v.Direction;
            float length = v.Spec.Length, width = v.Spec.Width, lane = LaneOf(v);
            float toBus = _bus.Ahead - (_bus.Along + length) * 0.5f;                // bumper to bumper, behind it
            if (v.Overtaking)
            {
                foreach (var block in Blocks)
                    if (Applies(block, v) && (d > 0 ? v.Rear < block.To + 4f : v.Rear > block.From - 4f)
                        && (d > 0 ? v.S > block.From - 40f : v.S < block.To + 40f))
                        return;
                foreach (var o in _seen)
                {
                    if (!o.O.Crashed || !Overlaps(d * lane, width, o.X, o.Across)) continue;
                    float reach = (o.Along + length) * 0.5f;
                    if (o.Ahead > -reach - 4f && o.Ahead < reach + 15f) return;
                }
                if (Overlaps(d * lane, width, _bus.X, _bus.Across))
                {
                    float past = -_bus.Ahead - (_bus.Along + length) * 0.5f;
                    bool beside = past <= 4f && toBus <= 1f;
                    // still pulling out behind it; if the bus drives off first, fall back in behind it
                    bool pullingOut = toBus > 1f && toBus < 20f && Math.Abs(_bus.Speed) <= 1f;
                    if (beside || pullingOut) return;
                }
                v.Overtaking = false;
                return;
            }
            if (v.Speed > 1f || v.WaitedSeconds < OvertakeAfterSeconds) return;

            // how far it must go on the other side to be past what stands in front
            float pastM = 0f;
            if (_busStoppedSeconds >= OvertakeAfterSeconds && Overlaps(v.X, width, _bus.X, _bus.Across) && toBus >= 1.5f && toBus < 15f)
                pastM = toBus + _bus.Along + length + 8f;
            foreach (var block in Blocks)
            {
                if (!Applies(block, v)) continue;
                float to = ((d > 0 ? block.From : block.To) - v.Front) * d;
                if (to >= -0.5f && to < 15f) pastM = Math.Max(pastM, to + (block.To - block.From) + length + 8f);
            }
            foreach (var o in _seen)
            {
                if (!o.O.Crashed || !Overlaps(v.X, width, o.X, o.Across)) continue;
                float to = o.Ahead - (o.Along + length) * 0.5f;
                if (to >= -0.5f && to < 15f) pastM = Math.Max(pastM, to + o.Along + length + 8f);
            }
            if (pastM <= 0f) return;

            // not where the bus stands across the other lane too, not across a junction, and only with that lane empty
            float other = -d * lane;
            if (Overlaps(other, width, _bus.X, _bus.Across) && toBus < pastM && _bus.Ahead > -(_bus.Along + length) * 0.5f) return;
            if (Net != null && v.S + pastM > Net.Arcs[v.Arc].Length + 2f) return;
            foreach (var line in StopLines)
            {
                float to = (line.S - v.Front) * d;
                if (to > -12f && to < pastM + 8f) return;
            }
            float obstacleEnd = pastM - 8f - length * 0.5f;
            foreach (var o in _seen)
            {
                if (o.Oncoming && o.Ahead > -12f && o.Ahead < pastM + OvertakeClearM) return;
                if (o.SameWay && o.O.Overtaking && Math.Abs(o.Ahead) < pastM) return;
                if (Overlaps(other, width, o.X, o.Across) && o.Ahead > -12f && o.Ahead < pastM) return;
                // somewhere to come back to
                if (o.SameWay && !o.O.Crashed && o.Ahead > obstacleEnd && o.Ahead < pastM + 4f) return;
            }
            v.Overtaking = true;
        }

        // ---- contact ---------------------------------------------------------------------------------------------------

        // Separating axes between a vehicle (square to the route) and the bus at its own heading, in the route's plane
        // (s along, x to the right). The result is the shallowest overlap, negative when they are apart, and its axis
        // pointing from the bus to the vehicle.
        static float Overlap(Vehicle v, float ds, float dx, float yaw, float busLength, float busWidth, out float axisS, out float axisX)
        {
            float cos = (float)Math.Cos(yaw), sin = (float)Math.Sin(yaw);
            float least = float.MaxValue, bestS = 1f, bestX = 0f;
            void Axis(float s, float x)
            {
                float mine = Math.Abs(s) * v.Spec.Length * 0.5f + Math.Abs(x) * v.Spec.Width * 0.5f;
                float theirs = Math.Abs(s * cos + x * sin) * busLength * 0.5f + Math.Abs(x * cos - s * sin) * busWidth * 0.5f;
                float apart = ds * s + dx * x;
                float overlap = mine + theirs - Math.Abs(apart);
                if (overlap >= least) return;
                least = overlap;
                float way = apart < 0f ? -1f : 1f;
                bestS = s * way; bestX = x * way;
            }
            Axis(1f, 0f); Axis(0f, 1f); Axis(cos, sin); Axis(-sin, cos);
            axisS = bestS; axisX = bestX;
            return least;
        }

        void Contacts(in TrafficBus bus)
        {
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var v = _vehicles[i];
                // the vehicle from the bus, and the bus's heading, both in the vehicle's frame
                float ds = v.S - bus.S, dx = v.X - bus.X, yaw = bus.Yaw, along = bus.Speed - v.Speed * v.Direction, across = _drift;
                if (Net != null)
                {
                    float fs = (float)Math.Sin(v.Heading), fc = (float)Math.Cos(v.Heading), rx = v.PosX - bus.PosX, rz = v.PosZ - bus.PosZ;
                    ds = rx * fs + rz * fc; dx = rx * fc - rz * fs; yaw = bus.Heading - v.Heading;
                    along = bus.Speed * (float)Math.Cos(yaw) - v.Speed; across = bus.Speed * (float)Math.Sin(yaw);
                }
                float cos = (float)Math.Cos(yaw), sin = (float)Math.Sin(yaw);
                float overlap = Overlap(v, ds, dx, yaw, bus.Length, bus.Width, out float axisS, out float axisX);
                if (overlap <= 0f)
                {
                    if (overlap < -TouchGapM) _touching.Remove(v.Id);
                    continue;
                }
                bool news = _touching.Add(v.Id);
                if (news)
                {
                    // the side with the shallower overlap, in the bus's own frame, is the one that was hit
                    float ahead = ds * cos + dx * sin, right = dx * cos - ds * sin;
                    float long_ = bus.Length * 0.5f + (Math.Abs(cos) * v.Spec.Length + Math.Abs(sin) * v.Spec.Width) * 0.5f;
                    float wide = bus.Width * 0.5f + (Math.Abs(sin) * v.Spec.Length + Math.Abs(cos) * v.Spec.Width) * 0.5f;
                    bool endOn = long_ - Math.Abs(ahead) < wide - Math.Abs(right);
                    var zone = endOn ? (ahead > 0f ? BusZone.Front : BusZone.Rear) : (right > 0f ? BusZone.Right : BusZone.Left);
                    float closing = Math.Max(Math.Abs(along * axisS + across * axisX), 0.3f * Math.Abs(along));
                    _collisions.Add(new BusContact { VehicleId = v.Id, Kind = v.Kind, Zone = zone, ClosingSpeed = closing });
                    v.Crashed = true;
                    v.Overtaking = false;
                    v.Speed = 0f;
                }
                // the bus shoves a wreck aside rather than passing through it
                if (v.Crashed) { v.S += axisS * overlap; v.X += axisX * overlap; if (Net != null) Place(v); }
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

        // where a vehicle was before this tick
        readonly struct Held
        {
            readonly float _s, _x, _posX, _posZ, _heading; readonly int _arc, _next, _turn; readonly bool _overtaking;
            public Held(Vehicle v)
            {
                _s = v.S; _x = v.X; _posX = v.PosX; _posZ = v.PosZ; _heading = v.Heading;
                _arc = v.Arc; _next = v.Next; _turn = v.Turn; _overtaking = v.Overtaking;
            }
            public void PutBack(Vehicle v)
            {
                v.S = _s; v.X = _x; v.PosX = _posX; v.PosZ = _posZ; v.Heading = _heading;
                v.Arc = _arc; v.Next = _next; v.Turn = _turn; v.Overtaking = _overtaking;
            }
            public bool Overlaps(Vehicle v, Vehicle other)
            {
                float x = v.PosX, z = v.PosZ, heading = v.Heading;
                v.PosX = _posX; v.PosZ = _posZ; v.Heading = _heading;
                bool did = TrafficSim.Overlapping(v, other, 0f);
                v.PosX = x; v.PosZ = z; v.Heading = heading;
                return did;
            }
        }

        // into somebody it was not already in (two that are must be free to draw apart)
        bool MovedInto(Vehicle v, in Held was)
        {
            foreach (var o in _vehicles)
            {
                if (o == v || TrafficNet.Distance(v.PosX, v.PosZ, o.PosX, o.PosZ) > (v.Spec.Length + o.Spec.Length) * 0.5f + 2f) continue;
                if (Overlapping(v, o, 0f) && !was.Overlaps(v, o)) return true;
            }
            return false;
        }
    }
}
