# Routes and transit network (EX-R, expansion phase 2)

Branch `agent/expansion/EX-routes`, based on `473fd13`.

**Evidence rung: automated tests passed for the data, the planner and the autopilot drives. Not integrated.** The three new
lines cannot be chosen in the game yet: that needs changes in files another team owns (below). Unity was not started, and
nobody has driven or seen these lines.

## What already existed

- Road graph and seeded planner (DR-0029): `CityGen/RoadGraph.cs`, `RoadPlanner.cs`, `TurnGuide.cs`, `RouteGuide.cs`.
- Three generated scenarios (`old_town`, `north_run`, `east_side`), a different path each shift, wired in
  `Game/DemoGameScenario.cs`; `Game/RoadScenarioDrive.cs` turns a plan into chunks and places the stops.
- Eight authored lines on fixed roads (`Game/DepotState.cs`), 11 lines in the depot in all.
- A level timetable (`Levels/Timetable.cs`), night shift rules, road events, night incidents, an industrial district.

Not there before: a fixed line with a number, destination and its own demand, bus restriction, service times, objectives
or result.

## What was added

| File | Holds |
|---|---|
| `CityGen/TransitLine.cs` | Line, stop, service pattern and objective types |
| `CityGen/TransitLines.cs` | The three lines |
| `CityGen/TransitService.cs` | `TransitTimetable`, `ServiceRun` / `ServiceReport` (statistics, objectives, stars), `LineInfo` (screen data) |
| `Game/TransitNetwork.cs` | Plans a line for all its buses at once; keeps bodies off the first road's raised pavement |
| `Game/TransitShift.cs` | A `DemoShift` with the line's per-stop demand; the night line's incident list |
| `Tests/RoadGraph.DotNet/TransitLineTests.cs` | Drives every line with every allowed bus, and the rest below |

Changes to existing files: `RoadGraph.Tests.csproj` compiles the new glue and the files `DemoShift` needs;
`HighwayFitTests.CarriagewayMap` went from private to internal so the new test can use it. No game file that existed
before was edited, and the wire format is unchanged. `RoadPlanner.cs` and `RouteGuide.cs` are unchanged.

## The lines

| | X1 Downtown Express | 24 Suburban Connection | N7 Industrial Night Line |
|---|---|---|---|
| Destination | West Ring | Na Hurce | Freight Yards |
| Length | 3.80 km | 3.46 km | 3.04 km |
| Stops | 11 | 4 | 6 |
| Mean stop spacing | 345 m | 862 m | 504 m |
| Turns per km | 5.0 | 3.8 | 3.0 |
| Mean waiting per stop (line data) | 6.5 | 2.7 | 1.1 |
| Buses | city, mini | city, mini, regional | city, mini, party, regional |
| Timetable journey (assumed speeds) | 14.6 min | 8.2 min | 8.2 min |
| Service | 06:00-22:00, every 10 min, 5 at peak | 05:30-23:00, every 30 min, 15 at peak | 23:00-04:00, hourly |
| Own traits | tight timetable | gentle driving objectives | night, 90 m visibility, road events at 0.6, 2 night incidents |

Stops in order:

- X1: Embankment, Old Town, Old Town Bridge, Exchange Square, Exchange Needle, East Ring, Northern Boulevard, City
  Library, Republic Square, High Street, West Ring.
- 24: Eastgate, University, Pod Loukami, Na Hurce.
- N7: Works Gate, Depot Road, Logistics Park, East Sidings, Rail Yards, Freight Yards (all inside the industrial district
  rectangles of the masterplan).

All demand, speed, delay and objective numbers are design values, not measured or playtested.

## Integration notes (for the owner of DemoGame, menus and HUD)

1. **List the lines.** After `AddScenarioLines`, append one `DepotRoute` per `TransitLines.All` (append only: line indices
   go over the wire), for example `DepotCatalog.Generated(line.Id, line.Stops.Count, lengthM)`. `TransitLines.ById(Scenario)`
   then tells a fixed line from a generated scenario (ids `x1`, `s24`, `n7`). `MenuAccessPlayModeTests` expects 11 lines
   and will need 14.
