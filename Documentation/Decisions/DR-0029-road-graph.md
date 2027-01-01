# DR-0029 — A road graph over the city's streets, scenario routes and navigator instructions

Date: 2026-12-29 · Audit items: P-10 and the first half of P-11 · Status: engine-free code with .NET tests; Unity compiles it. **Nothing in the game calls it.** Not seen by anyone.

## What existed (read in code)

| Piece | Where | What it does |
|---|---|---|
| Route | `Routes/RouteSource`, `ChunkData`, contract `IRouteSource` | One ordered line of 150 m chunks with stops. The bus, the shift, the timetable, the minimap and the crowd all read it |
| Streets | `CityGen/CityPlan.Roads` | Polylines with width and name: the masterplan's arterials, district and zone streets, and the route's own street |
| City | `CityGenerator.Generate(config, routeLine, stops)` | Built around one line. A different road folder rebuilds the city (`DemoGame.ApplySelection`) |
| Lines in the depot | `DepotCatalog` | Cuts of one road (full, short, express), plus one per extra route folder |
| Free driving | `FreeRoamCity.Build`, `BusFreeRoam` | The bus may already leave the line; stops are served in any order from any side |
| Navigator map | `Stations/NavigatorMap` | Projects a distance onto a list of nodes in route order |

## Why this is not a second route system

`IRouteSource` is a sequence, so it cannot hold a choice of streets, and baking more chunk folders would give each its own city. The graph therefore sits **under** the existing route: it reads `CityPlan.Roads`, adds no geometry, and its result is an ordinary `RouteSource` (`RoadScenarioDrive.Source`). Everything that consumes a route keeps its interface.

## What was built

| File | Contents |
|---|---|
| `CityGen/RoadGraph.cs` | Junctions and street pieces from the roads; T junctions joined; same numbering for the same roads in any order |
| `CityGen/RoadPlanner.cs` | Seeded choice of a route for a scenario; right-hand lane with rounded corners (15 m, never under 12 m); no U-turn, no lane twice, no corner over 135 degrees |
| `CityGen/RoadScenarios.cs` | Three scenarios from the current start: `old_town`, `north_run`, `east_side` (five calls each) |
| `CityGen/TurnGuide.cs` | The navigator's instructions: kind, distance along the route, street name; `Next`, `Spoken`, `Key`, English text for tests |
| `Game/RoadScenarioDrive.cs` | Route to chunks; "does the bus fit" from the free-driving collision world |
| `Tests/RoadGraph.DotNet` | The tests |

Test command (Release is several times faster):

```
dotnet test Tests/RoadGraph.DotNet/RoadGraph.Tests.csproj -c Release
```

It is **not** listed in `Tools/Validation/run_all.py`; adding it is one line there.

### Results in .NET

The game's own city: `city_manifest.json` seed and prefab catalogue, built around `RouteA_DowntownLoop` (the plan hash in the test equals the manifest's, `cd30cfee4d9da577`). The bus is a model: 14.5 m by 2.55 m, wheelbase 7.4 m, 32 degrees of lock (assumed values).

- 928 junctions, 1373 street pieces, 82.7 km, all connected.
- With 0.5 m of room asked on each side: 2522 of 2746 street directions are clear; 1417 of 2314 corners of 45 degrees or more take the bus; 473 places for a stop.
- The free-driving autopilot drove seeds 1 to 3 of each scenario at 3.5 m/s with no contact and no "back to the road". Routes of about 4 to 7 km.
- Seeds 1 to 100 of each scenario all produce a route.
- Planning on this PC: graph about 0.2 s, first route 0.6 to 1.2 s (every corner is checked once), later routes under 0.05 s.

Two faults the drive test caught, both fixed: with no side room the autopilot hit signal posts at a river bridge corner; a small bend in a street 11 m past that junction had squeezed the corner to about 5 m radius.

### Limits of the choice

- Greedy, one call at a time, 24 tries; no backtracking. `Plan` returns null when it fails, so the caller needs a fallback (the first route).
- `east_side` needs legs up to 2.2 km because the river and the railway have few crossings.
- Scenario areas and leg lengths were set on paper. Nobody has judged whether the routes are sensible or fun. There is no time limit for them.
- Determinism was tested between two builds in one .NET process, not between two PCs or under Unity's runtime. Host and client run the same binary, and costs are compared in whole decimetres, but compare `PlannedRoute.Hash` anyway.
- A route may run beside itself in the opposite lane (3.5 m apart); see step 6.

## Integration steps left

1. **Offer the scenarios** — `Game/DepotState.cs`: a `Scenario` id on `DepotRoute`; append entries in `DemoGame.BuildLines` after the existing lines (the line index goes over the wire and must not move). Name and note rows in both string tables.
2. **Plan when the line is chosen** — `DemoGame.ApplySelection`: for a scenario line keep road 0 as the built city, call `EnsureRoamWorld()` first (`DemoGameFreeRoam.cs`), then
   `new RoadPlanner(RoadGraph.Build(_city.Plan.Roads), new PlannerOptions { PathFree = RoadScenarioDrive.PathFree(RoamWorld) }, _city.Plan.Landmarks, _city.Plan.Masterplan).Plan(scenario, seed)`, `_route = RoadScenarioDrive.Source(planned)`, `FindStops()`.
   Keep the `RoamWorld` built from the **base** road line: built from the scenario line it would silently drop solids along it.
   The fit check always uses the city bus size, so that the route does not depend on who measures it. The other depot buses are shorter by their layout files but their driving was not tested; the unused 18 m layout variant is longer and is not covered.
