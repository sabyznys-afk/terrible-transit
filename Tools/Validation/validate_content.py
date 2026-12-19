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
  achievements  `new AchievementDefinition("id", ...)` outside tests and the A("id", ...) rows of AchievementCatalog.cs (count = ExpectedCount):
           ach.<id>.name/.desc in en and cs, no orphan ach.* keys.
  vfx      *.vfxids.txt lists (required once Documentation/VFX_CATALOGUE.json exists, as events.vfxids.txt): every EventCatalog tell/active/end id is
           listed, no orphan vfx.evt.* ids, every mapped effect is in the catalogue, the list equals EventEffects.cs, and every catalogue effect that
           is not an event tell is either shown by that table or listed as `<effect id> unused <reason>`.
  sound    *.soundids.txt lists (required once Documentation/AUDIO_ACTION_CATALOGUE.json exists): list = catalogue ids, every literal sound id in code
           is listed, every id is played by code (Tools/Audio/check_emitters.py) unless marked `no_emitter <reason>`; `dormant <reason>` marks code the
           game cannot reach. The marks must equal check_emitters' exception tables. Every event has tell/active sounds, every rule card archetype a bark.
           Without the action catalogue: "sfx.*" literals listed, no unused ids.
Not validated: that an effect or sound is seen, heard or approved; spawn `asset:` ids.

