#!/usr/bin/env python3
"""H02/H04 coverage script: maps every game sound action id to a sound file and prints the gaps. Standard library only.

Inputs
  Documentation/AUDIO_ACTION_CATALOGUE.json   every action id, enumerated from the game code (Tools/Audio/build_catalogue.py)
  Documentation/AUDIO_CANDIDATES_MANIFEST.json  action id -> sound file(s), with sha256 and measurements (Tools/Audio/make_candidates.py)
  the WAV files under Game/Assets/Audio/Candidates

What it checks
  1 every catalogue id has a manifest entry, and every file of it exists, matches its sha256 and re-measures inside the limits
  2 a bark id (one per archetype) has at least 3 variant files
  3 the manifest has no id the catalogue does not know (orphan) and no two ids share one file by accident
  4 optional: the catalogue is not stale against the code (--check-catalogue)
It then REPORTS, without failing unless asked: ids whose sound is still only a candidate (approved=false), and ids with no emitter in the
game yet (wired_in_game=false). A coverage of 100 percent means "a file is mapped", NOT "the sound is good" and NOT "the game plays it".

Usage: audio_coverage.py [--root PATH] [--check-catalogue] [--require-approved] [--require-wired] [--self-test] [-q]
Exit 0 = every id mapped to a healthy file (plus the flags you asked for), 1 otherwise.
"""
import argparse, hashlib, json, pathlib, struct, sys, tempfile, wave

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
CATALOGUE = "Documentation/AUDIO_ACTION_CATALOGUE.json"
MANIFEST = "Documentation/AUDIO_CANDIDATES_MANIFEST.json"
BARK_VARIANTS = 3


def lfs_oid(path):
    """sha256 a Git LFS pointer file stands for (a checkout without LFS, as on the CI runner), or None for a real file."""
    with open(path, "rb") as fh:
        head = fh.read(200)
    if not head.startswith(b"version https://git-lfs"):
        return None
    for line in head.decode("ascii", "replace").splitlines():
        if line.startswith("oid sha256:"):
            return line[len("oid sha256:"):].strip()
    return None


def _read_wav(path):
    with wave.open(str(path), "rb") as w:
        if w.getsampwidth() != 2 or w.getnchannels() != 1:
            raise ValueError("not 16-bit mono")
        raw = w.readframes(w.getnframes())
        sr = w.getframerate()
    cnt = len(raw) // 2
    return [s / 32768.0 for s in struct.unpack("<%dh" % cnt, raw)], sr


def _healthy(path, cls):
    """Peak, loudness and silence of the file as it is on disk. Returns a list of problems."""
    import math
    x, sr = _read_wav(path)
    if len(x) < sr // 20:
        return ["shorter than 0.05 s"]
    pk = max(abs(v) for v in x)
    if pk < 1e-4:
        return ["silent"]
    if 20 * math.log10(pk) > -0.5:
        return ["peak above -0.5 dBFS"]
    gate = pk * 0.003
    loud = [v for v in x if abs(v) > gate]
    rms = 20 * math.log10(max(math.sqrt(sum(v * v for v in loud) / len(loud)), 1e-9))
    bad = []
    if rms < -40:
        bad.append("far too quiet")
    if cls == "loop":
        diffs = sorted(abs(x[i + 1] - x[i]) for i in range(len(x) - 1))
        typical = diffs[int(0.995 * (len(diffs) - 1))]
        if abs(x[0] - x[-1]) > max(2 * typical, 0.02):
            bad.append("click at the loop seam")
    return bad


