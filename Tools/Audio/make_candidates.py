#!/usr/bin/env python3
"""H02/H04: generate the CANDIDATE sound files, the manifest, the provenance log and the Unity .meta files.

Everything is original procedural synthesis (standard library only). EVERY output is a CANDIDATE marked
'procedural, awaiting owner approval'. Nothing has been listened to; the measurements below are numbers, not judgement.

Usage: make_candidates.py [--only PREFIX] [--no-write] [--verify] [--self-test]
  (default) build all ids in Documentation/AUDIO_ACTION_CATALOGUE.json that have a recipe, write WAVs, manifest, log, metas
  --verify  do not synthesise: re-measure the files on disk and check them against the manifest (sha256, levels, loop seam)
"""
import argparse, csv, hashlib, json, pathlib, sys, time

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
ROOT = HERE.parents[1]
import synth_core as sc  # noqa: E402
import loudness  # noqa: E402
from recipes_sfx import REGISTRY  # noqa: E402
import recipes_loops  # noqa: E402,F401  (registers loops)
import recipes_bark  # noqa: E402

CAND = "Game/Assets/Audio/Candidates"
CATALOGUE = "Documentation/AUDIO_ACTION_CATALOGUE.json"
MANIFEST = "Documentation/AUDIO_CANDIDATES_MANIFEST.json"
LOG = "Documentation/AUDIO_CANDIDATES_LOG.csv"
BARK_MAP = CAND + "/bark_name_to_archetype.txt"
STATUS = "procedural, awaiting owner approval"
LICENCE = "original synthesis by project tools, no third-party material; licence to be set by owner (CC0 proposed)"
GENERATOR = "Tools/Audio/make_candidates.py"
# PROVISIONAL loudness targets: RMS of the audible part in dBFS (this is NOT LUFS) and a -3 dBFS peak ceiling (headroom for inter-sample peaks).
TARGET_RMS = {"sfx": -18.0, "ui": -22.0, "stinger": -17.0, "loop": -24.0, "bark": -19.0}
PEAK_CEILING = -3.0
# limits for the check (a candidate outside them is a build failure, so a broken file can not be written quietly)
PEAK_MAX, PEAK_MIN, RMS_MIN, LEAD_MAX = -2.0, -20.0, -40.0, 0.12

# Passenger display names to archetype ids. PROVISIONAL: first names come from the archetype list in the design notes; spoken
# titles and the nicknames are invented here so a name shown on a passenger can pick a bark set.
BARK_NAMES = [
    ("Carl", "carl"), ("Commuter", "carl"), ("Gertrude", "gertrude"), ("Gert", "gertrude"), ("Zed", "zed"), ("Brad", "brad"),
    ("Stan", "stan"), ("Sally", "sally"), ("Chad", "chad"), ("Karen", "karen"), ("Ron and Rhonda", "ron_and_rhonda"),
    ("Ron", "ron_and_rhonda"), ("Rhonda", "ron_and_rhonda"), ("Tina", "tina"), ("Ian", "ian"), ("Sid", "sid"), ("Rita", "rita"),
    ("Pete", "pete"), ("Frank", "frank"), ("Cathy", "cathy"),
]


def sha(path):
    return hashlib.sha256(pathlib.Path(path).read_bytes()).hexdigest()


def fname(id_):
    return id_.replace(".", "_") + ".wav"


def folder_for(entry):
    return entry["group"]


def render(id_, cls, fn):
    """Synthesize one id; returns the finished samples."""
    r = sc.rng("tt-h02/" + id_)
    x = fn(r)
    if cls == "loop":
        x = sc.make_loop(x, 0.25)
    else:
        x = sc.fade(sc.trim_lead(x), 2.0, 12.0)
    return to_target(sc.finish(x, TARGET_RMS[cls], PEAK_CEILING), cls)


def to_target(x, cls):
    """H05: a sound outside the loudness window of AUDIO.md is re-levelled to the target (soft-limited under the peak ceiling);
    a sound already inside it is returned unchanged."""
    target = loudness.TARGETS_LUFS[cls]
    now = loudness.integrated_lufs(x, sc.SR)
    y = x
    if abs(now - target) > loudness.TOLERANCE_LU:
        gain = 10 ** ((target - now) / 20.0)
        for _ in range(12):
            y = sc.soft_limit([v * gain for v in x], 10 ** (PEAK_CEILING / 20.0))
            now = loudness.integrated_lufs(y, sc.SR)
            if abs(now - target) <= 0.5:
                break
            gain *= 10 ** ((target - now) / 20.0)
    over = loudness.true_peak_dbtp(y) - (loudness.TRUE_PEAK_MAX_DBTP - 0.1)     # 0.1 dB spare for 16-bit rounding
    if over > 0:
        y = [v * 10 ** (-over / 20.0) for v in y]
    return y


