#!/usr/bin/env python3
"""H03: generate and verify the CANDIDATE music stems (5 themes x 4 layers), the stem manifest, the provenance log and the Unity .meta files.

Everything is original procedural synthesis (standard library only). EVERY output is a CANDIDATE marked 'procedural, awaiting owner approval'.
NOBODY HAS LISTENED TO THESE FILES; the numbers below are measurements, not judgement.

Usage: make_music.py [--only THEME] [--no-write] [--verify] [--self-test] [--root PATH]
  (default) synthesise all themes, master, write WAVs, manifest, log, metas
  --verify  do not synthesise: check the files on disk against the manifest, the bar grid and MusicDirector.cs
            (a Git LFS pointer, as on a CI checkout without LFS, is accepted: the pointer's sha256 and size are compared instead of the audio)
"""
import argparse, csv, json, pathlib, re, sys, time

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
ROOT = HERE.parents[1]
import synth_core as sc  # noqa: E402
import recipes_music as rm  # noqa: E402
import make_candidates as mc  # noqa: E402  (meta writers, sha, licence and status strings: one source of truth)

CAND_DIR = "Game/Assets/Audio/Candidates/music"
MANIFEST = "Documentation/AUDIO_MUSIC_STEMS_MANIFEST.json"
LOG = "Documentation/AUDIO_MUSIC_LOG.csv"
DIRECTOR = "Game/Assets/Audio/Scripts/MusicDirector.cs"
GENERATOR = "Tools/Audio/make_music.py"
STATUS = mc.STATUS
LICENCE = mc.LICENCE
# PROVISIONAL: loudness target is the RMS (audible part, dBFS, NOT LUFS) of the SUM of the 4 stems of a theme. All stems of all themes
# get the gain that brings their theme's full mix to the target, so the themes are level-matched and stems keep their balance.
TARGET_MIX_RMS = -21.0
PEAK_CEILING = -3.0
MIX_SPREAD_MAX = 1.5          # dB between loudest and quietest theme (full mix)
STEM_RMS_MIN, STEM_PEAK_MAX = -40.0, -2.0
LAYER_ROLE = ["bed: pad and bass, always on", "rhythm: drums and the bus indicator tick", "tension: bus horn motif and plucked ostinato", "chaos: 16th arpeggio, dissonant stabs, siren, risers"]


def stem_file(theme, layer):
    return f"{CAND_DIR}/music_{theme}_{layer}.wav"


def gated_rms(x):
    pk = max((abs(v) for v in x), default=0.0)
    loud = [v for v in x if abs(v) > pk * 0.003] or x
    return sc.rms(loud)


def master(stems):
    """DC-remove each stem, one common gain for the theme so the sum hits the RMS target and its peak stays under the ceiling."""
    st = []
    for s in stems:
        dc = sum(s) / len(s)
        st.append([v - dc for v in s])
    mix = sc.add(*st)
    g = 10 ** (TARGET_MIX_RMS / 20.0) / max(gated_rms(mix), 1e-9)
    pk = max(abs(v) for v in mix) * g
    ceil = 10 ** (PEAK_CEILING / 20.0)
    if pk > ceil:
        g *= ceil / pk
    return [[v * g for v in s] for s in st]


def quantise(x):
    return [max(-32767, min(32767, int(round(v * 32767)))) / 32767.0 for v in x]


def mix_metrics(stems):
    mix = sc.add(*stems)
    return {"rms_dbfs": round(sc.db(gated_rms(mix)), 2), "peak_dbfs": round(sc.db(max(abs(v) for v in mix)), 2), "seam": seam_problems(mix, sc.measure(mix))}


def seam_problems(x, m):
    """Seam rules for beat-aligned music. The toolkit's head/tail rules (first 0.5 s against last 0.5 s, first/last 0.1 s against the whole) judge
    ambient beds; on a drum stem they only report where the groove happens to start and end (a kick on beat 1, a decayed hat on beat 4), so they are
    NOT used here. What a seam can really get wrong is a click or a hole, so: no step bigger than the file's own sample steps, and the 0.5 s window
    straddling the seam (0.25 s before + 0.25 s after) must not be more than 6 dB under the file's overall RMS."""
    bad = []
    if m["loop_seam_step"] > max(2 * m["loop_typical_step"], 0.02):
        bad.append("click at the seam")
    w = int(0.25 * sc.SR)
    if sc.db(sc.rms(x[-w:] + x[:w])) - sc.db(sc.rms(x)) < -6.0:
        bad.append("hole at the seam")
    return bad


