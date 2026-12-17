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
  events   EventCatalog ids unique and equal to Count; evt.<id>.name/.tell in en and cs; no orphan evt.* loc keys;
           event_strings.en-cs.txt covers every event in en and cs; rule cards / spawn tables naming an event name a real one.
  garage   `new ShopItem("id", ...)` outside tests needs loc key economy.item.<id> in en and cs.
  achievements  activates when `new AchievementDefinition("id", ...)` exists outside tests: ach.<id>.name/.desc in en and cs, no orphan ach.* keys.
  vfx/sound     activate when a *.vfxids.txt / *.soundids.txt id list exists (PROVISIONAL convention: one id per line): EventCatalog vfx ids
           present and no orphan vfx.evt.* ids; "sfx.*" literals in code present, no unused sound ids.
Not validated (data does not exist yet): VFX / sound / achievement data sets (their checks are armed above), spawn `asset:` ids.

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


# ---- J11 part 2: events, shop/cosmetic ids, achievements, vfx/sound id catalogues (each activates when its data exists)
EVENT_ADD_RX = re.compile(r'\bAdd\(\s*l\s*,\s*"([a-z0-9_]+)"')
SHOP_RX = re.compile(r'new\s+ShopItem\(\s*"([a-z0-9_.]+)"')
ACH_RX = re.compile(r'new\s+AchievementDefinition\(\s*"([a-z0-9_.]+)"')
# PROVISIONAL id-list convention for catalogues that have no data format yet: one id per line (first token), '#' comments.
ID_LISTS = {"vfx": "*.vfxids.txt", "sound": "*.soundids.txt"}


def non_test_cs(root):
    for f in sorted((root / "Game/Assets").rglob("*.cs")):
        posix = f.as_posix()
        if "/Tests/" in posix or "/Editor/" in posix: continue
        yield f, "\n".join(l.split("//")[0] for l in read(f).split("\n"))


def event_ids(root):
    p = root / "Game/Assets/Scripts/Events/EventCatalog.cs"
    if not p.exists(): return None, None
    text = read(p); ids = EVENT_ADD_RX.findall(text)
    m = re.search(r"const\s+int\s+Count\s*=\s*(\d+)", text)
    return ids, int(m.group(1)) if m else None


def check_events(root, tables, issues):
    ids, count = event_ids(root)
    if ids is None: return
    idset = set(ids)
    for i in sorted({x for x in ids if ids.count(x) > 1}): issues.append(f"events: duplicate event id {i}")
    total = len(ids); ids = list(dict.fromkeys(ids))
    if count is not None and count != total: issues.append(f"events: EventCatalog.Count is {count} but {total} events are added")
    for lang in ("en", "cs"):
        t = tables.get(lang)
        if t is None: continue
        for i in ids:
            for part in ("name", "tell"):
                if f"evt.{i}.{part}" not in t: issues.append(f"events: evt.{i}.{part} missing in {lang} table")
    for lang, t in sorted(tables.items()):
        for k in t:
            m = re.match(r"evt\.([a-z0-9_]+)\.(name|tell)$", k)
            if m and m.group(1) not in ("hud", "result") and m.group(1) not in idset: issues.append(f"events: orphan loc key {k} in {lang} table (no such event)")
    proposal = root / "Game/Assets/Scripts/Events/event_strings.en-cs.txt"
    if proposal.exists():
        block = None; seen = {"en": set(), "cs": set()}
        for line in read(proposal).split("\n"):
            m = re.match(r"#\s*-+\s*(en|cs)\b", line)
            if m: block = m.group(1); continue
            m = re.match(r"evt\.([a-z0-9_]+)\.(name|tell)\s*=", line)
            if m and block:
                seen[block].add(m.group(1))
                if m.group(1) not in idset: issues.append(f"events: event_strings.en-cs.txt ({block}) lists unknown event {m.group(1)}")
        for lang, got in seen.items():
            for i in ids:
                if i not in got: issues.append(f"events: event_strings.en-cs.txt has no {lang} text for event {i}")
    # rule cards and spawn tables that name an event must name a real one (no such references exist today)
    refs = []
    for f in sorted((root / "Game/Assets/Scripts/Passengers/Cards").glob("*.rulecards.txt")) if (root / "Game/Assets/Scripts/Passengers/Cards").exists() else []:
        for line in read(f).split("\n"):
            m = re.match(r"\s*(?:event|events|event_id)\s*:\s*(.+?)\s*(?:#.*)?$", line)
            if m: refs += [(f.name, x.strip()) for x in m.group(1).strip("[]").split(",") if x.strip()]
    for f in sorted((root / "Game/Assets/Routes").rglob("*.spawns.yml")) if (root / "Game/Assets/Routes").exists() else []:
        for m in re.finditer(r"\bevent(?:_id)?:\s*([a-z0-9_]+)", read(f)): refs.append((f.name, m.group(1)))
    for src, ref in refs:
        if ref not in idset: issues.append(f"events: {src} references unknown event {ref}")
    # vfx ids the catalogue implies must exist in a vfx id list once one exists
    vfx = id_list(root, "vfx")
    if vfx is not None:
        want = {f"vfx.evt.{i}.{k}" for i in ids for k in ("tell", "active", "end")}
        for v in sorted(want - vfx): issues.append(f"vfx: id {v} (from EventCatalog) missing in the vfx id list")
        for v in sorted(x for x in vfx - want if x.startswith("vfx.evt.")): issues.append(f"vfx: orphan id {v} (no such event or phase)")


