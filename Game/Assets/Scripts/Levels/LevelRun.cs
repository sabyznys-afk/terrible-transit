using System;

namespace TerribleTransit.Levels
{
    public enum LevelStatus { Running, Passed, Failed }
    public enum LevelFailReason { None, BusDestroyed, TooManyAngry, TooManyMissedStops, BrokenDownTooLong, TimeUp, Abandoned }

    /// <summary>What the game reports each step. Angry, missed and progress are those of the current leg only.</summary>
    public struct LevelInput
    {
        public float Dt;
        public int LegAngryLeavers, LegMissedStops;
        /// <summary>1 = sound, 0 = destroyed. Leave at 1 when the game has no damage model.</summary>
        public float BusHealth01;
        /// <summary>The bus cannot run properly right now (fuse, flat tyre, empty tank).</summary>
        public bool BrokenDown;
        /// <summary>0..1 of the current leg driven; only used to pay for a failed attempt.</summary>
        public float LegProgress01;
        /// <summary>The current leg's route is finished. Report it for one step only.</summary>
        public bool LegCompleted;

        public static LevelInput Healthy(float dt) => new LevelInput { Dt = dt, BusHealth01 = 1f };
    }

    /// <summary>
    /// One attempt at one level. Pure and deterministic: the same inputs give the same result. Once passed or failed it ignores further steps.
    /// Failure is checked before completion, so finishing late or with one angry passenger too many is a fail.
    /// </summary>
    public sealed class LevelRun
    {
        public LevelRules Rules { get; }
        public LevelStatus Status { get; private set; }
        public LevelFailReason Reason { get; private set; }
        public float ElapsedSec => (float)_elapsed;
        public float RemainingSec => Math.Max(0f, Rules.TimeLimitSec - ElapsedSec);
        /// <summary>Index of the leg being driven.</summary>
        public int Leg { get; private set; }
        public float BrokenDownSec => (float)_broken;
        public int Angry => _angry + _legAngry;
        public int MissedStops => _missed + _legMissed;
        /// <summary>0..1 of the whole level driven.</summary>
        public float Progress01 => Status == LevelStatus.Passed ? 1f : Math.Min(1f, (Leg + _legProgress) / Rules.Legs.Count);

        double _elapsed, _broken;   // double: tens of thousands of small frame times must not drift
        int _angry, _missed, _legAngry, _legMissed; float _legProgress;

        public LevelRun(LevelRules rules) { Rules = rules ?? throw new ArgumentNullException(nameof(rules)); }

        /// <summary>Advances the clock and judges. When a leg completes and another follows, <see cref="Leg"/> goes up by one and the status stays Running.</summary>
        public LevelStatus Step(in LevelInput input)
        {
            if (Status != LevelStatus.Running) return Status;
            float dt = input.Dt > 0f && !float.IsInfinity(input.Dt) ? input.Dt : 0f;
            _elapsed += dt;
            _broken = input.BrokenDown ? _broken + dt : 0d;
            _legAngry = Math.Max(_legAngry, input.LegAngryLeavers);
            _legMissed = Math.Max(_legMissed, input.LegMissedStops);
            if (input.LegProgress01 > _legProgress) _legProgress = Math.Min(1f, input.LegProgress01);

            if (!(input.BusHealth01 > 0f)) return Fail(LevelFailReason.BusDestroyed);
            if (Angry > Rules.MaxAngry) return Fail(LevelFailReason.TooManyAngry);
            if (MissedStops > Rules.MaxMissedStops) return Fail(LevelFailReason.TooManyMissedStops);
            if (BrokenDownSec > Rules.BreakdownGraceSec) return Fail(LevelFailReason.BrokenDownTooLong);
            if (ElapsedSec > Rules.TimeLimitSec) return Fail(LevelFailReason.TimeUp);

            if (input.LegCompleted)
            {
                if (Leg >= Rules.Legs.Count - 1) return Status = LevelStatus.Passed;
                Leg++; _angry += _legAngry; _missed += _legMissed; _legAngry = _legMissed = 0; _legProgress = 0f;
            }
            return Status;
        }

        /// <summary>A08: angry leavers and missed stops of the legs already driven.</summary>
        public int PriorAngry => _angry;
        public int PriorMissed => _missed;

        /// <summary>A08: take up a running attempt where a checkpoint left it. The leg on the road reports its own counts again.</summary>
        public void Resume(int leg, float elapsedSec, int priorAngry, int priorMissed, float legProgress01)
        {
            if (Status != LevelStatus.Running) return;
            Leg = Math.Max(0, Math.Min(Rules.Legs.Count - 1, leg));
            _elapsed = Math.Max(0f, elapsedSec);
            _angry = Math.Max(0, priorAngry); _missed = Math.Max(0, priorMissed); _legAngry = _legMissed = 0;
            _legProgress = Math.Max(0f, Math.Min(1f, legProgress01));
        }

        /// <summary>The crew gives up (restart or quit): counts as a failed attempt.</summary>
        public void Abandon() { if (Status == LevelStatus.Running) Fail(LevelFailReason.Abandoned); }

        LevelStatus Fail(LevelFailReason reason) { Reason = reason; return Status = LevelStatus.Failed; }
    }
}
