#!/usr/bin/env python3
"""G13 asset licence log lint. Stdlib only.

Checks Documentation/ASSET_LICENCE_LOG.json against the shipped binary assets under Game/Assets.
  L1 every row has id, source, non-empty licence, a valid status and a non-empty path_globs list
  L2 every scanned file (art, audio, fonts, video) matches at least one row   (unlogged file = FAIL)
  L3 a file matching a 'blocked' row fails                                    (blocked source present = FAIL)
  L4 a row's 'recipe' path must exist
  L5 every Audio/Candidates .wav is listed in AUDIO_CANDIDATES_LOG.csv or AUDIO_MUSIC_LOG.csv
  L6 a 'held_back' file reachable from an enabled build scene, a Resources folder or ProjectSettings fails; other
     held_back files only warn: they exist but must be removed or cleared before the RC.
L6 follows the GUID references written in text assets and .meta files. It can miss what Unity finds by name (textures a model
imports without a remap) or what code adds to a build: the build itself checks its packed assets (Editor/LicenceGate).
This is a coverage lint. It is NOT a legal review and says nothing about whether a licence reading is right.
Folders ending in '~' are skipped (Unity does not import them).

Usage: check_asset_licence_log.py [--root PATH] [--log PATH] [--self-test]
Exit 0 = PASS, 1 = FAIL.
"""
import argparse, csv, json, os, pathlib, re, shutil, sys, tempfile

VALID = {"ok_not_legally_reviewed", "held_back", "blocked"}

def glob_re(g):
    out, i = "", 0
    while i < len(g):
        if g.startswith("**/", i): out += "(?:.*/)?"; i += 3
        elif g.startswith("**", i): out += ".*"; i += 2
        elif g[i] == "*": out += "[^/]*"; i += 1
        elif g[i] == "?": out += "[^/]"; i += 1
        else: out += re.escape(g[i]); i += 1
    return re.compile("^" + out + "$", re.I)

def scan(root, doc):
    exts = {e.lower() for e in doc["scan"]["extensions"]}; suf = doc["scan"].get("exclude_dir_suffix", "~")
    base = root / doc["scan"].get("root", "Game/Assets"); found = []
    for dp, dn, fn in os.walk(base):
        dn[:] = [d for d in dn if not d.endswith(suf)]
        for f in fn:
            if pathlib.Path(f).suffix.lower() in exts:
                found.append(pathlib.Path(dp, f).relative_to(base).as_posix())
    return sorted(found)

# serialized as text, so their references can be read; anything else is followed through its .meta only
TEXT = {".unity", ".prefab", ".mat", ".asset", ".controller", ".overridecontroller", ".anim", ".playable", ".shadergraph", ".shadersubgraph",
        ".vfx", ".spriteatlas", ".preset", ".mask", ".guiskin", ".fontsettings", ".terrainlayer", ".rendertexture", ".mixer", ".lighting"}
GUID = re.compile(r'guid\\?"?\s*:\s*\\?"?([0-9a-f]{32})')

def read_text(p):
    try: return p.read_text(encoding="utf-8", errors="replace")
    except OSError: return ""

def reachable(root):
    """Asset paths (relative to the project folder) a player build takes in by GUID reference, and the missing build scenes."""
    game = root / "Game"; guids = {}; roots = []; missing = []
    for dp, dn, fn in os.walk(game / "Assets"):
        dn[:] = [d for d in dn if not d.endswith("~")]
        for f in fn:
            rel = pathlib.Path(dp, f).relative_to(game).as_posix()
            if f.endswith(".meta"):
                m = re.search(r"^guid: ([0-9a-f]{32})", read_text(pathlib.Path(dp, f)), re.M)
                if m: guids[m.group(1)] = rel[:-5]
                continue
            dirs = rel.split("/")[:-1]
            if "Resources" in dirs and "Editor" not in dirs: roots.append(rel)
    for enabled, path in re.findall(r"- enabled: (\d)\s*\n\s*path: (.+)", read_text(game / "ProjectSettings/EditorBuildSettings.asset")):
        if enabled != "1": continue
        if (game / path.strip()).is_file(): roots.append(path.strip())
        else: missing.append(path.strip())
    for f in (game / "ProjectSettings").glob("*.asset"):
        if f.name != "EditorBuildSettings.asset": roots += [guids[g] for g in GUID.findall(read_text(f)) if g in guids]
    seen = set()
    while roots:
        a = roots.pop()
        if a in seen: continue
        seen.add(a)
        texts = [read_text(game / (a + ".meta"))]
        if pathlib.Path(a).suffix.lower() in TEXT: texts.append(read_text(game / a))
        roots += [guids[g] for t in texts for g in GUID.findall(t) if g in guids]
    return seen, missing

