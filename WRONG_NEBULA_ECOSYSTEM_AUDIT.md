# Wrong-Nebula ecosystem audit

Date: 2026-12-09. Scope: offline asset production for Terrible Transit (Unity 6 URP, may be sold on Steam).
Source: local clones under `D:\TerribleTransitCo\toolchain\wrong-nebula\src` (read-only), plus a few public web pages.
Licences: [THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md](THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md).

Status values: **APPROVED(dev)** = may be used on a developer machine to make assets, never bundled in the game.
**BLOCKED** = not cleared for use now (licence, or simply not built/tested/needed). **RESEARCH-ONLY** = never in production.

## 1. Pinned tools

| Tool | Commit (`git rev-parse HEAD`) | Nearest tag (`git describe`) | Licence (file) | Status |
|---|---|---|---|---|
| sculta | `00e82449f6bc806a746f0d839e329c84250fed1c` | v0.4.6 +116 | GPL-3.0-or-later | APPROVED(dev), see text3d caveat |
| hullyeah | `da43dee73d5c20b9f2c15b2b71158d02223973be` | v0.4.0 +6 | MIT OR Apache-2.0 | APPROVED(dev) |
| bonedry | `336d4b4876caeeb7813a79639697c00359a92f07` | v0.1.0 +16 | MIT (see note in licence doc) | APPROVED(dev) |
| jolteon | `9c8e39de6ce9875bf9a58c1df6aaad254bfb721c` | v0.1.0-baseline +21 | MIT | APPROVED(dev), CPU build |
| loverocks | `2b0d00cf5d962ed9351b8cd54cd6f4ed720b1332` | none | MIT | APPROVED(dev); upstream tests not run |
| potemkin3D | `6626577c2d3a676f986ad40d4bfbc171a05ce28f` | none | Apache-2.0 (media separate) | APPROVED(dev) for the local procedural provider only; AI providers and sample media BLOCKED |
| Fast-SDF-AO | `78811c3b223273c4866ca6bda732567106ceafcb` | none | MIT | APPROVED(dev) for preview experiments only; untested here |
| sillage | `134c0055cde90667c1e59dfa66f083b2b93b4e61` | v0.1.0-alpha.1 | PolyForm Noncommercial 1.0.0 | **RESEARCH-ONLY**, not installed |
| planner | `1e1db06238b01cd6099c2e44b922b7e0f26125d1` | none | MIT OR Apache-2.0 | BLOCKED (not adopted, see 3) |
| skills | `e7fd434cec6b31982148a5e0b7bde4e1b89a05b4` | none | MIT | BLOCKED (not installed) |
| caulker | `6b67119bb24fc5b664a3f96ece4084267888717a` | v0.3.0 | MIT OR Apache-2.0 | BLOCKED (not built or tested) |
| procgen-kit | `06f703e1b187d983397ca53edc04796c6b309507` | none | MIT (+ BSD-3 geogram) | BLOCKED (not built or tested) |
| RootCause | not available | n/a | unknown | BLOCKED (see 4) |

Tags were read from the clones; GitHub Release pages and release binaries were not checked or downloaded.

## 2. Per tool

| Tool | What / interfaces | Install requirements | Known limitations relevant here |
|---|---|---|---|
| sculta | Declarative mesh modelling; CLI, MCP, WASM; GLB/OBJ/STL; preview PNG, SVG drawing. Bundles `examples/goal-planner` | Rust >= 1.82; no C compiler used | `text3d` font is A-Z, 0-9 and `- . _ :` only; GLB import/export does not preserve everything (`docs/reference/language-and-formats.md`) |
| hullyeah | Mesh conditioning: remesh, decimate, UV, bake, LOD, collision hulls; CLI, MCP, WASM | Rust; no external crates | GPU baking is Apple Metal only; release-profile test run failed here (see 5) |
| bonedry | Rigging, kinematics, animation; CLI, `bonedry mcp`, WASM; `addons/` | Rust | Release-profile tests do not compile (see 5) |
| jolteon | Headless renderer; CLI, MCP, WASM; optional Metal/Vulkan | Rust; Vulkan only with `--features gpu` | Vulkan backend ignores surface shader programs (`ROADMAP.md`) |
| loverocks | Procedural rocks (Rust/WASM + Three.js); web UI, CLI, MCP | Node >= 22.12; prebuilt WASM in `src/wasm/` | Simplifier tolerance is not a surface-distance guarantee; fracture options can exceed the triangle budget |
| potemkin3D | Texture projection/atlas pipeline; web UI, CLI, MCP | Node; Playwright Chromium; Python 3 for some scripts | Generated textures can hallucinate and seam; some effects are runtime shaders, not in the GLB; hosted providers cost money |
| Fast-SDF-AO | Three.js SDF AO/GI library; `bake-sdf` CLI | Node, `three >= 0.170`; no lockfile; C++ source for static bake (`tools/bake_sdf.cpp`), no compiler on PATH | Web renderer, not a Unity component; moving objects: max 16, rigid only |
| sillage | Painted Gaussian-splat web engine; API, CLI, MCP | Not installed | Alpha; noncommercial licence |
| planner | Stdlib-only cross-engine MCP gateway (`gateway.py`) | Python >= 3.10, engine binaries | Expects Clipen and RootCause as optional engines |
| skills | One agent skill (`sprite-stacking-stack`) | `npx skills add` or curl from a remote site | Depends on `flareup`, which was not publicly reachable; 2D sprite workflow, not needed |
| caulker | CSG level architecture with leak/navmesh checks; CLI, MCP, WASM | Rust | Targets Quake/Godot/USD formats, no Unity exporter listed |
| procgen-kit | LLM-driven parametric kit modeller | CMake >= 3.24, C++20, Python; model API key or local server | Needs a model server or key; extra model weights for some tools |

