using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;

namespace TerribleTransit.Meta
{
    /// <summary>Why an offer cannot be taken now.</summary>
    public enum OfferLock { None, Rank, Reliability, Bus, Slots, Arrears }

    public enum ContractEnd { Completed, Failed, Expired, Abandoned }

    public sealed class ContractOffer
    {
        public string Id;
        public ContractTemplate Template;
        public int PayPerRun, CompletionBonus, Penalty;
        public OfferLock Lock;
    }

    /// <summary>A contract the company holds. Pay and penalty are fixed when it is taken.</summary>
    public sealed class HeldContract
    {
        public ContractTemplate Template;
        public int Serial, DeadlineDay, RunsDone, Misses, PayPerRun, CompletionBonus, Penalty;
        public string Id => Template.Id + "@" + Serial.ToString(CultureInfo.InvariantCulture);
    }

    public struct ContractClosed
    {
        public string Id;
        public ContractEnd End;
        /// <summary>The bonus paid, or minus the penalty (part of which may have gone to arrears).</summary>
        public int Money;
        public int Reputation;
    }

    /// <summary>What the game knows about one finished (or failed) shift. Fill what applies.</summary>
    public sealed class RunReport
    {
        /// <summary>Unique per shift; a repeat is ignored. No '|', ',' or line breaks.</summary>
        public string RunId;
        /// <summary>The held contract this run was driven for, or null.</summary>
        public string ContractId;
        /// <summary>"x1", "s24", "n7", or "" for any other route.</summary>
        public string LineId = "";
        public BusType Bus = BusType.CityBus;
        public bool Completed;
        public int Missed, HarshBrakes, Passengers, IgnoredDecisions, Safety, Stars;
        /// <summary>0..1.</summary>
        public double OnTimeShare;
        /// <summary>The events' ledger of the shift (ShiftLedger.Money and Reputation); nothing else books it.</summary>
        public int EventMoney, EventReputation;
    }

    public sealed class Settlement
    {
        public bool Duplicate;
        /// <summary>The run counted toward its contract.</summary>
        public bool Counted;
        /// <summary>The run was for a contract and did not meet its demands.</summary>
        public bool Missed;
        public int ContractPay, Upkeep, ArrearsPaid, Arrears, EventMoney, EventReputation;
        public readonly List<ContractClosed> Closed = new List<ContractClosed>();
    }

    /// <summary>
    /// The company's career: depot facilities, fleet running costs, contracts and how reliable clients think the company is.
    /// Held by the host next to <see cref="CompanyEconomy"/> (the only wallet) and <see cref="Garage"/> (what is owned), and
    /// kept in the company save under <see cref="SaveKey"/>. A company day is one finished shift. All numbers are ASSUMED.
    /// </summary>
    public sealed class CompanyCareer
    {
        public const string SaveKey = "career";

        public const int StartReliability = 50, MostReliability = 100;
        public const int BoardDays = 3;
        /// <summary>Runs that miss the demands before a contract is lost.</summary>
        public const int MissesToFail = 2;
        const int MostArrears = 1000000, RememberedRuns = 8, MostContracts = 8, MostTaken = 32;
        static readonly int Facilities = Enum.GetValues(typeof(Facility)).Length;

        public static int MinReliability(ContractTier tier) => tier == ContractTier.Tier1 ? 0 : tier == ContractTier.Tier2 ? 55 : 70;
        static int ReliabilityGain(ContractTier tier) => tier == ContractTier.Tier1 ? 8 : tier == ContractTier.Tier2 ? 10 : 12;
        public const int ReliabilityLostFailing = 15, ReliabilityLostAbandoning = 8;
        public static int ReputationAtStake(ContractTier tier) => tier == ContractTier.Tier1 ? 15 : tier == ContractTier.Tier2 ? 25 : 40;

        public int Day { get; private set; }
        public int Reliability { get; private set; } = StartReliability;
        /// <summary>Bills not yet paid. While any are open nothing is bought and only tier 1 contracts are taken.</summary>
        public int Arrears { get; private set; }

