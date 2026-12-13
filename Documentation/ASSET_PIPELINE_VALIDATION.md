# Asset pipeline validation

Date: 2026-12-13. Machine: the owner's PC (Windows 11). Blender 5.3.0, Unity 6000.4.0f1, toolkit `D:\AIDevToolkit` at ff4f673.
Everything below was run on that machine. "Passed" means an automated check passed; it is not visual approval and not owner approval.

## 1. The path one asset takes

| Step | Command | Writes |
|---|---|---|
| Model and export (FBX, GLB, LODs, `UCX_` colliders, manifest) | the recipe under `ASSET_PIPELINE_RECIPES/` | `Game/Assets/Art/WN/...` |
| Import into Unity, prefab, test scene, screenshots, Unity checks | `Unity -batchmode -executeMethod TerribleTransit.WN.Editor.BenchmarkBuilder.RunAll` (needs a graphics device) | `Assets/Art/WN/Scenes/TT_Benchmarks.unity`, `docs/img/benchmarks/`, `unity_validation.json` |
| Blender-side gates plus the Unity results | `python Tools/AssetPipeline/validate_assets.py --hulls --lod-copies` | `Reports/asset_pipeline/benchmarks/validation_report.json` |
| Frame time, batches, triangles, memory | `BenchmarkBuilder.BuildPerfPlayer`, then `TTBenchmarks.exe -ttPerf out.json` | `Reports/asset_pipeline/benchmarks/performance.json` |

Run them in that order. Budgets and expected sizes are in `Tools/AssetPipeline/asset_specs.json`.

## 2. Results for the four benchmarks

Latest verified run (2026-12-13 on `agent/G/G01-visual-renaissance`, City Expansion & Clarity Sprint):
- `BenchmarkBuilder.RunAll`: exited `0` (`unity_validation.json`: `failedChecks: 0`, `consoleErrorsDuringImport: []`).
- `BenchmarkValidation.ValidateTownAndCrew()`: exited `0` (`town_crew_validation.json`: `townCount: 111`, `crewCount: 8`, `failedChecks: 0` — covers every Residential, Commercial, Civic, Industrial, Landmark, Road Connector, Vehicle, Prop, Tree, and Crew prefab individually).
- `validate_assets.py --lod-copies`: `4/4` pass (`unity=yes`); `verify_toolchain.py --assets-only`: `122/122` checks across `121` manifests pass.

| Asset | LOD0 / 1 / 2 triangles (Unity & Blender) | Materials | Colliders | Unity checks |
|---|---|---|---|---|
| 14.5 m city bus | 48,761 / 25,761 / 7,791 | 3 | 70 | 15 of 15 |
| Passenger "gertrude" | 3,848 / 1,871 / 646 | 1 | 0 (by design) | 15 of 15 |
| Building bay (and two shop variants) | 2,999 / 650 / 34 | 3 | 2 | 15 of 15 |
| Bus stop (six props) | 3,576 / 1,188 / 566 | 3 | 9 | 15 of 15 |

The Unity checks cover: prefab import, object presence, scale, size to 1 cm, pivot, facing, URP materials, material and
triangle budgets per LOD, LOD switch order, colliders present and hit by a ray, humanoid rig. The variants share the
bay's recipe; they are placed in the scene (`TT_Benchmarks.unity` also includes the 8 Crew prefabs and 55 Town assets)
but not checked one by one.

The bus passes the hard limit (60,000) and remains above the art target of 40,000.

## 3. Defects the pipeline caught

A generated or imported file was not enough in any of these cases.

| Defect | Caught by |
|---|---|
| Passenger FBX stored every pose shape at 100 %, so Unity would have shown all poses stacked | size and pivot gate |
| Exported FBX files carried absolute local paths (this repository is public) | `scrub_local_paths.py --check` |
| `verify_toolchain.py` skipped manifests in nested folders | skill test (section 5) |
| Glow materials had an emission map but no `_EMISSION` keyword, so lamps stayed dark | art review |
| Route number differed between bus and stop | art review |
| Showcase ground materials had no folder; the facing check used the wrong anchor name | first Unity runs |
| The validator could pass an asset with missing or old Unity results; a partial run overwrote the full report | code review |
| The Unity run exited 0 although checks had failed | code review |
| The passenger budget test would have counted every face variant at once | code review |