## 3. Planner: two different gateways

- The pipeline (`Tools/AssetPipeline/planner_run.py`) runs `sculta/examples/goal-planner/gateway.py`, pinned with sculta (GPL).
- `wrong-nebula/planner` is a separate, newer repo (parallel execution, caching, six engines). It was inspected only; its tests were **not** run. Adopting it needs its own test pass.

## 4. RootCause availability (checked 2026-12-09)

- `https://github.com/wrong-nebula/rootcause` returned HTTP 404.
- `git ls-remote` for `rootcause`, `Rootcause`, `root-cause` asked for credentials (not publicly readable).
- No repo of that name appears in the account's public repository listing.
- Upstream docs describe it as an optional local `rootcause mcp` binary. **Conclusion: not publicly available; BLOCKED.** Nothing is claimed about a private version.
- Side note: `wrong-nebula/forma` (linked from several READMEs) resolves to the same HEAD commit as sculta.

## 5. Upstream tests measured on this PC (Windows 11, rustc 1.92.0 GNU)

| Suite | Profile | Result | Note |
|---|---|---|---|
| sculta | release | 360 passed, **1 failed** | `fs_roots::tests::mcp_root_args_reject_unknown_flags` assumes `/tmp` exists |
| jolteon | release | 62 passed, 0 failed | CPU build |
| hullyeah | dev | 44 passed, 0 failed | Release-profile run hit "Access is denied" copying example exes |
| bonedry | dev | 103 passed, 0 failed | Release-profile test build fails to compile (`panic=abort`) |
| goal planner examples (`sculta/examples/goal-planner`) | n/a | 9 passed, 0 failed | |

Logs: `D:\TerribleTransitCo\toolchain\tmp\test_*.log` and `planner_tests.log` (the two release-profile failures were reported by the build session; they are not in the current logs).
**Not run:** loverocks, potemkin3D, Fast-SDF-AO, sillage, planner, caulker, procgen-kit test suites.

## 6. Other repos in the account, not adopted

Licences in this table were not read from files.

| Repo | Why relevant | Why not adopted |
|---|---|---|
| clipen | 2D vector CAD; signage/decals; a planner engine | Not in this task's scope; licence unclear in listing |
| hypbr | Procedural/neural PBR materials | Candidate for later; not audited |
| coevolution | Paint-to-geometry architecture | Depends on image models |
| opencastle | Procedural architecture kits | Medieval theme, not a city bus game |
| texelatlas | 3D graphics technique guide with MCP | Reference, not an asset tool |
| afntc, radiant, 24-light-experiments, osabt-renderer | Rendering / texture compression | Three.js or Metal, not Unity URP |
| idol-metal | Image-to-3D | Apple silicon only; model weights |
| tinyNeDO, JoltPhysics (fork) | Physics | Unity physics already used |
| meshoptimizer, bc7enc_rdo, astc-encoder (forks) | Mesh/texture optimisation | Use the original upstreams if needed |
| Plakt | Poster generation | Mac only, no licence listed |
| action-equivariance-3d | 3D world-model research | GPL research code |
| procgen-hy4 | Variant of procgen-kit | Same reasons as procgen-kit |
