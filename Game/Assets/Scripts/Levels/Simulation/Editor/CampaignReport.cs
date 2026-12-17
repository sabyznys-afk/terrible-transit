using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TerribleTransit.Levels.Simulation
{
    /// <summary>The whole campaign for every crew size and cohort: the pass-rate table and the gate on it.</summary>
    public sealed class CampaignReport
    {
        public const int Crews = LevelRules.MaxCrew - LevelRules.MinCrew + 1;
        public const int DefaultRuns = 120;

        /// <summary>[level-1, crew-2, cohort]: pass rate in percent.</summary>
        public readonly float[,,] Pass = new float[LevelTable.Count, Crews, 3];
        /// <summary>Per level, average crew, all crew sizes: what failed the attempts (percent of all attempts).</summary>
        public readonly Dictionary<LevelFailReason, float>[] Fails = new Dictionary<LevelFailReason, float>[LevelTable.Count];
        public int Runs { get; private set; }

        public float Mean(int level, Cohort c) => Enumerable.Range(0, Crews).Average(i => Pass[level - 1, i, (int)c]);

        /// <summary>Deterministic: every attempt has its own seed, so the order the threads run in does not matter.</summary>
        public static CampaignReport Make(int runs = DefaultRuns, Action<float> progress = null)
        {
            var r = new CampaignReport { Runs = runs };
            for (int level = 1; level <= LevelTable.Count; level++)
            {
                var fails = new int[Crews][];
                int n = level;
                Parallel.For(0, Crews, i =>
                {
                    fails[i] = new int[Enum.GetValues(typeof(LevelFailReason)).Length];
                    for (int c = 0; c < 3; c++)
                    {
                        int passed = 0;
                        for (int k = 0; k < runs; k++)
                        {
                            var a = CampaignSim.Run(n, LevelRules.MinCrew + i, (Cohort)c, k);
                            if (a.Passed) passed++; else if (c == (int)Cohort.Average) fails[i][(int)a.Reason]++;
                        }
                        r.Pass[n - 1, i, c] = 100f * passed / runs;
                    }
                });
                var d = new Dictionary<LevelFailReason, float>();
                foreach (LevelFailReason reason in Enum.GetValues(typeof(LevelFailReason)))
                {
                    int total = fails.Sum(f => f[(int)reason]);
                    if (total > 0) d[reason] = 100f * total / (runs * Crews);
                }
                r.Fails[level - 1] = d;
                progress?.Invoke(level / (float)LevelTable.Count);
            }
            return r;
        }

        /// <summary>Every way the table misses its aims; empty when the gate passes.</summary>
        public List<string> Violations()
        {
            var v = new List<string>();
            for (int level = 1; level <= LevelTable.Count; level++)
            {
                var (min, max) = Bands.For(level);
                float mean = Mean(level, Cohort.Average);
                if (mean < min || mean > max) v.Add(Text($"L{level}: average crew passes {mean:0.0} %, band {min:0}-{max:0} %"));
                for (int i = 0; i < Crews; i++)
                {
                    float p = Pass[level - 1, i, (int)Cohort.Average];
                    if (p < min - Bands.CrewSlack || p > max + Bands.CrewSlack)
                        v.Add(Text($"L{level}: crew of {i + 2} passes {p:0.0} %, more than {Bands.CrewSlack:0} points outside {min:0}-{max:0} %"));
                    float skilled = Pass[level - 1, i, (int)Cohort.Skilled];
                    if (skilled < Bands.SkilledFloor) v.Add(Text($"L{level}: a skilled crew of {i + 2} passes {skilled:0.0} %, the floor is {Bands.SkilledFloor:0} %"));
                }
                if (level > 1 && mean > Mean(level - 1, Cohort.Average) + Bands.MonotoneSlack)
                    v.Add(Text($"L{level}: easier than L{level - 1} ({mean:0.0} % against {Mean(level - 1, Cohort.Average):0.0} %)"));
            }
            return v;
        }

        public string Table()
        {
            var b = new StringBuilder();
            b.AppendLine(Text($"Campaign simulator: pass rates in percent, {Runs} attempts per level, crew size and cohort. MODEL OUTPUT, not measurements."));
            b.AppendLine("level  band    |  average crew of 2    3    4    5    6    7    8  mean | skilled mean (min) | unskilled mean | average fails by");
            for (int level = 1; level <= LevelTable.Count; level++)
            {
                var (min, max) = Bands.For(level);
                b.Append(Text($"L{level,-4}  {min,2:0}-{max,-3:0}  |                 "));
                for (int i = 0; i < Crews; i++) b.Append(Text($"{Pass[level - 1, i, (int)Cohort.Average],5:0}"));
                float low = Enumerable.Range(0, Crews).Min(i => Pass[level - 1, i, (int)Cohort.Skilled]);
                b.Append(Text($" {Mean(level, Cohort.Average),5:0} | {Mean(level, Cohort.Skilled),8:0} ({low,3:0})    | {Mean(level, Cohort.Unskilled),8:0}       | "));
                b.AppendLine(string.Join(" ", Fails[level - 1].OrderByDescending(k => k.Value).Select(k => Text($"{k.Key} {k.Value:0}"))));
            }
            return b.ToString();
        }

        static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    }
}
