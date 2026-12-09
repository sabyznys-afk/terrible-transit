"""Builds docs/ (graphs + overview pages) from the files in Reports/. Run from anywhere."""
import json, re, xml.etree.ElementTree as ET
from pathlib import Path
from html import escape

ROOT = Path(__file__).resolve().parents[2]
REP, DOCS = ROOT / "Reports", ROOT / "docs"
IMG = DOCS / "img"
IMG.mkdir(parents=True, exist_ok=True)
BLUE, ORANGE, INK, MUTED, GRID = "#2a78d6", "#eb6834", "#0b0b0b", "#52514e", "#e4e3df"

def read(name): return (REP / name).read_text(encoding="utf-8-sig")

def bars(file, title, note, cats, series, unit, limit=None):
    """Horizontal bars. series = [(name, values)]; limit = (value, label)."""
    W, left, right, bh = 760, 190, 80, 16
    group = len(series) * (bh + 2) + 14
    top = 92 if len(series) > 1 else 72
    H = top + group * len(cats) + 16
    hi = max([v for _, vs in series for v in vs] + ([limit[0]] if limit else [])) * 1.05
    x = lambda v: left + (W - left - right) * v / hi
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" font-family="Segoe UI,Arial,sans-serif">',
         f'<rect width="{W}" height="{H}" fill="#fcfcfb"/>']
    t = lambda px, py, s, size=13, fill=INK, extra="": o.append(f'<text x="{px}" y="{py}" font-size="{size}" fill="{fill}" {extra}>{escape(str(s))}</text>')
    t(16, 28, title, 17, INK, 'font-weight="600"'); t(16, 48, note, 12, MUTED)
    if len(series) > 1:
        for i, (n, _) in enumerate(series):
            o.append(f'<rect x="{16 + i*140}" y="62" width="12" height="12" rx="2" fill="{[BLUE, ORANGE][i]}"/>'); t(34 + i*140, 73, n, 12)
    for i, c in enumerate(cats):
        y = top + i * group
        t(left - 10, y + (group - 14) / 2 + 4, c, 13, INK, 'text-anchor="end"')
        for j, (n, vs) in enumerate(series):
            yy = y + j * (bh + 2)
            o.append(f'<rect x="{left}" y="{yy}" width="{max(x(vs[i]) - left, 1):.1f}" height="{bh}" rx="3" fill="{[BLUE, ORANGE][j]}"><title>{escape(c)} {escape(n)}: {vs[i]} {unit}</title></rect>')
            t(f"{x(vs[i]) + 6:.1f}", yy + 12, f"{vs[i]:g} {unit}", 12, MUTED)
    o.append(f'<line x1="{left}" y1="{top-6}" x2="{left}" y2="{H-16}" stroke="{GRID}"/>')
    if limit:
        o.append(f'<line x1="{x(limit[0]):.1f}" y1="{top-6}" x2="{x(limit[0]):.1f}" y2="{H-16}" stroke="{INK}" stroke-dasharray="4 3"/>')
        t(f"{x(limit[0]):.1f}", top - 10, limit[1], 11, INK, 'text-anchor="end"')
    o.append("</svg>")
    (IMG / file).write_text("\n".join(o), encoding="utf-8")

# 1 physics (measured)
b01 = read("b01_physics_benchmark.md")
phys = [(int(a), float(b), float(c), float(d), float(e)) for a, b, c, d, e in
        re.findall(r"^\| (\d+) \| ([\d.]+) \| ([\d.]+) \| ([\d.]+) \| ([\d.]+) \|", b01, re.M)]
assert phys, "no physics rows"
bars("physics.svg", "Physics cost per step (MEASURED)", "Unity 6000.4.0f1, i5-12400F, 600 steps. Budget: 4 ms. Not an FPS figure.",
     [f"{p[0]} bodies" for p in phys], [("mean", [p[1] for p in phys]), ("p95", [p[2] for p in phys])], "ms", (4, "budget 4 ms"))
bars("jitter.svg", "Largest jitter while cruising (MEASURED)", "Limit: 2 cm.", [f"{p[0]} bodies" for p in phys],
     [("jitter", [p[4] for p in phys])], "cm", (2, "limit 2 cm"))

# 2 bandwidth (model)
bw = json.loads(read("bandwidth_sim_report.json"))
rows = [s for s in bw["scenarios"] if s["players"] == 8 and s["loss"] == 0.02]
names = {"L1_quantise": "quantise", "L2_delta": "delta", "L3_rate_tier": "rate tiers", "L4_pax_tier": "passenger tiers"}
bars("bandwidth.svg", "Download per player, 8 players, 2% loss (MODEL)", "95th percentile. Simulated with assumed constants, not measured on a network.",
     ["all four" if len(s["levers"]) == 4 else " + ".join(names[l] for l in s["levers"]) or "no optimisation" for s in rows],
     [("p95", [s["p95"] for s in rows])], "KB/s", (40, "limit 40 KB/s"))

