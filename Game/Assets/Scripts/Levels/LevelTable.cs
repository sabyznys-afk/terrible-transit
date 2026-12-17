using System;
using System.Collections.Generic;

namespace TerribleTransit.Levels
{
    /// <summary>Weather of a level, ordered by severity. <see cref="LevelTable.PresetName"/> gives the Toybox weather preset.</summary>
    public enum LevelSky { Sunny = 0, GoldenHour = 1, Overcast = 2, Rain = 3, Fog = 4, Night = 5 }

    /// <summary>Length and stop count of one route folder under Assets/Routes. A test compares these with the baked chunks.</summary>
    public readonly struct LegFacts
    {
        public readonly string Folder; public readonly float LengthM; public readonly int Stops;
        public LegFacts(string folder, float lengthM, int stops) { Folder = folder; LengthM = lengthM; Stops = stops; }
    }

    public static class LevelRoutes
    {
        public static readonly LegFacts Downtown = new LegFacts("Stage1/RouteA_DowntownLoop", 1800f, 16);
        public static readonly LegFacts Hill = new LegFacts("Stage1/RouteB_HillRoad", 1800f, 16);
        public static readonly LegFacts Harbour = new LegFacts("Stage2/RouteC_Harbour", 1800f, 16);
        public static readonly LegFacts Ridge = new LegFacts("Stage2/RouteD_Ridge", 1800f, 16);
        public static readonly LegFacts Quarry = new LegFacts("Stage3/RouteE_Quarry", 1800f, 15);
        public static readonly LegFacts Intercity = new LegFacts("Stage4/RouteF_Intercity", 3000f, 24);
        public static IReadOnlyList<LegFacts> All { get; } = Array.AsReadOnly(new[] { Downtown, Hill, Harbour, Ridge, Quarry, Intercity });
    }

    /// <summary>One row of the level table, written for a crew of four. <see cref="LevelRules"/> scales it for other crews. All numbers are unplayed.</summary>
    public sealed class LevelSpec
    {
        public int Number { get; }
        /// <summary>Routes driven one after the other in this one shift.</summary>
        public IReadOnlyList<LegFacts> Legs { get; }
        /// <summary>People waiting at each stop (the terminus has none).</summary>
        public int MinWaiting { get; }
        public int MaxWaiting { get; }
        /// <summary>Share of the expected boarders who may leave angry without failing the level.</summary>
        public float MaxAngryShare { get; }
        public int MaxMissedStops { get; }
        /// <summary>Time limit as a multiple of the clean-run estimate.</summary>
        public float TimeSlack { get; }
        /// <summary>Forced breakdowns in the whole level.</summary>
        public int Breakdowns { get; }
        /// <summary>How long the bus may stay broken down before the level is lost.</summary>
        public float BreakdownGraceSec { get; }
        /// <summary>0..1 strength of road hazards and events.</summary>
        public float HazardIntensity { get; }
        public LevelSky Sky { get; }
        public int Reward { get; }

        internal LevelSpec(int number, int minWaiting, int maxWaiting, float angryShare, int missed, float slack, int breakdowns, float grace,
                           float hazard, LevelSky sky, int reward, params LegFacts[] legs)
        {
            Number = number; MinWaiting = minWaiting; MaxWaiting = maxWaiting; MaxAngryShare = angryShare; MaxMissedStops = missed; TimeSlack = slack;
            Breakdowns = breakdowns; BreakdownGraceSec = grace; HazardIntensity = hazard; Sky = sky; Reward = reward; Legs = Array.AsReadOnly(legs);
        }
    }

    /// <summary>The 20 levels (DR-0009). Balance choices of an agent under the owner's delegation; none of them has been played.</summary>
    public static class LevelTable
    {
        public const int Count = 20;

        static readonly LevelSpec[] Rows = Build();
        public static IReadOnlyList<LevelSpec> All { get; } = Array.AsReadOnly(Rows);