## 4. Performance and regression tests

Development player build (`TTBenchmarks.exe`), muted, RTX 4060 + i5-12400F, **expanded multi-block town** (111 Town modules + 52 new buildings, pooled GPU-instanced materials, LOD2 shadow culling, 2048px 3-cascade shadows, static occlusion culling, full-res SSAO, SMAA High), 40 passengers + 8 crew (`performance_1080p.json` and `performance.json`, 2026-12-13). Nothing was measured on a weaker PC yet.

| View (Weather) | 1920x1080 Median (p95) | 1920x1080 Tris | 3440x1440 Median (p95 / Worst) | 3440x1440 SetPass / Tris | 3440x1440 Mem |
|---|---|---|---|---|---|
| `gameplay_chase` (sunny) | **8.48 ms** (10.06 ms) | 1,414,521 | **10.03 ms** (11.49 / 11.85 ms) | 40 / 1,437,891 | 921 MB |
| `cabin_first_person` (sunny) | **7.24 ms** (8.80 ms) | 1,028,932 | **9.24 ms** (10.81 / 12.12 ms) | 41 / 1,029,158 | 1,032 MB |
| `stop_with_crowd` (sunny) | **9.00 ms** (10.48 ms) | 1,328,772 | **10.64 ms** (12.11 / 12.60 ms) | 41 / 1,322,847 | 1,039 MB |
| `street_long` (sunny) | **6.22 ms** (8.31 ms) | 1,029,517 | **7.16 ms** (8.93 / 9.50 ms) | 43 / 1,065,614 | 1,095 MB |
| `gameplay_chase_rain` (rain) | **8.29 ms** (9.88 ms) | 1,353,645 | **10.01 ms** (11.34 / 11.79 ms) | 41 / 1,355,855 | 1,115 MB |
| `street_long_rain` (rain) | **5.84 ms** (8.10 ms) | 1,032,238 | **7.25 ms** (8.96 / 9.47 ms) | 44 / 1,070,520 | 1,127 MB |
| `gameplay_chase_fog` (fog) | **10.48 ms** (11.89 ms) | 1,691,405 | **12.45 ms** (13.70 / 14.57 ms) | 40 / 1,760,908 | 1,122 MB |
| `town_square` (sunny, new) | **1.82 ms** (2.65 ms) | 163,897 | **3.04 ms** (4.15 / 4.64 ms) | 32 / 186,599 | 1,123 MB |
| `residential_street` (sunny, new) | **1.93 ms** (2.92 ms) | 193,822 | **3.04 ms** (4.27 / 4.99 ms) | 36 / 269,602 | 1,129 MB |

All 9 views meet the **16.6 ms (60 FPS)** target at both `1920x1080` and `3440x1440` (compared against the prior `3440x1440` baseline of 19.12 ms chase / 26.78 ms fog). `batches` and `drawCalls` continue to report `null` (`ProfilerRecorder` returns 0 in the standalone development player, so batch counts remain unverified by counter and rely on observed `SetPass` = 32–44).

Previous regression checks on `agent/G/G01-benchmarks` (`2c1bbea3`):

| Check | Result |
|---|---|
| EditMode tests | 598 passed, 0 failed, 1 skipped |
| PlayMode tests | 156 of 156 on the second run |
| Windows player build | exit 0 (`TTBenchmarks.exe` rebuilt and run on 2026-12-13) |
| `net_smoke.py`, with and without 5 % loss | pass |
| `Tools/Validation/run_all.py` | 7/7 pass on 2026-12-13 (incl. 52/52 `.NET` contract tests) |

## 4b. Megacity World Expansion performance and regression (2026-12-13)

