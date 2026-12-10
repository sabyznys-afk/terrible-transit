"""End-to-end MCP stdio check of the server configured in .mcp.json.

python Tools/AssetPipeline/planner_mcp_test.py

Speaks MCP to the launcher: initialize, tools/list, catalog, plan_only, execute, one-leaf revision,
stale revision, deliberate failure, rollback check. Writes sanitised evidence to
Reports/asset_pipeline/planner/. Exit code is non-zero if any expectation fails.
"""
import copy
import json
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

sys.dont_write_bytecode = True

import wn_env  # noqa: E402

OUT = wn_env.REPO / "Reports" / "asset_pipeline" / "planner"
SESSION = None
CHECKS = {}


def path_pattern(path):
    return re.compile(r"[\\/]+".join(re.escape(p) for p in re.split(r"[\\/]+", str(path))), re.IGNORECASE)


def clean(value):
    """Replace local paths: this repository is public."""
    if isinstance(value, str):
        roots = [(SESSION, "<session>"), (wn_env.TOOLCHAIN, "<toolchain>"), (wn_env.REPO, "<repo>"),
                 (Path.home(), "<home>")]
        for root, label in roots:
            if root:
                value = path_pattern(root).sub(label, value)
        return value
    if isinstance(value, list):
        return [clean(v) for v in value]
    if isinstance(value, dict):
        return {k: clean(v) for k, v in value.items()}
    return value


def save(name, data):
    (OUT / name).write_text(json.dumps(clean(data), indent=1) + "\n", encoding="utf-8")


def check(name, ok):
    CHECKS[name] = bool(ok)
    print(("PASS " if ok else "FAIL ") + name)


class Server:
    def __init__(self):
        config = json.loads((wn_env.REPO / ".mcp.json").read_text(encoding="utf-8"))
        entry = config["mcpServers"]["tt-goal-planner"]
        args = [a.replace("${CLAUDE_PROJECT_DIR:-.}", ".") for a in entry["args"]]
        command = sys.executable if entry["command"] == "python" else entry["command"]
        # Plain inherited environment on purpose: the launcher has to set up PATH and temp itself.
        self.p = subprocess.Popen([command, *args], cwd=wn_env.REPO, stdin=subprocess.PIPE,
                                  stdout=subprocess.PIPE, text=True, encoding="utf-8")
        self.seq = 0

    def send(self, message):
        self.p.stdin.write(json.dumps(message) + "\n")
        self.p.stdin.flush()

    def rpc(self, method, params):
        self.seq += 1
        self.send({"jsonrpc": "2.0", "id": self.seq, "method": method, "params": params})
        line = self.p.stdout.readline()
        if not line:
            raise RuntimeError("server closed the connection")
        reply = json.loads(line)  # any non-protocol output on stdout fails here
        if reply.get("id") != self.seq or "result" not in reply:
            raise RuntimeError("unexpected reply: " + line[:500])
        return reply["result"]

    def achieve(self, arguments):
        start = time.perf_counter()
        result = self.rpc("tools/call", {"name": "achieve", "arguments": arguments})
        seconds = round(time.perf_counter() - start, 3)
        text = "".join(p.get("text", "") for p in result["content"])
        if result.get("isError"):
            return {"isError": True, "text": text, "seconds": seconds}
        return {"isError": False, "text": text, "seconds": seconds, "data": json.loads(text)}