3. **A shared seed** — `ShiftStartParams.ShiftSeed` is 1 today (`NetPlay.cs` start call, `DepotState.ToShift`). `DemoGame.ShiftSeed` comes from each machine's own company, so it must not choose the route. The host picks the seed and sends it; `DemoGameNet.NetStamp` / `OnNetResync` carry it and the route hash (wire version bump). `Recovery/ShiftCheckpoint` stores the line index but no seed: it needs the seed (checkpoint format bump).
4. **Stops in the street** — shelters, signs and bay paint are built in `DemoGame.BuildStreet` for the base line only (`CityWorld.PlaceStops`, `Signage.Plan`, `StreetDetail.Plan`). Add a method that re-places them for the scenario's stops and rebuild the `RoamWorld` with those `StopSite`s. The plan was made without those shelters, so check `planned.Line` with `PathFree` on the new world. No check yet that a shelter has room at a chosen stop, especially on 7 m streets. Waiting passengers already follow any route (`RouteScenery.Point`).
5. **Levels** (only if a level uses a scenario) — `LevelTable` legs carry fixed length and stop counts (`LegFacts`); they would come from `PlannedRoute.LengthM` and `Stops.Count`. `Timetable.ForLeg` takes any stop distances. The balance gate has not seen scenario legs.
6. **Navigator** — `TurnGuide.Next(planned.Turns, BusDistance, out metres)`, shown to `StationId.Navigator`; add the `nav.turn.*` strings. A client needs the planned route (step 3) and a map: `DemoGameFreeRoam.NewRoam` creates `FreeRoamHud` on the host only; `FreeRoamHud.SetLine` already draws any route.
   Solo: the same line on the driver's screen, or a map key at the front seat.
   **No re-routing yet:** after a wrong turn the instructions still follow the planned line, and free driving's nearest-point search can jump ahead where the route doubles back. Re-routing is a search from the arc under the bus to the next stop (`RoadPlanner.Search` does this but is private).
7. **Other users of the line** — `CityLife` (walkers and oncoming cars) follows `_route`; check what it places where the route crosses or runs beside itself.

## What the city geometry needs before a turn looks drivable

The fit check knows only the **solids** of the collision world. Kerbs and pavements are not solid, so "fits" does not mean "stays on the asphalt".

- A 15 m lane radius at a right-angle corner passes about 6 m from the point where the two lanes would meet. On all but the widest streets a right turn therefore takes the bus over the pavement corner that is drawn today (worked out from the geometry, not seen in the game). Needed: rounded kerbs and asphalt aprons of roughly 10 m radius at junctions (`Game/CityGround.cs`: `Roads`, `RouteRoad`, `Blocks`), with trees, posts, benches and pedestrians kept off the apron (`StreetDetail`, `CityGenerator.PlaceProps`).
- 897 of 2314 corners are refused today. The blocked street pieces seen while developing this were mostly local streets (historic, outskirts, riverside): furniture, parked cars or buildings close to the lane. Chamfered corner buildings and no parking near junctions would open more. Which solid blocks which corner has not been counted.
- Junctions on the route have no lane markings, give-way rules or signal logic for a turning bus.
- 7 m streets leave 0.5 m between the bus body and each side of its lane: passable in the model, likely tight with a player at the wheel.

## Addendum (QO-ROADS): the carriageway and the whole body of the bus

- `CityGen/Carriageway.cs` is the one shape of the paved road: streets at their width, short links, and rounded kerbs at junctions (10 m radius, assumed; smaller where a building or the river is in the way). Road mesh, ground height, street furniture, signs and the planner read it. Kerbs are still not solid.
- `CityGen/BodyTrack.cs`: the middle of the bus follows the line and its rear axle trails it, a distance per profile (`HandlingProfile.RearAxleM`, assumed).
- `RoadPlanner` picks a lane connector for each corner (radius and how far to move off the lane on the way in and out) and takes the corner only if the body, with 0.1 m to spare, stays on the carriageway and out of the opposing lane.
- `CityGen/SweptPath*.cs` is a developer report on a different model (front axle on the line). Its corner counts do not describe what the game drives.
- Model results only (.NET, free-driving autopilot). Not seen in Unity or driven by a person. The measured figures for the change are in its commits and in `Tests/RoadGraph.DotNet/FootprintTests.cs`.

## Addendum (QO-LANE): the lane rule and the buses not offered a line

- Owner's rule: no route is accepted on which a bus touches a kerb, the opposing lane or a building, or needs more steering than it has. `RoadPlanner` checks every corner, every street and the whole finished route.
- `CityGen/LaneRule.cs` says what the opposing lane is. A junction's mouth reaches 5 m beyond the kerb line of the crossing street (stop lines behind the pedestrian crossing); no lanes are marked inside it, and the drawn centre lines stop there. This definition is a decision to confirm.
- Only the minibus is offered the three generated lines. City bus, regional coach, highway coach and party bus are listed in `RoadScenarioDrive.NotOffered`: they cannot turn between two-lane streets of 7 to 10 m without using the other lane.
- Measured in trials with the model (not committed): deeper mouths (16 m) and 18 m kerb radii give the party bus and regional coach two lines each and the city bus and highway coach none. Kerb radii were not changed, since widening short of that gives no bus a line. Streets wide enough for long buses would be a change to the masterplan.
- Kerbs are still not solid: a player can drive over one.