def check(root, check_catalogue=False):
    """Returns (report dict, problems list). problems = gaps and integrity errors."""
    root = pathlib.Path(root)
    cat = json.loads((root / CATALOGUE).read_text(encoding="utf-8"))
    problems, gaps = [], []
    mp = root / MANIFEST
    entries = {}
    if mp.exists():
        entries = {e["id"]: e for e in json.loads(mp.read_text(encoding="utf-8"))["entries"]}
    ids = {a["id"]: a for a in cat["actions"]}
    seen_hash = {}
    for id_, a in sorted(ids.items()):
        e = entries.get(id_)
        if not e or not e.get("files"):
            gaps.append(id_)
            continue
        need = BARK_VARIANTS if a["kind"] == "bark" else 1
        if len(e["files"]) < need:
            problems.append(f"{id_}: {len(e['files'])} file(s), needs {need}")
            gaps.append(id_)
            continue
        ok = True
        for f in e["files"]:
            p = root / f["file"]
            if not p.exists():
                problems.append(f"{id_}: file missing {f['file']}"); ok = False; continue
            oid = lfs_oid(p)
            if oid is not None:   # LFS pointer: the oid IS the sha256 of the real file, so identity is checked; levels need the real file
                if oid != f["sha256"]:
                    problems.append(f"{id_}: LFS pointer differs from the manifest {f['file']}"); ok = False
                continue
            if hashlib.sha256(p.read_bytes()).hexdigest() != f["sha256"]:
                problems.append(f"{id_}: file changed since manifest {f['file']}"); ok = False; continue
            try:
                bad = _healthy(p, e["class"])
            except Exception as ex:  # a corrupt wav is a problem, not a crash
                bad = [str(ex)]
            if bad:
                problems.append(f"{id_}: {f['file']}: {', '.join(bad)}"); ok = False
            if f["sha256"] in seen_hash and seen_hash[f["sha256"]] != id_:
                problems.append(f"{id_}: same file content as {seen_hash[f['sha256']]} (not distinct)"); ok = False
            seen_hash[f["sha256"]] = id_
        if not ok:
            gaps.append(id_)
    for id_ in sorted(set(entries) - set(ids)):
        problems.append(f"manifest id not in catalogue (orphan): {id_}")
    mapped = [i for i in ids if i not in gaps]
    cand_only = [i for i in mapped if not entries[i].get("approved")]
    unwired = [i for i in mapped if not ids[i].get("wired_in_game")]
    stale = False
    if check_catalogue:
        sys.path.insert(0, str(root / "Tools/Audio"))
        import build_catalogue
        if (root / CATALOGUE).read_text(encoding="utf-8") != build_catalogue.dumps(build_catalogue.build(root)):
            stale = True
            problems.append("catalogue is stale against the game code (run Tools/Audio/build_catalogue.py)")
    return {"total": len(ids), "mapped": len(mapped), "gaps": gaps, "candidate_only": cand_only, "unwired": unwired, "stale": stale}, problems, ids


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(ROOT))
    ap.add_argument("--check-catalogue", action="store_true")
    ap.add_argument("--require-approved", action="store_true")
    ap.add_argument("--require-wired", action="store_true")
    ap.add_argument("--self-test", action="store_true")
    ap.add_argument("-q", "--quiet", action="store_true")
    a = ap.parse_args(argv)
    if a.self_test:
        return self_test()
    rep, problems, ids = check(a.root, a.check_catalogue)
    by_group = {}
    for i, rec in ids.items():
        g = by_group.setdefault(rec["group"], [0, 0])
        g[0] += 1
        g[1] += 0 if i in rep["gaps"] else 1
    print(f"audio action coverage: {rep['mapped']}/{rep['total']} action ids mapped to a healthy sound file")
    if not a.quiet:
        for g, (t, m) in sorted(by_group.items()):
            print(f"  {g:10s} {m:4d}/{t:<4d}")
    if rep["gaps"]:
        print(f"GAPS ({len(rep['gaps'])} ids without a usable sound):")
        for i in rep["gaps"]:
            print("  -", i)
    for p in problems:
        print("PROBLEM:", p)
    print(f"candidate only (not approved by the owner): {len(rep['candidate_only'])} of {rep['mapped']} mapped ids")
    print(f"no emitter in the game yet (wired_in_game=false): {len(rep['unwired'])} of {rep['mapped']} mapped ids")
    fail = bool(rep["gaps"] or problems)
    if a.require_approved and rep["candidate_only"]:
        print("FAIL: --require-approved and no sound is approved"); fail = True
    if a.require_wired and rep["unwired"]:
        print("FAIL: --require-wired and some ids are not played by any game code"); fail = True
    print("FAIL" if fail else "PASS")
    return 1 if fail else 0


