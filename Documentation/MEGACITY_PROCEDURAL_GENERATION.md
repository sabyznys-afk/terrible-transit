# Megacity procedural generation

`Game/Assets/Scripts/CityGen` is plain C# with no Unity types, so the whole generator runs and is tested under `dotnet`.

## Order of generation

| Step | What happens | Code |
|---|---|---|
| 1 | Load the masterplan; add the route and arterials as roads | `Masterplan`, `CityGenerator.Run` |
| 2 | Cut each district by the arterials, railway and river | `Subdivide`, `SplitByBands` |
| 3 | Split the pieces into blocks; every split line is a street | `Split`, `AddStreet` |
| 4 | Run streets into the route where they stop beside it | `ReachRoute` |
| 5 | Place landmarks on the block nearest their planned spot | `PlaceLandmarks` |
| 6 | Line the route with authored modules, by their measured width | `PlaceStreetFront` |
| 7 | Fill blocks: along the edges (perimeter), as sheds (industry) or as towers | `FillBlock`, `FillGrid`, `FillTowers` |
| 8 | Lamps, trees, parks, parked cars, forest | `PlaceProps` |
| 9 | Validate and fingerprint | `CityValidator`, `HashOf` |

Streets exist before any building, and a building is kept only if its footprint is inside its block, clear of streets, river,
railway and route, and overlaps nothing.

## Rules

`DistrictRules.cs` holds, per district type: block size, street width and bend, allowed families and weights, floor range,
parcel width and depth, setback and gaps, park share, wall and roof colours. See `MEGACITY_ARCHITECTURAL_GUIDELINES.md`.

## In the game

`CityWorld` (Demo scene, under `Street`) generates the plan when the scene loads, from the committed manifest, so it is the
same city every time; `-citySeed N` overrides it. `CityGround` builds terrain, river, roads, bridges and railway. Buildings are
drawn in 128 m tiles:

| Distance from camera to tile | Drawn |
|---|---|
| under 170 m | authored modules; generated architecture with windows |
| 170 to 360 m | generated stand-ins for the modules; generated architecture with windows |
| beyond 360 m | masses, roofs and bands only |

Detailed meshes are built one tile at a time as the camera approaches and freed beyond 620 m. Nothing has a collider.

## Baked or generated

Runtime generation was chosen: the plan is data of a few megabytes, the manifest pins it, and no large mesh assets enter the
repository. Its cost is load time, reported in `MEGACITY_GENERATION_VALIDATION.md`. There is no mesh bake yet; if load time or
occlusion culling demands it, baking `CityWorld`'s tiles to assets is the next step.

## Extending

A new district: add a rectangle in `Masterplan`. A new family: add an enum value, a builder in an `Arch*.cs` file and a weight
in `DistrictRules`. A new module: add the prefab and run *Terrible Transit / Write city asset catalogue*. Raise
`CityManifest.GeneratorVersion` whenever the same seed would give a different plan.