# 3 economy (model)
eco = json.loads(read("economy_sim_report.json"))
sel = {g["players"]: g["stages"] for g in eco["grid"] if g["rule"] == "k_of_5" and g["cohort"] == "average"}
n = eco["crews"]
bars("economy.svg", "Crews that finish each stage (MODEL)", "Average skill, 3-of-5 stars rule, 400 simulated crews. All parameters assumed.",
     ["Stage 1", "Stage 2", "Stage 3", "Stage 4"],
     [(f"{p} players", [round(100 * sel[p][s]["completed"] / n) for s in ("S1", "S2", "S3", "S4")]) for p in (4, 8)], "%")

# 4 capacity (model)
cap = json.loads(read("capacity_model.json"))
r = cap["rows"]
bars("capacity.svg", "Agent slots needed per production day (MODEL)", "Planning model with assumed productivity. Cap: 12 slots.",
     [f"Day {d['day']}" for d in r], [("slots", [d["slots_needed"] for d in r])], "", (12, "cap 12"))

# 5 driving (simulation inside the game code, 60 Hz)
veh = ["Minibus", "City", "Regional", "Highway", "Party"]
bars("braking.svg", "Braking distance per bus (SIMULATED)", "Game driving code at 60 Hz, recorded during task C10.", veh, [("braking", [18, 22, 25, 28, 31])], "m")
bars("accel.svg", "Time from 0 to 15 m/s (SIMULATED)", "Game driving code at 60 Hz, recorded during task C10.", veh, [("time", [4.4, 5.8, 6.8, 7.9, 7.5])], "s")

def tests(f):
    a = ET.parse(REP / f).getroot().attrib
    return a["passed"], a["total"]
tl = ""
for label, f in (("EditMode", "editmode.xml"), ("PlayMode", "playmode.xml")):
    if (REP / f).exists():
        p, t_ = tests(f); tl += f"| Unity {label} tests | **{p} / {t_}** passed (last local run) |\n"

(DOCS / "STATS.md").write_text(f"""# Numbers and graphs

Every graph says how its numbers were made: **MEASURED** (timed on real hardware), **SIMULATED** (run in game code), **MODEL** (calculated from assumptions).

> **FPS has not been measured.** The demo scene is placeholder boxes, so a frame rate from it would say nothing about the game. The measured performance number so far is physics time per step.

| Check | Result |
|---|---|
{tl}
## Performance
![Physics cost](img/physics.svg)
![Jitter](img/jitter.svg)

## Driving
![Braking distance](img/braking.svg)
![Acceleration](img/accel.svg)

## Network
![Bandwidth](img/bandwidth.svg)

## Progression
![Stage completion](img/economy.svg)

## Production plan
![Capacity](img/capacity.svg)

Full tables: [physics](../Reports/b01_physics_benchmark.md) · [bandwidth](../Reports/bandwidth_sim_report.md) · [economy](../Reports/economy_sim_report.md) · [capacity](../Reports/capacity_model.md)
""", encoding="utf-8")

# document index
out = ["# All documents\n"]
for head, pat in (("Start here", "*.md"), ("Design and production", "Documentation/**/*.md"), ("Reports", "Reports/*.md")):
    out.append(f"\n## {head}\n")
    for p in sorted(ROOT.glob(pat)):
        first = next((l.lstrip("# ").strip() for l in p.read_text(encoding="utf-8-sig", errors="replace").splitlines() if l.startswith("#")), p.stem)
        out.append(f"- [{first}](../{p.relative_to(ROOT).as_posix().replace(' ', '%20')})")
(DOCS / "INDEX.md").write_text("\n".join(out) + "\n", encoding="utf-8")

(DOCS / "OVERVIEW.md").write_text("""# Terrible Transit in one page

A physics-comedy co-op bus game for 2 to 8 players, built in Unity 6.3.

**Where it stands:** early development. A first drivable demo exists (placeholder boxes, one route, driver only).

![Demo scene](img/demo.png)

```mermaid
flowchart LR
  P[Players] --> S[Stations: drive, tickets, repairs...]
  S --> B[Bus simulation and physics]
  R[Routes and spawns] --> B
  X[Passengers] --> B
  B --> E[Fares and progression]
  S <--> N[Network session]
```

- [Numbers and graphs](STATS.md)
- [All documents](INDEX.md)
- [Current status](../MASTER_STATUS.md)
""", encoding="utf-8")
print("ok", len(list(IMG.glob('*.svg'))), "graphs")
