# Potemkin3D evaluation (WN01, slice `potemkin`)

Verdict: the GPU pipeline (plan, project, finish, PBR, AO, export) works locally at zero cost and keeps geometry
intact. The free procedural painter is not usable for game art. Real quality would need an image model, and none
was run.

## Versions and licences
- Potemkin3D 0.2.0, commit `6626577`, Apache-2.0, derivative of Patch Trompe (see its NOTICE / PROVENANCE.md).
- Sculta 0.4.6, Blender 5.3.0, Node 24.16.0, Playwright 1.64.1, GPU RTX 4060 (ANGLE D3D11).
- Asset provenance: geometry from `street_corner.sculta` (ours), texture from Potemkin's procedural code. No
  external models, images or weights. Upstream source not edited; one input folder added: `samples/tt_wn_potemkin/`.

## Commands
- `python ASSET_PIPELINE_RECIPES/potemkin/run.py` (runs sculta eval, `cli.mjs doctor`, `cli.mjs workflow-check`,
  `drive.mjs`, `glb_to_fbx.py`).
- In the clone: `node node_modules/playwright/cli.js install chromium` (browsers path on the toolchain drive),
  `node node_modules/vite/bin/vite.js optimize`, `npm run typecheck`, `npm test`,
  `npx vitest run <4 failed files> --testTimeout=60000`.

## Measured
| Item | Value |
| --- | --- |
| Workflow wall time (warm Vite cache) | about 100 s (two runs) |
| Paint step, 10 views at 512 px | 3.8 s, cost $0 |
| Painted coverage before `finish` | 52.3 % of texels; `finish` filled the other 47.7 % with colour fill |
| Triangles before / after / FBX | 306 / 306 / 306 |
| Bounds (Z-up) | 12.00 x 4.39 x 6.20 m, unchanged |
| Triangle corner positions before vs after (0.1 mm) | identical |
| Maps | base colour, normal, ORM, 1024 x 1024; AO in ORM red; metalness all 0 |
| Doctor | Node ok, browser ok, no fal key, no OpenRouter key |
| workflow-check | valid, `paidOperations: []` |

UVs were re-packed by the `seen` layout (UVs differ from the blockout; positions do not).

## Tests
- `npm run typecheck`: passed.
- `npm test`, run 1 (before Chromium was installed): 339 passed, 4 failed, 3 skipped.
- `npm test`, run 2: 337 passed, 9 failed. Failures were timeouts plus the symlink case; the machine was shared.
- Rerun of the 4 failing files with a 60 s timeout: 20 passed, 1 failed. The failure is `symlink` `EPERM`
  (Windows needs a privilege to create symlinks), so that path-escape check is not verified here.

## Why a paid call could not happen (read from source, then checked)
1. Workflow and every `run` step: provider `local`, fallback `none`, backend `procedural`. In `router.ts` that
   leaves no fallback provider.
2. `paidSteps()` returns nothing for this workflow; `drive.mjs` refuses otherwise.
3. `automation/runtime.mjs` aborts browser requests to the fal / OpenRouter proxies and hosts when `allowPaid` is
   false. This is browser-side; it does not cover the `/api/hf` weight download.
4. No `FAL_*` / `OPENROUTER_*` environment variable and no `.env` / `.env.local` in the clone; `run.py` refuses
   to start if either appears. The Vite proxies cannot authenticate without them.

Traps: default provider is `fal`; `check` defaults to true (SAM download); `localTail` with fallback `none`
switches the fallback to `fal` (`pipeline.ts`).

## NOT RUN
- ComfyUI, diffusers, Hunyuan3D-Paint backends: no weights downloaded, no server.
- SAM / MoGe fidelity checks (weights / fal), part naming, PATINA PBR, TexFusion, SDS, KTX2 export, DCC sync.
- `job-start` end to end: attempted, failed (below). Unity import: another agent's slice.

## Licence audit of the diffusion backends (not legal advice)
- Hunyuan3D-Paint: BLOCKED. The official Hunyuan3D 2.1 licence (github.com/Tencent-Hunyuan/Hunyuan3D-2.1,
  LICENSE) defines the Territory as worldwide excluding the EU, UK and South Korea, and forbids using the works or
  outputs outside it. A Steam release sells there. Read on 2026-12; other Hunyuan versions not checked.
- ComfyUI default checkpoint in the source is `flux1-dev-fp8`: FLUX.1 [dev] licence is non-commercial for the
  model (it says outputs may be used commercially). Treat running it for this game as BLOCKED without a licence
  from Black Forest Labs.
- diffusers server: depends entirely on the chosen model; none chosen or audited.

## Visual quality (honest)
Poor. See `before_*.png` vs `after_*.png`.
- One olive tint everywhere; the style prompt only seeds a colour, so "brick", "render" and "concrete" are ignored.
- Visible radial streaks, checker moire and view-boundary seams on the wall; windows and door get the same masonry.
- Pavement is mostly flat fill with pale blue smears. Likely cause (from `local.ts`): the painter skips pixels with
  `b > r + 14 && b > 175` as sky, and the up-facing clay is bluish. Adding 2 floor views did not help.
- Use only as a placeholder or pipeline smoke test. Do not ship.

## Failures and workarounds
- Vite 8 / Rolldown on this machine stalled at 0 % CPU while bundling. Raising `UV_THREADPOOL_SIZE`,
  `ROLLDOWN_WORKER_THREADS`, `ROLLDOWN_MAX_BLOCKING_THREADS` let the dependency pre-bundle finish (several
  minutes). Root cause not proven. Until it was cached, jobs failed with the 30 s `page.goto` timeout.
- `job-start` (background worker): steps took up to about 90 s each and ended in `page.evaluate: Target crashed`
  after painting; earlier attempts ended in `Target crashed` / closed browser. The same steps run through
  `executeJob` in the foreground finished. Cause not established.

## Files here
`before_*.png`, `after_*.png`, `before_sculta.png`, blockout and painted GLB, `validation.json`, `results.json`,
`job_events.ndjson`, `doctor.json`, `workflow_check.json`, `workflow_resolved.json`, `fbx_report.json`.
Final Unity inputs: `Game/Assets/Art/WN/Potemkin/`. The ORM needs repacking for a URP Lit mask map (assumed; not
tested in Unity).
