#!/usr/bin/env python3
"""
J05 budget regression gate. Compares a PerfProbe report.json (-ttPerf) with Tools/Validation/perf_baseline.json and fails
(exit 1) when any compared metric is more than 10 percent worse than the baseline. Lower is better for every metric.

  python Tools/Validation/perf_gate.py report.json           compare one report (build type chosen from its developmentBuild flag)
  python Tools/Validation/perf_gate.py --run                 nightly flight: run the built player(s), then compare (needs a build + a window)
  python Tools/Validation/perf_gate.py --self-test           prove pass / fail / skip with synthetic reports (runs anywhere, no Unity)

Exit codes: 0 pass (skips are printed, not failures), 1 regression or a missing metric, 2 invalid/incomparable report or usage.
HONESTY: the committed baseline is ONE machine and ONE run (PROVISIONAL). Frame times are hardware dependent, so on a different
CPU/GPU they are SKIPPED (printed), never silently passed; the counters (SetPass, triangles, memory, GC) are still compared.
"""
import argparse
import contextlib
import io
import json
import pathlib
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BASELINE = HERE / "perf_baseline.json"
# (key, label, hardware dependent)
METRICS = [("p95Ms", "frame p95 ms", True), ("p99Ms", "frame p99 ms", True), ("setPass", "SetPass calls", False),
           ("triangles", "triangles", False), ("memoryBytes", "memory bytes", False), ("gcBytesPerFrame", "GC bytes/frame", False),
           ("batches", "batches", False)]
SCENE_KEYS = ["passengers", "width", "height", "quality", "dayCycle"]


def machine_matches(base, rep):
    m = base["machine"]
    return all(str(rep.get(k)) == str(m[k]) for k in ("cpu", "gpu", "api"))


def compare(report, baseline, threshold=None):
    """Return (rows, status). rows: (label, base, cur, delta%, verdict). status: 0 pass, 1 regression, 2 invalid."""
    thr = baseline.get("thresholdPercent", 10) if threshold is None else threshold
    if report.get("frames", 0) < 100 or report.get("metresDriven", 0) < 10:
        return [("INVALID RUN", None, None, None, f"{report.get('frames')} frames, {report.get('metresDriven')} m driven")], 2
    for k in SCENE_KEYS:
        if k in baseline["scene"] and report.get(k) != baseline["scene"][k]:
            return [("INCOMPARABLE SCENE", baseline["scene"][k], report.get(k), None, f"{k} differs")], 2
    build = "development" if report.get("developmentBuild") else "release"
    base = baseline["builds"].get(build)
    if base is None:
        return [("NO BASELINE", None, None, None, build)], 2
    same = machine_matches(baseline, report)
    rows, status = [], 0
    for key, label, hw in METRICS:
        b, c = base.get(key), report.get(key)
        if b is None:
            rows.append((label, b, c, None, "SKIP (no baseline value)"))
        elif hw and not same:
            rows.append((label, b, c, None, "SKIP (different machine)"))
        elif c is None:
            rows.append((label, b, c, None, "FAIL (metric missing in report)")); status = 1
        else:
            delta = round((c - b) / b * 100.0, 6) if b else (0.0 if c == 0 else float("inf"))
            bad = delta > thr
            rows.append((label, b, c, delta, "FAIL" if bad else "ok"))
            status = 1 if bad else status
    return rows, status


def render(rows, build_note=""):
    out = [f"{'metric':<18}{'baseline':>16}{'current':>16}{'change':>10}  verdict"]
    for label, b, c, d, v in rows:
        out.append(f"{label:<18}{'' if b is None else b:>16}{'' if c is None else c:>16}{'' if d is None else format(d, '+.1f') + '%':>10}  {v}")
    return "\n".join(out)


def gate(report, baseline):
    rows, status = compare(report, baseline)
    print(render(rows))
    print(f"threshold {baseline.get('thresholdPercent', 10)} percent; baseline is {baseline['status']} (one machine: {baseline['machine']['gpu']}).")
    print({0: "PERF GATE PASS", 1: "PERF GATE FAIL: regression above threshold", 2: "PERF GATE INVALID"}[status])
    return status


