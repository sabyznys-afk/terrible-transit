#!/usr/bin/env python3
"""End-to-end asset check: one machine-readable report for every asset in asset_specs.json.

python Tools/AssetPipeline/validate_assets.py [NAME ...] [--hulls] [--lod-copies] [--no-unity]

For each asset: Blender inspection (LODs, colliders, pivot, size, scale, modifiers, UVs), the toolkit's
asset gate and the glTF validator on the exported LOD0, manifest checksums, no local folder paths, and - if the Unity validator
(TerribleTransit.WN.Editor.BenchmarkBuilder.RunAll) has written its file - what Unity actually imported.
--hulls also runs the toolkit's convex decomposition, --lod-copies its gltfpack half-size copy (both into the
report folder, as a check that the tools work on this asset; the shipped LODs and colliders come from the recipes).

The toolkit is found through the TOOLKIT environment variable (default D:\\AIDevToolkit).  Exit 0: every
automated check passed.  Exit 2: something failed.  A pass means "tested", never "approved".
"""
import argparse
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
TOOLKIT = Path(os.environ.get("TOOLKIT", r"D:\AIDevToolkit"))
OUT = REPO / "Reports" / "asset_pipeline" / "benchmarks"

sys.path.insert(0, str(HERE))
import wn_env  # noqa: E402


def run(command):
    done = subprocess.run([str(c) for c in command], capture_output=True, text=True, encoding="utf-8", errors="replace")
    return done.returncode, (done.stdout or "") + (done.stderr or "")


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def manifest_check(path):
    """Every file the manifest lists exists and has the recorded SHA-256 (gate 3)."""
    if not path.is_file():
        return False, ["no manifest.json"]
    data = load(path)
    entries = list(data.get("files", []))
    if "sha256" in data and "file" in data:
        entries.append({"file": data["file"], "sha256": data["sha256"]})
    wrong = []
    for entry in entries:
        target = path.parent / entry["file"]
        if not target.is_file():
            wrong.append(entry["file"] + ": missing")
        elif hashlib.sha256(target.read_bytes()).hexdigest() != entry["sha256"]:
            wrong.append(entry["file"] + ": checksum differs")
    return bool(entries) and not wrong, wrong


def check(checks, name, ok, detail=""):
    checks.append({"check": name, "ok": bool(ok), "detail": detail})


