# wrong-nebula toolchain: install report

Measured on one PC (Windows 11, i5-12400F, 32 GB RAM, RTX 4060), 2026-12-09. Everything is a development tool:
nothing here is part of the game build. Licence details: `THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md`.

## Where it lives

- Tool root: `D:\TerribleTransitCo\toolchain` (override with `TT_TOOLCHAIN`), outside the repository.
- No PATH, registry or system setting was changed (`rustup --no-modify-path`). C: had under 3 GB free, so temp,
  cargo, npm and browser caches are kept under the tool root.
- Pins and licences: `Tools/AssetPipeline/toolchain.lock.json`.

## Install and verify

```powershell
.\Tools\AssetPipeline\setup_toolchain.ps1
```
```powershell
python Tools/AssetPipeline/verify_toolchain.py
```

`setup_toolchain.ps1` clones each tool at its pinned commit, installs Rust 1.92.0 (GNU host, no Visual Studio
needed) after a SHA-256 check of `rustup-init`, runs `cargo build --release --locked`, and `npm ci --ignore-scripts`.
It was written from the commands that were run by hand; the script itself has not been run on a clean machine.

## Installed

| Component | Version / commit | How | Smoke test |
|---|---|---|---|
| Rust toolchain | 1.92.0 x86_64-pc-windows-gnu | rustup, project-local | built all four engines |
| Sculta | 0.4.6 `00e8244` | cargo | PASS |
| Hullyeah | 0.4.0 `da43dee` | cargo | PASS |
| BoneDry | 0.2.0 `336d4b4` | cargo | PASS |
| Jolteon | 0.1.0 `9c8e39d` | cargo | PASS (CPU renderer; GPU feature not built) |
| Loverocks | `2b0d00c` | npm ci | see `Reports/asset_pipeline/rocks/NOTES.md` |
| Potemkin3D | `6626577` | npm ci | see `Reports/asset_pipeline/potemkin/NOTES.md` |
| Fast-SDF-AO | `78811c3` | source only | see `Reports/asset_pipeline/sdfao/NOTES.md` |
| Goal Planner | gateway in the Sculta checkout | Python, no packages | see `CROSS_ENGINE_GOAL_PLANNER_SETUP.md` |

Not installed: Sillage (non-commercial licence), RootCause (no public repository found).
Blender 5.3.0 and Unity 6000.4.0f1 were already installed.

## Upstream test suites on this PC

| Suite | Result | Note |
|---|---|---|
| Sculta (release profile) | 360 passed, 1 failed | `fs_roots::tests::mcp_root_args_reject_unknown_flags` expects a `/tmp` folder |
| Hullyeah (dev profile) | 44 passed, 0 failed | release-profile test run stopped with "Access is denied" copying example binaries |
| BoneDry (dev profile) | 103 passed, 0 failed | release-profile test build does not compile (`panic = "abort"`) |
| Jolteon (release profile) | 62 passed, 0 failed | |
| Goal Planner examples | 9 passed, 0 failed | |

## Known incompatibilities on Windows

- The Goal Planner looks for `target/release/<name>` without `.exe`: put the release folders on PATH
  (`Tools/AssetPipeline/wn_env.py` does).
- Unity has no glTF importer in this project. Assets go GLB -> Blender (`glb_to_fbx.py`) -> FBX; no package added.
- The Steam copy of Blender hung on `--version` when started headless; the Program Files copy works.
- Fast-SDF-AO's command-line baker needs a C++ compiler; none is installed system-wide.
- Do not use Sculta `text3d()` for shipped assets: it copies glyph shapes from GPL source into the mesh.

## Rollback

1. Delete `.mcp.json` to remove the planner from Claude Code.
2. Delete `D:\TerribleTransitCo\toolchain` to remove every installed tool and cache.
3. Revert the WN01 commits to remove recipes, wrappers and generated assets. The game does not reference them.
