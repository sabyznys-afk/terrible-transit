using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;

namespace TerribleTransit.Events
{
    public enum EventPhase { Tell, Active, Ended }
    public enum EventResult { None, Resolved, Failed, Aborted }

    /// <summary>One event that is happening: first the tell (warning), then the event itself until the crew finishes it or time runs out.</summary>
    public sealed class RunningEvent
    {
        public int InstanceId; public EventSpec Spec; public EventPhase Phase; public EventResult Result;
        public float Age, Window, TellSeconds, Progress, StartDistanceM;
        internal readonly List<FareTicket> Tickets = new List<FareTicket>();
        internal readonly List<int> Bags = new List<int>();
        internal bool CausedFault, SawOpen, SawNotPa;
        public float SecondsLeft => Math.Max(0f, Window - Age);
    }

    /// <summary>
    /// Plays the director's events on the bus (host only). Effects and end conditions go through the existing station and passenger logic.
    /// Every event ends: well when the crew reaches the goal, badly when its window runs out, or quietly (undone) on recovery and shift end.
    /// All numbers are PROVISIONAL.
    /// </summary>
    public sealed class EventRunner
    {
        public const float StoppedMps = 0.5f, MovingMps = 1f, EngineCoolHeat = 70f;
        /// <summary>Friendly Force 1 softens penalties and lengthens the tell by this fraction.</summary>
        public const float AssistPenalty = 0.5f, AssistTell = 0.5f;
        /// <summary>Ids of the fare tickets and luggage an event adds (kept clear of passenger ids).</summary>
        public const int TicketIdBase = 1000000, BagIdBase = 2000000;

        readonly TransitEventDirector _director; readonly IShiftWorld _world;
        readonly Dictionary<string, EventSpec> _specs = new Dictionary<string, EventSpec>(StringComparer.Ordinal);
        readonly List<RunningEvent> _running = new List<RunningEvent>();
        int _forced;

        public IReadOnlyList<RunningEvent> Running => _running;
        /// <summary>The tell starts: show Spec.TellKey and Spec.TellVfxId.</summary>
        public event Action<RunningEvent> Told;
        /// <summary>The event acts on the bus: Spec.ActiveVfxId.</summary>
        public event Action<RunningEvent> Activated;
        /// <summary>Over: Result says how. Spec.EndVfxId.</summary>
        public event Action<RunningEvent> Ended;

        public EventRunner(TransitEventDirector director, IReadOnlyList<EventSpec> specs, IShiftWorld world)
        {
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            foreach (var s in specs) _specs.Add(s.Id, s);
            director.EventStarted += OnStarted; director.EventEnded += OnDirectorEnded;
        }

        /// <summary>Call every host physics step, after the world's speed, lurch and distance are up to date. Ticks the director too.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            for (int i = _running.Count - 1; i >= 0; i--) if (i < _running.Count) Step(_running[i], dt);
            _director.Tick(dt);
        }

        /// <summary>Starts one event outside the director's pacing (tests, debug).</summary>
        public RunningEvent ForceStart(string id) => _specs.TryGetValue(id, out var s) ? Start(s, -(++_forced), s.Def.DurationMin * (1f + 0.5f * _director.Params.FriendlyForce)) : null;

        /// <summary>Undoes and removes everything still running.</summary>
        public void AbortAll() { for (int i = _running.Count - 1; i >= 0; i--) if (i < _running.Count) End(_running[i], EventResult.Aborted); }

        void OnStarted(EventInstance e) { if (_specs.TryGetValue(e.DefinitionId, out var s)) Start(s, e.InstanceId, e.Duration); }

        void OnDirectorEnded(EventInstance e, bool completed)
        {
            for (int i = 0; i < _running.Count; i++)
                if (_running[i].InstanceId == e.InstanceId) { End(_running[i], completed ? EventResult.Failed : EventResult.Aborted); return; }
        }

        RunningEvent Start(EventSpec s, int instanceId, float window)
        {
            var r = new RunningEvent { InstanceId = instanceId, Spec = s, Window = window, TellSeconds = s.TellSeconds * (1f + AssistTell * _director.Params.FriendlyForce) };
            _running.Add(r); Told?.Invoke(r);
            return r;
        }

