# Gemini Master Takeover Report — Terrible Transit

Date: 2026-12-13
Active Agent: Gemini (Antigravity IDE)
Repository: `https://github.com/sabyznys-afk/terrible-transit`
Continuation Branch: `agent/G/G01-visual-renaissance` (branched from `agent/G/G01-benchmarks` at `2c1bbea3cf293353ab8719d6bc065ec1b7953be3`)
Working Worktree: `D:\TerribleTransitCo\TerribleTransitCo\.claude\worktrees\g01-benchmarks`

---

## 1. Verified Recovery Status of Claude's Work

Every local repository, worktree, branch, and staging folder was inspected without deleting or overwriting any existing branch or uncommitted state.

### 1.1 Work Committed and Pushed (`origin`)
Verified via `git ls-remote --heads origin`:
- `main` (`48d83a2906e948e6c5d39a9773f70f15bea41e5a`): `G01: suitcases over the network (BagState, grab and throw intents); steadier network step test`.
- `agent/G/G01-benchmarks` (`2c1bbea3cf293353ab8719d6bc065ec1b7953be3`): `G01: add four Toybox benchmarks, showcase scene and asset validation` (ahead 1 of `main`).
- `agent/D/D06-passenger-needs` (`3aaf83764214f4bcf8fb62fb1f281adb9581865f`): `D06: tell a client what its help did; test that the host follows the sent passenger id`.
- `wip/b01-profiler` (`e6ff35f855bda6ff58f74368f404ddacf0100637`): `B01: fix profiler recorders and passenger velocity in the benchmark; record measurements`.
- `wip/c02-ragdoll` (`2848438f929e93ab9ea728316833cf71e870ed0c`): `C02: WIP humanoid ragdoll (PlayMode 29/31, not for main)`.

### 1.2 Work Committed Locally But Not Pushed
Numerous local branches exist only in `D:\TerribleTransitCo\TerribleTransitCo` (see Section 5 for the full branch & worktree map), including:
- Lane branches: `agent/G/WN01-wrong-nebula` (`a5ce422`), `agent/audio/H01-audio-architecture` (`95284b7`), `agent/audio/H03-adaptive-music` (`8e86c78`), `agent/content/K01-route-chunk-format` (`87f3d40`), `agent/content/K02-stage1-routes` (`510c781`), `agent/content/K03-stage2-routes` (`b28a5be`), `agent/contracts/ENV02-test-asmdef` (`00c7cd2`), `agent/crew/BL-03-walking` (`1bd8c15`), `agent/interaction/*` (`C01`, `C02`, `C04`, `C10-C17`, `C10-driver-integration`), `agent/localization/L01-string-tables` (`7f3a314`), `agent/net/*` (`A02`, `A09`), `agent/orchestration/*` (`ENV03`, `ENV04`, `ENV05`, `T002`, `T003`), `agent/passengers/*` (`D01`, `D02`, `D03`), `agent/sim/*` (`B01`..`B05`), `agent/tools/ENV01-run-unity-wait` (`859015e`), `agent/ui/*` (`F01`, `F02`), `publish/WN01` (`78d065e` in `D:\TerribleTransitCo\wn01`).
- Integration/WIP/worktree branches: `integrate/A02` (`55f5659`), `integrate/B01` (`7fc7a53`), `integrate/C02` (`6931a4d`), `integrate/C10b` (`55f5659`), `integrate/D04` (`c71d706`), `integrate/K04` (`916b310`), `local-main-original` (`881eb27`), `wip/c02-ragdoll-port` (`c4f15c2`), and 8 `worktree-agent-*` branches (`3928494`, `c8b2b24`, `efd3158`, `8a167cc`, `f57b34a`, `ebefb4c`, `a170e42`, `08399ec`).

