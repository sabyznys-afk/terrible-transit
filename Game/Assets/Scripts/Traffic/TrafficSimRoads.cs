using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The same traffic on a <see cref="TrafficNet"/>: a way chosen at every junction, what lies along that way as the driver's
    /// view, signals, priority and merging at junctions, closures, and vehicles coming and going out of sight around the bus.
    /// Only the side that simulates (the host) runs this; a client draws what it hears.
    /// </summary>
    public sealed partial class TrafficSim
    {
        public const int MaxLive = 48;
        const float RadiusM = 230f, GoneM = 280f, NearM = 150f, UnseenM = 150f, UnseenBehindM = 90f, SideStreetMps = 0.75f, TurnMps = 5.5f;

        public TrafficNet Net { get; }
        /// <summary>Arcs nobody chooses to turn into; see <see cref="Close"/>.</summary>
        readonly HashSet<int> _closed = new HashSet<int>();
        readonly List<(float x, float z, float d)> _path = new List<(float, float, float)>();
        readonly List<Vehicle> _requests = new List<Vehicle>();
        readonly List<(int arc, float upTo)> _near = new List<(int, float)>();
        float _laneM, _nearAt = float.NegativeInfinity;

        public TrafficSim(TrafficNet net, int seed)
        {
            Net = net;
            _random = new Random(seed);
        }

        /// <summary>A road closure or its end, both ways: drivers not yet let into the junction choose another street.</summary>
        public void Close(int arc, bool closed = true)
        {
            if (closed) { _closed.Add(arc); _closed.Add(TrafficNet.Twin(arc)); }
            else { _closed.Remove(arc); _closed.Remove(TrafficNet.Twin(arc)); }
        }

        /// <summary>Puts a vehicle on an arc; without <paramref name="next"/> it chooses its own way.</summary>
        public Vehicle AddOn(VehicleKind kind, int arc, float s, float speed = 0f, int next = -1)
        {
            var v = Add(kind, 1, s, speed);
            v.Arc = arc; v.X = Net.Arcs[arc].Lane;
            Take(v, next);
            Place(v);
            return v;
        }

        void Take(Vehicle v, int next)
        {
            v.Next = next >= 0 ? next : Choose(v.Arc);
            v.Turn = Net.Way(v.Arc, v.Next).Turn;
        }

        // straight on more often than not, the bigger street more often than the smaller; back only from a dead end
        int Choose(int arc)
        {
            var a = Net.Arcs[arc];
            var outs = Net.Nodes[a.To].Out;
            int total = 0;
            foreach (int o in outs) total += Weight(arc, o);
            if (total == 0) return TrafficNet.Twin(arc);
            int roll = _random.Next(total);
            foreach (int o in outs)
                if ((roll -= Weight(arc, o)) < 0) return o;
            return TrafficNet.Twin(arc);
        }

        int Weight(int arc, int into) =>
            into == TrafficNet.Twin(arc) || _closed.Contains(into) ? 0 : (Net.Way(arc, into).Turn == 0 ? 3 : 1) * (1 + Net.Arcs[into].Rank);

        float TopOf(Vehicle v) =>
            v.Spec.TopSpeed * v.Keenness * (Net != null && v.Arc >= 0 && Net.Arcs[v.Arc].Rank == 0 ? SideStreetMps : 1f);

        // on into the next street once it is through the junction
        void Advance(Vehicle v)
        {
            if (v.Arc < 0) return;
            float past = v.S - Net.Arcs[v.Arc].Length;
            if (past > 0f)
            {
                float through = Net.Way(v.Arc, v.Next).Length;
                if (past > through)
                {
                    v.X += Net.Arcs[v.Next].Lane - Net.Arcs[v.Arc].Lane;
                    v.Arc = v.Next; v.S = past - through; v.Overtaking = false;
                    Take(v, -1);
                }
            }
            Place(v);
        }

        void Place(Vehicle v)
        {
            if (v.Arc < 0) return;
            var a = Net.Arcs[v.Arc];
            v.Indicator = v.S > a.Length - 30f ? v.Turn : 0;
            if (v.S <= a.Length) Net.Sample(v.Arc, v.S, v.X, out v.PosX, out v.PosZ, out v.Heading);
            else TrafficNet.Sample(Net.Way(v.Arc, v.Next), v.S - a.Length, v.X - a.Lane, out v.PosX, out v.PosZ, out v.Heading);
        }

        static float Apart(Vehicle v, in TrafficBus bus) => TrafficNet.Distance(v.PosX, v.PosZ, bus.PosX, bus.PosZ);

        public SignalColour LightFor(int arc)
        {
            var a = Net.Arcs[arc];
            if (!Net.Nodes[a.To].Signal) return SignalColour.Green;
            return a.Group == 0 ? SignalPlan.At(a.To, Seconds) : SignalPlan.Cross(a.To, Seconds);
        }

        // ---- what a driver sees ----------------------------------------------------------------------------------------

        void PerceiveRoads(Vehicle v, in TrafficBus bus)
        {
            var a = Net.Arcs[v.Arc];
            float horizon = Math.Min(80f, v.Speed * v.Speed / (2f * v.Spec.ComfortBrake) + 35f);
            BuildPath(v, horizon);

            foreach (var o in _vehicles)
            {
                if (o == v || TrafficNet.Distance(v.PosX, v.PosZ, o.PosX, o.PosZ) > horizon + 20f) continue;
                if (!OnPath(o.PosX, o.PosZ, a.Lane, out float ahead, out float x, out float heading)) continue;
                float cos = (float)Math.Cos(o.Heading - heading), sin = (float)Math.Abs(Math.Sin(o.Heading - heading));
                _seen.Add(new Seen
                {
                    O = o, Ahead = ahead, X = x, SoonX = x, Speed = o.Speed * cos,
                    Along = Math.Abs(cos) * o.Spec.Length + sin * o.Spec.Width, Across = sin * o.Spec.Length + Math.Abs(cos) * o.Spec.Width,
                    SameWay = cos > 0.5f, Oncoming = cos < -0.5f && Math.Abs(x + a.Lane) < 2.5f
                });
            }
            // overtaking needs the oncoming lane much further than anyone queues
            if (v.WaitedSeconds >= OvertakeAfterSeconds || v.Overtaking)
                foreach (var o in _vehicles)
                {
                    if (o.Arc != TrafficNet.Twin(v.Arc)) continue;
                    float ahead = a.Length - o.S - v.S;
                    _seen.Add(new Seen
                    {
                        O = o, Ahead = ahead, X = -o.X, SoonX = -o.X, Speed = -o.Speed,
                        Along = o.Spec.Length, Across = o.Spec.Width, Oncoming = true
                    });
                }

            _bus = new Seen { X = -100f, SoonX = -100f, Ahead = -1000f };
            float bs = (float)Math.Sin(bus.Heading) * bus.Speed, bc = (float)Math.Cos(bus.Heading) * bus.Speed;
            bool here = OnPath(bus.PosX, bus.PosZ, a.Lane, out float busAhead, out float busX, out float at);
            bool soon = OnPath(bus.PosX + bs * AnticipateSeconds, bus.PosZ + bc * AnticipateSeconds, a.Lane, out float soonAhead, out float soonX, out float soonAt);
            if (here || soon)
            {
                float turn = bus.Heading - (here ? at : soonAt);
                float cos = (float)Math.Cos(turn), sin = (float)Math.Abs(Math.Sin(turn));
                _bus.Along = Math.Abs(cos) * bus.Length + sin * bus.Width;
                _bus.Across = sin * bus.Length + Math.Abs(cos) * bus.Width;
                _bus.Speed = bus.Speed * cos;
                if (here) { _bus.Ahead = busAhead; _bus.X = busX; }
                if (soon) { _bus.SoonAhead = soonAhead; _bus.SoonX = soonX; }
            }

            // the stop line at the end of the street, until it has been let in
            float gap = a.Length - v.Front;
            if (v.S <= a.Length && gap >= -0.5f && Controlled(a.To) && !(v.GrantNode == a.To && v.GrantIn == v.Arc))
                _walls.Add(gap + StandstillGapM - 0.6f);
        }

        bool Controlled(int node) => Net.Nodes[node].Signal || Net.Nodes[node].Out.Count >= 3;

        // the lane it will drive: what is left of this street, the way through the junction, and on into the next
        void BuildPath(Vehicle v, float horizon)
        {
            _path.Clear();
            var a = Net.Arcs[v.Arc];
            AddArc(v.Arc, -v.S, horizon);
            if (a.Length - v.S > horizon) return;
            var way = Net.Way(v.Arc, v.Next);
            float from = a.Length - v.S;
            for (int i = 1; i < way.At.Length; i++) _path.Add((way.X[i], way.Z[i], from + way.At[i]));
            from += way.Length;
            if (from < horizon) AddArc(v.Next, from, horizon);
        }

        void AddArc(int arc, float from, float horizon)
        {
            var a = Net.Arcs[arc];
            for (int i = 0; i < a.At.Length; i++)
            {
                if (_path.Count > 0 && i == 0) continue;
                float d = from + a.At[i];
                bool last = d > horizon;
                Net.Sample(arc, last ? horizon - from : a.At[i], a.Lane, out float x, out float z, out _);
                _path.Add((x, z, last ? horizon : d));
                if (last) return;
            }
        }

        // where a place is along and across that lane; false when it is nowhere near it
        bool OnPath(float px, float pz, float lane, out float ahead, out float across, out float heading)
        {
            float best = float.MaxValue;
            ahead = 0f; across = 0f; heading = 0f;
            bool found = false;
            for (int i = 0; i + 1 < _path.Count; i++)
            {
                var p = _path[i]; var q = _path[i + 1];
                float dx = q.x - p.x, dz = q.z - p.z, length = (float)Math.Sqrt(dx * dx + dz * dz);
                if (length < 0.01f) continue;
                dx /= length; dz /= length;
                float along = (px - p.x) * dx + (pz - p.z) * dz, right = (px - p.x) * dz - (pz - p.z) * dx;
                // what is behind counts on the first piece, what is beyond the end of the last does not
                if (i + 2 == _path.Count && along > length + 1f) continue;
                float t = Math.Min(length, i == 0 ? along : Math.Max(0f, along));
                float over = along - t, off = over * over + right * right;
                if (off >= best) continue;
                best = off;
                found = off < 90f;
                ahead = p.d + t * (q.d - p.d) / length;
                across = lane + right;
                heading = (float)Math.Atan2(dx, dz);
            }
            return found;
        }

        float SlowForTurn(Vehicle v)
        {
            if (v.Turn == 0 || v.Speed <= TurnMps) return float.MaxValue;
            float d = Net.Arcs[v.Arc].Length - v.Front;
            float needed = (v.Speed * v.Speed - TurnMps * TurnMps) / (2f * Math.Max(2f, d));
            return d < 0f || needed < v.Spec.ComfortBrake * 0.7f ? (d < 0f ? 0f : float.MaxValue) : -needed;
        }

        // ---- junctions ---------------------------------------------------------------------------------------------------

        void Junctions(in TrafficBus bus)
        {
            _requests.Clear();
            foreach (var v in _vehicles)
            {
                if (v.Crashed) v.GrantNode = -1;                            // a wreck keeps no junction to itself
                if (v.Crashed || v.Arc < 0) continue;
                var a = Net.Arcs[v.Arc];
                if (v.GrantNode >= 0)
                {
                    if (v.Arc != v.GrantIn) { if (v.S > v.Spec.Length * 0.5f + 1f) v.GrantNode = -1; }
                    else if (v.Front < a.Length - 0.5f && v.WaitedSeconds > 8f) v.GrantNode = -1;   // held up short of it: let others by
                }
                if (v.S > a.Length || v.GrantNode == a.To && v.GrantIn == v.Arc) continue;
                if (_closed.Contains(v.Next) && v.Next != TrafficNet.Twin(v.Arc)) Take(v, -1);
                float gap = a.Length - v.Front;
                if (!Controlled(a.To) || gap > v.Speed * v.Speed / (2f * v.Spec.ComfortBrake) + 14f || Queued(v)) continue;
                if (gap < -0.5f) { Let(v); continue; }                      // already over the line
                if (v.ArrivedAt < 0f) v.ArrivedAt = Seconds;
                _requests.Add(v);
            }
            // the bigger street first, then whoever has waited longer; nobody waits for ever
            _requests.Sort((p, q) =>
            {
                int c = Claim(q).CompareTo(Claim(p));
                if (c != 0) return c;
                c = p.ArrivedAt.CompareTo(q.ArrivedAt);
                return c != 0 ? c : p.Id.CompareTo(q.Id);
            });
            foreach (var v in _requests) if (MayEnter(v, bus)) Let(v);
        }

        int Claim(Vehicle v) => Net.Arcs[v.Arc].Rank + (Seconds - v.ArrivedAt > 15f ? 10 : 0);

        void Let(Vehicle v)
        {
            v.GrantNode = Net.Arcs[v.Arc].To; v.GrantIn = v.Arc; v.GrantOut = v.Next; v.ArrivedAt = -1f;
        }

        // somebody ahead on the same street has not been let in yet
        bool Queued(Vehicle v)
        {
            int node = Net.Arcs[v.Arc].To;
            foreach (var o in _vehicles)
                if (o != v && o.Arc == v.Arc && o.S > v.S && !o.Crashed && !(o.GrantNode == node && o.GrantIn == v.Arc)) return true;
            return false;
        }

        bool MayEnter(Vehicle v, in TrafficBus bus)
        {
            var a = Net.Arcs[v.Arc];
            int node = a.To;
            bool signal = Net.Nodes[node].Signal;
            if (signal && MustStop(v, LightFor(v.Arc), a.Length - v.Front)) return false;
            foreach (var o in _vehicles)
            {
                if (o == v) continue;
                // room beyond the junction, so that nobody is left standing in it
                if (o.Arc == v.Next && o.Speed < 2f && o.Rear < v.Spec.Length + StandstillGapM) return false;
                if (o.GrantNode == node && o.GrantIn != v.Arc)
                {
                    // a long vehicle swings wide as it turns: it has the junction to itself
                    if (SwingsWide(v, v.Turn) || SwingsWide(o, Net.Way(o.GrantIn, o.GrantOut).Turn)
                        || Net.Conflict(v.Arc, v.Next, o.GrantIn, o.GrantOut)) return false;
                    continue;
                }
                // giving way to one that is nearly there
                if (o.Crashed || o.Arc < 0 || o.Arc == v.Arc || o.GrantNode == node) continue;
                var b = Net.Arcs[o.Arc];
                if (b.To != node || o.Speed <= 1.5f || (b.Length - o.Front) / o.Speed > 4.5f) continue;
                if (signal && b.Group != a.Group) continue;                  // they have red
                // turning left gives way to what comes the other way
                bool theirs = b.Rank > a.Rank && !signal
                              || b.Rank >= a.Rank && v.Turn < 0 && o.Turn >= 0 && Math.Cos(o.Heading - v.Heading) < -0.7;
                if (theirs && Net.Conflict(v.Arc, v.Next, o.Arc, o.Next)) return false;
            }
            return !BusInTheWay(v, bus);
        }

        static bool SwingsWide(Vehicle v, int turn) => turn != 0 && v.Spec.Length > 5f;

        // the bus is in the way through the junction, or will be within a few seconds
        bool BusInTheWay(Vehicle v, in TrafficBus bus)
        {
            if (Apart(v, bus) > 60f) return false;
            float fs = (float)Math.Sin(bus.Heading), fc = (float)Math.Cos(bus.Heading);
            float behind = (bus.PosX - v.PosX) * (float)Math.Sin(v.Heading) + (bus.PosZ - v.PosZ) * (float)Math.Cos(v.Heading);
            if (behind < -v.Spec.Length && Math.Cos(bus.Heading - v.Heading) > 0.7) return false;   // following
            var way = Net.Way(v.Arc, v.Next);
            float near = (bus.Width + v.Spec.Width) * 0.5f + 0.3f;
            for (float t = 0f; t <= 2.6f; t += 0.65f)
                for (float part = -0.45f; part <= 0.46f; part += 0.225f)
                {
                    float x = bus.PosX + fs * (bus.Speed * t + bus.Length * part), z = bus.PosZ + fc * (bus.Speed * t + bus.Length * part);
                    for (float s = 0f; s <= way.Length; s += 1.5f)
                    {
                        TrafficNet.Sample(way, s, 0f, out float wx, out float wz, out _);
                        if (TrafficNet.Distance(x, z, wx, wz) < near) return true;
                    }
                }
            return false;
        }

        // ---- coming and going ----------------------------------------------------------------------------------------------

        void WatchRoads(float seconds, in TrafficBus bus)
        {
            float moved = _sawBus ? TrafficNet.Distance(bus.PosX, bus.PosZ, _lastBusS, _lastBusX) : 0f;
            _lastBusS = bus.PosX; _lastBusX = bus.PosZ; _sawBus = true;
            if (moved <= JumpAlongM + Math.Abs(bus.Speed) * seconds) return;
            // whatever stands where it landed goes without a crash; a place left far behind is filled afresh
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                var v = _vehicles[i];
                if (Apart(v, bus) > bus.Length * 0.5f + 8f) continue;
                _touching.Remove(v.Id); _vehicles.RemoveAt(i);
            }
            if (moved > UnseenM) { _filled = false; _nearAt = float.NegativeInfinity; }
        }

        static bool OutOfSight(float x, float z, in TrafficBus bus)
        {
            float d = TrafficNet.Distance(x, z, bus.PosX, bus.PosZ);
            if (d >= UnseenM) return true;
            float ahead = (x - bus.PosX) * (float)Math.Sin(bus.Heading) + (z - bus.PosZ) * (float)Math.Cos(bus.Heading);
            return d >= UnseenBehindM && ahead < -0.3f * d;
        }

        void PopulateRoads(in TrafficBus bus)
        {
            float fs = (float)Math.Sin(bus.Heading), fc = (float)Math.Cos(bus.Heading);
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                var v = _vehicles[i];
                float d = Apart(v, bus);
                bool gone = Spawning && d > GoneM;
                if (v.Crashed && v.CrashedSeconds > CrashStaysSeconds && OutOfSight(v.PosX, v.PosZ, bus)) gone = true;
                if (v.Crashed && v.CrashedSeconds > WreckGoneSeconds && !_touching.Contains(v.Id)) gone = true;
                if (!v.Crashed && v.WaitedSeconds > StuckGoneSeconds && d > StuckFarM) gone = true;
                // nobody at the wheel: nothing may stand or creep in front of the automatic drive once it moves
                if (!bus.CanAvoid && bus.Speed > 0.3f && Math.Cos(v.Heading - bus.Heading) > 0.5)
                {
                    float ahead = (v.PosX - bus.PosX) * fs + (v.PosZ - bus.PosZ) * fc, right = (v.PosX - bus.PosX) * fc - (v.PosZ - bus.PosZ) * fs;
                    if (ahead > 0f && ahead < 60f && Math.Abs(right) < 2.5f) gone = true;
                }
                if (gone) { _touching.Remove(v.Id); _vehicles.RemoveAt(i); }
            }
            if (!Spawning) return;

            // the streets around the bus, looked up once a second
            if (Seconds - _nearAt >= 1f)
            {
                _nearAt = Seconds; _near.Clear(); _laneM = 0f;
                foreach (var a in Net.Arcs)
                {
                    if (_closed.Contains(a.Id) || a.Length < 8f) continue;
                    Net.Sample(a.Id, a.Length * 0.5f, 0f, out float x, out float z, out _);
                    if (TrafficNet.Distance(x, z, bus.PosX, bus.PosZ) > RadiusM) continue;
                    _laneM += a.Length;
                    _near.Add((a.Id, _laneM));
                }
            }
            if (_near.Count == 0) return;
            int want = Math.Min(MaxLive, (int)Math.Round(Densities.PerKm(Density) * _laneM / 1000f));
            if (!_filled)
                for (int i = 0; i < want * 4 && _vehicles.Count < want; i++) TrySpawnRoad(bus, true);
            else if (_vehicles.Count < want && _random.NextDouble() < 0.15) TrySpawnRoad(bus, false);
            _filled = true;
        }

        void TrySpawnRoad(in TrafficBus bus, bool anywhere)
        {
            float roll = (float)_random.NextDouble() * _laneM;
            int pick = 0;
            while (pick < _near.Count - 1 && _near[pick].upTo < roll) pick++;
            var a = Net.Arcs[_near[pick].arc];
            var kind = Densities.Pick(_random, Density);
            var spec = VehicleSpec.Of(kind);
            float s = (float)_random.NextDouble() * (a.Length - spec.Length * 0.5f);
            Net.Sample(a.Id, s, a.Lane, out float x, out float z, out _);
            float d = TrafficNet.Distance(x, z, bus.PosX, bus.PosZ);
            if (anywhere ? d < (spec.Length + bus.Length) * 0.5f + ClearOfBusM : !OutOfSight(x, z, bus)) return;
            foreach (var o in _vehicles)
                if (TrafficNet.Distance(x, z, o.PosX, o.PosZ) < (o.Spec.Length + spec.Length) * 0.5f + 10f) return;
            foreach (var block in Blocks)
                if (block.Arc == a.Id && s > block.From - 30f && s < block.To + 30f) return;
            // no faster than it can still stop at the end of the street
            float speed = Math.Min(spec.TopSpeed * 0.6f, (float)Math.Sqrt(2f * spec.ComfortBrake * Math.Max(0f, a.Length - s - spec.Length * 0.5f - 2f)));
            AddOn(kind, a.Id, s, speed);
        }

        /// <summary>Whether two vehicles' outlines on the ground are into each other by more than <paramref name="slackM"/>.</summary>
        public static bool Overlapping(Vehicle a, Vehicle b, float slackM = 0.1f)
        {
            float dx = b.PosX - a.PosX, dz = b.PosZ - a.PosZ;
            foreach (float h in new[] { a.Heading, a.Heading + 1.5707964f, b.Heading, b.Heading + 1.5707964f })
            {
                float ax = (float)Math.Sin(h), az = (float)Math.Cos(h);
                float Half(Vehicle v) => (float)(Math.Abs(Math.Cos(v.Heading - h)) * v.Spec.Length + Math.Abs(Math.Sin(v.Heading - h)) * v.Spec.Width) * 0.5f;
                if (Math.Abs(dx * ax + dz * az) > Half(a) + Half(b) - slackM) return false;
            }
            return true;
        }
    }
}
