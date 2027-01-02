#!/usr/bin/env python3
"""J01: run a built player with -ttSmoke (SmokeRun.cs) unattended and judge it. Needs a desktop: the run opens a muted window.

  python Tools/Validation/player_smoke.py --exe Game/Build/Demo/TerribleTransit.exe --out Reports/smoke_demo
  python Tools/Validation/player_smoke.py --self-test          (stand-in player; runs anywhere, proves nothing about the game)

Passes only when the player exits 0 in time and writes a smoke.json of this run with ok=true and no errors."""
import contextlib
import io
import json
import pathlib
import subprocess
import sys
import tempfile

# SmokeRun gives itself 240 s and 140 s more for the garage and company part; the rest is the player's own start-up
LIMIT_SECONDS = 560


def smoke(player, out, limit=LIMIT_SECONDS):
    """player: the command as a list. Returns (ok, message)."""
    out = pathlib.Path(out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    report = out / "smoke.json"
    if report.exists():
        report.unlink()          # an earlier run's verdict must not count
    command = [*player, "-ttSmoke", str(out), "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720",
               "-logFile", str(out / "player.log")]
    try:
        code = subprocess.run(command, timeout=limit).returncode
    except subprocess.TimeoutExpired:
        return False, f"the player was still running after {limit} s and was stopped"
    except OSError as e:
        return False, f"the player could not be started: {e}"
    try:
        data = json.loads(report.read_text(encoding="utf-8-sig"))
        good = data["ok"] is True and not data["errors"]
        detail = f"level {data.get('level')}, failure={data.get('failure')}, errors={data['errors'][:3]}"
    except (OSError, ValueError, KeyError, TypeError) as e:
        return False, f"exit code {code}, no usable smoke.json: {e}"
    if code != 0 or not good:
        return False, f"exit code {code}, {detail}"
    return True, detail


FAKE = """import pathlib, sys, time
mode = sys.argv[1]
out = pathlib.Path(sys.argv[sys.argv.index('-ttSmoke') + 1])
if mode == 'hang': time.sleep(30)
if mode != 'silent':
    ok = 'false' if mode == 'notok' else 'true'
    errors = '["Error: boom"]' if mode == 'errors' else '[]'
    (out / 'smoke.json').write_text('{"ok":%s,"failure":null,"level":5,"errors":%s}' % (ok, errors))
sys.exit(1 if mode == 'exit1' else 0)
"""


def self_test():
    fails = []
    with tempfile.TemporaryDirectory() as d:
        fake = pathlib.Path(d, "fake_player.py")
        fake.write_text(FAKE, encoding="utf-8")
        out = pathlib.Path(d, "out")
        # 'silent' runs right after 'good', in the same folder: the good report left behind must not be accepted
        for mode, want in (("good", True), ("silent", False), ("notok", False), ("errors", False), ("exit1", False), ("hang", False)):
            with contextlib.redirect_stdout(io.StringIO()):
                ok, message = smoke([sys.executable, str(fake), mode], out, limit=5 if mode == "hang" else 60)
            if ok != want:
                fails.append(f"{mode}: ok={ok}, {message}")
        ok, _ = smoke([str(pathlib.Path(d, "absent.exe"))], out)
        if ok:
            fails.append("a missing player passed")
    if fails:
        print("player_smoke self-test FAILED:\n  " + "\n  ".join(fails))
        return 1
    print("player_smoke self-test ok (7 cases, stand-in player)")
    return 0


def main(argv):
    if "--self-test" in argv:
        return self_test()
    if "--exe" not in argv or "--out" not in argv:
        print(__doc__)
        return 2
    exe = pathlib.Path(argv[argv.index("--exe") + 1]).resolve()
    ok, message = smoke([str(exe)], argv[argv.index("--out") + 1])
    print(("player smoke PASS: " if ok else "player smoke FAIL: ") + message)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
