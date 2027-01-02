# Career: contracts, fleet and depot (EX-C, expansion phase 2)

Branch `agent/expansion/EX-career`. Engine-free C#. **Not integrated**: nothing in the game calls it yet, there is no UI and
no localisation strings, Unity was not started, nobody has played it. **Every number is ASSUMED** (prices, pay, penalties,
upkeep, deadlines, thresholds); none was simulated.

## What already existed and is reused

| Existing | Used for |
|---|---|
| `Economy/CompanyEconomy` (Cash, Reputation, Chaos Stamps) | the only wallet; no new currency |
| `Meta/Garage`, `Meta/BusUpgrades` | what is owned; bus prices. Added: `Garage.Remove` (selling) |
| `Meta/Ranks`, `Meta/ContractTiers` | company reputation and rank; when tiers open |
| `Economy/BusConditions` | wear: feeds upkeep and resale |
| `Events/ShiftLedger` | money and reputation of events and decisions, booked here |
| `CityGen/TransitLines`, `TransitService` | lines x1, s24, n7 and the facts a run reports |
| `Levels/FreeContracts` | unchanged: it generates one shift; a company contract spans several shifts |

New: `Meta/CareerCatalog.cs` (numbers and content), `Meta/CompanyCareer.cs` (rules and save). `Meta` now references `Economy`.

## The player's decisions

- **Which contract.** 10 kinds (4 tier 1, 4 tier 2, 2 endgame). Each asks for a line
  and/or bus, a number of runs within a number of company days (one day = one finished shift), and per-run demands (missed
  stops, on-time share, harsh braking, ignored decisions, passengers, stars, safety). Two missing runs lose it. With several
  held, each run counts for one only.
- **Reputation.** Completing gives reputation (15/25/40, so rank) and *reliability* (0..100, starts at 50). Tier 2 needs 55,
  endgame 70; reliability also scales the pay offered (x0.85 to x1.15). Failing costs the penalty, 15 reliability and
  reputation (never a rank already reached). Abandoning costs half the penalty and 8 reliability.
- **Fleet.** Every owned bus but the starter city bus costs upkeep each day (by size, plus wear). Keep it, mothball it (no
  upkeep, 3 days' upkeep to bring back, still takes a bay) or sell it (half price less wear). A bus that a held contract
  depends on cannot be parked or sold.
- **Depot** (levels 0 to 3, rank 1/3/5, each level has a price and a daily cost, can be given up to save the cost):
  Bays (2 to 5 buses), Workshop (cheaper wear, repair and upkeep), Dispatch (1 to 4 contracts held, 3 to 6 offers), Fuel
  store (cheaper fuel).
- **Arrears.** Unpaid upkeep or penalties stay as bills, paid first from later income. While open: no purchases, no tier 2+
  contracts. The starter bus is free, so there is no dead end.

## Save

One new named field, `career` (`CompanyCareer.SaveKey`), single line. No change to the save format version, checkpoint or
wire. A save without it gives a new career and loads unchanged (test `An_Old_Save_Loads_Unchanged_And_Starts_A_New_Career`).
`garage` keeps its format; a sold bus is just no longer listed. A company that already owns more buses than it has bays
keeps them all, but buys no more; it does start paying upkeep once integrated.

## Calls the game layer must make (host only)

1. `Game/DemoGameLive.LoadWallet`: `CompanyCareer.TryParse(Storage.Get(CompanyCareer.SaveKey), out Career)`; on false use
   `new CompanyCareer()` and set `_careerUnreadable`, as for the other fields. New company: `new CompanyCareer()`.
2. `DemoGameLive.WalletFields`: `if (!_careerUnreadable) more[CompanyCareer.SaveKey] = Career.Write();`
3. After the awards in `DemoGameLive.BookEconomy` and `DemoGameLevels.BookLevelWallet` (**pass and fail**), before `SaveCompany`:
   `var s = Career.FinishRun(report, Economy, Shop, wearOf); Economy.Rank = Ranks.For(Economy.Get(Currency.Reputation));`
   - `report.RunId = _shiftId` (same id on a replayed result: ignored); `ContractId` = the contract picked at the depot;
     `Bus = Shop.SelectedBus` (or the depot bus driven); `Completed` = passed; `Missed`, `Stars`, `Passengers` from the shift.
   - A fixed line: `LineId`, `Missed`, `OnTimeShare`, `HarshBrakes`, `Passengers = report.Alighted`, `Completed` from
     `ServiceRun.Finish`.
   - `IgnoredDecisions` = ended decisions with `DecisionResult.Ignored`; `Safety`, `EventMoney`, `EventReputation` from
     `Happenings.Ledger`. Do not book the ledger anywhere else. Night incident money is already booked: leave it out.
   - `wearOf(busType)` = the largest `Conditions.Of(id).Wear(i)` of that bus.
   - Company ledger screen: `NoteCash(LedgerKind.Level or Fare, cashBeforeTheCall)` around the call records the net change.
4. Purchases (`DemoGameLive`, both `Shop.Buy` sites): use `Career.Buy(id, Economy, Shop, EffectiveStage, Economy.Rank)`; new
   details `bays`, `arrears` need messages. Bus selection and depot start: refuse when `!Career.CanDrive(Shop, type)`.
5. Workshop: multiply newly taken wear and the repair cost (`DemoGameCondition`, `BusCondition.FixCost`) by
   `Career.WorkshopFactor`. Fuel store: multiply the pump price and `FuelTable.DeliveryFee` (`DemoGameFuel`) by `Career.FuelFactor`.
6. Screens (depot; UI owner):
   - Contract board: `Career.Board(_companySeed, Shop, EffectiveStage, Economy.Rank, lines)`, `Accept(...)` with the same
     arguments, `Abandon(id, Economy)`, `Career.Contracts`. `lines` = ids of `TransitLines.All` that can really be chosen;
     pass an empty list until they can (line contracts are then not offered).
   - Fleet: `DailyCost(Shop, wearOf)`, `Mothball`, `Reactivate`, `Sell(Economy, Shop, type, wear)`, `CanBuyBus`.
   - Depot: `Level`, `Upgrade(f, Economy, Economy.Rank)`, `Downgrade(f, Shop)`, `DepotFacilities.Price/DailyCost/MinRank`.
   - Call `SaveCompany()` after every one of these that returns Ok.
7. Strings: `career.contract.<id>`, `career.facility.<name>`, lock reasons and settlement lines, in all tables.
8. Co-op: clients see none of this; showing it to them needs the net owner. Demo edition: decide whether to hide it
   (as `DemoFeature.Upgrades` does).

## Not done

Game and UI integration, localisation, balance (no simulation of income against upkeep), client display, decision
"botched" as a demand, a sale or mothball for individual upgrades.

## Integrated on agent/expansion/EX-gameloop

This section replaces the statements above that say it is not integrated. Evidence: see the branch's report for what was
compiled and tested.

- Calls: `Game/Assets/Scripts/Game/DemoGameCareer.cs` (host only; off in the demo, for network clients and when a save is unreadable).
- Pages: garage, "Company": contracts, fleet (park, bring back, sell), depot facilities (`MenuControllerCareer.cs`).
- Contracts progress from real shifts: `CareerRunEnded` after the shift is booked, `SettleCareer` once a fixed line has its service report.
- The shift events' money, reputation, safety and ignored decisions reach the account through `RunReport` only.
- Not done: balance of income against upkeep, client display.
