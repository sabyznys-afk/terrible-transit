#!/usr/bin/env python3
"""G09 cosmetic validator (data side): reads the C# catalogue as text and checks the set against its rules.

Checks: 60 items (10 per slot, id starts with its slot tag), 8 emotes, 30 early-access items, ids unique and [a-z0-9_.],
every name key present in Documentation/Production/data/cosmetic_strings.json (en and cs, same keys, same {0} placeholders),
every item has a candidate OBJ and a row in the provenance log marked "awaiting owner approval".
When the keys have been merged into Game/Assets/UI/Localization/Tables/en.txt, all 8 tables must hold exactly the same keys.
The model and rule checks that need C# run in Tests/Cosmetics.DotNet (CosmeticValidator).  Exit 0 = valid.
"""
import csv, json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Game/Assets/Scripts/Cosmetics/CosmeticCatalog.cs"
STRINGS = ROOT / "Documentation/Production/data/cosmetic_strings.json"
LOG = ROOT / "Documentation/COSMETICS_CANDIDATES_LOG.csv"
OBJS = ROOT / "Documentation/Production/cosmetics_candidates"
TABLES = ROOT / "Game/Assets/UI/Localization/Tables"
LANGS = ["en", "cs", "de", "es", "fr", "pt-BR", "ru", "zh-Hans"]
TAGS = {"Ht": "hat", "Fc": "face", "Bd": "body", "Bk": "back", "Dc": "decal", "Or": "ornament"}
ID = re.compile(r"^[a-z0-9_.]{1,40}$")


def parse_catalogue(text):
    items = re.findall(r'\bI\("([^"]+)",\s*(\w+),\s*\w+,\s*[^;]*?,\s*(true|false)\)', text)
    emotes = re.findall(r'new EmoteDefinition\("([^"]+)",[^;]*?,\s*(true|false),\s*[0-9.]+\)', text)
    return items, emotes


def expected_keys(items, emotes):
    keys = {f"cos.{i}.name" for i, _, _ in items} | {f"cos.{e}.name" for e, _ in emotes}
    keys |= {f"cos.slot.{t}" for t in TAGS.values()} | {f"cos.rarity.{r}" for r in ("common", "uncommon", "rare", "legendary")}
    keys |= {"cos.lock.free", "cos.lock.rank", "cos.lock.levels", "cos.lock.achievement"}
    return keys


def check(root_text=None):
    problems = []
    text = root_text if root_text is not None else SRC.read_text(encoding="utf-8")
    items, emotes = parse_catalogue(text)
    ids = [i for i, _, _ in items] + [e for e, _ in emotes]
    if len(items) != 60: problems.append(f"{len(items)} items, expected 60")
    if len(emotes) != 8: problems.append(f"{len(emotes)} emotes, expected 8")
    if len(set(ids)) != len(ids): problems.append("duplicate ids")
    for i in ids:
        if not ID.fullmatch(i): problems.append(f"bad id {i}")
    per = {}
    for i, slot, _ in items:
        tag = TAGS.get(slot)
        if tag is None or not i.startswith(tag + "."): problems.append(f"{i}: id does not match slot {slot}")
        per[slot] = per.get(slot, 0) + 1
    for s in TAGS:
        if per.get(s, 0) != 10: problems.append(f"slot {s} has {per.get(s, 0)} items, expected 10")
    if sum(1 for *_, ea in items if ea == "true") != 30: problems.append("early access items != 30")
    if root_text is not None: return problems
    want = expected_keys(items, emotes)
    data = json.loads(STRINGS.read_text(encoding="utf-8"))
    for lang in ("en", "cs"):
        have = set(data.get(lang, {}))
        for k in sorted(want - have): problems.append(f"{lang}: missing {k}")
        for k in sorted(have - want): problems.append(f"{lang}: unknown {k}")
    for k in want & set(data["en"]) & set(data["cs"]):
        if re.findall(r"\{\d+\}", data["en"][k]) != re.findall(r"\{\d+\}", data["cs"][k]): problems.append(f"placeholder mismatch {k}")
    rows = {r["item_id"]: r for r in csv.DictReader(LOG.open(encoding="utf-8"))} if LOG.exists() else {}
    for i, _, _ in items:
        if not (OBJS / f"{i}.obj").exists(): problems.append(f"{i}: no candidate model file")
        r = rows.get(i)
        if r is None: problems.append(f"{i}: not in the provenance log")
        elif "awaiting owner approval" not in r["status"]: problems.append(f"{i}: log status must say awaiting owner approval")
    en_table = TABLES / "en.txt"
    if en_table.exists() and "cos.lock.free" in en_table.read_text(encoding="utf-8"):
        for lang in LANGS:
            t = TABLES / f"{lang}.txt"
            have = {l.split("=", 1)[0].strip() for l in t.read_text(encoding="utf-8").splitlines() if l.startswith("cos.")}
            for k in sorted(want - have): problems.append(f"{lang}.txt: missing {k}")
            for k in sorted(have - want): problems.append(f"{lang}.txt: unknown {k}")
    return problems


if __name__ == "__main__":
    if "--self-test" in sys.argv:
        good = "\n".join(f'I("{t}.a{n}", {s}, C, A(), {"true" if n < 5 else "false"});' for s, t in TAGS.items() for n in range(10))
        good += "\n" + "\n".join(f'new EmoteDefinition("emote.e{n}", C, A(), false, 1.0),' for n in range(8))
        assert check(good) == [], check(good)
        assert check(good.replace('"hat.a1"', '"hat.a0"')), "duplicate not caught"
        assert check(good.replace('"body.a2"', '"hat.a2"')), "slot mismatch not caught"
        assert check(good.replace("new EmoteDefinition", "// x", 1)), "emote count not caught"
        print("check_cosmetics self-test ok"); sys.exit(0)
    p = check()
    for x in p: print("FAIL", x)
    print("cosmetics: " + ("valid (60 items, 8 emotes, 82 keys en+cs, 60 candidates logged)" if not p else f"{len(p)} problem(s)"))
    sys.exit(1 if p else 0)
