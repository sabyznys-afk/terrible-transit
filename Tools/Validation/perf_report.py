#!/usr/bin/env python3
"""
Measure the built game with 40 passengers and 8 crew stand-ins (PerfProbe, -ttPerf) and write Reports/perf_demo.md.

Needs Game/Build/TerribleTransit.exe (frame times) and, for the rendering counters, Game/Build/Dev/TerribleTransit.exe.
Opens a 1920x1080 window for about a minute per run. Everything in the report is measured on this machine only.
"""
import datetime
import json
import pathlib
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
BUILDS = [("release", ROOT / "Game/Build/TerribleTransit.exe"), ("development", ROOT / "Game/Build/Dev/TerribleTransit.exe")]
TARGETS = {"meanMs": 16.6, "p95Ms": 16.6, "batches": 1500, "setPass": 150, "triangles": 1_500_000, "memoryBytes": 2 * 1024 ** 3}


def run(exe):
    out = pathlib.Path(tempfile.mkdtemp(prefix="tt_perf_"))
    report = out / "perf.json"
    subprocess.run([str(exe), "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
                    "-logFile", str(out / "player.log"), "-ttPerf", str(report)], timeout=300, check=False)
    return json.loads(report.read_text(encoding="utf-8")) if report.exists() else None


def main():
    results = {}
    for name, exe in BUILDS:
        if exe.exists():
            results[name] = run(exe)
            print(name, results[name])
    for name, r in results.items():
        if r and (r["frames"] < 100 or r["metresDriven"] < 10):
            print(f"INVALID {name} run: {r['frames']} frames, {r['metresDriven']} m driven")
            return 1
    if not results.get("release"):
        print("no result from the release build")
        return 1
    first = results["release"]
    lines = ["# Demo performance (MEASURED)", "",
             f"Date: {datetime.date.today().isoformat()}. Scene: 40 passengers + 8 crew stand-ins (passenger models) in the driving 14.5 m bus, "
             f"street kit, vsync off, {first['width']}x{first['height']} window, quality \"{first['quality']}\". 15 s warm-up, {first['seconds']:.0f} s measured.",
             "", f"Machine: {first['cpu']}; {first['gpu']} ({first['api']}); {first['ramMb']} MB RAM; {first['os']}. "
             "Other programs were running. This is not a weak PC: the 33.3 ms target on weaker hardware is NOT MEASURED.", "",
             "| Measure | Target | " + " | ".join(f"{n} build" for n in results) + " |",
             "|---|---|" + "---|" * len(results)]
    rows = [("Frame time mean, ms", "meanMs"), ("Frame time median, ms", "p50Ms"), ("Frame time p95, ms", "p95Ms"), ("Frame time p99, ms", "p99Ms"),
            ("Worst frame, ms", "maxMs"), ("Batches", "batches"), ("SetPass calls", "setPass"), ("Triangles", "triangles"), ("Used memory, bytes", "memoryBytes"),
            ("Managed allocation per frame, bytes", "gcBytesPerFrame"), ("Passengers aboard", "passengers"), ("Metres driven while measuring", "metresDriven")]
    for label, key in rows:
        target = TARGETS.get(key)
        cells = ["not available" if not r or r.get(key) is None else f"{r[key]:,}" for r in results.values()]
        lines.append(f"| {label} | {'' if target is None else f'<= {target:,}'} | " + " | ".join(cells) + " |")
    lines += ["", "Command: `python Tools/Validation/perf_report.py`.", ""]
    path = ROOT / "Reports/perf_demo.md"
    path.write_text("\n".join(lines), encoding="utf-8")
    print("written", path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
