using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Stops and passengers of the demo: who waits where, boarding and alighting when the bus halts at a stop, fares and moods.
    /// Pure C#; the scene only draws it. Door and conductor are unmanned (Clunky Auto). All numbers are PROVISIONAL.
    /// </summary>
    public sealed class DemoShift
    {
        public const float DockDistanceM = 12f, DockSpeedMps = 0.5f, AutoEfficiency = 0.6f, PeeveSpeedMps = 17f, PeeveLurchMps2 = 4f;
        public const int Seats = 16, PrioritySeats = 4, Capacity = 24, Fare = 2, MinWaiting = 2, MaxWaiting = 6;

        readonly float[] _stops; readonly bool[] _done;
        readonly List<PassengerAgent>[] _waiting;
        readonly List<PassengerAgent> _pending = new List<PassengerAgent>();   // admitted at the door, not through it yet
        readonly Dictionary<string, float> _world = new Dictionary<string, float> { { "bus.noise", 40f }, { "bus.ramp_deployed", 1f } };
        readonly DeterministicRng _rng;
        float _secPerBoarding, _boardTimer;

        public PassengerSimulation Sim { get; }
        public int StopCount => _stops.Length;
        public float StopDistance(int i) => _stops[i];
        public IReadOnlyList<PassengerAgent> Waiting(int stop) => _waiting[stop];
        public int Delivered { get; private set; }
        public int LeftAngry { get; private set; }
        public int Fares { get; private set; }
        public int Missed { get; private set; }
        public int DockedStop { get; private set; } = -1;
        public bool Boarding => _pending.Count > 0;
        /// <summary>First stop that is neither served nor passed, or -1.</summary>
        public int NextStop { get { for (int i = 0; i < _done.Length; i++) if (!_done[i]) return i; return -1; } }
        public int Aboard { get { int n = 0; foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) n++; return n; } }
        public int Angry { get { int n = 0; foreach (var a in Sim.Agents) if (a.State == PassengerState.Agitated) n++; return n; } }

        public DemoShift(IReadOnlyList<float> stopDistances, ulong seed = 1)
        {
            if (stopDistances == null || stopDistances.Count == 0) throw new ArgumentException("a shift needs stops", nameof(stopDistances));
            _stops = new float[stopDistances.Count]; for (int i = 0; i < _stops.Length; i++) _stops[i] = stopDistances[i];
            Array.Sort(_stops);
            _done = new bool[_stops.Length]; _waiting = new List<PassengerAgent>[_stops.Length];
            _rng = new DeterministicRng(seed);
            Sim = new PassengerSimulation(new TerribleTransit.Contracts.Reference.BodyBudget(), seed);
            Sim.SetLayout(Seats, PrioritySeats, Capacity);
            Sim.Escalated += (id, act) => { if (act == EscalationAction.LeaveEarly) LeftAngry++; };

            var ids = new List<string>(PassengerBehaviours.ArchetypeIds); ids.Sort(StringComparer.Ordinal);
            int next = 1;
            for (int s = 0; s < _stops.Length; s++)
            {
                _waiting[s] = new List<PassengerAgent>();
                if (s == _stops.Length - 1) continue;            // terminus: nobody boards
                int n = MinWaiting + (int)(_rng.NextFloat() * (MaxWaiting - MinWaiting + 1)); n = Math.Min(n, MaxWaiting);
                for (int k = 0; k < n; k++)
                {
                    string arch = ids[Math.Min(ids.Count - 1, (int)(_rng.NextFloat() * ids.Count))];
                    var card = new RuleCardData { CardId = "demo" + next, ArchetypeId = arch };
                    card.PeeveAny.Add(new Condition("bus.speed", CompareOp.Gt, PeeveSpeedMps));
                    card.PeeveAny.Add(new Condition("bus.lurch", CompareOp.Gt, PeeveLurchMps2));
                    _waiting[s].Add(new PassengerAgent(next++, arch, card));
                }
            }
        }

        public void Tick(float dt, float busDistanceM, float speedMps, IBusState bus)
        {
            if (!(dt > 0f)) return;
            bool still = speedMps < DockSpeedMps;

            if (DockedStop >= 0 && (!still || Math.Abs(busDistanceM - _stops[DockedStop]) > DockDistanceM))
            {
                foreach (var a in _pending) _waiting[DockedStop].Add(a);   // drove off while they were still outside
                _pending.Clear(); DockedStop = -1;
            }

            for (int i = 0; i < _stops.Length; i++)
            {
                if (_done[i]) continue;
                if (still && Math.Abs(busDistanceM - _stops[i]) <= DockDistanceM) Serve(i, bus);
                else if (busDistanceM > _stops[i] + DockDistanceM) { _done[i] = true; Missed++; }
            }

            if (_pending.Count > 0)
            {
                _boardTimer += dt;
                while (_pending.Count > 0 && _boardTimer >= _secPerBoarding)
                {
                    _boardTimer -= _secPerBoarding;
                    var a = _pending[0]; _pending.RemoveAt(0);
                    if (Sim.Add(a).IsOk) Fares += Fare;
                }
            }

            _world["bus.speed"] = speedMps;
            var acc = bus != null ? bus.LocalAcceleration : default;
            _world["bus.lurch"] = (float)Math.Sqrt(acc.X * acc.X + acc.Z * acc.Z);
            Sim.Step(dt, _world, bus);
        }

        void Serve(int stop, IBusState bus)
        {
            _done[stop] = true; DockedStop = stop;
            if (stop == _stops.Length - 1)
            {
                var all = new List<int>(); foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) all.Add(a.Id);
                foreach (var id in all) Sim.Alight(id);
                Delivered += all.Count; return;
            }
            Delivered += Sim.ArriveAtStop(stop, _world, bus);

            var queue = new List<PassengerAgent>(_waiting[stop]);
            var flow = new BoardingFlow(Seats, Fare);
            var run = flow.RunQueue(queue, Math.Max(0, Capacity - Aboard), AutoEfficiency, AutoEfficiency, true, PrioritySeats, _rng);
            if (!run.IsOk || run.Value.Boarded == 0) return;
            _waiting[stop].Clear();
            foreach (var a in queue) if (a.BoardIndex >= 0) _pending.Add(a); else _waiting[stop].Add(a);
            _secPerBoarding = run.Value.DurationSec / run.Value.Boarded; _boardTimer = 0f;
        }
    }
}