def check_metrics(m, cls):
    bad = []
    if m["peak_dbfs"] > PEAK_MAX:
        bad.append("peak too hot")
    if m["peak_dbfs"] < (PEAK_MIN - 10 if cls == "loop" else PEAK_MIN):
        bad.append("peak far too low")
    if m["rms_dbfs"] < RMS_MIN:
        bad.append("silent")
    if cls != "loop" and m["leading_silence_s"] > LEAD_MAX:
        bad.append("leading silence")
    if abs(m["dc_offset"]) > 0.01:
        bad.append("dc offset")
    if cls == "loop":
        bad += sc.loop_ok(m)
    return bad


def meta_text(guid, folder=False, loop=False):
    if folder:
        return f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    if guid is None:
        raise ValueError
    return (f"fileFormatVersion: 2\nguid: {guid}\nAudioImporter:\n  externalObjects: {{}}\n  serializedVersion: 7\n  defaultSettings:\n"
            "    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 1\n"
            "    quality: 1\n    conversionMode: 0\n    preloadAudioData: 0\n  platformSettingsOverride: {}\n  forceToMono: 0\n  normalize: 0\n"
            f"  loadInBackground: 0\n  ambisonic: 0\n  3D: {0 if loop else 1}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def text_meta(guid):
    return f"fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def guid_for(rel):
    return hashlib.md5(("tt-audio-candidates/" + rel).encode()).hexdigest()


def write_meta(path, text):
    mp = pathlib.Path(str(path) + ".meta")
    if not mp.exists():          # never overwrite a GUID Unity (or an earlier run) already made
        mp.write_text(text, encoding="utf-8", newline="\n")


def build(root, only=None, write=True):
    cat = json.loads((root / CATALOGUE).read_text(encoding="utf-8"))
    entries, files = [], []
    t0 = time.time()
    for a in cat["actions"]:
        id_ = a["id"]
        if only and not id_.startswith(only):
            continue
        if a["kind"] == "bark":
            arch = id_.split(".", 1)[1]; cls = "bark"
            if arch not in recipes_bark.ARCH:
                continue
            outs = [(f"bark_{arch}_v{v}.wav", recipes_bark.bark(arch, v), "bark", v) for v in range(1, recipes_bark.VARIANTS + 1)]
            outs = [(fn, to_target(sc.finish(sc.fade(sc.trim_lead(x), 3.0, 25.0), TARGET_RMS["bark"], PEAK_CEILING), cls), cls, v) for fn, x, cls, v in outs]
        else:
            if id_ not in REGISTRY:
                continue
            cls, fn = REGISTRY[id_]
            outs = [(fname(id_), render(id_, cls, fn), cls, 0)]
        ent = {"id": id_, "group": a["group"], "class": cls, "approved": False, "status": STATUS, "files": []}
        for fn, x, cls, v in outs:
            rel = f"{CAND}/{folder_for(a)}/{fn}"
            m = sc.measure(x)
            bad = check_metrics(m, cls)
            if bad:
                raise SystemExit(f"{id_}: {fn} fails its own check: {bad} {m}")
            if write:
                p = root / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                sc.write_wav(p, x)
                ent["files"].append({"file": rel, "sha256": sha(p), "metrics": m, "variant": v})
                files.append((rel, id_, a["group"], cls))
            else:
                ent["files"].append({"file": rel, "metrics": m, "variant": v})
        entries.append(ent)
    return cat, entries, files, time.time() - t0


def write_support(root, entries, files):
    # manifest (merge so an --only run keeps the rest)
    mpath = root / MANIFEST
    old, retired = {}, []
    if mpath.exists():
        was = json.loads(mpath.read_text(encoding="utf-8"))
        old = {e["id"]: e for e in was["entries"]}
        retired = was.get("retired", [])     # clips of ids taken out of the catalogue: still on disk, so still listed
    for e in entries:
        old[e["id"]] = e
    doc = {"schema": 1, "task": "H02/H04", "status": STATUS,
           "note": "Every file is a procedural CANDIDATE. approved is false everywhere; nobody has listened to any of them. rms_dbfs is RMS of the audible part (not LUFS); integrated loudness and true peak are checked by Tools/Audio/check_loudness.py against Documentation/AUDIO.md. Targets are PROVISIONAL.",
           "generator": GENERATOR, "licence": LICENCE, "targets_rms_dbfs": TARGET_RMS, "peak_ceiling_dbfs": PEAK_CEILING,
           "entries": [old[k] for k in sorted(old)], "retired": retired}
    mpath.write_text(json.dumps(doc, indent=1) + "\n", encoding="utf-8", newline="\n")
    # provenance log: one row per file
    rows = []
    for e in sorted(doc["entries"] + retired, key=lambda e: e["id"]):
        for f in e["files"]:
            rows.append([f["file"], e["id"], e["class"], "procedural synthesis", GENERATOR, "seed tt-h02/" + e["id"] if e["group"] != "bark" else f"seed bark/{e['id'].split('.',1)[1]}/{f['variant']}",
                         LICENCE, STATUS, f["sha256"], "not listened to"])
    with open(root / LOG, "w", encoding="utf-8", newline="") as fh:
        w = csv.writer(fh, lineterminator="\n")
        w.writerow(["file", "action_id", "class", "origin", "generator", "seed", "licence", "status", "sha256", "listening"])
        w.writerows(rows)
    # bark name map
    bm = root / BARK_MAP
    bm.parent.mkdir(parents=True, exist_ok=True)
    bm.write_text("# PROVISIONAL display name to archetype id for passenger barks (H04). One 'name<TAB>archetype' per line; names match case-insensitively.\n"
                  "# Archetype ids are the ones in ArchetypeBehaviours.cs; a bark set is bark.<archetype> = bark_<archetype>_v1..v3.wav\n"
                  + "".join(f"{n}\t{a}\n" for n, a in BARK_NAMES), encoding="utf-8", newline="\n")
    # metas
    folders = {root / CAND}
    for rel, id_, group, cls in files:
        folders.add((root / rel).parent)
        write_meta(root / rel, meta_text(guid_for(rel), loop=(cls == "loop")))
    for fo in sorted(folders):
        relf = fo.relative_to(root).as_posix()
        if fo.exists():
            write_meta(fo, meta_text(guid_for(relf), folder=True))
    write_meta(bm, text_meta(guid_for(BARK_MAP)))
    return len(rows)


def verify(root):
    doc = json.loads((root / MANIFEST).read_text(encoding="utf-8"))
    problems = 0
    nfiles = 0
    for e in doc["entries"] + doc.get("retired", []):
        for f in e["files"]:
            nfiles += 1
            p = root / f["file"]
            if not p.exists():
                print("MISSING", f["file"]); problems += 1; continue
            with open(p, "rb") as fh:
                head = fh.read(200)
            if head.startswith(b"version https://git-lfs"):   # checkout without LFS: the pointer's oid is the sha256 of the real file
                if ("oid sha256:" + f["sha256"]) not in head.decode("ascii", "replace"):
                    print("CHANGED (LFS pointer)", f["file"]); problems += 1
                continue
            if sha(p) != f["sha256"]:
                print("CHANGED", f["file"]); problems += 1; continue
            x, sr = sc.read_wav(p)
            bad = check_metrics(sc.measure(x, sr), e["class"])
            if sr != sc.SR or bad:
                print("BAD", f["file"], bad); problems += 1
    print(f"verified {nfiles} files, {problems} problem(s)")
    return problems == 0


def self_test():
    # determinism: one id synthesised twice is identical; loop ids pass the seam rules; a click-y loop is detected
    a = render("sfx.game.stamp", *REGISTRY["sfx.game.stamp"])
    b = render("sfx.game.stamp", *REGISTRY["sfx.game.stamp"])
    assert a == b, "synthesis is not deterministic"
    assert max(abs(v) for v in a) <= 10 ** (PEAK_CEILING / 20) + 1e-6
    k1, k2 = recipes_bark.bark("karen", 1), recipes_bark.bark("karen", 1)
    assert k1 == k2 and recipes_bark.bark("karen", 1) != recipes_bark.bark("karen", 2)
    clicky = [0.5] * 20000 + [-0.5] * 20000     # jumps at the seam
    mm = sc.measure(clicky)
    assert "click at the seam" in sc.loop_ok(mm), mm
    assert check_metrics(sc.measure([0.0] * 5000), "sfx"), "silence must be rejected"
    lp_ = render("loop.sky.rain", *REGISTRY["loop.sky.rain"])
    assert not check_metrics(sc.measure(lp_), "loop"), sc.measure(lp_)
    assert set(recipes_bark.ARCH) == {a for _, a in BARK_NAMES}, "bark names must cover exactly the 16 archetypes"
    print("make_candidates self-test: PASS")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--no-write", action="store_true")
    ap.add_argument("--verify", action="store_true")
    ap.add_argument("--self-test", action="store_true")
    ap.add_argument("--root", default=str(ROOT))
    a = ap.parse_args()
    root = pathlib.Path(a.root)
    if a.self_test:
        self_test(); return 0
    if a.verify:
        return 0 if verify(root) else 1
    cat, entries, files, secs = build(root, a.only, not a.no_write)
    total = sum(len(e["files"]) for e in entries)
    if not a.no_write:
        rows = write_support(root, entries, files)
        print(f"wrote {total} files for {len(entries)} action ids ({rows} log rows) in {secs:.0f}s")
    else:
        print(f"checked {total} files for {len(entries)} action ids in {secs:.0f}s (nothing written)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
