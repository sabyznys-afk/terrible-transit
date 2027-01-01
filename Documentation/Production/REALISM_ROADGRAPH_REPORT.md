# Road graph reliability (Milestone A, priority one)

Branch `agent/phase/realism-physics-gameplay-overhaul`, base `9184afb`.
Evidence rung: **automated tests run on this PC (.NET, no Unity)**. Not Unity-compiled, not played.

## What was reproduced
- `RoadGraph.Tests.csproj` (full suite, 61 tests) run with a 90 s inactivity limit: the test host was killed during
  `CityRoadTests.TheAutopilotDrivesTheRouteWithoutTouchingAnything("east_side")`, after seeds 1 and 2 had printed.
- A temporary instrumented copy of the same loop (planner, then `BusRouteFollower` stepping, with progress output)
  finished seed 3 in 104,763 ticks, `AtEnd = true`, `Returns = 0`, about 29 s of stepping per seed.
- **Conclusion: no infinite loop was found.** The "hang" was a slow test (about 1 min 40 s for `east_side`) killed by the
  90 s inactivity limit I had set. The planner alone returns each seed in under 1.2 s.
- The planner's loops were read: `LargestLoop` (Tarjan), `Search`, `WayBack`, `MakeRoom`, `Plan`. Each terminates on
  the inputs tested. The unbounded `for (s; ; s += 0.75)` loops in `RoadScenarioDrive.Stops` and `PathFree` never end
  if a route line has a NaN or infinite length.

## Changes
- `Game/Assets/Scripts/Game/RoadScenarioDrive.cs`: `Stops` throws `ArgumentException` and `PathFree` returns `false`
  when the line length is not finite (or is 10,000 km or more). Finite routes are unaffected (4 added lines).
- `Tests/RoadGraph.DotNet/PlannerTerminationTests.cs` (new, 5 tests): dead-end only line, disconnected street,
  stop outside the streets, way back from a dead end, way back on a cyclic grid. Each call must return within 60 s.

## Results (this PC, .NET 8 test host)
The result files are logs kept on this PC only; they are not committed. `run_all.py` was not run.

| Run | Result | File |
|---|---|---|
| Full RoadGraph suite after guard | 59 passed, 2 failed (both `EveryAcceptedRouteTakesTheBus("highway", …)`) | `Reports/realism/roadgraph_full_after_guard.txt` |
| Same two highway cases on the **original** `RoadScenarioDrive.cs` (`HEAD`) | the same 2 fail ("touched something: seed 1 / seed 2") | `Reports/realism/baseline_scenario_bus.txt` |
| `PlannerTerminationTests` (new) | 5/5 passed | `Reports/realism/termination_tests_guarded.txt` |

The two highway failures predate this work. My guard does not change them. They are an open route/bus contact problem
and are **not fixed** here.

## Follow-up, 2026-12-31: the highway coach fix checked

Evidence rung: **automated tests run on this PC (.NET, no Unity)**, seeds fixed, footprint = the game's collision box.

| Run | Result |
|---|---|
| Full RoadGraph suite (Release) on `ad2b51e` | 67/67 passed |
| Autopilot, 5 buses x 3 scenarios, seeds 1-3 (highway 1-10): 66 routes | 66 clean: no touch, no return, all arrived |
| Highway coach with the old comfort slack 0.75 m: 30 routes | 6 failed (old_town seeds 1, 4, 7; east_side seeds 2, 5, 7), 2443 touch ticks, 1 return |
| Highway coach with the current slack 2.5 m: the same 30 routes | 0 failed |

- The fix is a wider turn radius for the coach only, not a looser tolerance: for the other four buses the computed radius
  is the same with either value (`TheWiderComfortSlackChangesOnlyTheHighwayCoach`).
- `TheCoachDrivesTheRoutesThatOnceCaughtIt` keeps old_town seed 4 and east_side seed 5 in the suite.
- The suite now builds optimised. Unoptimised it took about 15 minutes; optimised, 6 minutes for the 67 tests.
- The measuring runs are `[Explicit]`: `HighwayFitTests.Measure` and `HighwayFitTests.Overrun`.

## Found: buses cross kerbed pavement at some corners

Pavements and kerbs are **not solid** in this game, so no test above can see this. `HighwayFitTests.Overrun` walks the
planned line with the bus body and marks body corners that are more than 0.3 m off every carriageway and on the first
route's raised pavement (city and highway buses, seeds 1-3, all three scenarios).

- 17 of 18 routes cross it, for up to 27 m of a 3 to 8 km route, by at most 2.3 m.
- Most of these are corners where the bus turns into a side street: the opening in the pavement would have to be about
  1.4 to 2.8 m wider. A few (east_side, north_run) are 10 to 15 m from any side street, on the route street itself.
- This is older than the coach fix (the city bus, whose radius did not change, does it too).
- **Not fixed.** Flush paved corners or a planner line that stays in the lane would change the city or the routes; this
  is the owner's choice. This is a measurement on the planned line, not on the driven path.

## Open
- The kerb crossings above.
- Autopilot runtime: about 25 to 30 s of stepping per route.
