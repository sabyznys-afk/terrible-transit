# DR-0033 — Fuel is bought, burned and put in by hand

Date: 2026-12-30 · Status: implemented and wired into the played game; not run in Unity by the author and not played. All numbers are modelled.

## Context

The only tank was `MechanicLogic.Fuel`; every shift started full, refilling was free, and the depot's fuel job was a 3 s timer beside a decorative pump. A shift started from the depot already begins on foot beside the real bus (DR-0025), so that is where fuel is put in.

## Decision

- **Who pays.** Only a shift started from the depot (levels and contracts included) has metered fuel. The demo edition, automated runs, simulators and shifts that skip the depot keep the free full tank, so their gates do not move. This differs from decision 5 of the overhaul plan, which kept levels and contracts free.
- **Refuelling.** A pump stands just outside the walkable strip at the line's start, and a second one at the middle stop. Take the nozzle, attach it to the inlet on the bus, start the pump, stop at any amount, detach, hang up. The bus does not move while the nozzle is out. The hose is limited; walking too far hangs the nozzle back.
- **Money.** The pump charges one whole unit of cash before that unit flows (`FuelTill`), host only. It stops at an empty wallet; nothing is owed and nothing goes below zero.
- **Saves.** Two new named fields in the company file, `fuel` (percent per bus) and `ledger` (last 30 entries), written together with the money. The older strict blobs are unchanged. A damaged field reads as empty.
- **Running out.** Warning below 15 %, weaker engine below 8 %, engine off at 0. A delivery brings 15 % of a tank after 10 s for 40 cash, free when the company cannot pay. It is called with the station button or by itself after 20 s.
- **The hall.** The fuel timer no longer gates departure; supplies and battery still do. `DepotTask.Fuel` keeps its value.
- **Numbers.** One place: `Stations/FuelModel.cs` (`FuelTable`). Price 1.0 per litre; tanks 70 to 200 L; a modelled city shift of 16 stops burns about 27 L driven gently and about 34 L driven hard.

## Service points

`Game/DemoGameService.cs`: a `ServicePoint` is a code, a place on or in the bus, a reach, an optional hold time, a prompt key (null when there is nothing to do) and a host-side completion. The use key takes the nearest one before it takes a seat. A client sends `CrewCommand.Service` with the code and the host checks the distance. New kinds are added in `RegisterServicePoints` or with `AddServicePoint`; codes 1 to 9 belong to fuel.

## Wire

`WireFormat` 11. New crew command `Service = 12`; new host message `NetExtras.Fuel = 9`, sent with the status and on joining.

## Limits

- A client driver's own prediction is not told that the nozzle holds the bus; the host's position wins.
- Resuming a checkpoint in a new process without going through the depot gives the free tank.
- The ledger is shown only in the pump's panel.
- One price for all stages, so fuel is a smaller share of the takings later (about 13 % of a first-stage shift, about 1 % of a last-stage one).
- No second pump in free driving.