        static LevelSpec[] Build()
        {
            LegFacts a = LevelRoutes.Downtown, b = LevelRoutes.Hill, c = LevelRoutes.Harbour, d = LevelRoutes.Ridge, e = LevelRoutes.Quarry, f = LevelRoutes.Intercity;
            return new[]
            {
                //             n  wait  angry  miss slack  brk grace hazard sky               reward legs
                new LevelSpec( 1, 2,  3, 0.35f,   5, 1.18f, 0, 90f, 0.00f, LevelSky.Sunny,       200, a),
                new LevelSpec( 2, 2,  4, 0.24f,   4, 1.17f, 0, 90f, 0.05f, LevelSky.Sunny,       220, a),
                new LevelSpec( 3, 2,  4, 0.216f,  4, 1.17f, 0, 80f, 0.10f, LevelSky.Sunny,       240, a),
                new LevelSpec( 4, 2,  4, 0.216f,  3, 1.17f, 0, 75f, 0.15f, LevelSky.GoldenHour,  260, b),
                new LevelSpec( 5, 2,  4, 0.216f,  3, 1.17f, 1, 70f, 0.20f, LevelSky.GoldenHour,  280, b),
                new LevelSpec( 6, 3,  6, 0.18f,   2, 1.07f, 1, 60f, 0.30f, LevelSky.Overcast,    350, a, b),
                new LevelSpec( 7, 3,  6, 0.16f,   2, 1.07f, 1, 55f, 0.35f, LevelSky.Overcast,    400, c, a),
                new LevelSpec( 8, 3,  6, 0.14f,   2, 1.07f, 2, 50f, 0.40f, LevelSky.Overcast,    450, c, d),
                new LevelSpec( 9, 3,  6, 0.12f,    1, 1.07f, 2, 40f, 0.55f, LevelSky.Rain,        600, d, b),
                new LevelSpec(10, 3,  6, 0.117f,  1, 1.07f, 2, 40f, 0.60f, LevelSky.Rain,        650, d, c),
                new LevelSpec(11, 5,  8, 0.06f,  1, 1.07f, 3, 35f, 0.65f, LevelSky.Rain,        750, e, d),
                new LevelSpec(12, 5,  8, 0.06f,  1, 1.07f, 3, 35f, 0.70f, LevelSky.Fog,         800, e, c),
                new LevelSpec(13, 5,  8, 0.06f,  1, 1.07f, 3, 32f, 0.75f, LevelSky.Fog,         900, e, d, c),
                new LevelSpec(14, 5,  8, 0.048f, 1, 1.07f, 4, 30f, 0.80f, LevelSky.Fog,        1000, e, b, d),
                new LevelSpec(15, 5,  8, 0.048f, 1, 1.07f, 4, 28f, 0.82f, LevelSky.Fog,        1100, e, d, e),
                new LevelSpec(16, 5, 10, 0.038f, 0, 1.07f, 4, 26f, 0.85f, LevelSky.Night,      1300, f, e, d),
                new LevelSpec(17, 5, 10, 0.036f, 0, 1.07f, 5, 24f, 0.88f, LevelSky.Night,      1450, f, e, c),
                new LevelSpec(18, 5, 10, 0.034f, 0, 1.07f, 5, 22f, 0.92f, LevelSky.Night,      1600, f, d, e),
                new LevelSpec(19, 5, 10, 0.034f, 0, 1.07f, 5, 21f, 0.96f, LevelSky.Night,      1800, f, e, f),
                new LevelSpec(20, 6, 11, 0.034f, 0, 1.07f, 6, 20f, 1.00f, LevelSky.Night,      2000, f, e, d, f),
            };
        }

        /// <summary>Levels are numbered 1..20.</summary>
        public static LevelSpec Get(int number)
        {
            if (number < 1 || number > Count) throw new ArgumentOutOfRangeException(nameof(number));
            return Rows[number - 1];
        }

        public static string PresetName(LevelSky sky)
        {
            switch (sky)
            {
                case LevelSky.GoldenHour: return "golden_hour";
                case LevelSky.Overcast: return "overcast";
                case LevelSky.Rain: return "rain";
                case LevelSky.Fog: return "fog";
                case LevelSky.Night: return "night";
                default: return "sunny";
            }
        }
    }
}
