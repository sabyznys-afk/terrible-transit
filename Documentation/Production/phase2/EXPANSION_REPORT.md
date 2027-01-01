# Phase 2 content expansion: report and integration tracker

Written 2027-01-01. Branch `agent/expansion/integration`, code head `e4c7f25` (pushed). Nothing merged into `main`.
The branch also contains the quality overhaul (`agent/quality/integration` at `fdef043`, made by a second session).

Evidence words: **implemented** (code exists), **integrated** (the game calls it), **auto-tested** (a test that was run
passed), **seen** (a person or a capture looked at it). Nothing below has been played or listened to by a person.

## Agents and merges

| Agent | Area | Merged | Note |
|---|---|---|---|
| EX-world | district identities | yes | farms and High Street terminal are **not placed** (`WORLD.md`) |
| EX-routes | fixed lines X1, 24, N7 | yes | `ROUTES.md` |
| EX-fleet, EX-fleet-fix | hopper, heritage, articulated buses | yes | `FLEET.md` |
| EX-passengers | rider segments | yes | `PASSENGERS.md` |
| EX-events | shift decisions | yes | `EVENTS.md` |
| EX-career | contracts, fleet upkeep, depot | yes | `CAREER.md` |
| EX-audio | atmosphere sounds | yes | `AUDIO.md` |
| EX-wire, EX-gameloop | connect the above to the game loop | yes | |
| EX-QA | independent inspection of the code | findings fixed or listed below | |

## Features

| Feature | State |
|---|---|
| Lines X1, 24, N7: selection, stops, timetable, service report, night look | integrated, auto-tested |
| Career: contracts, park / sell buses, depot facilities (Garage, Company) | integrated, auto-tested in part |
| Three new buses, buyable | integrated, auto-tested; **placeholder bodies** (city bus model, seats and footprint) |
| Rider segments in free driving and fixed lines | integrated, auto-tested |
| Decision prompt during a shift | integrated, auto-tested (offline or host alone) |
| Atmosphere sounds (56 procedural files) | integrated, auto-tested; never listened to |
| Developer fly camera (F11) | integrated, auto-tested |
| District identities (street layout, lamps, planting) | integrated, auto-tested for routes; not looked at |

## Changed when the two branches were joined

- The joined road model keeps the whole bus body on the carriageway and turns a bus about its rear axle.
- X1: the Old Town stop moved 150 m east. N7: 5 stops instead of 6 (no Depot Road); Rail Yards and Freight Yards moved.
- Line stop check: a stop may stand up to 1.6 m nearer the kerb than the lane where a corner connector holds the bus there,
  and the bus side must not pass the street edge. Before, it had to be within 0.6 m of the lane.
- The three new buses got their rear axle position; the turning-circle check follows from it.

## Test results

| Check | Tree | Result |
|---|---|---|
| Unity EditMode | `a6c8fc9` | 3168 passed, 0 failed, 4 skipped |
| Unity PlayMode, full | `a6c8fc9` | 513 passed, 4 failed, 9 skipped |
| PlayMode re-run of the failures, the line tests and the HUD fit in 8 languages | `259932d` | 15 passed, 0 failed |
| .NET test sets (27) | `a6c8fc9` | all passed except Fleet (did not compile) and RoadGraph (12 line tests) |
| .NET Fleet | `e4c7f25` | 50 passed, 0 failed |
| .NET RoadGraph, line tests | before the new route hashes were written | 21 passed; 3 failed only on the old hashes |
| Static checks | `a6c8fc9` | 3 of 76 failed; catalogue and licence log fixed since, sound coverage still fails (below) |

Not run since the last code changes: the full EditMode and PlayMode suites, the full RoadGraph set, the line hash tests.

## Not measured, not captured

- **Performance: not measured.** No comparison with the pre-expansion baseline (`473fd13`) exists.
- **No gameplay captures or screenshots** of the expansion were made.
- No route was driven by a person.

## Remaining issues

1. Network clients get no service report, stars or objectives, and see no shift decisions.
2. The F11 camera is in the full build (left out only of the demo). Remove or gate it before a public release.
3. New buses are placeholders; their prices are outside the price-ladder tests.
4. New buses travel over the network as `BusType` values 100-102 in the frozen field: owner to confirm.
5. Menu pages Company, Fleet and Facilities have no sound file of their own (they play the Upgrades sound), so
   `audio-coverage` fails (230 of 233 ids).
6. Every price, pay and demand number is assumed, not balanced. Czech text is not checked by a native speaker.
7. The headless `-ttSmoke` run failed at "level select" on builds before this phase; not run on the joined build.
8. Fuel design (free full tank for levels and contracts against charging depot shifts) is still an owner decision.

## Build

The last Windows build is from `259932d` (`Game/Build/OwnerPlaytest/259932d1/`). It does **not** contain the rear-axle
fix of the new buses (`e4c7f25`).

- `TerribleTransit-259932d1.zip`, 100,950,310 bytes
- SHA-256 `12a34740ca2e56fa39c60e9a9ddb34f5d98facb4db442ddd9d0f3b7a67c1e1c5`
- `VERSION.txt` says `dirty: true`: untracked test output was in the folder.
