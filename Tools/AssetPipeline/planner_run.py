"""Run one Goal Planner request deterministically: plan_only first, then execute, then collect receipts.

python Tools/AssetPipeline/planner_run.py REQUEST.json --out DIR [--plan-only]

REQUEST.json holds the `achieve` arguments (goals, products, inputs). "${REPO}" in any string is replaced
by the repository root. DIR receives plan.json, receipt.json, manifest.json and one copy of each output.
Errors are recorded in error.json and give a non-zero exit code.
"""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import time
from pathlib import Path

import wn_env

GATEWAY = wn_env.SRC / "sculta" / "examples" / "goal-planner" / "gateway.py"


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


class Gateway:
    def __init__(self, session_root):
        self.p = subprocess.Popen([sys.executable, str(GATEWAY), "--output", str(session_root)], cwd=wn_env.REPO,
                                  env=wn_env.env(), stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                  text=True, encoding="utf-8")
        self.seq = 0
        self.rpc("initialize", {"protocolVersion": "2024-11-05", "capabilities": {},
                                "clientInfo": {"name": "tt-planner-run", "version": "1"}})
        self.send({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def send(self, message):
        self.p.stdin.write(json.dumps(message) + "\n")
        self.p.stdin.flush()

    def rpc(self, method, params):
        self.seq += 1
        self.send({"jsonrpc": "2.0", "id": self.seq, "method": method, "params": params})
        while True:
            line = self.p.stdout.readline()
            if not line:
                raise RuntimeError("gateway closed the connection")
            reply = json.loads(line)
            if reply.get("id") == self.seq:
                if "error" in reply:
                    raise RuntimeError(json.dumps(reply["error"]))
                return reply["result"]

    def achieve(self, arguments):
        result = self.rpc("tools/call", {"name": "achieve", "arguments": arguments})
        text = "".join(part.get("text", "") for part in result.get("content", []))
        if result.get("isError"):
            raise RuntimeError(text)
        return result.get("structuredContent") or json.loads(text)

    def close(self):
        self.p.stdin.close()
        self.p.wait(timeout=60)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("request", type=Path)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--plan-only", action="store_true")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    raw = args.request.read_text(encoding="utf-8")
    request = json.loads(raw.replace("${REPO}", wn_env.REPO.as_posix()))

    def write(name, data):
        # Receipts go into a public repository: never record local session paths.
        text = json.dumps(data, indent=1)
        for root in (session.as_posix(), str(session).replace("\\", "\\\\")):
            text = text.replace(root, "<session>")
        (args.out / name).write_text(text + "\n", encoding="utf-8")

    session = (wn_env.TOOLCHAIN / "tmp" / "planner-sessions").resolve()
    session.mkdir(parents=True, exist_ok=True)
    gateway = Gateway(session)
    try:
        plan = gateway.achieve({**request, "plan_only": True})
        write("plan.json", plan)
        if args.plan_only:
            print(json.dumps(plan))
            return 0
        start = time.perf_counter()
        receipt = gateway.achieve(request)
        seconds = round(time.perf_counter() - start, 3)
        outputs = []
        for goal, entry in receipt.get("products", {}).items():
            for slot, path in entry.get("files", {}).items():
                source = Path(path)
                if not source.is_absolute():
                    source = Path(receipt["directory"]) / source
                target = args.out / source.name
                shutil.copyfile(source, target)
                digest = sha256(target)
                if entry.get("sha256", {}).get(slot, digest) != digest:
                    raise RuntimeError(f"checksum mismatch for {target.name}")
                outputs.append({"goal": goal, "slot": slot, "file": target.name,
                                "bytes": target.stat().st_size, "sha256": digest})
        write("receipt.json", receipt)
        write("manifest.json", {
            "request": args.request.name, "request_sha256": sha256(args.request), "seconds": seconds,
            "ran": receipt.get("ran"), "engines": {e: sha256(wn_env.binary(e, mcp=True)) for e in wn_env.ENGINES},
            "outputs": outputs})
        print(json.dumps({"seconds": seconds, "ran": receipt.get("ran"), "outputs": [o["file"] for o in outputs]}))
        return 0
    except Exception as error:
        write("error.json", {"error": str(error)})
        print(f"PLANNER FAILED: {error}", file=sys.stderr)
        return 1
    finally:
        gateway.close()


if __name__ == "__main__":
    sys.exit(main())
