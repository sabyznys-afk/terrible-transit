using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Meta
{
    public enum UpgradeKind { Tyres, Cooling, Fuel, Doors }

    /// <summary>
    /// DR-0017: upgrades of the company's buses, sold by the garage and kept in its save. Each kind has <see cref="MaxLevel"/>
    /// levels bought in order; they count for whichever bus is driven. Prices, ranks and effects are PROVISIONAL and unplayed.
    /// </summary>
    public static class BusUpgrades
    {
        public const int MaxLevel = 3;
        static readonly double[] Prices = { 400, 900, 1800 };
        static readonly int[] Ranks = { 1, 2, 4 };
        // the share each level takes off: tyre wear, engine heat, fuel burnt, door travel time
        static readonly float[] Steps = { 0.15f, 0.10f, 0.12f, 0.12f };

        public static readonly IReadOnlyList<ShopItem> All = Build();

        static IReadOnlyList<ShopItem> Build()
        {
            var items = new List<ShopItem>();
            foreach (UpgradeKind kind in Enum.GetValues(typeof(UpgradeKind)))
                for (int level = 1; level <= MaxLevel; level++)
                    items.Add(new ShopItem(Id(kind, level), Currency.Cash, Prices[level - 1], 0, Ranks[level - 1], requires: level > 1 ? Id(kind, level - 1) : null));
            return items.AsReadOnly();
        }

        public static string Id(UpgradeKind kind, int level) => "up." + kind.ToString().ToLowerInvariant() + "." + level;

        public static int Level(Garage shop, UpgradeKind kind)
        {
            int level = 0;
            while (level < MaxLevel && shop.Owns(Id(kind, level + 1))) level++;
            return level;
        }

        /// <summary>The next level on sale, or null when the ladder is climbed.</summary>
        public static ShopItem Next(Garage shop, UpgradeKind kind)
        {
            int level = Level(shop, kind);
            return level >= MaxLevel ? null : All[(int)kind * MaxLevel + level];
        }

        public static int Bought(Garage shop)
        {
            int n = 0; foreach (var item in All) if (shop.Owns(item.Id)) n++;
            return n;
        }

        public static float Factor(UpgradeKind kind, int level) => 1f - Steps[(int)kind] * Math.Max(0, Math.Min(MaxLevel, level));
    }
}
