using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;

namespace TerribleTransit.Meta.Tests
{
    public class CompanyCareerTests
    {
        const ulong Seed = 77;
        static readonly string[] Lines = { "x1", "s24", "n7" };
        int _run;

        static CompanyEconomy Money(double cash, int rank = 1)
        {
            var e = new CompanyEconomy();
            if (cash > 0) e.Award("start", Currency.Cash, cash);
            if (rank > 1) e.Award("start.rep", Currency.Reputation, Ranks.ReputationNeeded(rank));
            e.Rank = rank;
            return e;
        }

        static Garage Owning(params string[] buses)
        {
            var shop = new Garage(); var money = Money(1000000);
            foreach (var id in buses) Assert.IsTrue(shop.Buy(id, money, 3, 10).IsOk, id);
            return shop;
        }

        RunReport Run(string contract = null, BusType bus = BusType.CityBus, string line = "", bool completed = true) => new RunReport
        {
            RunId = "shift-" + (++_run), ContractId = contract, Bus = bus, LineId = line, Completed = completed,
            OnTimeShare = 1, Passengers = 40, Stars = 5,
        };

        static HeldContract TakeShuttle(CompanyCareer c, Garage shop)
        {
            var offer = c.Board(Seed, shop, 0, 1, Lines)[0];
            Assert.AreEqual("city_shuttle", offer.Template.Id);
            Assert.IsTrue(c.Accept(offer.Id, Seed, shop, 0, 1, Lines).IsOk);
            return c.Held(offer.Id);
        }

        [Test] public void The_Board_Is_Deterministic_And_Always_Has_Work()
        {
            var shop = new Garage(); var c = new CompanyCareer();
            var a = c.Board(Seed, shop, 0, 1, Lines); var b = c.Board(Seed, shop, 0, 1, Lines);
            CollectionAssert.AreEqual(a.Select(o => o.Id + o.PayPerRun), b.Select(o => o.Id + o.PayPerRun));
            Assert.AreEqual(3, a.Count);
            Assert.AreEqual(OfferLock.None, a[0].Lock);
        }

        [Test] public void Lines_The_Game_Cannot_Drive_Are_Never_Offered()
        {
            var shop = new Garage(); var c = new CompanyCareer();
            for (ulong seed = 0; seed < 30; seed++)
                Assert.IsTrue(c.Board(seed, shop, 3, 10, new string[0]).All(o => o.Template.Line.Length == 0), "seed " + seed);
        }

        [Test] public void Rank_Reliability_And_Fleet_Lock_Offers()
        {
            var shop = new Garage(); var c = new CompanyCareer();
            var seen = new HashSet<OfferLock>();
            for (ulong seed = 0; seed < 40; seed++)
                foreach (var o in c.Board(seed, shop, 3, 10, Lines))
                {
                    if (o.Template.Tier > ContractTier.Tier1) Assert.AreNotEqual(OfferLock.None, o.Lock, "a new company is not trusted with " + o.Template.Id);
                    seen.Add(o.Lock);
                }
            CollectionAssert.Contains(seen, OfferLock.Reliability);
            CollectionAssert.Contains(seen, OfferLock.Bus);
            Assert.IsTrue(c.Board(1, shop, 0, 1, Lines).All(o => o.Template.Tier <= ContractTier.Tier2), "only the next tier is previewed");
        }

        [Test] public void Meeting_A_Contract_Pays_Per_Run_Then_The_Bonus_And_Builds_Reliability()
        {
            var shop = new Garage(); var money = Money(0); var c = new CompanyCareer();
            var held = TakeShuttle(c, shop);
            Settlement s = null;
            for (int i = 0; i < 3; i++)
            {
                s = c.FinishRun(Run(held.Id), money, shop);
                Assert.IsTrue(s.Counted); Assert.AreEqual(held.PayPerRun, s.ContractPay);
            }
            Assert.AreEqual(ContractEnd.Completed, s.Closed.Single().End);
            Assert.AreEqual(3 * held.PayPerRun + held.CompletionBonus, money.Get(Currency.Cash));
            Assert.AreEqual(15, money.Get(Currency.Reputation));
            Assert.AreEqual(58, c.Reliability);
            Assert.AreEqual(0, c.Contracts.Count);
            Assert.IsTrue(c.Board(Seed, shop, 0, 1, Lines).All(o => o.Template.Id != "city_shuttle") || c.Day >= CompanyCareer.BoardDays);
        }

