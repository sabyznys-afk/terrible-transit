using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Jobs;
using TerribleTransit.Jobs.Road;

public class RoadJobsTests
{
    static JobWorld Stopped => new JobWorld { AtStop = true, DoorsOpen = true, Fuel = 0.5f };

    static T Started<T>(int seed, JobWorld? world = null) where T : Job, new()
    {
        var job = new T();
        Assert.IsTrue(job.Start(world ?? Stopped, seed));
        return job;
    }

    static void Press(Job job, JobInput input) => job.Press(input, Stopped);

    static void Wait(Job job, float seconds) => job.Step(seconds, Stopped);

    static void MoveTo(Job job, System.Func<int> cursor, int target)
    {
        for (int i = 0; i < 20 && cursor() != target; i++) Press(job, JobInput.Down);
    }

    [Test]
    public void AllJobsStartDescribeAndCanAlwaysBeAbandoned()
    {
        var jobs = RoadJobs.All().ToList();
        Assert.AreEqual(8, jobs.Select(j => j.Id).Distinct().Count());
        foreach (var job in jobs)
        {
            var lines = new List<JobLine>();
            job.Describe(lines);
            Assert.IsEmpty(lines, job.Id);
            Assert.IsTrue(job.Start(Stopped, 3), job.Id);
            job.Describe(lines);
            Assert.IsNotEmpty(lines, job.Id);
            Press(job, JobInput.Cancel);
            Assert.AreEqual(JobState.Abandoned, job.State, job.Id);
        }
    }

    [Test]
    public void MovingOffFailsAndAMovingBusCannotStart()
    {
        var moving = Stopped;
        moving.SpeedMps = 5f;
        foreach (var job in RoadJobs.All())
        {
            Assert.IsFalse(job.CanStart(moving, out var reason), job.Id);
            Assert.AreEqual("job.no.moving", reason);
            job.Start(Stopped, 1);
            job.Step(0.1f, moving);
            Assert.AreEqual(JobState.Failed, job.State, job.Id);
        }
    }

    [Test]
    public void PressingAnythingNeverThrows()
    {
        var inputs = (JobInput[])System.Enum.GetValues(typeof(JobInput));
        for (int seed = 0; seed < 30; seed++)
            foreach (var job in RoadJobs.All())
            {
                var random = new System.Random(seed);
                job.Start(Stopped, seed);
                var lines = new List<JobLine>();
                for (int i = 0; i < 600 && job.State == JobState.Active; i++)
                {
                    var input = inputs[random.Next(inputs.Length)];
                    if (input != JobInput.Cancel) Press(job, input);
                    Wait(job, 0.2f);
                    lines.Clear();
                    job.Describe(lines);
                    Assert.That(job.Progress, Is.InRange(0f, 1f), job.Id);
                }
            }
    }

    [Test]
    public void TicketCheckRightCallsSucceedAndWrongOnesFail()
    {
        var job = Started<TicketCheckJob>(7);
        while (job.State == JobState.Active) Press(job, TicketCheckJob.Right(job.Current));
        Assert.AreEqual(JobState.Succeeded, job.State);
        Assert.Greater(job.Outcome.Cash, 0);
        job = Started<TicketCheckJob>(7);
        while (job.State == JobState.Active) Press(job, JobInput.Option1);
        Assert.AreEqual(JobState.Failed, job.State);
    }

    [Test]
    public void TicketSalesWithExactChangeTakesThePrices()
    {
        var job = Started<TicketSalesJob>(11);
        double takings = 0;
        while (job.State == JobState.Active)
        {
            if (job.BadNote) { Press(job, JobInput.Option3); continue; }
            while (job.TypeCursor != job.Want) Press(job, JobInput.Right);
            Press(job, JobInput.Use);
            takings += TicketSalesJob.Prices[job.Want];
            int change = job.Paid - TicketSalesJob.Prices[job.Want];
            for (int c = TicketSalesJob.Coins.Length - 1; c >= 0; c--)
                while (change >= TicketSalesJob.Coins[c])
                {
                    MoveTo(job, () => job.CoinCursor, c);
                    Press(job, JobInput.Use);
                    change -= TicketSalesJob.Coins[c];
                }
            Press(job, JobInput.Option2);
        }
        Assert.AreEqual(JobState.Succeeded, job.State);
        Assert.AreEqual(takings, job.Outcome.Cash);
    }

    [Test]
    public void TicketSalesNeedsOpenDoorsAndCustomersGiveUp()
    {
        var shut = Stopped;
        shut.DoorsOpen = false;
        Assert.IsFalse(new TicketSalesJob().CanStart(shut, out var reason));
        Assert.AreEqual("job.ticketsales.no.doors", reason);
        var job = Started<TicketSalesJob>(1);
        for (int i = 0; i < TicketSalesJob.Customers; i++) Wait(job, TicketSalesJob.Patience + 1f);
        Assert.AreEqual(JobState.Failed, job.State);
    }