Measured on `agent/G/G01-megacity-expansion` (`Documentation/MEGACITY_WORLD_ARCHITECTURE.md`), RTX 4060 + i5-12400F, Windows 11 Development builds (`40` passengers + `8` crew):
- **`TTBenchmarks.exe` (`1920x1080`, `performance_1080p.json`):** `gameplay_chase` **9.04 ms** (`1,608,533` tris), `cabin_first_person` **7.38 ms**, `stop_with_crowd` **9.11 ms**, `street_long` **6.10 ms**, `gameplay_chase_rain` **8.66 ms**, `street_long_rain` **6.32 ms**, `gameplay_chase_fog` **11.15 ms** (`1,885,534` tris), `town_square` **2.06 ms**, `residential_street` **1.94 ms**, `megacity_aerial` **4.27 ms**, `skyline_vista` **2.23 ms** (`SetPass` `32–44`; `batches`/`drawCalls` `null`).
- **`TTBenchmarks.exe` (`3440x1440`, `performance.json`):** `gameplay_chase` **10.49 ms** (`1,633,898` tris), `cabin_first_person` **9.39 ms**, `stop_with_crowd` **10.78 ms**, `street_long` **7.17 ms**, `gameplay_chase_rain` **10.32 ms**, `street_long_rain` **7.36 ms**, `gameplay_chase_fog` **12.76 ms** (`1,957,032` tris), `town_square` **3.32 ms**, `residential_street` **3.31 ms**, `megacity_aerial` **4.62 ms**, `skyline_vista` **5.47 ms**.
- **`TerribleTransit.exe` (`Demo.unity`, `RouteA_DowntownLoop`, `30.00 s`, `352.94 m`):** `1920x1080` (`demo_megacity_perf_1080p.json`): **7.63 ms** median / `7.77 ms` mean (`p95 9.74 ms`, `setPass 132`, `2,886,522` tris); `3440x1440` (`demo_megacity_perf_3440.json`): **8.09 ms** median / `8.20 ms` mean (`p95 9.18 ms`, `setPass 123`, `2,954,982` tris).
- **Regression runs:** `BenchmarkBuilder.RunAll` exited `0` (`unity_validation.json` & `town_crew_validation.json` `failedChecks: 0`); EditMode `598/599` (`0` failed, `1` skipped); PlayMode `155/156` (1 intermittent `CrewWalkPlayModeTests` 15 mm timeout, rerun `18/18` passed; `DemoScenePlayModeTests` `1/1` passed); `validate_assets.py --lod-copies` `4/4`; `verify_toolchain.py --assets-only` `122/122`; `run_all.py` `7/7`.

The first PlayMode run had one failure:
`CrewWalkPlayModeTests.Doors_Let_Crew_Out_Only_While_Open_And_A_Departing_Bus_Has_Them_Back_Inside` timed out 6 mm short of
its limit. The rerun passed with the same code. The cause is not known; treat it as possibly unreliable.

## 5. Agent skill workflow test

An agent that had not seen this work was given a broken draft (a bollard: 12,288 triangles, unapplied scale, pivot in
the middle, no UVs or materials). Its transcript shows that it loaded `game-toolkit:asset-gate` and
`game-toolkit:game-workflows`, read the workflow and profile files, rebuilt the asset in Blender, ran the gate,
corrected and reran. Result: 382 and 174 triangles, one material, one collider; the audit and checksums were rechecked
independently. The bollard was not imported into Unity and is not in the repository.

Found on the way: the toolkit profile allows a prop 3,000 triangles and 2 materials, while
`ASSET_ACCEPTANCE_CRITERIA.md` allows 800 and 3. The toolkit was not changed; the owner should pick one.

## 6. Install and update scripts of the toolkit

Run in a clone with its own user profile, temporary folder and package cache. This is not a clean Windows machine.

| Step | Result |
|---|---|
| `update.ps1` dry run before install | exit 0 |
| `install.ps1`, then again | exit 0 (55 s), exit 0 (11 s) |
| `check.ps1` | 18 of 18 |
| `update.ps1` dry run | exit 0 |
| `update.ps1 -Apply` | exit 1: one `gltfpack` check crashed (exit -1073740791); no package version had changed |
| `gltfpack` rerun 46 times | no failure: a one-off crash of unknown cause |

Not tested: registering with Claude Code or Antigravity, the Blender MCP check. From reading the scripts: the exit codes
of the virtual-environment creation, `git clone` and `claude plugin` calls are not checked, and `update.ps1 -Apply`
assumes `backups\` exists.

The Blender MCP security review is kept on the owner's PC, not in this public repository. No MCP configuration was changed.
