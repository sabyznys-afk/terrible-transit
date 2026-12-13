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

| Asset | LOD0 / 1 / 2 triangles (Blender) | Materials | Colliders | Unity checks |
|---|---|---|---|---|
| 14.5 m city bus | 56,665 / 25,177 / 8,747 | 3 | 70 | 15 of 15 |
| Passenger "gertrude" | 3,852 / 1,871 / 646 (3,906 / 1,899 / 690 with the larger hair and face) | 1 | 0 (by design) | 15 of 15 |
| Building bay (and two shop variants) | 2,978 / 717 / 40 | 3 | 1 | 15 of 15 |
| Bus stop (six props) | 2,970 / 1,090 / 526, largest prop 780 | 3 | 9 | 15 of 15 |

The Unity checks cover: prefab import, object presence, scale, size to 1 cm, pivot, facing, URP materials, material and
triangle budgets per LOD, LOD switch order, colliders present and hit by a ray, humanoid rig. The variants share the
bay's recipe; they are placed in the scene but not checked one by one.

The bus passes the hard limit (60,000) and misses the art target of 40,000.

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

Development player build, muted, 1920x1080, RTX 4060 and i5-12400F, 40 passengers in the scene
(`performance.json`). Nothing was measured on a weaker PC.

| View | Median | 95th percentile | Worst |
|---|---|---|---|
| Chase camera | 3.24 ms | 3.97 ms | 4.69 ms |
| Cabin | 3.42 ms | 4.15 ms | 4.71 ms |
| Stop with the crowd | 3.39 ms | 4.02 ms | 4.61 ms |

At most 441,939 triangles, 14 SetPass calls and 704 MB. The batch counter read 0, so batches were not measured.

| Check | Result |
|---|---|
| EditMode tests | 598 passed, 0 failed, 1 skipped |
| PlayMode tests | 156 of 156 on the second run |
| Windows player build | exit 0 |
| `net_smoke.py`, with and without 5 % loss | pass |
| `Tools/Validation/run_all.py` | all listed checks pass |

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
