#!/usr/bin/env python3
"""T001 folder-layout and asset-naming lint for Game/Assets. Stdlib only.

Reads the file list from `git ls-files` (falls back to walking the tree when git is unavailable), so
Library/, Temp/ and other untracked Unity output are never scanned.

Rules (calibrated to the tree as of 2026-12-16; see IGNORED for what is deliberately not checked):
  R1 meta-missing    every tracked file under Game/Assets (except .meta) has a sibling <file>.meta
  R2 meta-orphan     every tracked .meta under Game/Assets has its file or folder
  R3 folder-meta     every folder under Game/Assets that holds tracked files has <folder>.meta
  R4 top-level       Game/Assets top-level entries are in TOP_LEVEL_ALLOWED
  R5 unity-output    no tracked path inside Library/ Temp/ Logs/ UserSettings/ obj/ (any depth under Game/)
  R6 bad-chars       no whitespace or characters outside [A-Za-z0-9._-+()@&#,] in Game/Assets path segments
  R7 ext-case        file extensions are lower case
  R8 cs-name         .cs file names are PascalCase identifiers (UnityEngine requires class name == file name)
  R9 asmdef-name     .asmdef file names start with 'TerribleTransit' or are listed in ASMDEF_ALLOWED

Usage: check_asset_naming.py [--root PATH] [--self-test] [--verbose]
Exit 0 = PASS, 1 = FAIL.
"""
import argparse, os, pathlib, re, subprocess, sys, tempfile

TOP_LEVEL_ALLOWED = {"Art", "Audio", "Editor", "Layout", "Routes", "Scenes", "Scripts", "Settings", "Tests",
                     "UI", "Resources", "StreamingAssets", "Plugins", "Prefabs", "Materials", "Shaders",
                     "TextMesh Pro", "Gizmos", "AddressableAssetsData"}
UNITY_OUTPUT = {"Library", "Temp", "Logs", "UserSettings", "obj"}
SEGMENT_OK = re.compile(r"^[A-Za-z0-9._\-+()@&#,]+$")
CS_NAME = re.compile(r"^[A-Z][A-Za-z0-9_]*$")
ASMDEF_ALLOWED = set()
# Deliberately NOT checked (report these honestly):
IGNORED = [
    "Root-level files of Game/Assets (e.g. DefaultNetworkPrefabs.asset) other than R1/R2/R6/R7",
    "Naming of non-code assets (png/fbx/mat/prefab/json/yaml): the tree mixes snake_case, PascalCase and vendor names",
    "Packages/ and ProjectSettings/ contents (owned by Unity)",
    "Whether .meta GUIDs are unique or well formed",
    "Segment 'TextMesh Pro' (Unity's own folder name contains a space) is exempt from R6",
]
R6_EXEMPT_SEGMENTS = {"TextMesh Pro"}


def list_files(root, use_git=True):
    try:
        if not use_git:
            raise OSError("walk requested")
        p = subprocess.run(["git", "ls-files", "-z", "--", "Game"], cwd=root, capture_output=True)
        if p.returncode == 0:
            return [f for f in p.stdout.decode("utf-8", "replace").split("\0") if f]
    except OSError:
        pass
    out = []
    g = pathlib.Path(root) / "Game"
    for dp, dns, fns in os.walk(g):
        rel = pathlib.Path(dp).relative_to(root).as_posix()
        if rel == "Game":  # skip Unity output folders directly under Game/
            dns[:] = [d for d in dns if d not in UNITY_OUTPUT]
        for f in fns:
            out.append(f"{rel}/{f}")
    return out