def validate(name, spec, args, unity):
    folder = OUT / name
    folder.mkdir(parents=True, exist_ok=True)
    checks = []
    source = REPO / spec["source"]
    blender = wn_env.blender()
    inspect_report, glb = folder / "inspect.json", folder / f"{name}_checked.glb"
    command = [blender, "--background", "--factory-startup", "--disable-autoexec", "--python", HERE / "inspect_asset.py", "--",
               source, inspect_report, "--glb", glb]
    if spec.get("lod0"):
        command += ["--lod0", ",".join(spec["lod0"])]
    for stale in (inspect_report, glb):
        stale.unlink(missing_ok=True)
    code, log = run(command)
    if not inspect_report.is_file() or not glb.is_file():
        check(checks, "blender inspection ran", False, log[-800:])
        return {"asset": name, "checks": checks, "passed": False}
    seen = load(inspect_report)
    by_name = {o["name"]: o for o in seen["objects"]}

    check(checks, "LOD0 objects present", not seen["lod0_missing"] and seen["lod0_objects"], ", ".join(seen["lod0_missing"]))
    previous = seen["lod0_triangles"]
    levels = {"LOD0": previous}
    for level, names in enumerate(spec.get("lower_levels", []), start=1):
        missing = [n for n in names if n not in by_name]
        count = sum(by_name[n]["triangles"] for n in names if n in by_name)
        levels[f"LOD{level}"] = count
        budget = spec["max_triangles"].get(f"LOD{level}")
        check(checks, f"LOD{level} present and smaller", not missing and 0 < count < previous,
              f"{count} triangles" + (f", missing {missing}" if missing else ""))
        if budget:
            check(checks, f"LOD{level} within budget", count <= budget, f"{count} of {budget}")
        previous = count

    limit = spec.get("max_object_triangles")
    if limit:
        over = [f"{n} {by_name[n]['triangles']}" for n in seen["lod0_objects"] if by_name[n]["triangles"] > limit]
        check(checks, f"each LOD0 object within {limit} triangles", not over, ", ".join(over))

    hulls = [o for o in seen["objects"] if o["collider"]]
    check(checks, "collision hulls", len(hulls) >= spec.get("min_colliders", 0), f"{len(hulls)} (need {spec.get('min_colliders', 0)})")
    check(checks, "UVs on every visible object", all(o["uv"] for o in seen["objects"] if not o["collider"]))
    scaled = [o["name"] for o in seen["objects"] if any(abs(s - 1) > 1e-3 for s in o["scale"])]
    check(checks, "no unapplied scale", not scaled, ", ".join(scaled[:8]))
    modified = [o["name"] for o in seen["objects"] if o["modifiers"]]
    check(checks, "no unapplied modifiers", not modified, ", ".join(modified[:8]))
    low, high = seen["lod0_min"], seen["lod0_max"]
    size = [round(high[i] - low[i], 4) for i in range(3)]
    check(checks, "pivot on the ground", abs(low[2] - spec.get("ground_z", 0.0)) <= spec.get("ground_tolerance", 0.03),
          f"lowest point {low[2]} m")
    for axis, wanted in (spec.get("size_m") or {}).items():
        got = size["xyz".index(axis)]
        check(checks, f"size {axis}", abs(got - wanted) <= spec.get("size_tolerance", 0.01), f"{got} m, spec {wanted} m")   # gate 4: 1 cm

    # the existing toolkit gate and validator, unchanged
    audit_report = folder / "audit.json"
    audit_report.unlink(missing_ok=True)
    code, log = run([blender, "--background", "--factory-startup", "--disable-autoexec", "--python", TOOLKIT / "blender" / "asset_audit.py", "--",
                     glb, audit_report, "--max-tris", spec["max_triangles"]["LOD0"], "--max-materials", spec["max_materials"], "--require-uvs"])
    audit = load(audit_report) if audit_report.is_file() else {"failures": ["audit did not run: " + log[-300:]]}
    check(checks, "toolkit asset gate (triangles, materials, UVs, images)", code == 0, "; ".join(audit.get("failures", [])) or
          f"{audit.get('triangles')} of {spec['max_triangles']['LOD0']} triangles, {len(audit.get('materials', []))} materials")
    gltf_report = folder / "gltf.json"
    gltf_report.unlink(missing_ok=True)
    code, log = run(["node", TOOLKIT / "global" / "mesh" / "validate.js", glb, gltf_report])
    check(checks, "glTF validator", code == 0, log.strip().splitlines()[-1][:200] if log.strip() else f"exit {code}")

    ok, wrong = manifest_check(REPO / spec["manifest"])
    check(checks, "manifest checksums", ok, "; ".join(wrong))
    check(checks, "recipe script in the repository", (REPO / spec["recipe"]).is_file(), spec["recipe"])
    code, log = run([sys.executable, HERE / "scrub_local_paths.py", "--check", source.parent])
    check(checks, "no local folder paths in the shipped files", code == 0, "" if code == 0 else log.strip()[:300])

    if args.hulls:
        target = folder / f"{name}_hulls.glb"
        target.unlink(missing_ok=True)
        code, log = run([TOOLKIT / ".venv" / "Scripts" / "python.exe", TOOLKIT / "global" / "mesh" / "hulls.py", glb, target])
        check(checks, "convex decomposition tool", code == 0 and target.is_file(), (log.strip().splitlines() or [""])[-1][:200])
    if args.lod_copies:
        target = folder / f"{name}_half.glb"
        target.unlink(missing_ok=True)
        code, log = run(["cmd", "/c", "npx", "--prefix", TOOLKIT / "global" / "mesh", "--no-install", "gltfpack",
                         "-i", glb, "-o", target, "-si", "0.5", "-noq"])
        check(checks, "gltfpack half-size copy", code == 0 and target.is_file(), "" if code == 0 else log[-200:])

    imported = unity.get("assets", {}).get(name)
    if not args.no_unity:
        current = imported is not None and imported.get("sourceSha256") == hashlib.sha256(source.read_bytes()).hexdigest()
        check(checks, "Unity checked this exact file", current,
              "" if current else "no entry in unity_validation.json for this file: run BenchmarkBuilder.RunAll, or pass --no-unity")
        errors = unity.get("errors", [])
        check(checks, "Unity import without console errors", imported is not None and not errors, "; ".join(errors)[:300])
    if imported and not args.no_unity:
        for item in imported.get("checks", []):
            check(checks, "Unity: " + item["check"], item["ok"], item.get("detail", ""))

    return {"asset": name, "triangles": levels, "materials": seen["lod0_materials"], "size_zup_m": size,
            "colliders": len(hulls), "checks": checks, "passed": all(c["ok"] for c in checks),
            "unity_checked": bool(imported) and not args.no_unity}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("names", nargs="*")
    parser.add_argument("--hulls", action="store_true")
    parser.add_argument("--lod-copies", action="store_true")
    parser.add_argument("--no-unity", action="store_true", help="Blender-side gates only")
    args = parser.parse_args()
    specs = load(HERE / "asset_specs.json")["assets"]
    unity_file = OUT / "unity_validation.json"
    seen = load(unity_file) if unity_file.is_file() else {}
    unity = {"assets": {a["asset"]: a for a in seen.get("assets", [])}, "errors": seen.get("consoleErrorsDuringImport", [])}
    results = [validate(n, specs[n], args, unity) for n in (args.names or specs)]
    OUT.mkdir(parents=True, exist_ok=True)
    report = {"toolkit": str(TOOLKIT), "assets": results, "passed": all(r["passed"] for r in results),
              "note": "A pass means tested by these automated checks. It is not visual review, performance in a player build, or owner approval."}
    # a run of some assets, or without Unity, must not replace the full report
    target = OUT / ("validation_report_partial.json" if args.names or args.no_unity else "validation_report.json")
    target.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8", newline="\n")
    for r in results:
        failed = [c for c in r["checks"] if not c["ok"]]
        print(f"{'PASS' if r['passed'] else 'FAIL'}  {r['asset']}  {r.get('triangles', '')}  unity={'yes' if r.get('unity_checked') else 'no'}")
        for c in failed:
            print(f"      - {c['check']}: {c['detail']}")
    return 0 if report["passed"] else 2


if __name__ == "__main__":
    sys.exit(main())
