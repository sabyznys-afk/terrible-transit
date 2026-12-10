# Goal Planner slice notes (2026-12-09)

Setup and limitations: `CROSS_ENGINE_GOAL_PLANNER_SETUP.md` at the repository root.

## Commands run (from the repository root)

```
python -B Tools/AssetPipeline/planner_mcp_test.py
python Tools/AssetPipeline/planner_run.py Tools/AssetPipeline/example_goal.json --out <scratch> --plan-only
python -B -m unittest discover -s <toolchain>/wrong-nebula/src/sculta/examples/goal-planner -v   (scratch cwd, wn_env.env())
python -B -m unittest discover -s <toolchain>/wrong-nebula/src/sculta/examples/rigid-stack -v    (same)
python -B -m unittest discover -s <toolchain>/wrong-nebula/src/planner/tests -v                  (same, PYTHONPATH=<planner>)
```

## Versions and licences

| Repository | Commit | Licence (from its LICENSE file) |
|---|---|---|
| sculta (includes the gateway used) | 00e8244 | GPL-3.0 |
| hullyeah | da43dee | MIT or Apache-2.0 |
| bonedry | 336d4b4 | MIT (LICENSE-MIT) |
| jolteon | 9c8e39d | MIT |
| planner (tests only) | 1e1db06 | MIT or Apache-2.0 |

## Measured

- `mcp_test_summary.json`: 16/16 checks, schema and catalog sizes, output sizes, times of the last run
  (3.6 s execute, 0.3 s leaf revision; the run before it took 8.6 s and 5.0 s).
- Triangles, all meshes including collision hulls: shape 92, conditioned 218, animated 218.
- Embedded images: conditioned 3, animated 0.
- goal-planner tests 9/9, rigid-stack tests 6/6, planner repository tests: 16 of 21 passed (233 s); 5 errors: 2 need Clipen (not installed), 3 start shebang mock engines that Windows cannot execute (WinError 193).

## Evidence files

- `tools_list.json`, `catalog_planner.json`, `plan.json`
- `receipt_r1.json`, `receipt_r2_leaf_revision.json`, `receipt_r3_after_failure.json`
- `error_stale_revision.json`, `error_failed_request.json` (valid BoneDry change plus broken Jolteon script)
- `outputs/` (GLB and preview PNG of revision 1)

`<session>` in these files replaces the local session directory.

## Not run

Unity import, a Claude Code session using `.mcp.json` (not approved or enabled), RootCause, the planner
repository's benchmarks and plugin, `setup_toolchain.ps1` (binaries were already built).

## Provenance

The example roof hatch is procedural geometry from the scripts in `Tools/AssetPipeline/example_goal.json`,
written for this project. No external models or textures. It is a pipeline example, not a game asset.