def check(files):
    """files: repo-relative posix paths. Returns list of (rule, path, message)."""
    errs = []
    fileset = set(files)
    # Unity ignores any folder whose name ends in "~" (no import, no .meta), e.g. test baselines; they are not assets.
    assets = [f for f in files if f.startswith("Game/Assets/") and not any(seg.endswith("~") for seg in f.split("/"))]
    folders = set()
    for f in assets:
        parts = f.split("/")
        for i in range(3, len(parts)):
            folders.add("/".join(parts[:i]))
    for f in files:
        parts = f.split("/")
        if any(p in UNITY_OUTPUT for p in parts[1:-1]):
            errs.append(("R5", f, "Unity output folder is tracked"))
    for f in assets:
        parts = f.split("/")
        name = parts[-1]
        if len(parts) > 3 and parts[2] not in TOP_LEVEL_ALLOWED:
            errs.append(("R4", f, f"top-level folder '{parts[2]}' not in allowed list"))
        for seg in parts[2:]:
            if seg in R6_EXEMPT_SEGMENTS:
                continue
            if not SEGMENT_OK.match(seg):
                errs.append(("R6", f, f"segment '{seg}' has whitespace or unusual characters")); break
        if name.endswith(".meta"):
            target = f[:-5]
            if target not in fileset and target not in folders:
                errs.append(("R2", f, "orphan .meta (no file or folder)"))
            continue
        if f + ".meta" not in fileset:
            errs.append(("R1", f, "missing .meta"))
        stem, dot, ext = name.rpartition(".")
        if dot and stem and ext != ext.lower():
            errs.append(("R7", f, f"extension '.{ext}' is not lower case"))
        if ext == "cs" and not CS_NAME.match(stem):
            errs.append(("R8", f, "C# file name is not a PascalCase identifier"))
        if ext == "asmdef" and not (stem.startswith("TerribleTransit") or stem in ASMDEF_ALLOWED):
            errs.append(("R9", f, "asmdef name must start with 'TerribleTransit'"))
    for d in sorted(folders):
        if d + ".meta" not in fileset:
            errs.append(("R3", d, "folder has no .meta"))
    return errs


def self_test():
    good = ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/Bus.cs", "Game/Assets/Scripts/Bus.cs.meta",
            "Game/Assets/Scripts/TerribleTransit.Bus.asmdef", "Game/Assets/Scripts/TerribleTransit.Bus.asmdef.meta",
            "Game/Packages/manifest.json"]
    assert check(good) == [], check(good)
    assert check(good + ["Game/Assets/Scripts/Tests/Baselines~/a b.png"]) == [], "tilde folders are ignored by Unity"
    cases = {
        "R1": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/Bus.cs"],
        "R2": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/Gone.cs.meta"],
        "R3": ["Game/Assets/Scripts/Bus.cs", "Game/Assets/Scripts/Bus.cs.meta"],
        "R4": ["Game/Assets/Junk.meta", "Game/Assets/Junk/a.txt", "Game/Assets/Junk/a.txt.meta"],
        "R5": ["Game/Library/foo.asset"],
        "R6": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/my file.txt", "Game/Assets/Scripts/my file.txt.meta"],
        "R7": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/a.PNG", "Game/Assets/Scripts/a.PNG.meta"],
        "R8": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/bus_thing.cs", "Game/Assets/Scripts/bus_thing.cs.meta"],
        "R9": ["Game/Assets/Scripts.meta", "Game/Assets/Scripts/Other.asmdef", "Game/Assets/Scripts/Other.asmdef.meta"],
    }
    for rule, files in cases.items():
        rules = {e[0] for e in check(files)}
        assert rule in rules, f"{rule} not detected: {check(files)}"
    # walk fallback on a temp tree
    with tempfile.TemporaryDirectory() as td:
        a = pathlib.Path(td, "Game/Assets/Scripts"); a.mkdir(parents=True)
        (a / "Bus.cs").write_text("x"); (a / "Bus.cs.meta").write_text("x"); (a.parent / "Scripts.meta").write_text("x")
        lib = pathlib.Path(td, "Game/Library"); lib.mkdir(); (lib / "big.asset").write_text("x")
        files = list_files(td, use_git=False)
        assert "Game/Library/big.asset" not in files and check(files) == [], (files, check(files))
    print("PASS  check_asset_naming self-test (9 rules detected, clean tree clean, walk fallback skips Library)")
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(pathlib.Path(__file__).resolve().parents[2]))
    ap.add_argument("--self-test", action="store_true"); ap.add_argument("--verbose", action="store_true")
    a = ap.parse_args()
    if a.self_test:
        return self_test()
    files = list_files(a.root)
    errs = check(files)
    for r, f, m in errs[:200]:
        print(f"{r}  {f}: {m}")
    if a.verbose:
        print("Not checked: " + "; ".join(IGNORED))
    n_assets = sum(1 for f in files if f.startswith("Game/Assets/"))
    if errs:
        print(f"FAIL  asset naming: {len(errs)} problem(s) in {n_assets} Game/Assets files")
        return 1
    print(f"PASS  asset naming: {n_assets} Game/Assets files, 9 rules")
    return 0


if __name__ == "__main__":
    sys.exit(main())
