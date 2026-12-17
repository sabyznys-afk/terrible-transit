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
int runs = CampaignReport.DefaultRuns;
for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--runs") runs = int.Parse(args[i + 1]);
var clock = Stopwatch.StartNew();
var report = CampaignReport.Make(runs);
Console.Write(report.Table());
var violations = report.Violations();
foreach (var v in violations) Console.WriteLine("MISS  " + v);
Console.WriteLine($"{(violations.Count == 0 ? "campaign gate: pass" : $"campaign gate: FAIL ({violations.Count} misses)")} ({clock.Elapsed.TotalSeconds:0} s)");
return violations.Count == 0 ? 0 : 1;
