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
        const string AchievementsField = "achievements", AchievementStatsField = "achstats", AchievementCareerField = "achcareer";
        /// <summary>Command-line switch for <see cref="ExtraAchievementFacts"/>.</summary>
        public const string ExtraAchievementFactsArg = "-achievementFacts";
        /// <summary>A station counts as used once this player has manned it this long in shifts (PROVISIONAL).</summary>
        public const float StationUseSeconds = 3f;

        AchievementCareer _career = new AchievementCareer();
        string _careerUnreadable;                 // a line this build cannot read is left as it is in the file
        readonly float[] _stationSeconds = new float[16];
        int _eventsThisShift;
        bool _rejoinedThisShift;

        MockPlatform _achievementPlatform;
        bool _achievementsUnreadable, _achievementStatsUnreadable;
        int _shiftsCompleted;

        /// <summary>
        /// Also report the facts added after the first integration (chaos stamps, buses owned, bus damage, attempts at one level,
        /// events, spare time, chaos cap, rejoins and the career totals).
        /// Off by default: nobody has seen the achievements they unlock fire in play. The other facts are always reported.
        /// </summary>
        public bool ExtraAchievementFacts { get; set; }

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
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), ExtraAchievementFactsArg) >= 0) ExtraAchievementFacts = true;
            string career = Storage.Get(AchievementCareerField);
            _careerUnreadable = null; _career = new AchievementCareer();
            System.Array.Clear(_stationSeconds, 0, _stationSeconds.Length);
            if (career != null && !AchievementCareer.TryParse(career, out _career)) _careerUnreadable = career;
        }

        // the career is only tracked with the flag on, so that switching it on later never claims moments nobody recorded
        bool Tracking => ExtraAchievementFacts && Achievements != null && _careerUnreadable == null;

        /// <summary>Called by NewShiftSystems: what only counts within one shift starts again (a further leg is the same shift).</summary>
        void NewAchievementShift() { if (_legChange) return; _eventsThisShift = 0; _rejoinedThisShift = false; }

        void TrackEventTold(string id) { if (Tracking) _career.EventSeen(id); }

        /// <summary>An event is lived through when it ends, won or lost; an aborted one never happened.</summary>
        void TrackEventEnded(TerribleTransit.Events.EventResult result)
        {
            if (result != TerribleTransit.Events.EventResult.Resolved && result != TerribleTransit.Events.EventResult.Failed) return;
            _eventsThisShift++;
            if (Tracking) _career.EventLivedThrough();
        }

        /// <summary>Host and offline, every physics step: which stations this player really mans.</summary>
        void TrackStations(float dt)
        {
            if (!Tracking || Shift.Finished) return;
            foreach (var id in HatsOf(Me))
                if ((_stationSeconds[(int)id] += dt) >= StationUseSeconds) _career.StationUsed(id.ToString());
        }

        /// <summary>The passengers this shift or leg has delivered, before it is put away.</summary>
        void TrackDelivered() { if (Tracking) foreach (var type in Shift.DeliveredTypes) _career.PassengerDelivered(type); }

        void TrackAssist(PlayerId helper, PlayerId helped) { if (Tracking && helper == Me && !helped.IsNone && helped != Me) _career.Assisted(); }

        /// <summary>A failed level or contract: it ends the streak; what was earned and delivered still counts.</summary>
        void TrackFailedShift() { if (!Tracking) return; TrackDelivered(); _career.Shift(0, ShiftCash); }

        /// <summary>A client came back to its seat after the link was lost; <paramref name="midShift"/>: into a running shift.</summary>
        public void NoteRejoined(bool midShift)
        {
            if (!Tracking || _achievementsUnreadable) return;
            _rejoinedThisShift = midShift;
            _career.Recovered();
            var b = new FactBatch().Set(FactId.RecoveriesTotal, _career.Recoveries);
            if (midShift) b.Set(FactId.RejoinedMidShift, 1);
            Achievements.Consume(b);
            SaveCompany();
        }

        /// <summary>A client books no shift; the one thing it reports is that the shift it came back to was finished.</summary>
        void ReportRejoinedFinish()
        {
            if (!_rejoinedThisShift || !View.Finished || View.Stars <= 0 || !Tracking || _achievementsUnreadable) return;
            _rejoinedThisShift = false;
            Achievements.Consume(new FactBatch().Set(FactId.ShiftFinishedAfterRecovery, 1).Set(FactId.ShiftStars, View.Stars));
            SaveCompany();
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
            if (LevelsOn || level) b.Set(FactId.LevelsPassed, Progress.PassedCount).Set(FactId.FreeModeUnlocked, Progress.FreeModeUnlocked ? 1 : 0);
            if (ExtraAchievementFacts)
            {
                b.Set(FactId.ChaosStamps, Economy.Get(Currency.ChaosStamps)).Set(FactId.BusesOwned, BusesOwned());
                if (BreakdownsOn) b.Set(FactId.BusDamagePercent, DamagePercent());
                if (level) b.Set(FactId.LevelAttemptsSingle, MostAttempts());
                b.Set(FactId.EventsSurvived, _eventsThisShift);
                b.Set(FactId.ChaosBonusCapHit, ShiftCash > 0 && _bonus.Fraction >= EconomyConstants.ChaosBonusCap - 1e-9 ? 1 : 0);
                if (level && Run != null && Run.Status == TerribleTransit.Levels.LevelStatus.Passed) b.Set(FactId.SecondsToSpare, Mathf.FloorToInt(Run.RemainingSec));
                if (Tracking)
                {
                    TrackDelivered(); _career.Shift(ShiftStars, ShiftCash);
                    // a first try: passed, and the campaign has seen exactly one attempt at it
                    for (int n = 1; n <= TerribleTransit.Levels.LevelTable.Count; n++)
                        if (Progress.Passed(n) && Progress.Attempts[n - 1] == 1) _career.PassedFirstTry(n);
                    _career.Report(b);
                }
            }
            Achievements.Consume(b);
        }

        int BusesOwned()
        {
            int n = 0; foreach (var item in TerribleTransit.Meta.Garage.Buses) if (Shop.Owns(item.Id)) n++;
            return n;
        }

        // the mean wear of the bus systems, the figure the mechanic's plate shows
        int DamagePercent()
        {
            float wear = 0f; for (int i = 0; i < TerribleTransit.Sim.BusDamage.SystemCount; i++) wear += Shift.Damage.Wear((TerribleTransit.Sim.BusSystem)i);
            return Mathf.RoundToInt(Mathf.Clamp01(wear / TerribleTransit.Sim.BusDamage.SystemCount / TerribleTransit.Sim.BusDamage.WearMax) * 100f);
        }

        int MostAttempts() { int n = 0; foreach (int a in Progress.Attempts) n = Mathf.Max(n, a); return n; }

        void AddAchievementFields(System.Collections.Generic.Dictionary<string, string> more)
        {
            if (Achievements == null) return;
            if (!_achievementsUnreadable) more[AchievementsField] = Achievements.Progress.Write();
            if (!_achievementStatsUnreadable) more[AchievementStatsField] = "1|" + _shiftsCompleted.ToString(CultureInfo.InvariantCulture);
            var career = _careerUnreadable ?? _career.Write();
            if (career != new AchievementCareer().Write()) more[AchievementCareerField] = career;
        }
    }
}