        [Test] public void Two_Misses_Lose_The_Contract_And_What_Cannot_Be_Paid_Stays_Owed()
        {
            var shop = new Garage(); var money = Money(40); var c = new CompanyCareer();
            var held = TakeShuttle(c, shop);
            Assert.IsTrue(c.FinishRun(Run(held.Id, completed: false), money, shop).Missed);
            var s = c.FinishRun(Run(held.Id, completed: false), money, shop);
            Assert.AreEqual(ContractEnd.Failed, s.Closed.Single().End);
            Assert.AreEqual(0, money.Get(Currency.Cash));
            Assert.AreEqual(150 - 40, c.Arrears);
            Assert.AreEqual(35, c.Reliability);
            Assert.AreEqual("arrears", c.Upgrade(Facility.FuelStore, Money(9999), 10).Detail);
            money.Award("later", Currency.Cash, 500);
            Assert.AreEqual(110, c.FinishRun(Run(), money, shop).ArrearsPaid);
            Assert.AreEqual(0, c.Arrears);
        }

        [Test] public void The_Deadline_Runs_Out_By_Company_Days()
        {
            var shop = new Garage(); var money = Money(1000); var c = new CompanyCareer();
            var held = TakeShuttle(c, shop);
            for (int i = 1; i < held.Template.Days; i++) Assert.AreEqual(0, c.FinishRun(Run(), money, shop).Closed.Count, "day " + i);
            Assert.AreEqual(ContractEnd.Expired, c.FinishRun(Run(), money, shop).Closed.Single().End);
            Assert.AreEqual(850, money.Get(Currency.Cash));
        }

        [Test] public void Abandoning_Costs_Half_And_Reputation_Never_Takes_A_Rank()
        {
            var shop = new Garage(); var money = Money(1000, 3); var c = new CompanyCareer();
            var held = TakeShuttle(c, shop);
            var closed = c.Abandon(held.Id, money).Value;
            Assert.AreEqual(-75, closed.Money);
            Assert.AreEqual(Ranks.ReputationNeeded(3), money.Get(Currency.Reputation));
            Assert.AreEqual(42, c.Reliability);
        }

        [Test] public void Demands_Are_Checked_One_By_One()
        {
            var t = ContractCatalog.ById("x1_flagship");
            var r = Run(line: "x1");
            Assert.IsNull(CompanyCareer.Unmet(t, r));
            r.OnTimeShare = 0.79; Assert.AreEqual("ontime", CompanyCareer.Unmet(t, r));
            r.OnTimeShare = double.NaN; Assert.AreEqual("ontime", CompanyCareer.Unmet(t, r));
            r.OnTimeShare = 1; r.Missed = 1; Assert.AreEqual("stops", CompanyCareer.Unmet(t, r));
            r.Missed = 0; r.IgnoredDecisions = 1; Assert.AreEqual("ignored", CompanyCareer.Unmet(t, r));
        }

        [Test] public void A_Run_Counts_Only_For_The_Named_Contract_With_The_Right_Line_And_Bus()
        {
            var shop = Owning("bus.minibus"); var money = Money(1000); var c = new CompanyCareer();
            var held = TakeShuttle(c, shop);
            Assert.IsFalse(c.FinishRun(Run(), money, shop).Counted);
            var run = Run(held.Id);
            Assert.IsTrue(c.FinishRun(run, money, shop).Counted);
            var again = c.FinishRun(run, money, shop);
            Assert.IsTrue(again.Duplicate);
            Assert.AreEqual(1, held.RunsDone);
            Assert.AreEqual(2, c.Day);
        }

        [Test] public void Owned_Buses_Cost_Upkeep_By_Size_And_Wear()
        {
            var shop = Owning("bus.minibus", "bus.party"); var c = new CompanyCareer();
            Assert.AreEqual(0, c.BusUpkeep(BusType.CityBus, 55), "the starter bus is always free");
            Assert.AreEqual(145, c.DailyCost(shop));
            Assert.AreEqual(145 + 40, c.DailyCost(shop, b => 20f));
            var money = Money(1000);
            Assert.AreEqual(145, c.FinishRun(Run(), money, shop).Upkeep);
            Assert.AreEqual(855, money.Get(Currency.Cash));
        }

        [Test] public void Mothballing_Saves_Upkeep_And_Selling_Gets_Money_Back()
        {
            var shop = Owning("bus.minibus"); var money = Money(1000); var c = new CompanyCareer();
            shop.Select(BusType.Minibus);
            Assert.IsTrue(c.Mothball(shop, BusType.Minibus).IsOk);
            Assert.AreEqual(BusType.CityBus, shop.SelectedBus);
            Assert.IsFalse(c.CanDrive(shop, BusType.Minibus));
            Assert.AreEqual(0, c.DailyCost(shop));
            Assert.IsTrue(c.Reactivate(money, BusType.Minibus).IsOk);
            Assert.AreEqual(1000 - 75, money.Get(Currency.Cash));
            Assert.AreEqual(600, c.Sell(money, shop, BusType.Minibus, 40).Value);
            Assert.IsFalse(shop.OwnsBus(BusType.Minibus));
            Assert.AreEqual(1525, money.Get(Currency.Cash));
            Assert.AreEqual("starter", c.Sell(money, shop, BusType.CityBus, 0).Detail);
        }

