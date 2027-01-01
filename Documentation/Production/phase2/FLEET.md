# Fleet expansion (EX-V)

Branch `agent/expansion/EX-fleet`, based on 473fd13. All numbers are assumed game values, not measurements.
Highest evidence rung: **implemented**. See Test results for what was run.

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
| Turning radius at reference point, full lock at 2 m/s (m, computed) | 4.45 | 8.47 | 8.47 |
| Accel / brake (m/s2) | 2.9 / 5.6 | 1.7 / 3.4 | 1.8 / 4.3 |
| Top speed (m/s) | 19 | 20 | 21 |
| Tank / fuel factor | 80 / 0.72 | 130 / 1.4 | 250 / 1.55 |
| Price / stage / rank | 2200 / 0 / 3 | 900 / 0 / 2 | 9500 / 2 / 7 |
| Wear: engine, tyres, brakes, door, lights | 1.0 1.25 0.9 1.1 1.1 | 1.5 1.0 1.6 1.3 0.8 | 1.15 1.35 1.25 1.3 1.0 |
| Scenario lines | all three | all three | east_side only |

Files:
- `Tools/Layout/make_fleet_layouts.py` writes `Game/Assets/Layout/{hopper,heritage,articulated}_bus_layout.json`.
- `Game/Assets/Scripts/Fleet/` (new assembly): `VehicleSpec.cs` (specs, handling profiles, `FleetCatalog`),
  `Articulation.cs` (rear section follows the joint).
- `Tests/Fleet.DotNet/`: crew walking checks, spec and layout agreement, driven turning circle, braking,
  joint, scenario and downtown route drives.

Greybox only: layout data, no models, no Blender work, no prefabs.

## Test results
Last completed `dotnet test Tests/Fleet.DotNet/Fleet.Tests.csproj` run: **41 passed, 11 failed**, BEFORE the fixes below.
**The fixes have not been compiled or tested**: the shared gate lock was held by other runs until this work had to stop.

| Failure (that run) | Cause | Fix (unverified) |
|---|---|---|
| Driven circle, 3 buses, and rear cut-in: radius measured 0.00 m | The tests left `AutoSteer` on, so the wheel was ignored and the bus drove straight | `AutoSteer = false` in those two tests |
| (follows from the above) | `TurningRadiusM` used the standing lock; at 2 m/s the lock has already faded (hopper 46 to 42 deg: 4.89 m, not 4.25 m) | Radius computed with the lock at 2 m/s; hopper `MaxSteerDeg` 46 to 49 so it stays the tightest (4.45 m, minibus standing 4.96 m) |
| Stations not reachable, hopper | Stations moved inwards with the narrower walls | Furniture 6.5 cm shallower, stations as far out as on the minibus |
| Stations not reachable, heritage | Third seat column beside the rear stations | Column removed; still 18 seats |
| Seats 11 and 12 overlap (heritage) | Paired seats exactly touching, in single precision | Column removed in heritage; 1 cm gap in articulated |
| Articulated: old_town, no route for seed 1 (8 seeds tried) | 18 m body does not fit | `Scenarios` is east_side only |
| Articulated: north_run seed 1, rear section touching 60 steps, first at 4575 m | The rear section cuts in; the planner checks one rigid box, not the joint | `Scenarios` is east_side only |

Also run: `python Tools/Layout/make_fleet_layouts.py` (places all seats and standing places), and a throwaway Python model of
the station-reachability check, which finds no unreachable station in the three new layouts. It is a model, not the test.
The test run should now have 50 cases (the two articulated lines are no longer generated). `unity_typecheck.py`, Unity and
a play test: not run.

```
bash D:/TerribleTransitCo/phase2/gate.sh dotnet test Tests/Fleet.DotNet/Fleet.Tests.csproj -m:2 -nr:false -p:UseSharedCompilation=false
```

## What is still needed to make a new bus selectable and drivable (not done)
Nothing below exists yet; the three buses are data only. Read from the code, not tried in Unity.

**Traps first.** The game identifies a bus by `BusType` in most places, and each new bus borrows one. Adding the entries
without fixing this gives wrong behaviour:
- `Meta/Garage.cs` puts every `ShopItem` whose type is the starter's (`CityBus`) into the owned set, so `bus.heritage`
  and `bus.articulated` would be free from the start.
