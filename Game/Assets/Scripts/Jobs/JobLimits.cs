namespace TerribleTransit.Jobs
{
    /// <summary>How often a job can be done for gain.</summary>
    public enum JobRepeat { Unlimited, PerShift, PerStop, PerLeg }

    /// <summary>
    /// Keeps the jobs from being a money or goodwill farm. A job that has paid is written down under <see cref="KeyOf"/> in the
    /// company's books and stays there until a shift is finished, so restarting a shift does not offer it again.
    /// </summary>
    public static class JobLimits
    {
        public const string DoneHereKey = "job.no.done_stop", DoneShiftKey = "job.no.done_shift";

        public static JobRepeat Of(string jobId)
        {
            switch (jobId)
            {
                case "ticketsales": case "luggage": case "wheelchair": case "assist": return JobRepeat.PerStop;      // whoever is at this stop
                case "ticketcheck": case "interior": return JobRepeat.PerLeg;      // new riders and new litter after a served stop
                case "refuel_emergency": return JobRepeat.Unlimited;               // costs money, and only with the tank near empty
                default: return JobRepeat.PerShift;
            }
        }

        /// <param name="stop">The docked stop, or -1 when at none (the depot).</param>
        /// <param name="served">Stops served so far this shift.</param>
        /// <param name="leg">The leg of a run with several; each starts its count of served stops again.</param>
        /// <returns>What to write down for this job here and now; null when it is never limited.</returns>
        public static string KeyOf(string jobId, int line, int stop, int served, int leg = 0)
        {
            var on = leg > 0 ? ".on" + leg : "";
            switch (Of(jobId))
            {
                case JobRepeat.PerStop: return jobId + "@" + line + "." + stop + on;
                case JobRepeat.PerLeg: return jobId + "@" + line + ".leg" + served + on;
                case JobRepeat.PerShift: return jobId;
                default: return null;
            }
        }

        /// <summary>The string-table key saying why the job is not on offer.</summary>
        public static string ReasonOf(string jobId) => Of(jobId) == JobRepeat.PerShift ? DoneShiftKey : DoneHereKey;

        /// <summary>
        /// Whether this attempt uses the job up. One that was given up or interrupted does so once a mistake was made, so a bad
        /// start cannot be thrown away and drawn again.
        /// </summary>
        public static bool UsesUp(Job job) =>
            job.State == JobState.Abandoned ? job.Spoiled
            : UsesUp(job.State == JobState.Succeeded, job.Outcome) || job.Interrupted && job.Spoiled;

        /// <summary>Whether an outcome uses the job up: an attempt that gained nothing may be tried again.</summary>
        public static bool UsesUp(bool succeeded, in JobOutcome o) =>
            succeeded || o.Cash > 0 || o.Satisfaction > 0f || o.Cleanliness > 0f || o.Condition > 0f || o.FuelLitres > 0f;
    }

    /// <summary>
    /// What a job's work plausibly puts right on a bus system. Only a succeeded job repairs, only the systems it worked on,
    /// and never the crash damage of the body (that is the workshop's, paid by the part).
    /// </summary>
    public static class JobRepairs
    {
        /// <summary>Engine wear a fluids top-up takes away.</summary>
        public const float TopUpWear = 30f;

        /// <param name="system">The order of the simulation's BusSystem: engine, tyres, brakes, door, lights.</param>
        /// <param name="failed">The system has broken down.</param>
        /// <returns>The wear the system has afterwards.</returns>
        public static float WearAfter(string jobId, int system, float wear, bool failed)
        {
            switch (jobId)
            {
                case "tyres": return system == 1 ? 0f : wear;                        // new tyres and set pressures
                case "fluids": return system == 0 && !failed ? System.Math.Max(0f, wear - TopUpWear) : wear;
                case "inspection": return failed ? wear : 0f;                        // small defects; a breakdown needs the mechanic
                default: return wear;
            }
        }
    }
}
