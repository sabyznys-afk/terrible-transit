# sdfao: Fast-SDF-AO street-corner experiment

Offline / preview lighting experiment only. **This is not a Unity integration** and nothing here
ships with the game. Results and limitations: `Reports/asset_pipeline/sdfao/NOTES.md`.

## Run

    python ASSET_PIPELINE_RECIPES/sdfao/run.py

## Toolchain (under `TT_TOOLCHAIN`, default `D:\TerribleTransitCo\toolchain`)

- `wrong-nebula/src/Fast-SDF-AO` (upstream clone, read only) and a built `sculta`.
- `w64devkit/2.12.0/`: extract `w64devkit-x64-2.12.0.7z.exe` from
  https://github.com/skeeto/w64devkit/releases/tag/v2.12.0 (`-o<dir> -y`).
  The script passes it as `CXX` and prepends its `bin` to the child process PATH only.
- `sdfao-node/`: `npm install --ignore-scripts three@0.187.0 three170@npm:three@0.170.0 playwright@1.57.0`
- Browser: `PLAYWRIGHT_BROWSERS_PATH=<toolchain>/playwright`, then
  `node <toolchain>/sdfao-node/node_modules/playwright/cli.js install chromium`
- Python with numpy and Pillow; Node 24.

## Files

- `street_corner.sculta`: the test mesh (original, no external models). Z-up, metres.
- `win_binmode.cpp`: **required on Windows**. Without it the upstream baker writes a corrupted
  (text-mode) field file while `--validate` still passes, because validation checks memory only.
- `run.py`: mesh, SDF bakes with `--validate`, upstream package test, renders, error metrics.
- `render.mjs`: local server on 127.0.0.1 (stopped at exit) and headless Chromium.
- `page.html`: WebGL2 harness (`patchMaterialWithSDFAO`, `TracedSDFAO`, a test-only analytic bus).
- `tsl.html`: WebGPU harness (`createSDFAONode` on `material.aoNode`).
