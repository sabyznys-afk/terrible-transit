using System.Globalization;
using TerribleTransit.Achievements;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// E08 wiring (host and offline only; a client never books a shift). A finished shift or a passed level reports the facts the game
    /// really has to the achievement service; every fact without a source here stays unset and so satisfies no clause (see DR-0011).
    /// The platform behind the service is the in-memory reference platform until the Steam wrapper (I02) exists, so nothing reaches
    /// Steam yet; the local progress string in the company save is the record. All thresholds and the 50 definitions are PROVISIONAL.
    /// </summary>
    public sealed partial class DemoGame
    {
        const string AchievementsField = "achievements", AchievementStatsField = "achstats";

        MockPlatform _achievementPlatform;
        bool _achievementsUnreadable, _achievementStatsUnreadable;
        int _shiftsCompleted;

        /// <summary>Unlock state of the 50 achievements; created with the wallet.</summary>
        public AchievementService Achievements { get; private set; }

        void LoadAchievements()
        {
            _achievementPlatform = new MockPlatform(); _achievementPlatform.Initialize();
            _achievementsUnreadable = _achievementStatsUnreadable = false; _shiftsCompleted = 0;
            var progress = new AchievementProgress();
            string text = Storage.Get(AchievementsField), stats = Storage.Get(AchievementStatsField);
            if (text != null && !AchievementProgress.TryParse(text, out progress)) { progress = new AchievementProgress(); _achievementsUnreadable = true; }
            if (stats != null && !TryParseStats(stats, out _shiftsCompleted)) { _shiftsCompleted = 0; _achievementStatsUnreadable = true; }
            if (Achievements != null) Achievements.Unlocked -= OnAchievementUnlocked;
            Achievements = new AchievementService(_achievementPlatform, progress);
            Achievements.Unlocked += OnAchievementUnlocked;
            Achievements.SyncWithPlatform();
        }

        static bool TryParseStats(string text, out int shifts)
        {
            shifts = 0; var p = text.Split('|');
            return p.Length == 2 && p[0] == "1" && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out shifts) && shifts <= 1000000;
        }

        void OnAchievementUnlocked(AchievementDefinition d)
        {
            Notice = string.Format(_loc.T("achievement.unlocked"), _loc.T(d.NameKey)); _noticeFor = NoticeSeconds * 2f;
        }

        /// <summary>Called after the wallet is booked. <paramref name="level"/>: a passed level (not a plain shift).</summary>
        void ReportAchievementFacts(in ShiftStats stats, bool level)
        {
            if (Achievements == null || _achievementsUnreadable) return;
            if (_shiftsCompleted < 1000000) _shiftsCompleted++;
            var b = new FactBatch()
                .Set(FactId.ShiftStars, ShiftStars).Set(FactId.ShiftsCompleted, _shiftsCompleted)
                .Set(FactId.PassengersDelivered, stats.Delivered).Set(FactId.PassengersLost, stats.LeftAngry)
                .Set(FactId.ShiftFareCash, ShiftCash).Set(FactId.AllStopsServed, stats.Missed == 0 ? 1 : 0)
                .Set(FactId.CrewSize, Net != null && Net.Session != null ? Mathf.Clamp(Net.Session.Players.Count, 1, 8) : 1)
                .Set(FactId.CashBalance, Economy.Get(Currency.Cash)).Set(FactId.Rank, Economy.Rank)
                .Set(FactId.StageReached, EffectiveStage);
            if (LevelsOn || level) b.Set(FactId.LevelsPassed, Progress.HighestPassed).Set(FactId.FreeModeUnlocked, Progress.FreeModeUnlocked ? 1 : 0);
            Achievements.Consume(b);
        }

        void AddAchievementFields(System.Collections.Generic.Dictionary<string, string> more)
        {
            if (Achievements == null) return;
            if (!_achievementsUnreadable) more[AchievementsField] = Achievements.Progress.Write();
            if (!_achievementStatsUnreadable) more[AchievementStatsField] = "1|" + _shiftsCompleted.ToString(CultureInfo.InvariantCulture);
        }
    }
}
