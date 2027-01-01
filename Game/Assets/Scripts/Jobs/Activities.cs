using System;
using System.Collections.Generic;
using TerribleTransit.Jobs.World;

namespace TerribleTransit.Jobs
{
    /// <summary>
    /// The twenty activities the game offers, a fresh set each call, always in the same order (the index goes over the wire).
    /// Those that are done on foot take the place of the panel job of the same name.
    /// </summary>
    public static class Activities
    {
        public const int Count = 20;

        public static List<Job> All()
        {
            var jobs = new List<Job>(DepotJobs.All());
            jobs.AddRange(RoadJobs.All());
            foreach (var physical in new WorldJob[] { new LuggageWorldJob(), new RestockWorldJob(), new InteriorWorldJob(), new InspectionWorldJob(), new RefuelWorldJob() })
                jobs[jobs.FindIndex(j => j.Id == physical.Id)] = physical;
            jobs.Add(new WheelchairJob()); jobs.Add(new AssistJob()); jobs.Add(new EvacuationJob());
            return jobs;
        }
    }

    /// <summary>
    /// Keeps a company without money from getting goods for nothing: where a job's cost buys something and the cost cannot be
    /// paid, nothing is bought and nothing is charged. Fines and other penalties are not purchases.
    /// </summary>
    public static class JobCosts
    {
        public static bool Buys(string jobId)
        {
            switch (jobId)
            {
                case "tyres": case "fluids": case "refuel_emergency": case "restock": case "wash": case "interior": case "inspection": return true;
                default: return false;
            }
        }

        public static JobOutcome Settle(string jobId, JobOutcome outcome, double cash, out bool unpaid)
        {
            unpaid = outcome.Cash < 0 && -outcome.Cash > cash && Buys(jobId);
            if (!unpaid) return outcome;
            outcome.Cash = 0;
            outcome.FuelLitres = 0f;
            outcome.Cleanliness = Math.Min(0f, outcome.Cleanliness);
            outcome.Condition = Math.Min(0f, outcome.Condition);
            outcome.Satisfaction = Math.Min(0f, outcome.Satisfaction);
            return outcome;
        }
    }
}
