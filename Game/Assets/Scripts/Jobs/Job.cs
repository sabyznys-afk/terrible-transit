using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs
{
    public enum JobGroup { Depot, Passengers, Road }
    public enum JobState { Idle, Active, Succeeded, Failed, Abandoned }

    /// <summary>What the player can do in a job. The game maps keys and pad buttons onto these.</summary>
    public enum JobInput { Use, Cancel, Left, Right, Up, Down, Option1, Option2, Option3, Option4 }

    /// <summary>Sounds a job asks for; the game plays them.</summary>
    public enum JobCue { Select, Good, Bad, Work, Pour, Coins, Done, Failed }

    /// <summary>What a job may know about the world. The game fills it every step.</summary>
    public struct JobWorld
    {
        public float SpeedMps;
        public bool ParkingBrake, EngineRunning, DoorsOpen, LightsOn, AtDepot, AtFuelPump, AtStop, Night, Raining;
        /// <summary>Fuel left, 0 to 1.</summary>
        public float Fuel;
    }

    /// <summary>What a finished (or failed) job does to the company, the bus and the shift.</summary>
    public struct JobOutcome
    {
        /// <summary>Money in the company's cash units; negative is a cost.</summary>
        public double Cash;
        /// <summary>Change in passenger satisfaction, -100 to 100.</summary>
        public float Satisfaction;
        /// <summary>Change in bus cleanliness, -1 to 1.</summary>
        public float Cleanliness;
        /// <summary>Change in the bus's mechanical condition, -1 to 1.</summary>
        public float Condition;
        /// <summary>Litres of fuel put in.</summary>
        public float FuelLitres;
        /// <summary>Seconds this cost the timetable.</summary>
        public float DelaySeconds;
    }

    /// <summary>One line of the job's panel. Args that start with "job." are string-table keys, others are shown as they are.</summary>
    public readonly struct JobLine
    {
        public readonly string Key;
        public readonly string[] Args;
        public readonly bool Selected;
        public JobLine(string key, bool selected = false, params string[] args) { Key = key; Selected = selected; Args = args ?? Array.Empty<string>(); }
    }

    /// <summary>
    /// One activity. Engine-free: the game draws <see cref="Describe"/>, plays the cues and applies the outcome.
    /// A subclass keeps its own state, reacts in <see cref="On"/> and <see cref="Tick"/>, and ends with <see cref="Finish"/>.
    /// Every job's name is the key "job.&lt;Id>.name".
    /// </summary>
    public abstract class Job
    {
        readonly List<JobCue> _cues = new List<JobCue>();

        public abstract string Id { get; }
        public abstract JobGroup Group { get; }
        public string NameKey => "job." + Id + ".name";
        public JobState State { get; private set; } = JobState.Idle;
        /// <summary>String-table key of what to do now.</summary>
        public string InstructionKey { get; protected set; }
        /// <summary>0 to 1.</summary>
        public float Progress { get; protected set; }
        /// <summary>Valid once <see cref="State"/> is Succeeded or Failed.</summary>
        public JobOutcome Outcome { get; private set; }
        protected Random Random { get; private set; }
        /// <summary>A mistake has been made in this attempt: giving it up no longer gives a fresh one.</summary>
        public bool Spoiled { get; private set; }
        /// <summary>The attempt ended without its own reckoning: given up, or the bus moved off.</summary>
        public bool Interrupted { get; private set; }
        protected void Spoil() => Spoiled = true;
        /// <summary>The seed of the present or last attempt.</summary>
        public int Seed { get; private set; }

        /// <summary>Moving off ends the job as failed. Off for jobs done on the move.</summary>
        protected virtual bool NeedsStandingBus => true;

        /// <summary>Null when the world allows it, else a string-table key saying why not.</summary>
        protected virtual string Blocked(in JobWorld world) => null;

        public bool CanStart(in JobWorld world, out string reasonKey)
        {
            reasonKey = NeedsStandingBus && world.SpeedMps > 0.3f ? "job.no.moving" : Blocked(world);
            return reasonKey == null && State != JobState.Active;
        }

        /// <summary>The seed makes a job's choices (which ticket is false, which tyre is worn) repeatable.</summary>
        public bool Start(in JobWorld world, int seed)
        {
            if (!CanStart(world, out _)) return false;
            State = JobState.Active; Spoiled = Interrupted = false; Progress = 0f; Outcome = default; _cues.Clear();
            InstructionKey = "job." + Id + ".do";
            Random = new Random(seed); Seed = seed;
            Begin(world);
            return true;
        }

        public void Step(float seconds, in JobWorld world)
        {
            if (State != JobState.Active || seconds <= 0f) return;
            if (NeedsStandingBus && world.SpeedMps > 0.5f) { Interrupted = true; Finish(false, new JobOutcome { Satisfaction = -3f }); return; }
            Tick(seconds, world);
        }

        public void Press(JobInput input, in JobWorld world)
        {
            if (State != JobState.Active) return;
            if (input == JobInput.Cancel) Abandon();
            else On(input, world);
        }

        /// <summary>Always possible, so no job can lock the player in.</summary>
        public void Abandon()
        {
            if (State != JobState.Active) return;
            Interrupted = true;
            State = JobState.Abandoned;
        }

        /// <summary>The panel's lines as things stand.</summary>
        public abstract void Describe(List<JobLine> lines);

        protected abstract void Begin(in JobWorld world);
        protected abstract void On(JobInput input, in JobWorld world);
        protected virtual void Tick(float seconds, in JobWorld world) { }

        protected void Cue(JobCue cue) => _cues.Add(cue);

        public void TakeCues(List<JobCue> into) { into.AddRange(_cues); _cues.Clear(); }

        protected void Finish(bool succeeded, JobOutcome outcome)
        {
            if (State != JobState.Active) return;
            State = succeeded ? JobState.Succeeded : JobState.Failed;
            Outcome = outcome;
            if (succeeded) Progress = 1f;
            Cue(succeeded ? JobCue.Done : JobCue.Failed);
        }

        /// <summary>A cursor in a list of <paramref name="count"/>, wrapping round.</summary>
        protected static int Wrap(int value, int count) => ((value % count) + count) % count;
    }
}