        readonly int[] _levels = new int[Facilities];
        readonly SortedSet<int> _mothballed = new SortedSet<int>();
        readonly List<HeldContract> _held = new List<HeldContract>();
        readonly List<string> _runs = new List<string>(), _taken = new List<string>();
        int _takenSerial, _sales;

        public IReadOnlyList<HeldContract> Contracts => _held;
        public HeldContract Held(string id) => _held.Find(c => c.Id == id);
        int BoardSerial => Day / BoardDays;

        // ------------------------------------------------------------ depot

        public int Level(Facility f) => _levels[(int)f];
        public int BusLimit => DepotFacilities.Buses(Level(Facility.Bays));
        /// <summary>Multiplies wear taken and repair prices.</summary>
        public float WorkshopFactor => DepotFacilities.WorkshopFactor(Level(Facility.Workshop));
        /// <summary>Multiplies the price of fuel and of a roadside delivery.</summary>
        public float FuelFactor => DepotFacilities.FuelFactor(Level(Facility.FuelStore));
        public int ContractSlots => DepotFacilities.ContractSlots(Level(Facility.Dispatch));

        /// <summary>Ok, or Denied "max", "locked", "arrears" or "insufficient". Nothing changes unless Ok.</summary>
        public Result Upgrade(Facility f, IEconomyService economy, int rank)
        {
            if (economy == null) throw new ArgumentNullException(nameof(economy));
            int next = Level(f) + 1;
            if (next > DepotFacilities.MaxLevel) return Result.Fail(ErrorCode.Denied, "max");
            if (rank < DepotFacilities.MinRank(next)) return Result.Fail(ErrorCode.Denied, "locked");
            if (Arrears > 0) return Result.Fail(ErrorCode.Denied, "arrears");
            var paid = economy.TrySpend(Currency.Cash, DepotFacilities.Price(f, next), "depot:" + f);
            if (paid.IsOk) _levels[(int)f] = next;
            return paid;
        }

        /// <summary>Gives up a level to save its running cost. Nothing is refunded. Bays in use cannot be given up.</summary>
        public Result Downgrade(Facility f, Garage shop)
        {
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            if (Level(f) == 0) return Result.Fail(ErrorCode.InvalidState, "none");
            if (f == Facility.Bays && OwnedBuses(shop) > DepotFacilities.Buses(Level(f) - 1)) return Result.Fail(ErrorCode.Denied, "in use");
            _levels[(int)f]--;
            return Result.Ok;
        }

        // ------------------------------------------------------------ fleet

        public static int OwnedBuses(Garage shop) => Garage.AllBuses.Count(i => shop.Owns(i.Id));

        // A bus is its shop item. The BusType forms below mean the first bus of the type.
        static ShopItem Of(BusType bus) => Garage.BusByCode((int)bus);

        public bool IsMothballed(BusType bus) => _mothballed.Contains((int)bus);
        public bool IsMothballed(string busId) => Garage.BusById(busId) is ShopItem i && _mothballed.Contains(i.Code);
        public bool CanDrive(Garage shop, BusType bus) => shop.OwnsBus(bus) && !IsMothballed(bus);
        public bool CanDrive(Garage shop, string busId) => Garage.BusById(busId) != null && shop.Owns(busId) && !IsMothballed(busId);

        /// <summary>A company may keep more buses than it has bays for (an old save), but buys no more.</summary>
        public Result CanBuyBus(Garage shop)
        {
            if (OwnedBuses(shop) >= BusLimit) return Result.Fail(ErrorCode.Denied, "bays");
            return Arrears > 0 ? Result.Fail(ErrorCode.Denied, "arrears") : Result.Ok;
        }

        /// <summary><see cref="Garage.Buy"/> with the depot's limits: use it for every garage purchase.</summary>
        public Result Buy(string itemId, IEconomyService economy, Garage shop, int stage, int rank)
        {
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            if (!shop.Owns(itemId) && Garage.BusById(itemId) != null)
            {
                var room = CanBuyBus(shop);
                if (!room.IsOk) return room;
            }
            else if (Arrears > 0) return Result.Fail(ErrorCode.Denied, "arrears");
            return shop.Buy(itemId, economy, stage, rank);
        }