def self_test():
    base = json.loads(BASELINE.read_text(encoding="utf-8"))
    rel = base["builds"]["release"]
    good = {"frames": 5000, "metresDriven": 350, "developmentBuild": False, "passengers": 40, "width": 1920, "height": 1080, "quality": "Ultra",
            "dayCycle": False, "cpu": base["machine"]["cpu"], "gpu": base["machine"]["gpu"], "api": base["machine"]["api"], **{k: v for k, v in rel.items() if v is not None}}
    fails = []

    def expect(name, report, want, check=None):
        rows, st = compare(report, base)
        if st != want or (check and not check(rows)):
            fails.append(f"{name}: status {st}, wanted {want}")

    expect("identical passes", good, 0)
    expect("exactly +10% passes", {**good, "p95Ms": rel["p95Ms"] * 1.10}, 0)
    expect("+10.5% frame p95 fails (intentional regression)", {**good, "p95Ms": rel["p95Ms"] * 1.105}, 1)
    expect("+11% triangles fails", {**good, "triangles": int(rel["triangles"] * 1.11)}, 1)
    expect("+25% memory fails", {**good, "memoryBytes": int(rel["memoryBytes"] * 1.25)}, 1)
    expect("+20% SetPass fails", {**good, "setPass": int(rel["setPass"] * 1.2)}, 1)
    expect("improvement passes", {**good, "p95Ms": rel["p95Ms"] * 0.5}, 0)
    expect("missing metric fails", {k: v for k, v in good.items() if k != "setPass"}, 1)
    expect("null baseline metric is skipped", {**good, "gcBytesPerFrame": 999999}, 0,
           lambda r: any(x[0] == "GC bytes/frame" and x[4].startswith("SKIP") for x in r))
    other = {**good, "gpu": "Some Other GPU", "p95Ms": rel["p95Ms"] * 3}
    expect("other machine skips frame times", other, 0, lambda r: any(x[0] == "frame p95 ms" and x[4].startswith("SKIP") for x in r))
    expect("other machine still gates counters", {**other, "triangles": rel["triangles"] * 2}, 1)
    expect("too few frames is invalid", {**good, "frames": 10}, 2)
    expect("different scene is incomparable", {**good, "passengers": 10}, 2)
    dev = base["builds"]["development"]
    expect("development build uses its own baseline", {**good, "developmentBuild": True, **{k: v for k, v in dev.items() if v is not None}}, 0)
    expect("development gc regression fails", {**good, "developmentBuild": True, **{k: v for k, v in dev.items() if v is not None}, "gcBytesPerFrame": int(dev["gcBytesPerFrame"] * 1.2)}, 1)
    # the intentional regression through the command line the nightly job uses: the exit code is what fails the build
    with tempfile.TemporaryDirectory() as t:
        for name, report, want in (("good", good, 0), ("regressed", {**good, "triangles": int(rel["triangles"] * 1.11)}, 1)):
            path = pathlib.Path(t) / (name + ".json")
            path.write_text(json.dumps(report), encoding="utf-8")
            got = subprocess.run([sys.executable, str(pathlib.Path(__file__).resolve()), str(path)], capture_output=True, text=True).returncode
            if got != want:
                fails.append(f"command line, {name} report: exit {got}, wanted {want}")
        # the whole nightly flight with a stand-in for the player
        out = pathlib.Path(t)
        exe, absent = out / "player.exe", out / "absent.exe"
        exe.write_bytes(b"")
        devgood = {**good, "developmentBuild": True, **{k: v for k, v in dev.items() if v is not None}}
        for name, builds, report, want in (
                ("good release", [("release", exe), ("development", absent)], good, 0),
                ("regressed release", [("release", exe)], {**good, "triangles": int(rel["triangles"] * 1.11)}, 1),
                ("no report from the player", [("release", exe)], None, 2),
                ("release build missing", [("release", absent), ("development", exe)], devgood, 2),
                ("no build at all", [("release", absent), ("development", absent)], good, 2)):
            with contextlib.redirect_stdout(io.StringIO()):
                got = flight(builds, lambda _exe, r=report: r, out)
            if got != want:
                fails.append(f"flight, {name}: status {got}, wanted {want}")
    if fails:
        print("perf_gate self-test FAILED:\n  " + "\n  ".join(fails))
        return 1
    print("perf_gate self-test ok (15 cases: pass, boundary, fail, skip, missing, invalid, incomparable; 2 command-line exit codes, 5 nightly-flight cases)")
    return 0


def flight(builds=None, run=None, out_dir=None):
    """Run the built player(s) as perf_report does and gate each. Needs a build and a display; run on the self-hosted runner only.
    The release build is required; the development build is measured when present. The arguments exist for the self-test."""
    if builds is None or run is None:
        sys.path.insert(0, str(HERE))
        import perf_report
        builds, run = builds or perf_report.BUILDS, run or perf_report.run
    baseline = json.loads(BASELINE.read_text(encoding="utf-8"))
    status, ran = 0, 0
    for name, exe in builds:
        if not exe.exists():
            required = name == "release"
            print(f"{name}: {exe} not built, {'nothing to gate (not a pass)' if required else 'skipped'}")
            status = max(status, 2 if required else 0)
            continue
        report = run(exe)
        ran += 1
        if not report:
            print(f"{name}: no report written")
            status = max(status, 2)
            continue
        out = (out_dir or ROOT / "Reports") / f"perf_flight_{name}.json"
        out.write_text(json.dumps(report, indent=1), encoding="utf-8")
        print(f"== {name} ==")
        status = max(status, gate(report, baseline))
    if not ran:
        print("no player build found: nothing measured (not a pass)")
        return 2
    return status


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("report", nargs="?")
    ap.add_argument("--run", action="store_true")
    ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test:
        return self_test()
    if a.run:
        return flight()
    if not a.report:
        ap.error("give a report.json, --run or --self-test")
    return gate(json.loads(pathlib.Path(a.report).read_text(encoding="utf-8")), json.loads(BASELINE.read_text(encoding="utf-8")))


if __name__ == "__main__":
    sys.exit(main())
