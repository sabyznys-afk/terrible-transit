using System;
using System.Globalization;

namespace TerribleTransit.Levels
{
    /// <summary>What a finished attempt paid and changed.</summary>
    public struct LevelPayout { public int Cash; public bool Unlocked, FreeModeJustUnlocked; }

    /// <summary>The saved campaign: levels passed, money and attempts. Plain fields only; <see cref="Write"/> and <see cref="TryParse"/> are the save format.</summary>
    [Serializable]
    public sealed class LevelProgress
    {
        /// <summary>Share of the reward kept after a failed attempt, scaled by how far the crew got.</summary>
        public const float FailKeptShare = 0.35f;
        /// <summary>Share paid for passing a level again.</summary>
        public const float ReplayShare = 0.5f;
        const long MaxCash = 1000000000L; const int MaxAttempts = 1000000;

        public int HighestPassed;
        public long Cash;
        public int[] Attempts = new int[LevelTable.Count];

        public int HighestUnlocked => Math.Min(LevelTable.Count, HighestPassed + 1);
        public bool FreeModeUnlocked => HighestPassed >= LevelTable.Count;
        public bool CanPlay(int level) => level >= 1 && level <= HighestUnlocked;

        /// <summary>
        /// Books a finished attempt; call once per run. A running or locked level changes nothing.
        /// <paramref name="quality01"/> is the shift quality (stops served, passengers kept, care) and only matters on a pass.
        /// </summary>
        public LevelPayout Record(LevelRun run, float quality01)
        {
            var pay = new LevelPayout();
            if (run == null || run.Status == LevelStatus.Running) return pay;
            int level = run.Rules.Spec.Number;
            if (!CanPlay(level)) return pay;
            Attempts[level - 1] = Math.Min(MaxAttempts, Attempts[level - 1] + 1);
            double reward = run.Rules.Spec.Reward;
            if (run.Status == LevelStatus.Passed)
            {
                float q = float.IsNaN(quality01) ? 0f : quality01;
                reward *= Math.Max(0.4f, Math.Min(1.3f, q / 0.8f));
                if (level <= HighestPassed) reward *= ReplayShare;
                else
                {
                    HighestPassed = level;
                    pay.Unlocked = level < LevelTable.Count;
                    pay.FreeModeJustUnlocked = level == LevelTable.Count;
                }
            }
            else reward *= FailKeptShare * run.Progress01;
            pay.Cash = (int)Math.Round(reward);
            Cash = Math.Min(MaxCash, Cash + pay.Cash);
            return pay;
        }

        public string Write() => string.Join("|", "1", HighestPassed.ToString(CultureInfo.InvariantCulture),
            Cash.ToString(CultureInfo.InvariantCulture), string.Join(",", Attempts));

        /// <summary>A damaged save is refused as a whole; the result is then a fresh campaign.</summary>
        public static bool TryParse(string text, out LevelProgress progress)
        {
            progress = new LevelProgress();
            var p = text?.Split('|');
            if (p == null || p.Length != 4 || p[0] != "1") return false;
            if (!Number(p[1], out long passed) || passed > LevelTable.Count || !Number(p[2], out long cash) || cash > MaxCash) return false;
            var items = p[3].Split(',');
            if (items.Length != LevelTable.Count) return false;
            var result = new LevelProgress { HighestPassed = (int)passed, Cash = cash };
            for (int i = 0; i < items.Length; i++)
            {
                if (!Number(items[i], out long n) || n > MaxAttempts) return false;
                result.Attempts[i] = (int)n;
            }
            progress = result;
            return true;
        }

        static bool Number(string s, out long value) => long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
