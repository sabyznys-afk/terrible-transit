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

## Open
- The two `EveryAcceptedRouteTakesTheBus("highway", …)` failures.
- Autopilot runtime: about 30 s of stepping per seed. This is a performance question for the performance report.
- Unity has not compiled this branch yet (Milestone A, next step).
