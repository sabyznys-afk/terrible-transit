using System;
using System.Collections.Generic;
using TerribleTransit.Levels;
using TerribleTransit.Levels.Simulation;

// K08: expected minutes of the five demo shifts. MODEL (campaign simulator, a stand-in driver and crew), never a human playthrough.
// usage: DemoMinutes [--runs N] [--crew N] ; exit 1 when a cohort's total misses 50..70 minutes, 2 when a shift is out of 8..14 minutes (printed as FLAG, exit code 2 only with --strict).
int runs = 40, crew = 2; bool strict = Array.IndexOf(args, "--strict") >= 0;
for (int i = 0; i + 1 < args.Length; i++) { if (args[i] == "--runs") runs = int.Parse(args[i + 1]); if (args[i] == "--crew") crew = int.Parse(args[i + 1]); }
Console.WriteLine($"demo: {DemoPlan.Shifts} shifts, legs {string.Join(" + ", Array.ConvertAll(new List<LegFacts>(DemoPlan.Legs).ToArray(), l => l.Folder))}, crew {crew}, {runs} runs per cell (MODEL)");
int flags = 0, misses = 0;
foreach (Cohort cohort in new[] { Cohort.Skilled, Cohort.Average })
{
    var shifts = DemoMinutesModel.Play(cohort, crew, runs);
    Console.WriteLine($"-- {cohort}");
    Console.WriteLine("level  clean-min  limit-min  pass%  pass-min  fail-min  expected-min(with retries)");
    foreach (var s in shifts)
    {
        string flag = s.OutOfBand || s.CleanOutOfBand ? "  FLAG outside 8-14" : "";
        if (!string.IsNullOrEmpty(flag)) flags++;
        Console.WriteLine($"{s.Level,5}  {s.CleanMin,9:0.0}  {s.LimitMin,9:0.0}  {100 * s.PassRate,5:0.0}  {s.MeanPassMin,8:0.0}  {s.MeanFailMin,8:0.0}  {s.ExpectedMin,10:0.0}{flag}");
    }
    double clean = DemoMinutesModel.Total(shifts, true), exp = DemoMinutesModel.Total(shifts, false);
    bool ok = exp >= 50.0 && exp <= 70.0;
    if (!ok) misses++;
    Console.WriteLine($"total: clean-run estimate {clean:0.0} min, simulated with retries {exp:0.0} min, goal ~{DemoEdition.TargetMinutes:0} (50-70 {(ok ? "ok" : "MISSED")})");
}
Console.WriteLine("shift clocks only: no menus, result pages, depot, tutorial or load times (those add minutes and are not modelled)");
return misses > 0 ? 1 : strict && flags > 0 ? 2 : 0;
