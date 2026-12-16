using System;
using System.Collections.Generic;
using System.Globalization;

namespace TerribleTransit.Game
{
    /// <summary>What a finished shift is judged on.</summary>
    public struct ShiftStats
    {
        public int Stops, Missed, Delivered, LeftAngry;
        /// <summary>Fare disputes lost, luggage lost and complaints judged wrongly, together.</summary>
        public int Mistakes;
    }

    /// <summary>
    /// Stars and money for a shift. The stage table is the ASSUMED one of the economy simulator; the weights that turn a shift
    /// into stars are PROVISIONAL (the design never defined them). Tune here after playtests.
    /// </summary>
    public static class Progression
    {
        public readonly struct Stage
        {
            public readonly int MinShifts, Income, CashGate, StarsNeeded;
            public Stage(int minShifts, int income, int cashGate, int starsNeeded) { MinShifts = minShifts; Income = income; CashGate = cashGate; StarsNeeded = starsNeeded; }
        }

        public static readonly Stage[] Stages =
        {
            new Stage(7, 200, 1200, 2), new Stage(12, 400, 5000, 3), new Stage(13, 900, 12000, 3), new Stage(12, 2000, 0, 5)   // provisional (DR-0007, NOT approved by the owner): was 8/1500, 14, 16/4 stars
        };

        /// <summary>DR-0006: this many of the last <see cref="Window"/> shifts must reach the stage's stars.</summary>
        public const int GoodShiftsNeeded = 3, Window = 5;

        const float ServedWeight = 0.5f, KeptWeight = 0.3f, CareWeight = 0.2f, MistakesForZeroCare = 12f;
        const float OneStarQuality = 0.45f, FiveStarSpan = 0.5f;

        /// <summary>0..1: stops served, passengers who stayed to their stop, and care.</summary>
        public static float Quality(in ShiftStats s)
        {
            float served = s.Stops > 0 ? Clamp((s.Stops - s.Missed) / (float)s.Stops) : 0f;
            int rode = s.Delivered + s.LeftAngry;
            float kept = rode > 0 ? Clamp(s.Delivered / (float)rode) : 0f;
            float care = 1f - Clamp(s.Mistakes / MistakesForZeroCare);
            return ServedWeight * served + KeptWeight * kept + CareWeight * care;
        }

        /// <summary>The three parts of <see cref="Quality"/> and the total, in whole percent, for the results screen.</summary>
        public static void Parts(in ShiftStats s, out int served, out int kept, out int care, out int quality)
        {
            float a = s.Stops > 0 ? Clamp((s.Stops - s.Missed) / (float)s.Stops) : 0f;
            int rode = s.Delivered + s.LeftAngry;
            float b = rode > 0 ? Clamp(s.Delivered / (float)rode) : 0f;
            float c = 1f - Clamp(s.Mistakes / MistakesForZeroCare);
            served = (int)Math.Round(a * 100f); kept = (int)Math.Round(b * 100f); care = (int)Math.Round(c * 100f); quality = (int)Math.Round(Quality(s) * 100f);
        }

        public static int Stars(in ShiftStats s) => 1 + (int)Math.Round(4f * Clamp((Quality(s) - OneStarQuality) / FiveStarSpan));

        public static int Cash(int stage, in ShiftStats s) =>
            (int)Math.Round(Stages[stage].Income * Math.Max(0.4f, Math.Min(1.3f, Quality(s) / 0.8f)));

        static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>The company's progress: which stage, and what has been done in it.</summary>
    public sealed class Company
    {
        public int Stage { get; private set; }
        /// <summary>Shifts and money in the current stage.</summary>
        public int Shifts { get; private set; }
        public int Cash { get; private set; }
        readonly List<int> _recent = new List<int>();
        /// <summary>Stars of the last shifts in this stage, oldest first.</summary>
        public IReadOnlyList<int> Recent => _recent;

        public int GoodShifts
        {
            get { int n = 0; foreach (var s in _recent) if (s >= Progression.Stages[Stage].StarsNeeded) n++; return n; }
        }

        /// <summary>Book one finished shift. True when it moved the company to the next stage.</summary>
        public bool Record(int stars, int cash)
        {
            var stage = Progression.Stages[Stage];
            Shifts = Math.Min(Shifts + 1, 100000);
            Cash = (int)Math.Min((long)Cash + Math.Max(0, cash), 1000000000L);
            _recent.Add(Math.Max(1, Math.Min(5, stars)));
            if (_recent.Count > Progression.Window) _recent.RemoveAt(0);

            if (Stage >= Progression.Stages.Length - 1 || Shifts < stage.MinShifts || Cash < stage.CashGate ||
                _recent.Count < Progression.Window || GoodShifts < Progression.GoodShiftsNeeded) return false;
            Stage++; Shifts = 0; Cash = 0; _recent.Clear();
            return true;
        }

        public string Write() => string.Join("|", "1", Stage.ToString(CultureInfo.InvariantCulture), Shifts.ToString(CultureInfo.InvariantCulture),
            Cash.ToString(CultureInfo.InvariantCulture), string.Join(",", _recent));

        public static bool TryParse(string text, out Company company)
        {
            company = new Company();
            var p = text?.Split('|');
            if (p == null || p.Length != 5 || p[0] != "1") return false;
            if (!Number(p[1], out int stage) || !Number(p[2], out int shifts) || !Number(p[3], out int cash) || stage >= Progression.Stages.Length) return false;
            if (p[4].Length > 0)
                foreach (var item in p[4].Split(','))
                {
                    if (!Number(item, out int stars) || stars < 1 || stars > 5 || company._recent.Count == Progression.Window) return false;
                    company._recent.Add(stars);
                }
            company.Stage = stage; company.Shifts = shifts; company.Cash = cash;
            return true;
        }

        static bool Number(string s, out int value) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
