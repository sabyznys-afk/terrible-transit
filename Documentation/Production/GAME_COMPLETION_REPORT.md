# Game completion report

Draft. Describes commit `5dabca2` of branch `agent/I/night-shift-2812`, written 2026-12-29. Work that is not committed at that point
is not covered. GitHub has the branch up to `1d4b8af`; the 16 commits after it exist only locally.

**The game is not complete.** Much of the directive is implemented and passes automated tests, but no fix or feature of this phase
has been played and confirmed by a person, no two-PC test has been done, and the full PlayMode suite has one known failure.

Companion reports: [graphics](GRAPHICS_OVERHAUL_REPORT.md), [Krea assets](KREA_ASSET_PRODUCTION_REPORT.md),
[playtest regression](PLAYTEST_REGRESSION_REPORT.md) (holds the test run figures), [performance](PERFORMANCE_REPORT.md)
(written separately).

## How to read the status

| Stage | Meaning here |
|---|---|
| Implemented | The code or asset is committed on the branch |
| Automatically tested | A test of this behaviour is committed and passed in a recorded run |
| Seen working in the game | A committed picture rendered by the running game shows it |
| Manually verified | A person played it and confirmed it |
| Not yet verified | No evidence that it works; also used for things that are not built |

A stage is listed only if the evidence exists. **Nothing in this report is Manually verified.** The owner's playtest of build
`F09-4813a1e` is where most of the issues came from; the fixes made since have not been played.

## Directive acceptance list

"Met in tests" means the requirement is met as far as code and automated tests can show. It is not acceptance.

| # | Requirement | Verdict | Stages reached | Evidence and limits |
|---|---|---|---|---|
| 1 | The bus does not move without a driver | Met in tests | Implemented; Automatically tested | [DR-0021](../Decisions/DR-0021-no-self-driving-bus.md). `AbandonedBusPlayModeTests`, `DrivingIntegrationTests`. Automated runs and the balance simulator still use the autopilot; a broken bus still goes through the recovery steps |
| 2 | Gearbox UI | Met in tests | Implemented; Automatically tested | [DR-0023](../Decisions/DR-0023-gear-selector.md). Q opens D, R, N, 1-5; host and client gear changes are tested. No gamepad access to the selector. Gear ratios are assumed, not tuned by play |
| 3 | Manual doors | Met in tests | Implemented; Automatically tested | [DR-0022](../Decisions/DR-0022-manual-doors.md). `ManualDoorTests`, `PlayedDoorsPlayModeTests`. The door button pressed by a client is covered only by a wire message test. At a depot departure the game itself opens the front door for the crew |
| 4 | Passengers cannot pass shut doors | Partly | Implemented; Automatically tested (part) | Tested: a passenger getting off waits at a shut door; the door refuses to shut while somebody is in the doorway. Gaps read in code: a figure walking in does not check the door itself and relies on the door being held; after 30 s a stuck figure no longer holds it; client screens are not tested |
| 5 | Walk, sprint, enter and leave the bus | Met in tests, within limits | Implemented; Automatically tested | [DR-0024](../Decisions/DR-0024-on-foot.md). Outside means a 1.2 m strip round a standing bus, through an open door; walking off into the city is not possible. The strip ignores kerbs, walls and traffic. No gamepad sprint |
| 6 | The shift starts in the garage | Met in tests, within limits | Implemented; Automatically tested | Start day, a picked level and the next day begin in the garage; Free drive and "play again" start at the wheel ([DR-0014](../Decisions/DR-0014-playable-english-build.md), [DR-0025](../Decisions/DR-0025-depot-preparation.md)). The bus is not inside the hall: boarding on foot happens at the start of the line |
| 7 | Preparation is functional | Partly | Implemented; Automatically tested | [DR-0025](../Decisions/DR-0025-depot-preparation.md). Fuel, supplies and charge must be done before the dispatcher starts. They have no effect during the shift, and the direct start skips them |
| 8 | Ready and depart | Partly | Implemented; Automatically tested (part) | Ready and start are tested alone and host with client; alone, ready is automatic. Tests stop when the crew is at the open door: walking aboard from a depot start and driving off is not tested end to end. There is no drive out of the hall |
| 9 | Look behind and mirrors | Met in tests; looks unknown | Implemented; Automatically tested | [DR-0026](../Decisions/DR-0026-mirrors-and-sway.md). `PlayedMirrorsPlayModeTests`. Not seen; frame time not measured; no gamepad look back; mirror fit on the other bus bodies not verified |
| 10 | A meaningful navigator role | **Not done** | Not yet verified | The navigator sees a text list of the next stops and distances, on host and client. It has no route or detour choice in the game. Audit P-11 is open |
| 11 | Non-linear routes | **Not done** | Not yet verified | Each scenario still builds the city along its own single line. Audit P-10 is open |
| 12 | Multiplayer is consistent | Partly | Implemented; Automatically tested (part) | Loopback tests cover the shift, depot, gear, night shift, incidents and rejoin. The thrown suitcase failure is fixed. The 36-event director runs only offline; network shifts use the older road events. Each screen runs its own street life clock. No two-PC test |
| 13 | Graphics | Partly | See [graphics report](GRAPHICS_OVERHAUL_REPORT.md) | Changes are committed; almost none has been looked at in the game, and none is owner-approved |
| 14 | Performance measured with a populated city and a full bus | Not assessed here | Not yet verified | See [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md). The older [demo measurement](../../Reports/perf_demo.md) (2026-12-11, 40 passengers) predates street life, mirrors and the new models |
| 15 | Multiplayer tests with host and client | Met over loopback only | Implemented; Automatically tested | Host and client run in one Unity process over loopback UDP. The network class passes 9 of 9 run by itself. Two physical PCs: not done |

