# Terrible Transit: environment expansion report (2026-12-15)

Branch `agent/G/G06-district-diversity`. It is **not merged into `main`**: it builds on the unmerged city branch
`agent/G/G01-visual-renaissance`, whose art is still a **candidate** that the owner has not approved.

## 1. Audit of what already existed

The city branch already generated a city around the one bus route from a seed: historic, commercial, business,
residential and suburban districts, heavy industry and freight yards, a river, a railway viaduct, eight parks,
fifteen monuments and forested hills outside the boundary. It was built on rather than replaced.

What was missing or weak:

| Gap | Addressed now |
|---|---|
| No retail park, business park or car parks | yes |
| No bus station or depot | yes |
| No woodland inside the city, no green belts between districts | yes |
| City edge a straight rectangle | partly: woods soften it, the outer roads are still straight |
| Park vegetation repetitive (identical round trees, tent-like willows) | **no** |
| About half of the named stops do not show their monument | **no** |
| Scenery only: no colliders, nothing to hit or move | **no** |
| No roundabouts, tunnels or roadworks on the driven route | **no** |

## 2. What was added

New zone kinds in the masterplan (`Masterplan.cs`), planned and meshed by `CityGen/Hubs.cs` and `HubsMesh.cs`,
drawn through the existing tile, level-of-detail and night-lamp system in `Game/CityWorld.cs`.

| Zone | Where | Area | Contents |
|---|---|---|---|
| Nákupní park Východ | east of the business district | 5.0 ha | large stores, small shops, car park with planted strips, sign, trolley bays |
| Kancelářský park | south of the river | 6.2 ha | office pavilions on lawns, car rows, tree avenue |
| Autobusové nádraží | beside the route, by Central Station | 0.6 ha | sheltered platforms, buses in bays, waiting hall with clock tower |
| Vozovna | by the start of the route | 2.9 ha | shed, ranks of parked buses, fuel canopy, office, fence and gate |
| Seven woods and green belts | north, west, east, south-west | 53 ha | stands of spruce, pine, oak and birch, paths, clearings |

Buses cannot park in or drive through any of these: the simulation has a single lane-based route, and the new
areas are scenery around it.

Side effect: the zones take land from the grid, so buildings fell from 4 431 to about 3 300 (seed 10001).

## 3. Before and after

Same cameras, same seed. "Before" is the city branch merged with `main`, with only the new camera list added.

| | Before | After |
|---|---|---|
| Whole city | ![](docs/img/environment/before_aerial_masterplan.jpg) | ![](docs/img/environment/after_aerial_masterplan.jpg) |
| From far off | ![](docs/img/environment/before_aerial_far.jpg) | ![](docs/img/environment/after_aerial_far.jpg) |
| Retail park | ![](docs/img/environment/before_retail_park.jpg) | ![](docs/img/environment/after_retail_park.jpg) |
| Business park | ![](docs/img/environment/before_business_park.jpg) | ![](docs/img/environment/after_business_park.jpg) |
| Bus station | ![](docs/img/environment/before_bus_station.jpg) | ![](docs/img/environment/after_bus_station.jpg) |
| Bus depot | ![](docs/img/environment/before_bus_depot.jpg) | ![](docs/img/environment/after_bus_depot.jpg) |
| City forest | ![](docs/img/environment/before_forest_city.jpg) | ![](docs/img/environment/after_forest_city.jpg) |
| Green belt | ![](docs/img/environment/before_green_belt.jpg) | ![](docs/img/environment/after_green_belt.jpg) |

The other districts (from the city branch, unchanged in design):

| Industrial | Park |
|---|---|
| ![](docs/img/environment/after_industry_logistics.jpg) | ![](docs/img/environment/after_park_central.jpg) |

| Suburb | Downtown |
|---|---|
| ![](docs/img/environment/after_district_suburban.jpg) | ![](docs/img/environment/after_district_business.jpg) |

| Rural edge | Driving (game camera) |
|---|---|
| ![](docs/img/environment/after_forest_edge.jpg) | ![](docs/img/environment/after_game_chase_camera.jpg) |

## 4. Performance (measured)

Player build, Ultra, Direct3D12, RTX 4060, i5-12400F, 1920x1080, 30 s driving with 40 passengers. One run per
case, other programs running. No weaker machine was available; load time and GC per frame were not measured.

| | Median | p95 | p99 | Max | Triangles | SetPass | Memory |
|---|---|---|---|---|---|---|---|
| Before | 9.01 ms | 10.0 ms | 10.73 ms | 22.05 ms | 4 758 681 | 96 | 223 MB |
| After | 8.97 ms | 10.0 ms | 10.74 ms | 23.67 ms | 4 663 139 | 96 | 230 MB |

## 5. Tests

Run locally on the final code:

- City generator tests (.NET): 170/170 before the three visual fixes; the 9 zone and manifest tests passed again after them.
- Unity compile clean; PlayMode 161/161; Windows build succeeds.
- `Tools/Validation/run_all.py`: 7/7, including 52 contract tests.
- Unity EditMode was not rerun on this branch.

New tests (`Tests/CityGen.DotNet/HubTests.cs`): every new zone exists and holds its contents, nothing leaves its
zone, overlaps another solid thing, stands in a landmark or comes within 5 m of the route, the same seed gives the
same layout, and each level of detail is cheaper than the one before. The city validator passes for seeds 10001,
7, 424242, 99 and 2026.

Found and fixed while testing: the woods first split the street network into 25 parts (they now have edge roads);
buses were parked into the old water tower (the depot yard now keeps clear of it); the retail car park was one uniform field of cars.

Not tested: playing by hand, night and rain views of the new zones, two computers. Multiplayer code is unchanged;
every machine builds the same city from the same seed.

## 6. Known problems

- The woods are bounded by straight roads and read as blocks from the air.
- Office pavilions are too alike; the business park is still sparse.
- Buses in the station and depot are simple boxes, weaker than the player's bus.
- Everything is scenery: no collision, no interaction.

## 7. Recommended next milestone

Owner review of the city branch, then merge it into `main`. After that, make the environment playable: knockable
props and roadworks on the driven route, with colliders and replication, so the world affects the bus.
