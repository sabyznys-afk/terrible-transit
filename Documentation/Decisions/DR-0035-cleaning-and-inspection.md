# DR-0035 — The bus is cleaned and checked by hand

Date: 2026-12-30 · Status: implemented and wired into the played game; covered by automated tests; not played by a person. All numbers are modelled and provisional.

## Context

The overhaul asked for cleaning and inspection on the existing service points (DR-0033). Before this, bus damage was forgotten between shifts and nothing in the bus could be left dirty.

## Decision

- **Where it applies.** Only a shift started from the depot (levels and contracts included), the same rule as metered fuel. The demo edition, automated runs, simulators and shifts that skip the depot are unchanged.
- **What a bus carries over.** Wear of the five damage systems (`Sim.BusSystem`) and litter at up to six places on the cabin floor, per bus, in one new named field of the company file, `condition`. A damaged field reads as empty. Carried wear is capped at 55, below the failure point of 60, so a bus starts weak and never broken.
- **Litter.** A shift leaves one piece for every 6 passengers carried (at least one). Each piece lowers every passenger's mood by 0.0006 per second until it is picked up (0.8 s each).
- **Inspection.** Tyres, door, engine and lights are checked from the strip outside the bus, the brakes from the front of the cabin, 1.6 s each. A system worn 15 % or more is reported as a fault.
- **Repair.** A second press at the same place repairs it for 15 + 1.2 per point of wear in cash, written to the ledger as `Maintenance`.
- **Never blocking.** The bus may leave dirty, unchecked or faulty, and no money is never a dead end. Leaving unready says so once, 12 m after the start.
- **Authority.** The host does every job; clients ask with `CrewCommand.Service` (codes 10 to 15 litter, 20 to 24 systems) and receive the state as `NetExtras.Condition = 11`. `WireFormat` 12.

## Limits

- Readiness is shown on the on-foot panel, in short notices and as one line on the results ticket (ready or not ready at the end of the shift, not at departure).
- Checks are not scored or rewarded on their own: the effect is the fault found, the handling of a worn system and the passengers' mood.
- A checkpoint resumed in a new process without going through the depot has no litter or carried wear for that shift; the books keep them.
- Litter is a plain box, not a modelled object.
