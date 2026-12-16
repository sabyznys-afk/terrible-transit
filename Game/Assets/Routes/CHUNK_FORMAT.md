# Route chunk format (K01, v1)

A route is an ordered list of **150 m chunks** (`RouteConstants.ChunkLengthMeters`). Each chunk is one small YAML file. Files in a folder are chained in file-name order. Parser: `ChunkYaml` (restricted YAML subset, never throws, returns `Result`).

## Author form (about 1 minute per chunk)
```yaml
id: s1_c07            # unique per route
stage: 1
start: [0, 0, 0]      # optional: omitted => continues from the previous chunk (first chunk defaults to origin)
heading_degrees: 0    # optional: 0 = +Z, positive turn = right (+X)
generate:
  kind: arc           # straight | arc
  turn_degrees: -45   # arc only; negative = left; total length stays exactly 150 m
stops: [0.3, 0.8]     # bus stop positions, t in [0,1], ascending
```

## Explicit form (hand-drawn centerline)
```yaml
id: s1_c08
stage: 1
points:               # >= 2 points, x y z in metres; ~2.5 m spacing recommended
  - [0, 0, 0]
  - [0, 0, 150]
stops: []
```

## Baked form
`RouteBaker` writes `<id>.chunk.yaml` with explicit points (60 segments of 2.5 m for generated chunks). `ContentHash` (FNV-1a over id, stage, points quantised to 1 mm, stops) goes into `ChunkInfo`.

## Validator (IRouteSource.Validate)
- unique non-empty ids, finite numbers, >= 2 points
- length 150 m +-1 m
- stops ascending in [0,1]
- continuity to the previous chunk: gap < 1 cm, tangent break < 2 degrees

Collision, navigation, spawn tables and dressing hooks are checked by `SpawnValidator` (below). Body-budget checks are not part of the chunk validator.

## Commands
Headless bake of `Assets/Routes/Samples/*.yaml` into `Samples/baked/`:
`Tools\Build\run_unity.ps1 -Mode bake-routes` (runs `RouteTool.BakeSamples` headless; exit code 5 if fewer or more than 3 `*.chunk.yaml` files were written in that run). Any other editor method: `Tools\Build\run_unity.ps1 -Mode execute -ExecuteMethod <Namespace.Class.Method>`.

## Route index (K01/K03)
`RouteIndex.All` is the one list of route folders (relative to `Assets/Routes`) loaded into a `RouteSource` via `RouteIndex.Load(routesRoot, folder)`. EditMode test `RouteIndexTests` fails if a `Stage*/<route>` folder with chunk YAML exists on disk but is not indexed (or the reverse).

## Timed authoring (K01 target: one chunk from YAML in < 5 min)
**Estimate, not measured.** No stopwatch session with an author has been recorded. Basis: the author form is 6-8 lines (id, stage, generate kind, turn, stops); writing it is estimated at about 1-2 min, plus one headless bake (`-Mode bake-routes`, wall time depends on Unity start-up on the runner and is not measured here) or an EditMode test run. Replace this section with measured numbers once someone times a real authoring session.

## Spawn tables (K04)
One optional `<chunk file name>.spawns.yml` per chunk, next to the chunk YAML (extension `.spawns.yml` so the chunk loaders' `*.yaml` globs never pick it up). Parser: `SpawnYaml` (never throws, returns `Result`). Validator: `SpawnValidator.Validate(route, tables, assetRegistry, issues)`; each issue carries rule, chunk id and spawn index (-1 = chunk level).
```yaml
chunk: s1a_c00          # chunk id (required)
half_width: 8           # playable half-width in m; |lateral| above this is out of bounds (default 8)
road_half_width: 4      # drivable surface; [road_half_width, half_width] each side is sidewalk (default 4)
lane_center: 0          # drive lane the bus must pass through (default 0)
lane_half_width: 1.75   # (default 1.75)
collision: [0, 150]     # declared collision coverage in m along the chunk; repeat the key for several spans
spawns:
  - {kind: stop, t: 0.5, lateral: 5.5, radius: 1.5, asset: stop_shelter}
  - {kind: obstacle, t: 0.2, lateral: -3.2, radius: 1.0, asset: car_parked, bypass: true}
```
Spawn keys: `kind` (stop | pedestrian | obstacle | prop | hazard), `t` (0..1 along the chunk), `lateral` (m, + = right of centerline), `radius` (m, default 0.5), optional `asset` (id checked against `ISpawnAssetRegistry`), `class` (exclusion class, default = kind), `blocking` (default true for obstacle, false otherwise), `bypass` (author promise that the bus can drive around a blocking spawn in the drive lane).

Validator rules: unknown kind / asset; non-finite numbers; t outside 0..1; |lateral| beyond half_width; same-class spawns closer than the sum of their radii; blocking spawn touching the drive lane without `bypass`; stop spawns not matching `ChunkInfo.StopCount` / `StopPositions` (t within 0.001); chunk transitions (gap > 1 cm, tangent break > 2 degrees); collision spans not covering the full chunk length; no continuous drivable corridor (>= 3 m wide, swept every 0.5 m, blocking spawns subtracted) or no walkable corridor (>= 1 m wide on at least one sidewalk); chunk without a pedestrian spawn (content bible: every chunk has station and passenger spawn data); missing, duplicate or unknown-chunk tables; > 500 spawns per chunk.
Asset ids are checked against `SpawnAssetRegistry.Placeholder()` until the real asset registry exists (pass `null` to skip asset checks). Scene collider contents are not verified, only the declared metadata.

## Dressing hooks (K02)
Optional table-level key in `*.spawns.yml`, repeatable: `dressing: [t, lateral, hook]` - a slot where the environment-dressing pass may place set dressing (no gameplay effect, no collision). `hook` is one of `DressingHooks.All` (shopfront | street_lights | billboard | greenery | fence | harbour | cliff). Validator rule `BadDressingHook`: unknown hook, t outside 0..1, |lateral| beyond half_width, or |lateral| < road_half_width (on the drivable road). Every Stage 1 chunk declares at least one hook (test `RouteIndexTests.Stage1_Every_Chunk_Has_Valid_Dressing_Hooks`).