def stem_problems(x, m):
    bad = []
    if m["peak_dbfs"] > STEM_PEAK_MAX:
        bad.append("peak too hot")
    if m["rms_dbfs"] < STEM_RMS_MIN:
        bad.append("silent or far too quiet")
    if abs(m["dc_offset"]) > 0.01:
        bad.append("dc offset")
    return bad + seam_problems(x, m)


def director_facts(root):
    """Bpm, beats per bar and the chaos thresholds, read from the real C# source so the Python grid can not drift from the director."""
    src = (root / DIRECTOR).read_text(encoding="utf-8")
    bpm = float(re.search(r"Bpm = (\d+(?:\.\d+)?)f", src).group(1))
    bpb = int(re.search(r"BeatsPerBar = (\d+)", src).group(1))
    th = [float(v) for v in re.search(r"ChaosThresholds = \{([^}]*)\}", src).group(1).replace("f", "").split(",")]
    return bpm, bpb, th


def build(themes, write, root):
    t0 = time.time()
    out = []
    for name in themes:
        raw = rm.render_theme(name)
        st = [quantise(s) for s in master(raw)]     # quantise so that what is measured is what is written
        rows = []
        for i, x in enumerate(st):
            m = sc.measure(x)
            bad = stem_problems(x, m)
            if bad:
                raise SystemExit(f"{name}/{rm.LAYERS[i]} fails its own check: {bad} {m}")
            rows.append((i, x, m))
        mm = mix_metrics(st)
        if mm["seam"]:
            raise SystemExit(f"{name} full mix fails the seam check: {mm}")
        if mm["peak_dbfs"] > PEAK_CEILING + 0.05:
            raise SystemExit(f"{name} full mix peak {mm['peak_dbfs']} over the ceiling")
        out.append((name, rows, mm))
        print(f"  {name}: mix rms {mm['rms_dbfs']} dBFS, peak {mm['peak_dbfs']} dBFS", flush=True)
    rms_all = [mm["rms_dbfs"] for _, _, mm in out]
    if len(out) == len(rm.ORDER) and max(rms_all) - min(rms_all) > MIX_SPREAD_MAX:
        raise SystemExit(f"themes are not level matched: {rms_all}")
    entries = []
    for name, rows, mm in out:
        for i, x, m in rows:
            rel = stem_file(name, rm.LAYERS[i])
            if write:
                p = root / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                sc.write_wav(p, x)
                entries.append((name, i, rel, mc.sha(p), m))
            else:
                entries.append((name, i, rel, None, m))
    return out, entries, time.time() - t0


