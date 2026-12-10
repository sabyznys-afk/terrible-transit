# Passenger (proof b): skinned character with idle and walk

    python ASSET_PIPELINE_RECIPES/passenger/build.py

Needs the wrong-nebula toolchain (`Tools/AssetPipeline/wn_env.py`), Blender 5.3 and ffmpeg.

| File | Role |
|---|---|
| `passenger.sculta` | low-poly body, one named part per colour |
| `passenger.bd` | 16-bone skeleton, staged skin binding, `refine_skin`, `idle` + `walk` clips, lint |
| `fix_hierarchy.py` | BoneDry flat GLB to hierarchical, single-mesh, -Y facing GLB with hard edges |
| `convert_fbx.py` | shared `glb_to_fbx.py` plus removal of the importer's bone-shape mesh |
| `verify_fbx.py` | fresh re-import of the FBX: skin, motion, cracks, scale, facing; renders frames |
| `preview.jolt` | Jolteon character preview preset (change the import path to reuse it) |
| `build.py` | runs all of the above and writes `manifest.json` |

Output: `Game/Assets/Art/WN/Passenger/` (FBX + manifest), `Reports/asset_pipeline/passenger/` (previews, reports, NOTES.md).

Rules when changing the character:
- author facing +X (BoneDry `walk_cycle` direction); the fix script turns it to -Y;
- keep every Sculta part at `smooth(angle=180)` so no vertex is split before skinning;
- keep each clip a whole number of 24 fps frames (walk length = stride / speed);
- the build stops if BoneDry lint (`--strict --deny-warnings`) or any FBX check fails.
