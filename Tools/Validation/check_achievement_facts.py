#!/usr/bin/env python3
"""E08: static report of achievement facts that no game code produces, and a gate on NEW unsourced facts.

A fact is "produced" when non-test game code calls  .Set(FactId.X, ...)  on a FactBatch (Achievements/AchievementCareer.cs,
Game/DemoGameAchievements.cs, ...). Catalogue, Facts range table, Definition and Tests never count as producers.
Fails (exit 1) when a FactId has no producer and is not in Tools/Validation/achievement_facts_unsourced.txt.
Notes (no failure): allow-listed facts that now have a producer (delete the line), allow-list names that are no FactId.
Also prints which catalogue achievements need an unsourced fact (they cannot unlock in the game until it is produced).
Static text scan only: it proves a Set call exists, not that the value is right or that the call is reached at run time.
Usage: check_achievement_facts.py [--self-test] [--root DIR] [--quiet]
"""
import re, sys, pathlib, tempfile, argparse

R = pathlib.Path(__file__).resolve().parents[2]
FACTS = "Game/Assets/Scripts/Achievements/AchievementFacts.cs"
CATALOG = "Game/Assets/Scripts/Achievements/AchievementCatalog.cs"
ALLOW = "Tools/Validation/achievement_facts_unsourced.txt"
NOT_PRODUCERS = {"AchievementFacts.cs", "AchievementCatalog.cs", "AchievementDefinition.cs"}

def fact_ids(root):
    text = (root / FACTS).read_text(encoding="utf-8")
    m = re.search(r"enum\s+FactId\s*\{(.*?)\}", text, re.S)
    if not m: raise SystemExit("cannot find enum FactId in " + FACTS)
    body = re.sub(r"//[^\n]*", "", m.group(1))
    return [x.strip() for x in body.split(",") if x.strip()]

def producers(root, ids):
    found = {}
    pat = re.compile(r"\.Set\(\s*FactId\.(\w+)\s*,")
    for p in sorted((root / "Game/Assets").rglob("*.cs")):
        parts = p.relative_to(root).parts
        if "Tests" in parts or "Editor" in parts or p.name in NOT_PRODUCERS: continue
        text = re.sub(r"//[^\n]*", "", p.read_text(encoding="utf-8", errors="replace"))
        for m in pat.finditer(text):
            if m.group(1) in ids: found.setdefault(m.group(1), set()).add(p.name)
    return found

def allow_list(root):
    out = {}
    f = root / ALLOW
    if not f.exists(): return out
    for line in f.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"): continue
        out[line.split("#")[0].strip()] = line
    return out

def needs(root):
    """achievement id -> set of facts, from the catalogue text."""
    res = {}
    for m in re.finditer(r'A\("(\w+)",\s*\w+,(.*?)\),?\s*(?://|\n)', (root / CATALOG).read_text(encoding="utf-8")):
        res[m.group(1)] = set(re.findall(r"FactId\.(\w+)", m.group(2)))
    return res

def check(root):
    ids = fact_ids(root); prod = producers(root, set(ids)); allow = allow_list(root)
    unsourced = [i for i in ids if i not in prod]
    errs = ["fact %s has no producer in game code and is not in %s" % (i, ALLOW) for i in unsourced if i not in allow]
    notes = ["allow-list entry %s now has a producer (%s): delete it from %s" % (i, ", ".join(sorted(prod[i])), ALLOW) for i in allow if i in prod]
    notes += ["allow-list entry %s is not a FactId" % i for i in allow if i not in ids]
    blocked = {a: sorted(fs & set(unsourced)) for a, fs in needs(root).items() if fs & set(unsourced)}
    return errs, notes, ids, prod, unsourced, blocked

def self_test():
    with tempfile.TemporaryDirectory() as d:
        root = pathlib.Path(d)
        for rel, text in {
            FACTS: "public enum FactId { A, B, // c\n C }",
            CATALOG: 'A("one", S, Min(FactId.A, 1)),\nA("two", S, Min(FactId.C, 1), Min(FactId.A, 2)),\n',
            "Game/Assets/Scripts/Game/Prod.cs": "x.Set(FactId.A, 1).Set(FactId.B, 2);",
            "Game/Assets/Scripts/Game/Tests/T.cs": "x.Set(FactId.C, 1);",
            ALLOW: "# none\n",
        }.items():
            (root / rel).parent.mkdir(parents=True, exist_ok=True); (root / rel).write_text(text, encoding="utf-8")
        errs, notes, ids, prod, unsourced, blocked = check(root)
        assert ids == ["A", "B", "C"], ids
        assert unsourced == ["C"] and len(errs) == 1, (unsourced, errs)       # a test file does not count as a producer
        assert blocked == {"two": ["C"]}, blocked
        (root / ALLOW).write_text("C  # known\nB  # stale\nZ\n", encoding="utf-8")
        errs, notes, *_ = check(root)
        assert errs == [] and len(notes) == 2, (errs, notes)
        (root / "Game/Assets/Scripts/Game/Prod2.cs").write_text("// x.Set(FactId.C, 1);\n", encoding="utf-8")   # comment is no producer
        assert check(root)[4] == ["C"]
    print("achievement-facts self-test ok")

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--self-test", action="store_true"); ap.add_argument("--root"); ap.add_argument("--quiet", action="store_true")
    a = ap.parse_args()
    if a.self_test: self_test(); return 0
    root = pathlib.Path(a.root).resolve() if a.root else R
    errs, notes, ids, prod, unsourced, blocked = check(root)
    if not a.quiet:
        print("%d facts, %d produced by game code, %d unsourced" % (len(ids), len(prod), len(unsourced)))
        for i in unsourced: print("  unsourced: %s" % i)
        for k, v in sorted(blocked.items()): print("  achievement %s needs unsourced %s" % (k, ", ".join(v)))
        for n in notes: print("  note: " + n)
    for e in errs: print("FAIL: " + e)
    if not errs: print("achievement facts ok (%d unsourced, all on the allow-list)" % len(unsourced))
    return 1 if errs else 0

if __name__ == "__main__": sys.exit(main())
