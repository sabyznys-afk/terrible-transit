using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.World
{
    /// <summary>What the on-foot depot jobs share.</summary>
    public abstract class DepotWorldJob : WorldJob
    {
        public override JobGroup Group => JobGroup.Depot;
        protected override string Blocked(in JobWorld world) =>
            !world.AtDepot ? "job.no.depot" : world.DoorsOpen ? null : "job.no.doors";

        protected JobAct Outside(JobSpot spot, string prompt, float hold = 0f)
        {
            var act = At(spot, prompt, hold); act.NeedsDoors = true;
            return act;
        }
    }

    /// <summary>Carry three bags from the kerb, each to the hold its tag names.</summary>
    public sealed class LuggageWorldJob : DepotWorldJob
    {
        public const int Bags = 3;
        public override string Id => "luggage";
        protected override string Blocked(in JobWorld world) =>
            !world.AtDepot && !world.AtStop ? "job.no.depot_or_stop" : world.DoorsOpen ? null : "job.no.doors";

        protected override JobStage[] Plan()
        {
            var stages = new List<JobStage>();
            for (int bag = 0; bag < Bags; bag++)
            {
                int stop = Random.Next(3);
                var take = Outside(JobSpot.BagPile, "take"); take.Take = JobItem.Bag;
                var holds = new JobAct[3];
                for (int h = 0; h < 3; h++)
                {
                    holds[h] = Outside((JobSpot)((int)JobSpot.HoldFront + h), "hold" + h);
                    holds[h].Wrong = h != stop;
                    if (h == stop) holds[h].Drop = JobItem.Bag;
                }
                stages.Add(Step(take));
                stages.Add(new JobStage { Acts = holds, Hint = "job.luggage.at.tag", HintArgs = new[] { (stop + 1).ToString() } });
            }
            return stages.ToArray();
        }

        protected override JobOutcome Reckon() =>
            new JobOutcome { Cash = 4 * Bags - 6 * Mistakes, Satisfaction = 5f - 3f * Mistakes, DelaySeconds = Elapsed };
    }

    /// <summary>Carry the supply crates from the stores to the rack in the bus.</summary>
    public sealed class RestockWorldJob : DepotWorldJob
    {
        public const int Crates = 3, Price = 24;
        public override string Id => "restock";

        protected override JobStage[] Plan()
        {
            var stages = new List<JobStage>();
            for (int i = 0; i < Crates; i++)
            {
                var take = Outside(JobSpot.Stores, "take"); take.Take = JobItem.Crate;
                var put = At(JobSpot.SupplyRack, "put", 1f); put.Drop = JobItem.Crate;
                stages.Add(Step(take)); stages.Add(Step(put));
            }
            return stages.ToArray();
        }

        protected override JobOutcome Reckon() => new JobOutcome { Cash = -Price, Satisfaction = 8f, DelaySeconds = Elapsed };
    }

    /// <summary>Clean the cabin: a bag, the litter in the aisle, the seats, and the bag to the bin.</summary>
    public sealed class InteriorWorldJob : DepotWorldJob
    {
        public override string Id => "interior";

        protected override JobStage[] Plan()
        {
            var bag = At(JobSpot.SupplyRack, "bag"); bag.Take = JobItem.BinBag;
            var bin = Outside(JobSpot.Bin, "bin"); bin.Drop = JobItem.BinBag;
            return new[]
            {
                Step(bag),
                Every(Litter(JobSpot.AisleFront), Litter(JobSpot.AisleMiddle), Litter(JobSpot.AisleRear)),
                Every(At(JobSpot.PrioritySeat, "wipe_front", 2f), At(JobSpot.BackSeat, "wipe_back", 2f)),
                Step(bin)
            };
        }

        JobAct Litter(JobSpot spot) { var act = At(spot, "litter", 1f); act.Lies = JobItem.Litter; return act; }

        protected override JobOutcome Reckon() => new JobOutcome { Cash = -5, Satisfaction = 6f, Cleanliness = 0.4f, DelaySeconds = Elapsed };
    }

    /// <summary>Walk round the bus and look at all five systems; small defects found are put right.</summary>
    public sealed class InspectionWorldJob : DepotWorldJob, IRepairsBus
    {
        /// <summary>Wear at which a system is defective.</summary>
        public const float FaultAt = 15f;
        public int RepairMask { get; private set; }
        public override string Id => "inspection";

        protected override JobStage[] Plan()
        {
            RepairMask = 0;
            return new[]
            {
                Every(Outside(JobSpot.Tyres, "tyres", 2f), Outside(JobSpot.DoorCheck, "door", 2f), Outside(JobSpot.Lamps, "lamps", 2f),
                    Outside(JobSpot.Engine, "engine", 2f), At(JobSpot.Cab, "brakes", 2f))
            };
        }

        protected override JobOutcome Reckon()
        {
            int found = 0;
            for (int i = 0; i < 5; i++) if (Report.WearOf(i) >= FaultAt) { RepairMask |= 1 << i; found++; }
            return new JobOutcome { Cash = -20 * found, Satisfaction = 3f, Condition = 0.1f, DelaySeconds = Elapsed + 30 * found };
        }
    }

    /// <summary>Roadside refuelling by hand: secure, triangle, can, pour, prime, start.</summary>
    public sealed class RefuelWorldJob : DepotWorldJob
    {
        public const float CanLitres = 20f;
        public const int Price = 80;
        public override string Id => "refuel_emergency";
        protected override string Blocked(in JobWorld world) =>
            world.AtFuelPump ? "job.no.pump" : world.Fuel > 0.15f ? "job.no.fuel_ok" : world.DoorsOpen ? null : "job.no.doors";

        protected override JobStage[] Plan()
        {
            var secure = At(JobSpot.Cab, "secure", 1f); secure.Sets = JobMarks.Hazards;
            var triangle = Outside(JobSpot.Triangle, "triangle", 1f); triangle.Drop = JobItem.Triangle;
            var warn = Outside(JobSpot.Boot, "triangle_take"); warn.Take = JobItem.Triangle;
            var can = Outside(JobSpot.Boot, "can"); can.Take = JobItem.Can;
            var pour = Outside(JobSpot.Inlet, "pour", 5f); pour.Drop = JobItem.Can;
            return new[]
            {
                Step(secure), Step(warn), Step(triangle), Step(can), Step(pour),
                Step(Outside(JobSpot.Engine, "prime", 2f)), Step(At(JobSpot.Cab, "start", 1f))
            };
        }

        protected override JobOutcome Reckon() =>
            new JobOutcome { Cash = -Price, Satisfaction = -3f, FuelLitres = CanLitres, DelaySeconds = Elapsed };
    }
}
