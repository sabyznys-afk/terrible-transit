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
        public int MinWaiting { get; private set; }
        public int MaxWaiting { get; private set; }
        public float ExpectedBoarders { get; private set; }
        /// <summary>This many may leave angry; one more fails the level.</summary>
        public int MaxAngry { get; private set; }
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

        /// <summary>The crew scaling for any row, a table level or a generated contract.</summary>
        internal static LevelRules ForSpec(LevelSpec spec, int crewSize, IReadOnlyList<LegFacts> legs = null, float walkOutsPerLeg = FreeWalkOutsPerLeg)
        {
            if (legs == null) legs = spec.Legs;
            if (legs.Count == 0) throw new ArgumentException("a level needs a route", nameof(legs));
            int crew = Math.Max(MinCrew, Math.Min(MaxCrew, crewSize)), i = crew - MinCrew;

            var r = new LevelRules { Spec = spec, Legs = legs, Crew = crew };
            r.MinWaiting = Math.Max(1, Round(spec.MinWaiting * Waiting[i]));
            r.MaxWaiting = Math.Max(r.MinWaiting, Round(spec.MaxWaiting * Waiting[i]));
            float perStop = (r.MinWaiting + r.MaxWaiting) * 0.5f, clean = 0f, boarders = 0f;
            foreach (var leg in legs)
            {
                float here = perStop * Math.Max(0, leg.Stops - 1);
                boarders += here; clean += CleanLegSec(leg, here);
            }
            r.ExpectedBoarders = boarders; r.CleanRunSec = clean;
            r.TimeLimitSec = (float)Math.Ceiling(clean * spec.TimeSlack * Time[i] / 5f) * 5f;
            r.MaxAngry = Math.Max(Round(legs.Count * walkOutsPerLeg), (int)(boarders * spec.MaxAngryShare * Angry[i]));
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

        static int Round(float v) => (int)Math.Floor(v + 0.5f);
    }
}
