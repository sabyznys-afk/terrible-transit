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

Latest verified run (2026-12-13 on `agent/G/G01-visual-renaissance`): `BenchmarkBuilder.RunAll` exited `0` (`failedChecks: 0`, `consoleErrorsDuringImport: []`) and `validate_assets.py --lod-copies` exited `0` (`4/4` pass, `unity=yes`).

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

Development player build (`TTBenchmarks.exe`), muted, fullscreen `3440x1440` (native display), RTX 4060 and i5-12400F, 40 passengers + 8 crew + 55-module town showcase (`performance.json`, 2026-12-13). Nothing was measured on a weaker PC, and a 1080p baseline has not been re-run yet after the Town showcase expansion.

| View (Weather) | Median | 95th percentile | Worst | SetPass | Triangles | Memory |
|---|---|---|---|---|---|---|
| `gameplay_chase` (sunny) | 19.12 ms | 20.52 ms | 105.01 ms | 36 | 1,459,074 | 1,130 MB |
| `cabin_first_person` (sunny) | 15.85 ms | 17.76 ms | 26.25 ms | 37 | 969,550 | 1,232 MB |
| `stop_with_crowd` (sunny) | 19.35 ms | 21.39 ms | 31.72 ms | 37 | 1,258,085 | 1,253 MB |
| `street_long` (sunny) | 14.48 ms | 32.04 ms | 61.53 ms | 39 | 1,128,774 | 1,266 MB |
| `gameplay_chase_rain` (rain) | 16.40 ms | 20.51 ms | 25.07 ms | 37 | 1,384,633 | 1,271 MB |
| `street_long_rain` (rain) | 13.42 ms | 16.54 ms | 37.73 ms | 40 | 1,050,458 | 1,285 MB |
| `gameplay_chase_fog` (fog) | 26.78 ms | 28.47 ms | 64.43 ms | 36 | 2,015,682 | 1,348 MB |

`batches` and `drawCalls` reported `null` (`ProfilerRecorder` returned 0 in the standalone player, so batches/drawCalls were not measured). `gameplay_chase` and `gameplay_chase_fog` exceed the 16.6 ms / 1.5M triangle targets at `3440x1440`.

Previous regression checks on `agent/G/G01-benchmarks` (`2c1bbea3`):

| Check | Result |
|---|---|
| EditMode tests | 598 passed, 0 failed, 1 skipped |
| PlayMode tests | 156 of 156 on the second run |
| Windows player build | exit 0 (`TTBenchmarks.exe` rebuilt and run on 2026-12-13) |
| `net_smoke.py`, with and without 5 % loss | pass |
| `Tools/Validation/run_all.py` | 7/7 pass on 2026-12-13 (incl. 52/52 `.NET` contract tests) |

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