def write_support(root, out, entries, bpm, bpb, th):
    old_themes = {}
    mp = root / MANIFEST
    mix_by = {name: mm for name, _, mm in out}
    ents = {(e[0], e[1]): e for e in entries}
    themes_doc, stems_doc, log_rows = [], [], []
    for name in rm.ORDER:
        spec = rm.THEMES[name]
        if name not in mix_by:                    # --only run: keep what the manifest already says about the other themes
            continue
        themes_doc.append({"id": name, "music_theme": spec["music_theme"], "region": spec["region"], "routes": spec["routes"], "key": spec["key"], "feel": spec["feel"],
                           "mix_rms_dbfs": mix_by[name]["rms_dbfs"], "mix_peak_dbfs": mix_by[name]["peak_dbfs"]})
        for i in range(4):
            _, _, rel, sha, m = ents[(name, i)]
            stems_doc.append({"theme": spec["music_theme"], "id": name, "layer": i, "name": rm.LAYERS[i], "file": rel, "sha256": sha, "seconds": m["seconds"],
                              "peak_dbfs": m["peak_dbfs"], "rms_dbfs": m["rms_dbfs"], "approved": False})
            log_rows.append([rel, f"music.{name}.{rm.LAYERS[i]}", "music_stem", "procedural synthesis", GENERATOR, f"seed tt-h03/{name}/{rm.LAYERS[i]}", LICENCE, STATUS, sha, "not listened to"])
    head = {"schema": 1, "task": "H03", "status": STATUS,
            "note": "Every file is a procedural CANDIDATE. approved is false everywhere; nobody has listened to any of them. Loudness is the RMS of the audible part in dBFS (not LUFS) of the sum of the 4 stems of a theme; targets are PROVISIONAL.",
            "generator": GENERATOR, "licence": LICENCE, "sample_rate": sc.SR, "channels": 1,
            "bpm": bpm, "beats_per_bar": bpb, "bars": rm.BARS, "loop_samples": rm.PERIOD,
            "chaos_thresholds": th, "layer_roles": LAYER_ROLE,
            "target_mix_rms_dbfs": TARGET_MIX_RMS, "peak_ceiling_dbfs": PEAK_CEILING, "mix_spread_max_db": MIX_SPREAD_MAX}
    txt = json.dumps(head, indent=1)[:-2]
    txt += ',\n "themes": [\n' + ",\n".join("  " + json.dumps(t) for t in themes_doc) + '\n ],\n "stems": [\n' + ",\n".join("  " + json.dumps(s) for s in stems_doc) + "\n ]\n}\n"
    mp.write_text(txt, encoding="utf-8", newline="\n")
    with open(root / LOG, "w", encoding="utf-8", newline="") as fh:
        w = csv.writer(fh, lineterminator="\n")
        w.writerow(["file", "action_id", "class", "origin", "generator", "seed", "licence", "status", "sha256", "listening"])
        w.writerows(log_rows)
    folder = root / CAND_DIR
    mc.write_meta(folder, mc.meta_text(mc.guid_for(CAND_DIR), folder=True))
    for _, _, rel, _, _ in entries:
        mc.write_meta(root / rel, mc.meta_text(mc.guid_for(rel), loop=True))


def lfs_info(path):
    """(oid, size) of a Git LFS pointer, or None for a real file."""
    with open(path, "rb") as fh:
        head = fh.read(200)
    if not head.startswith(b"version https://git-lfs"):
        return None
    t = head.decode("ascii", "replace")
    oid = re.search(r"oid sha256:([0-9a-f]+)", t)
    size = re.search(r"size (\d+)", t)
    return (oid.group(1) if oid else None, int(size.group(1)) if size else None)


def verify(root):
    root = pathlib.Path(root)
    doc = json.loads((root / MANIFEST).read_text(encoding="utf-8"))
    bad = []
    bpm, bpb, th = director_facts(root)
    if (doc["bpm"], doc["beats_per_bar"], doc["chaos_thresholds"]) != (bpm, bpb, th):
        bad.append(f"manifest grid/thresholds {doc['bpm']},{doc['beats_per_bar']},{doc['chaos_thresholds']} differ from MusicDirector.cs {bpm},{bpb},{th}")
    exact = doc["bars"] * bpb * 60.0 / bpm * doc["sample_rate"]
    if abs(doc["loop_samples"] - exact) > 1.0:
        bad.append(f"loop_samples {doc['loop_samples']} is not on the bar grid ({exact:.2f})")
    if len(doc["layer_roles"]) != len(th):
        bad.append("layer count differs from the director")
    log = {}
    with open(root / LOG, encoding="utf-8", newline="") as fh:
        for row in csv.DictReader(fh):
            log[row["file"]] = row
    by_theme, nfiles, content = {}, 0, 0
    for s in doc["stems"]:
        nfiles += 1
        p = root / s["file"]
        by_theme.setdefault(s["id"], {})[s["layer"]] = s
        if s["approved"]:
            bad.append(f"{s['file']}: marked approved, nobody has approved it")
        lr = log.get(s["file"])
        if not lr or lr["status"] != STATUS or lr["sha256"] != s["sha256"] or lr["listening"] != "not listened to":
            bad.append(f"{s['file']}: provenance log row missing or inconsistent")
        if not pathlib.Path(str(p) + ".meta").exists():
            bad.append(f"{s['file']}: no .meta")
        if not p.exists():
            bad.append(f"{s['file']}: missing"); continue
        lfs = lfs_info(p)
        if lfs:
            if lfs[0] != s["sha256"]:
                bad.append(f"{s['file']}: LFS pointer oid differs from manifest")
            if lfs[1] != 44 + 2 * doc["loop_samples"]:
                bad.append(f"{s['file']}: LFS size {lfs[1]} is not a whole loop")
            continue
        content += 1
        if mc.sha(p) != s["sha256"]:
            bad.append(f"{s['file']}: changed (sha256)"); continue
        x, sr = sc.read_wav(p)
        if sr != doc["sample_rate"] or len(x) != doc["loop_samples"]:
            bad.append(f"{s['file']}: {len(x)} samples at {sr}, expected {doc['loop_samples']} at {doc['sample_rate']}")
        pr = stem_problems(x, sc.measure(x, sr))
        if pr:
            bad.append(f"{s['file']}: {pr}")
    rms_all = []
    for t in doc["themes"]:
        ls = by_theme.get(t["id"], {})
        if sorted(ls) != [0, 1, 2, 3]:
            bad.append(f"{t['id']}: needs exactly layers 0..3, has {sorted(ls)}")
            continue
        rms_all.append(t["mix_rms_dbfs"])
        if t["mix_peak_dbfs"] > doc["peak_ceiling_dbfs"] + 0.05:
            bad.append(f"{t['id']}: mix peak over the ceiling")
        if all(not lfs_info(root / ls[i]["file"]) and (root / ls[i]["file"]).exists() for i in range(4)):
            mm = mix_metrics([sc.read_wav(root / ls[i]["file"])[0] for i in range(4)])
            if abs(mm["rms_dbfs"] - t["mix_rms_dbfs"]) > 0.15 or mm["seam"] or mm["peak_dbfs"] > doc["peak_ceiling_dbfs"] + 0.05:
                bad.append(f"{t['id']}: re-measured mix {mm} differs from the manifest")
    if rms_all and max(rms_all) - min(rms_all) > doc["mix_spread_max_db"]:
        bad.append(f"themes not level matched: {rms_all}")
    if {t["id"] for t in doc["themes"]} != set(rm.ORDER):
        bad.append("theme set differs from recipes_music.ORDER")
    for b in bad:
        print("PROBLEM", b)
    print(f"verified {nfiles} stem files ({content} with audio content, {nfiles - content} LFS pointers), {len(bad)} problem(s)")
    return not bad