        [Test] public void A_Bus_A_Contract_Depends_On_Is_Kept()
        {
            var shop = Owning("bus.minibus"); var c = new CompanyCareer();
            string id = null;
            for (ulong seed = 0; id == null; seed++)
            {
                var o = c.Board(seed, shop, 0, 1, Lines).Find(x => x.Template.Id == "city_club");
                if (o != null) { Assert.IsTrue(c.Accept(o.Id, seed, shop, 0, 1, Lines).IsOk); id = o.Id; }
            }
            Assert.AreEqual("in contract", c.Sell(Money(0), shop, BusType.Minibus, 0).Detail);
            Assert.AreEqual("in contract", c.Mothball(shop, BusType.Minibus).Detail);
        }

        [Test] public void Bays_Limit_Buying_But_Keep_What_Is_Owned()
        {
            var c = new CompanyCareer(); var money = Money(100000, 10);
            var shop = Owning("bus.minibus", "bus.regional", "bus.highway");
            Assert.AreEqual(4, CompanyCareer.OwnedBuses(shop), "an old company keeps everything");
            Assert.AreEqual("bays", c.Buy("bus.party", money, shop, 3, 10).Detail);
            Assert.IsTrue(c.Buy("up.tyres.1", money, shop, 3, 10).IsOk, "upgrades need no bay");
            for (int i = 0; i < 3; i++) Assert.IsTrue(c.Upgrade(Facility.Bays, money, 10).IsOk);
            Assert.IsTrue(c.Buy("bus.party", money, shop, 3, 10).IsOk);
            Assert.AreEqual("in use", c.Downgrade(Facility.Bays, shop).Detail);
        }

        [Test] public void Facilities_Trade_Money_For_Capability()
        {
            var shop = Owning("bus.party"); var money = Money(10000, 3); var c = new CompanyCareer();
            Assert.AreEqual("locked", c.Upgrade(Facility.Workshop, Money(10000), 0).Detail);
            Assert.IsTrue(c.Upgrade(Facility.Workshop, money, 3).IsOk);
            Assert.AreEqual(10000 - 700, money.Get(Currency.Cash));
            Assert.AreEqual(102 + 15, c.DailyCost(shop), "cheaper bus, dearer depot");
            Assert.IsTrue(c.Upgrade(Facility.Dispatch, money, 3).IsOk);
            Assert.AreEqual(2, c.ContractSlots);
            Assert.AreEqual(4, c.Board(Seed, shop, 0, 3, Lines).Count);
            Assert.IsTrue(c.Downgrade(Facility.Workshop, shop).IsOk);
            Assert.AreEqual(1f, c.WorkshopFactor);
        }

        [Test] public void The_Events_Ledger_Is_Booked_Once()
        {
            var shop = new Garage(); var money = Money(100, 2); var c = new CompanyCareer();
            var run = Run(); run.EventMoney = -250; run.EventReputation = -99;
            var s = c.FinishRun(run, money, shop);
            Assert.AreEqual(-100, s.EventMoney);
            Assert.AreEqual(0, s.EventReputation, "rank 2 is not lost");
            var good = Run(); good.EventMoney = 30; good.EventReputation = 4;
            c.FinishRun(good, money, shop); c.FinishRun(good, money, shop);
            Assert.AreEqual(30, money.Get(Currency.Cash));
            Assert.AreEqual(Ranks.ReputationNeeded(2) + 4, money.Get(Currency.Reputation));
        }

        [Test] public void The_Field_Round_Trips_And_Damage_Is_Refused()
        {
            var shop = Owning("bus.minibus"); var money = Money(5000, 5); var c = new CompanyCareer();
            c.Upgrade(Facility.Dispatch, money, 5); c.Mothball(shop, BusType.Minibus);
            var held = TakeShuttle(c, shop);
            c.FinishRun(Run(held.Id), money, shop);
            var text = c.Write();
            Assert.IsTrue(CompanyCareer.TryParse(text, out var back), text);
            Assert.AreEqual(text, back.Write());
            Assert.AreEqual(1, back.Held(held.Id).RunsDone);
            Assert.IsTrue(back.IsMothballed(BusType.Minibus));
            Assert.IsTrue(back.FinishRun(new RunReport { RunId = "shift-" + _run }, money, shop).Duplicate);
            foreach (var bad in new[] { "2|0|50|0|0||0|0|||", "1|0|101|0|0||0|0|||", "1|0|50|0|9||0|0|||", "1|-1|50|0|0||0|0|||", "1|0|50|0|0||0|0|||nope:0:1:0:0:1:1:1", "x" })
                Assert.IsFalse(CompanyCareer.TryParse(bad, out _), bad);
        }
    }
}
