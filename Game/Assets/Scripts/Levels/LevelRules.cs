using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Levels
{
    public enum BreakdownKind { Fuse, Tyre, Overheat }

    /// <summary>A forced breakdown: on which leg, how far along it (0..1) and what breaks.</summary>
    public struct PlannedBreakdown { public int Leg; public float At01; public BreakdownKind Kind; }

    /// <summary>One level as it applies to one crew: the limits the run is judged by.</summary>
    public sealed class LevelRules
    {
        public const int MinCrew = 2, MaxCrew = 8;

        // Assumptions of the clean-run estimate. Tests compare them with the game's constants.
        /// <summary>Cruise speed: the game's 50 km/h limit, below the 17 m/s at which passengers complain.</summary>
        public const float CruiseMps = 13.9f;
        /// <summary>Gentle accelerating and braking, within what every bus profile can do.</summary>
        public const float AccelMps2 = 1.9f, BrakeMps2 = 2.5f;
        public const float DoorMoveSec = 1.5f;
        /// <summary>Boarding one passenger with an unmanned door (0.7 s at 60 percent efficiency).</summary>
        public const float BoardSecPerPassenger = 0.7f / 0.6f;
        /// <summary>
        /// A level's angry limit is never below this many per leg (times the crew factor). Some riders (the loner, the introvert) walk out
        /// of a crowded bus whatever the crew does; the campaign simulator gives a median of about 5 to 7 a leg once the bus fills.
        /// Was 8 until the simulator showed the late levels could not reach their aims with it (DR-0009).
        /// </summary>
        public const int CrowdWalkOutsPerLeg = 5;
        /// <summary>The same floor for a free mode contract (K06), which has no crew factor.</summary>
        public const int FreeWalkOutsPerLeg = 8;
        /// <summary>The per-leg walk-out floor of another bus is the city bus's times its size ratio to this power (1 = in plain proportion).</summary>
        public const float WalkOutSizeExponent = 1.25f;
        /// <summary>Added to the exponent for the minibus (scaled down towards the city bus): the floor of a very small bus follows its size a little faster still (E10, MODEL).</summary>
        public const float SmallBusExtraExponent = 0.25f;
        /// <summary>
        /// The minibus gets this fraction of the table's angry share on the hard levels (a bus between the minibus and the city bus a proportional part of the cut) (table share at or below
        /// <see cref="SmallBusShareHard"/>), 1 on the easy ones (at or above <see cref="SmallBusShareEasy"/>), linear in between.
        /// Campaign simulator (E10, MODEL): a minibus stayed 4 to 11 points easier than the city bus on levels 11-20 with the plain share,
        /// and 0.8 on every level made levels 3-5 too hard. The city bus and bigger buses are untouched.
        /// </summary>
        public const float SmallBusShareScale = 0.8f, SmallBusShareHard = 0.06f, SmallBusShareEasy = 0.12f;
        /// <summary>The load factor (capacity / 26) of the smallest bus, the minibus: it gets the whole reduction, a bus nearer the city bus a share of it.</summary>
        public const float SmallBusShareSmallest = 10f / 26f;
        /// <summary>The party bus's load factor minus one (29 / 26 - 1) and the table share's multiplier it gets on the hard levels.</summary>
        public const float BigBusShareLargest = 3f / 26f, BigBusShareScale = 1.1f;

        // Crew scaling, index 0 = two players. The table itself is the four-player game.
        static readonly float[] Waiting = { 0.83f, 0.92f, 1f, 1f, 1.05f, 1.10f, 1.17f };
        static readonly float[] Time = { 1.02f, 1.01f, 1f, 0.99f, 0.985f, 0.98f, 0.975f };
        static readonly float[] Angry = { 1.20f, 1.10f, 1f, 1f, 1f, 0.97f, 0.95f };
        // larger crews fill the bus more and man more noisy stations: more walk-outs are forgiven
        static readonly float[] WalkOuts = { 1f, 1f, 1.05f, 1.15f, 1.25f, 1.30f, 1.35f };
        static readonly float[] Faults = { 0.6f, 0.8f, 1f, 1f, 1.1f, 1.2f, 1.25f };
        static readonly float[] Grace = { 1.3f, 1.15f, 1f, 1f, 1f, 0.95f, 0.95f };

        public LevelSpec Spec { get; private set; }
        public IReadOnlyList<LegFacts> Legs { get; private set; }
        public int Crew { get; private set; }
        /// <summary>The bus these limits were scaled for (the city bus when none was named).</summary>
        public BusLoad Bus { get; private set; }
        public int MinWaiting { get; private set; }
        public int MaxWaiting { get; private set; }
        public float ExpectedBoarders { get; private set; }
        /// <summary>This many may leave angry; one more fails the level.</summary>
        public int MaxAngry { get; private set; }
        /// <summary>The walk-outs no crew can stop, in the whole level, for this bus: MaxAngry is never below it.</summary>
        public int WalkOutFloor { get; private set; }
        /// <summary>What to multiply this bus's waiting passengers by to count the boarding time the clock allows (1 for the city bus and bigger).</summary>
        public float ClockBoardingScale { get; private set; } = 1f;
        /// <summary>This many stops may be missed; one more fails the level.</summary>
        public int MaxMissedStops { get; private set; }
        public float CleanRunSec { get; private set; }
        public float TimeLimitSec { get; internal set; }   // free mode sets its own (FreeContracts)
        public int Breakdowns { get; private set; }
        public float BreakdownGraceSec { get; private set; }

        /// <param name="level">1..20.</param>
        /// <param name="crewSize">Players in the shift; clamped to 2..8.</param>
        /// <param name="legs">The routes really driven, when they differ from the table's; the limits follow their length and stops.</param>
        public static LevelRules For(int level, int crewSize, IReadOnlyList<LegFacts> legs = null)
        {
            float perLeg = CrowdWalkOutsPerLeg * WalkOuts[Math.Max(MinCrew, Math.Min(MaxCrew, crewSize)) - MinCrew];
            return ForSpec(LevelTable.Get(level), crewSize, legs, perLeg);
        }

        /// <summary>The level for a bus other than the city bus: the same table, scaled by what the bus holds (<see cref="BusLoad"/>).</summary>
        public static LevelRules For(int level, int crewSize, BusLoad bus, IReadOnlyList<LegFacts> legs = null)
        {
            float perLeg = CrowdWalkOutsPerLeg * WalkOuts[Math.Max(MinCrew, Math.Min(MaxCrew, crewSize)) - MinCrew];
            return ForSpec(LevelTable.Get(level), crewSize, legs, perLeg, bus);
        }

        /// <summary>The crew scaling for any row, a table level or a generated contract.</summary>
        internal static LevelRules ForSpec(LevelSpec spec, int crewSize, IReadOnlyList<LegFacts> legs = null, float walkOutsPerLeg = FreeWalkOutsPerLeg, BusLoad? bus = null)
        {
            if (legs == null) legs = spec.Legs;
            if (legs.Count == 0) throw new ArgumentException("a level needs a route", nameof(legs));
            int crew = Math.Max(MinCrew, Math.Min(MaxCrew, crewSize)), i = crew - MinCrew;

            // the bus: the table is the city bus's (26 aboard); another bus meets people and walk-outs in proportion to what it holds
            float load = bus.HasValue && !bus.Value.IsReference ? bus.Value.Factor : 1f;
            var r = new LevelRules { Spec = spec, Legs = legs, Crew = crew, Bus = bus ?? BusLoad.City };
            r.MinWaiting = Math.Max(1, Round(spec.MinWaiting * Waiting[i] * load));
            r.MaxWaiting = Math.Max(r.MinWaiting, Round(spec.MaxWaiting * Waiting[i] * load));
            float perStop = (r.MinWaiting + r.MaxWaiting) * 0.5f, clean = 0f, boarders = 0f;
            // The clock: boarding is a small part of a stop (doors, braking and pulling away are the rest) and the estimate counts
            // every waiting passenger as a boarder, which a full bus never takes. Measured with the campaign simulator, a minibus
            // saves about 0.7 s per rider it does not carry, not the 1.2 s the estimate gives: so the boarding term of a smaller
            // bus shrinks by half of its size ratio only. The city bus's clock is untouched.
            float timePerStop = load >= 1f ? perStop : Math.Max(1, Round(spec.MinWaiting * Waiting[i]) + Round(spec.MaxWaiting * Waiting[i])) * 0.5f * (0.5f + 0.5f * load);
            foreach (var leg in legs)
            {
                float here = perStop * Math.Max(0, leg.Stops - 1);
                boarders += here; clean += CleanLegSec(leg, timePerStop * Math.Max(0, leg.Stops - 1));
            }
            r.ExpectedBoarders = boarders; r.CleanRunSec = clean;
            if (load < 1f) r.ClockBoardingScale = (0.5f + 0.5f * load) / load;
            r.TimeLimitSec = (float)Math.Ceiling(clean * spec.TimeSlack * Time[i] / 5f) * 5f;
            // The limit on angry leavers. The share of the boarders already follows the scaled crowd; truncating it would cost a small
            // bus up to a fifth of its limit, so a smaller bus rounds it. The walk-outs nobody can stop (the loner, the introvert) are a
            // per-leg floor that follows the bus's size a little faster than in proportion: the simulator gave a minibus 2 to 3 times
            // the city bus's pass rate on the late levels with a floor in plain proportion (MODEL, DR-0009 follow-up).
            float share = boarders * spec.MaxAngryShare * Angry[i] * BusShare(spec.MaxAngryShare, load);
            float floor = legs.Count * walkOutsPerLeg * (load == 1f ? 1f : (float)Math.Pow(load, WalkOutSizeExponent + SmallBusExtraExponent * Smallness(load)));
            r.WalkOutFloor = Round(floor);
            r.MaxAngry = Math.Max(r.WalkOutFloor, load < 1f ? Round(share) : (int)share);
            r.MaxMissedStops = spec.MaxMissedStops;
            r.Breakdowns = Round(spec.Breakdowns * Faults[i]);
            r.BreakdownGraceSec = spec.BreakdownGraceSec * Grace[i];
            return r;
        }

        /// <summary>Driving at cruise speed, plus braking, doors and pulling away at every stop, plus boarding.</summary>
        public static float CleanLegSec(in LegFacts leg, float boarders)
        {
            float perStop = CruiseMps / (2f * AccelMps2) + CruiseMps / (2f * BrakeMps2) + 2f * DoorMoveSec;
            return leg.LengthM / CruiseMps + leg.Stops * perStop + boarders * BoardSecPerPassenger;
        }

        /// <summary>The same level, crew and seed always give the same breakdowns, in driving order.</summary>
        public List<PlannedBreakdown> PlanBreakdowns(ulong seed)
        {
            var list = new List<PlannedBreakdown>();
            var rng = new DeterministicRng(seed ^ (0x1e7e100UL + (ulong)Spec.Number));
            for (int k = 0; k < Breakdowns; k++)
            {
                // one per equal slice of the level, never in the first or last tenth of its slice
                float at = (k + 0.1f + 0.8f * rng.NextFloat()) / Breakdowns * Legs.Count;
                int leg = Math.Min(Legs.Count - 1, (int)at);
                var kind = (BreakdownKind)Math.Min(2, (int)(rng.NextFloat() * 3f));
                list.Add(new PlannedBreakdown { Leg = leg, At01 = Math.Min(1f, at - leg), Kind = kind });
            }
            return list;
        }

        /// <summary>The factor on the angry share for a bus that holds less than the city bus (1 for the city bus and bigger ones).</summary>
        public static float SmallBusShare(float tableShare, float load)
        {
            if (load >= 1f) return 1f;
            float hard = 1f - Math.Max(0f, Math.Min(1f, (tableShare - SmallBusShareHard) / (SmallBusShareEasy - SmallBusShareHard)));
            float small = Smallness(load);   // 1 for the minibus, less for a bus that is nearly city-sized
            return 1f - (1f - SmallBusShareScale) * hard * small;
        }

        /// <summary>The factor on the angry share for any bus: <see cref="SmallBusShare"/> below the city bus, <see cref="BigBusShare"/> above it, 1 for it.</summary>
        public static float BusShare(float tableShare, float load) => load < 1f ? SmallBusShare(tableShare, load) : load > 1f ? BigBusShare(tableShare, load) : 1f;

        /// <summary>
        /// The party bus (29 aboard) got a skilled crew of three on level 20 at 1.7 percent against a 2 percent floor (campaign simulator, MODEL, 120 attempts).
        /// A bus that holds more than the city bus gets up to <see cref="BigBusShareScale"/> times the table share on the hard levels, in proportion to how much more it holds
        /// (the party bus gets nearly all of it, the highway coach about two thirds), 1 on the easy ones.
        /// </summary>
        public static float BigBusShare(float tableShare, float load)
        {
            float hard = 1f - Math.Max(0f, Math.Min(1f, (tableShare - SmallBusShareHard) / (SmallBusShareEasy - SmallBusShareHard)));
            float big = Math.Max(0f, Math.Min(1f, (load - 1f) / BigBusShareLargest));
            return 1f + (BigBusShareScale - 1f) * hard * big;
        }

        /// <summary>1 for the minibus, 0 for the city bus and bigger ones, linear in the load factor between.</summary>
        public static float Smallness(float load) => Math.Max(0f, Math.Min(1f, (1f - load) / (1f - SmallBusShareSmallest)));

        static int Round(float v) => (int)Math.Floor(v + 0.5f);
    }
}
