using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Game;
using TerribleTransit.Jobs;
using TerribleTransit.Jobs.Depot;

namespace TerribleTransit.Jobs.Tests
{
    public class DepotJobTests
    {
        static readonly JobWorld Yard = new JobWorld { AtDepot = true, Fuel = 0.6f };

        static T Started<T>(T job, JobWorld world, int seed) where T : Job
        {
            Assert.IsTrue(job.Start(world, seed), job.Id);
            return job;
        }

        static void Press(Job job, JobInput input, int times = 1)
        {
            for (int i = 0; i < times; i++) job.Press(input, Yard);
        }

        static void Choose(Job job, int option) => Press(job, JobInput.Option1 + option);

        [Test]
        public void EveryJobStartsDescribesAndCanBeLeft()
        {
            var jobs = DepotJobs.All().ToList();
            Assert.AreEqual(9, jobs.Select(j => j.Id).Distinct().Count());
            foreach (var job in jobs)
            {
                var world = Yard;
                if (job is EmergencyRefuelJob) world.Fuel = 0.05f;
                Started(job, world, 3);
                var lines = new List<JobLine>();
                job.Describe(lines);
                Assert.IsNotEmpty(lines, job.Id);
                Press(job, JobInput.Cancel);
                Assert.AreEqual(JobState.Abandoned, job.State, job.Id);
            }
        }

        [Test]
        public void MovingOffFailsAndAMovingBusCannotStart()
        {
            var moving = Yard; moving.SpeedMps = 3f;
            var job = new TyreJob();
            Assert.IsFalse(job.CanStart(moving, out var why));
            Assert.AreEqual("job.no.moving", why);
            Started(job, Yard, 1).Step(0.1f, moving);
            Assert.AreEqual(JobState.Failed, job.State);
        }

        [Test]
        public void RestockKeepsToTheBudget([Values(1, 2, 3, 4, 5)] int seed)
        {
            var job = Started(new RestockJob(), Yard, seed);
            foreach (int item in new[] { 2, 1, 0, 3 })
            {
                while (item > 0 && job.Stock[item] + job.Order[item] < RestockJob.Least[item] && job.Cost + RestockJob.Price[item] <= job.Budget)
                {
                    Press(job, JobInput.Down, item); Press(job, JobInput.Right); Press(job, JobInput.Up, item);
                }
            }
            for (int i = 0; i < 40; i++) Press(job, JobInput.Right);
            Assert.LessOrEqual(job.Cost, job.Budget);
            Press(job, JobInput.Use);
            Assert.AreEqual(JobState.Succeeded, job.State);
            Assert.AreEqual(-job.Cost, job.Outcome.Cash);
        }

        [Test]
        public void WashWithTheRightToolsCleansEveryPanel([Values(1, 7, 20)] int seed)
        {
            var job = Started(new WashJob(), Yard, seed);
            for (int panel = 0; panel < 6; panel++)
            {
                foreach (int tool in WashJob.Steps[job.Kind[panel]]) Choose(job, tool);
                Press(job, JobInput.Right);
            }
            Press(job, JobInput.Use);
            Assert.AreEqual(JobState.Succeeded, job.State);
            Assert.AreEqual(0f, job.Outcome.Condition);
            Assert.Greater(job.Outcome.Cleanliness, 0f);
        }

        [Test]
        public void InteriorIsCleanedSeatBySeat([Values(1, 7, 20)] int seed)
        {
            var job = Started(new InteriorJob(), Yard, seed);
            for (int seat = 0; seat < InteriorJob.Seats; seat++)
            {
                while (job.Seen[seat] != 0) Choose(job, InteriorJob.ToolFor[job.Seen[seat]]);
                Press(job, JobInput.Left);
                if (seat % 2 == 1) Press(job, JobInput.Down);
            }
            Assert.AreEqual(0, job.Left);
            Press(job, JobInput.Use);
            Assert.AreEqual(JobState.Succeeded, job.State);
        }

        [Test]
        public void InspectionPassesOnlyWithEveryDefectWrittenUp([Values(true, false)] bool honest)
        {
            var job = new InspectionJob();
            job.Read(new BusReport { Wear = new[] { 0f, 0f, 40f, 0f, 0f } });
            Started(job, Yard, 5);
            Assert.IsTrue(job.Defect[2]);
            for (int i = 0; i < InspectionJob.Points; i++)
            {
                Press(job, JobInput.Use);
                Choose(job, honest && job.Defect[i] ? 1 : 0);
                Press(job, JobInput.Down);
            }
            Choose(job, 2);
            Assert.AreEqual(honest ? JobState.Succeeded : JobState.Failed, job.State);
            Assert.AreEqual(honest, (job.RepairMask & (1 << 2)) != 0);
        }

