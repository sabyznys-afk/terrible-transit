# DR-0013: station assignment matrix, swap and Hot-Seat (C05)

Date: 2026-12-17. Status: **PROVISIONAL, derived by an agent; awaiting owner review.** Not played by anyone.

## Context
Task C05 says "Matrix in Master 5.3 verified". There is no Master 5.3 matrix: `Documentation/BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md` (section 1) already notes that it "does not exist in the bible", and a search of `Documentation/` finds only the task lines (F-039, F-040) and the open item in `MASTER_DESIGN_AND_CONTENT_BIBLE.md` section 6 ("how the 10-seat minibus carries eight roles"). So the matrix is derived here from the design facts that do exist, and the C05 acceptance line can only be met as "the derived matrix is verified by tests", not as "the matrix from the bible is verified".

## Facts used
- Eight stations: Driver, Navigator, Conductor, Entertainer, DoorOperator, RoofOperator, Supervisor, Mechanic (`StationId`).
- An unstaffed station runs on Clunky Auto at 60 percent (F-038, `StationRules`).
- Crew of 2 to 8 (F-012). Station positions along the bus (DR-0004, layout table): Driver, Navigator (z 4.90), Conductor (3.95), Entertainer (2.80), DoorOperator (0.30), RoofOperator (-0.70), Supervisor (-1.60), Mechanic (-6.55).
- `StationRegistry.AllowDoubleHat` and `StationCore` already exist: one player may hold two stations only when the host allows it.
- Roof Operator is "light" in stage 1 (F-035), so it is the first station allowed to fall to Clunky Auto.

## Rules (all PROVISIONAL)
1. One player holds at most **2** stations (a hat group).
2. Two stations may share a player only when they are **neighbours in bus order** (front to back: Driver, Navigator, Conductor, Entertainer, DoorOperator, RoofOperator, Supervisor, Mechanic), so the double-hatter walks a few metres, not the whole bus.
3. The **Driver does not double-hat above two players**. At two players the driver also takes the Navigator.
4. A crew of N has exactly N hat groups, so nobody is idle and nobody is left out. With N below 5 a player cannot cover everything (two stations at most), so the least important stations run on Clunky Auto: importance order Driver, DoorOperator, Supervisor, Mechanic, Navigator, Conductor, Entertainer, RoofOperator.
5. Players keep their main station when the crew changes (late join, disconnect) if the new table still has it; otherwise they take the most important free group in join order.
6. Swap: two crew members trade whole groups. **30 s cooldown** per player (RateLimited).
7. Hot-Seat challenge (F-040): the host opens a **60 s window**. During it swaps have no cooldown; each player's first seat change pays **2 Chaos Stamps**; when every crew member has changed seat the challenge completes and each crew member gets a **5 Stamp** bonus. A crew change cancels it. Grants carry a unique reward id so `CompanyEconomy.Award` dedupes them. Who opens the challenge and when is not decided here (event director or Supervisor): the planner only offers `StartHotSeat`.

## The matrix (letters: D Driver, N Navigator, C Conductor, E Entertainer, O DoorOperator, R RoofOperator, S Supervisor, M Mechanic; one group per player)
| Crew | Groups | Clunky Auto |
|---|---|---|
| 2 | DN, OR | C, E, S, M |
| 3 | D, OR, SM | N, C, E |
| 4 | D, NC, EO, SM | R |
| 5 | D, NC, EO, RS, M | none |
| 6 | D, NC, O, E, RS, M | none |
| 7 | D, N, C, O, E, RS, M | none |
| 8 | one station each | none |

A crew of 1 (host alone in the lobby) is a transitional row (DN) and not a supported crew size.

## Why not
- A larger double-hat limit (3): a station per hand is the physical-comedy point, three is a chore, and coverage reaches 8 at four players anyway.
- Leaving it to players with no table: nobody could verify "every station is owned once or runs on Clunky Auto" per crew size.
- Driver never double-hats at any size: at two players it would leave the Navigator on Clunky Auto and the map unmanned.

## Open
- Numbers (cooldown, window, Stamps) and the importance order are guesses for a playtest.
- The 10-seat minibus (open item in the bible) needs its own table once the owner decides how it carries eight roles.
- The host-side distance rule for interaction (A15) is separate and not part of this table.
- Network: the planner is host logic with no message; sending assignments and swap requests needs a wire change (a later unit).
- Verified so far: unit tests (`Tests/Stations.DotNet`, EditMode file `AssignmentPlannerTests.cs`) for every crew size 1..8. Not verified: PlayMode smoke, a real session, owner review of the table.