def self_test():
    import copy, math
    def mk(d, name, freq=440.0, n=4410, amp=0.5, click=False):
        p = d / name
        p.parent.mkdir(parents=True, exist_ok=True)
        with wave.open(str(p), "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(44100)
            smp = [amp * math.sin(6.28318 * freq * i / 44100) * (1 if not click else 1) for i in range(n)]
            if click:
                smp[-1] = -amp
                smp[0] = amp
            w.writeframes(b"".join(struct.pack("<h", int(v * 32767)) for v in smp))
        return p
    with tempfile.TemporaryDirectory() as t:
        d = pathlib.Path(t)
        (d / "Documentation").mkdir()
        acts = [{"id": "a.one", "group": "g", "kind": "oneshot", "wired_in_game": True},
                {"id": "a.two", "group": "g", "kind": "oneshot", "wired_in_game": False},
                {"id": "bark.x", "group": "bark", "kind": "bark", "wired_in_game": False},
                {"id": "l.loop", "group": "g", "kind": "loop", "wired_in_game": False}]
        (d / CATALOGUE).write_text(json.dumps({"actions": acts}))
        def ent(id_, files, cls="sfx", appr=False):
            return {"id": id_, "class": cls, "approved": appr, "files": [{"file": f, "sha256": hashlib.sha256((d / f).read_bytes()).hexdigest()} for f in files]}
        for f, fr in (("s/one.wav", 440), ("s/two.wav", 550), ("s/b1.wav", 300), ("s/b2.wav", 310), ("s/b3.wav", 320), ("s/loop.wav", 330)):
            mk(d, f, fr)
        full = [ent("a.one", ["s/one.wav"]), ent("a.two", ["s/two.wav"]), ent("bark.x", ["s/b1.wav", "s/b2.wav", "s/b3.wav"], "bark"), ent("l.loop", ["s/loop.wav"], "loop")]
        mpath = d / MANIFEST
        def run(entries):
            mpath.write_text(json.dumps({"entries": entries}))
            return check(d)
        rep, pr, _ = run(copy.deepcopy(full))
        assert rep["mapped"] == 4 and not rep["gaps"] and not pr, (rep, pr)
        assert rep["candidate_only"] == ["a.one", "a.two", "bark.x", "l.loop"] and rep["unwired"] == ["a.two", "bark.x", "l.loop"]
        rep, pr, _ = run(full[:1] + full[2:])                       # a.two missing from the manifest
        assert rep["gaps"] == ["a.two"], rep
        rep, pr, _ = run([full[0], full[1], ent("bark.x", ["s/b1.wav", "s/b2.wav"], "bark"), full[3]])   # only 2 bark variants
        assert "bark.x" in rep["gaps"] and any("needs 3" in p for p in pr), (rep, pr)
        (d / "s/two.wav").unlink()                                   # file gone
        rep, pr, _ = run(copy.deepcopy(full))
        assert "a.two" in rep["gaps"] and any("missing" in p for p in pr)
        mk(d, "s/two.wav", 551)                                      # file replaced after the manifest was written
        rep, pr, _ = run(copy.deepcopy(full))
        assert any("changed" in p for p in pr)
        mk(d, "s/two.wav", 550)
        mk(d, "s/one.wav", 440, amp=0.0)                             # silent file must be refused (hash re-taken)
        rep, pr, _ = run([ent("a.one", ["s/one.wav"]), full[1], full[2], full[3]])
        assert any("silent" in p for p in pr), pr
        mk(d, "s/one.wav", 440)
        mk(d, "s/loop.wav", 330, click=True)                         # a loop that clicks at its seam
        rep, pr, _ = run([full[0], full[1], full[2], ent("l.loop", ["s/loop.wav"], "loop")])
        assert any("seam" in p for p in pr), pr
        mk(d, "s/loop.wav", 330)
        rep, pr, _ = run(full + [ent("ghost.id", ["s/one.wav"])])    # orphan manifest id
        assert any("orphan" in p for p in pr), pr
        rep, pr, _ = run([full[0], ent("a.two", ["s/one.wav"]), full[2], full[3]])   # two ids sharing one file
        assert any("not distinct" in p for p in pr), pr
    print("audio_coverage self-test: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
