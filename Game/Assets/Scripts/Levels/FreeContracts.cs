using System;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;

namespace TerribleTransit.Levels
{
    public enum ContractGoalKind { NoMissedStops, AngryAtMost, FinishWithin }

    /// <summary>An optional goal on top of the limits: it pays a bonus and failing it does not fail the shift.</summary>
    public readonly struct ContractGoal
    {
        public readonly ContractGoalKind Kind;
        /// <summary>AngryAtMost: passengers. FinishWithin: seconds. NoMissedStops: 0.</summary>
        public readonly float Target;
        public readonly int Bonus;
        public ContractGoal(ContractGoalKind kind, float target, int bonus) { Kind = kind; Target = target; Bonus = bonus; }

        public string Key => Kind == ContractGoalKind.NoMissedStops ? "contract.goal.all_stops"
            : Kind == ContractGoalKind.AngryAtMost ? "contract.goal.angry" : "contract.goal.time";

        /// <summary>Only a passed shift meets a goal.</summary>
        public bool Met(LevelRun run) => run != null && run.Status == LevelStatus.Passed &&
            (Kind == ContractGoalKind.NoMissedStops ? run.MissedStops == 0
             : Kind == ContractGoalKind.AngryAtMost ? run.Angry <= Target : run.ElapsedSec <= Target);
    }

    /// <summary>
    /// One free mode shift (K06). <see cref="Rules"/> judges it through <see cref="LevelRun"/> exactly like a level; its
    /// <see cref="LevelSpec.Number"/> is 0, so it is never booked into <see cref="LevelProgress"/> and pays through <see cref="Pay"/>.
    /// </summary>
    public sealed class FreeContract
    {
        public ulong Seed { get; internal set; }
        public ContractTier Tier { get; internal set; }
        public LevelRules Rules { get; internal set; }
        public IReadOnlyList<PlannedBreakdown> Breakdowns { get; internal set; }
        public IReadOnlyList<ContractGoal> Goals { get; internal set; }
        /// <summary>The time a slow but faultless crew needs: full stops, every breakdown left to Clunky Auto, event delays.</summary>
        public float NeededSec { get; internal set; }
        public int Reward => Rules.Spec.Reward;

        /// <summary>The same contract (seed, tier, roads, breakdowns) with its limits and goals scaled for another bus. Pays through the returned object.</summary>
        public FreeContract ForBus(BusLoad bus) => Rules.Bus.Seats == bus.Seats && Rules.Bus.Capacity == bus.Capacity ? this : FreeContracts.Generate(Seed, Tier, Rules.Crew, bus);

        /// <summary>A pass pays the reward and the goals met; a fail keeps the same share a level does; a running shift pays nothing.</summary>
        public int Pay(LevelRun run)
        {
            if (run == null || run.Rules != Rules || run.Status == LevelStatus.Running) return 0;
            if (run.Status == LevelStatus.Failed) return (int)Math.Round(Reward * LevelProgress.FailKeptShare * run.Progress01);
            int cash = Reward;
            foreach (var goal in Goals) if (goal.Met(run)) cash += goal.Bonus;
            return cash;
        }
    }

    /// <summary>
    /// The endless contracts of free mode: the same seed, tier and crew always give the same contract. Every number here is
    /// PROVISIONAL and unplayed. "Completable" means against this model of a shift, not observed with players.
    /// </summary>
    public static class FreeContracts
    {
        /// <summary>A forced breakdown costs at most this: stopping, Clunky Auto's 10 s repair and pulling away.</summary>
        public const float BreakdownDelaySec = 20f;
        /// <summary>Allowed per leg for something not planned (an empty tank, a jammed door).</summary>
        public const float LegSpareSec = 20f;
        /// <summary>Allowed per leg for road events at full hazard strength. Not measured.</summary>
        public const float HazardDelaySec = 60f;

        sealed class Band
        {
            public int Legs, LegsSpread, MinWaiting, MaxWaiting, Missed, Breakdowns, BreakdownSpread, CashPerKm;
            public float Hazard, Angry, Grace, Margin;                     // the easy end
            public float HazardHard, AngryHard, GraceHard, MarginHard;     // the hard end
        }

