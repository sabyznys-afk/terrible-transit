using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;

namespace TerribleTransit.Levels
{
    /// <summary>What the public demo may contain. Pure policy: it decides nothing at runtime by itself.</summary>
    public enum DemoFeature { Stage1Levels, Stage2PlusLevels, FreeDriving, ContractBoard, RouteSelect, Multiplayer, GarageCityBus, GarageOtherBuses, Settings, Tutorial, Cosmetics, SoloDepot, Upgrades }

    /// <summary>
    /// K08 policy of the public demo (stage 1): which features it has and which it leaves out. The demo is OFF unless
    /// <see cref="DemoPlan.Requested"/> (the -demo switch or the TT_DEMO define of BuildScript.BuildWindows64Demo), so the full build
    /// is unchanged. <c>WiredToday</c> says whether the game enforces a row; the packaging checklist
    /// (Tools/Build/demo_package_check.py) checks that the enforcing code is there.
    /// </summary>
    public static class DemoEdition
    {
        public readonly struct Rule
        {
            public readonly DemoFeature Feature; public readonly bool InDemo; public readonly bool WiredToday; public readonly string Why;
            public Rule(DemoFeature f, bool inDemo, bool wired, string why) { Feature = f; InDemo = inDemo; WiredToday = wired; Why = why; }
        }

        /// <summary>The first five levels (Stage 1: routes A and B), no more.</summary>
        public static int LevelCount => DemoPlan.Shifts;

        /// <summary>The target length of the five shifts together, minutes (K08 board: about 60).</summary>
        public const float TargetMinutes = 60f;
        /// <summary>A demo shift outside this many minutes is flagged by the estimate (five shifts of 8 to 14 minutes make 40 to 70).</summary>
        public const float ShiftMinMinutes = 8f, ShiftMaxMinutes = 14f;

        static readonly Rule[] Rules =
        {
            new Rule(DemoFeature.Stage1Levels, true, true, "DemoPlan.Shifts levels over the Stage 1 routes (DemoGameLevels.LevelCount, LegsOf)"),
            new Rule(DemoFeature.Stage2PlusLevels, false, true, "levels past DemoPlan.Shifts cannot be started (DemoGameLevels.SelectLevel)"),
            new Rule(DemoFeature.FreeDriving, false, true, "MenuController drops the free driving entry in demo mode"),
            new Rule(DemoFeature.ContractBoard, false, true, "DemoGame.ContractsOpen is false in demo mode"),
            new Rule(DemoFeature.RouteSelect, false, true, "no route row on the title and no lines on the depot route board; a level drives its own routes"),
            new Rule(DemoFeature.Multiplayer, false, true, "MenuController removes host and join in demo mode (a demo and a full game drive different shifts)"),
            new Rule(DemoFeature.GarageCityBus, true, true, "the city bus is the bus the level table was tuned for"),
            new Rule(DemoFeature.GarageOtherBuses, false, true, "the other four buses change the level numbers: not listed, not sold, not driven"),
            new Rule(DemoFeature.Settings, true, true, "settings, accessibility and language stay"),
            new Rule(DemoFeature.Tutorial, true, true, "the tutorial is the demo's first-run help"),
            new Rule(DemoFeature.Cosmetics, true, true, "cosmetics are a profile page, no level effect"),
            new Rule(DemoFeature.SoloDepot, true, true, "the depot yard is on the way into a shift"),
            new Rule(DemoFeature.Upgrades, false, true, "upgrades change the level numbers: no page, no purchase, not fitted"),
        };

        public static IReadOnlyList<Rule> All { get; } = Array.AsReadOnly(Rules);

        /// <summary>The demo's rule for a feature.</summary>
        public static Rule RuleOf(DemoFeature f) { foreach (var r in Rules) if (r.Feature == f) return r; throw new ArgumentOutOfRangeException(nameof(f)); }

        /// <summary>A full build (demo off) allows everything; the demo allows what its rule says.</summary>
        public static bool Allows(bool demo, DemoFeature f) => !demo || RuleOf(f).InDemo;

        /// <summary>True when this bus may be driven: any in a full build, the city bus in the demo.</summary>
        public static bool BusAllowed(bool demo, BusType bus) => Allows(demo, bus == Garage.StarterBus ? DemoFeature.GarageCityBus : DemoFeature.GarageOtherBuses);

        /// <summary>
        /// The command line the game may obey. A demo drops every -tt argument (the automation hooks: they would open multiplayer,
        /// the locked campaign and the measuring rigs); a full build keeps them all.
        /// </summary>
        public static string[] CommandLine(bool demo, string[] args) =>
            demo ? Array.FindAll(args, a => !a.StartsWith("-tt", StringComparison.Ordinal)) : args;

        /// <summary>True when <paramref name="level"/> (1-based) can be played: any level of the table in the full build, the first <see cref="LevelCount"/> in the demo.</summary>
        public static bool LevelAllowed(bool demo, int level) => level >= 1 && (demo ? level <= LevelCount : level <= LevelTable.Count);
    }
}
