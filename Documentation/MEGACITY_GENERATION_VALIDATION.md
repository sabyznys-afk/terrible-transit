# Megacity Generation Validation

Date: 2026-12-13. Continuation work on `agent/G/G01-visual-renaissance` (authored atop Claude's `a78bfbe` masterplan foundation). Hardware: Windows 11, NVIDIA GeForce RTX 4060, Intel Core i5-12400F, 32 GB RAM. No weaker PC was available. All assets remain **candidate / not owner-approved**.

---

## 1. Headless `.NET 8` Validation (`Tests/CityGen.DotNet/CityGen.Tests.csproj`)

**Result:** `22 passed, 0 failed` (`DOTNET_ALL_EXIT=0`; 1 `[Explicit]` helper `Write_plan_maps` skipped in standard runs and executed explicitly below). Zero warnings, zero errors.

### Five-Seed Structural & Determinism Matrix

All five tested masterplan seeds pass `CityValidator.Validate` (`0` issues: 0 overlapping buildings, 0 buildings on streets/route/river/rail, 0 wrong families or heights, `RoadComponents == 1`, all 14 landmarks placed, look-alike neighbour share well below the `12.0%` limit) and regenerate identical `planHash` values across repeated runs and manifest round-trips (`DetailSeed = 0`, `Catalog = Empty` in `CityFixture`):

| Seed | Buildings | Blocks | Roads | Props | Look-Alike Share | Plan Hash |
|---|---|---|---|---|---|---|
| `10001` | 5,556 | 627 | 617 | 4,117 | `0.1%` | `fb58934ab3a92240` |
| `20485` | 5,740 | 628 | 622 | 4,041 | `0.3%` | `9b89ed38b8b79297` |
| `38177` | 5,658 | 628 | 624 | 4,123 | `0.2%` | `be33f42a7267d9fb` |
| `57291` | 5,546 | 625 | 623 | 4,127 | `0.2%` | `e476be2740740a0f` |
| `90013` | 5,418 | 629 | 623 | 4,140 | `0.1%` | `2002e90dd9d20c69` |

### Additional Verified Invariants
- **Different seeds produce distinct cities:** `< 35%` building footprint overlap between distinct seeds (`Different_seeds_give_different_cities`).
- **Local stability (`Variation_depends_only_on_the_place_not_on_what_else_exists`):** Removing `"Goods Crane"` leaves `> 100` Historic buildings unchanged in `(Family, Floors, Wall, RoofColor, Variant)`.
- **Masterplan Seed vs. Detail Seed (`Detail_seed_varies_buildings_and_props_without_changing_roads_or_blocks`):** Keeping `Seed = 10001` and changing `DetailSeed` (`0 -> 77777`) keeps every road polyline, block outline, landmark, and building footprint identical while restyling `> 500` buildings and randomizing props/trees/cars.
- **Architectural Budgets (`ArchTests`):** Every `Family` enum value has an active builder (`Every_family_has_a_builder`); prisms/domes orient normals outward; all generated buildings across seeds `10001` and `57291` stay within `<= 900` LOD0 / `<= 120` LOD1 tris (`<= 3000 / 500` for towers and landmarks) and `<= 0.9 m` overhang.
- **Deterministic PNG Map Regeneration (`Write_plan_maps`):**
  - `plan_seed_10001.png` SHA-256: `14EEE0A45CB44E2F7D12F409E039C3385BFC1CF2F0CECEBAC778E6598C51FF72`
  - `plan_seed_10001_again.png` SHA-256: `14EEE0A45CB44E2F7D12F409E039C3385BFC1CF2F0CECEBAC778E6598C51FF72` (**byte-identical**)
  - Distinct seeds (`20485`, `38177`, `57291`, `90013`) each produce distinct PNG hashes.

---

## 2. `.NET`-to-Unity Hash Parity & Unity Test Suites

- **Catalog & Manifest Parity (`Catalog_seed_10001_matches_committed_manifest_hash`):** With the refreshed `city_catalog.txt` (`54` prefabs, `assetCatalogHash: e7e5351cc6880080`) and `city_manifest.json` (`seed: 10001`, `5,684` buildings, `617` roads, `627` blocks, `314` authored prefab placements, `14` landmarks, `4,117` props), BOTH `.NET 8` and `Unity 6000.4.0f1` (Editor + PlayMode runtime `CityWorld.Build`) compute the exact same `planHash`: **`40ad3e12c69f8395`**.
- **Runtime Generation Cost (`Demo.unity` PlayMode logs, `seed 10001`):** `GenerateMs = 1,505–1,613 ms`, `BuildMs = 487–586 ms` (~`2.1 s` total scene startup). Standalone seed `38177` logged `5,774` buildings, `planHash: 1edd8a3998eacaa2`, `generate 1,658 ms`, `build 566 ms`.
- **Unity EditMode Suite (`run_unity.ps1 -Mode editmode`):** `598 passed, 0 failed, 1 skipped` (`599` total, `43.86 s`, exit `0`).
- **Unity Full PlayMode Suite (`run_unity.ps1 -Mode playmode`):** **`157 passed, 0 failed, 0 skipped`** (`277.07 s`, exit `0`), including:
  - `CityWorldPlayModeTests.Demo_CityWorld_Matches_Committed_Manifest_Streams_By_Camera_And_Survives_Restart` (`4.89 s`): verifies `Street` collider-free invariant, `.NET`-to-Unity `planHash` parity, active near/far tile counts, distance-based tile deactivation at `Z = 1700 m` and reactivation on `game.Restart()`, and `CityWorld.Target == game.Camera`.
  - `DemoScenePlayModeTests`: verified route driving, docking, door interlocks, boarding, and `docs/img/demo.png` capture.

---

## 3. Standalone `Demo.unity` Performance (`TerribleTransit.exe`, Development Build)

Measured on RTX 4060 + i5-12400F, 30.00 s live route drive (`352.94 m`, `40` passengers / `102` passenger models, `Ultra` Direct3D 12, `60 FPS` target = `16.6 ms`):

| Resolution | Frames | Mean (ms) | Median p50 (ms) | p95 (ms) | p99 (ms) | Max (ms) | SetPass | Triangles | Memory (Bytes) | GC / Frame | Report |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `1920x1080` | 4,131 | 7.26 | **7.16** | 8.46 | 9.08 | 14.13 | 68 | 2,564,467 | 981,214,360 | 15,457 B | [1080p JSON](../Reports/asset_pipeline/citygen/demo_citygen_perf_1080p.json) |
| `3440x1440` | 3,513 | 8.54 | **8.45** | 9.41 | 10.03 | 14.28 | 68 | 2,502,437 | 1,168,627,754 | 17,465 B | [3440x1440 JSON](../Reports/asset_pipeline/citygen/demo_citygen_perf_3440.json) |

Both resolutions hold `118–140 FPS` median with worst-frame spikes (`14.13–14.28 ms`) still below `16.6 ms`. Standalone player `ProfilerRecorder` reports `"batches": null`, so batch count is unmeasured directly and tracked via `SetPass` (`68`) and `Triangles` (`2.50M–2.56M`).

---

## 4. Visual Gallery (All `1920x1080` Lossless PNGs & `1280x800` PlayMode Demo Capture)

### A. Masterplan Maps & Determinism Check
- [Seed 10001 Plan Map](../docs/img/city/plan_seed_10001.png) and [Seed 10001 Regenerated Map](../docs/img/city/plan_seed_10001_again.png) (identical SHA-256)
- [Seed 20485 Plan Map](../docs/img/city/plan_seed_20485.png) | [Seed 38177 Plan Map](../docs/img/city/plan_seed_38177.png) | [Seed 57291 Plan Map](../docs/img/city/plan_seed_57291.png) | [Seed 90013 Plan Map](../docs/img/city/plan_seed_90013.png)

### B. Seed `10001` In-Game Views (`-ttCityShots`)
- **Aerial & Skyline:** [Aerial Masterplan](../docs/img/city/seed_10001/aerial_masterplan.png) | [Aerial Oblique](../docs/img/city/seed_10001/aerial_oblique.png) | [Skyline from River](../docs/img/city/seed_10001/skyline_from_river.png) | [Skyline from North](../docs/img/city/seed_10001/skyline_from_north.png)
- **Districts:** [Historic Centre](../docs/img/city/seed_10001/district_historic.png) | [Commercial High Street](../docs/img/city/seed_10001/district_commercial.png) | [Exchange Business District](../docs/img/city/seed_10001/district_business.png) | [Residential Quarter](../docs/img/city/seed_10001/district_residential.png) | [Suburban Meadow Hills](../docs/img/city/seed_10001/district_suburban.png) | [Industrial Freight Yards](../docs/img/city/seed_10001/district_industrial.png) | [Waterfront Embankment](../docs/img/city/seed_10001/district_waterfront.png)
- **Street & Gameplay Cameras:** [Historic Street](../docs/img/city/seed_10001/street_historic.png) | [River Bridge](../docs/img/city/seed_10001/street_bridge.png) | [Exchange Avenue](../docs/img/city/seed_10001/street_exchange.png) | [Northern Boulevard](../docs/img/city/seed_10001/street_north.png) | [Game Chase Camera](../docs/img/city/seed_10001/game_chase_camera.png) | [First-Person Cockpit](../docs/img/city/seed_10001/game_first_person.png)
- **PlayMode Route Capture:** [Live Demo Route Stop](../docs/img/demo.png)

### C. Multi-Seed Comparison (`20485` & `38177`)
- **Seed 20485:** [Aerial Oblique](../docs/img/city/seed_20485/aerial_oblique.png) | [Aerial Masterplan](../docs/img/city/seed_20485/aerial_masterplan.png) | [Skyline from River](../docs/img/city/seed_20485/skyline_from_river.png) | [Historic Centre](../docs/img/city/seed_20485/district_historic.png) | [Historic Street](../docs/img/city/seed_20485/street_historic.png) | [Game Chase](../docs/img/city/seed_20485/game_chase_camera.png)
- **Seed 38177:** [Aerial Oblique](../docs/img/city/seed_38177/aerial_oblique.png) | [Aerial Masterplan](../docs/img/city/seed_38177/aerial_masterplan.png) | [Skyline from River](../docs/img/city/seed_38177/skyline_from_river.png) | [Historic Centre](../docs/img/city/seed_38177/district_historic.png) | [Historic Street](../docs/img/city/seed_38177/street_historic.png) | [Game Chase](../docs/img/city/seed_38177/game_chase_camera.png)

---

## 5. Remaining Limitations & Open Notes

1. **Speed/Stop HUD Overlap in `CityShots`:** `CityShots` hides `Canvas` elements cleanly during aerial/district captures, while `DriverHudView`'s top/bottom IMGUI/status text (`Speed: 0 km/h`, `Next stop in 75 m`) still renders in the corner of world shots (`CityShots.cs`).
2. **Masterplan Scope (`MEGACITY_URBAN_MASTERPLAN.md`):** Currently targets `RouteA_DowntownLoop` (`RouteB_HillRoad` is outside A-1); interior urban basin is flat inside `[-700..1000] x [-350..2100]` before rising into perimeter hills.
3. **Standalone Counters & Hardware Coverage:** `batches` is `null` in standalone builds; no weaker PC was measured. Visible triangle count sits around `2.50M–2.56M` along the live route (~`2.5–3 ms` headroom short of `10 ms`, well under `16.6 ms`, though above a `1.5M` triangle soft guideline if weaker GPUs target 60 FPS).
4. **Architectural Notes (`MEGACITY_ARCHITECTURAL_GUIDELINES.md`):** Side/rear walls of standard infill buildings remain simpler window grids than hero fronts, and owner visual sign-off remains pending.
