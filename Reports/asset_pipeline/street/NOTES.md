# Street slice notes (WN01)

## Commands
- `python ASSET_PIPELINE_RECIPES/street/build.py` (the one batched build; runs everything below)
  - `sculta eval --scene --strict --out <glb> --draw <svg> -` and `sculta lint --json -` per module
  - `blender --background --factory-startup --python Tools/AssetPipeline/glb_to_fbx.py -- IN.glb OUT.fbx --report R.json`
  - `hullyeah eval -e 'c = load("<name>_proxy.glb") | decompose(max_hulls=<parts>, per_part=true)' --glb <name>_col.glb`
  - `jolteon eval <name>.jolt --no-strict --out <name>.png`
- `sculta spec`, `jolteon spec`, `hullyeah spec` for the languages.

## Tools and licences
| Tool | Version / commit | Licence |
|---|---|---|
| Sculta | 0.4.6 / 00e8244 | GPL-3.0 (dev tool only, nothing of it ships) |
| Hullyeah | 0.4.0 / da43dee | MIT or Apache-2.0 |
| Jolteon | 0.1.0 / 9c8e39d | MIT |
| Blender | 5.3.0 | GPL (dev tool only) |

## Licence fix: lettering
Sculta `text3d()` copies glyph shapes from GPL source into the exported mesh, so it was removed. BUS, 30 and
CORNER SHOP are now our own box strokes in the module files. All outputs were rebuilt afterwards. The contact-sheet
labels (also `text3d`) were dropped; the order is in the recipe README.

## Measured (this machine, last build)
- 15 modules, all strict watertight (`WT=ok NM=0 B=0` for every part). 9,056 tris for one of each module.
- Assembled street: 94 placements, 42,814 visual tris (sum of module counts).
- Largest modules: shop 2,042, block 1,616 tris.
- Colliders: shelter 4 UCX hulls (48 tris), bench 2 (24 tris).
- Time: Sculta stage 22 s (includes lint), whole build 150 s (includes Blender and rendering).
- Size: FBX + JSON 0.7 MB, reports 6.2 MB, recipes 0.06 MB.

## Validation
- Sculta lint warnings are present and accepted (`validation/*.lint.json`): PART_INTERSECTION (parts overlap on
  purpose, one part per material), FLOATING_SHELL (repeated items grouped in a part), THIN_WALL / EXTREME_ASPECT
  (road paint, window frames and glass).
- Jolteon strict oracle: both street renders PASS (fast engine). Contact sheet FAILS (path tracer 16 spp: CLIP on
  the ground plane, NOISE). It was inspected by eye and accepted as a preview.
- Previews checked by eye: `contact_sheet.png`, `street_overview.png`, `street_bus_stop.png`.

## What failed on the way
- Hullyeah decomposition of the visual shelter mesh gave one convex hull around the whole frame (shelter not
  enterable) or 25+ slivers. Replaced by box proxies (`ASSET_PIPELINE_RECIPES/street/colliders/`), one hull per box.
- Jolteon has no "city" environment preset (searched its source); `clear_day_sky` plus a sun light is used.

## Not run / limitations
- Nothing was opened in Unity. The axis mapping used by `layout.json` (Blender (x,y,z) -> Unity (-x,z,-y)) is derived
  from the export settings, not verified there. Check kerb side and sign facing on first import.
- Flat PBR colours only: no textures, no UV unwrap, no LODs. Use the `materials` table in `manifest.json` for URP
  materials; FBX does not carry roughness/alpha/emission reliably (assumed, not tested).
- Building backs and sides are blank. No collider files for modules other than shelter and bench.
- Right-hand traffic is assumed.

## Provenance and rights
All geometry is procedural, written as Sculta-Pipe scripts for this repo (AI-authored). No external models,
textures or fonts. The shop name and signs are generic.