2. **Plan.** In `PlanRun`, for a fixed line use the same base city, graph and fit world, and ignore the seed:
   ```csharp
   var plan = TransitNetwork.Plan(line, _basePlan, _graph, _fitWorld, id => {
       int b = /* index of the depot bus with this id */; var size = SizeOf(b);
       return new TransitBus(id, HandlingProfiles.For(DepotCatalog.Buses[b].Type), size.HalfLength, size.HalfWidth); });
   // ScenarioRun: Planned = plan.Route, Planner = plan.Planner,
   // Stops = RoadScenarioDrive.Stops(_graph, plan.Route, _fitWorld, plan.HalfLength, plan.HalfWidth)
   ```
   `Plan` returns null if the city no longer has a way through. Host and client plan the same route; the existing hash
   comparison applies.
3. **Restrict the bus.** Refuse the choice when `!line.Allows(DepotCatalog.Buses[bus].Id)`, with a message.
4. **Start position.** A fixed line does not start where the depot lines start (`line.Start`, `line.Toward`). Check that
   the bus, the walking crew and the depot hand-over work there. This was not tried in the game.
5. **Demand.** Where the shift is built (`DemoGameLevels`, `new DemoShift(...)`), use
   `TransitShift.Create(plan, seed, ArchetypeCards, BusSeatCount, BusCapacity, BusPrioritySeats)`.
6. **Road events.** Where `ShiftEvents` is built (`DemoGame.cs`), pass `(float)line.HazardIntensity` as the intensity.
7. **Night (N7).** `SealRoute` and `NightRulesNow` currently refuse night on a generated line. N7 needs the night sky and
   headlights, and fog at about `line.VisibilityM`. It does not need `NightRules` (that mode never ends at a terminus).
8. **Night incidents.** `TransitShift.Incidents(plan, seed)`; on the host, when `View.BusDistance >= AtM` and somebody is
   aboard, call `StartNightIncident(Kind, Scenario, passengerId)` once. Whether incidents present and resolve correctly
   outside a night shift was not checked.
9. **Service and result (host).** At departure `run = new ServiceRun(line, TransitTimetable.Build(line, plan.Route))`.
   `run.Arrive(stop, secondsSinceDeparture)` when a stop is served, `run.Passengers(boarded, alighted)`,
   `run.Drive(speedMps, routeDistanceM, fixedDeltaTime)` each physics step, `report = run.Finish(seconds)` at the end.
   Stars and objectives are reported only: no money or reputation is attached.
10. **Screens.** `LineInfo.For(line, plan.Route)` gives number, headsign, stops with due times and demand, service times,
    allowed buses and objectives. `RouteGuide` works unchanged with `plan.Planner` and `plan.Route`.
11. **Texts.** Add to the eight localisation tables: `depot.route.x1|s24|n7` and `.note` (if step 1 is used),
    `transit.line.<id>.name|destination`, `transit.objective.<kind>`. English texts are in `TransitLines.cs`.
12. **Clients.** A client can build `LineInfo` itself. `ServiceReport` exists on the host only; showing it to clients would
    need it replicated, which this work does not do.

## Needs from other teams

- **Signs** (`CityGen/SignageBuild.cs`, `StreetDetailMesh.cs`, not edited): nothing blocks the lines. A stop sign or bus
  destination board would want the line number and destination, available as `LineInfo.Headsign` and `LineInfo.Stops`.
  Today `ScenarioStops` draws a shelter or an unmarked flag.
- **Kerb and corner geometry:** see the next section.
- **Bus handling and `Sim/`:** nothing needed.

## Findings on the road geometry