def id_list(root, kind):
    files = sorted((root / "Game/Assets").rglob(ID_LISTS[kind]))
    if not files: return None
    out = set()
    for f in files:
        for line in read(f).split("\n"):
            t = line.split("#")[0].strip()
            if t: out.add(t.split()[0])
    return out


def check_garage(root, tables, issues):
    for f, text in non_test_cs(root):
        for i in SHOP_RX.findall(text):
            for lang in ("en", "cs"):
                if lang in tables and "economy.item." + i not in tables[lang]:
                    issues.append(f"garage: shop item {i} ({f.relative_to(root).as_posix()}) has no loc key economy.item.{i} in {lang}")


def check_achievements(root, tables, issues):
    ids = []
    for f, text in non_test_cs(root): ids += ACH_RX.findall(text)
    for i in sorted({x for x in ids if ids.count(x) > 1}): issues.append(f"achievements: duplicate achievement id {i}")
    if not ids: return                                                  # activates when definitions exist
    idset = set(ids)
    for lang in ("en", "cs"):
        if lang not in tables: continue
        for i in ids:
            for part in ("name", "desc"):
                if f"ach.{i}.{part}" not in tables[lang]: issues.append(f"achievements: ach.{i}.{part} missing in {lang} table")
    for lang, t in sorted(tables.items()):
        for k in t:
            m = re.match(r"ach\.(.+)\.(name|desc)$", k)
            if m and m.group(1) not in idset: issues.append(f"achievements: orphan loc key {k} in {lang} table (no such achievement)")


def check_sounds(root, issues):
    sounds = id_list(root, "sound")
    if sounds is None: return                                           # activates when a *.soundids.txt exists
    used = {}
    for f, text in non_test_cs(root):
        for m in re.finditer(r'"(sfx\.[a-z0-9_.]+)"', text): used.setdefault(m.group(1), f.relative_to(root).as_posix())
    for k, where in sorted(used.items()):
        if k not in sounds: issues.append(f"sound: id {k} used in {where} missing in the sound id list")
    for k in sorted(sounds - set(used)): issues.append(f"sound: orphan id {k} (in the sound id list, used nowhere in code)")


