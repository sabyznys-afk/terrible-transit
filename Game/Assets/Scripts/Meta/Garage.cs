using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        public ShopItem(string id, Currency currency, double price, int minStage, int minRank, BusType? bus = null, string requires = null, int code = -1)
        {
            if (string.IsNullOrEmpty(id) || id.IndexOf(' ') >= 0 || id.IndexOf('\n') >= 0) throw new ArgumentException("Bad item id.", nameof(id));
            if (currency == Currency.Reputation) throw new ArgumentException("Reputation is not spent.", nameof(currency));
            if (!(price >= 0) || double.IsInfinity(price)) throw new ArgumentOutOfRangeException(nameof(price));
            Id = id; Currency = currency; Price = price; MinStage = minStage; MinRank = minRank; Bus = bus; Requires = requires;
            Code = !bus.HasValue ? -1 : code >= 0 ? code : (int)bus.Value;
        }

        /// <summary>
        /// A bus's stable number, -1 for anything else. It goes into the saves and over the wire: the five first buses keep their
        /// <see cref="BusType"/> value; a later bus has no enum value of its own (the contracts are frozen) and gets one from 100 up.
        /// </summary>
        public readonly int Code;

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

        /// <summary>
        /// The buses added beside them. <see cref="ShopItem.Bus"/> is only what the frozen contracts see; the item id and code
        /// are what tell them apart. Kept out of <see cref="Buses"/>: the campaign's price ladder was balanced without them
        /// (their prices are ASSUMED, Documentation/Production/phase2/FLEET.md).
        /// </summary>
        public static readonly IReadOnlyList<ShopItem> FleetBuses = Array.AsReadOnly(new[]
        {
            new ShopItem("bus.hopper", Currency.Cash, 2200, 0, 3, BusType.Minibus, code: 100),
            new ShopItem("bus.heritage", Currency.Cash, 900, 0, 2, BusType.CityBus, code: 101),
            new ShopItem("bus.articulated", Currency.Cash, 9500, 2, 7, BusType.CityBus, code: 102),
        });

        /// <summary>Every bus the shop sells.</summary>
        public static readonly IReadOnlyList<ShopItem> AllBuses = Array.AsReadOnly(Buses.Concat(FleetBuses).ToArray());

        public const string StarterId = "bus.city";

        public static ShopItem BusById(string id) => AllBuses.FirstOrDefault(i => i.Id == id);
        public static ShopItem BusByCode(int code) => AllBuses.FirstOrDefault(i => i.Code == code);

        private readonly Dictionary<string, ShopItem> _catalogue = new Dictionary<string, ShopItem>(StringComparer.Ordinal);
        private readonly SortedSet<string> _owned = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The item id of the chosen bus.</summary>
        public string SelectedId { get; private set; } = StarterId;
        /// <summary>The chosen bus as the contracts see it.</summary>
        public BusType SelectedBus => _catalogue[SelectedId].Bus.Value;

        /// <summary>A garage selling the buses, plus any further items (cosmetics) given.</summary>
        public Garage(IEnumerable<ShopItem> more = null)
        {
            foreach (var item in AllBuses) _catalogue.Add(item.Id, item);
            foreach (var item in BusUpgrades.All) _catalogue.Add(item.Id, item);
            if (more != null) foreach (var item in more) _catalogue.Add(item.Id, item);
            _owned.Add(StarterId);
        }

        public bool Owns(string id) => id != null && _owned.Contains(id);

        /// <summary>The first bus of this type is owned; a later bus that shares the type is another bus.</summary>
        public bool OwnsBus(BusType bus)
        {
            foreach (var id in _owned) if (_catalogue[id].Code == (int)bus) return true;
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
            if (item.Bus == null || id == StarterId) return Result.Fail(ErrorCode.Denied, "starter");
            _owned.Remove(id);
            if (SelectedId == id) SelectedId = StarterId;
            return Result.Ok;
        }

        public Result Select(BusType bus) => Select(BusByCode((int)bus)?.Id);

        /// <summary>Choose an owned bus by its item id.</summary>
        public Result Select(string id)
        {
            if (id == null || !_owned.Contains(id) || !_catalogue[id].Bus.HasValue) return Result.Fail(ErrorCode.Denied, "not owned");
            SelectedId = id;
            return Result.Ok;
        }

        // the chosen bus is written as its number, as every save before the fleet did
        public string Write() => string.Join("\n", "1", _catalogue[SelectedId].Code.ToString(CultureInfo.InvariantCulture), string.Join(" ", _owned));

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
            if (!int.TryParse(lines[1], NumberStyles.None, CultureInfo.InvariantCulture, out int bus) || !result.Select(BusByCode(bus)?.Id).IsOk) return false;
            garage = result;
            return true;
        }
    }
}
