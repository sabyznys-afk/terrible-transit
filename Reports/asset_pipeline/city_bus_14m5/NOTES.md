# 14.5 m city bus (candidate, not production)

Rebuild: `python ASSET_PIPELINE_RECIPES/city_bus_14m5/build.py`. Positions come from `Game/Assets/Layout/city_bus_layout.json` (DR-0004). Style: DR-0005.

| Tool | Version, commit | Licence | Role |
|---|---|---|---|
| Sculta | 0.4.6, 00e8244 | GPL-3.0-or-later | modelling from `gen.py` output |
| Hullyeah | 0.4.0, da43dee | MIT OR Apache-2.0 | LODs, convex colliders |
| Blender | 5.3.0 | GPL (tool only) | combine, palette atlas, FBX |

No tool code ships. Seat prototypes and sign lettering are reused from `ASSET_PIPELINE_RECIPES/bus` (own work, no `text3d`). No external models, textures or fonts. Rights reading: likely ours; **not legally reviewed**, and the output rights of a GPL modelling tool are still an open legal item.

## Surfaces and geometry (2026-12-13)

- Every polygon carries its surface family in the second UV layer `Surface` (`benchmarks/common/surfaces.py`); `UVMap` stays first. Mapping: `optimise.family_of`.
- `optimise.py` merges coplanar faces and removes buried ones. A part may only be hidden by parts that are on screen whenever it is, so doors, ramp, hatch, roof-off views and luggage expose no holes.
- Interior parts have no `_LOD2` mesh; `verify.py` fails if one is exported.
- Triangles, measured in Blender from the FBX (`verify.json`): LOD0 48,761 (was 56,665), LOD1 25,761 (was 25,177), LOD2 7,791. The 40,000 art target is not met. Not measured in Unity.
- Off-white is `#EDEDE5` (style bible 4.1); it had been typed as `#E0E0D8` in `kit.py`.

