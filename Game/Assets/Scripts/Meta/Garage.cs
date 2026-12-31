using System;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Contracts;

namespace TerribleTransit.Meta
{
    /// <summary>Something the shop sells. Ids are stable: they are written into saves.</summary>
    public sealed class ShopItem
    {
        public readonly string Id;
        public readonly Currency Currency;
        public readonly double Price;
        /// <summary>Lowest 0-based stage and company rank that may buy it.</summary>
        public readonly int MinStage, MinRank;
        /// <summary>Set when the item is a bus.</summary>
        public readonly BusType? Bus;
        /// <summary>An item that must be owned before this one is sold, or null.</summary>
        public readonly string Requires;

        public ShopItem(string id, Currency currency, double price, int minStage, int minRank, BusType? bus = null, string requires = null)
        {
            if (string.IsNullOrEmpty(id) || id.IndexOf(' ') >= 0 || id.IndexOf('\n') >= 0) throw new ArgumentException("Bad item id.", nameof(id));
            if (currency == Currency.Reputation) throw new ArgumentException("Reputation is not spent.", nameof(currency));
            if (!(price >= 0) || double.IsInfinity(price)) throw new ArgumentOutOfRangeException(nameof(price));
            Id = id; Currency = currency; Price = price; MinStage = minStage; MinRank = minRank; Bus = bus; Requires = requires;
        }

        /// <summary>Localisation key of the item's name.</summary>
        public string NameKey => "economy.item." + Id;
    }

    /// <summary>
    /// The company's garage (F-095): what it owns and which bus it drives. Money is taken through the economy service, so
    /// the host's wallet stays the only one. Prices and unlocks of <see cref="Buses"/> are PROVISIONAL (prices re-set in E10 against the level rewards, see Documentation/ECONOMY_TUNING.md; unplayed).
    /// </summary>
    public sealed class Garage
    {
        /// <summary>The bus every company starts with: the one the game drives today.</summary>
        public const BusType StarterBus = BusType.CityBus;

        public static readonly IReadOnlyList<ShopItem> Buses = Array.AsReadOnly(new[]
        {
            new ShopItem("bus.city", Currency.Cash, 0, 0, 1, BusType.CityBus),
            new ShopItem("bus.minibus", Currency.Cash, 1500, 0, 2, BusType.Minibus),
            new ShopItem("bus.regional", Currency.Cash, 3000, 1, 4, BusType.RegionalCoach),
            new ShopItem("bus.highway", Currency.Cash, 6500, 2, 6, BusType.HighwayCoach),
            new ShopItem("bus.party", Currency.Cash, 13000, 3, 8, BusType.PartyBus),
        });

        private readonly Dictionary<string, ShopItem> _catalogue = new Dictionary<string, ShopItem>(StringComparer.Ordinal);
        private readonly SortedSet<string> _owned = new SortedSet<string>(StringComparer.Ordinal);

        public BusType SelectedBus { get; private set; } = StarterBus;

        /// <summary>A garage selling the buses, plus any further items (cosmetics) given.</summary>
        public Garage(IEnumerable<ShopItem> more = null)
        {
            foreach (var item in Buses) _catalogue.Add(item.Id, item);
            foreach (var item in BusUpgrades.All) _catalogue.Add(item.Id, item);
            if (more != null) foreach (var item in more) _catalogue.Add(item.Id, item);
            foreach (var item in Buses) if (item.Bus == StarterBus) _owned.Add(item.Id);
        }

        public bool Owns(string id) => id != null && _owned.Contains(id);

        public bool OwnsBus(BusType bus)
        {
            foreach (var id in _owned) if (_catalogue[id].Bus == bus) return true;
            return false;
        }

        /// <summary>
        /// Ok, or why not: NotFound, Duplicate (already owned), Denied with detail "locked" or "insufficient".
        /// Nothing changes unless it returns Ok.
        /// </summary>
        public Result Buy(string id, IEconomyService economy, int stage, int rank)
        {
            if (economy == null) throw new ArgumentNullException(nameof(economy));
            if (id == null || !_catalogue.TryGetValue(id, out var item)) return Result.Fail(ErrorCode.NotFound);
            if (_owned.Contains(id)) return Result.Fail(ErrorCode.Duplicate);
            if (stage < item.MinStage || rank < item.MinRank || item.Requires != null && !_owned.Contains(item.Requires)) return Result.Fail(ErrorCode.Denied, "locked");
            var paid = economy.TrySpend(item.Currency, item.Price, "shop:" + id);
            if (paid.IsOk) _owned.Add(id);
            return paid;
        }

        /// <summary>Takes a sold bus out of the garage. The starter bus stays; upgrades stay with the company.</summary>
        public Result Remove(string id)
        {
            if (id == null || !_owned.Contains(id)) return Result.Fail(ErrorCode.NotFound);
            var item = _catalogue[id];
            if (item.Bus == null || item.Bus == StarterBus) return Result.Fail(ErrorCode.Denied, "starter");
            _owned.Remove(id);
            if (!OwnsBus(SelectedBus)) SelectedBus = StarterBus;
            return Result.Ok;
        }

        public Result Select(BusType bus)
        {
            if (!OwnsBus(bus)) return Result.Fail(ErrorCode.Denied, "not owned");
            SelectedBus = bus;
            return Result.Ok;
        }

        public string Write() => string.Join("\n", "1", ((int)SelectedBus).ToString(CultureInfo.InvariantCulture), string.Join(" ", _owned));

        /// <summary>Restores a saved garage; a damaged save or one with unknown items is refused as a whole.</summary>
        public static bool TryParse(string text, out Garage garage, IEnumerable<ShopItem> more = null)
        {
            garage = null;
            var lines = text?.Split('\n');
            if (lines == null || lines.Length != 3 || lines[0] != "1") return false;
            var result = new Garage(more);
            foreach (var id in lines[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!result._catalogue.ContainsKey(id)) return false;
                result._owned.Add(id);
            }
            if (!int.TryParse(lines[1], NumberStyles.None, CultureInfo.InvariantCulture, out int bus) || !result.Select((BusType)bus).IsOk) return false;
            garage = result;
            return true;
        }
    }
}
