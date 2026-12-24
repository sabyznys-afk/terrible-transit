#!/usr/bin/env python3
"""G13 asset licence log lint. Stdlib only.

Checks Documentation/ASSET_LICENCE_LOG.json against the shipped binary assets under Game/Assets.
  L1 every row has id, source, non-empty licence, a valid status and a non-empty path_globs list
  L2 every scanned file (art, audio, fonts, video) matches at least one row   (unlogged file = FAIL)
  L3 a file matching a 'blocked' row fails                                    (blocked source present = FAIL)
  L4 a row's 'recipe' path must exist
  L5 every Audio/Candidates .wav is listed in AUDIO_CANDIDATES_LOG.csv or AUDIO_MUSIC_LOG.csv
  'held_back' rows only warn: the files exist but must be removed or cleared before the RC.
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
    expect("missing log fails", check(pathlib.Path(tempfile.gettempdir()), pathlib.Path("nonexistent.json"))[0] != [])
    print("SELF-TEST " + ("PASS" if ok else "FAIL")); return 0 if ok else 1

if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("--root", default=str(pathlib.Path(__file__).resolve().parents[2])); ap.add_argument("--log"); ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test: sys.exit(self_test())
    root = pathlib.Path(a.root); sys.exit(run(root, pathlib.Path(a.log) if a.log else root / "Documentation/ASSET_LICENCE_LOG.json"))
