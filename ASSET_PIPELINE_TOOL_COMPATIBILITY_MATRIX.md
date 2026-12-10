# Asset pipeline: tool compatibility matrix

Measured on one Windows 11 PC, 2026-12-09/10. Pins: `Tools/AssetPipeline/toolchain.lock.json`.
All tools are development-only. Unity evidence: `Reports/asset_pipeline/unity/`.

## Status

| Tool | Commit | Licence | Installed | Intended assets | Verdict |
|---|---|---|---|---|---|
| Sculta 0.4.6 | `00e8244` | GPL-3.0-or-later | built | bus, props, buildings | use (never bundle) |
| Hullyeah 0.4.0 | `da43dee` | MIT OR Apache-2.0 | built | colliders, LODs | use, with limits |
| BoneDry 0.2.0 | `336d4b4` | MIT OR Apache-2.0 declared (only MIT file) | built | character clips | use, needs Blender fix-ups |
| Jolteon 0.1.0 | `9c8e39d` | MIT | built (CPU) | previews, contact sheets | use |
| Loverocks | `2b0d00c` | MIT | npm ci | rocks, stones | use |
| Potemkin3D | `6626577` | Apache-2.0 | npm ci | environment textures | pipeline works; free painter output not shippable |
| Fast-SDF-AO | `78811c3` | MIT | source + w64devkit | AO reference images | preview only |
| Goal Planner | in Sculta repo | GPL-3.0 (with Sculta) | project MCP | multi-engine jobs | use |
| Sillage | `134c005` | PolyForm Noncommercial | not installed | none | research only |
| RootCause | n/a | n/a | not available | none | blocked |

## Capabilities, formats, Unity

| Tool | Verified here | Export formats used | Into Unity | Main limitations |
|---|---|---|---|---|
| Sculta | strict watertight multi-part scenes, materials, blueprints, lint | GLB, PNG, SVG | via Blender FBX | no UVs/textures in these assets; `text3d()` carries GPL glyphs; chamfer instead of rounded bevel in some cases |
| Hullyeah | weld, LOD, per-proxy convex hulls | GLB | via Blender FBX (UCX_ hulls) | loses pivots and instancing; aggressive LOD breaks thin parts; hull proxies needed |
| BoneDry | biped skin, idle and walk clips | unity.glb + avatar JSON | via Blender FBX, Generic rig | flat skeleton needs rebuilding; Humanoid untested; walk is in place |
| Jolteon | strict renders, contact sheets | PNG | preview only | no city preset; not the Unity renderer |
| Loverocks | 4 seeded variants, 3 LODs, baked PBR | GLB | via Blender FBX | CLI cannot export (own driver); base colour not byte-deterministic; ORM needs remapping; no colliders |
| Potemkin3D | local procedural paint, intrinsic PBR, AO, geometry preserved | GLB, PNG | via Blender FBX | 52 % of texels painted; default provider is paid `fal` and default check downloads weights |
| Fast-SDF-AO | SDF bake, AO in WebGL2/WebGPU | F16 volume, PNG | **no** Unity integration | upstream baker corrupts files on Windows without our shim; moving objects cast no AO |
| Goal Planner | plan_only, 4-engine run, reuse, rollback | receipts JSON | n/a | needs binaries on PATH; texture maps lost in the plain conditioned -> BoneDry chain |

## Benchmarks and token savings

Full tables and method: `ASSET_PIPELINE_BENCHMARKS.md`. Tokens are o200k counts (not Claude's tokenizer).

| Same test | Result |
|---|---|
| 3 assets, Sculta + core spec vs standalone Blender Python | Sculta 47 % fewer tokens |
| same, but a Blender helper library already exists | **Blender 14 % fewer** |
| same, Sculta agent reads the full SKILL.md | **Blender 36 % fewer** |
| Cold CLI time per asset | Sculta 0.5-0.8 s, Blender 5.0-7.8 s |
| Planner unchanged repeat vs rerunning 3 CLIs | 52 vs 885 tokens |
| Planner leaf edit | 242 vs 317 tokens, but slower (4.6 s vs 2.0 s) |

Token savings were not measured for Hullyeah, BoneDry, Jolteon, Loverocks, Potemkin3D or Fast-SDF-AO.