Known issues that predate this validator are listed in Tools/Validation/content_baseline.txt; they are reported
but do not fail the run. Anything new fails. --strict fails on every issue. --self-test runs on a temporary tree.
Usage: validate_content.py [--self-test] [--strict] [--list-baseline] [root]
"""
import json, pathlib, re, sys, tempfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "Audio"))
import check_emitters  # noqa: E402  (the one definition of "code plays this id")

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
ACH_ROW_RX = re.compile(r'\bA\(\s*"([a-z0-9_]+)"\s*,')
ACH_CATALOG = "Game/Assets/Scripts/Achievements/AchievementCatalog.cs"
VFX_CATALOGUE = "Documentation/VFX_CATALOGUE.json"
AUDIO_CATALOGUE = "Documentation/AUDIO_ACTION_CATALOGUE.json"
EFFECTS = "Game/Assets/Scripts/Events/EventEffects.cs"
MOMENTS = "Game/Assets/Scripts/Game/VfxMoments.cs"
MARKS = ("no_emitter", "dormant")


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


def id_rows(root, kind):
    """[(file name, [tokens])] of every non-comment line of the id lists of this kind, or None when there is no list."""
    files = sorted((root / "Game/Assets").rglob(ID_LISTS[kind]))
    if not files: return None
    out = []
    for f in files:
        for line in read(f).split("\n"):
            t = line.split("#")[0].split()
            if t: out.append((f.name, t))
    return out


def id_list(root, kind):
    rows = id_rows(root, kind)
    return None if rows is None else {t[0] for _, t in rows}


def effect_table(root):
    """EventEffects.cs as ({event id: (active, end)}, the two effects of a failed event)."""
    p = root / EFFECTS
    if not p.exists(): return {}, []
    text = "\n".join(l.split("//")[0] for l in read(p).split("\n"))
    consts = dict(re.findall(r'\b(\w+)\s*=\s*"(vfx\.[a-z0-9_.]*)"', text))
    def value(prefix, tail): return consts.get(prefix, prefix + "?") + tail
    term = r'(\w+)\s*\+\s*"([a-z0-9_]+)"'
    table = {m[0]: (value(m[1], m[2]), value(m[3], m[4]))
             for m in re.findall(r'\{\s*"([a-z0-9_]+)",\s*new\[\]\s*\{\s*' + term + r'\s*,\s*' + term, text)}
    failed = [value(a, b) for a, b in re.findall(r'\bFailed\w*\s*=\s*' + term, text)]
    return table, failed


def moment_effects(root):
    """The effect ids VfxMoments.cs builds (family constant + tail)."""
    p = root / MOMENTS
    if not p.exists(): return set()
    text = "\n".join(l.split("//")[0] for l in read(p).split("\n"))
    consts = dict(re.findall(r'\b(\w+)\s*=\s*"(vfx\.[a-z0-9_.]*\.)"', text))
    return {consts[a] + b for a, b in re.findall(r'=\s*(\w+)\s*\+\s*"([a-z0-9_]+)"', text) if a in consts}


def check_vfx(root, issues):
    p = root / VFX_CATALOGUE
    if not p.exists(): return
    rows = id_rows(root, "vfx")
    if rows is None: issues.append("vfx: no *.vfxids.txt id list, so event VFX ids cannot be checked"); return
    effects = {e["id"]: e.get("category") for e in json.loads(read(p)).get("effects", [])}
    mapping, unused = {}, set()
    for name, t in rows:
        if len(t) > 1 and t[1] == "unused":
            if len(t) < 3: issues.append(f"vfx: {name} marks {t[0]} unused without a reason")
            if t[0] in unused: issues.append(f"vfx: {name} lists {t[0]} twice")
            unused.add(t[0]); continue
        if t[0] in mapping: issues.append(f"vfx: {name} lists {t[0]} twice")
        mapping[t[0]] = t[1] if len(t) > 1 else t[0]
    for key, target in sorted(mapping.items()):
        if target not in effects: issues.append(f"vfx: {key} maps to {target}, which is not in the VFX catalogue")
        elif key.endswith(".tell") and target != key: issues.append(f"vfx: tell id {key} must be its own effect, not {target}")
    table, failed = effect_table(root)
    ids, _ = event_ids(root)
    if (root / EFFECTS).exists():
        for i in dict.fromkeys(ids or []):
            code = table.get(i)
            listed = (mapping.get(f"vfx.evt.{i}.active"), mapping.get(f"vfx.evt.{i}.end"))
            if code is None: issues.append(f"vfx: EventEffects.cs has no effects for event {i}")
            elif code != listed: issues.append(f"vfx: event {i} active/end effects differ between EventEffects.cs {code} and the id list {listed}")
        for i in sorted(set(table) - set(ids or [])): issues.append(f"vfx: EventEffects.cs lists unknown event {i}")
        for e in failed:
            if e not in effects: issues.append(f"vfx: EventEffects.cs failed-event effect {e} is not in the VFX catalogue")
    listed = {t for k, t in mapping.items() if k.startswith("vfx.moment.")}
    for e in sorted(listed ^ moment_effects(root)): issues.append(f"vfx: moment effect {e} is in only one of VfxMoments.cs and the vfx id list")
    used = set(mapping.values()) | set(failed) | {e for pair in table.values() for e in pair}
    for e, category in sorted(effects.items()):
        if category != "event_tell" and e not in used and e not in unused: issues.append(f"vfx: orphan effect {e} (nothing shows it and it is not listed as unused)")
    for e in sorted(unused):
        if e not in effects: issues.append(f"vfx: unused list names {e}, which is not in the VFX catalogue")
        elif e in used: issues.append(f"vfx: {e} is listed as unused but the event table shows it")


def check_garage(root, tables, issues):
    for f, text in non_test_cs(root):
        for i in SHOP_RX.findall(text):
            for lang in ("en", "cs"):
                if lang in tables and "economy.item." + i not in tables[lang]:
                    issues.append(f"garage: shop item {i} ({f.relative_to(root).as_posix()}) has no loc key economy.item.{i} in {lang}")


def check_achievements(root, tables, issues):
    ids = []
    for f, text in non_test_cs(root):
        ids += ACH_RX.findall(text)
        if f.relative_to(root).as_posix() == ACH_CATALOG:
            rows = ACH_ROW_RX.findall(text); ids += rows
            m = re.search(r"const\s+int\s+ExpectedCount\s*=\s*(\d+)", text)
            if m and int(m.group(1)) != len(rows): issues.append(f"achievements: ExpectedCount is {m.group(1)} but {len(rows)} rows were read from AchievementCatalog.cs")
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
    cat_path = root / AUDIO_CATALOGUE
    rows = id_rows(root, "sound")
    if rows is None:
        if cat_path.exists(): issues.append("sound: no *.soundids.txt id list, so sound ids cannot be checked")
        return
    sounds = {t[0] for _, t in rows}
    used = {}
    literal = r'"((?:sfx|loop|bark)\.[a-z0-9_.]*[a-z0-9])"' if cat_path.exists() else r'"(sfx\.[a-z0-9_.]+)"'   # a trailing . or _ is a prefix, not an id
    for f, text in non_test_cs(root):
        for m in re.finditer(literal, text): used.setdefault(m.group(1), f.relative_to(root).as_posix())
    for k, where in sorted(used.items()):
        if k not in sounds: issues.append(f"sound: id {k} used in {where} missing in the sound id list")
    if not cat_path.exists():
        for k in sorted(sounds - set(used)): issues.append(f"sound: orphan id {k} (in the sound id list, used nowhere in code)")
        return
    catalogue = {a["id"] for a in json.loads(read(cat_path))["actions"]}
    for k in sorted(catalogue - sounds): issues.append(f"sound: catalogue id {k} missing in the sound id list")
    for k in sorted(sounds - catalogue): issues.append(f"sound: orphan id {k} (in the sound id list, not in the audio action catalogue)")
    code = check_emitters.code_of(root)
    marked = {mark: set() for mark in MARKS}
    seen = set()
    for name, t in rows:
        k = t[0]
        if k in seen: issues.append(f"sound: {name} lists {k} twice")
        seen.add(k)
        mark = t[1] if len(t) > 1 else None
        if mark is not None:
            if mark not in MARKS or len(t) < 3: issues.append(f"sound: {name} line for {k} must be `id`, `id no_emitter <reason>` or `id dormant <reason>`"); continue
            marked[mark].add(k)
        if k not in catalogue: continue
        plays = check_emitters.played(k, code)
        if mark == "no_emitter" and plays: issues.append(f"sound: {k} is marked no_emitter but code plays it")
        elif mark != "no_emitter" and not plays: issues.append(f"sound: no code plays {k} and it is not marked no_emitter")
    for mark, table in (("no_emitter", check_emitters.NO_EMITTER), ("dormant", check_emitters.DORMANT)):
        for k in sorted(marked[mark] ^ (set(table) & catalogue)):
            issues.append(f"sound: {k} is marked {mark} in only one of the sound id list and Tools/Audio/check_emitters.py")
    ids, _ = event_ids(root)
    if ids is None: return
    for i in dict.fromkeys(ids):
        for phase in ("tell", "active"):
            if f"sfx.evt.{i}.{phase}" not in sounds: issues.append(f"sound: event {i} has no sfx.evt.{i}.{phase} id")
    for k in sorted(sounds):
        m = re.match(r"sfx\.evt\.([a-z0-9_]+)\.(tell|active)$", k)
        if m and m.group(1) not in ids: issues.append(f"sound: orphan id {k} (no such event)")
    archetypes = set()
    cards = root / "Game/Assets/Scripts/Passengers/Cards"
    for f in sorted(cards.glob("*.rulecards.txt")) if cards.exists() else []:
        archetypes |= set(re.findall(r"(?m)^\s*archetype:\s*([a-z0-9_]+)", read(f)))
    barks = {k[5:] for k in sounds if k.startswith("bark.")}
    for x in sorted(archetypes - barks): issues.append(f"sound: archetype {x} has no bark.{x} id")
    for x in sorted(barks - archetypes): issues.append(f"sound: orphan id bark.{x} (no rule card has that archetype)")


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
    check_vfx(root, issues)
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


def self_test_lists():
    """Planted issues for the checks that need the VFX / audio action catalogues; a clean copy of the same tree must pass them."""
    def build(t, broken):
        root = pathlib.Path(t)
        def w(rel, text):
            p = root / rel; p.parent.mkdir(parents=True, exist_ok=True); p.write_text(text, encoding="utf-8")
        w("Game/Assets/Scripts/Events/EventCatalog.cs", 'class E { public const int Count = 1; void A(){ Add(l, "fog", G); } }\n')
        w(EFFECTS, 'class F { const string Comic = "vfx.comic."; public const string FailedEffect = Comic + "sad"; T = { { "fog", new[] { Comic + "a", Comic + "b" } } }; }\n')
        effects = [("vfx.evt.fog.tell", "event_tell")] + [("vfx.comic." + n, "comic") for n in ("a", "b", "sad", "spare")]
        if broken: effects.append(("vfx.comic.lonely", "comic"))
        w(VFX_CATALOGUE, json.dumps({"effects": [{"id": i, "category": c} for i, c in effects]}))
        w("Game/Assets/V/events.vfxids.txt", "vfx.evt.fog.tell vfx.evt.fog.tell\nvfx.evt.fog.active vfx.comic.%s\nvfx.evt.fog.end vfx.comic.b\n" % ("nothing" if broken else "a"))
        w("Game/Assets/V/unused.vfxids.txt", "vfx.comic.spare unused nothing shows it yet\n" + ("vfx.comic.a unused stale\n" if broken else ""))
        w(MOMENTS, 'class M { const string Comic = "vfx.comic."; public const string Hit = Comic + "b"; }\n')
        w("Game/Assets/V/moments.vfxids.txt", "vfx.moment.b vfx.comic.b\n" + ("vfx.moment.sad vfx.comic.sad\n" if broken else ""))
        actions = ["sfx.evt.fog.tell", "sfx.evt.fog.active", "bark.zed", "sfx.x.silent"] + (["sfx.x.unlisted"] if broken else [])
        w(AUDIO_CATALOGUE, json.dumps({"actions": [{"id": i} for i in actions]}))
        w("Game/Assets/Scripts/Passengers/Cards/a.rulecards.txt", "card: z\narchetype: zed\n" + ("card: y\narchetype: yan\n" if broken else ""))
        w("Game/Assets/Scripts/Game/S.cs", 'class S { void F() { Play("sfx.evt.fog.tell"); Play("sfx.evt.fog.active"); Play("bark.zed"); Play("sfx.x."); %s } }\n'
          % ('Play("sfx.x.silent");' if broken else ""))
        w("Game/Assets/V/a.soundids.txt", "sfx.evt.fog.tell\nsfx.evt.fog.active\nbark.zed\nsfx.x.silent no_emitter the action does not exist\n" + ("sfx.x.ghost\n" if broken else ""))
        w(ACH_CATALOG, 'class C { public const int ExpectedCount = %d; x = { A("one", S), }; }\n' % (2 if broken else 1))
        out = []
        saved = dict(check_emitters.NO_EMITTER), dict(check_emitters.DORMANT)
        try:
            check_emitters.NO_EMITTER.clear(); check_emitters.DORMANT.clear(); check_emitters.NO_EMITTER["sfx.x.silent"] = ("none", "$^")
            check_vfx(root, out); check_sounds(root, out); check_achievements(root, {"en": {}}, out)
        finally:
            check_emitters.NO_EMITTER.clear(); check_emitters.NO_EMITTER.update(saved[0]); check_emitters.DORMANT.update(saved[1])
        return out
    with tempfile.TemporaryDirectory() as t:
        got = [i for i in build(t, False) if not i.startswith("achievements: ach.")]
        assert not got, "self-test false positives: %s" % got
    with tempfile.TemporaryDirectory() as t:
        got = "\n".join(build(t, True))
        for e in ("vfx.evt.fog.active maps to vfx.comic.nothing", "event fog active/end effects differ", "orphan effect vfx.comic.lonely",
                  "vfx.comic.a is listed as unused", "moment effect vfx.comic.sad is in only one", "catalogue id sfx.x.unlisted missing", "orphan id sfx.x.ghost", "sfx.x.silent is marked no_emitter but",
                  "archetype yan has no bark.yan", "ExpectedCount is 2 but 1 rows", "ach.one.name missing in en"):
            assert e in got, "self-test expected: " + e + "\n--- got:\n" + got
    return True


def main(argv):
    if "--self-test" in argv: self_test(); self_test_lists(); print("validate_content self-test ok (routes, cards, loc, events, garage, achievements, vfx/sound id lists: planted issues found, no false positives)"); return 0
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
