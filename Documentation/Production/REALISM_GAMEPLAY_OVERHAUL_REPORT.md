# Realism and gameplay overhaul: report

Branch `agent/phase/realism-physics-gameplay-overhaul`, from `main` at `e110b9a`. **Nothing is merged into `main`.**
Plan: `REALISM_GAMEPLAY_OVERHAUL_PLAN.md`. Performance: `REALISM_PERFORMANCE_REPORT.md`. Tests: `TEST_TIERS.md`.

How far each thing got is said with these words: **tested** (an automated test ran and passed), **seen** (watched in
the built game by the smoke run's pictures), **played** (a person played it). Nothing here has been played yet.

## What is in the branch

| Area | What it does now | Reached | Record |
|---|---|---|---|
| Passenger balance and falls | riders feel the bus's motion where they are, hold poles and rails, fall only past a limit, get up in a free place; the host decides who falls | tested | DR-0032, DR-0036 |
| Cabin collision for falling bodies | seats, poles, rails, door frames, steps and partitions from the bus layout | tested | DR-0032 |
| Ground contact | walkers and crew stand on the drawn street and pavement heights | tested | |
| Fuel | tank per bus kept between shifts, pumps at the start and one stop, paid by the litre, ledger, delivery when empty | tested, seen (gauge) | DR-0033 |
| Cleaning and inspection | litter and wear of five systems kept between shifts, picked up and repaired by hand, one line on the results ticket | tested | DR-0035 |
| Road graph routes and navigator | three planned routes, turn guide, client map, route hash check between host and client | tested | DR-0029 |
| Night incidents | response chain (calm, dispatch, police, stop, wait), alone and in a crew, D-pad answers, survives losing the host | tested | DR-0034 |
| Depot | supplies and battery gate departure; fuel and checks happen at the bus | tested, seen | DR-0025, DR-0033 |
| Look and characters | city bus drawn by `TT_CityBus14R2`, real steering wheel in view, suitcases, crew told apart by silhouette, soft shadows in overcast, quieter driving HUD | tested; part seen in game-camera pictures | [VISUAL_QUALITY_REPORT.md](VISUAL_QUALITY_REPORT.md), [CHARACTER_VISUAL_OVERHAUL_REPORT.md](../Characters/CHARACTER_VISUAL_OVERHAUL_REPORT.md) |

Network protocol `WireFormat` 12 and checkpoint format 6: builds from before this branch cannot join or resume.

## Faults found and fixed on the way

- The highway coach scraped or stuck at one S-bend on 6 of 30 autopilot drives (two failing RoadGraph tests); the
  corner slack was raised and 30 of 30 drives are clean.
- A checkpoint taken during a serious incident could not be restored at all.
- The route map covered the fuel gauge, the departure panel sat under the tutorial offer, and the use-key prompt
  covered the next-stop sign.
- The player build's smoke run stopped in the depot.
- A destroyed game left its bus world behind in another scene, with the cabin colliders standing at the origin. Two
  platform physics tests, which run there, failed in full runs and passed when run alone. A test now covers it.

## Test results

Run on the owner's PC on 2026-12-31, Unity 6000.4.0f1, at `98668e0`, the last commit that changes code or tests;
later commits change documents and report pictures only.

| Suite | Total | Passed | Failed | Skipped | Time |
|---|---|---|---|---|---|
| Unity EditMode, whole suite | 2959 | 2955 | 0 | 4 | 263 s |
| Unity PlayMode, whole suite | 506 | 496 | **1** | 9 | 5486 s |
| Unity PlayMode, `DemoGatesPlayModeTests` alone, afterwards | 4 | 4 | 0 | 0 | 85 s |
| `Tools/Validation/run_all.py --tier full`, at `3961586` (documents added) | 76 checks, 1904 .NET tests | 75 checks, 1903 tests | **1** | 0 | 441 s |
| `Tests/Save.DotNet` alone, afterwards | 78 | 78 | 0 | 0 | 25 s |

Commands: `Tools/Build/run_unity.ps1 -Mode editmode`, `-Mode playmode`, and `-Mode playmode -TestFilter
'TerribleTransit.Game.PlayModeTests.DemoGatesPlayModeTests'`.

**The one failure is intermittent and its cause is not established.** `The_Smoke_Run_Also_Passes_On_The_Demo_Edition`
ended with "reverse: the bus could not back out". The bus had driven into a building; the run then held the brake until
the odometer counted 3 m and required the bus to be more than 1 m from where it began. It was 0.45 m away and still
moving at 8 km/h. It is assumed, not shown, that part of the counted distance was motion along the wall. The commits
since the last clean whole run do not change the bus's movement or the smoke run. The assertion was not changed.

**The failed validation check was the save system's kill test.** It kills a writing process 200 times and checks that
no save is lost or corrupted, which held. It also requires that at least 20 kills land in the middle of a write, so
that the check means something; only 8 did while the PC was also building the player. Run alone, three times,
193 to 198 kills landed mid-write with no corrupt backup.

The thirteen skips:

- `CrewMovementTests.The_Step_Allocates_Nothing`: the allocation counter does not count on this runtime.
- `ScenarioSuite.MP14_2p`, `MP14_4p`, `MP14_8p`: marked "needs Unity" in this suite.
- `LightingPicturesPlayModeTests` (5 tests): they take pictures and run only when named.
- `UiCostPlayModeTests.Interface_Cost`: runs only when `TT_UI_COST` is set.
- `UiGalleryPlayModeTests` (`Depot_Screens`, `Menu_Pages`, `Shift_Screens`): run only when `TT_UI_GALLERY` is set.

A whole PlayMode run rewrites pictures under `docs/img/` and files under `Reports/`. Those were set aside, not committed.

Earlier whole PlayMode runs also failed, and each failure was looked into:

- At `ad2b51e`, 490 of 497 passed and 3 failed: two platform physics tests and one menu picture test. The physics
  tests were hitting the left-behind bus world described above.
- At `f5ce485`, 493 of 498 passed and 1 failed: the menu picture test. The two pictures it saved showed the second
  one drawn before the canvas had moved in front of the test camera, a fault in the test's own helper. The helper now
  draws twice and checks where the canvas stands.

## Build

The build is made with `Tools/Build/owner_playtest.ps1` into `Game/Build/OwnerPlaytest/<first 8 characters of the
commit>/`, with a zip beside it. `VERSION.txt` in that folder names the commit and says whether the sources were clean.
Builds are not committed. The package in the detached worktree `D:\TerribleTransitCo\wt-verify` is made from the last
commit; it has the same game sources as `3961586c`, on which these checks were made:

- `-ttSmoke`, three times: title, level select, depot, boarding, driver's seat, driving, off the route, into a
  building, reversing, back on the road and the pause menu; all three passed with no errors.
- A plain start stayed up for 40 seconds with no errors in the log, and was then stopped.
- `-ttCityShots`: 90 views, no errors.
- `-ttPerf`: see the performance report.

## Not finished, not verified

- **Nobody has played it.** How it looks, sounds and feels, and whether it is fun, is unknown.
- The number on the cab's instrument screen is part of the model and always reads 00.
- The peak triangle count with an empty bus went up from 5.9 to 9.5 million; the cause is not known.
- Two physical PCs: multiplayer is tested on loopback in one process only.
- A real gamepad, including the new D-pad answers.
- Ragdoll pose and landing place are simulated on each machine and can differ between screens.
- Crew members do not fall.
- A client driver's own prediction does not know that the fuel nozzle holds the bus; the host's position wins.
- Resuming a checkpoint in a new process without going through the depot gives a full free tank and no litter or
  carried wear for that shift.
- The dots of the route strip are crowded on the long planned routes.
- With 40 riders the triangle count rose from 6.3 to 9.8 million; the cause has not been looked for.
- CI cannot run the Unity jobs: no self-hosted runner is registered.
- `Game/Assets/InitTestScene3032f93a-*.unity` is a temporary test scene that was committed by mistake in `9184afb`.
  It was not removed here.

## Decision left to the owner

Fuel costs money only on shifts started from the depot. The plan said levels and contracts keep a free full tank so
their balance gates do not move; the two readings differ for any level started through the depot. The behaviour was
left as implemented. At the current price fuel is about 13 % of a first-stage shift's takings and about 1 % of a
last-stage one.

## Playtest checklist

1. Start a shift from the depot; finish supplies and battery.
2. Walk the bus: pick up litter, check the five systems, refuel at the pump.
3. Leave once without doing the checks, and read the notice and the results ticket.
4. Drive carefully for two stops: nobody should fall. Brake fully with people standing: some may.
5. Drive one of the planned routes and follow the turn guide.
6. Take a night shift and answer an incident.
7. Run out of fuel once and call the delivery.
8. Look at the pavement at junctions: feet should neither float nor sink.