        void Step(RunningEvent r, float dt)
        {
            r.Age += dt;
            if (r.Phase == EventPhase.Tell)
            {
                if (r.Age >= r.TellSeconds) { r.Phase = EventPhase.Active; Apply(r); Activated?.Invoke(r); }
                if (r.Age >= r.Window) End(r, EventResult.Failed);
                return;
            }
            if (Lost(r)) { End(r, EventResult.Failed); return; }
            if (Met(r, dt)) { End(r, EventResult.Resolved); return; }
            if (r.Age >= r.Window) { End(r, EventResult.Failed); return; }
            if (r.Spec.MoodPerSec != 0f) Mood(r.Spec.MoodPerSec * Softening() * dt);
        }

        void Apply(RunningEvent r)
        {
            var s = r.Spec; var m = _world.Mechanic;
            var rng = DeterministicRng.FromShiftSeed(_director.Params.ShiftSeed, "events.fx." + r.InstanceId);   // never disturbs the director's stream
            int count = s.Count + Math.Max(0, _director.Params.PlayerCount - 2) / 3;
            r.StartDistanceM = _world.BusDistanceM;
            r.SawNotPa = _world.Entertainer.Mode != EntertainerMode.PA;
            switch (s.Onset)
            {
                case EventOnset.BlowFuse: r.CausedFault = !m.FuseBlown; m.Fault(MechanicFault.Fuse); break;
                case EventOnset.FlatTyre: r.CausedFault = !m.TyreFlat; m.Fault(MechanicFault.Tyre); break;
                case EventOnset.Overheat: r.CausedFault = !m.Overheating; m.Fault(MechanicFault.Overheat); break;
                case EventOnset.LooseLuggage:
                    for (int k = 0; k < count; k++)
                    {
                        int id = BagIdBase + Serial(r, k);
                        if (_world.Roof.Load(new Luggage { Id = id, MassKg = 6f, HeightM = 0.3f + 0.2f * rng.NextFloat() }).IsOk) r.Bags.Add(id);
                    }
                    break;
                case EventOnset.FareDisputes:
                    for (int k = 0; k < count; k++)
                    {
                        // served first (pass holder) and worth nothing: the event must not change the takings
                        var t = new FareTicket { PassengerId = TicketIdBase + Serial(r, k), Fare = 0, HasPass = true, Disputes = true };
                        if (_world.Conductor.Enqueue(t).IsOk) r.Tickets.Add(t);
                    }
                    break;
                case EventOnset.Crowd: _world.AddCrowd(count, rng); break;
                case EventOnset.KaraokeTakeover: _world.Entertainer.SetMode(EntertainerMode.Karaoke, _world.Entertainer.Genre); break;
            }
        }

        static int Serial(RunningEvent r, int k) => (r.InstanceId >= 0 ? r.InstanceId : 500 - r.InstanceId) * 16 + k;

        bool Lost(RunningEvent r)
        {
            foreach (var t in r.Tickets) if (t.Dispute == DisputeState.Escalated) return true;
            foreach (int id in r.Bags) if (!TryBag(id, out _)) return true;
            return false;
        }

        bool TryBag(int id, out Luggage bag)
        {
            foreach (var l in _world.Roof.Items) if (l.Id == id) { bag = l; return true; }
            bag = default; return false;
        }

