# DR-0025 — The shift is prepared in the depot and boarded on foot

Date: 2026-12-29 · Task: F17 · Status: implemented, automatically tested where stated in the plan; not played by the owner.

## Context

Directive 8, §P-06: Start Day 1 → crew in the garage → prepare (refuel, restock, charge) → choose the bus → board it physically → start only after preparation is complete, no teleport, solo works, use the existing depot.

## Decision

- The existing depot (`DepotState`, `DepotWorld`, `DepotHall`, `DepotController`, `DepotLink`) is extended, not replaced.
- Three jobs in the hall: fuel pump, supplies shelf, charger. Each takes 3 s of standing at it; walking off drops it. Anybody in the depot can do any job, so one person can do all three.
- The dispatcher refuses to start until all three are done (`StartCheck.NotPrepared`). Choosing another bus clears them; choosing another line does not.
- The host is the authority. A client asks to have a job counted; the host accepts only if it last heard that client within reach of the job.
- A shift started from the depot starts on foot: the crew stands on the pavement at the open front door of the chosen bus and boards (DR-0024 walking). The bus does not move until everybody is aboard and the doors are shut. The timetable is held until then. Automated runs and restarts that skip the depot are unchanged.

## Where a shift starts (2026-12-29)

In a played game a level, a contract or a night shift picked alone opens the depot, and so does "next level" on the results card. Free drive, the tutorial and "try again" start at the wheel. This replaces rule 4 of DR-0014 for jobs. Runs without the depot (automated) are unchanged.

## Wire and save compatibility

- Depot state message: one extra byte at the end (the jobs done). Depot messages are only exchanged between peers of the same build.
- New station-operate tag `0xD3` (second byte: the finished job).
- No save data changes.

## Limits (not done)

- Fuel, supplies and battery only gate the start. They have **no effect during the shift** yet. Proposed, waiting for the owner: the battery feeds doors, lights and PA; running out of supplies lowers passengers' mood.
- The bus is not physically inside the depot hall. Boarding happens at the line's start, not in the garage, and there is no drive out of the hall.
- Seat picks made in the lobby are where a player walks to; nobody is seated by them.
