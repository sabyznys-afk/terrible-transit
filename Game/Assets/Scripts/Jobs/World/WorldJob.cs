using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.World
{
    /// <summary>A place in or beside the bus where work is done on foot. The game knows where each one is.</summary>
    public enum JobSpot : byte
    {
        None, KitRack, RampDoor, RampFoot, Bay, FrontDoor, Kerb, PrioritySeat, BackSeat, LuggageRack, Cab, Assembly,
        AisleFront, AisleMiddle, AisleRear, Stores, SupplyRack, BagPile, HoldFront, HoldMiddle, HoldRear, Bin,
        Tyres, DoorCheck, Lamps, Engine, Boot, Inlet, Triangle, Count
    }

    /// <summary>Something that can be seen in the world: carried, set down, or lying there until it is dealt with.</summary>
    public enum JobItem : byte { None, Person, Wheelchair, Stroller, Suitcase, Bag, Crate, BinBag, Straps, Can, Triangle, Litter }

    /// <summary>Things that stay switched on until something switches them off.</summary>
    [Flags]
    public enum JobMarks : byte { None = 0, Ramp = 1, Straps = 2, Hazards = 4, Exits = 8 }

    /// <summary>One thing to do at one place.</summary>
    public sealed class JobAct
    {
        public JobSpot Spot;
        /// <summary>String-table key of the contextual prompt.</summary>
        public string Prompt;
        /// <summary>Seconds the player has to stay at it; 0 is done at the press.</summary>
        public float Hold;
        /// <summary>A tempting wrong choice: it counts as a mistake and the stage stays.</summary>
        public bool Wrong;
        /// <summary>Picked up here, or put down here.</summary>
        public JobItem Take, Drop;
        public JobMarks Sets, Clears;
        /// <summary>Only with the doors open (the ramp, and anything beside the bus).</summary>
        public bool NeedsDoors;
        /// <summary>A group of passengers stands here and leaves for the assembly point when this is done.</summary>
        public bool Crowd;
        /// <summary>Lies here until this is done.</summary>
        public JobItem Lies;
    }

    /// <summary>A step: every act of it in any order, or (when not <see cref="All"/>) the one right act among choices.</summary>
    public sealed class JobStage
    {
        public bool All;
        public JobAct[] Acts;
        /// <summary>An extra line for the objective card, with its arguments.</summary>
        public string Hint;
        public string[] HintArgs;
    }

    /// <summary>
    /// A job done on foot: walk to a place, read the prompt, act. The plan follows from the seed alone, so a client that is told
    /// the seed, the stage and the acts done shows the same prompts and objects as the host. Keys pressed at the panel do
    /// nothing here; only Cancel does.
    /// </summary>
    public abstract class WorldJob : Job, IReadsBus
    {
        JobStage[] _stages = Array.Empty<JobStage>();
        protected BusReport Report;
        protected float Elapsed;
        public int Mistakes { get; private set; }
        public int Seed { get; private set; }
        public int Stage { get; private set; }
        /// <summary>Bit n: act n of the present stage is done.</summary>
        public int DoneMask { get; private set; }
        public IReadOnlyList<JobStage> Stages => _stages;

        public void Read(in BusReport report) => Report = report;

        /// <summary>The seed's plan. It may draw on <see cref="Job.Random"/> only.</summary>
        protected abstract JobStage[] Plan();
        protected abstract JobOutcome Reckon();
        /// <summary>Seconds the job may take before it is failed; 0 is no limit.</summary>
        protected virtual float LimitSeconds => 0f;
        protected virtual JobOutcome TimedOut => default;

        protected override void Begin(in JobWorld world)
        {
            Elapsed = 0f; Mistakes = 0; Stage = 0; DoneMask = 0;
            _stages = Plan();
            InstructionKey = _stages[0].Acts[0].Prompt;
        }

        public new bool Start(in JobWorld world, int seed)
        {
            if (!base.Start(world, seed)) return false;
            Seed = seed;
            return true;
        }

        protected override void On(JobInput input, in JobWorld world) { }

        protected override void Tick(float seconds, in JobWorld world)
        {
            Elapsed += seconds;
            if (LimitSeconds > 0f && Elapsed >= LimitSeconds) Finish(false, TimedOut);
        }

        public bool IsDone(int act) => (DoneMask & (1 << act)) != 0;
        public JobStage Current => State == JobState.Active && Stage < _stages.Length ? _stages[Stage] : null;

        /// <summary>The act still open at this place, or null.</summary>
        public JobAct ActAt(JobSpot spot)
        {
            var stage = Current;
            if (stage == null) return null;
            for (int i = 0; i < stage.Acts.Length; i++)
                if (stage.Acts[i].Spot == spot && !IsDone(i)) return stage.Acts[i];
            return null;
        }

        /// <summary>Do what is to be done at this place. False when there is nothing, or the choice was wrong.</summary>
        public bool Do(JobSpot spot)
        {
            var act = ActAt(spot);
            if (act == null) return false;
            if (act.Wrong) { Mistakes++; Spoil(); Cue(JobCue.Bad); return false; }
            var stage = _stages[Stage];
            DoneMask |= 1 << Array.IndexOf(stage.Acts, act);
            bool through = !stage.All || DoneMask == (1 << stage.Acts.Length) - 1;
            Cue(through ? JobCue.Good : JobCue.Work);
            if (!through) { Point(); return true; }
            Stage++; DoneMask = 0;
            Progress = Stage / (float)_stages.Length;
            if (Stage >= _stages.Length) { var o = Reckon(); Finish(Succeeds, o); }
            else Point();
            return true;
        }

        protected virtual bool Succeeds => Mistakes <= 1;

        void Point()
        {
            var acts = _stages[Stage].Acts;
            for (int i = 0; i < acts.Length; i++)
                if (!IsDone(i) && !acts[i].Wrong) { InstructionKey = acts[i].Prompt; return; }
        }

        /// <summary>A client's copy: the host's seed and place in the plan.</summary>
        public void Mirror(int seed, int stage, int mask)
        {
            if (State != JobState.Active || Seed != seed)
            {
                Abandon();
                if (!Start(new JobWorld { AtDepot = true, AtStop = true, DoorsOpen = true }, seed)) return;
            }
            Stage = Math.Max(0, Math.Min(_stages.Length - 1, stage));
            DoneMask = mask;
            Progress = Stage / (float)_stages.Length;
            Point();
        }

        /// <summary>What is switched on, from the stages passed and the acts done.</summary>
        public JobMarks Marks
        {
            get
            {
                var marks = JobMarks.None;
                for (int s = 0; s <= Stage && s < _stages.Length; s++)
                    for (int i = 0; i < _stages[s].Acts.Length; i++)
                    {
                        var act = _stages[s].Acts[i];
                        if (act.Wrong || s == Stage && !IsDone(i)) continue;
                        marks = (marks | act.Sets) & ~act.Clears;
                    }
                return marks;
            }
        }

        public override void Describe(List<JobLine> lines)
        {
            var stage = Current;
            if (stage == null) return;
            if (stage.Hint != null) lines.Add(new JobLine(stage.Hint, false, stage.HintArgs));
            for (int i = 0; i < stage.Acts.Length; i++)
                if (!IsDone(i)) lines.Add(new JobLine(stage.Acts[i].Prompt));
        }

        /// <summary>Less goodwill the longer it took beyond <paramref name="par"/> seconds, and for every mistake.</summary>
        protected float Goodwill(float best, float par) =>
            Math.Max(-20f, best - 3f * Mistakes - Math.Max(0f, Elapsed - par) / 10f);

        // ---- plan helpers ----

        protected static JobStage Step(params JobAct[] acts) => new JobStage { Acts = acts };
        protected static JobStage Every(params JobAct[] acts) => new JobStage { All = true, Acts = acts };
        protected JobAct At(JobSpot spot, string prompt, float hold = 0f) => new JobAct { Spot = spot, Prompt = "job." + Id + ".at." + prompt, Hold = hold };
    }
}
