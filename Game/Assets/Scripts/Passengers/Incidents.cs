using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    /// <summary>What somebody on board does that a crew member has to walk up and deal with. Fictional trouble with game consequences only.</summary>
    public enum IncidentKind : byte { LoudTalker, Dozing, Sick, Argument, TooMuch, Smoking, AisleBlock, NeedsHelp }

    public enum IncidentOutcome : byte { Settled, Ignored, Left }

    public readonly struct IncidentRule
    {
        public readonly float Patience;          // s before ignoring it costs something
        public readonly float Work;              // s of somebody's attention that settle it
        public readonly float IgnoredMoodHit;    // taken from mood when ignored: from everybody else aboard, or from the person (SelfOnly)
        public readonly bool SelfOnly;
        public readonly int Fine;                // cash, when ignored
        public readonly StationId Best;          // the role that does it in half the time
        public IncidentRule(float patience, float work, float moodHit, bool selfOnly, int fine, StationId best)
        { Patience = patience; Work = work; IgnoredMoodHit = moodHit; SelfOnly = selfOnly; Fine = fine; Best = best; }
    }

    /// <summary>The numbers. All PROVISIONAL: design choices, not yet tuned by anybody playing.</summary>
    public static class IncidentRules
    {
        /// <summary>Mood everybody aboard gets back when one is settled.</summary>
        public const float SettledRelief = 0.05f;

        public static IncidentRule For(IncidentKind kind)
        {
            switch (kind)
            {
                case IncidentKind.LoudTalker: return new IncidentRule(30f, 3f, 0.08f, false, 0, StationId.Entertainer);
                case IncidentKind.Dozing: return new IncidentRule(25f, 2f, 0.3f, true, 0, StationId.Navigator);
                case IncidentKind.Sick: return new IncidentRule(35f, 6f, 0.1f, false, 0, StationId.Mechanic);
                case IncidentKind.Argument: return new IncidentRule(22f, 4f, 0.15f, false, 0, StationId.Supervisor);
                case IncidentKind.TooMuch: return new IncidentRule(35f, 5f, 0.1f, false, 0, StationId.Conductor);
                case IncidentKind.Smoking: return new IncidentRule(20f, 3f, 0.06f, false, 40, StationId.Supervisor);
                case IncidentKind.AisleBlock: return new IncidentRule(30f, 3f, 0.06f, false, 0, StationId.RoofOperator);
                default: return new IncidentRule(30f, 4f, 0.25f, true, 0, StationId.DoorOperator);
            }
        }

        /// <summary>How likely this type is to be the one, 0 = never. ian, gertrude, rita and pete never smoke or drink.</summary>
        public static float Weight(IncidentKind kind, string archetype)
        {
            string a = archetype ?? "";
            bool never = a == "ian" || a == "gertrude" || a == "rita" || a == "pete";
            switch (kind)
            {
                case IncidentKind.LoudTalker: return a == "cathy" ? 5f : a == "brad" || a == "chad" ? 2f : a == "gertrude" || a == "ian" ? 0.2f : 1f;
                case IncidentKind.Dozing: return a == "sally" ? 6f : a == "frank" || a == "gertrude" ? 2f : 0.7f;
                case IncidentKind.Sick: return a == "sid" || a == "tina" ? 1f : 0.4f;
                case IncidentKind.Argument: return a == "ian" ? 0f : a == "karen" ? 5f : a == "stan" || a == "chad" ? 2f : a == "gertrude" ? 0.3f : 1f;
                case IncidentKind.TooMuch: return never || a == "stan" ? 0f : a == "chad" || a == "sid" ? 2f : 0.3f;
                case IncidentKind.Smoking: return never ? 0f : a == "sid" ? 3f : a == "zed" || a == "chad" ? 1f : 0.2f;
                case IncidentKind.AisleBlock: return a == "rita" ? 0f : a == "tina" || a == "ron_and_rhonda" ? 3f : 1f;
                default: return a == "gertrude" || a == "rita" ? 5f : a == "pete" ? 4f : 0f;      // help needs a reason
            }
        }
    }

    public struct Incident
    {
        public IncidentKind Kind;
        public int PassengerId;
        public float Age;          // s since it began
        public float Done;         // 0..1
        public bool Overdue;       // ignored past its patience; still to be settled
    }

    public readonly struct IncidentNews
    {
        public readonly IncidentKind Kind; public readonly int PassengerId;
        public readonly IncidentOutcome Outcome;
        public readonly StationId By;              // only for Settled
        public readonly int Fine;                  // only for Ignored
        public IncidentNews(in Incident i, IncidentOutcome outcome, StationId by, int fine)
        { Kind = i.Kind; PassengerId = i.PassengerId; Outcome = outcome; By = by; Fine = fine; }
    }

    public readonly struct IncidentCandidate
    {
        public readonly int Id; public readonly string Archetype; public readonly bool Seated;
        public IncidentCandidate(int id, string archetype, bool seated) { Id = id; Archetype = archetype; Seated = seated; }
    }

    /// <summary>
    /// The incidents running on one bus. The host owns it: it decides when one starts (<see cref="Plan"/>), counts the crew's work and
    /// says what came of it. Deterministic for a seed and the same calls.
    /// </summary>
    public sealed class IncidentBoard
    {
        public const int MaxOpen = 3;
        public const float LeastGap = 25f;                   // s of quiet between two, at the worst
        const float CalmExtra = 90f, Jitter = 20f;

        readonly List<Incident> _open = new List<Incident>();
        readonly DeterministicRng _rng;
        float _quiet, _draw = -1f;
        public IReadOnlyList<Incident> Open => _open;
        /// <summary>Stretches every patience: somebody alone on board has to leave the wheel to answer.</summary>
        public float PatienceScale { get; set; } = 1f;
        public float SecondsLeft(in Incident i) => i.Overdue ? 0f : Math.Max(0f, IncidentRules.For(i.Kind).Patience * PatienceScale - i.Age);

        public IncidentBoard(ulong seed) => _rng = new DeterministicRng(seed);

        int Find(int passengerId) { for (int i = 0; i < _open.Count; i++) if (_open[i].PassengerId == passengerId) return i; return -1; }

        /// <summary>False when the board is full or this person already has one.</summary>
        public bool Start(IncidentKind kind, int passengerId)
        {
            if (_open.Count >= MaxOpen || Find(passengerId) >= 0) return false;
            _open.Add(new Incident { Kind = kind, PassengerId = passengerId });
            return true;
        }

        /// <summary>A crew member spent this long on the person. Progress is kept when they walk away.</summary>
        public void Work(int passengerId, StationId who, float seconds, List<IncidentNews> news)
        {
            int i = Find(passengerId);
            if (i < 0 || !(seconds > 0f)) return;
            var it = _open[i]; var rule = IncidentRules.For(it.Kind);
            it.Done += seconds / (who == rule.Best ? rule.Work * 0.5f : rule.Work);
            if (it.Done < 1f) { _open[i] = it; return; }
            _open.RemoveAt(i);
            news.Add(new IncidentNews(it, IncidentOutcome.Settled, who, 0));
        }

        /// <summary>The person is off the bus.</summary>
        public void Gone(int passengerId, List<IncidentNews> news)
        {
            int i = Find(passengerId);
            if (i < 0) return;
            var it = _open[i]; _open.RemoveAt(i);
            news.Add(new IncidentNews(it, IncidentOutcome.Left, default, 0));
        }

        public void Step(float dt, List<IncidentNews> news)
        {
            if (!(dt > 0f)) return;
            for (int i = 0; i < _open.Count; i++)
            {
                var it = _open[i]; it.Age += dt;
                if (!it.Overdue && it.Age >= IncidentRules.For(it.Kind).Patience * PatienceScale)
                {
                    it.Overdue = true;
                    news.Add(new IncidentNews(it, IncidentOutcome.Ignored, default, IncidentRules.For(it.Kind).Fine));
                }
                _open[i] = it;
            }
        }

        /// <summary>
        /// Maybe start the next one. hazard is the level's 0..1: nothing at 0, and the higher it is the shorter the quiet between.
        /// </summary>
        public Incident? Plan(float dt, float hazard, IReadOnlyList<IncidentCandidate> aboard)
        {
            if (!(hazard > 0f) || !(dt > 0f) || aboard == null) return null;
            if (_draw < 0f) _draw = _rng.NextFloat();
            _quiet += dt;
            if (_quiet < LeastGap + (1f - Math.Min(1f, hazard)) * CalmExtra + _draw * Jitter) return null;
            if (_open.Count >= MaxOpen) return null;

            // the kind first, so that a kind many types can do does not crowd out the rest; then who on board fits it
            var kinds = (IncidentKind[])Enum.GetValues(typeof(IncidentKind));
            var possible = new List<IncidentKind>();
            foreach (var k in kinds) if (Total(k, aboard) > 0f) possible.Add(k);
            if (possible.Count == 0) return null;
            var kind = possible[_rng.NextInt(possible.Count)];
            float roll = _rng.NextFloat() * Total(kind, aboard);
            foreach (var c in aboard)
            {
                float w = Fit(kind, c);
                if (w <= 0f) continue;
                roll -= w;
                if (roll <= 0f && Start(kind, c.Id)) { _quiet = 0f; _draw = -1f; return _open[_open.Count - 1]; }
            }
            return null;
        }

        float Fit(IncidentKind kind, in IncidentCandidate c)
        {
            if (Find(c.Id) >= 0 || kind == IncidentKind.AisleBlock && c.Seated || kind == IncidentKind.Dozing && !c.Seated) return 0f;
            return IncidentRules.Weight(kind, c.Archetype);
        }

        float Total(IncidentKind kind, IReadOnlyList<IncidentCandidate> aboard)
        {
            float sum = 0f;
            for (int i = 0; i < aboard.Count; i++) sum += Fit(kind, aboard[i]);
            return sum;
        }
    }
}