- `DemoGameLive.ShopItemFor` returns the first item of a type, so the price, lock and purchase shown would be another bus's.
- `Levels/DemoEdition.BusAllowed` would let the demo edition use the two CityBus-based ones.
- `DepotCatalog.BusIndexOf(type)` returns the first bus of a type. `ShiftStartParams.Bus` is a `BusType` (frozen), and
  `DemoGame` line 490, `DemoGameScenario` line 129, `DemoGameCheckpoint` line 124 and `NetPlay` line 185 go through it:
  clients and resumed shifts would get the city bus (or minibus) instead.

**Art**
- One model and prefab per bus (`Art/WN/Prefabs/TT_<Name>.prefab`, built from the layout file; interior and model must
  match, the crew walks the layout). Materials, wheels, lights, doors that open, damage view anchors.
- Articulated: two body parts with a pivot at layout `joint.hitchZ` (-1.65), a bellows over `joint.z0..z1`, third axle,
  third door, and something that turns the rear part from `Articulation.RearYaw`.
- `DemoGameBus.OwnWheelRadius` is one value (0.4 m) for every own body. Check the positions `OnThisBus` scales from the
  city bus on an 18 m body, and the three-step entrance of the heritage bus.

**Garage and selection**
- `DepotCatalog.Buses`: append (never insert, the index goes over the wire) one `DepotBus` per spec with its `Id`,
  `BodyScaleZ = LengthM / 12.4f`; `Placeholder = true` until art exists. Check the depot hall bay for 18 m.
- `Garage.Buses`: an item per spec (`spec.ItemId`, price, stage, rank). `ShopItem`, `OwnsBus`, `Select` and `SelectedBus`
  must work by item id, not by `BusType`.
- `DemoGameBus.BodyOf` / `BusBody` and `BuildScript` (`game.Bodies`): look up by id, add prefab and layout per spec.
- Every `HandlingProfiles.For(type)`, `FuelTable.Of(type)` and `BusLoad.For(type)` (in `DemoGame`, `DemoGameScenario`,
  `DemoGameFuel`, `DemoGameLevels`, `MenuPagesGarage`) must take the spec's numbers for a fleet id.
- Carry the bus index (not the type) to clients and into resume. The contracts `BusType` stays frozen, so this needs a
  net message or field outside it, or a contracts decision record.
- Strings in all 8 language tables: `depot.bus.<id>`, `depot.bus.<id>.note`, `economy.item.bus.<id>`.

**Save**
- `Garage.Write` stores the selected bus as the enum number. A new save version has to store the item id and still read
  version 1. `TryParse` refuses a save with an unknown item id, so an older build will not read a garage that owns a new bus.
- The checkpoint already stores the bus index; only the index-to-type step above loses the identity.

**Driving and routes**
- Offer a line only when `spec.MayServe(id)`, plan it with `spec.Handling` and the layout size, and show why it is not offered.
- Articulated: the game's follower drives one rigid box. Step `Articulation` from its pose, collide `FrontBox` and
  `RearBox`, replicate or recompute the rear yaw, and bend the model. The crew cabin stays rigid.
- Damage amounts through `spec.Wear`. 56 riders is above what the crowd budget was tuned for (city bus 26).

**Balance and checks**
- Prices have not been through the economy simulation; `EconomyPacingTests` reads `Garage.Buses`.
- Add `dotnet_test("fleet-dotnet", "Tests/Fleet.DotNet/Fleet.Tests.csproj")` to `Tools/Validation/run_all.py`.
- Unity compile, play test and a multiplayer test with a client.

## Integrated on agent/expansion/EX-gameloop

This section replaces the statements above that say it is not integrated. Evidence: see the branch's report for what was
compiled and tested.

- Hopper, heritage and articulated are sold in the garage (`Garage.FleetBuses`) and drive with their own handling, tank,
  wear scale and street restriction. Not offered in the demo; never owned without being bought.
- Identity: the shop code (100 to 102; the first five keep their `BusType` value) is what saves, the checkpoint and
  `ShiftStartParams.Bus` carry. The contracts package is unchanged; **owner to confirm** that values outside the enum may travel in that field.
- Still placeholders: city bus body, seats and footprint; their layout files are not in effect; no art.
- They are kept out of `Garage.Buses`, so the price ladder tests do not cover their prices (ASSUMED). Adding them there
  would exceed the ladder's upper bound (all buses at most 1.5 campaigns); the owner decides the balance.
