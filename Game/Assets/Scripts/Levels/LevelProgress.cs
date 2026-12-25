using System;
using System.Globalization;

namespace TerribleTransit.Levels
{
    /// <summary>What a finished attempt paid and changed.</summary>
    public struct LevelPayout { public int Cash; public bool Unlocked, FreeModeJustUnlocked; }

    /// <summary>The best passed attempt of one level.</summary>
    public struct LevelBest
    {
        public bool Passed;
        public int TimeSec, Angry, Stars;
    }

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

        /// <summary>Owner rule 2026-12-18 (DR-0014): every level can be played from the start. Not saved; the game sets it.</summary>
        public bool AllOpen;
        /// <summary>The best passed attempt of each level (field "levelbest" of the save, beside the campaign).</summary>
        public LevelBest[] Best = new LevelBest[LevelTable.Count];

        /// <summary>Passed, in order or out of order.</summary>
        public bool Passed(int level) => level >= 1 && level <= LevelTable.Count && (level <= HighestPassed || Best[level - 1].Passed);
        public int PassedCount { get { int n = 0; for (int i = 1; i <= LevelTable.Count; i++) if (Passed(i)) n++; return n; } }
        public bool Tried(int level) => level >= 1 && level <= LevelTable.Count && Attempts[level - 1] > 0;
        public int HighestUnlocked => Math.Min(LevelTable.Count, HighestPassed + 1);
        public bool FreeModeUnlocked => HighestPassed >= LevelTable.Count;
        public bool CanPlay(int level) => level >= 1 && level <= (AllOpen ? LevelTable.Count : HighestUnlocked);

        /// <summary>
        /// Books a finished attempt; call once per run. A running or locked level changes nothing.
        /// <paramref name="quality01"/> is the shift quality (stops served, passengers kept, care) and only matters on a pass.
        /// </summary>
        public LevelPayout Record(LevelRun run, float quality01, int stars = 0)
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
                bool before = Passed(level);
                Book(level, run.ElapsedSec, run.Angry, stars);
                if (before) reward *= ReplayShare;
                else
                {
                    bool free = FreeModeUnlocked;
                    Climb();
                    pay.Unlocked = !AllOpen && level < LevelTable.Count;
                    pay.FreeModeJustUnlocked = !free && FreeModeUnlocked;
                }
            }
            else reward *= FailKeptShare * run.Progress01;
            pay.Cash = (int)Math.Round(reward);
            Cash = Math.Min(MaxCash, Cash + pay.Cash);
            return pay;
        }

        /// <summary>
        /// A level another machine judged, for a crew member's own campaign: the attempt, the pass with its figures and the pay, as given.
        /// </summary>
        public void Credit(int level, bool passed, float timeSec, int angry, int stars, int cash)
        {
            if (!CanPlay(level)) return;
            Attempts[level - 1] = Math.Min(MaxAttempts, Attempts[level - 1] + 1);
            if (passed) { Book(level, timeSec, angry, stars); Climb(); }
            Cash = Math.Min(MaxCash, Cash + Math.Max(0, cash));
        }

        // the campaign counts the levels passed without a gap; a gap closed later counts the ones beyond it too
        void Climb() { while (HighestPassed < LevelTable.Count && Passed(HighestPassed + 1)) HighestPassed++; }

        void Book(int level, float timeSec, int angry, int stars)
        {
            var old = Best[level - 1];
            int time = (int)Math.Ceiling(Math.Max(0f, Math.Min(MaxTimeSec, timeSec)));
            stars = Math.Max(0, Math.Min(5, stars));
            if (old.Passed && (old.Stars > stars || old.Stars == stars && old.TimeSec > 0 && old.TimeSec <= time)) return;
            Best[level - 1] = new LevelBest { Passed = true, TimeSec = time, Angry = Math.Max(0, Math.Min(MaxAngry, angry)), Stars = stars };
        }

        const int MaxTimeSec = 1000000, MaxAngry = 100000;

        /// <summary>"1;level:seconds:angry:stars;..." - only the passed levels.</summary>
        public string WriteBest()
        {
            var parts = new System.Text.StringBuilder("1");
            for (int i = 0; i < Best.Length; i++)
                if (Best[i].Passed)
                    parts.Append(';').Append(string.Join(":", (i + 1).ToString(CultureInfo.InvariantCulture), Best[i].TimeSec.ToString(CultureInfo.InvariantCulture),
                        Best[i].Angry.ToString(CultureInfo.InvariantCulture), Best[i].Stars.ToString(CultureInfo.InvariantCulture)));
            return parts.ToString();
        }

        /// <summary>Tolerant: a damaged entry is left out and the others are kept. False when the text is of a version this build does not know.</summary>
        public bool ReadBest(string text)
        {
            var parts = text?.Split(';');
            if (parts == null || parts[0] != "1") return false;
            for (int i = 1; i < parts.Length; i++)
            {
                var p = parts[i].Split(':');
                if (p.Length < 4 || !Number(p[0], out long level) || level < 1 || level > LevelTable.Count) continue;
                if (!Number(p[1], out long time) || time > MaxTimeSec || !Number(p[2], out long angry) || angry > MaxAngry || !Number(p[3], out long stars) || stars > 5) continue;
                Best[level - 1] = new LevelBest { Passed = true, TimeSec = (int)time, Angry = (int)angry, Stars = (int)stars };
            }
            return true;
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
