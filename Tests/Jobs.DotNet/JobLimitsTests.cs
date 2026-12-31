using System.Linq;
using NUnit.Framework;
using TerribleTransit.Game;
using TerribleTransit.Jobs;

public class JobLimitsTests
{
    static string[] AllIds => DepotJobs.All().Concat(RoadJobs.All()).Select(j => j.Id).ToArray();

    [Test]
    public void OnlyTheRescueRefuelCanBeRepeatedAtWill()
    {
        foreach (var id in AllIds)
            Assert.AreEqual(id == "refuel_emergency", JobLimits.KeyOf(id, 0, 1, 1) == null, id);
    }

    [Test]
    public void TicketSalesPayOnceAtEachStop()
    {
        var books = new JobsBooks();
        books.MarkDone(JobLimits.KeyOf("ticketsales", 0, 3, 3));
        Assert.IsTrue(books.Done(JobLimits.KeyOf("ticketsales", 0, 3, 3)), "same stop again");
        Assert.IsTrue(books.Done(JobLimits.KeyOf("ticketsales", 0, 3, 9)), "also after serving other stops");
        Assert.IsFalse(books.Done(JobLimits.KeyOf("ticketsales", 0, 4, 4)), "the next stop");
        Assert.AreEqual(JobLimits.DoneHereKey, JobLimits.ReasonOf("ticketsales"));
    }

    [Test]
    public void TicketCheckPaysOnceBetweenServedStops()
    {
        var books = new JobsBooks();
        books.MarkDone(JobLimits.KeyOf("ticketcheck", 0, -1, 2));
        Assert.IsTrue(books.Done(JobLimits.KeyOf("ticketcheck", 0, 5, 2)), "moving about without serving a stop brings nothing new");
        Assert.IsFalse(books.Done(JobLimits.KeyOf("ticketcheck", 0, 5, 3)));
    }

    [Test]
    public void DoneJobsSurviveASaveAndComeBackAfterAShift()
    {
        var books = new JobsBooks();
        books.Change("city", -0.25f);
        books.MarkDone(JobLimits.KeyOf("handover", 0, -1, 0));
        books.MarkDone(JobLimits.KeyOf("ticketsales", 2, 1, 1));
        var loaded = JobsBooks.Parse(books.Write());
        Assert.IsTrue(loaded.Done("handover"), "restarting a shift reads the same books");
        Assert.IsTrue(loaded.Done(JobLimits.KeyOf("ticketsales", 2, 1, 1)));
        Assert.AreEqual(0.75f, loaded.Cleanliness("city"), 0.001f);

        loaded.ClearDone();
        Assert.IsTrue(loaded.Any, "the emptied list must reach the save");
        var after = JobsBooks.Parse(loaded.Write());
        Assert.IsFalse(after.Done("handover"));
        Assert.AreEqual(0.75f, after.Cleanliness("city"), 0.001f);

        var only = new JobsBooks();
        only.MarkDone("wash"); only.ClearDone();
        Assert.IsTrue(only.Any);
        Assert.IsFalse(JobsBooks.Parse(only.Write()).Done("wash"));
    }

    [Test]
    public void AnAttemptThatGainedNothingMayBeTriedAgain()
    {
        Assert.IsFalse(JobLimits.UsesUp(false, new JobOutcome { Satisfaction = -3f }), "driven off");
        Assert.IsTrue(JobLimits.UsesUp(false, new JobOutcome { Cash = 24, Satisfaction = -8f }), "failed but paid");
        Assert.IsTrue(JobLimits.UsesUp(true, new JobOutcome { Cash = -20 }));
    }

    [Test]
    public void NoJobRepairsWhatItDidNotWorkOn()
    {
        foreach (var id in AllIds.Except(new[] { "tyres", "fluids", "inspection" }))
            for (int system = 0; system < 5; system++)
                Assert.AreEqual(40f, JobRepairs.WearAfter(id, system, 40f, false), id);
        for (int system = 0; system < 5; system++)
        {
            Assert.AreEqual(system == 1 ? 0f : 80f, JobRepairs.WearAfter("tyres", system, 80f, true), "tyres");
            Assert.AreEqual(80f, JobRepairs.WearAfter("fluids", system, 80f, true), "a top-up does not mend a broken engine");
            Assert.AreEqual(80f, JobRepairs.WearAfter("inspection", system, 80f, true), "writing it up does not mend it");
        }
        Assert.AreEqual(20f, JobRepairs.WearAfter("fluids", 0, 50f, false));
        Assert.AreEqual(50f, JobRepairs.WearAfter("fluids", 2, 50f, false));
        Assert.AreEqual(0f, JobRepairs.WearAfter("inspection", 4, 30f, false));
    }
}
