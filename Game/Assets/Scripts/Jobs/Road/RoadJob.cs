using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>What the eight road jobs share: a clock, the running result and line helpers.</summary>
    public abstract class RoadJob : Job
    {
        protected float Elapsed;
        protected int Mistakes;
        protected JobOutcome Sum;

        protected string K(string suffix) => "job." + Id + "." + suffix;
        protected static JobLine Line(string key, params string[] args) => new JobLine(key, false, args);
        protected static JobLine Choice(string key, bool selected, params string[] args) => new JobLine(key, selected, args);

        protected override void Begin(in JobWorld world)
        {
            Elapsed = 0f; Mistakes = 0; Sum = default;
            Reset(world);
        }

        protected override void Tick(float seconds, in JobWorld world)
        {
            Elapsed += seconds;
            Advance(seconds, world);
        }

        public override void Describe(List<JobLine> lines)
        {
            if (State != JobState.Idle) Write(lines);
        }

        protected abstract void Reset(in JobWorld world);
        protected virtual void Advance(float seconds, in JobWorld world) { }
        protected abstract void Write(List<JobLine> lines);

        protected void Mistake()
        {
            Mistakes++;
            Spoil();
            Cue(JobCue.Bad);
        }

        protected void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Next(i + 1);
                T t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }
    }
}
