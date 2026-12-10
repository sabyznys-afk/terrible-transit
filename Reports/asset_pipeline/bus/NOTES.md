# WN01 bus slice notes

Evidence rung: implemented, with automated geometry and render checks. NOT imported into Unity, not human verified.

## Commands
- `python ASSET_PIPELINE_RECIPES/bus/build.py` (reproduces everything). Inside it:
  `planner_run.py request.json --out Reports/asset_pipeline/bus/planner` (plan_only first, then execute),
  `sculta lint --json`, `blender ... combine.py`, `blender ... glb_to_fbx.py`, `blender ... combine.py --verify`,
  `jolteon eval` (6 strict LOD renders), `ffmpeg xstack` (contact sheets).
- `bus_lod.glb` and the combined GLB are deleted at the end of a build (regenerable). The planner
  `manifest.json`/`receipt.json` still list `bus_lod.glb`.

## Tools and licences
| Tool | Version, commit | Licence |
|---|---|---|
| Sculta | 0.4.6, 00e8244 | GPL-3.0-or-later |
| Hullyeah | 0.4.0, da43dee | MIT OR Apache-2.0 |
| Jolteon | 9c8e39d | MIT |
| Goal Planner | 1e1db06 (gateway used from the Sculta examples folder) | MIT / Apache-2.0 files present |
| Blender | 5.3.0 | GPL (tool only) |
| ffmpeg | 9.1 | tool only |

All are development tools; no tool code ships with the game.

**Licence fix:** the destination signs first used Sculta `text3d()`, which copies glyph shapes from GPL source into
the mesh. They were replaced with polygons drawn for this project (`_dest_text`, `_route_text` in `bus.sculta`) and
all outputs were rebuilt. `request.json` contains no `text3d`. Open point: `bus_preview.png` and
`bus_blueprint.svg` carry Sculta's own view labels. They are report images and are not game inputs.

## Provenance and rights
Hand-written `.sculta` sources (written by an AI agent for this project). No external models, textures, fonts or
AI model weights. Materials are plain PBR factors.

## Measured (this machine, other agents running at the same time)
- Planner execution 50.5 s (22 products); Blender steps 50.9 s.
- Size 12.206 x 3.03 x 3.104 m with mirrors and plates; body 2.55 m wide, 12.0 m bumper to bumper (authored).
- 88 LOD0 parts (33 are seat instances sharing one mesh), 28 materials.
- Triangles: LOD0 40038, LOD1 21802, LOD2 16386, 56 UCX hulls 836.
  LOD1/LOD2 totals varied by a few triangles between rebuilds of the same geometry.
- FBX 1.46 MB.

## Hullyeah before/after (`hullyeah_compare.json`, `lod_compare.png`)
- Kept: all 88 part names and all material names. Watertight assert passed.
- Weld: 40038 -> 39880 triangles.
- Lost: pivots (49 offset nodes -> 0, geometry baked to world space) and instancing (63 shared meshes -> one per part).
  So the visual LOD0 is the untouched Sculta mesh; `combine.py` restores pivots on the LODs.
- Hullyeah's own totals: LOD1 19940, LOD2 9970. Not used everywhere: at those ratios number plates became
  4-triangle shapes, sign lettering broke up, glass showed shading artefacts and poles collapsed (seen in renders).
  Panels, glass, doors, plates and signs therefore reuse LOD0; poles, tyres and arch trims reuse LOD1 at LOD2.
- Collision: hulls of the visual shell would fill the cabin, so Hullyeah hulls the 56 boxes/cylinders of
  `collision.sculta`, one hull each, reported concavity 0.0%.

## Validation
- Sculta `--strict`: all parts watertight, non-manifold 0.
- Sculta lint: 0 errors, 132 warnings (84 part intersections, 18 near gaps, 14 multi-shell parts, 11 thin walls,
  5 aspect ratios). They come from mounted details, panes and instanced strips; they were not fixed.
- Jolteon `--strict`: 6 exterior, 4 interior, 4 prop and 6 LOD renders passed. The presets restrict the hero
  visibility check to the two main parts of the view, since other parts are hidden from most angles.
- FBX re-imported into Blender (`fbx_verify.json`): names, pivots, shared seat mesh and UCX parenting present.

## Not run / limitations
- No Unity import. Axis mapping (front -Y to Unity +Z, doors on Unity +X, i.e. right-hand traffic) is assumed.
- No UVs or textures. FBX may not carry transparency or emission: set up URP materials from `manifest.json`
  (`glass_tint` must be transparent).
- Unity does not build colliders from `UCX_` names, nor LODGroups from these names (LOD0 has no `_LOD0` suffix).
- Doors are posed closed; no animation. No emergency hatches, no cabin door gate.
- Jolteon's `fast` engine shows the glass nearly opaque; see `planner/bus_preview.png` for see-through glass.
- The blueprint SVG is post-processed (duplicate lines removed, packed into paths); XML parses, not viewed.
- The sculta, hullyeah and jolteon MCP servers were driven only through the Goal Planner.
