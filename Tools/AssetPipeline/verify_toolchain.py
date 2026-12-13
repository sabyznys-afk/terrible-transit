"""Smoke-test the pinned toolchain and the committed asset manifests.

python Tools/AssetPipeline/verify_toolchain.py [--assets-only] [--json OUT.json]

Exit code 0 only if every check that ran passed. --assets-only needs no toolchain (committed files only).
"""
import argparse
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

import wn_env

results = []


def check(name, ok, detail=""):
    results.append({"check": name, "ok": bool(ok), "detail": detail})
    print(("PASS " if ok else "FAIL ") + name + (f"  {detail}" if detail else ""))


def run(command, cwd, stdin=None):
    return subprocess.run(command, cwd=cwd, env=wn_env.env(), input=stdin, capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=600)


def verify_pins():
    lock = json.loads((Path(__file__).parent / "toolchain.lock.json").read_text(encoding="utf-8"))
    for name, tool in lock["tools"].items():
        repo = wn_env.SRC / name
        if not repo.is_dir():
            check(f"pin:{name}", False, "not cloned")
            continue
        head = run(["git", "-C", str(repo), "rev-parse", "HEAD"], repo).stdout.strip()
        dirty = run(["git", "-C", str(repo), "status", "--porcelain", "--untracked-files=no"], repo).stdout.strip()
        check(f"pin:{name}", head == tool["commit"] and not dirty,
              head[:8] + (" (upstream sources modified)" if dirty else ""))


def verify_engines():
    with tempfile.TemporaryDirectory(dir=wn_env.env()["TEMP"]) as scratch:
        scratch = Path(scratch)
        (scratch / "a.sculta").write_text('base = box(1,1,0.2,z0=0)\npin = cyl(0.2,0.5,z0=0.2)\n', encoding="utf-8")
        steps = [
            ("sculta", ["sculta", "eval", "--strict", "--scene", "--out", "a.glb", "a.sculta"], "a.glb"),
            ("hullyeah", ["hullyeah", "eval", "-e", 'm = load("a.glb") | weld(preserve_parts=true) | fix_normals()',
                          "--glb", "b.glb"], "b.glb"),
            ("jolteon", ["jolteon", "render", "a.glb", "--mode", "fast", "--res", "128x128", "--out", "c.png"], "c.png"),
            ("bonedry", ["bonedry", "eval", "-e", 'biped_rig() | animate(name="walk", duration=1.0, fps=30, loop=true) | walk_cycle()', "--out", "d.glb"], "d.glb"),
        ]
        for engine, command, output in steps:
            try:
                command[0] = wn_env.binary(engine)
                done = run(command, scratch)
                made = (scratch / output).is_file() and (scratch / output).stat().st_size > 0
                check(f"smoke:{engine}", done.returncode == 0 and made,
                      "" if done.returncode == 0 and made else (done.stderr or done.stdout)[-300:])
            except Exception as error:  # a missing or broken tool is a failed check, not a crash
                check(f"smoke:{engine}", False, str(error)[:300])
    try:
        check("blender", True, Path(wn_env.blender()).name)
    except FileNotFoundError as error:
        check("blender", False, str(error))


def verify_assets():
    """Every sha256 listed in a Unity-side manifest must match the committed file."""
    root = wn_env.REPO / "Game" / "Assets" / "Art" / "WN"
    manifests = sorted(root.rglob("manifest.json"))
    check("assets:manifests", manifests, f"{len(manifests)} found")
    for manifest in manifests:
        data = json.loads(manifest.read_text(encoding="utf-8"))
        pairs = []

        def walk(node):
            if isinstance(node, dict):
                name = node.get("file") or node.get("path")
                if name and isinstance(node.get("sha256"), str):
                    pairs.append((name, node["sha256"]))
                if isinstance(node.get("sha256"), dict):
                    pairs.extend(node["sha256"].items())
                for value in node.values():
                    walk(value)
            elif isinstance(node, list):
                for value in node:
                    walk(value)

        walk(data)
        bad = []
        for name, digest in pairs:
            path = manifest.parent / name
            if not path.is_file():
                path = wn_env.REPO / name
            if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                bad.append(name)
        check(f"assets:{manifest.parent.relative_to(root).as_posix()}", pairs and not bad,
              f"{len(pairs)} checksums" + (f"; mismatched {bad[:5]}" if bad else ""))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets-only", action="store_true")
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    if not args.assets_only:
        verify_pins()
        verify_engines()
    verify_assets()
    if args.json:
        args.json.write_text(json.dumps(results, indent=1) + "\n", encoding="utf-8")
    failed = [r for r in results if not r["ok"]]
    print(f"{len(results) - len(failed)}/{len(results)} checks passed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
