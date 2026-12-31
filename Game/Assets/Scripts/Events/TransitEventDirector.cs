using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    /// <summary>Pacing numbers of the director. ALL PROVISIONAL (assumed, not tuned by play).</summary>
    public sealed class EventPacing
    {
        public float BudgetStart = 1f, BudgetCap = 4f;
        /// <summary>Budget units per second at Chaos Dial 0 and 1.</summary>
        public float RateCalm = 0.03f, RateWild = 0.12f;
        /// <summary>Mean seconds between two event starts at Chaos Dial 0 and 1.</summary>
        public float GapCalm = 45f, GapWild = 15f;
        /// <summary>The gap is multiplied by 1 -/+ this (seeded).</summary>
        public float GapJitter = 0.25f;
        public float FirstDelayMin = 8f, FirstDelayMax = 20f;
        /// <summary>Friendly Force 1 gives this much less budget, longer gaps and longer event windows (fraction).</summary>
        public float AssistRate = 0.5f, AssistGap = 0.5f, AssistWindow = 0.5f;
        /// <summary>Quiet time after a forced recovery.</summary>
        public float QuietTow = 20f, QuietRest = 30f, QuietNight = 90f;
    }

    /// <summary>
    /// Event Director (E03). Decides WHICH event starts WHEN; it knows nothing about the bus. The stream depends only on the registered
    /// definitions, the shift parameters (seed, Chaos Dial, Friendly Force, players, stage), the Tick sequence and forced recoveries.
    /// An event keeps its pacing slot for its whole window even when the crew finishes it early, so crew behaviour never changes the stream.
    /// Two events that need the same station never run at once.
    /// </summary>
    public sealed class TransitEventDirector : IEventDirector
    {
        const ulong FnvOffset = 14695981039346656037UL, FnvPrime = 1099511628211UL;
        readonly EventPacing _k;
        readonly List<EventDefinition> _defs = new List<EventDefinition>(), _eligible = new List<EventDefinition>();
        readonly List<EventInstance> _active = new List<EventInstance>();
        readonly List<EventDefinition> _activeDefs = new List<EventDefinition>();
        readonly List<float> _endsAt = new List<float>();
        readonly Dictionary<string, float> _cooldownUntil = new Dictionary<string, float>(StringComparer.Ordinal);
        DeterministicRng _rng;
        ShiftParams _p;
        float _elapsed, _nextAt;
        uint _tick;
        int _nextInstance = 1;

        public TransitEventDirector() : this(null) { }
        public TransitEventDirector(EventPacing pacing) { _k = pacing ?? new EventPacing(); }

        /// <summary>
        /// Optional context: the weight a definition has right now instead of its own, 0 or less = not now. Null = the definitions' own
        /// weights. It must depend only on things the crew cannot steer, or a seed no longer replays the same shift.
        /// </summary>
        public Func<EventDefinition, int> WeightOf;
        public bool ShiftActive { get; private set; }
        public float PacingBudget { get; private set; }
        public IReadOnlyList<EventInstance> ActiveEvents => _active;
        public ulong StreamHash { get; private set; } = FnvOffset;
        public ShiftParams Params => _p;
        public event Action<EventInstance> EventStarted;
        public event Action<EventInstance, bool> EventEnded;
        public event Action<RecoveryKind, string> RecoveryForced;

        /// <summary>How many events may run at once. PROVISIONAL.</summary>
        public static int MaxConcurrent(int players, float chaos) => chaos < 0.34f ? 1 : players >= 7 ? 3 : players >= 4 ? 2 : 1;

        public IReadOnlyList<string> UpcomingEventIds
        {
            get
            {
                var res = new List<string>(); if (!ShiftActive) return res;
                var r = _rng.Clone(); var list = new List<EventDefinition>();
                foreach (var d in _defs) if (Allowed(d) && Weigh(d) > 0) list.Add(d);
                for (int i = 0; i < 3 && list.Count > 0; i++) res.Add(Pick(list, r).Id);
                return res;
            }
        }

        public Result RegisterDefinitions(IReadOnlyList<EventDefinition> defs)
        {
            if (ShiftActive) return Result.Fail(ErrorCode.InvalidState, "shift active");
            if (defs == null) return Result.Fail(ErrorCode.InvalidArgument, "defs");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in _defs) seen.Add(d.Id);
            foreach (var d in defs)
            {
                if (d == null || string.IsNullOrEmpty(d.Id)) return Result.Fail(ErrorCode.InvalidArgument, "id");
                if (!seen.Add(d.Id)) return Result.Fail(ErrorCode.Duplicate, d.Id);
            }
            _defs.AddRange(defs); _defs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return Result.Ok;
        }

        public Result BeginShift(ShiftParams p)
        {
            if (ShiftActive) return Result.Fail(ErrorCode.InvalidState, "already active");
            if (!(p.ChaosDial >= 0f && p.ChaosDial <= 1f && p.FriendlyForce >= 0f && p.FriendlyForce <= 1f)) return Result.Fail(ErrorCode.InvalidArgument, "dial range 0..1 (ASSUMED)");
            _p = p; _rng = DeterministicRng.FromShiftSeed(p.ShiftSeed, "events");
            _active.Clear(); _activeDefs.Clear(); _endsAt.Clear(); _cooldownUntil.Clear();
            _elapsed = 0f; _tick = 0; _nextInstance = 1;
            _nextAt = Lerp(_k.FirstDelayMin, _k.FirstDelayMax, _rng.NextFloat());
            PacingBudget = _k.BudgetStart; StreamHash = FnvOffset; ShiftActive = true;
            return Result.Ok;
        }

        /// <summary>Somebody joined or left a running shift: what starts from now on is paced for the crew there is.</summary>
        public void SetCrew(int players, float friendlyForce)
        {
            if (!(friendlyForce >= 0f && friendlyForce <= 1f) || players < 1) return;
            _p.PlayerCount = players; _p.FriendlyForce = friendlyForce;
        }

        public void Tick(float dt)
        {
            if (!ShiftActive || !(dt > 0f) || float.IsInfinity(dt)) return;
            _tick++; _elapsed += dt;
            float rate = Lerp(_k.RateCalm, _k.RateWild, _p.ChaosDial) * (1f - _k.AssistRate * _p.FriendlyForce);
            PacingBudget = Math.Min(_k.BudgetCap, PacingBudget + rate * dt);
            for (int i = _active.Count - 1; i >= 0; i--)
                if (i < _active.Count && _endsAt[i] <= _elapsed) Remove(i, true);
            if (!ShiftActive || _elapsed < _nextAt || _active.Count >= MaxConcurrent(_p.PlayerCount, _p.ChaosDial)) return;
            _eligible.Clear();
            foreach (var d in _defs) if (Allowed(d) && Ready(d) && Weigh(d) > 0) _eligible.Add(d);
            if (_eligible.Count == 0) return;
            var def = Pick(_eligible, _rng);
            float dur = Lerp(def.DurationMin, def.DurationMax, _rng.NextFloat()) * (1f + _k.AssistWindow * _p.FriendlyForce);
            float gap = Lerp(_k.GapCalm, _k.GapWild, _p.ChaosDial) * (1f + _k.AssistGap * _p.FriendlyForce);
            _nextAt = _elapsed + gap * (1f - _k.GapJitter + 2f * _k.GapJitter * _rng.NextFloat());
            var inst = new EventInstance(_nextInstance++, def.Id, _tick, dur);
            _active.Add(inst); _activeDefs.Add(def); _endsAt.Add(_elapsed + dur); _cooldownUntil[def.Id] = _elapsed + def.CooldownSeconds;
            PacingBudget -= def.BudgetCost; Hash(def.Id, _tick);
            EventStarted?.Invoke(inst);
        }

        public void EndShift()
        {
            if (!ShiftActive) return;
            ShiftActive = false;
            for (int i = _active.Count - 1; i >= 0; i--) Remove(i, false);
        }

        public Result ForceRecovery(RecoveryKind kind, string reason)
        {
            if (!ShiftActive) return Result.Fail(ErrorCode.InvalidState, "no shift");
            for (int i = _active.Count - 1; i >= 0; i--) Remove(i, false);
            PacingBudget = 0f;
            float quiet = kind == RecoveryKind.NightQuietMode ? _k.QuietNight : kind == RecoveryKind.RestStop ? _k.QuietRest : _k.QuietTow;
            _nextAt = Math.Max(_nextAt, _elapsed + quiet);
            Hash("recovery:" + kind, _tick);
            RecoveryForced?.Invoke(kind, reason);
            return Result.Ok;
        }

        void Remove(int i, bool completed)
        {
            var e = _active[i]; _active.RemoveAt(i); _activeDefs.RemoveAt(i); _endsAt.RemoveAt(i);
            EventEnded?.Invoke(e, completed);
        }

        bool Allowed(EventDefinition d) => _p.PlayerCount >= d.MinPlayers && _p.PlayerCount <= d.MaxPlayers && _p.Stage >= d.MinStage && _p.ChaosDial >= d.MinChaos;

        bool Ready(EventDefinition d)
        {
            if (PacingBudget < d.BudgetCost) return false;
            if (_cooldownUntil.TryGetValue(d.Id, out var until) && until > _elapsed) return false;
            if (!d.CanOverlap && _active.Count > 0) return false;
            foreach (var a in _activeDefs)
            {
                if (!a.CanOverlap || a.Id == d.Id) return false;
                foreach (var s in d.RequiredStations) if (Array.IndexOf(a.RequiredStations, s) >= 0) return false;
            }
            return true;
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        int Weigh(EventDefinition d) => WeightOf == null ? Math.Max(1, d.Weight) : WeightOf(d);

        EventDefinition Pick(List<EventDefinition> list, DeterministicRng rng)
        {
            int total = 0; foreach (var d in list) total += Weigh(d);
            int r = rng.NextInt(total);
            foreach (var d in list) { r -= Weigh(d); if (r < 0) return d; }
            return list[list.Count - 1];
        }

        void Hash(string id, uint tick)
        {
            ulong h = StreamHash;
            unchecked
            {
                foreach (char c in id) { h ^= c; h *= FnvPrime; }
                for (int i = 0; i < 4; i++) { h ^= (byte)(tick >> (8 * i)); h *= FnvPrime; }
            }
            StreamHash = h;
        }
    }
}
