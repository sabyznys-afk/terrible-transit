# World expansion (EX-W), Phase 2

**State: implemented (commit 158fc05). Not compiled, not tested, not seen in Unity.** A test window was
open and the usage limit ran out. One CityGen test run was started on the untouched base and stopped
before it produced output, so there are no test results at all.

## What existed (audit by reading the code, not by looking at the game)

- Map x -700..1000, z -350..2100, with 14 named districts, parks, industry zones, retail and business
  parks, bus station, depot, woods and 15 monuments. District streets and zone ring streets feed the road graph.
- Thin: five residential districts shared one rule. The West Fringe was generic outskirts, not countryside.
  District streets had no lamps or planting. High Street had no terminal.
- Farmsteads and country roads outside the map are scenery only and cannot be driven to.

## Correction after integration (2026-12-31): read this first

The first version (158fc05) moved the committed bus routes: x1 had no route at all, old_town and s24 took
other streets and the coach was refused on east_side. Cause: district street layout, new ring streets, lamps
and new zones change what is solid, and parked cars and trees share one city-wide budget, so a zone on the
edge moves cars into the centre. What is in the map now:

- Street layout (block size, street width, angle) is the district type's everywhere.
- Building geometry differs only in Station East, Eastgate and the two villages. Saltmarket, Northern Quarter
  and Lindfield differ in walls, roofs and planting only.
- District lamps and plants stand 4 m out from the carriageway.
- **The High Street terminal is not placed.** Every tried position either moved old_town or was trimmed by the
  route until its platforms did not fit.
- **The two farms are not placed.** `HubsFarm.cs` and `ZoneKind.Farmland` stay, unused. Placing them needs the
  car and tree budgets to stop being city-wide, which changes every committed route once.

The list below describes the first version.

## Added

- `CityGen/DistrictIdentity.cs`: per district street layout, building mix, palettes, planting, lamp
  spacing and warmth, passenger density. Saltmarket is brick terraces, Lindfield is a panel-block estate,
  Northern Quarter has mansard blocks, Eastgate newer flats, Station East dense blocks, West Fringe villages.
- Lamps (at most 450) and plants (at most 500) on district streets, using the existing prop models.
- Two farms in the West Fringe (`ZoneKind.Farmland`, `HubsFarm.cs`), with ring streets.
- Bus terminal "Terminál High Street" beside the route, at x 6..82, z 830..912.
- `CityValidator` additionally allows `PostWarSlab` in Lindfield only. Masterplan version A-3 to A-4.
- One line each in `Hubs.cs` and `HubsMesh.cs` to dispatch the farm.

## How to see it

Free roam: High Street terminal beside the route north of the Republic Fountain; farms and villages west
of the West Ring (x about -560, z 280 and 960); Lindfield estate around x 700, z 1200.

## Left to do

1. Run `dotnet test Tests/CityGen.DotNet` through the gate, and `Tools/Validation/unity_typecheck.py`.
2. **Expected failure:** `Catalog_seed_10001_matches_committed_manifest_hash`. The plan changed, so
   `Game/Assets/Art/WN/City/Resources/city_manifest.json` must be regenerated (not done).
3. Run the RoadGraph city-validity and scenario tests: streets, lamps and trees changed and could affect
   planned bus routes.
4. Check that all landmarks still place (the High Street terminal takes land near the Grand Arcade) and
   that the villages give Outskirts at least 20 buildings.
5. Farm house, barn and silo are not solid: add them to the Hubs case list in `Game/FreeRoamCity.cs`.
6. `PassengerDensity` and `LampWarmth` are assumed values that no game code reads yet.
7. Triangle counts are not measured. The farms are expected to be small (simple boxes and flats); the
   larger cost is the added lamp and tree instances.
