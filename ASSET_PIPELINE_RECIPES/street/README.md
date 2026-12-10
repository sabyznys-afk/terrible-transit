# Street kit (proof c)

Build everything: `python ASSET_PIPELINE_RECIPES/street/build.py` (needs the local wrong-nebula binaries and Blender,
see `Tools/AssetPipeline/wn_env.py`).

- `common.sculta`: PBR material macros (`tt_*`) and the window kit (holes, panes, frames, sills).
- `modules/*.sculta`: one module per file; `common.sculta` is prepended at build time.
- Lettering (BUS, 30, CORNER SHOP) is built from our own box strokes. Do not use Sculta `text3d()`: it puts glyph
  shapes from GPL source into the exported mesh.
- Outputs: FBX, `manifest.json`, `layout.json` in `Game/Assets/Art/WN/Street/`; GLB, SVG, lint, renders in
  `Reports/asset_pipeline/street/`.

Contact sheet order (left to right). Back row: townhouse, shop, block. Middle row: road, crossing, pavement, verge,
shelter, tree. Front row: bench, bus stop sign, road sign, street lamp, litter bin, bollard.

Pivots: buildings front-centre-base; all other modules centre-base (road surface is y=0, pavement top y=0.15).
