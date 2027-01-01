using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Jobs.Depot;

namespace TerribleTransit.Jobs
{
    /// <summary>What the game knows about the bus and hands to a job before it starts.</summary>
    public struct BusReport
    {
        /// <summary>1 clean, 0 filthy.</summary>
        public float Cleanliness;
        /// <summary>Wear 0..100 of engine, tyres, brakes, door, lights (the order of the simulation's BusSystem). May be null.</summary>
        public float[] Wear;
        public float WearOf(int system) => Wear != null && system >= 0 && system < Wear.Length ? Wear[system] : 0f;
    }

    public interface IReadsBus { void Read(in BusReport report); }

    /// <summary>Which bus systems a succeeded job put right: bit n is system n of <see cref="BusReport.Wear"/>.</summary>
    public interface IRepairsBus { int RepairMask { get; } }

    /// <summary>The depot activities, a fresh set each call.</summary>
    public static class DepotJobs
    {
        public static IEnumerable<Job> All() => new Job[]
        {
            new RestockJob(), new WashJob(), new InteriorJob(), new InspectionJob(), new TyreJob(),
            new FluidsJob(), new LuggageJob(), new HandoverJob(), new EmergencyRefuelJob()
        };
    }
}

namespace TerribleTransit.Jobs.Depot
{
    /// <summary>What the depot jobs share: the bus report, a clock, mistakes and a line of feedback.</summary>
    public abstract class DepotJob : Job, IReadsBus
    {
        /// <summary>Wear at which a system is defective (the depot's own figure for a fault).</summary>
        protected const float FaultAt = 15f;

        protected BusReport Report;
        protected float Elapsed;
        internal int Mistakes;
        string _note;

        public void Read(in BusReport report) => Report = report;
        public override JobGroup Group => JobGroup.Depot;
        protected string K(string suffix) => "job." + Id + "." + suffix;
        protected override string Blocked(in JobWorld world) => world.AtDepot ? null : "job.no.depot";

        protected override void Begin(in JobWorld world) { Elapsed = 0f; Mistakes = 0; _note = null; Setup(world); }
        protected override void Tick(float seconds, in JobWorld world) => Elapsed += seconds;
        protected abstract void Setup(in JobWorld world);
        protected abstract void Write(List<JobLine> lines);

        public override void Describe(List<JobLine> lines)
        {
            if (State == JobState.Idle) return;
            Write(lines);
            if (_note != null) lines.Add(new JobLine(_note));
        }

        protected void Good(string note, JobCue cue = JobCue.Good) { _note = K(note); Cue(cue); }
        protected void Bad(string note) { Mistakes++; Spoil(); _note = K(note); Cue(JobCue.Bad); }

        protected static JobLine Line(string key, params string[] args) => new JobLine(key, false, args);
        protected static JobLine Pick(string key, bool selected, params string[] args) => new JobLine(key, selected, args);
        protected static string N(int v) => v.ToString(CultureInfo.InvariantCulture);
        protected static string Tenths(int v) => (v / 10f).ToString("0.0", CultureInfo.InvariantCulture);

        protected void Shuffle(int[] list)
        {
            for (int i = list.Length - 1; i > 0; i--)
            {
                int j = Random.Next(i + 1);
                int t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }
    }
}
