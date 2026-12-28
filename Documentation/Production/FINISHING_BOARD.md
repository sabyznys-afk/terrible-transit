# Finishing board (live state, 2026-12-27)

Source: repository and GitHub read on 2026-12-27, plus code-reading audits. "Unverified" means nobody ran it.

## Status
- `main`: `cefe5ab`, not branch-protected.
- PR #3 (`agent/I/combined-2712`, `1a7f0e4`): open, mergeable, 44 commits, 125 files. `secret-scan` and `plan-and-contracts` passed.
- PR #2 (`wip/c02-ragdoll`): work in progress, not for `main`.
- Owner-machine results before `1a7f0e4`: EditMode 2788 passed, PlayMode 383 passed and 8 menu screenshot comparisons failed (not investigated). After it, only the demo tests and the demo smoke run were repeated.
- Never done: launching the full Windows build by hand, two-PC multiplayer, real Steam.
- Runner safety: `unity.yml` (self-hosted) runs on `main`, nightly and manually; `validate.yml` runs pull requests on GitHub's machines. The repository is public, and a fork pull request can change a workflow file, so require approval for all fork runs before registering the runner.
- Waiting for the owner: approval of G03 and G07 looks, walking styles and asset licences; new menu screenshot baselines; merging PR #3.

## Feature map
| Feature | Exists | Tests | Missing |
|---|---|---|---|
| Night Shift | free roam (`DemoGameFreeRoam`, `FreeRoamCity`), night preset, lamps and windows | `FreeRoamShiftTests`, `FreeRoamPlayModeTests` | the mode itself, road headlights, night passengers and sound, co-op |
| Passenger variety | 16 archetypes, 12 models, fixed costumes, needs board | `PassengerSimulationTests`, `PassengerArchetypeModelTests`, `PassengerCostumePlayModeTests`, `PassengerLifecyclePlayModeTests` | modular clothing, per-person looks and behaviour |
| Crew roles | 8 stations, planner for 1 to 8, swaps, Hot-Seat | `AssignmentPlannerTests`, `CrewMatrixTests`, `StationLogicTests` | the 36 director events run only offline with one player (`DemoGameLive.cs:89`); network shifts use the older road events, which ignore crew size; simulator mans other stations than the game |
| Graphics | URP, weather, procedural city, bus suspension | `CityWorldPlayModeTests`, `BusSuspensionTests`, `DayCyclePlayModeTests` | HUD cleanup, cabin light, headlights, skyline haze |

## Task board
| Priority | ID | Task | Depends on | Accept when | Status |
|---|---|---|---|---|---|
| 1 | - | Integrate PR #3 | owner | CI green, owner merges | waiting for owner |
| 2 | NS01 | Night Shift, one player | PR #3 | own menu entry; night; about 40 % of the passengers; no end at the terminus; stops fill again; ending by hand pays once | branch `agent/K/NS01-night-shift`: full EditMode 2800 passed, 4 skipped; full PlayMode 393 of 401 passed, the 8 failures are screenshot baselines of Settings, Accessibility (a page this branch does not change); not played by hand |
| 3 | NS02 | Night Shift co-op (host decides, clients see the same) | NS01, wire change (decision record) | two-PC test | branch `agent/A/NS02-night-shift-coop`: written without a wire change (DR-0019 proposes one), not yet compiled or run in Unity |
| 4 | D06+ | Passenger destinations relative to the boarding stop, then per-person looks (seeded) | PR #3 | nobody rides past their stop; same seed, same person | branch `agent/D/D02-passenger-variety`: written, not yet run in Unity, looks not seen; riders now leave along the route, so level balance moves |
| 5 | E04a | Director events in network shifts, sized to the crew | owner: wire change | tests for crews 1 to 8 | blocked (first audit finding was wrong, corrected 2026-12-28) |
| 6 | G | HUD cleanup, cabin light, road headlights | PR #3 | before and after shots; player-build frame time | not started |
| 7 | J | Menu screenshot baselines, two-PC and build smoke | owner | decisions recorded | not started |

Night Shift as built (all numbers provisional): 40 % of the passengers, stops refill after 90 to 180 s, cash per stop with a call; stars, reputation and company progress only after as many calls as the route has stops. Known limits: leaving or restarting without "End shift" discards the night; stow and VIP tips are not scaled on a short night; alighted passengers stay in the simulation list (cost grows over several hours).

NS01 and NS02 are not in `Documentation/Production/data/v3_schedule.json`, so `task_registry.py` cannot claim them.

## Open questions
- Events in co-op: approve a wire change so network shifts use the event director? (Unchecked: road events may break a fuse or tyre when the crew plan seats no Mechanic.)
- Night Shift: should leaving or restarting book the night by itself?
- Night Shift: should it pay the same as day driving, unlock later, appear in the demo, or have its own events?
- Passenger variety: what is the art budget for clothing pieces?
- Is one player a supported crew size with its own roles?