        /// <summary>One day's upkeep of one bus; wear is its worst system, 0..100.</summary>
        public int BusUpkeep(BusType bus, float wear) => BusUpkeep(Of(bus), wear);
        public int BusUpkeep(ShopItem bus, float wear)
        {
            int basic = FleetCosts.BaseUpkeep(bus);
            if (basic == 0 || _mothballed.Contains(bus.Code)) return 0;
            double worn = float.IsNaN(wear) ? 0 : Math.Max(0f, Math.Min(100f, wear));
            return (int)Math.Round((basic + worn * FleetCosts.UpkeepPerWear) * WorkshopFactor);
        }

        /// <summary>What the next company day will cost: the buses kept in service and the facilities.</summary>
        public int DailyCost(Garage shop, Func<BusType, float> wearOf = null) => CostOfDay(shop, ByType(wearOf));
        /// <summary>The same with the wear asked bus by bus (the shop item id).</summary>
        public int DailyCostByBus(Garage shop, Func<string, float> wearOf) => CostOfDay(shop, i => wearOf(i.Id));

        static Func<ShopItem, float> ByType(Func<BusType, float> wearOf) => i => wearOf == null ? 0f : wearOf(i.Bus.Value);

        int CostOfDay(Garage shop, Func<ShopItem, float> wearOf)
        {
            int cost = 0;
            foreach (var item in Garage.AllBuses)
                if (shop.Owns(item.Id)) cost += BusUpkeep(item, wearOf(item));
            for (int f = 0; f < Facilities; f++) cost += DepotFacilities.DailyCost((Facility)f, _levels[f]);
            return cost;
        }

        // a held contract must keep at least one bus that can drive it
        bool Needed(Garage shop, ShopItem bus) => _held.Any(c => c.Template.Allows(bus.Bus.Value) &&
            !Garage.AllBuses.Any(i => i != bus && c.Template.Allows(i.Bus.Value) && CanDrive(shop, i.Id)));

        Result CanRetire(Garage shop, ShopItem bus)
        {
            if (bus == null) return Result.Fail(ErrorCode.NotFound);
            if (bus.Id == Garage.StarterId) return Result.Fail(ErrorCode.Denied, "starter");
            if (!shop.Owns(bus.Id)) return Result.Fail(ErrorCode.Denied, "not owned");
            return Needed(shop, bus) ? Result.Fail(ErrorCode.Denied, "in contract") : Result.Ok;
        }

        /// <summary>Parks a bus: no upkeep and no driving until it is brought back. It still takes a bay.</summary>
        public Result Mothball(Garage shop, BusType bus) => Mothball(shop, Of(bus));
        public Result Mothball(Garage shop, string busId) => Mothball(shop, Garage.BusById(busId));
        Result Mothball(Garage shop, ShopItem bus)
        {
            if (bus != null && _mothballed.Contains(bus.Code)) return Result.Fail(ErrorCode.Duplicate);
            var ok = CanRetire(shop, bus);
            if (!ok.IsOk) return ok;
            _mothballed.Add(bus.Code);
            if (shop.SelectedId == bus.Id) shop.Select(Garage.StarterId);
            return Result.Ok;
        }

        public int ReactivationCost(BusType bus) => FleetCosts.BaseUpkeep(bus) * FleetCosts.ReactivationDays;
        public int ReactivationCost(string busId) => Garage.BusById(busId) is ShopItem i ? FleetCosts.BaseUpkeep(i) * FleetCosts.ReactivationDays : 0;

