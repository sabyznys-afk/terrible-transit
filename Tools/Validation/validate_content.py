#!/usr/bin/env python3
"""J11 content consistency validator (stdlib only, read-only).

Checks cross-references between content sets that exist today:
  routes   Game/Assets/Routes: chunk ids unique and equal to their file name; every source chunk of a Stage route has a
           spawn table and a baked chunk, and every spawn table / baked chunk points at an existing source chunk;
           spawn `kind: stop` count equals the chunk's `stops:` count.
  cards    Game/Assets/Scripts/Passengers/Cards/*.rulecards.txt: card ids unique, every card has an archetype,
           every *_key exists in en and cs.
  loc      string-table keys referenced literally in C# (T("..."), MenuFlow.A/I/Bk(id, "key"), "caption.*" literals)
           exist in en and cs; every table in UI/Localization/Tables has exactly the keys of en.txt.
Not validated (data does not exist yet): events and VFX data sets, spawn `asset:` ids against an art catalogue.

Known issues that predate this validator are listed in Tools/Validation/content_baseline.txt; they are reported
but do not fail the run. Anything new fails. --strict fails on every issue. --self-test runs on a temporary tree.
Usage: validate_content.py [--self-test] [--strict] [--list-baseline] [root]
"""
import pathlib, re, sys, tempfile

KEY_RX = re.compile(r"^[a-z0-9_]+(\.[a-z0-9_]+)+$")
CODE_PATTERNS = [
    re.compile(r'\bT\(\s*"([a-z0-9_.]+)"\s*\)'),
    re.compile(r'\bMenuFlow\.(?:A|I|Bk)\(\s*"[^"]*"\s*,\s*"([a-z0-9_.]+)"'),
    re.compile(r'"(caption\.[a-z0-9_.]+)"'),
]
BASELINE = "Tools/Validation/content_baseline.txt"


def read(p):
    return p.read_text(encoding="utf-8-sig", errors="replace")


def scalar(text, key):
    m = re.search(r"^" + re.escape(key) + r":\s*(.+?)\s*$", text, re.M)
    return m.group(1).split("#")[0].strip() if m else None


def count_list(value):
    if value is None: return 0
    inner = value.strip().strip("[]").strip()
    return 0 if not inner else len([x for x in inner.split(",") if x.strip()])


def load_table(p):
    keys = {}
    for line in read(p).split("\n"):
        t = line.strip()
        if not t or t.startswith("#") or "=" not in line: continue
        k, _, v = line.partition("=")
        keys[k.strip()] = v.strip()
    return keys


PLACEHOLDER_RX = re.compile(r"\{\d+\}|\[\[[a-z0-9_.]+\]\]")   # {0} values and [[action]] key names


def placeholders(value):
    return sorted(PLACEHOLDER_RX.findall(value))


def check_routes(root, issues):
    routes = root / "Game/Assets/Routes"
    if not routes.exists(): issues.append("routes: Game/Assets/Routes missing"); return
    seen = {}
    for stage in sorted(p for p in routes.iterdir() if p.is_dir() and (p.name.startswith("Stage") or p.name == "Samples")):
        folders = [stage] if stage.name == "Samples" else sorted(p for p in stage.iterdir() if p.is_dir())
        for folder in folders:
            rel = folder.relative_to(root).as_posix()
            sources = {}
            for f in sorted(folder.glob("*.yaml")):
                cid = scalar(read(f), "id")
                if not cid: issues.append(f"routes: {rel}/{f.name} has no id"); continue
                if stage.name != "Samples" and not re.match(r"^\d+_" + re.escape(cid) + r"\.yaml$", f.name):
                    issues.append(f"routes: {rel}/{f.name} id {cid} does not match its file name")
                if cid in seen: issues.append(f"routes: duplicate chunk id {cid} in {rel} and {seen[cid]}")
                seen[cid] = rel; sources[cid] = f
            spawns = {}
            for f in sorted(folder.glob("*.spawns.yml")):
                cid = scalar(read(f), "chunk")
                if not cid: issues.append(f"routes: {rel}/{f.name} has no chunk"); continue
                spawns[cid] = f
                if cid not in sources: issues.append(f"routes: orphan spawn table {rel}/{f.name} -> missing chunk {cid}")
            baked_dir = folder / "baked"
            baked = {}
            for f in sorted(baked_dir.glob("*.chunk.yaml")) if baked_dir.exists() else []:
                cid = scalar(read(f), "id") or f.name.split(".")[0]
                baked[cid] = f
                if cid not in sources: issues.append(f"routes: orphan baked chunk {rel}/baked/{f.name} -> missing source {cid}")
            for cid, f in sources.items():
                if cid not in baked: issues.append(f"routes: chunk {cid} ({rel}) has no baked chunk")
                if stage.name == "Samples": continue
                if cid not in spawns: issues.append(f"routes: chunk {cid} ({rel}) has no spawn table"); continue
                stops = count_list(scalar(read(f), "stops"))
                stop_spawns = len(re.findall(r"kind:\s*stop\b", read(spawns[cid])))
                if stops != stop_spawns: issues.append(f"routes: chunk {cid} ({rel}) has {stops} stops but its spawn table places {stop_spawns}")


