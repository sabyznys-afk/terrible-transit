# Asset pipeline recipes (WN01)

`REFERENCE -> SCULTA -> HULLYEAH -> BONEDRY (if needed) -> JOLTEON -> BLENDER -> UNITY`
Use only the stages an asset needs. All tools are development-only.

## Pick the tool

| Task | Tool | Recipe |
|---|---|---|
| Hard-surface parts, vehicles, props, buildings | Sculta | `bus/`, `street/` |
| The 14.5 m city bus | Sculta, Hullyeah, Blender | `city_bus_14m5/build.py` |
| Passenger characters and clips | Blender | `passengers_g01/build.py` |
| Mesh repair, LODs, convex colliders | Hullyeah | `bus/` (collider proxies and LODs) |
| Rigging, idle/walk clips | BoneDry | `passenger/` |
| Previews, contact sheets | Jolteon | `bus/*.jolt`, `street/` |
| Rocks and stone props | Loverocks | `rocks/` |
| Environment texturing, local and free only | Potemkin3D | `potemkin/` |
| Ambient occlusion experiments (not Unity runtime) | Fast-SDF-AO | `sdfao/` |
| Several engines in one job | Goal Planner | `../Tools/AssetPipeline/example_goal.json`, `bus/request.json` |
| FBX for Unity | Blender | `../Tools/AssetPipeline/glb_to_fbx.py` |

## Rules

1. Write one batched script per asset family and reuse macros; do not build part by part in chat.
2. Name every part; export with `--scene`. Model in metres, Z-up, front facing -Y (Unity +Z).
3. Colliders: run Hullyeah on simple box/cylinder proxies, not on the visual shell.
4. Do not decimate past what the silhouette survives; look at the comparison render.
5. No `text3d()` in shipped assets (GPL glyph shapes). Draw lettering as your own polygons.
6. Potemkin: `provider: local`, `providerFallback: none`, `allowPaid: false`. No model downloads.
7. Final Unity inputs go to `Game/Assets/Art/WN/<Slice>/` with a `manifest.json` holding SHA-256 checksums.
8. Record tool, commit, script and rights in the slice's `Reports/asset_pipeline/<slice>/NOTES.md`.

## Check

After rebuilding Passenger or Rocks: `python Tools/AssetPipeline/seal_manifest.py Passenger Rocks`.

`python Tools/AssetPipeline/verify_toolchain.py` (add `--assets-only` on a machine without the tools).
