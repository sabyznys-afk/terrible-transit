using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Jobs;
using TerribleTransit.Jobs.Road;
using TerribleTransit.Jobs.World;

public class WorldJobTests
{
    static JobWorld Ready => new JobWorld { AtDepot = true, AtStop = true, DoorsOpen = true, Fuel = 0.05f };

    static T Started<T>(int seed) where T : WorldJob, new()
    {
        var job = new T();
        Assert.IsTrue(job.Start(Ready, seed), job.Id);
        return job;
    }

    static JobAct Right(WorldJob job) => job.Current.Acts.Where((a, i) => !a.Wrong && !job.IsDone(i)).First();

    static void Play(WorldJob job)
    {
        for (int i = 0; i < 100 && job.State == JobState.Active; i++) Assert.IsTrue(job.Do(Right(job).Spot), job.Id);
    }

    static IEnumerable<WorldJob> Physical() => Activities.All().OfType<WorldJob>();

    [Test]
    public void ThereAreExactlyTwentyActivitiesAndEveryOneStartsAndCanBeGivenUp()
    {
        var jobs = Activities.All();
        Assert.AreEqual(Activities.Count, jobs.Count);
        Assert.AreEqual(20, jobs.Select(j => j.Id).Distinct().Count());
        foreach (var job in jobs)
        {
            var road = Ready; road.AtDepot = false;                 // a breakdown happens out on the road
            bool started = job is WorldJob w ? w.Start(Ready, 5) : job.Start(job.Id == "breakdown" ? road : Ready, 5);
            Assert.IsTrue(started, job.Id);
            var lines = new List<JobLine>();
            job.Describe(lines);
            Assert.IsNotEmpty(lines, job.Id);
            job.Press(JobInput.Cancel, Ready);
            Assert.AreEqual(JobState.Abandoned, job.State, job.Id);
        }
    }

    [Test]
    public void EveryPhysicalJobCanBeFinishedForEverySeed()
    {
        Assert.AreEqual(8, Physical().Count());
        for (int seed = 0; seed < 60; seed++)
            foreach (var job in Physical())
            {
                Assert.IsTrue(job.Start(Ready, seed), job.Id);
                Play(job);
                Assert.AreEqual(JobState.Succeeded, job.State, job.Id + " seed " + seed);
                Assert.AreEqual(1f, job.Progress);
            }
    }

    [Test]
    public void AWheelchairRideDeploysSecuresAndStowsTheRamp()
    {
        var job = Started<WheelchairJob>(1);
        bool rampSeen = false, strapsSeen = false;
        while (job.State == JobState.Active)
        {
            job.Do(Right(job).Spot);
            rampSeen |= (job.Marks & JobMarks.Ramp) != 0;
            strapsSeen |= (job.Marks & JobMarks.Straps) != 0;
        }
        Assert.IsTrue(rampSeen && strapsSeen);
        Assert.Greater(job.Outcome.Satisfaction, 0f);
    }

    [Test]
    public void KeepingPassengersWaitingCostsGoodwill()
    {
        var quick = Started<AssistJob>(3);
        Play(quick);
        var slow = Started<AssistJob>(3);
        slow.Step(200f, Ready);
        Play(slow);
        Assert.Less(slow.Outcome.Satisfaction, quick.Outcome.Satisfaction);
        Assert.AreEqual(200f, slow.Outcome.DelaySeconds, 0.1f);
    }

    [Test]
    public void TheSeedGivesAllThreeKindsOfPassenger()
    {
        var kinds = new HashSet<int>();
        for (int seed = 0; seed < 40; seed++) kinds.Add(Started<AssistJob>(seed).Who);
        Assert.AreEqual(3, kinds.Count);
    }

    [Test]
    public void ASlowEvacuationFails()
    {
        var job = Started<EvacuationJob>(2);
        job.Step(EvacuationJob.Limit + 1f, Ready);
        Assert.AreEqual(JobState.Failed, job.State);
        Assert.Less(job.Outcome.Satisfaction, 0f);
    }

    [Test]
    public void AWrongHoldIsAMistakeAndUsesTheAttemptUp()
    {
        var job = Started<LuggageWorldJob>(4);
        job.Do(JobSpot.BagPile);
        var wrong = job.Current.Acts.First(a => a.Wrong);
        Assert.IsFalse(job.Do(wrong.Spot));
        job.Abandon();
        Assert.IsTrue(JobLimits.UsesUp(job));
    }

    [Test]
    public void AClientMirrorShowsTheSamePlaceInThePlan()
    {
        var host = Started<EvacuationJob>(9);
        var client = new EvacuationJob();
        while (host.State == JobState.Active)
        {
            client.Mirror(host.Seed, host.Stage, host.DoneMask);
            Assert.AreEqual(host.InstructionKey, client.InstructionKey);
            Assert.AreEqual(host.Marks, client.Marks);
            host.Do(Right(host).Spot);
        }
    }

    [Test]
    public void GivingUpIsFreeOnlyBeforeAMistake()
    {
        var job = new TicketCheckJob();
        job.Start(Ready, 7);
        job.Abandon();
        Assert.IsFalse(JobLimits.UsesUp(job));
        job.Start(Ready, 7);
        var right = TicketCheckJob.Right(job.Current);
        job.Press(right == JobInput.Option1 ? JobInput.Option2 : JobInput.Option1, Ready);
        job.Abandon();
        Assert.IsTrue(JobLimits.UsesUp(job));
    }

    [Test]
    public void MovingOffAfterAMistakeUsesTheAttemptUp()
    {
        var job = new TicketCheckJob();
        job.Start(Ready, 7);
        job.Press(TicketCheckJob.Right(job.Current) == JobInput.Option1 ? JobInput.Option2 : JobInput.Option1, Ready);
        var moving = Ready;
        moving.SpeedMps = 3f;
        job.Step(0.1f, moving);
        Assert.IsTrue(JobLimits.UsesUp(job));
    }

    [Test]
    public void WithoutTheMoneyNothingIsBought()
    {
        var bill = new JobOutcome { Cash = -80, FuelLitres = 20f, Condition = 0.1f, Satisfaction = -3f };
        var settled = JobCosts.Settle("refuel_emergency", bill, 10, out bool unpaid);
        Assert.IsTrue(unpaid);
        Assert.AreEqual(0, settled.Cash);
        Assert.AreEqual(0f, settled.FuelLitres);
        Assert.AreEqual(0f, settled.Condition);
        Assert.AreEqual(-3f, settled.Satisfaction);
        Assert.AreEqual(20f, JobCosts.Settle("refuel_emergency", bill, 80, out unpaid).FuelLitres);
        Assert.IsFalse(unpaid);
    }

    [Test]
    public void AFineIsNotAPurchase()
    {
        var fine = new JobOutcome { Cash = -150, Satisfaction = -8f };
        Assert.AreEqual(-150, JobCosts.Settle("accident", fine, 0, out bool unpaid).Cash);
        Assert.IsFalse(unpaid);
    }

    [Test]
    public void EachLegHasItsOwnKeys()
    {
        Assert.AreNotEqual(JobLimits.KeyOf("ticketsales", 1, 2, 0, 0), JobLimits.KeyOf("ticketsales", 1, 2, 0, 1));
        Assert.AreNotEqual(JobLimits.KeyOf("ticketcheck", 1, -1, 2, 1), JobLimits.KeyOf("ticketcheck", 1, -1, 2, 2));
        Assert.AreEqual(JobLimits.KeyOf("wash", 1, 2, 3, 0), JobLimits.KeyOf("wash", 1, 2, 3, 2));
    }
}
