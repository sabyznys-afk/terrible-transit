# Potemkin3D recipe (strict free local mode)

Builds a 12 x 6 m street facade and pavement corner with Sculta, paints it with Potemkin3D's built-in procedural
painter (no AI model, no server), bakes intrinsic PBR and AO, and exports FBX + 1024 maps for Unity.

```
python ASSET_PIPELINE_RECIPES/potemkin/run.py
```

Needs: `<toolchain>/wrong-nebula/src/potemkin3D` with `npm ci`, the Sculta release binary, Playwright Chromium in
`<toolchain>/playwright`, Blender 5.3. Default toolchain root: `D:\TerribleTransitCo\toolchain` (`TT_TOOLCHAIN`).

| File | Role |
| --- | --- |
| `street_corner.sculta` | blockout geometry with UVs |
| `workflow.json` | Potemkin workflow; `__RUN_ID__` is filled in by `run.py` |
| `run.py` | guards, build, run, validate, FBX conversion, manifest |
| `drive.mjs` | foreground run through Potemkin's own `executeJob` |

Do not change without a new licence and cost review: `allowPaid:false`, `provider:"local"`,
`providerFallback:"none"`, `localBackend:"procedural"`, `check:false`, `checkPlanes:false`, `nameParts:false`,
no `localTail`. Upstream defaults are `provider:"fal"` and `check:true` (downloads SAM weights).

The result is a pipeline test, not shippable art. See `Reports/asset_pipeline/potemkin/NOTES.md`.
