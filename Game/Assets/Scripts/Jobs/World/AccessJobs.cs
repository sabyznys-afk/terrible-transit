using System.Collections.Generic;

namespace TerribleTransit.Jobs.World
{
    /// <summary>
    /// Wheelchair boarding: clear the bay, deploy the ramp, check that it sits flat (sometimes it does not), push the rider
    /// aboard, park the chair, fit the straps and stow the ramp.
    /// </summary>
    public sealed class WheelchairJob : WorldJob
    {
        public const float ParSeconds = 60f;
        public override string Id => "wheelchair";
        public override JobGroup Group => JobGroup.Passengers;
        protected override string Blocked(in JobWorld world) =>
            !world.AtStop && !world.AtDepot ? "job.no.depot_or_stop" : world.DoorsOpen ? null : "job.no.doors";

        protected override JobStage[] Plan()
        {
            var stages = new List<JobStage> { Step(At(JobSpot.Bay, "prepare", 2f)), Step(Ramp("deploy", true)), Step(Check("verify")) };
            if (Random.Next(3) == 0)
            {
                var reseat = Ramp("reseat", true); reseat.Clears = JobMarks.None;
                stages[2].Hint = "job.wheelchair.gap";
                stages.Add(Step(reseat));
                stages.Add(Step(Check("verify")));
            }
            var push = At(JobSpot.RampFoot, "push"); push.Take = JobItem.Wheelchair; push.NeedsDoors = true;
            var park = At(JobSpot.Bay, "park", 1f); park.Drop = JobItem.Wheelchair;
            var take = At(JobSpot.KitRack, "straps"); take.Take = JobItem.Straps;
            var fit = At(JobSpot.Bay, "secure", 3f); fit.Drop = JobItem.Straps; fit.Sets = JobMarks.Straps;
            var stow = Ramp("stow", false);
            stages.AddRange(new[] { Step(push), Step(park), Step(take), Step(fit), Step(stow) });
            return stages.ToArray();
        }

        JobAct Ramp(string key, bool out_)
        {
            var act = At(JobSpot.RampDoor, key, 2f);
            if (out_) act.Sets = JobMarks.Ramp; else act.Clears = JobMarks.Ramp;
            act.NeedsDoors = true;
            return act;
        }

        JobAct Check(string key)
        {
            var act = At(JobSpot.RampFoot, key, 1f); act.NeedsDoors = true;
            return act;
        }

        protected override JobOutcome Reckon() => new JobOutcome { Cash = 20, Satisfaction = Goodwill(12f, ParSeconds), DelaySeconds = Elapsed };
    }

    /// <summary>
    /// Helping someone aboard: an elderly rider, one with a suitcase, or a parent with a stroller (which the seed picks).
    /// Taking the right place matters; so does not keeping the bus waiting.
    /// </summary>
    public sealed class AssistJob : WorldJob
    {
        public const float ParSeconds = 45f;
        public override string Id => "assist";
        public override JobGroup Group => JobGroup.Passengers;
        protected override string Blocked(in JobWorld world) =>
            !world.AtStop && !world.AtDepot ? "job.no.depot_or_stop" : world.DoorsOpen ? null : "job.no.doors";

        /// <summary>0 elderly, 1 luggage, 2 stroller.</summary>
        public int Who { get; private set; }