### 1.3 Uncommitted Work Recovered on Local Filesystem
- **`g01-benchmarks` worktree (`D:\TerribleTransitCo\TerribleTransitCo\.claude\worktrees\g01-benchmarks`):**
  Recovered **67 modified tracked files and 302 untracked files** comprising Claude's Toybox Visual Renaissance upgrade (now preserved on `agent/G/G01-visual-renaissance`):
  - **Custom URP Toybox Shader Suite (`Game/Assets/Art/WN/Shaders/`):** `Toybox.shader`, `ToyboxCommon.hlsl`, `ToyboxGlass.shader`, `ToyboxRain.shader`, `ToyboxSky.shader`.
  - **Lighting & Weather (`Game/Assets/Art/WN/` & `Game/Assets/Settings/`):** `ToyboxWeather.cs` (5 presets: `sunny`, `overcast`, `rain`, `fog`, `golden_hour` with shelter volumes `_TT_Shelter[8]`, wetness, puddles, rain streaks/splashes/tyre spray), `ToyboxSetup.cs` (4x MSAA, 4096 4-cascade soft shadows, SSAO, Neutral tonemapping, Bloom, Vignette, realtime ReflectionProbe), `UniversalRP.asset`, `UniversalRenderer.asset`.
  - **Showcase & Town Builder (`Game/Assets/Art/WN/Editor/`):** `ShowcaseScene.cs`, `TownBuilder.cs`, updated `BenchmarkBuilder.cs`, `BenchmarkValidation.cs`, `WNProofBuilder.cs`, `BenchmarkPerf.cs`.
  - **Upgraded Benchmarks & Recipes (`ASSET_PIPELINE_RECIPES/`):**
    - `city_bus_14m5/`: `optimise.py`, `surfaces.py`, updated off-white `#EDEDE5`, LOD0 reduced from 56,665 to 48,761 tris.
    - `passengers_g01/`: `cast.py`, `measure.py`, `people.py`, `review.py` upgrading all 8 passengers (`carl`, `gertrude`, `zed`, `brad`, `stan`, `sally`, `chad`, `karen`).
    - `crew_g01/`: `build.py`, `crew_cast.py`, `make.py` + 8 crew FBXs + palettes in `Game/Assets/Art/WN/Crew/`.
    - `benchmarks/building/` & `benchmarks/bus_stop/`: upgraded shopfronts/interior goods and taller 5.92 m bus stop sign.
    - `town/`: `buildings/`, `props/`, `streets/`, `traffic/`, `vegetation/` generating **55 Town asset folders** under `Game/Assets/Art/WN/Town/`.
  - **Owner-local security review (kept untracked, NOT committed to public repo):** `Documentation/MCP_SECURITY_REVIEW.md`.
- **Root `main` repo (`D:\TerribleTransitCo\TerribleTransitCo`):**
  Untracked Steamworks integration files: `Game/Assets/Plugins/x86_64/steam_api64.dll` and `Game/Assets/Scripts/Steamworks/` (`SteamworksNative.cs`, `SteamworksService.cs`, `TerribleTransit.Steamworks.asmdef`, `Tests/EditMode/SteamworksServiceTests.cs`). Left untouched.
- **`agent-a896c5542c8b681d6` worktree:**
  1 modified file: `Documentation/Production/data/v3_schedule.json`. Left untouched.

