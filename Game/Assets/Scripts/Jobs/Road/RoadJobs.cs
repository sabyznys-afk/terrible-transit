using System.Collections.Generic;
using TerribleTransit.Jobs.Road;

namespace TerribleTransit.Jobs
{
    /// <summary>The passenger and road activities, a fresh set each call.</summary>
    public static class RoadJobs
    {
        public static IEnumerable<Job> All() => new Job[]
        {
            new TicketCheckJob(), new TicketSalesJob(), new LostPropertyJob(), new ConflictJob(),
            new FirstAidJob(), new BreakdownJob(), new AccidentJob(), new DetourJob()
        };
    }
}
