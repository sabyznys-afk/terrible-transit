using System;
using System.Diagnostics;
using TerribleTransit.Levels.Simulation;

// Runs the campaign, prints the table and exits 1 when a level leaves its band. --runs N changes the sample size.
// --self-test checks, without simulating, that the gate rejects what it should.
if (Array.IndexOf(args, "--self-test") >= 0)
{
    var fake = new CampaignReport();
    for (int level = 1; level <= 20; level++)
    {
        fake.Fails[level - 1] = new System.Collections.Generic.Dictionary<TerribleTransit.Levels.LevelFailReason, float>();
        var (min, max) = Bands.For(level);
        for (int i = 0; i < CampaignReport.Crews; i++) { fake.Pass[level - 1, i, 1] = (min + max) * 0.5f; fake.Pass[level - 1, i, 2] = 50f; }
    }
    int clean = fake.Violations().Count;
    for (int i = 0; i < CampaignReport.Crews; i++) { fake.Pass[19, i, 1] = 100f; fake.Pass[0, i, 2] = 0f; }
    int broken = fake.Violations().Count;          // L20 out of band (mean and 7 crews), easier than L19, and 7 impossible skilled crews
    bool ok = clean == 0 && broken == 16;
    Console.WriteLine($"campaign gate self-test {(ok ? "ok" : "FAILED")} (in band: {clean} misses, broken: {broken})");
    return ok ? 0 : 1;
}
if (Array.IndexOf(args, "--limits") >= 0)
{
    // the limits of every level in every other bus, in the format of Golden/level_limits_buses.txt (LevelGoldenTests)
    var text = new System.Text.StringBuilder("bus level crew legs waiting maxAngry maxMissed timeLimitSec breakdowns graceSec\n");
    foreach (var (n, load) in new[] { ("minibus", TerribleTransit.Levels.BusLoad.Minibus), ("regional", TerribleTransit.Levels.BusLoad.RegionalCoach), ("highway", TerribleTransit.Levels.BusLoad.HighwayCoach), ("party", TerribleTransit.Levels.BusLoad.PartyBus) })
        for (int level = 1; level <= 20; level++)
            foreach (int crew in new[] { 2, 4, 8 })
            {
                var r = TerribleTransit.Levels.LevelRules.For(level, crew, load);
                text.Append(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4}-{5} {6} {7} {8:0} {9} {10:0.0}\n",
                    n, level, crew, r.Legs.Count, r.MinWaiting, r.MaxWaiting, r.MaxAngry, r.MaxMissedStops, r.TimeLimitSec, r.Breakdowns, r.BreakdownGraceSec));
            }
    Console.Write(text.ToString());
    return 0;
}
if (args.Length >= 5 && args[0] == "--probe")
{
    // --probe LEVEL CREW BUS RUNS: pass rate of one cell of the table (bus: city, minibus, regional, highway, party), for the cells the gate flags
    int level = int.Parse(args[1]), crew = int.Parse(args[2]), n = int.Parse(args[4]);
    var load = args[3] == "minibus" ? TerribleTransit.Levels.BusLoad.Minibus : args[3] == "regional" ? TerribleTransit.Levels.BusLoad.RegionalCoach
             : args[3] == "highway" ? TerribleTransit.Levels.BusLoad.HighwayCoach : args[3] == "party" ? TerribleTransit.Levels.BusLoad.PartyBus : TerribleTransit.Levels.BusLoad.City;
    foreach (TerribleTransit.Levels.Simulation.Cohort c in Enum.GetValues(typeof(TerribleTransit.Levels.Simulation.Cohort)))
    {
        int passed = 0;
        System.Threading.Tasks.Parallel.For(0, n, k => { if (TerribleTransit.Levels.Simulation.CampaignSim.Run(level, crew, c, k, load).Passed) System.Threading.Interlocked.Increment(ref passed); });
        Console.WriteLine($"{args[3]} L{level} crew {crew} {c}: {100.0 * passed / n:0.0} % of {n}");
    }
    return 0;
}
if (Array.IndexOf(args, "--carried") >= 0)
{
    // diagnostic: what a bus really carries (average crew of four, passed and failed attempts together)
    foreach (var (n, load) in new[] { ("city", TerribleTransit.Levels.BusLoad.City), ("minibus", TerribleTransit.Levels.BusLoad.Minibus), ("regional", TerribleTransit.Levels.BusLoad.RegionalCoach), ("highway", TerribleTransit.Levels.BusLoad.HighwayCoach), ("party", TerribleTransit.Levels.BusLoad.PartyBus) })
        foreach (int level in new[] { 1, 6, 11, 16 })
        {
            var rules = TerribleTransit.Levels.LevelRules.For(level, 4, load);
            double deliv = 0, angry = 0, secs = 0; int n40 = 40;
            for (int k = 0; k < n40; k++)
            {
                var a = TerribleTransit.Levels.Simulation.CampaignSim.Run(rules, TerribleTransit.Levels.Simulation.Cohort.Skilled, k, load);
                deliv += a.Delivered; angry += a.Angry; secs += a.ElapsedSec;
            }
            int stops = 0; foreach (var l in rules.Legs) stops += l.Stops - 1;
            Console.WriteLine($"{n,-9} L{level,-3} stops {stops,3} expected boarders {rules.ExpectedBoarders,6:0.0} delivered {deliv / n40,6:0.0} ({deliv / n40 / stops,4:0.00}/stop) angry {angry / n40,5:0.0} of limit {rules.MaxAngry} time {secs / n40,5:0}/{rules.TimeLimitSec}");
        }
    return 0;
}
int runs = CampaignReport.DefaultRuns;
for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--runs") runs = int.Parse(args[i + 1]);
// --bus city|minibus|regional|highway|party|all: the buses to run the campaign in (default: the city bus the table was written for)
string which = "city";
for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--bus") which = args[i + 1];
var buses = new System.Collections.Generic.List<(string Name, TerribleTransit.Levels.BusLoad Load)>();
if (which == "all" || which == "city") buses.Add(("city", TerribleTransit.Levels.BusLoad.City));
if (which == "all" || which == "minibus") buses.Add(("minibus", TerribleTransit.Levels.BusLoad.Minibus));
if (which == "all" || which == "regional") buses.Add(("regional", TerribleTransit.Levels.BusLoad.RegionalCoach));
if (which == "all" || which == "highway") buses.Add(("highway", TerribleTransit.Levels.BusLoad.HighwayCoach));
if (which == "all" || which == "party") buses.Add(("party", TerribleTransit.Levels.BusLoad.PartyBus));
var clock = Stopwatch.StartNew();
int total = 0;
CampaignReport cityReport = null;
foreach (var (name, load) in buses)
{
    var report = CampaignReport.Make(runs, null, load);
    if (name == "city") cityReport = report;
    Console.WriteLine($"== bus {name}: seats {load.Seats}, capacity {load.Capacity}, factor {load.Factor:0.00}");
    Console.Write(report.Table());
    // the city bus is held to the bands of DR-0009; every other bus to the city bus's own result (it needs --bus all or a run of the city bus first)
    // --nogate: print the table only (tuning sweeps; the city bus is not run again for the comparison)
    if (Array.IndexOf(args, "--nogate") >= 0) continue;
    var violations = name == "city" ? report.Violations() : report.BusViolations(cityReport ?? CampaignReport.Make(runs, null, TerribleTransit.Levels.BusLoad.City));
    foreach (var v in violations) Console.WriteLine("MISS  " + name + " " + v);
    total += violations.Count;
}
if (Array.IndexOf(args, "--nogate") >= 0) { Console.WriteLine($"table only, no gate ({clock.Elapsed.TotalSeconds:0} s)"); return 0; }
Console.WriteLine($"{(total == 0 ? "campaign gate: pass" : $"campaign gate: FAIL ({total} misses)")} ({clock.Elapsed.TotalSeconds:0} s)");
return total == 0 ? 0 : 1;