        public Result Reactivate(IEconomyService economy, BusType bus) => Reactivate(economy, Of(bus));
        public Result Reactivate(IEconomyService economy, string busId) => Reactivate(economy, Garage.BusById(busId));
        Result Reactivate(IEconomyService economy, ShopItem bus)
        {
            if (bus == null || !_mothballed.Contains(bus.Code)) return Result.Fail(ErrorCode.InvalidState, "in service");
            var paid = economy.TrySpend(Currency.Cash, FleetCosts.BaseUpkeep(bus) * FleetCosts.ReactivationDays, "fleet:reactivate");
            if (paid.IsOk) _mothballed.Remove(bus.Code);
            return paid;
        }

        public static int ResaleValue(BusType bus, float wear) => ResaleValue(Of(bus), wear);
        public static int ResaleValue(ShopItem item, float wear)
        {
            double worn = float.IsNaN(wear) ? 0 : Math.Max(0f, Math.Min(100f, wear));
            return item == null ? 0 : (int)Math.Round(item.Price * FleetCosts.ResaleShare * (1 - worn / 200.0));
        }

        /// <summary>Sells a bus for <see cref="ResaleValue(ShopItem, float)"/>; open bills are paid out of it first. The value is the money got.</summary>
        public Result<int> Sell(CompanyEconomy economy, Garage shop, BusType bus, float wear) => Sell(economy, shop, Of(bus), wear);
        public Result<int> Sell(CompanyEconomy economy, Garage shop, string busId, float wear) => Sell(economy, shop, Garage.BusById(busId), wear);
        Result<int> Sell(CompanyEconomy economy, Garage shop, ShopItem bus, float wear)
        {
            var ok = CanRetire(shop, bus);
            if (!ok.IsOk) return Result<int>.Fail(ok.Code, ok.Detail);
            int value = ResaleValue(bus, wear);
            var removed = shop.Remove(bus.Id);
            if (!removed.IsOk) return Result<int>.Fail(removed.Code, removed.Detail);
            _mothballed.Remove(bus.Code);
            _sales++;
            economy.Award("sell:" + _sales.ToString(CultureInfo.InvariantCulture) + ":" + bus.Code.ToString(CultureInfo.InvariantCulture), Currency.Cash, value);
            PayArrears(economy);
            return Result<int>.Ok(value);
        }

        // ------------------------------------------------------------ contracts

        /// <summary>
        /// The board: the same company, day, stage and rank always give the same offers; it changes every
        /// <see cref="BoardDays"/> days. <paramref name="lines"/> are the fixed lines the game can really drive; contracts for
        /// other lines are never offered.
        /// </summary>
        public List<ContractOffer> Board(ulong companySeed, Garage shop, int stage, int rank, ICollection<string> lines)
        {
            int serial = BoardSerial;
            var open = ContractTier.Tier1;
            for (var t = ContractTier.Tier2; t <= ContractTier.Endgame; t++) if (ContractTiers.IsOpen(t, stage, rank)) open = t;
            // one tier above what is open is shown, locked, as something to work towards
            var eligible = ContractCatalog.All.Where(t => (t.Line.Length == 0 || lines != null && lines.Contains(t.Line)) && t.Tier <= open + 1).ToList();
            var picked = new List<ContractTemplate> { eligible[0] };
            picked.AddRange(eligible.Skip(1).OrderBy(t => Roll(companySeed, serial, "pick." + t.Id))
                .Take(DepotFacilities.Offers(Level(Facility.Dispatch)) - 1));

            var offers = new List<ContractOffer>();
            double trust = 0.85 + Reliability * 0.003;
            foreach (var t in picked)
            {
                string id = t.Id + "@" + serial.ToString(CultureInfo.InvariantCulture);
                if (_takenSerial == serial && _taken.Contains(t.Id) || _held.Any(c => c.Template == t)) continue;
                double factor = trust * (0.9 + 0.2 * Roll(companySeed, serial, "pay." + t.Id));
                offers.Add(new ContractOffer
                {
                    Id = id, Template = t, Penalty = t.Penalty, Lock = LockOf(t, shop, stage, rank),
                    PayPerRun = Tens(t.PayPerRun * factor), CompletionBonus = Tens(t.CompletionBonus * factor),
                });
            }
            return offers;
        }