def audio_logged(root):
    seen = set()
    for n in ("AUDIO_CANDIDATES_LOG.csv", "AUDIO_MUSIC_LOG.csv"):
        p = root / "Documentation" / n
        if p.exists():
            for r in csv.DictReader(open(p, encoding="utf-8", newline="")): seen.add(r["file"].replace("\\", "/").split("Game/Assets/", 1)[-1].lower())
    return seen

def check(root, logpath):
    errs, warns = [], []
    try: doc = json.load(open(logpath, encoding="utf-8"))
    except Exception as e: return ["cannot read %s: %s" % (logpath, e)], [], {}
    rows = doc.get("rows", []); ids = set(); comp = []
    for r in rows:
        rid = r.get("id") or "<no id>"
        if rid in ids: errs.append("L1 duplicate id " + rid)
        ids.add(rid)
        if not (r.get("source") or "").strip(): errs.append("L1 %s: empty source" % rid)
        if not (r.get("licence") or "").strip(): errs.append("L1 %s: empty licence" % rid)
        if r.get("status") not in VALID: errs.append("L1 %s: status %r not in %s" % (rid, r.get("status"), sorted(VALID)))
        if not isinstance(r.get("path_globs"), list) or not r["path_globs"]: errs.append("L1 %s: path_globs missing" % rid); continue
        if r.get("recipe") and not (root / r["recipe"]).exists(): errs.append("L4 %s: recipe path missing: %s" % (rid, r["recipe"]))
        comp.append((r, [glob_re(g) for g in r["path_globs"]]))
    files = scan(root, doc); per = {r["id"]: 0 for r, _ in comp if "id" in r}; unlogged = []
    for f in files:
        hit = [r for r, rx in comp if any(x.match(f) for x in rx)]
        for r in hit: per[r["id"]] = per.get(r["id"], 0) + 1
        for r in hit:
            if r.get("status") == "blocked": errs.append("L3 blocked source present: %s (row %s)" % (f, r["id"]))
        live = [r for r in hit if r.get("status") != "blocked"]
        if not live: unlogged.append(f)
    if unlogged:
        errs.append("L2 %d scanned file(s) match no row, e.g. %s" % (len(unlogged), ", ".join(unlogged[:5])))
    for r, _ in comp:
        if r.get("status") == "held_back" and per.get(r["id"]): warns.append("held_back row %s: %d file(s) in the repo that must not ship" % (r["id"], per[r["id"]]))
    used, missing = reachable(root)
    errs += ["L6 build scene is missing, reachability not checked: " + m for m in missing]
    for r, rx in comp:
        if r.get("status") != "held_back": continue
        hit = sorted(a for a in used if a.startswith("Assets/") and any(x.match(a[len("Assets/"):]) for x in rx))
        if hit: errs.append("L6 held_back asset(s) reach the build (row %s): %d, e.g. %s" % (r.get("id"), len(hit), ", ".join(hit[:3])))
    logged = audio_logged(root); miss = [f for f in files if f.lower().startswith("audio/candidates/") and f.lower().endswith(".wav") and f.lower() not in logged]
    if miss and (root / "Documentation/AUDIO_CANDIDATES_LOG.csv").exists(): errs.append("L5 %d audio file(s) not in the audio CSV logs, e.g. %s" % (len(miss), ", ".join(miss[:3])))
    return errs, warns, {"files": len(files), "rows": len(rows), "unlogged": unlogged, "per_row": per}

def run(root, logpath):
    errs, warns, info = check(root, logpath)
    for w in warns: print("WARN " + w)
    for e in errs: print("FAIL " + e)
    if info:
        print("scanned %d files against %d rows; coverage %d/%d" % (info["files"], info["rows"], info["files"] - len(info["unlogged"]), info["files"]))
        print("NOTE: coverage lint only, not legal review; every row is 'not legally reviewed'.")
    print("FAIL" if errs else "PASS"); return 1 if errs else 0