def main():
    global SESSION
    OUT.mkdir(parents=True, exist_ok=True)
    request = json.loads((Path(__file__).with_name("example_goal.json")).read_text(encoding="utf-8"))
    server = Server()
    summary = {}
    init = server.rpc("initialize", {"protocolVersion": "2024-11-05", "capabilities": {},
                                     "clientInfo": {"name": "tt-planner-test", "version": "1"}})
    server.send({"jsonrpc": "2.0", "method": "notifications/initialized"})
    check("initialize", init["serverInfo"]["name"] == "goal-planner")

    tools = server.rpc("tools/list", {})
    chars = len(json.dumps(tools["tools"], separators=(",", ":")))
    check("tools_list_is_achieve_only", [t["name"] for t in tools["tools"]] == ["achieve"])
    save("tools_list.json", tools)
    summary["tools_list_schema_chars"] = chars

    summary["catalog_chars"] = {}
    for name in ("planner", *wn_env.ENGINES):
        reply = server.achieve({"catalog": name})
        check("catalog_" + name, not reply["isError"])
        summary["catalog_chars"][name] = len(reply["text"])
        if name == "planner" and not reply["isError"]:
            save("catalog_planner.json", reply["data"])

    plan = server.achieve({**request, "plan_only": True})
    save("plan.json", plan.get("data", plan))
    order = [(s["goal"], s["engine"]) for s in plan.get("data", {}).get("plan", [])]
    check("plan_four_engines_in_order", order == [("shape", "sculta"), ("conditioned", "hullyeah"),
                                                  ("animated", "bonedry"), ("preview", "jolteon")])
    check("plan_only_leaves_revision_0", plan.get("data", {}).get("revision") == 0)

    goals = ["shape", "conditioned", "animated", "preview"]
    first = server.achieve({**request, "goals": goals})
    if first["isError"]:
        save("error_unexpected.json", first)
        check("execute", False)
        return finish(server, summary)
    receipt = first["data"]
    SESSION = receipt["directory"]
    save("receipt_r1.json", receipt)
    check("execute", receipt["ran"] == goals and receipt["revision"] == 1)
    summary["execute_seconds"] = first["seconds"]
    summary["receipt_r1_chars"] = len(first["text"])
    files = OUT / "outputs"
    files.mkdir(exist_ok=True)
    summary["output_bytes"] = {}
    for goal, entry in receipt["products"].items():
        source = Path(entry["files"]["file"])
        shutil.copyfile(source, files / source.name)
        summary["output_bytes"][source.name] = source.stat().st_size

    # One leaf changes (camera azimuth of the preview): only that product may run.
    leaf = copy.deepcopy(request["products"]["preview"])
    leaf["code"] = leaf["code"].replace("az=32", "az=-40")
    edit = server.achieve({"goals": goals, "products": {"preview": leaf}, "revision": 1})
    save("receipt_r2_leaf_revision.json", edit.get("data", edit))
    check("revision_reuses_upstream", edit.get("data", {}).get("ran") == ["preview"])
    summary["leaf_revision_seconds"] = edit["seconds"]

    stale = server.achieve({"goals": ["preview"], "revision": 1})
    save("error_stale_revision.json", stale)
    check("stale_revision_rejected", stale["isError"] and "current revision is 2" in stale["text"])

    # A valid upstream change plus a broken leaf: bonedry succeeds, jolteon fails, nothing is committed.
    motion = copy.deepcopy(request["products"]["animated"])
    motion["code"] = motion["code"].replace("to=35", "to=60")
    broken = copy.deepcopy(leaf)
    broken["code"] = broken["code"].replace("camera(fov=36)", "no_such_function(fov=36)")
    session = Path(SESSION)
    before = sorted(p.name for p in session.glob("work-*"))
    failed = server.achieve({"goals": goals, "products": {"animated": motion, "preview": broken}, "revision": 2})
    save("error_failed_request.json", failed)
    check("failure_reported", failed["isError"] and "no_such_function" in failed["text"])
    check("failure_discards_staged_folder", sorted(p.name for p in session.glob("work-*")) == before)

    after = server.achieve({"goals": goals, "revision": 2})
    save("receipt_r3_after_failure.json", after.get("data", after))
    data = after.get("data", {})
    previous = edit.get("data", {}).get("products")
    check("rollback_keeps_previous_definitions_and_outputs",
          data.get("ran") == [] and data.get("products") == previous)
    return finish(server, summary)


def finish(server, summary):
    server.p.stdin.close()
    trailing = server.p.stdout.read()
    server.p.wait(timeout=60)
    check("clean_exit_and_stdout", server.p.returncode == 0 and not trailing.strip())
    summary["checks"] = CHECKS
    summary["passed"] = sum(CHECKS.values())
    summary["total"] = len(CHECKS)
    save("mcp_test_summary.json", summary)
    print(json.dumps(clean(summary), indent=1))
    return 0 if all(CHECKS.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
