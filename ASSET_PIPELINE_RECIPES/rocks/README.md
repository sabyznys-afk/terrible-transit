# Street rocks (Loverocks)

Four seeded rock props, three LODs each, baked base colour / normal / ORM.

```
node ASSET_PIPELINE_RECIPES/rocks/build.mjs
```

Prerequisites (under `D:\TerribleTransitCo\toolchain`, override with `TT_TOOLCHAIN`):

- `wrong-nebula/src/loverocks` after `npm ci --ignore-scripts` (upstream source is not modified)
- Playwright Chromium: `PLAYWRIGHT_BROWSERS_PATH=<toolchain>/playwright node node_modules/playwright/cli.js install chromium`
- built `jolteon.exe`, and Blender 5.3 (`BLENDER_EXE` to override)

Why a browser: the Loverocks CLI and MCP only measure budget curves. Baking and GLB export exist only in the
web studio, so `build.mjs` serves it on 127.0.0.1 (Vite, closed on exit) and drives it with headless
Chromium/SwiftShader through upstream's `?quality-test` adapter and its "LOD pack" button.

Edit the `VARIANTS` table to change seeds, rock types or sizes. Outputs:

- `Game/Assets/Art/WN/Rocks/` FBX, textures, `manifest.json`
- `Reports/asset_pipeline/rocks/` validation JSON, contact sheet, notes
- merged GLBs and the Jolteon script stay in `<toolchain>/tmp/wn-rocks/glb` (not committed, to save space)
