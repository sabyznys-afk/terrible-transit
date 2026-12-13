# Megacity World Architecture

Date: 2026-12-13. Continuation branch from `agent/G/G01-visual-renaissance` (`2987333a640042967dabe63249626659eeaed548`), isolated in `agent/G/G01-megacity-expansion`. Preserves [DR-0004](Decisions/DR-0004-city-bus-14m5-eight-station-layout.md), [DR-0005](Decisions/DR-0005-g01-toybox-transit-art-direction.md), [ART_STYLE_BIBLE.md](ART_STYLE_BIBLE.md), [ART_PRODUCTION_MASTER_PLAN.md](ART_PRODUCTION_MASTER_PLAN.md), and all existing gameplay, passenger, crew, vehicle, networking, and validation systems.

All assets remain **candidate / not production-approved** pending owner visual review.

---

## 1. Four-Layer Continuous Urban Composition

`MegacityGeography` (`Game/Assets/Art/WN/Runtime/MegacityGeography.cs`) and `MegacityRouteWorld` (`Game/Assets/Scripts/Game/MegacityRouteWorld.cs`) replace the flat ground plane with a continuous 2,400 m x 2,400 m European metropolitan bowl rendered in four concentric depth layers using a shared 32-swatch Point-filtered palette (`TerribleTransit/Toybox` shader with GPU instancing and water gloss shader, omitting the reserved bus teal `#05757F` and amber `#FAA614` tones):

1. **Layer A — Immediate Playable Districts:** Twelve named urban districts instantiated from the 111 validated Town modules (`TownBuilder` / `ShowcaseScene.cs` in `TT_Benchmarks.unity`, and 1,800 m `RouteA_DowntownLoop` corridors in `Demo.unity`): Historic Town Centre, Civic Plaza & Administrative District, Commercial High Street, Shopping & Entertainment Arcade, Dense Mid-Rise Residential, Suburban Garden Neighbourhood, West Terraced Hillside, East Bridgehead & Riverfront, Warehouse & Logistics District, Bus Depot & Heavy Industrial, Waterfront Park, and Metropolitan Boulevard / High-Rise Corridor.
2. **Layer B — Extended Mid-City (`MC_MidCity_Q0..Q3`):** Four spatial quadrant clusters (~380 procedurally composed mid-rise blocks with exterior window ribbons and grounded ashlar stone plinths) bridging the playable streets to the outer districts.
3. **Layer C — Distant Metropolitan Skyline (`MC_Skyline_Q0..Q3`):** Four outer high-rise skyline clusters (~320 taller stylized office towers and apartment slabs plus distinctive civic silhouettes including twin-spire cathedral, observation needle, and port gantry cranes/silos) filling every camera horizon without 2D cards or fog-only masking.
4. **Layer D — Natural 360° Perimeter Framing (`MC_Hillside_Forest`):** Sculpted foothills rising +48 m to +140 m around the 2,400 m basin rim populated with ~950 instanced Toybox-style trees so no outer edge or void is visible from street, chase, first-person, or aerial angles.

---

## 2. Three-Dimensional Topography & Civic Infrastructure

- **Sculpted 2,400 m x 2,400 m Terrain:** 128 x 128 vertex heightfield with gently terraced plateaus in the western hills, elevated eastern approaches, and 360° perimeter hills.
- **Canalised River & Quay Walls:** Channeled riverbed down to `-4.4 m`, water ribbon at `-1.65 m` (`Megacity_Water_Mat`), ashlar quay walls, and **3 arched road bridges**.
- **Hillside Terraces & Retaining Masonry:** Stepped stone retaining walls and pedestrian stairs at `X = -84 m` (`0 m -> +4.5 m`) and `X = -115 m` (`+4.5 m -> +9.5 m`), carrying upper residential streets (`Y = +4.5 m` and `Y = +9.5 m`).
- **18-Arch Elevated Railway Viaduct:** Spanning north-south at `X = +122 m` (`11.5 m` deck height, `27.5 m` primary boulevard arches clearing road corridors cleanly).
- **Gameplay Route Clearance (`corridorClearanceFn`):** In `Demo.unity`, terrain elevation checks the curved `1,800 m` route centerline via `MegacityRouteWorld` so the drivable road, bus physics, stops, and kerb geometry remain level at `Y = 0 m` without colliding or clipping into slopes (`Collider`-free `"Street"` hierarchy preserved for `DemoScenePlayModeTests`).

