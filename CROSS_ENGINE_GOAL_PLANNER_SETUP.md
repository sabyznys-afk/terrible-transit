# Cross-engine Goal Planner setup

A project-local MCP server, `tt-goal-planner`, that runs Sculta, Hullyeah, BoneDry and Jolteon from one
tool, `achieve`. It is a developer tool for asset production; the game does not depend on it.

It is the upstream example `sculta/examples/goal-planner` (sculta commit `00e8244`), run unmodified.

## Files

| File | Purpose |
|---|---|
| `.mcp.json` | Project MCP configuration (Claude Code format) |
| `Tools/AssetPipeline/planner_mcp.py` | Launcher: engines on PATH, temp and outputs under the toolchain root, then the upstream gateway |
| `Tools/AssetPipeline/example_goal.json` | Four-engine example: shape, conditioned, animated, preview |
| `Tools/AssetPipeline/planner_mcp_test.py` | End-to-end MCP stdio check of the configured server |
| `Tools/AssetPipeline/planner_run.py` | Scripted use without an MCP client |
| `Reports/asset_pipeline/planner/` | Saved plans, receipts, errors, outputs and `NOTES.md` |

## Setup

1. Python 3.10 or newer on PATH as `python` (measured here: 3.14.6).
2. Build the toolchain: `powershell -File Tools/AssetPipeline/setup_toolchain.ps1` (downloads and builds;
   read it first). The default root is `D:\TerribleTransitCo\toolchain`; set `TT_TOOLCHAIN` to use another.
3. Check the server: `python Tools/AssetPipeline/planner_mcp_test.py`.
4. Start Claude Code in the repository root. It asks you to approve the project MCP server on first use.
   Nothing in this repository pre-approves it.

Windows quirk: the gateway looks for `target/release/<name>` without `.exe`, so it finds the engines only
through PATH. The launcher (through `wn_env.env()`) adds the four release directories.

## Use

Call `achieve` with `goals` (what you want) and `products` (how each goal is made: `engine`, `code` or
`calls`, `output`). `${name}` in a script is the file another product made; the order follows from these
references. `{"catalog":"planner"}` returns an example; `{"catalog":"hullyeah"}` (or another engine)
returns that engine's native tool schemas.

### plan_only workflow

1. Send the request with `"plan_only": true`. Check the goals, engines and `needs`. Nothing runs and the
   revision does not change. It does not check the native scripts: script errors appear only on execution.
2. Send the same request without `plan_only`. Note `revision`; `ran` lists what executed; each product has
   a file path and SHA-256.
3. To revise, send only the changed products, the goals and `"revision": N`. Unchanged products are
   reused. A stale revision is rejected.
4. A failed request reports the engine's error and discards its outputs, definitions and cache updates,
   including steps that had succeeded in that request. The revision stays the same.

Without an MCP client:

```
python Tools/AssetPipeline/planner_run.py Tools/AssetPipeline/example_goal.json --out <dir> --plan-only
```

Drop `--plan-only` to execute and copy the outputs into `<dir>`.

## Measured results

Windows 11, 2026-12-09, `planner_mcp_test.py`: 16 of 16 checks passed.

| Measurement | Value |
|---|---|
| `tools/list` schema (one tool) | 4530 characters (about 1100 tokens, assumed 4 characters per token) |
| Engine catalog replies, only when requested | 1449 to 3225 characters; planner example 453 |
| Four-engine execution | 3.6 s and 8.6 s (two runs, other work on the machine) |
| One-leaf revision (`ran: ["preview"]`) | 0.3 s and 5.0 s (same two runs) |

Upstream tests, run from a scratch directory with `wn_env.env()`:

| Suite | Result |
|---|---|
| `sculta/examples/goal-planner` | 9 of 9 passed (75 s) |
| `sculta/examples/rigid-stack` | 6 of 6 passed (41 s) |
| `planner` repository `tests/` | 16 of 21 passed (233 s); 5 errors: 2 need Clipen (not installed), 3 start shebang mock engines that Windows cannot execute (WinError 193) |

RootCause is not needed by the rigid-stack tests (none uses it and none was skipped). It is only for the
optional `world` and `scene_preview` goals, which are unavailable here: RootCause is not installed.

## Limitations

- **Textures are lost in the plain four-step chain.** Measured in the example: `conditioned.glb` embeds 3
  images, BoneDry's `animated.glb` embeds none, and the preview is untextured grey. For a textured rigid
  asset use the built-in recipe instead (pass `geometry` and `motion` sources and request `animated` or
  `preview`; see `sculta/examples/rigid-stack/README.md`), which copies the clip back onto the conditioned
  mesh. The rigid-stack tests cover that path.
- The example preview shows the rest pose, not an animation frame.
- The preview and receipt checks prove that files exist, match their hashes and have the requested PNG
  size. They do not judge asset quality, and nothing here was imported into Unity.
- Revision history and cache live in one server process. A restart starts again at revision 0.
- Session outputs accumulate in `<toolchain>/tmp/planner-sessions`; delete old ones by hand.
- Receipts contain absolute local paths. Sanitise them before committing (this repository is public).
- Engine scripts and `calls` read and write local files with your permissions; there is no sandbox.
- No timeout on engine calls was found in the gateway code, so a hung engine would hang the request.
- `${CLAUDE_PROJECT_DIR:-.}` in `.mcp.json` is Claude Code syntax. Other MCP clients need the path written
  out. The server was tested with a direct stdio client, not from inside a Claude Code session.
- Sculta, including this gateway, is GPL-3.0. The launcher only starts it as a separate process and copies
  none of its code. See `THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md`.

## The newer `wrong-nebula/planner` repository

There is also a separate `planner` repository (commit `1e1db06`, MIT or Apache-2.0). Its README describes
parallel execution, pooled engine workers, a content-addressed cache and two more engines (Clipen,
RootCause), plus an agent plugin with hooks. Its speed figures are upstream's own and were not reproduced.
Only its unit tests were run (table above); its benchmarks and plugin were not run or installed.

The sculta example was chosen because that is the planner the request named. It is also smaller, runs
sequentially and installs no hooks. Revisit if graph run time becomes a problem.

## Rollback

Delete `.mcp.json`. That removes the server from the project; nothing else is installed or changed. If you
had approved it in Claude Code, `claude mcp reset-project-choices` clears that choice. Optionally delete
`<toolchain>/tmp/planner-sessions`.
