using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Meta
{
    // The data of the career layer: depot facilities, fleet running costs and company contracts.
    // EVERY NUMBER IN THIS FILE IS ASSUMED: none was measured, simulated or playtested.

    public enum Facility { Bays, Workshop, Dispatch, FuelStore }

    /// <summary>The depot's facilities. Level 0 is what every company has, free of charge.</summary>
    public static class DepotFacilities
    {
        public const int MaxLevel = 3;

        // ASSUMED: one-off price of level 1, 2, 3 and what each level costs every company day.
        static readonly double[][] Prices = { new double[] { 800, 2000, 4500 }, new double[] { 700, 1600, 3200 }, new double[] { 600, 1800, 4000 }, new double[] { 500, 1200, 2600 } };
        static readonly int[][] Running = { new[] { 0, 10, 25, 45 }, new[] { 0, 15, 35, 60 }, new[] { 0, 15, 40, 75 }, new[] { 0, 10, 20, 35 } };
        static readonly int[] MinRanks = { 1, 3, 5 };
        static readonly int[] BusBays = { 2, 3, 4, 5 };
        static readonly float[] Workshop = { 1f, 0.85f, 0.7f, 0.55f };
        static readonly float[] FuelPrice = { 1f, 0.94f, 0.88f, 0.82f };

        static int Clamp(int level) => Math.Max(0, Math.Min(MaxLevel, level));

        /// <summary>The price of going up to <paramref name="level"/> (1 to 3).</summary>
        public static double Price(Facility f, int level) => Prices[(int)f][Math.Max(1, Clamp(level)) - 1];
        public static int MinRank(int level) => MinRanks[Math.Max(1, Clamp(level)) - 1];
        /// <summary>What a facility at this level costs each company day.</summary>
        public static int DailyCost(Facility f, int level) => Running[(int)f][Clamp(level)];

        /// <summary>Bays: how many buses the company may own.</summary>
        public static int Buses(int level) => BusBays[Clamp(level)];
        /// <summary>Workshop: multiplies wear taken, repair prices and fleet upkeep.</summary>
        public static float WorkshopFactor(int level) => Workshop[Clamp(level)];
        /// <summary>Dispatch office: contracts held at once.</summary>
        public static int ContractSlots(int level) => 1 + Clamp(level);
        /// <summary>Dispatch office: offers on the board.</summary>
        public static int Offers(int level) => 3 + Clamp(level);
        /// <summary>Fuel store: multiplies the price of fuel and of a roadside delivery.</summary>
        public static float FuelFactor(int level) => FuelPrice[Clamp(level)];

        public static string NameKey(Facility f) => "career.facility." + f.ToString().ToLowerInvariant();
    }

    /// <summary>What keeping and selling a bus costs.</summary>
    public static class FleetCosts
    {
        /// <summary>Share of the shop price a sold bus fetches, before wear.</summary>
        public const double ResaleShare = 0.5;
        /// <summary>Days of upkeep it costs to bring a mothballed bus back.</summary>
        public const int ReactivationDays = 3;
        /// <summary>Cash per point of the bus's worst wear (0..100) added to a day's upkeep.</summary>
        public const double UpkeepPerWear = 1.0;

        /// <summary>A day's upkeep of an unworn bus by its shop item: the later buses share a type but not a bill.</summary>
        public static int BaseUpkeep(ShopItem bus)
        {
            switch (bus.Id)
            {
                case "bus.hopper": return 30;
                case "bus.heritage": return 20;
                case "bus.articulated": return 100;
                default: return BaseUpkeep(bus.Bus.Value);
            }
        }

        /// <summary>A day's upkeep of an unworn bus. The starter bus is free, so a broke company can always drive.</summary>
        public static int BaseUpkeep(BusType bus)
        {
            switch (bus)
            {
                case BusType.Minibus: return 25;
                case BusType.RegionalCoach: return 45;
                case BusType.HighwayCoach: return 80;
                case BusType.PartyBus: return 120;
                default: return 0;
            }
        }
    }

    /// <summary>A kind of company contract: what a run must achieve, how long there is, what it pays and what failing costs.</summary>
    public sealed class ContractTemplate
    {
        /// <summary>Stable: written into saves.</summary>
        public string Id;
        public ContractTier Tier;
        /// <summary>A fixed line of the network ("x1", "s24", "n7"), or "" for any shift.</summary>
        public string Line = "";
        /// <summary>Buses that may be used; null for any.</summary>
        public BusType[] Buses;
        public int Runs, Days;

        // what one run must achieve; a negative or zero "at least" means no demand
        public int MaxMissed = 99, MaxHarshBrakes = -1, MaxIgnored = -1, MinPassengers, MinStars, MinSafety = int.MinValue;
        public double MinOnTime;

        public int PayPerRun, CompletionBonus, Penalty;

        public string NameKey => "career.contract." + Id;
        public bool Allows(BusType bus) => Buses == null || Array.IndexOf(Buses, bus) >= 0;
    }

    public static class ContractCatalog
    {
        static readonly BusType[] CityMini = { BusType.CityBus, BusType.Minibus };

        /// <summary>The first one is always on the board: any bus, any shift, so there is always work to take.</summary>
        public static readonly IReadOnlyList<ContractTemplate> All = Array.AsReadOnly(new[]
        {
            new ContractTemplate { Id = "city_shuttle", Tier = ContractTier.Tier1, Runs = 3, Days = 6, MaxMissed = 1,
                PayPerRun = 100, CompletionBonus = 200, Penalty = 150 },
            new ContractTemplate { Id = "x1_commuter", Tier = ContractTier.Tier1, Line = "x1", Buses = CityMini, Runs = 3, Days = 5, MaxMissed = 2, MinOnTime = 0.6,
                PayPerRun = 200, CompletionBonus = 300, Penalty = 250 },
            new ContractTemplate { Id = "s24_school", Tier = ContractTier.Tier1, Line = "s24", Buses = new[] { BusType.CityBus, BusType.Minibus, BusType.RegionalCoach },
                Runs = 2, Days = 4, MaxMissed = 0, MaxHarshBrakes = 3, PayPerRun = 180, CompletionBonus = 250, Penalty = 200 },
            new ContractTemplate { Id = "city_club", Tier = ContractTier.Tier1, Buses = new[] { BusType.Minibus }, Runs = 3, Days = 6, MinStars = 3,
                PayPerRun = 170, CompletionBonus = 250, Penalty = 200 },

            new ContractTemplate { Id = "n7_works", Tier = ContractTier.Tier2, Line = "n7", Runs = 3, Days = 6, MaxMissed = 0, MaxIgnored = 0,
                Buses = new[] { BusType.CityBus, BusType.Minibus, BusType.PartyBus, BusType.RegionalCoach },
                PayPerRun = 320, CompletionBonus = 500, Penalty = 450 },
            new ContractTemplate { Id = "x1_gala", Tier = ContractTier.Tier2, Line = "x1", Buses = CityMini, Runs = 2, Days = 3, MaxMissed = 0, MinOnTime = 0.7,
                MinPassengers = 30, PayPerRun = 450, CompletionBonus = 500, Penalty = 500 },
            new ContractTemplate { Id = "s24_outing", Tier = ContractTier.Tier2, Line = "s24", Buses = new[] { BusType.RegionalCoach }, Runs = 3, Days = 7,
                MaxMissed = 0, MaxHarshBrakes = 2, PayPerRun = 420, CompletionBonus = 600, Penalty = 500 },
            new ContractTemplate { Id = "n7_party", Tier = ContractTier.Tier2, Line = "n7", Buses = new[] { BusType.PartyBus }, Runs = 2, Days = 4, MinPassengers = 6,
                MinSafety = 0, PayPerRun = 550, CompletionBonus = 700, Penalty = 650 },

            new ContractTemplate { Id = "coach_charter", Tier = ContractTier.Endgame, Buses = new[] { BusType.HighwayCoach }, Runs = 5, Days = 8, MinStars = 4,
                MaxMissed = 0, PayPerRun = 600, CompletionBonus = 1500, Penalty = 1500 },
            new ContractTemplate { Id = "x1_flagship", Tier = ContractTier.Endgame, Line = "x1", Buses = CityMini, Runs = 5, Days = 7, MaxMissed = 0,
                MaxIgnored = 0, MinOnTime = 0.8, PayPerRun = 650, CompletionBonus = 1800, Penalty = 1600 },
        });

        public static ContractTemplate ById(string id)
        {
            foreach (var t in All) if (t.Id == id) return t;
            return null;
        }
    }
}