## Other work on the branch

| Item | Stages reached | Limits |
|---|---|---|
| Morning timetable: time of day, due time per stop, stops on time on the result card ([DR-0028](../Decisions/DR-0028-morning-timetable.md)) | Implemented; Automatically tested | Times are a model, never compared with play. No effect on passing, pay or balance. No timetable for free contracts |
| Standing passengers sway; a service brake no longer throws them down (DR-0026) | Implemented; Automatically tested | No walk back after a fall; turns and walking speed are not ramped |
| People on pavements and oncoming cars ([DR-0027](../Decisions/DR-0027-street-life.md)) | Implemented; Automatically tested | Pictures only: no collisions or reactions; the bus's own street only; frame time not measured here |
| Redesigned menus, depot screens and HUD ([report](../UI_RENAISSANCE_REPORT.md)) | Implemented; Automatically tested; Seen working in the game ([pictures](../../docs/img/ui-renaissance/)) | Candidate, not owner-approved. The pictures predate the gear selector, depot jobs and timetable |
| Incidents on board, offline and in co-op ([DR-0020](../Decisions/DR-0020-incidents-wire.md)) | Implemented; Automatically tested | Not tested on two PCs |
| Night shift, alone and in co-op ([DR-0019](../Decisions/DR-0019-night-shift-coop-wire.md)) | Implemented; Automatically tested | Not played |
| Per-person passenger looks, idle actions and walking | Implemented; Automatically tested | Looks are not owner-approved |
| 20-level campaign and balance gate ([DR-0009](../Decisions/DR-0009-levels.md)) | Implemented; Automatically tested | The gate passed. It is **model output from a simulator, not a measurement** of how people play |
| Steam adapter ([DR-0011](../Decisions/DR-0011-achievements.md)) | Implemented; Not yet verified against Steam | Off without the build define and library |

## Still open

- Navigator role and road network with real route choice (P-10, P-11).
- The bus inside the garage hall; consequences for fuel, supplies and battery (the proposal for battery and
  snacks needs the owner).
- A look at passenger behaviour in play (P-09).
- Title screen, "Start Day 1" wording and HUD card layout (P-12, P-13, P-14).
- Lag in quiet play (P-07); see the performance report.
- Vague roles (P-23), city inventory with screenshots (P-24), scenario configuration (P-22, rest).
- Director events in network shifts.
- Two-PC test, a playtest of the current build, owner approval of art and decisions.
- Audio is out of scope by the owner's instruction.