        bool Met(RunningEvent r, float dt)
        {
            var s = r.Spec; float v = _world.SpeedMps; var mode = _world.Entertainer.Mode;
            bool stopped = v <= StoppedMps;
            switch (s.Goal)
            {
                case EventGoal.SlowDown: return Held(r, dt, v >= MovingMps && v <= s.Target);
                case EventGoal.Halt: return Held(r, dt, stopped);
                case EventGoal.Gentle: return Held(r, dt, v >= MovingMps && _world.LurchMps2 <= s.Target);
                case EventGoal.CoverDistance: return _world.BusDistanceM - r.StartDistanceM >= s.Target;
                case EventGoal.FixFuse: return !_world.Mechanic.FuseBlown;
                case EventGoal.FixTyre: return !_world.Mechanic.TyreFlat;
                case EventGoal.CoolEngine: return _world.Mechanic.Heat <= EngineCoolHeat;
                case EventGoal.StrapLuggage:
                    // rack was already full, so nothing was added: securing whatever is up there counts
                    if (r.Bags.Count == 0) { foreach (var l in _world.Roof.Items) if (!l.Strapped) return false; return true; }
                    foreach (int id in r.Bags) if (!TryBag(id, out var bag) || !bag.Strapped) return false;
                    return true;
                case EventGoal.SettleFares:
                    foreach (var t in r.Tickets) if (t.Dispute != DisputeState.Resolved) return false;
                    return true;
                case EventGoal.ManStation: return Held(r, dt, _world.IsManned(s.Station));
                case EventGoal.Radio: return Held(r, dt, _world.IsManned(StationId.Entertainer) && mode == EntertainerMode.Radio);
                case EventGoal.Karaoke: return Held(r, dt, mode == EntertainerMode.Karaoke);
                case EventGoal.Silence: return Held(r, dt, mode == EntertainerMode.Off);
                case EventGoal.Announce:
                    if (mode != EntertainerMode.PA) { r.SawNotPa = true; return false; }
                    return r.SawNotPa;
                case EventGoal.DoorCycle:
                    if (stopped && _world.Door.State == DoorState.Open) r.SawOpen = true;
                    return r.SawOpen && _world.Door.State == DoorState.Closed;
                case EventGoal.DoorAir: return Held(r, dt, stopped && _world.Door.State == DoorState.Open);
                default: return false;
            }
        }

        static bool Held(RunningEvent r, float dt, bool state) { if (state) r.Progress += dt; return r.Progress >= r.Spec.Hold; }

        float Softening() => 1f - AssistPenalty * _director.Params.FriendlyForce;

        void Mood(float delta)
        {
            var agents = _world.Passengers.Agents;
            for (int i = 0; i < agents.Count; i++) _world.Passengers.AdjustMood(agents[i].Id, delta);
        }

        void End(RunningEvent r, EventResult result)
        {
            if (!_running.Remove(r)) return;
            bool acted = r.Phase == EventPhase.Active;
            r.Phase = EventPhase.Ended; r.Result = result;
            if (acted)
            {
                if (result == EventResult.Resolved) Mood(r.Spec.MoodSuccess);
                if (result == EventResult.Failed)
                {
                    Mood(r.Spec.MoodFail * Softening());
                    if (r.Spec.FailJoltMps2 > 0f) _world.Roof.ApplyAcceleration(r.Spec.FailJoltMps2 * Softening(), StationRules.ClunkyAutoEfficiency);
                }
                if (result == EventResult.Aborted) Undo(r);
                // whatever the event brought aboard leaves with it; its open tickets stop counting
                foreach (int id in r.Bags) _world.Roof.Unload(id);
                foreach (var t in r.Tickets)
                {
                    t.Disputes = false;
                    if (t.Dispute == DisputeState.Open) _world.Conductor.Resolve(t.PassengerId, false);
                }
            }
            Ended?.Invoke(r);
        }

        /// <summary>Recovery must never leave the bus broken by an event that no longer exists.</summary>
        void Undo(RunningEvent r)
        {
            var m = _world.Mechanic;
            if (r.Spec.Onset == EventOnset.KaraokeTakeover && _world.Entertainer.Mode == EntertainerMode.Karaoke) _world.Entertainer.SetMode(EntertainerMode.Off, _world.Entertainer.Genre);
            if (!r.CausedFault) return;
            if (r.Spec.Onset == EventOnset.BlowFuse && m.FuseBlown) m.ReplaceFuse();
            if (r.Spec.Onset == EventOnset.FlatTyre && m.TyreFlat) m.ReplaceTyre(0f);
            if (r.Spec.Onset == EventOnset.Overheat && m.Heat > EngineCoolHeat) m.Cool(m.Heat - EngineCoolHeat);
        }
    }
}
