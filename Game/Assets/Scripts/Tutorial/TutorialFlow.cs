using System;
using TerribleTransit.Contracts;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Save;

namespace TerribleTransit.Tutorial
{
    public enum TutorialState { NotStarted, Active, Completed, Skipped }

    /// <summary>
    /// Engine free tutorial state machine for one player. The game feeds it events (<see cref="Notify"/>) and time
    /// (<see cref="Tick"/>); the UI shows <see cref="CurrentPromptKey"/> through the localisation layer. A step ends
    /// when its trigger has happened enough AND its prompt has been up for its dwell time. Events for other steps are
    /// ignored, so nothing can be completed in advance. Skip and replay are always possible.
    /// </summary>
    public sealed class TutorialFlow
    {
        readonly IReadOnlyList<TutorialStep> _steps;
        int _index;
        double _progress, _dwell;

        public TutorialState State { get; private set; } = TutorialState.NotStarted;
        public int ReplayCount { get; private set; }
        /// <summary>Seconds spent in the Active state since the last Start or Replay (simulated or real time, whatever Tick gets).</summary>
        public double ActiveSeconds { get; private set; }
        public event Action<TutorialFlow> Changed;

        public TutorialFlow(IReadOnlyList<TutorialStep> steps)
        {
            if (steps == null || steps.Count == 0) throw new ArgumentException("A tutorial needs steps.", nameof(steps));
            _steps = steps;
        }

        public int StepCount => _steps.Count;
        /// <summary>Zero based index of the current step; StepCount once completed.</summary>
        public int StepIndex => State == TutorialState.Completed ? _steps.Count : _index;
        public TutorialStep Current => State == TutorialState.Active ? _steps[_index] : null;
        public string CurrentPromptKey => Current?.PromptKey;
        public double StepProgress => State == TutorialState.Active ? Math.Min(1.0, _progress / _steps[_index].Target) : 0;

        /// <summary>First time offer: true while the player has never started, skipped or finished it.</summary>
        public bool ShouldOffer => State == TutorialState.NotStarted;

        public bool Start()
        {
            if (State != TutorialState.NotStarted) return false;
            Begin();
            return true;
        }

        /// <summary>Restart from the first step from any state (menu "replay tutorial").</summary>
        public void Replay()
        {
            ReplayCount++;
            Begin();
        }

        /// <summary>Leave the tutorial. Allowed before it starts and while it is running.</summary>
        public bool Skip()
        {
            if (State != TutorialState.NotStarted && State != TutorialState.Active) return false;
            State = TutorialState.Skipped;
            Changed?.Invoke(this);
            return true;
        }

        /// <summary>
        /// Leave the current step without it being done, because it cannot be done now (a gear step with an automatic box).
        /// Only while Active; the last step completes the tutorial. Returns false otherwise.
        /// </summary>
        public bool PassStep()
        {
            if (State != TutorialState.Active) return false;
            if (_index + 1 >= _steps.Count) State = TutorialState.Completed; else _index++;
            ResetStep();
            Changed?.Invoke(this);
            return true;
        }

        public void Tick(double seconds)
        {
            if (State != TutorialState.Active || seconds <= 0) return;
            ActiveSeconds += seconds;
            _dwell += seconds;
            TryAdvance();
        }

        /// <summary>Report a game event. Returns true if it counted towards the current step.</summary>
        public bool Notify(TutorialEvent ev, StationId? station = null, double amount = 1)
        {
            if (State != TutorialState.Active || amount <= 0) return false;
            var step = _steps[_index];
            if (ev != step.Trigger) return false;
            if (step.Trigger == TutorialEvent.StationEntered && step.Station.HasValue && station != step.Station) return false;
            _progress += amount;
            TryAdvance();
            if (State == TutorialState.Active && _steps[_index] == step) Changed?.Invoke(this);
            return true;
        }

        void Begin()
        {
            State = TutorialState.Active;
            _index = 0; ActiveSeconds = 0;
            ResetStep();
            Changed?.Invoke(this);
        }

        void ResetStep() { _progress = 0; _dwell = 0; }

        void TryAdvance()
        {
            bool moved = false;
            while (State == TutorialState.Active)
            {
                var s = _steps[_index];
                if (_progress < s.Target || _dwell < s.DwellSeconds) break;
                moved = true;
                if (_index + 1 >= _steps.Count) State = TutorialState.Completed;
                else _index++;
                ResetStep();
                break; // one step per call: the next prompt must be shown for its own dwell time
            }
            if (moved) Changed?.Invoke(this);
        }

        // ---- persistence: one single line save field, "v1;<state>;<step id or ->;<replays>" ----

        public string Serialize()
        {
            string id = State == TutorialState.Active ? _steps[_index].Id : "-";
            return "v1;" + State + ";" + id + ";" + ReplayCount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Restore from a saved field. Null or empty means nothing saved (NotStarted, true). A damaged field changes
        /// nothing and returns false. A saved step that no longer exists restarts the tutorial from step one.
        /// An active step resumes with its progress reset.
        /// </summary>
        public bool Restore(string saved)
        {
            if (string.IsNullOrEmpty(saved)) { State = TutorialState.NotStarted; _index = 0; ReplayCount = 0; ActiveSeconds = 0; ResetStep(); return true; }
            var p = saved.Split(';');
            if (p.Length != 4 || p[0] != "v1") return false;
            if (!Enum.TryParse(p[1], false, out TutorialState st) || !Enum.IsDefined(typeof(TutorialState), st)) return false;
            if (!int.TryParse(p[3], NumberStyles.None, CultureInfo.InvariantCulture, out int replays)) return false;
            int idx = 0;
            if (st == TutorialState.Active)
            {
                idx = _steps.Count; // unknown until found
                for (int i = 0; i < _steps.Count; i++) if (_steps[i].Id == p[2]) { idx = i; break; }
                if (idx == _steps.Count) idx = 0;
            }
            State = st; _index = idx; ReplayCount = replays; ActiveSeconds = 0; ResetStep();
            Changed?.Invoke(this);
            return true;
        }
    }

    /// <summary>When the tutorial starts by itself. Pure, so it is tested without the game.</summary>
    public static class TutorialPolicy
    {
        /// <summary>
        /// True on the first shift of day 1: never started, skipped or finished, no finished shift in the company save, and the level
        /// being played is level 1 (or 0, a game without levels). Skipped and Completed never start again by themselves.
        /// </summary>
        public static bool ShouldAutoStart(TutorialState state, int companyShifts, int activeLevel)
            => state == TutorialState.NotStarted && companyShifts == 0 && activeLevel <= 1;
    }

    /// <summary>Reads and writes the tutorial progress in a save document (field <see cref="Key"/>).</summary>
    public static class TutorialSave
    {
        public const string Key = "tutorial.progress";

        public static bool Load(SaveDocument doc, TutorialFlow flow)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (flow == null) throw new ArgumentNullException(nameof(flow));
            return flow.Restore(doc.Get(Key));
        }

        public static void Store(SaveDocument doc, TutorialFlow flow)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (flow == null) throw new ArgumentNullException(nameof(flow));
            doc.Set(Key, flow.Serialize());
        }
    }
}
