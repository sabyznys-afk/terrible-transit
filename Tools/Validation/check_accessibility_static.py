#!/usr/bin/env python3
"""F05 static accessibility checks (stdlib only, read-only). Usage: check_accessibility_static.py [--self-test] [root]

1. A16 (partial): no C# code outside Tests/Editor drives a periodic on/off or sine-of-time flash of a light, colour or UI element
   (patterns: Sin/PingPong/Repeat of Time.* assigned to intensity/color/alpha/enabled, `enabled = !enabled`, words flash/strobe).
   A clean scan is NOT proof of no flashing: shaders, particle systems, animation clips and scene assets are not scanned.
2. A08/A12: every `caption.*` key, every `controls.action.*` key and the accessibility settings keys of en.txt exist in all 8 tables
   with the same {n} and [[token]] placeholders.
Exit 0 = pass, 1 = fail.
"""
import pathlib, re, sys, tempfile

LANGS = ["en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru"]
FLASH = [re.compile(r"\b(flash|strobe)\w*\s*[=(]", re.I),
         re.compile(r"(intensity|\.color|alpha|\.enabled)\s*=[^;\n]*(Mathf\.Sin|Mathf\.PingPong|Mathf\.Repeat|Math\.Sin)\s*\([^;\n]*Time\."),
         re.compile(r"(\w+)\.enabled\s*=\s*!\s*\1\.enabled")]
KEYS = re.compile(r"^(caption\.|controls\.action\.|controls\.reset|controls\.press_key|controls\.conflict|controls\.reserved|menu\.settings\.(captions|text_size|steady_camera|camera_|swap_sticks|invert_look|accessibility))")


def table(root, lang):
    d = {}
    for ln in (root / "Game/Assets/UI/Localization/Tables" / (lang + ".txt")).read_text(encoding="utf-8-sig").splitlines():
        if ln and not ln.startswith("#") and "=" in ln:
            k, v = ln.split("=", 1); d[k.strip()] = v.strip()
    return d


def shape(v): return sorted(re.findall(r"\{\d+\}|\[\[[^\]]*\]\]", v))


def flash_scan(root):
    hits = []
    for p in (root / "Game/Assets/Scripts").rglob("*.cs"):
        s = p.as_posix()
        if "/Tests/" in s or "/Editor/" in s: continue
        for n, line in enumerate(p.read_text(encoding="utf-8-sig", errors="replace").splitlines(), 1):
            code = line.split("//")[0]
            if any(r.search(code) for r in FLASH): hits.append("%s:%d: %s" % (p.relative_to(root).as_posix(), n, line.strip()))
    return hits


def table_check(root):
    en = table(root, "en"); bad = []; n = 0
    for lang in LANGS[1:]:
        t = table(root, lang)
        for k, v in en.items():
            if not KEYS.match(k): continue
            n += 1
            if not t.get(k, "").strip(): bad.append("%s missing %s" % (lang, k))
            elif shape(t[k]) != shape(v): bad.append("%s %s: placeholders differ" % (lang, k))
    return n, bad


def run(root):
    ok = True
    hits = flash_scan(root)
    print("flash-scan: %d suspicious sites" % len(hits)); [print("  FLASH? " + h) for h in hits]; ok &= not hits
    n, bad = table_check(root)
    print("tables: %d key/language pairs checked, %d problems" % (n, len(bad))); [print("  " + b) for b in bad]
    ok &= not bad and n > 400
    return ok


def self_test():
    with tempfile.TemporaryDirectory() as d:
        root = pathlib.Path(d)
        (root / "Game/Assets/Scripts").mkdir(parents=True); (root / "Game/Assets/UI/Localization/Tables").mkdir(parents=True)
        (root / "Game/Assets/Scripts/A.cs").write_text("void U(){ light.intensity = Mathf.Sin(Time.time * 30f); }")
        assert len(flash_scan(root)) == 1
        (root / "Game/Assets/Scripts/A.cs").write_text("void U(){ x.enabled = 1; } // flash(")
        assert flash_scan(root) == []
        for l in LANGS: (root / "Game/Assets/UI/Localization/Tables" / (l + ".txt")).write_text("caption.a = [x {0}]\n" if l != "fr" else "caption.a = [x]\n")
        n, bad = table_check(root); assert n == 7 and len(bad) == 1, (n, bad)
    print("self-test ok")


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("--")]
    if "--self-test" in sys.argv: self_test(); sys.exit(0)
    root = pathlib.Path(a[0]) if a else pathlib.Path(__file__).resolve().parents[2]
    sys.exit(0 if run(root) else 1)