### 1.4 Generated Artifacts Available in Staging
- `D:\AIDevToolkit\staging\terrible-transit\benchmarks-2026-12-12\` (12/12/2026 2:34 PM): initial benchmark staging exports, recipes, reference scripts/screenshots, and reports.
- `D:\AIDevToolkit\staging\terrible-transit\benchmarks-2026-12-12-round2\` (12/12/2026 9:41 PM): round 2 benchmark staging exports and reports.
- `D:\AIDevToolkit\staging\terrible-transit\gemini-skill-check-2026-12-13\` (12/13/2026): Gemini `asset-gate` skill validation outputs for `Prop_CleaningCart` (`Prop_CleaningCart.fbx`, `Prop_CleaningCart_LOD0.glb`, `Prop_CleaningCart_half.glb`, audit & glTF JSONs).

### 1.5 Work That Appears Missing / Inaccessible
- Claude's ephemeral cloud workspace, shell history, and in-session conversation transcripts from the Anthropic cloud machine are not accessible from this local Windows host and cannot be recovered.
- `Crew` Unity prefabs (`Assets/Art/WN/Prefabs/Crew/*.prefab`) had not yet been generated by C# editor code despite the Blender FBXs existing in `Game/Assets/Art/WN/Crew/` — **implemented and verified in this session (`PassengerBuilder.BuildCrew()`)**.

### 1.6 Work That Required Fixes / Regeneration / Re-validation
- Fixed `ASSET_PIPELINE_RECIPES/town/buildings/arch.py` (`door()` outer architrave extended `-0.11 m` underground) and rebuilt `BM_ShopHouse` (3 variants) + all 6 `Town_*` buildings (`Town_Grocery`, `Town_Cafe`, `Town_HouseTall`, `Town_HouseWide`, `Town_Corner`, `Town_Commercial`), scrubbing local paths and resealing `manifest.json` (which also resolved `Town_Commercial.fbx`'s stale checksum).
- Updated `Tools/AssetPipeline/asset_specs.json` physical `size_m` for rebuilt `BM_ShopHouse` (`9.04 x 7.46 x 12.22` m) and upgraded `BM_BusStop` (`6.74 x 2.3696 x 5.92` m) without loosening triangle or material budgets.
- Added `PassengerBuilder.BuildCrew()` and wired it into `BenchmarkBuilder.Run()` so all 8 crew prefabs instantiate cleanly in `TT_Benchmarks.unity`.
- Fixed `ShowcaseScene.Build()` (`AssetDatabase.SaveAssets()`) and `BenchmarkBuilder.LodShot()` (`ToyboxWeather.Apply("sunny")` + `VolumeManager.instance.Update(...)`), eliminating all 4 `SetupColorLut colorAdjustments cannot be null` RenderGraph exceptions.
- Re-ran full `BenchmarkBuilder.RunAll`, `validate_assets.py --lod-copies`, `BuildPerfPlayer`, `TTBenchmarks.exe`, `verify_toolchain.py --assets-only`, and `Tools/Validation/run_all.py`.

---

## 2. Verified Toolkit and Tool-Version Inventory

Checked live on 2026-12-13 on Windows 11 (`NVIDIA GeForce RTX 4060`, `12th Gen Intel(R) Core(TM) i5-12400F`):

| Tool | Verified Version / Path | Status |
|---|---|---|
| Unity | `6000.4.0f1` (`C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe`) | Verified (batchmode showcase, validation, player build) |
| Blender | `5.3.0` (`D:/SteamLibrary/steamapps/common/Blender/blender.exe`) | Verified (headless rebuilds & `asset_audit.py`) |
| Toolkit Root | `D:\AIDevToolkit` | Verified (`check.ps1` 22/22 checks PASS across initial + narrowed runs) |
| Toolkit Python `.venv` | `Python 3.12.14` (`D:\AIDevToolkit\.venv\Scripts\python.exe`) | Verified (CoACD, librosa, coloraide, ffmpeg-normalize) |
| Looper `.venv-looper` | `pymusiclooper.exe` (`D:\AIDevToolkit\.venv-looper\Scripts\pymusiclooper.exe`) | Verified (`export-points` PASS, 86.1s) |
| System Python | `Python 3.14.6` | Verified (`run_all.py`, `validate_assets.py`, `verify_toolchain.py`) |
| .NET SDK | `9.0.312` | Verified (52/52 `Contracts.Tests.csproj` PASS) |
| Node.js | `v24.16.0` | Verified (`gltf-validator`, `gltfpack`, `gltf-transform`, `pixelfx`) |
| Git | `2.55.0.windows.5` | Verified |
| Antigravity CLI | `%LOCALAPPDATA%\agy\bin\agy.exe` | Verified (`game-toolkit 0.1.0` enabled) |

Toolkit `check.ps1` summary (2026-12-13):
- Checks 1–15 passed in initial `check.ps1` run (Blender vehicle gen, GLB/FBX audits + 2 negative checks, `gltf-validator` pass+fail, `gltfpack`, `gltf-transform inspect`, `coacd` hulls 108.2s, `engine_loop.py`, `librosa` loop/faded/fadeboth, `ffmpeg-normalize`); timed out at the 300s watchdog limit before finishing checks 16–22.
- Checks 16–22 (`pymusiclooper`, `coloraide`, `pixelfx`, `claude plugin validate/details`, `agy plugin list`, `mcp_probe.py`) passed 7/7 in the follow-up run (`exit 0`). Total: **22/22 PASS**.
- Note: `D:\AIDevToolkit\profiles\terrible-transit.json` has `"unity": ""` (blank); Unity path was resolved explicitly via standard Unity Hub path `C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe`.

---

## 3. MCP Integration Status

No MCP configuration files were modified. Verified state on 2026-12-13:

| Server / Tool | Scope / Config | Live Status in Gemini / Antigravity |
|---|---|---|
| `tt-goal-planner` | Project `.mcp.json` (`python Tools/AssetPipeline/planner_mcp.py`) | **Verified**: `python Tools/AssetPipeline/planner_mcp_test.py` passed **16/16** checks (`exit 0`, 4530-char schema, 4 engines planned/executed cleanly). |
| `blender` (`mcp-for-blender`) | Built-in / Claude user scope (`~/.local/bin/mcp-for-blender.exe`) | **Server handshake PASS** via `mcp_probe.py` (5.6s). **Live Blender socket offline**: Antigravity `call_mcp_tool(blender, get_addon_status)` returned `Could not connect to Blender at localhost:9876` (Blender GUI addon server not started). Security findings remain documented locally in untracked `Documentation/MCP_SECURITY_REVIEW.md`. |
| `mcp-for-unity` (10.1.0) | Owner desktop configuration | Not exposed in Antigravity IDE tool list; left untouched. |
| Antigravity `agy mcp list` | `C:\Users\arnos\.gemini\config\mcp_config.json` | CLI failed with `invalid character '\ufeff' looking for beginning of value` (UTF-8 BOM in existing config file). Not edited to preserve owner environment. |

---

## 4. Skill Discovery and Execution Status

- **Antigravity plugin (`agy plugin list`):** `game-toolkit` `0.1.0` (`enabled`), exposing `asset-gate`, `audio-check`, and `game-workflows`.
- **Repository skill registry (`AI/Skills/`, `AI/Registry/skills.json`):** 20 skills validated by `Tools/Validation/validate_skills.py` (`PASS skills ok`).
- **Live Skill Execution Verification (`game-toolkit:asset-gate` + `game-toolkit:game-workflows`):**
  Executed against a staging copy of `Prop_CleaningCart` in `D:\AIDevToolkit\staging\terrible-transit\gemini-skill-check-2026-12-13\`:
  1. Initial run on combined FBX (LOD0 + LOD1 + UCX) without palette PNG flagged `triangles 1098 > 800` and `missing images: ["tt_toybox_palette"]` (`exit 2`), demonstrating real defect detection.
  2. Full FBX against `D:\AIDevToolkit\profiles\terrible-transit.json` prop budget (`--max-tris 3000 --max-materials 2 --require-uvs`): **PASS (`exit 0`)**.
  3. Isolated LOD0 GLB (`Prop_CleaningCart_LOD0.glb`) with `tt_toybox_palette.png` against `ASSET_ACCEPTANCE_CRITERIA.md` prop LOD0 budget (`--max-tris 800 --max-materials 3 --require-uvs`): **PASS (`exit 0`)** — `792` triangles, `984` vertices, `1` material (`tt_toy`), `0` non-manifold edges, `0` loose vertices, `0` missing images, size `[1.3596, 0.56, 1.2043]` m.
  4. Khronos `validate.js` on `Prop_CleaningCart_LOD0.glb`: **PASS (`exit 0`)** — `0` errors, `0` warnings, `792` triangles.
  5. `gltfpack -si 0.5 -noq` + re-audit (`Prop_CleaningCart_half.glb`): **PASS (`exit 0`)**.
  6. `hulls.py` (CoACD) on `Prop_CleaningCart_LOD0.glb`: timed out at the 180s watchdog limit on thin multi-part mop/cart geometry (whereas `coacd` passed in 108.2s on `sample_vehicle.glb` in `check.ps1`).

---

## 5. Git Branch and Worktree Map

Checked via `git worktree list` and `git branch -a -vv`:

| Worktree / Directory | Branch | Commit | State |
|---|---|---|---|
| `D:\TerribleTransitCo\TerribleTransitCo` | `main` | `48d83a2` | Untracked Steamworks files (`Plugins/x86_64`, `Scripts/Steamworks`) |
| `...\.claude\worktrees\g01-benchmarks` | **`agent/G/G01-visual-renaissance`** (branched from `agent/G/G01-benchmarks` `2c1bbea`) | `2c1bbea` + session commit | Active Gemini Toybox Visual Renaissance branch |
| `...\.claude\worktrees\d06-passenger-needs` | `agent/D/D06-passenger-needs` | `3aaf837` | Clean (matches `origin/agent/D/D06-passenger-needs`) |
| `...\.claude\worktrees\agent-a679bc1d508a32469` | `worktree-agent-a679bc1d508a32469` | `3928494` | Clean (`BL-03` crew walking core) |
| `...\.claude\worktrees\agent-a896c5542c8b681d6` | `worktree-agent-a896c5542c8b681d6` | `c8b2b24` | Modified `Documentation/Production/data/v3_schedule.json` |
| `...\.claude\worktrees\agent-a8ecf0e8d93c7f7f6` | `worktree-agent-a8ecf0e8d93c7f7f6` | `efd3158` | Clean (`D04` passenger behaviour strategies) |
| `...\.claude\worktrees\agent-a9869933c3805ca73` | `worktree-agent-a9869933c3805ca73` | `8a167cc` | Clean (`K04` spawn tables) |
| `...\.claude\worktrees\agent-aa04da15fdbea3b93` | `worktree-agent-aa04da15fdbea3b93` | `f57b34a` | Clean (`B01` ProfilerRecorder benchmarks) |
| `...\.claude\worktrees\agent-aad4d678d0de54c71` | `worktree-agent-aad4d678d0de54c71` | `ebefb4c` | Clean (`C10` driver input adapter) |
| `...\.claude\worktrees\agent-ac6b32cdabf31deeb` | `worktree-agent-ac6b32cdabf31deeb` | `a170e42` | Clean (`ENV06` registry/docs sync) |
| `...\.claude\worktrees\agent-ad14898a894c290ee` | `worktree-agent-ad14898a894c290ee` | `08399ec` | Clean (`C02` 16-bone ragdoll) |
| `D:\TerribleTransitCo\wn01` | `publish/WN01` | `78d065e` | Clean |
| `D:\TerribleTransitCo\publish2` (separate clone) | `main` | `8977de1` | Clean |

---

## 6. Updated Task Ownership Status

`AI/Registry/state.json` was inspected cleanly:
- `done`: `B02`, `C01`, `C04`, `D01`, `D02`, `D03`, `L01`, `T003`.
- `in_progress` (retained under `claude-code` until explicitly reassigned/finished): `A02`, `A09`, `B01`, `B03`–`B05`, `C02`, `C10`–`C17`, `F01`, `F02`, `G05`, `G06`, `H01`, `H03`, `J01`, `K01`–`K03`, `T001`, `T002`.
- `todo`: `K04` (note local unmerged branch `worktree-agent-a9869933c3805ca73` exists at `8a167cc`).
- **`G01`**: updated `agent` to `"gemini"` (`status: "in_progress"`) with verified takeover evidence on `agent/G/G01-visual-renaissance` (awaiting owner visual approval and gameplay integration).

---

## 7. Visual Renaissance Verification & Remaining Defects

### Verified Passes (2026-12-13)
- **Unity `BenchmarkBuilder.RunAll`:** `exit 0`, `failedChecks: 0`, `consoleErrorsDuringImport: []` (`Reports/asset_pipeline/benchmarks/unity_validation.json`).
- **Benchmarks (`validate_assets.py --lod-copies`):** 4/4 PASS (`unity=yes`):
  - `CityBus14`: `48,761 / 25,761 / 7,791` tris, 3 materials, 70 colliders.
  - `gertrude`: `3,848 / 1,871 / 646` tris, 1 material, valid humanoid rig.
  - `BM_ShopHouse`: `2,999 / 650 / 34` tris, 3 materials, 2 colliders, grounded at `z = 0.000`.
  - `BM_BusStop`: `3,576 / 1,188 / 566` tris, 3 materials, 9 colliders, 5.92 m sign.
- **Asset Integrity:** `verify_toolchain.py --assets-only`: **66/66** manifests PASS; `scrub_local_paths.py --check` on all 61 Toybox folders: **clean**.
- **Repo Validation (`Tools/Validation/run_all.py`):** **7/7** PASS (incl. **52/52** `.NET` contract tests).
- **Performance Player (`TTBenchmarks.exe` at `3440x1440` fullscreen, RTX 4060, i5-12400F, 40 passengers + 8 crew):**
  - `sunny`: `gameplay_chase` `19.12` ms median (`1.46M` tris, 36 SetPass), `cabin_first_person` `15.85` ms (`970k` tris), `stop_with_crowd` `19.35` ms (`1.26M` tris), `street_long` `14.48` ms (`1.13M` tris).
  - `rain`: `gameplay_chase_rain` `16.40` ms (`1.38M` tris), `street_long_rain` `13.42` ms (`1.05M` tris).
  - `fog`: `gameplay_chase_fog` `26.78` ms median (`2.02M` tris, 36 SetPass), `1348` MB max memory. `batches`/`drawCalls` report `null` (Unity standalone player profiler counters unavailable).

### Remaining Defects & Open Items
1. **Frame-time & triangle budget at `3440x1440`:** `gameplay_chase` (19.12 ms) and `gameplay_chase_fog` (26.78 ms, 2.02M tris) exceed the 16.6 ms / 1.5M targets (measured at 3440x1440 ultrawide with 4x MSAA, 4096 shadows, SSAO, and un-frustum-culled distant buildings). Needs 1080p baseline run plus LOD/shadow/MSAA tuning.
2. **CityBus14 LOD0 count:** `48,761` tris passes the 60k hard limit but still exceeds the 40k art target (`NOTES.md`).
3. **80 m stop visibility & street horizon (`07_stop_at_80m.png`, `02_gameplay_chase.png`):** Bus stop sign is partially behind the bus from the dead-center lane camera; bare green ground edge is visible beyond the end of the showcase street.
4. **Passenger pose/animations (`05_passenger_close.png`, `unity_runall.log`):** `stan.fbx` logs a 4.985 mm `UpperLegL/R` rig mismatch warning and `_LOD1` naming warning during import; idle sample pose shows slight arm flare and jacket-hip step. Live gameplay animation clips (walk/sit/fall) were not yet runtime-reviewed in PlayMode.
5. **Legacy unused proof FBXs (`Potemkin/`, `Rocks/`):** Still contain 78 pre-existing local paths when scanning all of `Art/WN` (`off style, not used`).
6. **Colour space:** Project remains in `Gamma` (`ART_STYLE_BIBLE.md` recommends `Linear` — pending owner decision).
7. **Cockpit & gameplay wiring:** `CityBus14`, the 8 `Crew` prefabs, and `Town` kit are verified in `TT_Benchmarks.unity`; gameplay scenes (`C10` stations, `G01` demo route) still use separate wiring until owner approves benchmark assets.

---

## 8. Prioritized Implementation Backlog

1. **Owner Visual Review & Decisions:** Review `docs/img/benchmarks/`, `docs/img/showcase/`, and `docs/img/weather/`; confirm `Gamma` vs `Linear` colour space and resolve `3,000` vs `800` prop triangle spec discrepancy between toolkit profile and `ASSET_ACCEPTANCE_CRITERIA.md`.
2. **Performance Pass for 60 FPS Target:** Add a 1080p windowed benchmark option, inspect why `gameplay_chase_fog` hits 2.02M tris (town LOD screen heights / second-row culling), and tune `CityBus14` LOD0 toward `<= 40,000` tris.
3. **Clean Up `stan.fbx` Rig & Passenger Pose Polish:** Fix `UpperLegL/R` 4.99 mm bone mismatch + `_LOD0` naming warning in `passengers_g01`, refine seated/idle arm clearance and walk foot contact.
4. **Showcase & Town Kit Polish:** Extend street backdrop / fog framing so ground plane edge does not show in long street shots; add per-asset Unity validation coverage (`BenchmarkValidation`) for `Town_*` and `Crew/*` prefabs.
5. **Gameplay Scene Integration (after Gate 7 Owner Approval):** Wire `ToyboxWeather`, `Crew` prefabs, `CityBus14`, and modular `Town` routes into the playable shift scenes while preserving `agent/D/D06-passenger-needs` separation.
