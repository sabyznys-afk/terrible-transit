# rocks slice (WN01)

Evidence rung: implemented, with automated file checks. Not imported into Unity by this slice.

## Tool and licences
- Loverocks 1.0.0, commit `2b0d00cf5d962ed9351b8cd54cd6f4ed720b1332`, MIT. Upstream source unmodified (`git status` clean, checked).
- The bake samples upstream's `public/surface/relief-448.rgba`; its README says the erosion maps were baked with LibreTerrain
  (MIT and Apache-2.0 texts in upstream `licenses/`). Keep those notices with the project's third-party credits.
- Libraries used while generating (dev only, not shipped): three.js, meshoptimizer, three-mesh-bvh, xatlas, fflate; notices in upstream `licenses/`.
- Provenance: procedural from the seeds in `ASSET_PIPELINE_RECIPES/rocks/build.mjs`; no external models, no AI weights, no cloud.
  Rights: our reading is that the outputs are usable commercially (assumed, not legally reviewed).

## Commands
- `npm test` in loverocks: 49 tests, 49 pass, 0 fail (measured).
- `node node_modules/playwright/cli.js install chromium` with `PLAYWRIGHT_BROWSERS_PATH=<toolchain>/playwright`.
- `node ASSET_PIPELINE_RECIPES/rocks/build.mjs` (exit 0; serves on 127.0.0.1 and closes the server).

## Playwright 1.65.1 (measured, installed size)
Chrome for Testing 159.0.8154.6: chromium-1255 451.9 MB, headless shell-1255 286.7 MB; ffmpeg-1013 3.8 MB; winldd-1007 0.2 MB.
Downloads from cdn.playwright.dev (zips about 217 MB and 130 MB). Other builds in that folder belong to other sessions.

## Results (measured)
| variant | rock type / seed | size W x H x D m | source tris | LOD0/1/2 tris | seconds |
|---|---|---|---|---|---|
| Rock_Boulder | Split boulder / tt-boulder-01 | 1.40 x 0.95 x 1.34 | 93480 | 1986/492/128 | 76 |
| Rock_KerbStone | Path stone / tt-kerb-01 | 0.70 x 0.36 x 0.54 | 97448 | 1982/498/128 | 59 |
| Rock_Slab | Upright slab / tt-slab-01 | 1.35 x 1.50 x 0.66 | 103860 | 1998/498/128 | 34 |
| Rock_GraniteBlock | Coarse granite / tt-granite-01 | 0.90 x 0.44 x 0.54 | 74288 | 2000/498/128 | 45 |

- Textures: LOD0 512 px, LOD1/2 256 px (base colour, normal, ORM). Sizes in metres are chosen by us (uniform scale of generator units).
- Committed size: Unity folder 6.07 MB, this report folder about 1.3 MB, recipe 0.02 MB. PNG and FBX are Git LFS types.
- Khronos glTF Validator on the 4 merged GLBs: 0 errors, 0 warnings, 0 infos (`validation/*.gltf.json`).
- FBX reimported in Blender 5.3.0: 3 meshes each with the triangle counts above, expected metre sizes.
- Saved PNGs are pixel-identical (RGB) to the images embedded in the GLBs (36 of 36).
- Contact sheet: `contact_sheet.png` (Jolteon, `strict=PASS`, LOD0 only).

## Determinism (measured): NOT byte-identical
Rock_KerbStone exported twice in fresh browsers (`validation/determinism.json`). Last run: LOD0 and LOD2 GLBs identical;
LOD1 differs only in its base colour image (8 of 262144 channel values, max 8/255). Geometry, normal and ORM identical.
An earlier run had the same kind of difference in LOD0 (37 values, max 4) and LOD1 (24 values, max 8).
So: same seed gives the same mesh in these runs; a rebuild may change a few base colour texels. Cause not investigated.
FBX bytes not compared (the format stores timestamps; assumed to differ).

## What failed on the way
- Loverocks CLI/MCP cannot export GLB, so the web studio is driven instead.
- Normal studio page under SwiftShader did not finish loading within 120 s; `?quality-test` skips preview rendering.
- In that mode the single "Export GLB" button never selects a LOD (120 s timeout); "LOD pack" is used, once per texture size.
- Jolteon resolves `import()` relative to the script file, not the working directory.
- `Tools/AssetPipeline/glb_to_fbx.py` bug: it skips `*_LOD*` meshes for bounds, so an all-LOD file reports nonsense
  `bounds_m_zup`. build.mjs overwrites that field in the report; the shared script was not changed.

## Not run
Unity import, URP materials, LODGroup, colliders; `npm run test:glb`, `test:visual`, `test:budget`; real-GPU bake.

## Limitations
- ORM is R=AO, G=roughness, B=metal; URP Lit needs a converted mask (metallic R, smoothness A) or a custom shader.
- Each LOD has its own UVs, textures and material (3 materials per prop).
- Moss is set to 0: at these texture sizes it baked as flat angular green spots (first build, seen on the contact sheet).
- LOD2 (128 tris) changes the silhouette; the boulder's LOD2 base sits 0.067 m above the pivot plane.
- The boulder has a wide split; no collision meshes are provided.
- Front (+Z in Unity) follows the generator's default view; not checked in Unity.
- Merged GLBs stay in `<toolchain>/tmp/wn-rocks/glb` (not committed); `manifest.json` records their sha256.