        static readonly Band[] Bands =
        {
            new Band { Legs = 1, LegsSpread = 2, MinWaiting = 1, MaxWaiting = 3, Missed = 2, Breakdowns = 0, BreakdownSpread = 2, CashPerKm = 100,
                       Hazard = 0.10f, HazardHard = 0.40f, Angry = 0.30f, AngryHard = 0.18f, Grace = 70f, GraceHard = 45f, Margin = 1.50f, MarginHard = 1.30f },
            new Band { Legs = 2, LegsSpread = 2, MinWaiting = 2, MaxWaiting = 5, Missed = 1, Breakdowns = 1, BreakdownSpread = 3, CashPerKm = 140,
                       Hazard = 0.40f, HazardHard = 0.70f, Angry = 0.18f, AngryHard = 0.10f, Grace = 45f, GraceHard = 32f, Margin = 1.30f, MarginHard = 1.18f },
            new Band { Legs = 3, LegsSpread = 2, MinWaiting = 3, MaxWaiting = 7, Missed = 0, Breakdowns = 3, BreakdownSpread = 3, CashPerKm = 180,
                       Hazard = 0.70f, HazardHard = 1.00f, Angry = 0.10f, AngryHard = 0.05f, Grace = 32f, GraceHard = 22f, Margin = 1.18f, MarginHard = 1.10f },
        };

        /// <summary>The seed of the n-th contract of a company: the sequence never ends.</summary>
        public static ulong SeedFor(ulong companySeed, ulong index) =>
            new DeterministicRng(unchecked(companySeed * 0xD1342543DE82EF95UL + index)).NextUInt64();

        /// <summary>A board of contracts, drawn only from the tiers open to this stage and rank (Tier 1 when none is).</summary>
        public static List<FreeContract> Offers(ulong companySeed, ulong firstIndex, int count, int stage, int rank, int crewSize, BusLoad? bus = null)
        {
            var open = new List<ContractTier>();
            for (var t = ContractTier.Tier1; t <= ContractTier.Endgame; t++) if (ContractTiers.IsOpen(t, stage, rank)) open.Add(t);
            if (open.Count == 0) open.Add(ContractTier.Tier1);
            var list = new List<FreeContract>();
            for (int i = 0; i < count; i++)
            {
                ulong seed = SeedFor(companySeed, unchecked(firstIndex + (ulong)i));
                list.Add(Generate(seed, open[new DeterministicRng(~seed).NextInt(open.Count)], crewSize, bus));
            }
            return list;
        }