---

## 3. World Streaming & Performance Architecture

- **`MegacityDistrictStreamer` (`Game/Assets/Art/WN/Runtime/MegacityDistrictStreamer.cs`):** Activates and deactivates per-district building containers around the live bus/camera transform (`CheckIntervalSeconds = 0.25 s`, `HysteresisMeters = 45 m`) so far-side districts only stay loaded when inside activation radius.
- **Material Pooling & Culling:** Single pooled `Megacity_Toybox_Mat` (GPU instancing enabled) and `Megacity_Water_Mat` persisted under `Game/Assets/Art/WN/Megacity/`; `StaticOcclusionCulling` computed for `TT_Benchmarks.unity`; outer perimeter renderers shadow-culled beyond `|x| > 82 m` or `|z| > 105 m`; camera `farClipPlane = 1550 m`.
- **Extended Weather Horizons (`ToyboxWeather.cs`):** Tuned linear fog bounds (`sunny: 240–1650 m`, `overcast: 180–1200 m`, `rain: 100–700 m`, `fog: 12–140 m`, `golden_hour: 200–1500 m`) so distant skyline silhouettes remain legible in sunny/overcast/golden-hour presets while preserving dramatic near-field fog gameplay.

---

## 4. Measured Performance (RTX 4060 / i5-12400F, Windows 11, Development Build)

### A. Standalone `TTBenchmarks.exe` (11 Views, 300 frames/view, 40 passengers + 8 crew)

| View (Weather) | 1920x1080 Median (p95 / Worst) | 1920x1080 Tris / SetPass | 3440x1440 Median (p95 / Worst) | 3440x1440 Tris / SetPass |
|---|---|---|---|---|
| `gameplay_chase` (sunny) | **9.04 ms** (9.94 / 10.60) | 1,608,533 / 40 | **10.49 ms** (11.75 / 13.53) | 1,633,898 / 40 |
| `cabin_first_person` (sunny) | **7.38 ms** (8.30 / 9.51) | 1,209,713 / 41 | **9.39 ms** (10.67 / 16.54) | 1,211,749 / 41 |
| `stop_with_crowd` (sunny) | **9.11 ms** (9.69 / 10.42) | 1,509,978 / 41 | **10.78 ms** (11.66 / 12.11) | 1,505,184 / 41 |
| `street_long` (sunny) | **6.10 ms** (8.20 / 9.78) | 1,265,625 / 43 | **7.17 ms** (8.00 / 8.36) | 1,304,127 / 43 |
| `gameplay_chase_rain` (rain) | **8.66 ms** (9.75 / 16.24) | 1,547,604 / 41 | **10.32 ms** (10.86 / 11.40) | 1,552,644 / 41 |
| `street_long_rain` (rain) | **6.32 ms** (8.65 / 11.47) | 1,268,498 / 44 | **7.36 ms** (8.13 / 8.47) | 1,309,031 / 44 |
| `gameplay_chase_fog` (fog) | **11.15 ms** (12.27 / 32.55) | 1,885,534 / 40 | **12.76 ms** (13.50 / 20.34) | 1,957,032 / 40 |
| `town_square` (sunny) | **2.06 ms** (2.99 / 3.72) | 343,786 / 32 | **3.32 ms** (3.92 / 4.13) | 368,955 / 32 |
| `residential_street` (sunny) | **1.94 ms** (2.66 / 3.26) | 406,565 / 36 | **3.31 ms** (3.85 / 4.44) | 492,592 / 36 |
| `megacity_aerial` (sunny) | **4.27 ms** (5.21 / 11.82) | 507,410 / 40 | **4.62 ms** (6.47 / 8.68) | 507,410 / 40 |
| `skyline_vista` (sunny) | **2.23 ms** (3.12 / 3.70) | 441,295 / 36 | **5.47 ms** (7.84 / 15.75) | 598,190 / 41 |

### B. Standalone `TerribleTransit.exe` (`Demo.unity`, 30.00 s Live Route Drive, 40 passengers / 102 models)

