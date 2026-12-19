#!/usr/bin/env python3
"""
K01 chunk authoring outside Unity (format: Game/Assets/Routes/CHUNK_FORMAT.md). Parsing, baking and validation are the
game's own C# (Tools/Routes/RouteBake, needs the .NET 8 SDK); Unity is not started.

  author_chunk.py new FILE --id s1_c07 [--kind arc --turn -45] [--stops 0.3,0.8] [--stage 1]   write an author file
  author_chunk.py bake DIR --out OUTDIR      bake and validate every author file in DIR
  author_chunk.py verify-samples             bake the 3 Samples/ chunks headless and compare with the committed baked files
  author_chunk.py session DIR --id ID        TIMED authoring by a person: writes a template, waits for Enter, bakes, prints the time
  author_chunk.py --self-test                no dotnet needed
"""
import argparse
import pathlib
import re
import subprocess
import sys
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Tools/Routes/RouteBake/RouteBake.csproj"
SAMPLES = ROOT / "Game/Assets/Routes/Samples"
TOLERANCE = 0.002  # metres; baked files are rounded to 1 mm and the maths library differs between machines


def template(chunk_id, stage=1, kind="straight", turn=0.0, stops=()):
    lines = [f"id: {chunk_id}", f"stage: {stage}", "generate:", f"  kind: {kind}"]
    if kind == "arc":
        lines.append(f"  turn_degrees: {turn:g}")
    lines.append("stops: [%s]" % ", ".join(f"{s:g}" for s in stops))
    return "\n".join(lines) + "\n"


def bake(src, out):
    """Return the exit code of the C# baker (0 ok, 1 rejected). The first call also builds it."""
    return subprocess.run(["dotnet", "run", "--project", str(PROJECT), "-c", "Release", "--", str(src), str(out)]).returncode


def same(a, b, tolerance=TOLERANCE):
    """Two baked chunk texts: identical apart from line endings and numbers within the tolerance."""
    number = re.compile(r"(?<![\w.])-?\d+(?:\.\d+)?(?:[eE]-?\d+)?(?![\w.])")
    if number.sub("#", a).split() != number.sub("#", b).split():
        return False
    return all(abs(float(x) - float(y)) <= tolerance for x, y in zip(number.findall(a), number.findall(b)))


def verify_samples():
    committed = sorted((SAMPLES / "baked").glob("*.chunk.yaml"))
    with tempfile.TemporaryDirectory() as t:
        started = time.monotonic()
        if bake(SAMPLES, t):
            print("samples: bake rejected")
            return 1
        seconds = time.monotonic() - started
        written = sorted(p.name for p in pathlib.Path(t).glob("*.chunk.yaml"))
        if len(written) != 3 or written != [p.name for p in committed]:
            print(f"samples: wrote {written}, committed {[p.name for p in committed]}")
            return 1
        stale = [p.name for p in committed if not same(p.read_text(encoding="utf-8"), (pathlib.Path(t) / p.name).read_text(encoding="utf-8"))]
        if stale:
            print(f"samples: committed baked files differ from a fresh bake: {stale}")
            return 1
    print(f"samples ok: 3 chunks baked headless in {seconds:.1f} s (build included), match the committed files")
    return 0


def session(folder, chunk_id):
    path = pathlib.Path(folder) / (chunk_id + ".yaml")
    if path.exists():
        print(f"{path} exists; choose another --id")
        return 2
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(template(chunk_id), encoding="utf-8")
    started = time.monotonic()
    print(f"Timer running. Edit {path} (format: Game/Assets/Routes/CHUNK_FORMAT.md), save, then press Enter.")
    while True:
        try:
            input()
        except (EOFError, KeyboardInterrupt):
            print("given up; no time recorded")
            return 1
        if path.read_text(encoding="utf-8") == template(chunk_id):
            print("the file is still the template; author your chunk, save and press Enter")
            continue
        with tempfile.TemporaryDirectory() as out:
            code = bake(path.parent, out)
        seconds = time.monotonic() - started
        if code == 0:
            print(f"VALID after {seconds:.0f} s (limit 300 s): {'within' if seconds < 300 else 'OVER'} the K01 limit")
            return 0 if seconds < 300 else 1
        print(f"not valid yet ({seconds:.0f} s); fix it and press Enter (Ctrl+C gives up)")


def self_test():
    text = template("x", 2, "arc", -45, (0.3, 0.8))
    assert text == "id: x\nstage: 2\ngenerate:\n  kind: arc\n  turn_degrees: -45\nstops: [0.3, 0.8]\n", text
    assert "turn_degrees" not in template("x") and template("x").endswith("stops: []\n")
    baked = "id: s0_c01\nstage: 1\npoints:\n  - [-0.016, 0, 152.5]\n"
    assert same(baked, baked.replace("\n", "\r\n"))
    assert same(baked, baked.replace("-0.016", "-0.017"))
    assert not same(baked, baked.replace("152.5", "152.6")), "moved point must be detected"
    assert not same(baked, baked.replace("s0_c01", "s0_c02")), "changed id must be detected"
    assert not same(baked, baked + "  - [0, 0, 155]\n"), "extra point must be detected"
    print("author_chunk self-test ok (template, tolerant compare, 3 differences detected)")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--self-test", action="store_true")
    sub = ap.add_subparsers(dest="command")
    new = sub.add_parser("new")
    new.add_argument("file")
    new.add_argument("--id", required=True)
    new.add_argument("--stage", type=int, default=1)
    new.add_argument("--kind", choices=["straight", "arc"], default="straight")
    new.add_argument("--turn", type=float, default=0.0)
    new.add_argument("--stops", default="")
    b = sub.add_parser("bake")
    b.add_argument("dir")
    b.add_argument("--out", required=True)
    sub.add_parser("verify-samples")
    s = sub.add_parser("session")
    s.add_argument("dir")
    s.add_argument("--id", required=True)
    a = ap.parse_args()
    if a.self_test:
        return self_test()
    if a.command == "new":
        path = pathlib.Path(a.file)
        if path.exists():
            print(f"{path} exists, not overwritten")
            return 2
        stops = [float(x) for x in a.stops.split(",") if x.strip()]
        path.write_text(template(a.id, a.stage, a.kind, a.turn, stops), encoding="utf-8")
        print(f"written {path}")
        return 0
    if a.command == "bake":
        return bake(a.dir, a.out)
    if a.command == "verify-samples":
        return verify_samples()
    if a.command == "session":
        return session(a.dir, a.id)
    ap.print_help()
    return 2


if __name__ == "__main__":
    sys.exit(main())