def check_cards(root, tables, issues):
    cards_dir = root / "Game/Assets/Scripts/Passengers/Cards"
    files = sorted(cards_dir.glob("*.rulecards.txt")) if cards_dir.exists() else []
    if not files: issues.append("cards: no *.rulecards.txt found"); return
    ids = set()
    for f in files:
        card = None; has_arch = False
        def close():
            if card and not has_arch: issues.append(f"cards: card {card} has no archetype")
        for line in read(f).split("\n"):
            t = line.split("#")[0].strip()
            if ":" not in t: continue
            k, _, v = t.partition(":"); k = k.strip(); v = v.strip()
            if k == "card":
                close(); card = v; has_arch = False
                if v in ids: issues.append(f"cards: duplicate card id {v}")
                ids.add(v)
            elif k == "archetype": has_arch = bool(v)
            elif k.endswith("_key"):
                for lang in ("en", "cs"):
                    if lang in tables and v not in tables[lang]: issues.append(f"loc: card {card} {k} {v} missing in {lang}")
        close()


def code_keys(root):
    found = {}
    for f in sorted((root / "Game/Assets").rglob("*.cs")):
        posix = f.as_posix()
        if "/Tests/" in posix or "/Editor/" in posix: continue
        for n, line in enumerate(read(f).splitlines(), 1):
            code = line.split("//")[0]
            for rx in CODE_PATTERNS:
                for m in rx.finditer(code):
                    k = m.group(1)
                    if KEY_RX.match(k): found.setdefault(k, f"{f.relative_to(root).as_posix()}:{n}")
    return found


def check_loc(root, tables, issues):
    for lang in ("en", "cs"):
        if lang not in tables: issues.append(f"loc: table {lang}.txt missing")
    en = tables.get("en", {})
    for k, where in sorted(code_keys(root).items()):
        for lang in ("en", "cs"):
            if lang in tables and k not in tables[lang]: issues.append(f"loc: key {k} used at {where} missing in {lang}")
    for lang, t in sorted(tables.items()):
        if lang == "en": continue
        for k in en:
            if k not in t: issues.append(f"loc: {lang} lacks key {k}")
        for k in t:
            if k not in en: issues.append(f"loc: {lang} has extra key {k} not in en")
            elif placeholders(t[k]) != placeholders(en[k]): issues.append(f"loc: {lang} placeholder mismatch in {k}")


def scan(root):
    issues = []
    tdir = root / "Game/Assets/UI/Localization/Tables"
    tables = {p.stem: load_table(p) for p in sorted(tdir.glob("*.txt"))} if tdir.exists() else {}
    check_routes(root, issues)
    check_cards(root, tables, issues)
    check_loc(root, tables, issues)
    return issues


def load_baseline(root):
    p = root / BASELINE
    if not p.exists(): return set()
    return {l.strip() for l in read(p).split("\n") if l.strip() and not l.strip().startswith("#")}