| Resolution | Frames | Mean / p50 / p95 / p99 / Max (ms) | SetPass / Tris | Managed+Total Mem | GC / Frame | Distance |
|---|---|---|---|---|---|---|
| `1920x1080` (`demo_megacity_perf_1080p.json`) | 3,861 | **7.77 / 7.63 / 9.74 / 11.87 / 27.46** | 132 / 2,886,522 | 836,443,819 B | 4,303 B | 352.94 m |
| `3440x1440` (`demo_megacity_perf_3440.json`) | 3,661 | **8.20 / 8.09 / 9.18 / 9.97 / 19.83** | 123 / 2,954,982 | 1,025,849,205 B | 4,318 B | 352.94 m |

---

## 5. Verification Summary & Screenshot Gallery

- `BenchmarkBuilder.RunAll`: exited `0`; `unity_validation.json` and `town_crew_validation.json` (`111` Town + `8` Crew prefabs) both report `failedChecks: 0` and `consoleErrorsDuringImport: []`.
- `validate_assets.py --lod-copies`: `4/4` pass (`unity=yes`); `verify_toolchain.py --assets-only`: `122/122` across `121` manifests pass; `scrub_local_paths.py --check`: `clean`; `Tools/Validation/run_all.py`: `7/7` pass (incl. `52/52` `.NET` contract tests); `secret_scan.py`: `no secrets found`.
- Unity tests: EditMode `598 passed, 0 failed, 1 skipped` (`599` total); PlayMode full run `155 passed, 1 failed` (intermittent `CrewWalkPlayModeTests.The_Roof_Operator_Straps_Luggage_Up_At_The_Rack_And_Keeps_The_Job_There` `214.791199f` vs `< 214.77626f`), targeted `CrewWalkPlayModeTests` rerun `18/18` passed, post-optimization `DemoScenePlayModeTests` `1/1` passed.
- Visual captures (native `1920x1080` lossless PNGs, inspected):
  - [Full City Aerial Overview](../docs/img/megacity/01_aerial_full.png)
  - [Before vs. After Aerial Comparison](../docs/img/megacity/megacity_aerial_comparison.png)
  - [Distant City Skyline Vista](../docs/img/megacity/02_skyline_distant.png)
  - [Historic Centre](../docs/img/megacity/03_historic_centre.png)
  - [Commercial District](../docs/img/megacity/04_commercial_district.png)
  - [Residential Hillside & Terraces](../docs/img/megacity/05_residential_hillside.png)
  - [High-Rise Metropolitan District](../docs/img/megacity/06_highrise_district.png)
  - [Industrial & Logistics District](../docs/img/megacity/07_industrial_logistics.png)
  - [River & Natural Outskirts](../docs/img/megacity/08_river_outskirts.png)
  - [Street-Level Deep Skyline Vista](../docs/img/megacity/09_street_level_vista.png)
  - [Live `Demo.unity` Route Drive](../docs/img/demo.png)

---

## 6. Explicit Remaining Limitations

1. **Batch/DrawCall Counters Unavailable:** `ProfilerRecorder` (`batches`, `drawCalls`) continues to return `null` (`0`) in standalone Windows development player builds; draw efficiency is evidenced via `SetPass` (`32–44` in benchmarks, `123–132` in `Demo.unity`).
2. **Triangle Count Budget in Full Views:** Frame times beat the `16.6 ms` target (`7.63–8.09 ms` median in `Demo.unity`; `1.94–12.76 ms` across 11 benchmark views), but raw on-screen triangles reach `1.61M–1.96M` in heavy benchmark chase/fog views and `2.89M–2.95M` in live `Demo.unity` route views (above the ideal `1.5M` guideline); lower per-district streaming radii or additional far-building merging can trim this further without visual loss.
3. **No Weaker-Hardware Benchmark:** Only RTX 4060 + i5-12400F was measured; no weaker PC was available.
4. **PlayMode Timing Sensitivity:** `CrewWalkPlayModeTests` hit an intermittent 15 mm timeout on the initial full PlayMode pass before passing 18/18 on rerun.
5. **Owner Visual Approval Pending:** All assets and the expanded Megacity composition remain at candidate stage pending owner review (`ART_PRODUCTION_TRACKER.md`).