        [Test]
        public void TyresSetAndReplacedPass([Values(1, 2, 9, 33)] int seed)
        {
            var job = Started(new TyreJob(), Yard, seed);
            for (int wheel = 0; wheel < 4; wheel++)
            {
                Choose(job, 0); Choose(job, 1);
                if (job.Tread[wheel] < TyreJob.LeastTread) { Choose(job, 2); Choose(job, 0); }
                while (job.Pressure[wheel] < TyreJob.LowOk) Press(job, JobInput.Up);
                while (job.Pressure[wheel] > TyreJob.HighOk) Press(job, JobInput.Down);
                Press(job, JobInput.Right);
            }
            Press(job, JobInput.Use);
            Assert.AreEqual(JobState.Succeeded, job.State);
            Assert.AreEqual(2, job.RepairMask);
        }

        [Test]
        public void FluidsNeedACoolEngineAndTheRightJug([Values(1, 4, 11)] int seed)
        {
            var job = Started(new FluidsJob(), Yard, seed);
            Press(job, JobInput.Down); Choose(job, 0); Press(job, JobInput.Up);
            Assert.AreEqual(1, job.Mistakes, "the hot coolant cap");
            job.Step(FluidsJob.CoolSeconds, Yard);
            for (int i = 0; i < 4; i++)
            {
                Choose(job, 0);
                while (job.Level[i] < FluidsJob.Low) Press(job, JobInput.Use);
                Press(job, JobInput.Down); Press(job, JobInput.Right);
            }
            Choose(job, 2);
            Assert.AreEqual(JobState.Succeeded, job.State);
        }

        [Test]
        public void LuggageFollowsTheRules([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            var job = Started(new LuggageJob(), Yard, seed);
            while (job.State == JobState.Active)
            {
                Press(job, JobInput.Use);
                int choice = Enumerable.Range(0, 4).First(job.Right);
                Choose(job, choice);
            }
            Assert.AreEqual(JobState.Succeeded, job.State);
            Assert.AreEqual(0, job.Mistakes);
        }

        [Test]
        public void HandoverParksShutsDownAndSigns()
        {
            var job = Started(new HandoverJob(), Yard, 8);
            Press(job, JobInput.Use);
            Assert.AreEqual(0, job.Phase, "not in the bay at the start");
            job.Side = 0f; job.Heading = 0f; job.Gap = 0.6f;
            Press(job, JobInput.Use);
            for (int step = 0; step < 4; step++) Choose(job, System.Array.IndexOf(job.Acts, step));
            Choose(job, System.Array.IndexOf(job.Figures, job.FuelShown));
            Choose(job, job.Note < 5 ? 0 : 1);
            Assert.AreEqual(JobState.Succeeded, job.State);
        }

        [Test]
        public void EmergencyFuelGoesInAndTheEngineStarts()
        {
            var empty = new JobWorld { Fuel = 0.02f };
            var job = Started(new EmergencyRefuelJob(), empty, 2);
            Choose(job, 0); Choose(job, 2);
            Press(job, JobInput.Right, EmergencyRefuelJob.Distances.ToList().IndexOf(job.Needed));
            Press(job, JobInput.Use);
            Choose(job, System.Array.IndexOf(job.Fuels, 0));
            Press(job, JobInput.Up);
            for (int i = 0; i < 100; i++) job.Step(0.1f, empty);
            Press(job, JobInput.Use);
            while (job.Primed < 60) Press(job, JobInput.Use);
            Choose(job, 3);
            Assert.AreEqual(JobState.Succeeded, job.State);
            Assert.That(job.Outcome.FuelLitres, Is.InRange(9f, 11f));
        }

        [Test]
        public void CleanlinessSurvivesTheSave()
        {
            var books = new JobsBooks();
            books.Change("city-12", -0.25f);
            Assert.AreEqual(0.75f, JobsBooks.Parse(books.Write()).Cleanliness("city-12"), 0.001f);
            Assert.AreEqual(1f, JobsBooks.Parse("rubbish").Cleanliness("city-12"));
        }
    }
}