        static float Roll(ulong seed, int serial, string what) => DeterministicRng.FromShiftSeed(unchecked((int)(seed ^ (seed >> 32))), "career." + serial.ToString(CultureInfo.InvariantCulture) + "." + what).NextFloat();
        static int Tens(double v) => (int)Math.Round(v / 10) * 10;

        OfferLock LockOf(ContractTemplate t, Garage shop, int stage, int rank)
        {
            if (!ContractTiers.IsOpen(t.Tier, stage, rank)) return OfferLock.Rank;
            if (Reliability < MinReliability(t.Tier)) return OfferLock.Reliability;
            if (!Garage.AllBuses.Any(i => t.Allows(i.Bus.Value) && CanDrive(shop, i.Id))) return OfferLock.Bus;
            if (_held.Count >= ContractSlots) return OfferLock.Slots;
            return Arrears > 0 && t.Tier > ContractTier.Tier1 ? OfferLock.Arrears : OfferLock.None;
        }

        public Result Accept(string offerId, ulong companySeed, Garage shop, int stage, int rank, ICollection<string> lines)
        {
            if (Held(offerId) != null) return Result.Fail(ErrorCode.Duplicate);
            var o = Board(companySeed, shop, stage, rank, lines).Find(x => x.Id == offerId);
            if (o == null) return Result.Fail(ErrorCode.NotFound);
            if (o.Lock != OfferLock.None) return Result.Fail(ErrorCode.Denied, o.Lock.ToString().ToLowerInvariant());
            if (_held.Count >= MostContracts) return Result.Fail(ErrorCode.Denied, "slots");
            if (_takenSerial != BoardSerial) { _takenSerial = BoardSerial; _taken.Clear(); }
            _taken.Add(o.Template.Id);
            _held.Add(new HeldContract
            {
                Template = o.Template, Serial = BoardSerial, DeadlineDay = Day + o.Template.Days,
                PayPerRun = o.PayPerRun, CompletionBonus = o.CompletionBonus, Penalty = o.Penalty,
            });
            return Result.Ok;
        }

        /// <summary>Gives a contract up: half the penalty and less damage to the company's name than failing it.</summary>
        public Result<ContractClosed> Abandon(string id, CompanyEconomy economy)
        {
            var c = Held(id);
            if (c == null) return Result<ContractClosed>.Fail(ErrorCode.NotFound);
            return Result<ContractClosed>.Ok(Lose(c, economy, ContractEnd.Abandoned, c.Penalty / 2, ReliabilityLostAbandoning));
        }

        /// <summary>Whether this run would count: null, or the first demand it fails ("completed", "stops", "ontime", ...).</summary>
        public static string Unmet(ContractTemplate t, RunReport r)
        {
            if (!r.Completed) return "completed";
            if (r.Missed > t.MaxMissed) return "stops";
            if (!(r.OnTimeShare >= t.MinOnTime)) return "ontime";
            if (t.MaxHarshBrakes >= 0 && r.HarshBrakes > t.MaxHarshBrakes) return "braking";
            if (t.MaxIgnored >= 0 && r.IgnoredDecisions > t.MaxIgnored) return "ignored";
            if (r.Passengers < t.MinPassengers) return "passengers";
            if (r.Stars < t.MinStars) return "stars";
            return r.Safety < t.MinSafety ? "safety" : null;
        }

        /// <summary>
        /// Books one finished shift: the events' ledger, the contract it was driven for, then a company day passes (upkeep,
        /// open bills, deadlines). Call once per shift, after the fare and reputation were awarded; then set
        /// <c>economy.Rank = Ranks.For(economy.Get(Currency.Reputation))</c> and save.
        /// </summary>
        public Settlement FinishRun(RunReport run, CompanyEconomy economy, Garage shop, Func<BusType, float> wearOf = null) =>
            Finish(run, economy, shop, ByType(wearOf));

        /// <summary><see cref="FinishRun"/> with the wear asked bus by bus (the shop item id).</summary>
        public Settlement FinishRunByBus(RunReport run, CompanyEconomy economy, Garage shop, Func<string, float> wearOf) =>
            Finish(run, economy, shop, i => wearOf(i.Id));

