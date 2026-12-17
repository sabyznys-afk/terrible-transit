using System;
using System.Collections.Generic;

namespace TerribleTransit.Achievements
{
    /// <summary>
    /// The 50 achievements. THIS LIST IS A PROPOSAL awaiting owner confirmation (DR-0011) and every threshold is PROVISIONAL.
    /// Order is the catalogue order used for display and for the save string.
    /// </summary>
    public static class AchievementCatalog
    {
        public const int ExpectedCount = 50;
        static readonly AchievementDefinition[] _all = Build();
        static readonly Dictionary<string, int> _index = Index(_all);

        public static IReadOnlyList<AchievementDefinition> All => _all;
        public static int Count => _all.Length;
        public static bool TryGet(string id, out AchievementDefinition def)
        {
            if (id != null && _index.TryGetValue(id, out int i)) { def = _all[i]; return true; }
            def = null; return false;
        }

        static Clause Min(FactId f, double x) => new Clause(f, Compare.AtLeast, x);
        static Clause Max(FactId f, double x) => new Clause(f, Compare.AtMost, x);
        static AchievementDefinition A(string id, AchievementGroup g, params Clause[] c) => new AchievementDefinition(id, g, c);

        static Dictionary<string, int> Index(AchievementDefinition[] all)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < all.Length; i++) d.Add(all[i].Id, i);   // throws on a duplicate id: caught by every test that touches the catalogue
            return d;
        }

        static AchievementDefinition[] Build()
        {
            const AchievementGroup S = AchievementGroup.Shift, E = AchievementGroup.Economy, T = AchievementGroup.Station,
                L = AchievementGroup.Level, R = AchievementGroup.Recovery, C = AchievementGroup.Crew;
            return new[]
            {
                // Shift (13)
                A("first_shift", S, Min(FactId.ShiftsCompleted, 1)),
                A("shifts_10", S, Min(FactId.ShiftsCompleted, 10)),
                A("shifts_50", S, Min(FactId.ShiftsCompleted, 50)),
                A("shifts_200", S, Min(FactId.ShiftsCompleted, 200)),
                A("five_stars", S, Min(FactId.ShiftStars, 5)),
                A("streak_5", S, Min(FactId.StarStreak, 5)),
                A("streak_15", S, Min(FactId.StarStreak, 15)),
                A("nobody_left_behind", S, Min(FactId.ShiftStars, 4), Max(FactId.PassengersLost, 0), Min(FactId.PassengersDelivered, 10)),
                A("full_bus_day", S, Min(FactId.PassengersDelivered, 40)),
                A("every_stop", S, Min(FactId.AllStopsServed, 1), Min(FactId.ShiftStars, 3)),
                A("time_to_spare", S, Min(FactId.SecondsToSpare, 120), Min(FactId.ShiftStars, 4)),
                A("dented_not_dead", S, Min(FactId.BusDamagePercent, 70), Min(FactId.ShiftStars, 3)),
                A("spotless_bus", S, Max(FactId.BusDamagePercent, 0), Min(FactId.ShiftStars, 4), Min(FactId.EventsSurvived, 3)),
                // Economy (13)
                A("first_thousand", E, Min(FactId.CashBalance, 1000)),
                A("ten_thousand", E, Min(FactId.CashBalance, 10000)),
                A("hundred_thousand", E, Min(FactId.CashBalance, 100000)),
                A("big_fare_day", E, Min(FactId.ShiftFareCash, 2000)),
                A("lifetime_fares", E, Min(FactId.LifetimeFares, 50000)),
                A("rank_3", E, Min(FactId.Rank, 3)),
                A("rank_6", E, Min(FactId.Rank, 6)),
                A("rank_10", E, Min(FactId.Rank, 10)),
                A("chaos_cap", E, Min(FactId.ChaosBonusCapHit, 1)),
                A("chaos_stamps", E, Min(FactId.ChaosStamps, 25)),
                A("first_upgrade", E, Min(FactId.UpgradesBought, 1)),
                A("upgrades_10", E, Min(FactId.UpgradesBought, 10)),
                A("second_bus", E, Min(FactId.BusesOwned, 2)),
                // Stations and events (10)
                A("stations_3", T, Min(FactId.StationTypesUsed, 3)),
                A("all_stations", T, Min(FactId.StationTypesUsed, 8)),
                A("first_event", T, Min(FactId.EventsTotal, 1)),
                A("events_25", T, Min(FactId.EventsTotal, 25)),
                A("event_collector", T, Min(FactId.EventTypesSeen, 10)),
                A("event_master", T, Min(FactId.EventTypesSeen, 20)),
                A("calm_under_fire", T, Min(FactId.EventsSurvived, 5), Min(FactId.ShiftStars, 4)),
                A("meet_the_crowd", T, Min(FactId.PassengerTypesDelivered, 6)),
                A("vip_first", T, Min(FactId.VipDelivered, 1)),
                A("vip_25", T, Min(FactId.VipDelivered, 25)),
                // Level progress (9)
                A("level_1", L, Min(FactId.LevelsPassed, 1)),
                A("level_5", L, Min(FactId.LevelsPassed, 5)),
                A("level_10", L, Min(FactId.LevelsPassed, 10)),
                A("level_20", L, Min(FactId.LevelsPassed, 20)),
                A("free_mode", L, Min(FactId.FreeModeUnlocked, 1)),
                A("first_try_10", L, Min(FactId.LevelFirstTryPasses, 10)),
                A("stubborn", L, Min(FactId.LevelAttemptsSingle, 10)),
                A("stage_1", L, Min(FactId.StageReached, 1)),
                A("stage_3", L, Min(FactId.StageReached, 3)),
                // Recovery and crew (5)
                A("back_on_the_bus", R, Min(FactId.RejoinedMidShift, 1)),
                A("survived_the_drop", R, Min(FactId.ShiftFinishedAfterRecovery, 1), Min(FactId.ShiftStars, 3)),
                A("recoveries_10", R, Min(FactId.RecoveriesTotal, 10)),
                A("full_crew", C, Min(FactId.CrewSize, 8), Min(FactId.ShiftStars, 3)),
                A("helping_hand", C, Min(FactId.CrewAssists, 10)),
            };
        }
    }
}
