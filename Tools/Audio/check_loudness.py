#!/usr/bin/env python3
"""H05: integrated loudness (BS.1770) and true peak of every candidate audio file against the targets in Documentation/AUDIO.md.

Usage: check_loudness.py [--root PATH] [--report] [--self-test]
  A Git LFS pointer (a CI checkout without LFS) can not be measured; it is counted and reported as NOT measured. Its content is
  still pinned by the sha256 checks of make_candidates.py --verify and make_music.py --verify.
"""
import argparse, json, pathlib, re, sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import loudness as ld  # noqa: E402
import synth_core as sc  # noqa: E402

CANDIDATES = "Game/Assets/Audio/Candidates"
SFX_MANIFEST = "Documentation/AUDIO_CANDIDATES_MANIFEST.json"
MUSIC_MANIFEST = "Documentation/AUDIO_MUSIC_STEMS_MANIFEST.json"
DOC = "Documentation/AUDIO.md"
ROW = re.compile(r"^\|\s*`(\w+)`\s*\|\s*(-?[\d.]+) LUFS\s*\|\s*.?\s*([\d.]+) LU\s*\|\s*(-?[\d.]+) dBTP\s*\|", re.M)


def doc_problems(text):
    rows = {m[0]: (float(m[1]), float(m[2]), float(m[3])) for m in ROW.findall(text)}
    want = {c: (t, ld.TOLERANCE_LU, ld.TRUE_PEAK_MAX_DBTP) for c, t in ld.TARGETS_LUFS.items()}
    return [] if rows == want else [f"{DOC}: target table {rows} differs from loudness.py {want}"]


def problems(name, cls, x, sr, loudness_too=True):
    bad = []
    tp = ld.true_peak_dbtp(x)
    if tp > ld.TRUE_PEAK_MAX_DBTP:
        bad.append(f"{name}: true peak {tp:.2f} dBTP over {ld.TRUE_PEAK_MAX_DBTP}")
    lufs = None
    if loudness_too:
        lufs = ld.integrated_lufs(x, sr)
        if not abs(lufs - ld.TARGETS_LUFS[cls]) <= ld.TOLERANCE_LU:
            bad.append(f"{name}: {lufs:.2f} LUFS, target {ld.TARGETS_LUFS[cls]} +/- {ld.TOLERANCE_LU} ({cls})")
    return bad, lufs, tp


def read(path):
    """(samples, rate), or None for a Git LFS pointer."""
    with open(path, "rb") as fh:
        if fh.read(40).startswith(b"version https://git-lfs"):
            return None
    return sc.read_wav(path)


def check(root, report=False):
    bad = doc_problems((root / DOC).read_text(encoding="utf-8-sig"))
    listed, measured, pointers = set(), 0, 0

    def one(rel, cls, loudness_too):
        nonlocal measured, pointers
        listed.add(rel)
        p = root / rel
        if not p.exists():
            bad.append(f"{rel}: missing")
            return None
        w = read(p)
        if w is None:
            pointers += 1
            return None
        measured += 1
        more, lufs, tp = problems(rel, cls, w[0], w[1], loudness_too)
        bad.extend(more)
        if report:
            print(f"{rel}\t{cls}\t{'' if lufs is None else round(lufs, 2)}\t{tp:.2f}")
        return w

    sfx = json.loads((root / SFX_MANIFEST).read_text(encoding="utf-8"))
    for e in sfx["entries"] + sfx.get("retired", []):     # retired clips have no action any more but are still on disk
        for f in e["files"]:
            one(f["file"], e["class"], True)
    themes = {}
    for s in json.loads((root / MUSIC_MANIFEST).read_text(encoding="utf-8"))["stems"]:
        themes.setdefault(s["id"], []).append(one(s["file"], "music_mix", False))   # a stem is judged by its peak; loudness by the full mix
    for name, stems in sorted(themes.items()):
        if all(stems):
            more, lufs, tp = problems(f"music mix {name}", "music_mix", sc.add(*[w[0] for w in stems]), stems[0][1])
            bad.extend(more)
            if report:
                print(f"music mix {name}\tmusic_mix\t{lufs:.2f}\t{tp:.2f}")
    for p in sorted((root / CANDIDATES).rglob("*.wav")):
        if p.relative_to(root).as_posix() not in listed:
            bad.append(f"{p.relative_to(root).as_posix()}: in no manifest, so it has no loudness class")
    for b in bad:
        print("PROBLEM", b)
    print(f"check_loudness: {'FAIL' if bad else 'ok'} ({measured} files measured, {pointers} LFS pointers not measured, {len(bad)} problem(s))")
    return not bad


def self_test():
    import math
    ld.self_test()
    sr = sc.SR

    def tone(amp):
        return [amp * math.sin(2 * math.pi * 997 * i / sr) for i in range(sr)]

    good = tone(10 ** ((ld.TARGETS_LUFS["sfx"] + 3.01) / 20))
    assert not problems("good", "sfx", good, sr)[0], problems("good", "sfx", good, sr)
    assert any("LUFS" in b for b in problems("quiet", "sfx", [v * 0.5 for v in good], sr)[0]), "6 dB too quiet must fail"
    assert any("true peak" in b for b in problems("hot", "sfx", tone(0.99), sr)[0]), "a hot peak must fail"
    assert doc_problems("| `sfx` | -18 LUFS | +/- 2 LU | -1 dBTP |"), "an incomplete table must fail"
    print("check_loudness self-test: PASS")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(HERE.parents[1]))
    ap.add_argument("--report", action="store_true")
    ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test:
        self_test()
        return 0
    return 0 if check(pathlib.Path(a.root), a.report) else 1


if __name__ == "__main__":
    sys.exit(main())