        Settlement Finish(RunReport run, CompanyEconomy economy, Garage shop, Func<ShopItem, float> wearOf)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (economy == null) throw new ArgumentNullException(nameof(economy));
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            if (!ValidRunId(run.RunId)) throw new ArgumentException("Bad run id.", nameof(run));
            var s = new Settlement { Arrears = Arrears };
            if (_runs.Contains(run.RunId)) { s.Duplicate = true; return s; }
            _runs.Add(run.RunId);
            while (_runs.Count > RememberedRuns) _runs.RemoveAt(0);

            if (run.EventMoney > 0 && economy.Award("events:" + run.RunId, Currency.Cash, run.EventMoney).Value) s.EventMoney = run.EventMoney;
            else if (run.EventMoney < 0) s.EventMoney = -Take(economy, -(long)run.EventMoney);
            if (run.EventReputation > 0 && economy.Award("events.rep:" + run.RunId, Currency.Reputation, run.EventReputation).Value) s.EventReputation = run.EventReputation;
            else if (run.EventReputation < 0) s.EventReputation = -LoseReputation(economy, -(long)run.EventReputation);

            var c = run.ContractId == null ? null : Held(run.ContractId);
            if (c != null && (c.Template.Line.Length == 0 || c.Template.Line == run.LineId) && c.Template.Allows(run.Bus))
            {
                if (Unmet(c.Template, run) == null)
                {
                    s.Counted = true;
                    c.RunsDone++;
                    if (economy.Award("contract:" + c.Id + ":" + c.RunsDone + ":" + run.RunId, Currency.Cash, c.PayPerRun).Value) s.ContractPay = c.PayPerRun;
                    if (c.RunsDone >= c.Template.Runs) s.Closed.Add(Complete(c, economy, run.RunId));
                }
                else
                {
                    s.Missed = true;
                    if (++c.Misses >= MissesToFail) s.Closed.Add(Lose(c, economy, ContractEnd.Failed, c.Penalty, ReliabilityLostFailing));
                }
            }

            Day++;
            s.Upkeep = CostOfDay(shop, wearOf);
            Arrears = (int)Math.Min(MostArrears, (long)Arrears + s.Upkeep);
            s.ArrearsPaid = PayArrears(economy);
            foreach (var late in _held.Where(x => Day >= x.DeadlineDay).ToList())
                s.Closed.Add(Lose(late, economy, ContractEnd.Expired, late.Penalty, ReliabilityLostFailing));
            s.Arrears = Arrears;
            return s;
        }

        ContractClosed Complete(HeldContract c, CompanyEconomy economy, string runId)
        {
            _held.Remove(c);
            Reliability = Math.Min(MostReliability, Reliability + ReliabilityGain(c.Template.Tier));
            int rep = ReputationAtStake(c.Template.Tier);
            economy.Award("contract:" + c.Id + ":done:" + runId, Currency.Cash, c.CompletionBonus);
            economy.Award("contract.rep:" + c.Id + ":" + runId, Currency.Reputation, rep);
            return new ContractClosed { Id = c.Id, End = ContractEnd.Completed, Money = c.CompletionBonus, Reputation = rep };
        }

        ContractClosed Lose(HeldContract c, CompanyEconomy economy, ContractEnd end, int penalty, int reliability)
        {
            _held.Remove(c);
            Reliability = Math.Max(0, Reliability - reliability);
            // what the wallet cannot pay now stays open as a bill
            int paid = Take(economy, penalty);
            Arrears = (int)Math.Min(MostArrears, (long)Arrears + penalty - paid);
            int rep = LoseReputation(economy, ReputationAtStake(c.Template.Tier));
            return new ContractClosed { Id = c.Id, End = end, Money = -penalty, Reputation = -rep };
        }

        static int Take(CompanyEconomy economy, long wanted)
        {
            int amount = (int)Math.Max(0, Math.Min(wanted, Math.Floor(economy.Get(Currency.Cash))));
            return amount > 0 && economy.TrySpend(Currency.Cash, amount, "career").IsOk ? amount : 0;
        }

