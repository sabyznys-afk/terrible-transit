# Fleet expansion (EX-V)

Branch `agent/expansion/EX-fleet`, based on 473fd13. All numbers are assumed game values, not measurements.
Highest evidence rung: **implemented**. Nothing was compiled or tested.

## What existed
- Five buses with their own layout, handling profile, art, price and unlock: minibus 8.2 m, city 14.5 m,
  regional coach 11 m, highway coach 13 m, party bus 11.5 m.
- `Layout/variants/city_bus_12m.json` and `city_bus_18m.json`: comparison layouts only. The 18 m one had no
  joint, handling, poles or rails and was not in the depot.

## What was added
| | hopper | heritage | articulated |
|---|---|---|---|
| Role | narrow urban midibus | older high-floor bus, 3 door steps | 18 m, 3 doors, joint |
| Size L x W (m) | 9.2 x 2.32 | 10.6 x 2.45 | 18.0 x 2.55 |
| Seats + standing | 11 + 7 | 18 + 6 | 38 + 18 |
| Turning radius at reference point (m, computed) | 4.25 | 7.57 | 7.55 |
| Accel / brake (m/s2) | 2.9 / 5.6 | 1.7 / 3.4 | 1.8 / 4.3 |
| Top speed (m/s) | 19 | 20 | 21 |
| Tank / fuel factor | 80 / 0.72 | 130 / 1.4 | 250 / 1.55 |
| Price / stage / rank | 2200 / 0 / 3 | 900 / 0 / 2 | 9500 / 2 / 7 |
| Wear: engine, tyres, brakes, door, lights | 1.0 1.25 0.9 1.1 1.1 | 1.5 1.0 1.6 1.3 0.8 | 1.15 1.35 1.25 1.3 1.0 |
| Scenario lines (intended, unverified) | all three | all three | all three |

Files:
- `Tools/Layout/make_fleet_layouts.py` writes `Game/Assets/Layout/{hopper,heritage,articulated}_bus_layout.json`.
- `Game/Assets/Scripts/Fleet/` (new assembly): `VehicleSpec.cs` (specs, handling profiles, `FleetCatalog`),
  `Articulation.cs` (rear section follows the joint).
- `Tests/Fleet.DotNet/`: crew walking checks, spec and layout agreement, driven turning circle, braking,
  joint, scenario and downtown route drives.

Greybox only: layout data, no models, no Blender work, no prefabs.

## Test results
| Check | Result |
|---|---|
| `python Tools/Layout/make_fleet_layouts.py` | ran; placed the seat and standing counts above |
| `dotnet test Tests/Fleet.DotNet/Fleet.Tests.csproj` | **not run** (gate exit 75: test window open) |
| `unity_typecheck.py` | **not run** |
| Unity, play test | not run |

To run:
```
bash D:/TerribleTransitCo/phase2/gate.sh dotnet test Tests/Fleet.DotNet/Fleet.Tests.csproj -m:2 -nr:false -p:UseSharedCompilation=false
bash D:/TerribleTransitCo/phase2/gate.sh python Tools/Validation/unity_typecheck.py --refs D:/TerribleTransitCo/swarm/refs/a --out D:/TerribleTransitCo/phase2/tc-fleet
```
Expect to fix things on the first run: compile errors, crew reachability in the new interiors, and whether the
18 m bus fits the planned and downtown routes are all open. If a line fails for a bus, that is a finding:
remove it from that spec's `Scenarios` and record why. Do not loosen the test.

## Integration notes (files owned by others)
1. **Identity.** `BusType` is frozen, so each new bus reports a `BaseType` (hopper: Minibus; others: CityBus).
   Everything that does `HandlingProfiles.For(type)`, `FuelTable.Of(type)`, `BusLoad.For(type)` or
   `Game.BodyOf(type)` must look the bus up by id (`FleetCatalog.ById`) first.
2. **Depot** (`DepotState.cs`): append (never insert; the index goes over the wire) one `DepotBus` per spec, with an
   id field used for lookup, `BodyScaleZ = LengthM / 12.4f`, `Placeholder = true`, and name and note strings in
   en and cs. `DepotHall` bay widths and lengths need a look for the 18 m bus.
3. **Garage** (`Meta/Garage.cs`): `ShopItem(spec.ItemId, Cash, spec.Price, spec.MinStage, spec.MinRank, ...)` plus
   `economy.item.<id>` strings. Ownership is by item id, but `SelectedBus` is a `BusType`: selection and save
   need the id (save format change). Prices have not been through the economy simulation.
4. **Scene and build** (`BuildScript.cs`, `DemoGame*.cs`): a body per spec with `spec.LayoutFile`. Until art exists,
   draw the greybox or a scaled city prefab; the interior shown must match the layout the crew walks.
5. **Driving** (`Sim`): `BusRouteFollower.ForProfile(route, spec.Handling)`. For the articulated bus the follower
   still collides as one rigid box; to play it as articulated, step `Articulation` from the follower's pose and
   collide with `FrontBox` and `RearBox`, replicate the rear yaw (or recompute it on clients), and bend the model.
   The crew interior stays one rigid cabin.
6. **Routes** (`DemoGameScenario.cs`): offer a scenario only when `spec.MayServe(id)`; plan with the spec's handling
   and layout size.
7. **Fuel, damage, capacity**: build `FuelSpec(TankLitres, FuelFactor, EmptyKg)`; multiply damage amounts with
   `spec.Wear(system, amount)`; use `BusLoad.Of(Seats, Capacity)`. 56 riders exceeds what the passenger crowd
   budget was tuned for (city bus 26): check performance and level balance.
8. **Checks**: add `dotnet_test("fleet-dotnet", "Tests/Fleet.DotNet/Fleet.Tests.csproj")` to
   `Tools/Validation/run_all.py`.
9. **Art**: a recipe entry in `ASSET_PIPELINE_RECIPES/city_bus_14m5/layout.py` per bus can read these layout files
   (`axles` and `joint` keys included).
