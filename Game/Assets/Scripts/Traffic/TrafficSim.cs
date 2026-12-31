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

        readonly List<Vehicle> _vehicles = new List<Vehicle>();
        readonly Random _random;
        readonly float _routeLength;
        readonly List<BusContact> _collisions = new List<BusContact>();
        readonly HashSet<int> _touching = new HashSet<int>();
        int _nextId;
        bool _filled;
        float _carry, _busStoppedSeconds;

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
            _carry += Math.Min(seconds, 0.5f);
            while (_carry >= StepSeconds)
            {
                _carry -= StepSeconds;
                Tick(StepSeconds, bus);
            }
        }

        void Tick(float dt, in TrafficBus bus)
        {
            Seconds += dt;
            _busStoppedSeconds = bus.Speed < 0.3f ? _busStoppedSeconds + dt : 0f;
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

            if (InPath(bus.X, bus.Width) && (bus.S - v.S) * d > 0f)
            {
                float gap = (bus.S - v.S) * d - (bus.Length + v.Spec.Length) * 0.5f;
                // pulling out to pass: creep up closer than one would queue, so as to move forward while turning
                if (v.Overtaking && Overlaps(v.X, v.Spec.Width, bus.X, bus.Width)) gap += 1.4f;
                a = Math.Min(a, Idm(v, free, gap, bus.Speed * d));
            }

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

        // ---- overtaking a standing bus or a blocked lane --------------------------------------------------------------

        void Overtake(Vehicle v, in TrafficBus bus, float dt)
        {
            int d = v.Direction;
            if (v.Overtaking)
            {
                foreach (var block in Blocks)
                    if (block.Direction == d && (d > 0 ? v.Rear < block.To + 4f : v.Rear > block.From - 4f)
                        && (d > 0 ? v.S > block.From - 40f : v.S < block.To + 40f))
                        return;
                if (d > 0)
                {
                    float past = v.Rear - (bus.S + bus.Length * 0.5f);
                    float short_ = bus.S - bus.Length * 0.5f - v.Front;
                    bool beside = past <= 4f && short_ <= 1f;
                    // still pulling out behind it; if the bus drives off first, fall back in behind it
                    bool pullingOut = short_ > 1f && short_ < 20f && bus.Speed <= 1f;
                    if (beside || pullingOut) return;
                }
                v.Overtaking = false;
                return;
            }
            if (v.Speed > 1f || v.WaitedSeconds < OvertakeAfterSeconds) return;

            float pastM = 0f;
            float toBus = (bus.S - bus.Length * 0.5f - v.Front) * d;
            if (d > 0 && _busStoppedSeconds >= OvertakeAfterSeconds && Overlaps(v.X, v.Spec.Width, bus.X, bus.Width)
                && toBus >= 1.5f && toBus < 15f)
                pastM = toBus + bus.Length + v.Spec.Length + 8f;
            foreach (var block in Blocks)
            {
                if (block.Direction != d) continue;
                float to = ((d > 0 ? block.From : block.To) - v.Front) * d;
                if (to >= -0.5f && to < 15f) pastM = Math.Max(pastM, to + (block.To - block.From) + v.Spec.Length + 8f);
            }
            if (pastM <= 0f) return;

            // not across a junction, and only with the other lane empty for long enough
            foreach (var line in StopLines)
            {
                float to = (line.S - v.Front) * d;
                if (to > -12f && to < pastM + 8f) return;
            }
            foreach (var o in _vehicles)
            {
                if (o == v) continue;
                float ahead = (o.S - v.S) * d;
                if (o.Direction != d && ahead > -12f && ahead < pastM + OvertakeClearM) return;
                if (o.Direction == d && o.Overtaking && Math.Abs(ahead) < pastM) return;
                // somewhere to come back to
                if (o.Direction == d && ahead > 0f && ahead < pastM + 4f && ahead > toBus + bus.Length) return;
            }
            v.Overtaking = true;
        }

        // ---- contact ---------------------------------------------------------------------------------------------------

        void Contacts(in TrafficBus bus)
        {
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var v = _vehicles[i];
                float dx = v.X - bus.X, ds = v.S - bus.S;
                float wide = (v.Spec.Width + bus.Width) * 0.5f, long_ = (v.Spec.Length + bus.Length) * 0.5f;
                if (Math.Abs(dx) >= wide || Math.Abs(ds) >= long_) { _touching.Remove(v.Id); continue; }
                if (!_touching.Add(v.Id)) continue;
                // the side with the shallower overlap is the one that was hit
                bool endOn = long_ - Math.Abs(ds) < wide - Math.Abs(dx);
                var zone = endOn ? (ds > 0f ? BusZone.Front : BusZone.Rear) : (dx > 0f ? BusZone.Right : BusZone.Left);
                float closing = endOn ? Math.Abs(bus.Speed - v.Speed * v.Direction) : 0.3f * Math.Abs(bus.Speed - v.Speed * v.Direction);
                _collisions.Add(new BusContact { VehicleId = v.Id, Kind = v.Kind, Zone = zone, ClosingSpeed = closing });
                v.Crashed = true;
                v.Overtaking = false;
                v.Speed = 0f;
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
                // nobody at the wheel: nothing may stand or creep in front of the automatic drive
                if (!bus.CanAvoid && v.Direction > 0 && v.S > bus.S && v.S - bus.S < 60f) gone = true;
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
            float reach = (spec.Length + bus.Length) * 0.5f;
            if (direction > 0 && Math.Abs(s - bus.S) < ClearOfBusM + reach) return;
            if (direction < 0 && Math.Abs(s - bus.S) < reach + 8f) return;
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