        // the standing rule of the night incidents: standing is lost, a rank already reached is not
        static int LoseReputation(CompanyEconomy economy, long wanted)
        {
            double spare = economy.Get(Currency.Reputation) - Ranks.ReputationNeeded(economy.Rank);
            int amount = (int)Math.Max(0, Math.Min(wanted, Math.Floor(spare)));
            return amount > 0 && economy.TrySpend(Currency.Reputation, amount, "career").IsOk ? amount : 0;
        }

        int PayArrears(CompanyEconomy economy)
        {
            int paid = Take(economy, Arrears);
            Arrears -= paid;
            return paid;
        }

        // ------------------------------------------------------------ save

        static bool ValidRunId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 128 && id.IndexOfAny(new[] { '|', ',', '\n', '\r' }) < 0;

        static string N(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>One line, for the save field <see cref="SaveKey"/>.</summary>
        public string Write() => string.Join("|", "1", N(Day), N(Reliability), N(Arrears),
            string.Join(",", _levels.Select(N)), string.Join(",", _mothballed.Select(N)), N(_sales),
            N(_takenSerial), string.Join(",", _taken), string.Join(",", _runs),
            string.Join(";", _held.Select(c => string.Join(":", c.Template.Id, N(c.Serial), N(c.DeadlineDay), N(c.RunsDone), N(c.Misses), N(c.PayPerRun), N(c.CompletionBonus), N(c.Penalty)))));

        /// <summary>
        /// A save without the field (null or empty: every save made before the career) gives a new career. A damaged field
        /// is refused as a whole; the game then leaves it in the file as it is.
        /// </summary>
        public static bool TryParse(string text, out CompanyCareer career)
        {
            career = null;
            if (string.IsNullOrEmpty(text)) { career = new CompanyCareer(); return true; }
            var p = text.Split('|');
            if (p.Length != 11 || p[0] != "1") return false;
            var r = new CompanyCareer();
            if (!Number(p[1], int.MaxValue / 2, out int day) || !Number(p[2], MostReliability, out int reliability) || !Number(p[3], MostArrears, out int arrears)) return false;
            r.Day = day; r.Reliability = reliability; r.Arrears = arrears;
            var levels = p[4].Split(',');
            if (levels.Length > Facilities) return false;       // fewer: a facility added later starts at level 0
            for (int i = 0; i < levels.Length; i++) if (!Number(levels[i], DepotFacilities.MaxLevel, out r._levels[i])) return false;
            foreach (var item in List(p[5], ','))
            {
                if (!Number(item, 999, out int bus) || Garage.BusByCode(bus) == null) return false;
                r._mothballed.Add(bus);
            }
            if (!Number(p[6], int.MaxValue / 2, out r._sales) || !Number(p[7], int.MaxValue / 2, out r._takenSerial)) return false;
            r._taken.AddRange(List(p[8], ','));
            r._runs.AddRange(List(p[9], ','));
            if (r._taken.Count > MostTaken || r._runs.Count > RememberedRuns) return false;
            foreach (var item in List(p[10], ';'))
            {
                var f = item.Split(':');
                var t = f.Length == 8 ? ContractCatalog.ById(f[0]) : null;
                if (t == null || r._held.Count >= MostContracts) return false;
                var n = new int[7];
                for (int i = 0; i < n.Length; i++) if (!Number(f[i + 1], int.MaxValue / 2, out n[i])) return false;
                var c = new HeldContract { Template = t, Serial = n[0], DeadlineDay = n[1], RunsDone = n[2], Misses = n[3], PayPerRun = n[4], CompletionBonus = n[5], Penalty = n[6] };
                if (r.Held(c.Id) != null) return false;
                r._held.Add(c);
            }
            career = r;
            return true;
        }

        static string[] List(string s, char by) => s.Split(new[] { by }, StringSplitOptions.RemoveEmptyEntries);
        static bool Number(string s, int most, out int value) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= most;
    }
}
