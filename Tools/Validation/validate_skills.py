#!/usr/bin/env python3
import json, pathlib, sys
R = pathlib.Path(__file__).resolve().parents[2]; bad = []
for s in json.load(open(R/"AI/Registry/skills.json")):
    p = R/"AI/Skills"/s["name"]/"SKILL.md"
    if not p.exists(): bad.append(f"{s['name']}: missing SKILL.md"); continue
    t = p.read_text()
    for need in ("description:", "## Procedure", "Recommended model tier", "## Never"):
        if need not in t: bad.append(f"{s['name']}: missing {need}")
print("skills ok" if not bad else "\n".join(bad)); sys.exit(1 if bad else 0)
