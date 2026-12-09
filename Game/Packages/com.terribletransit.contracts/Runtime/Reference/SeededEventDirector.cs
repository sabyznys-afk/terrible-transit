using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts.Reference
{
    /// <summary>
    /// Reference IEventDirector. Pacing constants are PLACEHOLDERS (ASSUMED) until E03 reads the GDD; the determinism, recovery and
    /// budget mechanics are the contract. No wall clock, no unordered iteration: definitions are kept sorted by Id (ordinal).
    /// </summary>
    public sealed class SeededEventDirector : IEventDirector
    {
        public const float BudgetCap = 6f;
        private readonly List<EventDefinition> _defs = new List<EventDefinition>();
        private readonly List<EventInstance> _active = new List<EventInstance>();
        private readonly Dictionary<string, float> _cooldownUntil = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<int, float> _endsAt = new Dictionary<int, float>();
        private DeterministicRng _rng;
        private ShiftParams _p;
        private float _elapsed, _quietUntil;
        private uint _tick;
        private int _nextInstance = 1;

        public bool ShiftActive { get; private set; }
        public float PacingBudget { get; private set; }
        public IReadOnlyList<EventInstance> ActiveEvents => _active;
        public ulong StreamHash { get; private set; } = 14695981039346656037UL;
        public IReadOnlyList<string> UpcomingEventIds
        {
            get
            {
                var res = new List<string>(); if (!ShiftActive) return res;
                var r = _rng.Clone(); var el = Eligible(ignoreBudget: true);
                for (int i = 0; i < 3 && el.Count > 0; i++) res.Add(Pick(el, r).Id);
                return res;
            }
        }
        public event Action<EventInstance> EventStarted;
        public event Action<EventInstance, bool> EventEnded;
        public event Action<RecoveryKind, string> RecoveryForced;

        public Result RegisterDefinitions(IReadOnlyList<EventDefinition> defs)
        {
            if (ShiftActive) return Result.Fail(ErrorCode.InvalidState, "shift active");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in _defs) seen.Add(d.Id);
            foreach (var d in defs) { if (string.IsNullOrEmpty(d.Id)) return Result.Fail(ErrorCode.InvalidArgument, "id"); if (!seen.Add(d.Id)) return Result.Fail(ErrorCode.Duplicate, d.Id); }
            _defs.AddRange(defs); _defs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return Result.Ok;
        }

        public Result BeginShift(ShiftParams p)
        {
            if (ShiftActive) return Result.Fail(ErrorCode.InvalidState, "already active");
            if (p.ChaosDial < 0 || p.ChaosDial > 1 || p.FriendlyForce < 0 || p.FriendlyForce > 1) return Result.Fail(ErrorCode.InvalidArgument, "dial range 0..1 (ASSUMED)");
            _p = p; _rng = DeterministicRng.FromShiftSeed(p.ShiftSeed, "events");
            _active.Clear(); _endsAt.Clear(); _cooldownUntil.Clear(); _elapsed = 0; _quietUntil = 0; _tick = 0; _nextInstance = 1;
            PacingBudget = 1f; StreamHash = 14695981039346656037UL; ShiftActive = true; return Result.Ok;
        }

        public void Tick(float dt)
        {
            if (!ShiftActive) return;
            _tick++; _elapsed += dt;
            float rate = (0.05f + 0.15f * _p.ChaosDial) * (1f - 0.5f * _p.FriendlyForce);
            PacingBudget = Math.Min(BudgetCap, PacingBudget + rate * dt);
            for (int i = _active.Count - 1; i >= 0; i--)
                if (_endsAt[_active[i].InstanceId] <= _elapsed) { var e = _active[i]; _active.RemoveAt(i); _endsAt.Remove(e.InstanceId); EventEnded?.Invoke(e, true); }
            if (_elapsed < _quietUntil) return;
            var el = Eligible(ignoreBudget: false);
            if (el.Count == 0) return;
            var def = Pick(el, _rng);
            float dur = def.DurationMin + (def.DurationMax - def.DurationMin) * _rng.NextFloat();
            var inst = new EventInstance(_nextInstance++, def.Id, _tick, dur);
            _active.Add(inst); _endsAt[inst.InstanceId] = _elapsed + dur; _cooldownUntil[def.Id] = _elapsed + def.CooldownSeconds;
            PacingBudget -= def.BudgetCost; Hash(def.Id, _tick);
            EventStarted?.Invoke(inst);
        }

        public void EndShift()
        {
            if (!ShiftActive) return;
            for (int i = _active.Count - 1; i >= 0; i--) { var e = _active[i]; _active.RemoveAt(i); EventEnded?.Invoke(e, false); }
            _endsAt.Clear(); ShiftActive = false;
        }

        public Result ForceRecovery(RecoveryKind kind, string reason)
        {
            if (!ShiftActive) return Result.Fail(ErrorCode.InvalidState, "no shift");
            for (int i = _active.Count - 1; i >= 0; i--) { var e = _active[i]; _active.RemoveAt(i); _endsAt.Remove(e.InstanceId); EventEnded?.Invoke(e, false); }
            PacingBudget = 0f;
            _quietUntil = _elapsed + (kind == RecoveryKind.NightQuietMode ? 90f : kind == RecoveryKind.RestStop ? 30f : 20f);   // ASSUMED durations
            Hash("recovery:" + kind, _tick);
            RecoveryForced?.Invoke(kind, reason);
            return Result.Ok;
        }

        private List<EventDefinition> Eligible(bool ignoreBudget)
        {
            var list = new List<EventDefinition>();
            foreach (var d in _defs)
            {
                if (_p.PlayerCount < d.MinPlayers || _p.PlayerCount > d.MaxPlayers || _p.Stage < d.MinStage || _p.ChaosDial < d.MinChaos) continue;
                if (!ignoreBudget && PacingBudget < d.BudgetCost) continue;
                if (!ignoreBudget && _cooldownUntil.TryGetValue(d.Id, out var cd) && cd > _elapsed) continue;
                if (!d.CanOverlap && _active.Count > 0 && !ignoreBudget) continue;
                list.Add(d);
            }
            return list;
        }

        private static EventDefinition Pick(List<EventDefinition> el, DeterministicRng rng)
        {
            int total = 0; foreach (var d in el) total += Math.Max(1, d.Weight);
            int r = rng.NextInt(total);
            foreach (var d in el) { r -= Math.Max(1, d.Weight); if (r < 0) return d; }
            return el[el.Count - 1];
        }

        private void Hash(string id, uint tick)
        {
            ulong h = StreamHash;
            foreach (char c in id) { h ^= c; h *= 1099511628211UL; }
            for (int i = 0; i < 4; i++) { h ^= (byte)(tick >> (8 * i)); h *= 1099511628211UL; }
            StreamHash = h;
        }
    }
}
