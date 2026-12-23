using System;
using System.Collections.Generic;
using TerribleTransit.Levels;
using TerribleTransit.Levels.Simulation;

/// <summary>One demo shift as the simulator plays it. All figures are MODEL output of the campaign simulator, not a timed playthrough.</summary>
public sealed class ShiftEstimate
{
    public int Level; public float CleanMin, LimitMin; public double PassRate, MeanPassMin, MeanFailMin, ExpectedMin; public int Runs;
    /// <summary>Minutes a player spends on this shift including expected retries: pass time + (1/p - 1) failed attempts.</summary>
    public bool OutOfBand => ExpectedMin < DemoEdition.ShiftMinMinutes || ExpectedMin > DemoEdition.ShiftMaxMinutes;
    public bool CleanOutOfBand => CleanMin < DemoEdition.ShiftMinMinutes || CleanMin > DemoEdition.ShiftMaxMinutes;
}

public static class DemoMinutesModel
{
    /// <summary>Plays the demo shifts <paramref name="runs"/> times with one cohort and crew (the simulator's own seeds, deterministic).</summary>
    public static List<ShiftEstimate> Play(Cohort cohort, int crew, int runs)
    {
        var list = new List<ShiftEstimate>();
        for (int level = 1; level <= DemoPlan.Shifts; level++)
        {
            var rules = LevelRules.For(level, crew, DemoPlan.Legs);
            double pass = 0, passSec = 0, fail = 0, failSec = 0;
            for (int k = 0; k < runs; k++)
            {
                var r = CampaignSim.Run(rules, cohort, k);
                if (r.Passed) { pass++; passSec += r.ElapsedSec; } else { fail++; failSec += r.ElapsedSec; }
            }
            double p = pass / runs, mp = pass > 0 ? passSec / pass / 60.0 : double.NaN, mf = fail > 0 ? failSec / fail / 60.0 : 0.0;
            // a shift is repeated until it is passed: expected failed attempts before the pass = (1-p)/p
            double expected = pass > 0 ? mp + (1.0 - p) / p * mf : double.NaN;
            list.Add(new ShiftEstimate { Level = level, CleanMin = rules.CleanRunSec / 60f, LimitMin = rules.TimeLimitSec / 60f, PassRate = p, MeanPassMin = mp, MeanFailMin = mf, ExpectedMin = expected, Runs = runs });
        }
        return list;
    }

    public static double Total(List<ShiftEstimate> shifts, bool clean)
    {
        double t = 0; foreach (var s in shifts) t += clean ? s.CleanMin : s.ExpectedMin; return t;
    }
}