def scan(root):
    issues = []
    tdir = root / "Game/Assets/UI/Localization/Tables"
    tables = {p.stem: load_table(p) for p in sorted(tdir.glob("*.txt"))} if tdir.exists() else {}
    check_routes(root, issues)
    check_cards(root, tables, issues)
    check_loc(root, tables, issues)
    check_events(root, tables, issues)
    check_garage(root, tables, issues)
    check_achievements(root, tables, issues)
    check_sounds(root, issues)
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
        # events / garage / achievements / id lists
        w("Game/Assets/Scripts/Events/EventCatalog.cs", 'class E { public const int Count = 4; void A(){ Add(l, "fog", G); Add(l, "ice", G); Add(l, "ice", G); } }\n')
        w("Game/Assets/Scripts/Events/event_strings.en-cs.txt", "# ---- en\nevt.fog.name = F\nevt.ghost.tell = G\n# ---- cs\nevt.fog.name = F\n")
        w("Game/Assets/Scripts/Passengers/Cards/b.rulecards.txt", "card: b\narchetype: a\nevent: nope\n")
        w("Game/Assets/Scripts/Meta/G.cs", 'class G { void F() { x = new ShopItem("cosmetic.hat", c, 3, 0, 1); } }\n')
        w("Game/Assets/Scripts/Achievements/Cat.cs", 'class C { void F() { a = new AchievementDefinition("first_run", g, c); b = new AchievementDefinition("lost", g, c); } }\n')
        w("Game/Assets/Audio/x.vfxids.txt", "vfx.evt.fog.tell\nvfx.evt.zzz.tell  # orphan\n")
        w("Game/Assets/Audio/x.soundids.txt", "sfx.honk\nsfx.unused\n")
        w("Game/Assets/Scripts/Game/Snd.cs", 'class S { void F() { Play("sfx.honk"); Play("sfx.missing"); } }\n')
        en = root / "Game/Assets/UI/Localization/Tables/en.txt"
        en.write_text(en.read_text(encoding="utf-8") + "evt.fog.name = F\nevt.fog.tell = T\nevt.stale.name = S\nach.first_run.name = A\nach.first_run.desc = A\nach.gone.name = G\n", encoding="utf-8")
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
        expect += [
            "events: duplicate event id ice", "events: EventCatalog.Count is 4 but 3 events", "events: evt.ice.name missing in en table", "events: evt.fog.name missing in cs table",
            "events: orphan loc key evt.stale.name in en table", "events: event_strings.en-cs.txt (en) lists unknown event ghost",
            "events: event_strings.en-cs.txt has no cs text for event ice", "events: b.rulecards.txt references unknown event nope",
            "garage: shop item cosmetic.hat (Game/Assets/Scripts/Meta/G.cs) has no loc key economy.item.cosmetic.hat in en",
            "achievements: ach.lost.name missing in en table", "achievements: ach.lost.desc missing in cs table", "achievements: orphan loc key ach.gone.name in en table",
            "vfx: id vfx.evt.fog.active (from EventCatalog) missing", "vfx: orphan id vfx.evt.zzz.tell", "sound: id sfx.missing used in Game/Assets/Scripts/Game/Snd.cs missing", "sound: orphan id sfx.unused",
        ]
        for e in expect: assert e in got, "self-test expected: " + e + "\n--- got:\n" + got
        for bad in ("test.only", "hud.role", "menu.play used", "ach.first_run.name missing in en", "ach.first_run.desc missing in en", "evt.fog.name missing in en", "evt.fog.tell missing in en", "sfx.honk missing", "orphan id sfx.honk", "evt.hud", "vfx.evt.fog.tell (from", "sx_c00 (Game/Assets/Routes/Stage1/RouteX) has no"):
            assert bad not in got, "self-test false positive: " + bad + "\n--- got:\n" + got
        assert "loc: key caption.x used at Game/Assets/Scripts/UI/X.cs:1 missing in en" not in got
    return True


def main(argv):
    if "--self-test" in argv: self_test(); print("validate_content self-test ok (routes, cards, loc, events, garage, achievements, vfx/sound id lists: 29 planted issues found, no false positives)"); return 0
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
