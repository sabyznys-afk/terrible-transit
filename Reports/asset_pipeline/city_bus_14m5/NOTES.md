# 14.5 m city bus (candidate, not production)

Rebuild: `python ASSET_PIPELINE_RECIPES/city_bus_14m5/build.py`. Positions come from `Game/Assets/Layout/city_bus_layout.json` (DR-0004). Style: DR-0005.

| Tool | Version, commit | Licence | Role |
|---|---|---|---|
| Sculta | 0.4.6, 00e8244 | GPL-3.0-or-later | modelling from `gen.py` output |
| Hullyeah | 0.4.0, da43dee | MIT OR Apache-2.0 | LODs, convex colliders |
| Blender | 5.3.0 | GPL (tool only) | combine, palette atlas, FBX |

No tool code ships. Seat prototypes and sign lettering are reused from `ASSET_PIPELINE_RECIPES/bus` (own work, no `text3d`). No external models, textures or fonts. Rights reading: likely ours; **not legally reviewed**, and the output rights of a GPL modelling tool are still an open legal item.
