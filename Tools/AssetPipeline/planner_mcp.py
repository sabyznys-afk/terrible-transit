"""Project-local MCP (stdio) launcher for the upstream Goal Planner (sculta/examples/goal-planner).

Used by .mcp.json at the repository root. Dev tool only; nothing here ships with the game.
It puts the engine release directories on PATH (the gateway looks for target/release/<name> without
".exe", so on Windows it only finds the binaries through PATH), keeps temp files and session outputs
under the toolchain root (override with TT_TOOLCHAIN) and runs the unmodified upstream gateway as a child
process that inherits stdin/stdout. stdout carries the MCP protocol only: print diagnostics to stderr.
"""
import subprocess
import sys

sys.dont_write_bytecode = True

import wn_env  # noqa: E402

GATEWAY = wn_env.SRC / "sculta" / "examples" / "goal-planner" / "gateway.py"


def main():
    if not GATEWAY.is_file():
        print("planner_mcp: Goal Planner not found under the toolchain root; set TT_TOOLCHAIN "
              "(see CROSS_ENGINE_GOAL_PLANNER_SETUP.md)", file=sys.stderr)
        return 1
    env = wn_env.env()  # engines on PATH, temp on the toolchain drive, no __pycache__ in the clones
    env["PYTHONUTF8"] = "1"  # MCP is UTF-8; the Windows default for pipes is the ANSI code page
    output = wn_env.TOOLCHAIN / "tmp" / "planner-sessions"
    # cwd = repository root, so relative "inputs" paths resolve against it.
    return subprocess.call([sys.executable, str(GATEWAY), "--output", str(output), *sys.argv[1:]],
                           cwd=wn_env.REPO, env=env)


if __name__ == "__main__":
    sys.exit(main())
