using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The company career in the played game (Documentation/Production/phase2/CAREER.md): contracts that advance with finished
    /// shifts, the fleet's running costs and the depot's facilities. Host and offline only; a client sees none of it. The rules
    /// and every number are in <see cref="CompanyCareer"/> (ASSUMED, not balanced).
    /// </summary>
    public sealed partial class DemoGame
    {
        public CompanyCareer Career { get; private set; } = new CompanyCareer();
        bool _companyUnreadable;

        /// <summary>
        /// The career is part of the full game with a shop, for whoever holds the company. A save this build cannot read is
        /// never written, so nothing may be bought or signed against it.
        /// </summary>
        public bool CareerOpen => ShopOpen && DemoAllows(DemoFeature.Upgrades) && !_companyUnreadable && !_economyUnreadable && !_garageUnreadable
            && (Net == null || Net.Session == null || Net.Session.IsHost);

        /// <summary>The held contract the player chose to drive for; a shift it does not fit counts for the first one that does.</summary>
        public string CareerContract { get; private set; }
        public void DriveFor(string heldId) => CareerContract = Career.Held(heldId) != null ? heldId : null;

        RunReport _careerDue;
        LedgerKind _careerDueKind;
        bool _careerJudged;      // false: too short to count for or against a contract

        // ------------------------------------------------------------ save

        void LoadCareer()
        {
            _companyUnreadable = !CompanyCareer.TryParse(Storage.Get(CompanyCareer.SaveKey), out var career);
            Career = career ?? new CompanyCareer();
            CareerContract = null; _careerDue = null;
        }

        void AddCareerFields(Dictionary<string, string> fields)
        {
            if (!_companyUnreadable) fields[CompanyCareer.SaveKey] = Career.Write();
        }

        // ------------------------------------------------------------ what the screens ask

        /// <summary>The fixed lines that can really be chosen; contracts for other lines are not offered.</summary>
        public List<string> CareerLines() => LinesOpen
            ? TransitLines.All.Select(l => l.Id).ToList() : new List<string>();

        public List<ContractOffer> CareerBoard() => Career.Board(_companySeed, Shop, EffectiveStage, Economy.Rank, CareerLines());

        /// <summary>The worst wear of any system of this bus, 0..100.</summary>
        public float CareerWear(string itemId)
        {
            var known = DepotCatalog.AllBuses.FirstOrDefault(b => b.ItemId == itemId);
            if (known == null) return 0f;
            var books = Conditions.Of(known.Id);
            float worst = 0f;
            for (int i = 0; i < BusCondition.Systems; i++) worst = Mathf.Max(worst, books.Wear(i));
            return worst;
        }

        public int CareerDailyCost() => Career.DailyCostByBus(Shop, CareerWear);

        // ------------------------------------------------------------ what the screens do: null when done, else why not

        public string CareerAccept(string offerId) => !CareerOpen ? "" : CareerDone(Career.Accept(offerId, _companySeed, Shop, EffectiveStage, Economy.Rank, CareerLines()));

        public string CareerAbandon(string heldId)
        {
            if (!CareerOpen) return "";
            double cash = Economy.Get(Currency.Cash);
            var closed = Career.Abandon(heldId, Economy);
            if (!closed.IsOk) return CareerRefusal(closed.Detail);
            NoteCash(LedgerKind.Fine, cash);
            if (CareerContract == heldId) CareerContract = null;
            SaveCompany();
            return null;
        }

        public string CareerMothball(string itemId) => !CareerOpen ? "" : CareerDone(Career.Mothball(Shop, itemId));

        public string CareerReactivate(string itemId)
        {
            if (!CareerOpen) return "";
            double cash = Economy.Get(Currency.Cash);
            var done = Career.Reactivate(Economy, itemId);
            if (done.IsOk) NoteCash(LedgerKind.Maintenance, cash);
            return CareerDone(done);
        }

        public string CareerSell(string itemId)
        {
            if (!CareerOpen) return "";
            double cash = Economy.Get(Currency.Cash);
            var sold = Career.Sell(Economy, Shop, itemId, CareerWear(itemId));
            if (!sold.IsOk) return CareerRefusal(sold.Detail);
            NoteCash(LedgerKind.Shop, cash);
            SaveCompany();
            return null;
        }

        public string CareerUpgrade(Facility facility)
        {
            if (!CareerOpen) return "";
            double cash = Economy.Get(Currency.Cash);
            var done = Career.Upgrade(facility, Economy, Economy.Rank);
            if (done.IsOk) NoteCash(LedgerKind.Shop, cash);
            return CareerDone(done);
        }

        public string CareerDowngrade(Facility facility) => !CareerOpen ? "" : CareerDone(Career.Downgrade(facility, Shop));

        string CareerDone(Result result)
        {
            if (!result.IsOk) return CareerRefusal(result.Detail);
            SaveCompany();
            return null;
        }

        /// <summary>A refusal of the career or of a purchase under it, in words.</summary>
        public string CareerRefusal(string detail)
        {
            switch (detail)
            {
                case "locked": case "rank": return _loc.T("career.lock.rank");
                case "arrears": return _loc.T("career.lock.arrears");
                case "reliability": return _loc.T("career.refused.reliability");
                case "bus": return _loc.T("career.lock.bus");
                case "slots": return _loc.T("career.lock.slots");
                case "bays": return _loc.T("career.refused.bays");
                case "max": return _loc.T("career.refused.max");
                case "in use": return _loc.T("career.refused.in_use");
                case "in contract": return _loc.T("career.refused.contract");
                default: return _loc.T("garage.insufficient");
            }
        }

        // ------------------------------------------------------------ the workshop and the fuel store

        /// <summary>A repair price as the company's workshop charges it.</summary>
        int WorkshopPrice(int price) => price <= 0 || !CareerOpen ? price : Mathf.Max(1, Mathf.RoundToInt(price * Career.WorkshopFactor));

        /// <summary>A later bus takes the road's wear by its own scale.</summary>
        float FleetWear(BusSystem system, float before, float now)
        {
            var spec = DepotCatalog.AllBuses.FirstOrDefault(b => b.Id == _conditionBus)?.Fleet;
            return spec == null || now <= before ? now : before + spec.Wear(system, now - before);
        }

        /// <summary>Wear at the end of a shift: the workshop takes the edge off what was newly taken.</summary>
        float WorkshopWear(float before, float now) => now <= before || !CareerOpen ? now : before + (now - before) * Career.WorkshopFactor;

        float FuelPrice => CareerOpen ? Stations.FuelTable.PricePerLitre * Career.FuelFactor : Stations.FuelTable.PricePerLitre;
        int DeliveryFee => CareerOpen ? Mathf.RoundToInt(Stations.FuelTable.DeliveryFee * Career.FuelFactor) : Stations.FuelTable.DeliveryFee;

        // ------------------------------------------------------------ the finished shift

        // after the shift's awards; booked by SettleCareer once a fixed line has its service report
        void CareerRunEnded(bool completed, in ShiftStats stats, LedgerKind kind, bool judged = true)
        {
            if (!CareerOpen || Replica) return;
            _careerDueKind = kind; _careerJudged = judged;
            _careerDue = new RunReport
            {
                RunId = _shiftId, Bus = DepotCatalog.AllBuses[ShiftBus].Type, Completed = completed,
                Missed = stats.Missed, Passengers = stats.Delivered, Stars = completed ? ShiftStars : 0,
            };
        }

        void SettleCareer()
        {
            if (_careerDue == null) return;
            var run = _careerDue; _careerDue = null;
            var line = FixedLine;
            bool untimed = false;
            if (line != null)
            {
                run.LineId = line.Id;
                if (_servicePartial) untimed = true;
                else if (Service != null)
                {
                    run.Missed = Service.Missed; run.HarshBrakes = Service.HarshBrakes; run.Passengers = Service.Alighted;
                    run.OnTimeShare = Service.Stops > 0 ? (double)Service.OnTime / Service.Stops : 0;
                    run.Completed &= Service.Completed;
                }
            }
            // the events' account of the whole shift; only Career.FinishRun books it
            run.Safety = _eventSafety; run.EventMoney = _eventMoney; run.EventReputation = _eventReputation; run.IgnoredDecisions = _ignoredCalls;
            // a line shift picked up from a checkpoint was not timed: it neither counts nor misses
            run.ContractId = untimed || !_careerJudged ? null : ContractFor(run);
            var held = run.ContractId == null ? null : Career.Held(run.ContractId);
            var template = held?.Template;

            double cash = Economy.Get(Currency.Cash);
            var settled = Career.FinishRunByBus(run, Economy, Shop, CareerWear);
            if (settled.Duplicate) return;
            Economy.Rank = Ranks.For(Economy.Get(Currency.Reputation));
            NoteCash(_careerDueKind, cash);
            if (CareerContract != null && Career.Held(CareerContract) == null) CareerContract = null;

            var text = string.Join("\n", SettlementLines(settled, run, held, template));
            if (text.Length > 0) ShiftHud.Extra = ShiftHud.Extra.Length > 0 ? ShiftHud.Extra + "\n" + text : text;
            SaveCompany();
        }

        string ContractFor(RunReport run)
        {
            bool Fits(HeldContract c) => (c.Template.Line.Length == 0 || c.Template.Line == run.LineId) && c.Template.Allows(run.Bus);
            var chosen = CareerContract == null ? null : Career.Held(CareerContract);
            if (chosen != null && Fits(chosen)) return chosen.Id;
            foreach (var c in Career.Contracts) if (Fits(c)) return c.Id;
            return null;
        }

        List<string> SettlementLines(Settlement s, RunReport run, HeldContract held, ContractTemplate template)
        {
            var lines = new List<string>();
            if (s.Counted) lines.Add(string.Format(_loc.T("career.result.counted"), _loc.T(template.NameKey), held.RunsDone, template.Runs, s.ContractPay));
            if (s.Missed) lines.Add(string.Format(_loc.T("career.result.missed"), _loc.T(template.NameKey), _loc.T("career.unmet." + CompanyCareer.Unmet(template, run))));
            foreach (var closed in s.Closed)
            {
                var name = _loc.T(ContractCatalog.ById(closed.Id.Substring(0, closed.Id.IndexOf('@'))).NameKey);
                if (closed.End == ContractEnd.Completed) lines.Add(string.Format(_loc.T("career.result.done"), name, closed.Money, closed.Reputation));
                else lines.Add(string.Format(_loc.T(closed.End == ContractEnd.Expired ? "career.result.expired" : "career.result.failed"), name, -closed.Money));
            }
            if (s.EventMoney != 0) lines.Add(string.Format(_loc.T("career.result.events"), s.EventMoney));
            if (s.Upkeep > 0) lines.Add(string.Format(_loc.T("career.result.upkeep"), s.Upkeep));
            if (s.Arrears > 0) lines.Add(string.Format(_loc.T("career.arrears"), s.Arrears));
            return lines;
        }
    }
}