def self_test():
    with tempfile.TemporaryDirectory() as t:
        root = pathlib.Path(t)
        def w(rel, text):
            p = root / rel; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(text, encoding="utf-8")
        r = "Game/Assets/Routes/Stage1/RouteX/"
        w(r + "00_sx_c00.yaml", "id: sx_c00\nstops: [0.5]\n")
        w(r + "00_sx_c00.spawns.yml", "chunk: sx_c00\nspawns:\n  - {kind: stop, t: 0.5}\n")
        w(r + "baked/sx_c00.chunk.yaml", "id: sx_c00\n")
        w(r + "01_sx_c01.yaml", "id: sx_c01\nstops: [0.2, 0.7]\n")                         # 1 stop placed, no baked
        w(r + "01_sx_c01.spawns.yml", "chunk: sx_c01\nspawns:\n  - {kind: stop, t: 0.2}\n")
        w(r + "02_sx_c09.spawns.yml", "chunk: sx_c09\n")                                    # orphan spawn table
        w(r + "03_wrong.yaml", "id: sx_c00\n")                                              # duplicate + name mismatch
        w("Game/Assets/Scripts/Passengers/Cards/a.rulecards.txt", "card: a\narchetype: a\nwant_key: card.a.want\ncard: a\nwant_key: card.b.want\n")
        w("Game/Assets/UI/Localization/Tables/en.txt", "# en\ncard.a.want = A\nmenu.play = Play\ncaption.x = [x]\nmenu.key = [[hud.help]]: {0}\n")
        w("Game/Assets/UI/Localization/Tables/cs.txt", "card.a.want = A\nmenu.play = Hrat\nmenu.key = H: {0}\n")
        w("Game/Assets/Scripts/UI/X.cs", 'class X { void F() { a = T("menu.play"); b = T("menu.nope"); c = MenuFlow.A("id", "menu.gone", null); d = "caption.x"; e = T("hud.role." + r); } }\n')
        w("Game/Assets/Scripts/UI/Tests/Y.cs", 'class Y { void F() { a = T("test.only"); } }\n')
        got = "\n".join(scan(root))
        expect = [
            "routes: chunk sx_c01 (Game/Assets/Routes/Stage1/RouteX) has no baked chunk",
            "routes: chunk sx_c01 (Game/Assets/Routes/Stage1/RouteX) has 2 stops but its spawn table places 1",
            "routes: orphan spawn table Game/Assets/Routes/Stage1/RouteX/02_sx_c09.spawns.yml -> missing chunk sx_c09",
            "routes: Game/Assets/Routes/Stage1/RouteX/03_wrong.yaml id sx_c00 does not match its file name",
            "routes: duplicate chunk id sx_c00",
            "cards: duplicate card id a", "cards: card a has no archetype", "loc: card a want_key card.b.want missing in en",
            "loc: key menu.nope used at", "loc: key menu.gone used at", "loc: key caption.x used at Game/Assets/Scripts/UI/X.cs:1 missing in cs",
            "loc: cs lacks key caption.x", "loc: cs placeholder mismatch in menu.key",
        ]
        for e in expect: assert e in got, "self-test expected: " + e + "\n--- got:\n" + got
        for bad in ("test.only", "hud.role", "menu.play used", "sx_c00 (Game/Assets/Routes/Stage1/RouteX) has no"):
            assert bad not in got, "self-test false positive: " + bad + "\n--- got:\n" + got
        assert "loc: key caption.x used at Game/Assets/Scripts/UI/X.cs:1 missing in en" not in got
    return True


def main(argv):
    if "--self-test" in argv: self_test(); print("validate_content self-test ok (routes, cards, loc: 13 planted issues found, no false positives)"); return 0
    args = [a for a in argv if not a.startswith("--")]
    root = pathlib.Path(args[0]) if args else pathlib.Path(__file__).resolve().parents[2]
    issues = scan(root)
    if "--list-baseline" in argv:
        for i in issues: print(i)
        return 0
    baseline = set() if "--strict" in argv else load_baseline(root)
    new = [i for i in issues if i not in baseline]
    known = [i for i in issues if i in baseline]
    for i in new: print("NEW   " + i)
    for i in known: print("KNOWN " + i)
    fixed = sorted(baseline - set(issues))
    if fixed: print(f"note: {len(fixed)} baseline entries no longer occur; remove them from {BASELINE}")
    print(f"validate_content: {'FAIL' if new else 'ok'} ({len(new)} new, {len(known)} known baseline issues)")
    return 1 if new else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