        /// <param name="crewSize">Players in the shift; clamped to 2..8. The contract is the same for every crew, its limits are scaled.</param>
        /// <param name="bus">The bus it is driven in; the contract is the same for every bus, its crowd, limits and goals are scaled (see <see cref="BusLoad"/>). The city bus when none is named.</param>
        public static FreeContract Generate(ulong seed, ContractTier tier, int crewSize, BusLoad? bus = null)
        {
            if (tier < ContractTier.Tier1 || tier > ContractTier.Endgame) throw new ArgumentOutOfRangeException(nameof(tier));
            var b = Bands[(int)tier];
            var rng = new DeterministicRng(seed ^ (0xC0417AC7UL + (ulong)tier * 0x9E3779B1UL));

            var legs = new LegFacts[b.Legs + rng.NextInt(b.LegsSpread)];
            int last = -1; float km = 0f;
            for (int i = 0; i < legs.Length; i++)
            {
                // never the same road twice in a row
                int pick = rng.NextInt(LevelRoutes.All.Count - (last < 0 ? 0 : 1));
                if (last >= 0 && pick >= last) pick++;
                legs[i] = LevelRoutes.All[last = pick]; km += legs[i].LengthM / 1000f;
            }

            int minWaiting = b.MinWaiting + rng.NextInt(2), maxWaiting = Math.Max(minWaiting + 2, b.MaxWaiting + rng.NextInt(2));
            float crowdRoll = (minWaiting - b.MinWaiting + maxWaiting - b.MaxWaiting) * 0.5f;
            var sky = (LevelSky)rng.NextInt((int)LevelSky.Night + 1);
            float hazardRoll = rng.NextFloat(), angryRoll = rng.NextFloat(), graceRoll = rng.NextFloat(), marginRoll = rng.NextFloat();
            int breakdownRoll = rng.NextInt(b.BreakdownSpread), breakdowns = b.Breakdowns + breakdownRoll, missed = b.Missed + rng.NextInt(2);

            // the harder the draw, the better it pays
            float hardness = (hazardRoll + angryRoll + marginRoll + crowdRoll + breakdownRoll / (float)(b.BreakdownSpread - 1)) / 5f;
            int reward = Tens(km * b.CashPerKm * (1f + 0.5f * hardness));

            var spec = new LevelSpec(0, minWaiting, maxWaiting, Mix(b.Angry, b.AngryHard, angryRoll), missed, Mix(b.Margin, b.MarginHard, marginRoll),
                                     breakdowns, Mix(b.Grace, b.GraceHard, graceRoll), Mix(b.Hazard, b.HazardHard, hazardRoll), sky, reward, legs);
            var rules = LevelRules.ForSpec(spec, crewSize, null, LevelRules.FreeWalkOutsPerLeg, bus);

            // the time limit comes from the slowest faultless run, not from the average one a level uses
            float needed = 0f;
            foreach (var leg in spec.Legs)
                needed += LevelRules.CleanLegSec(leg, rules.MaxWaiting * rules.ClockBoardingScale * Math.Max(0, leg.Stops - 1)) + LegSpareSec + spec.HazardIntensity * HazardDelaySec;
            needed += rules.Breakdowns * BreakdownDelaySec;
            rules.TimeLimitSec = Fives(needed * spec.TimeSlack);

            var goals = new List<ContractGoal>();
            int bonus = Tens(reward * 0.15f), first = rng.NextInt(3), want = 1 + (int)tier / 2 + rng.NextInt(2);
            for (int i = 0; i < 3 && goals.Count < want; i++)
            {
                var kind = (ContractGoalKind)((first + i) % 3);
                if (kind == ContractGoalKind.NoMissedStops)
                {
                    if (rules.MaxMissedStops > 0) goals.Add(new ContractGoal(kind, 0f, bonus));      // otherwise it is a limit already
                }
                else if (kind == ContractGoalKind.AngryAtMost)
                {
                    // never below the walk-outs no crew can stop
                    int floor = rules.WalkOutFloor;
                    if (rules.MaxAngry > floor) goals.Add(new ContractGoal(kind, floor + (rules.MaxAngry - floor) / 2, bonus));
                }
                else
                {
                    float target = Fives(needed * 1.04f);
                    if (target < rules.TimeLimitSec) goals.Add(new ContractGoal(kind, target, bonus));
                }
            }

            return new FreeContract { Seed = seed, Tier = tier, Rules = rules, Breakdowns = rules.PlanBreakdowns(seed).AsReadOnly(), Goals = goals.AsReadOnly(), NeededSec = needed };
        }

        /// <summary>Every number of a contract in one line, for tests and bug reports (not shown to players).</summary>
        public static string Describe(FreeContract c)
        {
            var r = c.Rules; var s = r.Spec;
            var text = string.Format(CultureInfo.InvariantCulture, "{0} crew={1} sky={2} wait={3}-{4} hazard={5:R} angry={6} missed={7} limit={8} need={9:R} grace={10:R} reward={11}",
                c.Tier, r.Crew, s.Sky, r.MinWaiting, r.MaxWaiting, s.HazardIntensity, r.MaxAngry, r.MaxMissedStops, r.TimeLimitSec, c.NeededSec, r.BreakdownGraceSec, c.Reward);
            foreach (var leg in r.Legs) text += " " + leg.Folder;
            foreach (var p in c.Breakdowns) text += string.Format(CultureInfo.InvariantCulture, " {0}@{1}:{2:R}", p.Kind, p.Leg, p.At01);
            foreach (var g in c.Goals) text += string.Format(CultureInfo.InvariantCulture, " {0}<={1}+{2}", g.Kind, g.Target, g.Bonus);
            return text;
        }

        static float Mix(float easy, float hard, float t) => easy + (hard - easy) * t;
        static float Fives(float seconds) => (float)Math.Ceiling(seconds / 5f) * 5f;
        static int Tens(float cash) => (int)Math.Floor(cash / 10f + 0.5f) * 10;
    }
}
