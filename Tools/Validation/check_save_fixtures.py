#!/usr/bin/env python3
"""J09 / E06: the company save format must have a golden fixture for every released format version, and every
fixture must load. No Unity, no .NET: the format is re-implemented here from SaveFormat.cs (text, CRC-32 as zlib).

Checks
  * SaveFormat.CurrentVersion is read from the C# source (not hard-coded here).
  * Fixtures/company_v<N>.ttsave exists for every N in 1..CurrentVersion.
  * Every *.ttsave in the fixture folder parses: header "TTSAVE <n>", valid unique keys, crc32 line matches (CR removed).
  * The fixture named company_v<N>*.ttsave has header version N (a future-version fixture is named *_future and has N > Current).
  * Re-serialising a parsed fixture gives the same bytes (so the golden files are canonical and nobody hand-edited the CRC).
  * The base fixture company_v<Current>.ttsave carries at least one field (an empty file proves nothing).
Not covered here (done by Tests/Save.DotNet, which runs the real C# store on the same files): migration steps and
the never-overwrite-a-future-version rule.
Usage: check_save_fixtures.py [--self-test] [--root DIR]
"""
import re, sys, zlib, pathlib, tempfile, argparse

R = pathlib.Path(__file__).resolve().parents[2]
SRC = "Game/Assets/Scripts/Save/SaveFormat.cs"
FIXTURES = "Game/Assets/Scripts/Save/Tests/EditMode/Fixtures"
KEY = re.compile(r"^[a-z0-9_.]{1,64}$")

def current_version(root):
    m = re.search(r"CurrentVersion\s*=\s*(\d+)\s*;", (root / SRC).read_text(encoding="utf-8"))
    if not m: raise SystemExit("cannot find SaveFormat.CurrentVersion in " + SRC)
    return int(m.group(1))

def parse(raw):
    """Returns (version, [(key, value)]) or raises ValueError with the reason."""
    if not raw: raise ValueError("empty file")
    try: text = raw.decode("utf-8")
    except UnicodeDecodeError: raise ValueError("not UTF-8")
    text = text.replace("\r", "")
    if not text.endswith("\n"): raise ValueError("truncated (no final newline)")
    at = text.rfind("\ncrc32=")
    if at < 0: raise ValueError("no crc32 line")
    body = text[: at + 1]
    crc = text[at + 7:].rstrip("\n")
    if not re.fullmatch(r"[0-9A-Fa-f]{8}", crc): raise ValueError("bad crc32 text")
    if zlib.crc32(body.encode("utf-8")) != int(crc, 16): raise ValueError("checksum mismatch")
    lines = body.split("\n")
    m = re.fullmatch(r"TTSAVE (\d+)", lines[0])
    if not m: raise ValueError("bad header")
    fields, seen = [], set()
    for line in lines[1:]:
        if not line: continue
        k, eq, v = line.partition("=")
        if not eq or not k or not KEY.match(k) or k == "crc32" or k in seen: raise ValueError("bad line: " + line[:40])
        seen.add(k); fields.append((k, v))
    return int(m.group(1)), fields

def serialize(version, fields):
    body = "TTSAVE %d\n" % version + "".join("%s=%s\n" % kv for kv in fields)
    return (body + "crc32=%08X\n" % zlib.crc32(body.encode("utf-8"))).encode("utf-8")

def check(root):
    errs = []
    cur = current_version(root)
    fx = root / FIXTURES
    if not fx.is_dir(): return ["fixture folder missing: " + FIXTURES], cur, 0
    files = sorted(fx.glob("*.ttsave"))
    for v in range(1, cur + 1):
        if not (fx / ("company_v%d.ttsave" % v)).is_file():
            errs.append("no golden fixture for released format version %d (expected company_v%d.ttsave)" % (v, v))
    for f in files:
        raw = f.read_bytes()
        try: ver, fields = parse(raw)
        except ValueError as e: errs.append("%s does not load: %s" % (f.name, e)); continue
        if serialize(ver, fields) != raw: errs.append(f.name + ": not canonical (re-serialising changes the bytes)")
        m = re.match(r"company_v(\d+)", f.name)
        if not m: errs.append(f.name + ": name must start with company_v<version>"); continue
        n = int(m.group(1))
        if n != ver: errs.append("%s: name says version %d, header says %d" % (f.name, n, ver))
        if "_future" in f.name:
            if ver <= cur: errs.append("%s: a *_future fixture must have a version above %d" % (f.name, cur))
        elif ver > cur: errs.append("%s: version %d is above CurrentVersion %d but the name is not *_future" % (f.name, ver, cur))
        if f.name == "company_v%d.ttsave" % cur and not fields: errs.append(f.name + ": has no fields")
    if not any("_future" in f.name for f in files): errs.append("no future-version fixture (company_v<N>_future.ttsave): the never-overwrite rule has no golden input")
    return errs, cur, len(files)

def self_test():
    with tempfile.TemporaryDirectory() as t:
        root = pathlib.Path(t)
        (root / pathlib.Path(SRC).parent).mkdir(parents=True)
        (root / SRC).write_text("public const int CurrentVersion = 2;")
        fx = root / FIXTURES; fx.mkdir(parents=True)
        good = serialize(1, [("company", "a")])
        (fx / "company_v1.ttsave").write_bytes(good)
        (fx / "company_v99_future.ttsave").write_bytes(serialize(99, [("company", "z")]))
        errs, _, _ = check(root)
        assert any("version 2" in e for e in errs), errs            # v2 fixture missing
        (fx / "company_v2.ttsave").write_bytes(serialize(2, [("company", "b")]))
        assert check(root)[0] == [], check(root)[0]
        # tampering is caught
        (fx / "company_v2.ttsave").write_bytes(serialize(2, [("company", "b")]).replace(b"b", b"c", 1))
        assert any("checksum" in e for e in check(root)[0])
        (fx / "company_v2.ttsave").write_bytes(serialize(2, [("company", "b")]))
        # CRLF variant of a valid file still parses but is not canonical
        (fx / "company_v1.ttsave").write_bytes(good.replace(b"\n", b"\r\n"))
        assert any("canonical" in e for e in check(root)[0])
        (fx / "company_v1.ttsave").write_bytes(good)
        # truncated, wrong name version, missing future fixture
        (fx / "company_v1.ttsave").write_bytes(good[:-5])
        assert any("does not load" in e for e in check(root)[0])
        (fx / "company_v1.ttsave").write_bytes(good)
        (fx / "company_v3.ttsave").write_bytes(serialize(2, [("company", "b")]))
        assert any("name says" in e for e in check(root)[0])
        (fx / "company_v3.ttsave").unlink()
        (fx / "company_v99_future.ttsave").unlink()
        assert any("future" in e for e in check(root)[0])
    print("check_save_fixtures self-test OK")

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--self-test", action="store_true"); ap.add_argument("--root", default=str(R))
    a = ap.parse_args()
    if a.self_test: self_test(); return 0
    errs, cur, n = check(pathlib.Path(a.root))
    for e in errs: print("FAIL " + e)
    print("save fixtures: CurrentVersion=%d, %d fixture file(s), %s" % (cur, n, "OK" if not errs else "%d problem(s)" % len(errs)))
    return 1 if errs else 0

if __name__ == "__main__": sys.exit(main())