        protected override JobStage[] Plan()
        {
            Who = Random.Next(3);
            var stages = new List<JobStage>();
            if (Who == 2)
            {
                var deploy = At(JobSpot.RampDoor, "ramp", 2f); deploy.Sets = JobMarks.Ramp; deploy.NeedsDoors = true;
                var take = At(JobSpot.Kerb, "stroller"); take.Take = JobItem.Stroller; take.NeedsDoors = true;
                var park = At(JobSpot.Bay, "bay"); park.Drop = JobItem.Stroller;
                var wrong = At(JobSpot.PrioritySeat, "stroller_aisle"); wrong.Wrong = true;
                var brake = At(JobSpot.Bay, "brake", 1.5f);
                var stow = At(JobSpot.RampDoor, "stow", 2f); stow.Clears = JobMarks.Ramp; stow.NeedsDoors = true;
                stages.AddRange(new[] { Step(deploy), Step(take), Step(park, wrong), Step(brake), Step(stow) });
            }
            else
            {
                if (Who == 1)
                {
                    var take = At(JobSpot.Kerb, "case"); take.Take = JobItem.Suitcase; take.NeedsDoors = true;
                    var rack = At(JobSpot.LuggageRack, "rack", 1f); rack.Drop = JobItem.Suitcase;
                    var aisle = At(JobSpot.BackSeat, "case_aisle"); aisle.Wrong = true;
                    stages.Add(Step(take)); stages.Add(Step(rack, aisle));
                }
                var arm = At(JobSpot.Kerb, "arm"); arm.Take = JobItem.Person; arm.NeedsDoors = true;
                var seat = At(JobSpot.PrioritySeat, "seat", 1f); seat.Drop = JobItem.Person;
                var back = At(JobSpot.BackSeat, "seat_back"); back.Wrong = true;
                stages.Add(Step(arm)); stages.Add(Step(seat, back));
                stages.Add(Step(At(JobSpot.PrioritySeat, "settled", 2f)));
                stages.Add(Step(At(JobSpot.FrontDoor, "clear")));
            }
            stages[0].Hint = "job.assist.who." + Who;
            return stages.ToArray();
        }

        protected override JobOutcome Reckon() => new JobOutcome { Cash = 10, Satisfaction = Goodwill(10f, ParSeconds), DelaySeconds = Elapsed };
    }

    /// <summary>
    /// Emergency evacuation: assess, secure the bus, open both exits, send every group out, count them at the assembly point
    /// (sometimes one is missing) and report. Taking too long fails it.
    /// </summary>
    public sealed class EvacuationJob : WorldJob
    {
        public const float Limit = 180f, ParSeconds = 60f;
        public override string Id => "evacuation";
        public override JobGroup Group => JobGroup.Road;
        protected override float LimitSeconds => Limit;
        protected override JobOutcome TimedOut => new JobOutcome { Satisfaction = -20f, DelaySeconds = Limit };

        protected override JobStage[] Plan()
        {
            var secure = At(JobSpot.Cab, "secure", 2f); secure.Sets = JobMarks.Hazards;
            var front = At(JobSpot.FrontDoor, "exit_front", 1f); front.Sets = JobMarks.Exits;
            var middle = At(JobSpot.RampDoor, "exit_middle", 1f); middle.Sets = JobMarks.Exits;
            var stages = new List<JobStage>
            {
                Step(At(JobSpot.Cab, "assess", 2f)), Step(secure), Every(front, middle),
                Every(Group_(JobSpot.AisleFront, "guide_front"), Group_(JobSpot.AisleMiddle, "guide_middle"), Group_(JobSpot.AisleRear, "guide_rear")),
                Step(Outside(JobSpot.Assembly, "count"))
            };
            if (Random.Next(3) == 0)
            {
                var search = At(JobSpot.BackSeat, "search", 2f);
                var found = Step(search); found.Hint = "job.evacuation.missing";
                stages.Add(found);
                stages.Add(Step(Outside(JobSpot.Assembly, "recount")));
            }
            stages.Add(Step(At(JobSpot.Cab, "report")));
            return stages.ToArray();
        }

        JobAct Group_(JobSpot spot, string key) { var act = At(spot, key, 1.5f); act.Crowd = true; return act; }
        JobAct Outside(JobSpot spot, string key) { var act = At(spot, key, 3f); act.NeedsDoors = true; return act; }

        protected override bool Succeeds => true;
        protected override JobOutcome Reckon() => new JobOutcome { Cash = 40, Satisfaction = Goodwill(10f, ParSeconds), DelaySeconds = Elapsed };
    }
}