    [Test]
    public void LostPropertyFoundAndHandledSucceeds()
    {
        var job = Started<LostPropertyJob>(5);
        int row = 0, col = 0;
        for (int r = 0; r < LostPropertyJob.Rows; r++)
            for (int c = 0; c < LostPropertyJob.Seats; c++)
            {
                if (job.ItemAt(r, c) < 0) continue;
                for (; row != r; row = (row + 1) % LostPropertyJob.Rows) Press(job, JobInput.Down);
                for (; col != c; col = (col + 1) % LostPropertyJob.Seats) Press(job, JobInput.Right);
                Press(job, JobInput.Use);
                Wait(job, LostPropertyJob.SearchSeconds + 0.1f);
                Press(job, LostPropertyJob.Answer(job.Holding));
            }
        Assert.AreEqual(JobState.Succeeded, job.State);
    }

    [Test]
    public void ConflictCalmsWithFittingReplies()
    {
        var job = Started<ConflictJob>(2);
        for (int i = 0; i < 10 && job.State == JobState.Active; i++)
        {
            MoveTo(job, () => job.Cursor, job.Mood);
            Press(job, JobInput.Use);
        }
        Assert.AreEqual(JobState.Succeeded, job.State);
        job = Started<ConflictJob>(2);
        Wait(job, 100f);
        Assert.AreEqual(JobState.Failed, job.State);
    }

    [Test]
    public void FirstAidSucceedsForEveryCase()
    {
        var cases = new HashSet<int>();
        for (int seed = 0; seed < 60; seed++)
        {
            var job = Started<FirstAidJob>(seed);
            cases.Add(job.Case);
            for (int i = 0; i < 100 && job.State == JobState.Active; i++)
            {
                if (job.Compressing) { Press(job, JobInput.Use); Wait(job, 0.55f); continue; }
                MoveTo(job, () => job.Cursor, (int)job.Next);
                Press(job, JobInput.Use);
            }
            Assert.AreEqual(JobState.Succeeded, job.State, "seed " + seed);
        }
        Assert.AreEqual(6, cases.Count);
    }

    [Test]
    public void BreakdownSecuredAndDiagnosedIsSolved([Range(0, 11)] int seed)
    {
        var job = Started<BreakdownJob>(seed);
        foreach (var step in BreakdownJob.Secure) Press(job, step);
        while (job.Distance < job.MinDistance) Press(job, JobInput.Right);
        Press(job, JobInput.Use);
        MoveTo(job, () => job.Cursor, job.Fault);
        Press(job, JobInput.Use);
        Wait(job, BreakdownJob.InspectSeconds + 0.1f);
        Press(job, BreakdownJob.CanFix(job.Fault) ? JobInput.Option1 : JobInput.Option2);
        Assert.AreEqual(JobState.Succeeded, job.State);
    }

    [Test]
    public void BreakdownIsNotOfferedAtTheDepot()
    {
        var depot = Stopped;
        depot.AtDepot = true;
        Assert.IsFalse(new BreakdownJob().CanStart(depot, out _));
    }

    static AccidentJob Report(int seed, int flippedField)
    {
        var job = Started<AccidentJob>(seed);
        for (int f = 0; f < AccidentJob.FieldCount; f++)
        {
            int want = f == flippedField ? 1 - job.Truth(f) : job.Truth(f);
            while (job.Form(f) != want) Press(job, JobInput.Right);
            Press(job, JobInput.Down);
        }
        Press(job, JobInput.Use);
        return job;
    }

    [Test]
    public void AccidentTrueReportSucceedsAndALieFails()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            Assert.AreEqual(JobState.Succeeded, Report(seed, -1).State);
            Assert.AreEqual(JobState.Failed, Report(seed, 1).State);
        }
    }

    [Test]
    public void DetourAlwaysHasARouteAndTakingItSucceeds()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            var job = Started<DetourJob>(seed);
            var from = new Dictionary<int, (int, JobInput)>();
            var open = new Queue<int>();
            open.Enqueue(DetourJob.Start);
            while (open.Count > 0)
            {
                int at = open.Dequeue();
                for (var d = JobInput.Left; d <= JobInput.Down; d++)
                {
                    int next = DetourJob.Neighbour(at, d);
                    if (next < 0 || next == DetourJob.Start || from.ContainsKey(next)) continue;
                    char c = job.Cell(next);
                    if (c == DetourJob.Works || c == DetourJob.Bridge) continue;
                    from[next] = (at, d);
                    open.Enqueue(next);
                }
            }
            Assert.IsTrue(from.ContainsKey(DetourJob.Goal), "seed " + seed);
            var route = new Stack<JobInput>();
            for (int at = DetourJob.Goal; at != DetourJob.Start; at = from[at].Item1) route.Push(from[at].Item2);
            foreach (var way in route) Press(job, way);
            Press(job, JobInput.Use);
            Assert.AreEqual(JobState.Succeeded, job.State, "seed " + seed);
        }
    }
}
