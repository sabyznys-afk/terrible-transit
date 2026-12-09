#!/usr/bin/env python3
"""Task claim/lock registry. Locks are files in AI/Registry/locks/<TASK>.json (git-ignored, local to the machine that holds the worktrees).
Usage: task_registry.py claim|release|done|status <TASK> [agent]
Rules: only claim a task whose dependencies are all 'done' (state in AI/Registry/state.json, committed); a task has one owner; stale claims (> 12 h) may be broken by the Orchestrator with --force."""
import json, sys, time, pathlib, os
R = pathlib.Path(__file__).resolve().parents[2]; LOCKS = R/"AI/Registry/locks"; STATE = R/"AI/Registry/state.json"
SCHED = json.load(open(R/"Documentation/Production/data/v3_schedule.json"))["tasks"]
def state(): return json.load(open(STATE)) if STATE.exists() else {}
def save_state(s): STATE.parent.mkdir(parents=True, exist_ok=True); json.dump(s, open(STATE, "w"), indent=1, sort_keys=True)
def main(a):
    if len(a) < 2: print(__doc__); return 2
    cmd, tid = a[0], a[1]; agent = a[2] if len(a) > 2 and not a[2].startswith("--") else os.environ.get("AGENT_NAME", "unknown")
    if tid not in SCHED: print("unknown task", tid); return 2
    LOCKS.mkdir(parents=True, exist_ok=True); lock = LOCKS/f"{tid}.json"; st = state()
    if cmd == "claim":
        pending = [d for d in SCHED[tid]["deps"] if st.get(d, {}).get("status") != "done"]
        if pending and "--ignore-deps" not in a: print("BLOCKED by unfinished deps:", ", ".join(pending)); return 1
        try: fd = os.open(lock, os.O_CREAT | os.O_EXCL | os.O_WRONLY)          # atomic: second claimer fails
        except FileExistsError:
            cur = json.load(open(lock)); age = (time.time() - cur["t"]) / 3600
            if "--force" in a and age > 12: os.remove(lock); return main(a)
            print(f"ALREADY CLAIMED by {cur['agent']} {age:.1f} h ago"); return 1
        os.write(fd, json.dumps(dict(agent=agent, t=time.time())).encode()); os.close(fd)
        st[tid] = dict(status="in_progress", agent=agent); save_state(st); print("claimed", tid); return 0
    if cmd in ("release", "done"):
        if lock.exists(): os.remove(lock)
        st[tid] = dict(status="done" if cmd == "done" else "todo", agent=agent); save_state(st); print(cmd, tid); return 0
    if cmd == "status": print(json.dumps(st.get(tid, dict(status="todo")))); return 0
    print(__doc__); return 2
if __name__ == "__main__": sys.exit(main(sys.argv[1:]))
