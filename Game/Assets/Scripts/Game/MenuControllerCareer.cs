using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;
using TerribleTransit.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The company's pages, reached from the garage: contracts (held and on offer), the fleet and the depot's buildings.
    /// Every row is an ordinary menu row; what it means and costs is said beside the list.
    /// </summary>
    public sealed partial class MenuController
    {
        /// <summary>The row that waits for a second press before it does something that cannot be undone.</summary>
        string _armed;

        void ShapeCompany()
        {
            var company = new List<MenuFlow.Item>();
            var fleet = new List<MenuFlow.Item>();
            var facilities = new List<MenuFlow.Item>();
            if (_game.CareerOpen)
            {
                var career = _game.Career;
                foreach (var held in career.Contracts)
                {
                    string id = held.Id, drive = "career.held." + id, drop = "career.abandon." + id;
                    company.Add(MenuFlow.A(drive, held.Template.NameKey, () => CompanyAct(drive, () => { _game.DriveFor(id); return null; })));
                    company.Add(MenuFlow.A(drop, held.Template.NameKey, () => CompanyConfirm(drop, () => _game.CareerAbandon(id))));
                }
                foreach (var offer in _game.CareerBoard())
                {
                    string id = offer.Id, row = "career.offer." + id;
                    company.Add(MenuFlow.A(row, offer.Template.NameKey, () => CompanyAct(row, () => _game.CareerAccept(id))));
                }
                company.Add(MenuFlow.I("company-fleet", "menu.head.fleet", Screen.Fleet));
                company.Add(MenuFlow.I("company-depot", "menu.head.facilities", Screen.Facilities));

                foreach (var item in Garage.AllBuses)
                {
                    if (item.Id == Garage.StarterId || !_game.Shop.Owns(item.Id)) continue;
                    var bus = item.Id;
                    string park = "career.park." + item.Id, sell = "career.sell." + item.Id;
                    fleet.Add(MenuFlow.A(park, item.NameKey, () => CompanyAct(park, () => _game.Career.IsMothballed(bus) ? _game.CareerReactivate(bus) : Retired(bus, _game.CareerMothball(bus)))));
                    fleet.Add(MenuFlow.A(sell, item.NameKey, () => CompanyConfirm(sell, () => Retired(bus, _game.CareerSell(bus)))));
                }

                foreach (Facility f in Enum.GetValues(typeof(Facility)))
                {
                    var facility = f;
                    string up = "career.up." + (int)f, down = "career.down." + (int)f;
                    facilities.Add(MenuFlow.A(up, DepotFacilities.NameKey(f), () => CompanyAct(up, () => _game.CareerUpgrade(facility))));
                    if (career.Level(f) > 0) facilities.Add(MenuFlow.A(down, DepotFacilities.NameKey(f), () => CompanyConfirm(down, () => _game.CareerDowngrade(facility))));
                }
            }
            company.Add(MenuFlow.Bk("back", "menu.common.back"));
            fleet.Add(MenuFlow.Bk("back", "menu.common.back"));
            facilities.Add(MenuFlow.Bk("back", "menu.common.back"));
            Flow.Define(Screen.Fleet, fleet.ToArray());
            Flow.Define(Screen.Facilities, facilities.ToArray());
            Flow.Define(Screen.Company, company.ToArray());
        }

        void CompanyAct(string row, Func<string> act)
        {
            _armed = null;
            string refused = act();
            if (refused != null) UiSound("sfx.ui.menu.denied");
            ShapeCompany();
            _shopSays = refused ?? "";
            Flow.Navigator.SetFocus(row);          // gone rows keep the first one focused
            _dirty = true;
        }

        void CompanyConfirm(string row, Func<string> act)
        {
            if (_armed != row) { _armed = row; _dirty = true; return; }
            CompanyAct(row, act);
        }

        // a parked or sold bus is not left standing ready for the next shift
        string Retired(string itemId, string refused)
        {
            if (refused == null && DepotCatalog.AllBuses[ChosenBus].ItemId == itemId)
            {
                int starter = DepotCatalog.BusIndexOf(Garage.StarterBus);
                Choose(starter, _game.LineForBus(starter, ChosenRoute));
            }
            return refused;
        }

        // ------------------------------------------------------------ words

        string CompanyCaption(string id, string name)
        {
            if (!_game.CareerOpen) return name;
            var career = _game.Career;
            if (id == "company-fleet" || id == "company-depot") return name;
            if (id == _armed) return string.Format(T("career.row.confirm"), name);
            if (id.StartsWith("career.held."))
            {
                var held = career.Held(id.Substring("career.held.".Length));
                if (held == null) return name;
                string row = string.Format(T("career.row.held"), name, held.RunsDone, held.Template.Runs);
                return held.Id == _game.CareerContract ? row + "  \u00b7  " + T("career.row.driving") : row;
            }
            if (id.StartsWith("career.abandon.")) return string.Format(T("career.row.abandon"), name);
            if (id.StartsWith("career.offer."))
            {
                var offer = Offer(id);
                if (offer == null) return name;
                return offer.Lock == OfferLock.None ? string.Format(T("career.row.take"), name) : name + "  \u00b7  " + LockText(offer);
            }
            if (id.StartsWith("career.park."))
            {
                var bus = BusOfRow(id);
                return career.IsMothballed(bus) ? string.Format(T("career.row.unpark"), name, career.ReactivationCost(bus)) : string.Format(T("career.row.park"), name);
            }
            if (id.StartsWith("career.sell.")) return string.Format(T("career.row.sell"), name, CompanyCareer.ResaleValue(Garage.BusById(BusOfRow(id)), _game.CareerWear(BusOfRow(id))));
            if (id.StartsWith("career.up."))
            {
                var f = FacilityOfRow(id);
                int level = career.Level(f);
                return level >= DepotFacilities.MaxLevel ? string.Format(T("career.row.max"), name, level)
                    : string.Format(T("career.row.upgrade"), name, level + 1, Math.Round(DepotFacilities.Price(f, level + 1)));
            }
            if (id.StartsWith("career.down.")) return string.Format(T("career.row.downgrade"), name);
            return name;
        }

        ContractOffer Offer(string row) => _game.CareerBoard().Find(o => "career.offer." + o.Id == row);
        static string BusOfRow(string row) => row.Substring(row.IndexOf(".bus.", StringComparison.Ordinal) + 1);
        static Facility FacilityOfRow(string row) => (Facility)int.Parse(row.Substring(row.LastIndexOf('.') + 1));

        string LockText(ContractOffer offer) => offer.Lock == OfferLock.Reliability
            ? string.Format(T("career.lock.reliability"), CompanyCareer.MinReliability(offer.Template.Tier))
            : T("career.lock." + offer.Lock.ToString().ToLowerInvariant());

        // the company in three lines: how it stands, what a day costs, what is still owed
        List<string> CompanyLines()
        {
            var lines = new List<string>();
            string shop = _game.GarageSummary();
            if (shop.Length > 0) lines.Add(shop);
            if (!_game.CareerOpen) return lines;
            var career = _game.Career;
            lines.Add(string.Format(T("career.status"), career.Reliability, career.Day + 1, _game.CareerDailyCost()));
            if (career.Arrears > 0) lines.Add(string.Format(T("career.arrears"), career.Arrears));
            if (_shopSays.Length > 0) lines.Add(_shopSays);
            return lines;
        }

        string CompanyBody()
        {
            var lines = CompanyLines();
            string focused = Flow.Navigator.FocusedId ?? "";
            if (_game.CareerOpen && (focused.StartsWith("career.held.") || focused.StartsWith("career.abandon.")))
            {
                var held = _game.Career.Held(focused.Substring(focused.IndexOf('.', "career.".Length) + 1));
                if (held != null)
                {
                    lines.Add("");
                    lines.Add(string.Format(T("career.terms.held"), held.RunsDone, held.Template.Runs, held.DeadlineDay - _game.Career.Day,
                        held.Misses, CompanyCareer.MissesToFail));
                    lines.Add(string.Format(T("career.pay"), held.PayPerRun, held.CompletionBonus, held.Penalty));
                    if (focused.StartsWith("career.abandon.")) lines.Add(string.Format(T("career.abandon.note"), held.Penalty / 2));
                    Demands(held.Template, lines);
                }
            }
            else if (_game.CareerOpen && focused.StartsWith("career.offer."))
            {
                var offer = Offer(focused);
                if (offer != null)
                {
                    lines.Add("");
                    lines.Add(string.Format(T("career.terms"), offer.Template.Runs, offer.Template.Days));
                    lines.Add(string.Format(T("career.pay"), offer.PayPerRun, offer.CompletionBonus, offer.Penalty));
                    Demands(offer.Template, lines);
                }
            }
            else { lines.Add(""); lines.Add(T("career.company.note")); }
            return string.Join("\n", lines);
        }

        void Demands(ContractTemplate t, List<string> lines)
        {
            var line = t.Line.Length > 0 ? TerribleTransit.CityGen.TransitLines.ById(t.Line) : null;
            if (t.Line.Length > 0)
            {
                lines.Add(string.Format(T("career.need.line"), line == null ? t.Line : line.Number));
            }
            if (t.Buses != null) lines.Add(string.Format(T("career.need.bus"), string.Join(", ", Garage.AllBuses.Where(i => t.Allows(i.Bus.Value) && (line == null || DepotCatalog.AllBuses.Any(b => b.ItemId == i.Id && line.Allows(b.Id)))).Select(i => T(i.NameKey)))));
            if (t.MaxMissed < 99) lines.Add(string.Format(T("career.need.stops"), t.MaxMissed));
            if (t.MinOnTime > 0) lines.Add(string.Format(T("career.need.ontime"), Math.Round(t.MinOnTime * 100)));
            if (t.MaxHarshBrakes >= 0) lines.Add(string.Format(T("career.need.braking"), t.MaxHarshBrakes));
            if (t.MaxIgnored >= 0) lines.Add(string.Format(T("career.need.ignored"), t.MaxIgnored));
            if (t.MinPassengers > 0) lines.Add(string.Format(T("career.need.passengers"), t.MinPassengers));
            if (t.MinStars > 0) lines.Add(string.Format(T("career.need.stars"), t.MinStars));
            if (t.MinSafety > int.MinValue) lines.Add(string.Format(T("career.need.safety"), t.MinSafety));
        }

        string FleetBody()
        {
            var lines = CompanyLines();
            if (!_game.CareerOpen) return string.Join("\n", lines);
            lines.Add(string.Format(T("career.fleet.bays"), CompanyCareer.OwnedBuses(_game.Shop), _game.Career.BusLimit));
            lines.Add("");
            foreach (var item in Garage.AllBuses)
            {
                if (!_game.Shop.Owns(item.Id)) continue;
                var bus = item.Id;
                lines.Add(_game.Career.IsMothballed(bus) ? string.Format(T("career.fleet.parked"), T(item.NameKey))
                    : string.Format(T("career.fleet.upkeep"), T(item.NameKey), _game.Career.BusUpkeep(item, _game.CareerWear(bus))));
            }
            return string.Join("\n", lines);
        }

        string FacilitiesBody()
        {
            var lines = CompanyLines();
            string focused = Flow.Navigator.FocusedId ?? "";
            if (_game.CareerOpen && (focused.StartsWith("career.up.") || focused.StartsWith("career.down.")))
            {
                var f = FacilityOfRow(focused);
                int level = _game.Career.Level(f);
                lines.Add("");
                lines.Add(T("career.facility.note." + f.ToString().ToLowerInvariant()));
                lines.Add(string.Format(T("career.facility.now"), level, DepotFacilities.DailyCost(f, level)));
                if (level < DepotFacilities.MaxLevel)
                    lines.Add(string.Format(T("career.facility.next"), level + 1, DepotFacilities.DailyCost(f, level + 1), DepotFacilities.MinRank(level + 1)));
            }
            return string.Join("\n", lines);
        }
    }
}
