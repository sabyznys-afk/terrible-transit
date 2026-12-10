# WN01 Unity slice notes

Evidence rung: integrated (imported, prefabs and scenes built, rendered). Automated PlayMode proof is NOT green:
2 of the 5 new tests fail (test-code errors, see below). Not human verified. No player build made.

## Commands (repo root; `UNITY_EXE` = Unity 6000.4.0f1, URP 17.4.0)
- `Tools/Build/run_unity.ps1 -Mode compile` (first import)
- `Unity.exe -batchmode -projectPath Game -executeMethod TerribleTransit.WN.Editor.WNProofBuilder.RunAll -quit`
  (no `-nographics`; does import settings, materials, prefabs, scenes, validation, screenshots).
  Menu: Terrible Transit > WN Asset Proof.
- `Tools/Build/run_unity.ps1 -Mode playmode`, then `-Mode editmode`

Code: `Game/Assets/Art/WN/Editor/`, tests: `Game/Assets/Art/WN/Tests/PlayMode/`. Newtonsoft.Json (already a
transitive package) is used by the editor assembly. Generated: `Materials/ Prefabs/ Animation/ Scenes/` under
`Game/Assets/Art/WN/`. No third-party assets added.

## Measured
- First compile run 4172 s. It logged two `error CS0246` lines in the ShaderGraph package, which Unity's API
  updater fixed in the same run (next pass succeeded, Unity exit 0). `run_unity.ps1` still returned 2.
- Proof build, last run: 250 s, exit 0. PlayMode run 251 s, EditMode run 167 s.
- `validation.json`: 123 of 123 checks ok, 0 console errors, 1 console warning
  (`TT_CityBus` has `_LOD1` names but no `_LOD0`; the LODGroup is built by script).

| Asset | Result in Unity |
|---|---|
| Bus | 3.030 x 3.104 x 12.206 m; LOD0/1/2 40038/21802/16386 tris; 88 renderers per level; 56 convex colliders; front +Z, doors +X |
| Passenger | 1.752 m, 1512 tris, 24 skin bones, Generic avatar valid; clips idle 4.0 s, walk 0.8333 s, looping; faces +Z |
| Passenger, Humanoid | trial copy with automatic mapping: avatar valid and human, animation import warnings; retargeting not tested |
| Street | 15 modules match manifest size and triangles; shelter 4 and bench 2 convex colliders; axis probes pass (kerb, shelter, lamp, shopfront, road sign, stop flag) |
| Rocks | 4 variants, LODGroup, textured URP Lit, one convex collider (from LOD2); 20 placed in the rock zones |
| Potemkin | 12.0 x 6.2 x 4.39 m, 306 tris, textured; placed apart at z = 72 as a sample corner; texture not tuned |

## Tests
- EditMode (existing): 555 of 555 passed (`editmode_results.xml`).
- PlayMode (`playmode_results.xml`): 35 run, 33 passed, 2 failed. All 30 existing tests passed.
  - `BusSceneLoads`, `PassengerSceneLoads`, `IdleClipMovesSkinSlightly`: passed.
    Idle: max vertex move 0.054 m, 1395/1395 vertices over 1 mm.
  - `WalkClipMovesBonesAndSkin`: FAILED. The clip does play (1.50 loops, max vertex move 0.385 m, 1395/1395
    vertices over 1 mm), but the test measures foot distance from the first sample (foot_L 0.279 m) and compares
    it with the manifest's 0.42 m, which is a peak-to-peak value (`verify_fbx.py`). Fix: use the largest distance
    between any two samples. Not applied, not re-run.
  - `StreetSceneLoads`: FAILED. It expects 1 LODGroup but finds 21 (bus plus 20 rocks). Fix: count the bus's
    LODGroup only. Not applied, not re-run; the assertions after that line were not reached.
- The XML copies had local paths and user and host names replaced by placeholders.

## Adjustments made on import
- Passenger colours: the FBX holds linear factors, so they are converted to sRGB (project is Gamma colour space).
- Street metallic capped at 0.5 (manifest has up to 0.85): assumed to render too dark without baked reflections;
  not compared. Lamp emission scaled by 0.6.
- Rocks: lower LODs dropped to the LOD0 base (boulder LOD2 floated). ORM repacked into URP mask textures
  (`Materials/Rocks`, `Materials/Potemkin`).
- Potemkin FBX has a single node, so its prefab wraps it to keep the import rotation.
- Bus proof scene has five point lights in the cabin; they are not part of the prefab.

## Restored with git after the test runs
`Game/ProjectSettings/QualitySettings.asset` (antiAliasing changed), `Reports/b01_physics_benchmark.md`,
`Reports/profiler/b01_*` and `docs/img/demo.png` (rewritten by existing tests). Two new untracked profiler
captures (`b01_playmode_normal.data/.raw`, 17 MB) were deleted. The existing tests will rewrite these on each run.

## Remaining defects (seen in the PNGs, not fixed)
- `potemkin_corner.png` shows only a blank face: the detailed side appears to face +Z, away from the camera and
  the street (inferred; the textured front was never rendered). In `street_overview.png` it is a dark slab.
- Shadow edges are jagged and blocky (project URP settings, unchanged).
- Bus interior: bright spots on the ceiling from the fill lights and sun glints on the glass; no scenery outside.
- The street ends in a flat grey plane; building backs and sides are blank.
- Rocks look much darker and more detailed than the flat-colour street; the pale granite block can read as floating
  at a distance.
- Passenger and trees are placeholder low-poly quality. Both street passengers are the same model.

## Not run / not checked
- No Windows player build, no performance measurement of these assets, no LOD switching or transparency sorting check.
- Doors and wheels not animated. Walk is in place; no movement or foot-sliding check.
- Colliders exist only for the bus, shelter, bench and rocks (and the ground planes).
- `_HumanoidTrial` is temporary and deleted by the build.

## Follow-up by the orchestrator (supersedes the PlayMode result above)

Two assertions in the new tests were wrong and were fixed: foot travel is now the largest distance between any two
samples, and the street test identifies the bus's LODGroup by name. PlayMode rerun: **35 passed, 0 failed**
(`playmode_results.xml`, 2026-12-10, `Tools/Build/run_unity.ps1 -Mode playmode`).
