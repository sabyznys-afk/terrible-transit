using System.Globalization;
using TerribleTransit.Achievements;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// E08 wiring. A finished shift or a passed level reports, on the host, offline and on each connected player, the facts the game
    /// really has to the achievement service; every fact without a source here stays unset and so satisfies no clause (see DR-0011).
    /// The platform behind the service is <see cref="Platform"/> (I02). No Steam adapter is in this repository, so nothing reaches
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
            ForgetPlatform();
            _achievementsUnreadable = _achievementStatsUnreadable = false; _shiftsCompleted = 0;
            var progress = new AchievementProgress();
            string text = Storage.Get(AchievementsField), stats = Storage.Get(AchievementStatsField);
            if (text != null && !AchievementProgress.TryParse(text, out progress)) { progress = new AchievementProgress(); _achievementsUnreadable = true; }
            if (stats != null && !TryParseStats(stats, out _shiftsCompleted)) { _shiftsCompleted = 0; _achievementStatsUnreadable = true; }
            if (Achievements != null) Achievements.Unlocked -= OnAchievementUnlocked;
            Achievements = new AchievementService(Platform, progress);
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

        // VIPs delivered and upgrades bought are the player's own actions, so they count without the switch (DR-0018)
        void TrackVips(int delivered) { if (Achievements != null && _careerUnreadable == null) _career.Vip(delivered); }

        // a passed shift reports the VIP total with its other facts; a failed level never gets there, so it reports it alone
        void ReportVipFacts()
        {
            if (Achievements == null || _achievementsUnreadable || _careerUnreadable != null) return;
            Achievements.Consume(new FactBatch().Set(FactId.VipDelivered, _career.Vips));
        }

        /// <summary>The passengers this shift or leg has delivered, before it is put away.</summary>
        void TrackDelivered()
        {
            TrackVips(Shift.VipsDelivered);
            if (!Tracking) return;
            foreach (var type in Shift.DeliveredTypes) _career.PassengerDelivered(type);
        }

        /// <summary>An upgrade unlocks at the purchase, not at the end of the next shift.</summary>
        void ReportPurchaseFacts()
        {
            if (Achievements == null || _achievementsUnreadable) return;
            Achievements.Consume(new FactBatch().Set(FactId.UpgradesBought, TerribleTransit.Meta.BusUpgrades.Bought(Shop)));
        }

        void TrackAssist(PlayerId helper, PlayerId helped) { if (Tracking && helper == Me && !helped.IsNone && helped != Me) _career.Assisted(); }

        /// <summary>A failed level or contract: it ends the streak; what was earned and delivered still counts.</summary>
        void TrackFailedShift() { TrackDelivered(); ReportVipFacts(); if (Tracking) _career.Shift(0, ShiftCash); }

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

        /// <summary>Client, beside its booked receipt: the shift it came back to was finished.</summary>
        void ReportRejoinedFinish()
        {
            if (!_rejoinedThisShift || !View.Finished || View.Stars <= 0 || !Tracking || _achievementsUnreadable) return;
            if (_netNight && !_netCounted) return;          // a short night is not a finished shift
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
            var b = CompanyFacts(ShiftStars, stats.Delivered, stats.LeftAngry, ShiftCash, stats.Missed == 0 && (Shift.Night == null || Shift.EveryStopServed),
                Net != null && Net.Session != null ? Net.Session.Players.Count : 1, level);
            TrackDelivered();
            if (_careerUnreadable == null) b.Set(FactId.VipDelivered, _career.Vips);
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
                    _career.Shift(ShiftStars, ShiftCash);
                    NoteFirstTries();
                    _career.Report(b);
                }
            }
            Achievements.Consume(b);
        }

        // the facts of a judged shift that every player's own company has: the host's and a connected player's
        FactBatch CompanyFacts(int stars, int delivered, int lost, int fare, bool allStops, int crew, bool level)
        {
            var b = new FactBatch()
                .Set(FactId.ShiftStars, stars).Set(FactId.ShiftsCompleted, _shiftsCompleted)
                .Set(FactId.PassengersDelivered, delivered).Set(FactId.PassengersLost, lost)
                .Set(FactId.ShiftFareCash, fare).Set(FactId.AllStopsServed, allStops ? 1 : 0)
                .Set(FactId.CrewSize, Mathf.Clamp(crew, 1, 8))
                .Set(FactId.CashBalance, Economy.Get(Currency.Cash)).Set(FactId.Rank, Economy.Rank)
                .Set(FactId.StageReached, EffectiveStage)
                .Set(FactId.UpgradesBought, TerribleTransit.Meta.BusUpgrades.Bought(Shop));
            if (LevelsOn || level) b.Set(FactId.LevelsPassed, Progress.PassedCount).Set(FactId.FreeModeUnlocked, Progress.FreeModeUnlocked ? 1 : 0);
            return b;
        }

        // a first try: passed, and the campaign has seen exactly one attempt at it
        void NoteFirstTries()
        {
            for (int n = 1; n <= TerribleTransit.Levels.LevelTable.Count; n++)
                if (Progress.Passed(n) && Progress.Attempts[n - 1] == 1) _career.PassedFirstTry(n);
        }

        /// <summary>
        /// Client: the host's verdict, just booked into this player's own company. What only the host's simulation knows (events,
        /// stations, bus damage) stays unset.
        /// </summary>
        void ReportClientFacts(in ShiftReceipt r)
        {
            if (Achievements == null || _achievementsUnreadable) return;
            bool level = r.Kind != ReceiptKind.Shift;
            TrackVips(r.Vips);
            if (level && !r.Passed) { ReportVipFacts(); if (Tracking) _career.Shift(0, r.Cash); return; }
            if (_shiftsCompleted < 1000000) _shiftsCompleted++;
            var b = CompanyFacts(r.Stars, r.Delivered, r.Lost, r.Cash, r.Missed == 0, r.Crew, r.Kind == ReceiptKind.Level);
            if (_careerUnreadable == null) b.Set(FactId.VipDelivered, _career.Vips);
            if (ExtraAchievementFacts)
            {
                b.Set(FactId.ChaosStamps, Economy.Get(Currency.ChaosStamps)).Set(FactId.BusesOwned, BusesOwned());
                if (level) b.Set(FactId.LevelAttemptsSingle, MostAttempts());
                if (Tracking) { _career.Shift(r.Stars, r.Cash); NoteFirstTries(); _career.Report(b); }
            }
            Achievements.Consume(b);
        }

        int BusesOwned()
        {
            int n = 0; foreach (var item in TerribleTransit.Meta.Garage.AllBuses) if (Shop.Owns(item.Id)) n++;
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