def self_test():
    ok = True
    def expect(name, cond):
        nonlocal ok; print(("ok   " if cond else "FAIL ") + name); ok = ok and cond
    base = {"scan": {"root": "Game/Assets", "extensions": [".png", ".fbx", ".wav"]}, "rows": [
        {"id": "a", "path_globs": ["Art/A/**"], "source": "s", "licence": "own", "status": "ok_not_legally_reviewed"},
        {"id": "b", "path_globs": ["**/*flux*"], "source": "s", "licence": "NC", "status": "blocked"}]}
    def mk(files, doc):
        d = pathlib.Path(tempfile.mkdtemp())
        for f in files: p = d / "Game/Assets" / f; p.parent.mkdir(parents=True, exist_ok=True); p.write_bytes(b"x")
        (d / "Documentation").mkdir(); lp = d / "Documentation/ASSET_LICENCE_LOG.json"; lp.write_text(json.dumps(doc)); return d, lp
    def res(files, doc):
        d, lp = mk(files, doc)
        try: return check(d, lp)[0]
        finally: shutil.rmtree(d, ignore_errors=True)
    expect("clean tree passes", res(["Art/A/x.png"], base) == [])
    expect("planted unlogged file fails", any(e.startswith("L2") for e in res(["Art/A/x.png", "Art/B/rogue.fbx"], base)))
    expect("blocked-source file fails", any(e.startswith("L3") for e in res(["Art/A/flux_out.png"], base)))
    expect("blocked file outside any ok row fails", any(e.startswith("L3") for e in res(["Other/flux.png"], base)))
    bad = json.loads(json.dumps(base)); bad["rows"][0]["licence"] = "  "
    expect("empty licence fails", any("empty licence" in e for e in res(["Art/A/x.png"], bad)))
    bad = json.loads(json.dumps(base)); bad["rows"][0]["status"] = "cleared"
    expect("unknown status fails", any("status" in e for e in res([], bad)))
    bad = json.loads(json.dumps(base)); bad["rows"][0]["recipe"] = "nope/none"
    expect("missing recipe path fails", any(e.startswith("L4") for e in res([], bad)))
    expect("folder ending in ~ is skipped", res(["Art/A/x.png", "T/Baselines~/y.png"], base) == [])
    hb = json.loads(json.dumps(base)); hb["rows"][0]["status"] = "held_back"
    d, lp = mk(["Art/A/x.png"], hb)
    try: e, w, _ = check(d, lp); expect("held_back warns and does not fail", e == [] and len(w) == 1)
    finally: shutil.rmtree(d, ignore_errors=True)
    def reach(files, status="held_back"):
        doc = {"scan": base["scan"], "rows": [{"id": "h", "path_globs": ["Art/H/**"], "source": "s", "licence": "l", "status": status},
                                              {"id": "a", "path_globs": ["**/*.png", "**/*.fbx"], "source": "s", "licence": "own", "status": "ok_not_legally_reviewed"}]}
        d, lp = mk([], doc)
        for f, text in files.items(): p = d / "Game" / f; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(text)
        try: return [e for e in check(d, lp)[0] if e.startswith("L6")]
        finally: shutil.rmtree(d, ignore_errors=True)
    g = lambda c: "guid: " + c * 32 + "\n"
    ref = lambda c: "m_Ref: {fileID: 1, guid: " + c * 32 + ", type: 3}\n"
    scenes = "  m_Scenes:\n  - enabled: 1\n    path: Assets/S.unity\n"
    tree = {"ProjectSettings/EditorBuildSettings.asset": scenes, "Assets/S.unity": ref("b"), "Assets/S.unity.meta": g("a"),
            "Assets/P.prefab": ref("c"), "Assets/P.prefab.meta": g("b"), "Assets/Art/H/t.png": "x", "Assets/Art/H/t.png.meta": g("c")}
    expect("held_back reached through a build scene fails", len(reach(tree)) == 1)
    expect("held_back nothing references passes", reach(dict(tree, **{"Assets/P.prefab": "none"})) == [])
    expect("held_back in Resources fails", len(reach({"Assets/Art/H/Resources/t.png": "x", "Assets/Art/H/Resources/t.png.meta": g("c")})) == 1)
    expect("Resources reference into held_back fails", len(reach({"Assets/Resources/M.mat": ref("c"), "Assets/Resources/M.mat.meta": g("d"),
                                                               "Assets/Art/H/t.png": "x", "Assets/Art/H/t.png.meta": g("c")})) == 1)
    expect("a disabled scene is not a root", reach(dict(tree, **{"ProjectSettings/EditorBuildSettings.asset": scenes.replace("enabled: 1", "enabled: 0")})) == [])
    expect("model meta remap is followed", len(reach({"Assets/Resources/m.fbx": "bin", "Assets/Resources/m.fbx.meta": g("d") + ref("c"),
                                                      "Assets/Art/H/t.png": "x", "Assets/Art/H/t.png.meta": g("c")})) == 1)
    expect("missing build scene fails", len(reach({"ProjectSettings/EditorBuildSettings.asset": scenes})) == 1)
    expect("missing log fails", check(pathlib.Path(tempfile.gettempdir()), pathlib.Path("nonexistent.json"))[0] != [])
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("--root", default=str(pathlib.Path(__file__).resolve().parents[2])); ap.add_argument("--log"); ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test: sys.exit(self_test())
    root = pathlib.Path(a.root); sys.exit(run(root, pathlib.Path(a.log) if a.log else root / "Documentation/ASSET_LICENCE_LOG.json"))
