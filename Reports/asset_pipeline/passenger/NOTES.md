# Passenger (proof b) notes

Evidence rung: implemented, automated checks passed in Blender. **Not run: Unity import, Humanoid avatar
creation, in-engine playback, performance.**

## Command and tools

    python ASSET_PIPELINE_RECIPES/passenger/build.py      # exit 0, run from an emptied output folder

| Tool | Version / commit | Licence |
|---|---|---|
| Sculta | 0.4.6, 00e82449f6bc | GPL-3.0 (dev tool only; assumed not to cover the model it outputs, not legally reviewed) |
| BoneDry | 0.2.0, 336d4b4876ca | MIT |
| Jolteon | 0.1.0, 9c8e39de6ce9 | MIT |
| Blender | 5.3.0 (headless) | GPL tool; output is ours |
| ffmpeg | 9.1 (contact sheet tiling) | tool only |

Provenance: mesh, skeleton, weights and both clips are generated from the scripts in the recipe folder.
No third-party model, texture, motion capture or AI generation. The clips are BoneDry's procedural
`idle_breathe` and `walk_cycle`. No tool code ships with the game.

## Measured (Blender re-import of the FBX; `fbx_verify.json`)

- 1 armature, 24 bones (16 + 8 BoneDry twist bones), 1 skinned mesh, 8 material slots
- 1512 triangles, 1395 vertices, 0 unweighted, minimum weight sum 1.0
- height 1.752 m, lowest rest vertex z = 0.000, toes point to -Y
- `passenger|idle` 4.0 s, `passenger|walk` 0.833 s, both 24 fps, loop seam gap 0 m
- walk: foot_L bone travels 0.467 m, largest vertex move 0.337 m; frames 6 and 11 move 0.254 / 0.201 m from frame 1
  (1395 and 1393 vertices move over 1 mm)
- idle: largest vertex move 0.039 m (frames 25 and 49: 0.038 / 0.012 m)
- lowest vertex over the clip: walk -7.4 to +0.5 mm, idle -5.6 to -0.1 mm
- split-vertex cracks: 0 m in both clips
- FBX 411 KB; build steps about 30-40 s in total (`timings_s.json`)

## Lint

- BoneDry `--strict --deny-warnings`: exit 0 for the packed export and for each clip on its own
  (lint: foot slide, LDLJ, skin collapse; swept collision off). It also exited 0 on an earlier build with
  6.8 cm cracks, so it does not detect that defect; `verify_fbx.py` does.
- `refine_skin(gate=true)` kept the original weights for jacket and backpack (see `bonedry_eval.json`).
- Sculta `--critique`: warnings only (`sculta_lint.txt`): intentional part overlaps and two-shell parts.

## Conversion problems found and how each is handled

| Problem | Handling |
|---|---|
| BoneDry GLB bones are flat siblings with world-space keys (parent only in `extras.bonedry_parent`) | `fix_hierarchy.py` rebuilds the tree and converts to local keys |
| `.unity.glb` bakes twist-bone tracks into the first packed clip only (walk 48 channels, idle 32) | missing bones keep their rest offset from the parent |
| `walk_cycle` poses only upper arm and forearm, so hands would stay behind | `secondary_chain` on hands, halflife 0.0001 s |
| `walk_cycle` walks along +X | authored facing +X, turned -90 deg about up in `fix_hierarchy.py` |
| Default pelvis bounce is highest at heel strike; leg IK ran out of reach and the foot lifted about 5 cm | `bounce=-0.011`, stride 0.8 m, rest knee 7 cm forward |
| Clip lengths off the 24 fps grid of the FBX bake | 24 fps, walk exactly 20 frames, idle 96 |
| `refine_skin` pulled hard-edge split vertices apart (6.8 cm walk, 1.4 cm idle) | skin the unsplit mesh, add hard edges afterwards |
| Binding every part to all bones put forearm weight on the backpack | staged `bind_skin` (a call only sees bones added before it) |
| Shared `glb_to_fbx.py` exports Blender's glTF bone-shape `Icosphere` (80 tris, 1 m radius) | `convert_fbx.py` removes it and re-exports. **Worth fixing in the shared script.** `fbx_convert_report.json` is from before the removal, so its triangle count and bounds include it |
| Quaternion sign flips | hemisphere-aligned when keys are rewritten; no flip found by BoneDry lint |

Axis and scale: armature scale 1,1,1 on re-import, `FBX_SCALE_ALL`, -Y front (Unity +Z expected, not checked).
Bone roll is whatever BoneDry's shortest-arc rest rotation gives (local +Y along the bone); not adjusted.

## Humanoid suitability (assumed, not tested)

`manifest.json` lists the 15 bones Unity requires plus Chest. BoneDry's `unity_avatar.json` has no hand
entries and its skeletons have no hands unless authored, so it is not enough for Humanoid as it stands.
No neck, shoulder, toe or finger bones; rest pose is an A-pose, so the avatar setup must enforce T-pose.
Generic import is the lower-risk first choice. FBX take names are `passenger|idle` and `passenger|walk`.

## Limitations

- Low-poly placeholder quality: no UVs or textures, flat material colours, simple mitten hands and face.
- Walk is in place (nominal 0.96 m/s); move the transform at that speed to avoid foot sliding.
- Idle has a slight sway velocity kink at the loop point (from reading `idle_breathe`; not measured).
- `preview_jolteon.png` shows the rest pose only; motion previews are `walk_sheet.png` / `idle_sheet.png`
  (side and front rows, 8 frames each, rendered from the FBX with Blender Workbench).
- `bonedry_walk_sheet.png` is BoneDry's own sheet, before the hierarchy fix (faces +X).