**Raised pavement.** The first road (x = 0) has the city's only raised pavement. With a rule that no part of the body may
be on it, the planner found no route to the first call of the first drafts of X1 and N7 from the usual start (0,0, facing
north), and did find one without the rule. So the fixed lines start on other streets and cross the first road only where
another street opens the pavement. The drive tests count zero body samples on the raised pavement.

**The three existing generated scenarios do mount it.** Measured with the repository's own explicit test
(`HighwayFitTests.Overrun`, city bus and highway coach, seeds 1-3, the line itself rather than a driven bus). Nothing was
changed for them: they start on the first road, so the pavement rule would leave them without a route.

| Scenario | Worst depth onto the raised pavement, city bus (x, z) | Highway coach |
|---|---|---|
| old_town | 1.0 m (78, 562), seeds 1-3 | 1.4 m (79, 562) |
| north_run | 2.3 m (349, 1756); also (78, 562), (347, 1745) | 1.4 m (79, 562), (321, 1443); seed 2: none |
| east_side | 1.6 m (69, 662); also 1.1 m (271, 1042) | 2.3 m (270, 1041); also (79, 562), (338, 1747) |

The existing drive tests pass on these because a pavement is not solid in the free-driving world. Whoever owns kerb
collision should drive these places.

**Corners on level ground.** The body does hang past the carriageway onto ground level with it, at corners (measured by
the drive test, footprint of the collision box):

| Line | Most past the carriageway | At (x, z) |
|---|---|---|
| X1 | 3.7 m (city), 3.5 m (mini) | (-33, 644), North Embankment |
| 24 | 3.2 m | (136, 1394) |
| N7 | 2.0 m | (712, 132) |

Nothing solid is there today. **If kerbs or corner collision are added on side streets, these lines must be re-run:**
`TransitLineTests.EveryAllowedBusDrivesTheLine` drives the free-driving world of `FreeRoamCity`, not Unity colliders.

## Tests

```
dotnet test Tests/RoadGraph.DotNet/RoadGraph.Tests.csproj -m:2
dotnet test Tests/RoadGraph.DotNet/RoadGraph.Tests.csproj -m:2 --filter "FullyQualifiedName~TransitLineTests"
dotnet test Tests/RoadGraph.DotNet/RoadGraph.Tests.csproj -m:2 --filter "FullyQualifiedName~TransitLineTests.AtTimetableSpeed"
dotnet test Tests/RoadGraph.DotNet/RoadGraph.Tests.csproj -m:2 --filter "FullyQualifiedName~HighwayFitTests.Overrun"
python Tools/Validation/unity_typecheck.py --refs D:/TerribleTransitCo/swarm/refs --out .typecheck
```

Results on this PC:

- Whole RoadGraph suite: **93 passed, 0 failed, 0 skipped** (6 m 13 s).
- Unity type check with the whole `swarm/refs` folder: **62 assemblies, 0 errors**. With `refs/a` alone it fails (605
  errors): that folder has 20 DLLs and no URP, UI or NUnit, so `TerribleTransit.Game` is never reached.
- `HighwayFitTests.Overrun`: 18 measuring cases, run; numbers above.

`TransitLineTests` (24 tests, all passed): same route hash on a second build; stops in order, on their streets, in the
right-hand lane; the three lines differ in spacing, turns and demand; 9 line and bus pairs driven on the autopilot at
3.5 m/s with no touch, no put-back, arrival, and nothing on the raised pavement; line data and service times; scoring;
per-stop demand over 20 seeds; night incidents and road events.

`AtTimetableSpeed` (explicit, not in the suite): the same 9 pairs at 7, 9 and 8 m/s all arrived with no touch. The
autopilot does not brake for corners, so this says nothing about comfort or whether a person can keep the timetable.

## Not verified

- Anything in Unity: compile in the editor, rendering, stops, signs, passengers at the new start points, frame time.
- Play by a person, and every design number.
- The integration steps above; they are written from reading the code.
- `TransitShift` under Unity's runtime (it is tested under plain .NET).
- Traffic: there is no new traffic; "busy junctions" on X1 means many junctions and turns in the business streets.