def self_test():
    spec = rm.THEMES["city"]
    a, b = rm.stem_rhythm(spec, sc.rng("x")), rm.stem_rhythm(spec, sc.rng("x"))
    assert a == b and len(a) == rm.PERIOD, "not deterministic or wrong length"
    assert abs(rm.PERIOD - rm.BEAT * 4 * rm.BARS) <= 0.5
    s = rm.Stem(); s.put([1.0, 1.0, 1.0], rm.BARS * 4 - 0.0001)      # a note at the very end wraps onto the start
    assert s.buf[0] == 1.0 and s.buf[-1] == 1.0
    ok = [0.1 * ((i // 50) % 2) for i in range(2000)]
    z = [0.0] * 5000
    assert stem_problems(z, sc.measure(z)), "silence must be rejected"
    c = [0.5] * 20000 + [-0.5] * 20000
    assert "click at the seam" in stem_problems(c, sc.measure(c)), "a clicky loop must be detected"
    h = [0.0] * 30000 + [0.3 * ((i // 20) % 2 * 2 - 1) for i in range(60000)] + [0.0] * 30000   # silent at both ends: a hole at the seam
    assert "hole at the seam" in seam_problems(h, sc.measure(h)), "a hole must be detected"
    g = master([[0.5] * 100 + [-0.5] * 100, [0.1] * 200])
    assert len(g) == 2
    bpm, bpb, th = director_facts(ROOT)
    assert bpm == rm.BPM and bpb == rm.BEATS_PER_BAR and len(th) == 4, "director source and recipes disagree"
    print("make_music self-test: PASS")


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
    themes = [a.only] if a.only else rm.ORDER
    bpm, bpb, th = director_facts(root)
    if (bpm, bpb) != (rm.BPM, rm.BEATS_PER_BAR):
        raise SystemExit("recipes grid differs from MusicDirector.cs")
    out, entries, secs = build(themes, not a.no_write, root)
    if a.no_write:
        print(f"checked {len(entries)} stems in {secs:.0f}s (nothing written)")
    else:
        if a.only:
            raise SystemExit("--only needs --no-write (the manifest is written for the full set)")
        write_support(root, out, entries, bpm, bpb, th)
        print(f"wrote {len(entries)} stems in {secs:.0f}s")
    return 0


if __name__ == "__main__":
    sys.exit(main())
