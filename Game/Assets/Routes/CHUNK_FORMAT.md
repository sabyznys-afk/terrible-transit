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

Not yet covered (later K tasks): collision, nav and body-budget checks, spawn tables, dressing hooks.

## Commands
Headless bake of `Assets/Routes/Samples/*.yaml` into `Samples/baked/`:
`Tools\Build\run_unity.ps1` does not yet have an execute-method mode; run `Unity.exe -batchmode -nographics -projectPath Game -executeMethod TerribleTransit.Routes.Editor.RouteTool.BakeSamples -quit`.