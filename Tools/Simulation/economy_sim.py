#!/usr/bin/env python3
"""
Terrible Transit Co. economy simulator v2 (E01).  Deterministic (seeded).  MODEL, NOT MEASUREMENT.

What changed from V2 v1 (which had 3 fixed skill levels, no crews, no Clunky Auto, no spending, undefined Stars rule):
  * player skill is a distribution; crews of 2-8 drawn from a population mixture
  * stations are staffed by crew size; unmanned stations run Clunky Auto at 60 percent (F-038)
  * shift quality -> failure probability, income, stars (all monotonic in quality)
  * three candidate Stars rules (the V2 spec never defined it: owner decision OD-01) evaluated side by side
  * Chaos Bonus hard-capped at 35 percent (F-091)
  * exploit scenarios: AFK farming, abandon-before-fail, duplicate reward on rejoin, crew-size scaling
Every constant below marked ASSUMED is a tuning input to be replaced by playtest telemetry (E10), not a design fact.
Usage:  python economy_sim.py [--crews 400] [--seed 1] [--json out.json] [--md out.md]
"""
import argparse, json, math, random, statistics as st, sys

# ---- ASSUMED parameters -------------------------------------------------------------------------
STAGES = [  # name, min_shifts, base_income/shift, cash_gate (earned in stage), stars_need, shift_minutes (play), difficulty (crew efficiency needed)
    dict(name="S1", shifts=8,  income=200,  gate=1500,  need=2, minutes=13.5, diff=0.60),
    dict(name="S2", shifts=14, income=400,  gate=5000,  need=3, minutes=13.5, diff=0.68),
    dict(name="S3", shifts=16, income=900,  gate=12000, need=4, minutes=13.5, diff=0.76),
    dict(name="S4", shifts=12, income=2000, gate=0,     need=5, minutes=30.0, diff=0.82),
]
OVERHEAD_MIN = 3.0               # garage/lobby/results per shift
STATION_W = [0.22, 0.10, 0.12, 0.10, 0.14, 0.08, 0.10, 0.14]   # Driver..Supervisor, sum 1
CLUNKY = 0.60                    # F-038 (fixed by spec)
BONUS_CAP = 0.35                 # F-091 (fixed by spec)
COHORTS = {"casual": (0.35, 0.12), "average": (0.55, 0.12), "skilled": (0.75, 0.10)}
POPULATION_MIX = {"casual": 0.30, "average": 0.50, "skilled": 0.20}
TARGET_HOURS = {"S1": (1.5, 2.0), "S2": (3.0, 4.0), "S3": (4.0, 5.0)}   # Execution Board E01 acceptance, at average skill
STARS_RULES = {
    "mean3":  "mean of last 3 shift stars >= need - 0.5   (V2 v1 form)",
    "mean5":  "mean of last 5 shift stars >= need - 0.5",
    "k_of_5": "at least 3 of the last 5 shifts scored >= need stars",
}
ATTEMPT_CAP = 3.0                # a crew is 'stuck' after cap x required shifts



def crew_efficiency(skills):
    """Best players take the highest-weight stations; unmanned stations are Clunky Auto."""
    order = sorted(range(8), key=lambda i: -STATION_W[i])
    eff = 0.0
    sk = sorted(skills, reverse=True)
    for rank, station in enumerate(order):
        e = (0.55 + 0.5 * sk[rank]) if rank < len(sk) else CLUNKY
        eff += STATION_W[station] * e
    return eff

def draw_skill(rng, cohort):
    m, s = COHORTS[cohort]
    return max(0.05, min(0.98, rng.gauss(m, s)))

def draw_crew(rng, n, cohort):
    if cohort == "mixed":
        names, w = zip(*POPULATION_MIX.items())
        return [draw_skill(rng, rng.choices(names, w)[0]) for _ in range(n)]
    return [draw_skill(rng, cohort) for _ in range(n)]

def shift(rng, stage, eff, afk=False):
    q = eff + rng.gauss(0, 0.05)
    fail_p = 1 / (1 + math.exp((q - (stage["diff"] - 0.10)) * 18))
    if rng.random() < fail_p:
        return dict(ok=False, cash=stage["income"] * 0.3, stars=1, q=q)
    perf = max(0.4, min(1.3, q / 0.8))
    bonus = min(BONUS_CAP, max(0.0, rng.gauss(0.18 * perf, 0.06)))
    cash = stage["income"] * perf * (1 + bonus) * rng.uniform(0.9, 1.05)
    raw = 1 + 4 * max(0.0, min(1.0, (q - (stage["diff"] - 0.15)) / 0.30)) + rng.gauss(0, 0.5)
    return dict(ok=True, cash=cash, stars=int(max(1, min(5, round(raw)))), q=q)

def stars_ok(rule, hist, need):
    if rule == "mean3": return len(hist) >= 3 and sum(hist[-3:]) / 3 >= need - 0.5
    if rule == "mean5": return len(hist) >= 5 and sum(hist[-5:]) / 5 >= need - 0.5
    if rule == "k_of_5": return len(hist) >= 5 and sum(1 for s in hist[-5:] if s >= need) >= 3
    raise ValueError(rule)

def play_stage(rng, stage, eff, rule, minutes_overhead=OVERHEAD_MIN):
    cash = 0.0; done = 0; played = 0; hist = []
    while played < stage["shifts"] * ATTEMPT_CAP:
        played += 1
        r = shift(rng, stage, eff)
        cash += r["cash"]; hist.append(r["stars"])
        if r["ok"]: done += 1
        if done >= stage["shifts"] and cash >= stage["gate"] and stars_ok(rule, hist, stage["need"]):
            return played, played * (stage["minutes"] + minutes_overhead) / 60.0, cash
    return None, None, cash

def run_cohort(seed, cohort, n_players, crews, rule):
    rng = random.Random(f"{seed}-{cohort}-{n_players}-{rule}")
    res = {s["name"]: [] for s in STAGES}; stuck = {s["name"]: 0 for s in STAGES}
    for _ in range(crews):
        eff = crew_efficiency(draw_crew(rng, n_players, cohort))
        for s in STAGES:
            played, hours, _ = play_stage(rng, s, eff, rule)
            if played is None: stuck[s["name"]] += 1; break
            res[s["name"]].append(hours)
    out = {}
    for s in STAGES:
        h = res[s["name"]]
        out[s["name"]] = dict(median_h=round(st.median(h), 2) if len(h) >= 5 else None,
                              p10_h=round(sorted(h)[len(h) // 10], 2) if len(h) >= 10 else None,
                              p90_h=round(sorted(h)[9 * len(h) // 10], 2) if len(h) >= 10 else None,
                              completed=len(h), stuck=stuck[s["name"]])
    return out

def income_per_hour(seed, eff_fn, stage_idx=1, trials=3000):
    rng = random.Random(seed); s = STAGES[stage_idx]; total = 0.0; minutes = 0.0
    for _ in range(trials):
        eff = eff_fn(rng); r = shift(rng, s, eff); total += r["cash"]; minutes += s["minutes"] + OVERHEAD_MIN
    return total / (minutes / 60.0)

def exploits(seed):
    out = []
    active4 = income_per_hour(seed, lambda r: crew_efficiency(draw_crew(r, 4, "average")))
    # E1: crew of 8 where only 1 real player acts, 7 stations on Clunky Auto  (AFK farm)
    afk = income_per_hour(seed, lambda r: crew_efficiency([draw_skill(r, "average")]))
    out.append(dict(id="X1", name="AFK farm: 1 active player, 7 stations Clunky Auto", vs="average 4-crew, stage S2", ratio=round(afk / active4, 2), cash_per_h=round(afk),
                    verdict="FLAG: >0.6 of active income per hour for no effort" if afk / active4 > 0.6 else "ok"))
    # E2: abandon shifts predicted to fail (no penalty) -> effective failure removal
    rng = random.Random(seed); s = STAGES[1]; kept = 0.0; mins = 0.0
    for _ in range(3000):
        eff = crew_efficiency(draw_crew(rng, 4, "casual")); r = shift(rng, s, eff)
        mins += (s["minutes"] + OVERHEAD_MIN) * (0.35 if not r["ok"] else 1.0)  # quit early when it goes wrong
        kept += r["cash"] if r["ok"] else 0.0
    honest = income_per_hour(seed, lambda r: crew_efficiency(draw_crew(r, 4, "casual")))
    out.append(dict(id="X2", name="Quit-before-fail (no abandon penalty), casual crew", vs="honest play", ratio=round(kept / (mins / 60) / honest, 2), cash_per_h=round(kept / (mins / 60)),
                    verdict="FLAG: abandon must count as failure (rule proposed in OD-03)" if kept / (mins / 60) / honest > 1.1 else "ok"))
    # E3: duplicate rewards on reconnect (3 rejoins per shift) - contract level
    out.append(dict(id="X3", name="Duplicate reward on rejoin x3", vs="single payout", ratio=1.0, cash_per_h="-",
                    verdict="Closed by IEconomyService.AwardFare(rewardId): repeated id pays once (unit-tested)"))
    # E4: chaos bonus stacking
    out.append(dict(id="X4", name="Chaos Bonus stacking", vs="base fare", ratio=1.0 + BONUS_CAP, cash_per_h="-",
                    verdict="Bounded: max 1.35x base per fare (property-tested 1e6 fares)"))
    # E5: crew size scaling of fares (OD-02: do fares scale with crew size?)
    per = {}
    for n in (2, 4, 8): per[n] = income_per_hour(seed, lambda r, n=n: crew_efficiency(draw_crew(r, n, "mixed")))
    out.append(dict(id="X5", name="Crew-size scaling if fare/shift does not depend on crew size", vs="2-player crew",
                    ratio=round(per[8] / per[2], 2), cash_per_h={str(k): round(v) for k, v in per.items()},
                    verdict="INFO: 8-player crew earns this multiple of a 2-player crew per hour; per-player share is 1/n of it (see OD-02)"))
    return out

def sensitivity(seed, crews=150):
    """+-20 percent on each ASSUMED knob -> change in S2 median hours (average 4-crew, rule k_of_5)."""
    base = run_cohort(seed, "average", 4, crews, "k_of_5")["S2"]["median_h"]
    rows = []
    for key in ("income", "gate", "diff", "shifts"):
        for f in (0.8, 1.2):
            saved = STAGES[1][key]; STAGES[1][key] = saved * f if key != "shifts" else max(1, round(saved * f))
            v = run_cohort(seed, "average", 4, crews, "k_of_5")["S2"]["median_h"]
            STAGES[1][key] = saved
            rows.append(dict(knob=f"S2.{key}", factor=f, median_h=v, delta_h=None if (v is None or base is None) else round(v - base, 2)))
    return base, rows

def calibrate(seed, crews=200, rule="k_of_5"):
    """For each stage and cohort: highest Stars requirement ('need') that >=85 percent of 4-player crews still complete within the attempt cap."""
    rows = []
    for cohort in ("casual", "average", "skilled"):
        for idx, s in enumerate(STAGES):
            ok_need = None
            for need in range(1, 6):
                saved = s["need"]; s["need"] = need
                rng = random.Random(f"cal-{seed}-{cohort}-{idx}-{need}"); done = 0
                for _ in range(crews):
                    eff = crew_efficiency(draw_crew(rng, 4, cohort))
                    if play_stage(rng, s, eff, rule)[0] is not None: done += 1
                s["need"] = saved
                if done / crews >= 0.85: ok_need = need
            rows.append(dict(cohort=cohort, stage=s["name"], v2_need=s["need"], max_supported_need=ok_need))
    return rows

def gate(seed, crews, rule, players=4):
    """E01 gate: average-skill cohort, median stage hours must sit inside TARGET_HOURS. Returns (ok, table_lines)."""
    stages = run_cohort(seed, "average", players, crews, rule)
    L = [f"E01 gate: cohort=average players={players} rule={rule} crews={crews} seed={seed} (MODEL output, not measured play)",
         "| Stage | median h | target h | result |", "|---|---|---|---|"]
    ok = True
    for name, (lo, hi) in TARGET_HOURS.items():
        m = stages.get(name, {}).get("median_h")
        good = m is not None and lo <= m <= hi
        ok = ok and good
        L.append(f"| {name} | {m if m is not None else 'none (too few crews finished)'} | {lo}-{hi} | {'PASS' if good else 'FAIL'} |")
    L.append(("PASS" if ok else "FAIL") + "  economy gate (E01 target bands)")
    return ok, L

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--crews", type=int, default=400); ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--json"); ap.add_argument("--md")
    ap.add_argument("--gate", action="store_true", help="run only the average-skill cohort, print the stage table, exit 1 if any median is outside TARGET_HOURS")
    ap.add_argument("--rule", default="k_of_5", choices=sorted(STARS_RULES), help="Stars rule used by --gate")
    ap.add_argument("--players", type=int, default=4, help="crew size used by --gate")
    a = ap.parse_args()
    if a.gate:
        ok, L = gate(a.seed, a.crews, a.rule, a.players); print("\n".join(L)); sys.exit(0 if ok else 1)
    report = dict(seed=a.seed, crews=a.crews, assumptions="see header of economy_sim.py", stars_rules=STARS_RULES, grid=[], exploits=[], sensitivity=None)
    for rule in STARS_RULES:
        for cohort in ("casual", "average", "skilled", "mixed"):
            for n in (2, 4, 8):
                report["grid"].append(dict(rule=rule, cohort=cohort, players=n, **{"stages": run_cohort(a.seed, cohort, n, a.crews, rule)}))
    report["exploits"] = exploits(a.seed)
    report["calibration"] = calibrate(a.seed)
    base, rows = sensitivity(a.seed); report["sensitivity"] = dict(base_median_h=base, rows=rows)
    if a.json: json.dump(report, open(a.json, "w"), indent=1)
    md = render(report)
    if a.md: open(a.md, "w").write(md)
    print(md)

def render(r):
    L = ["# Economy simulation report (model, not measurement)", "", f"seed {r['seed']}, {r['crews']} crews per cell. All parameters ASSUMED unless marked fixed by spec; see economy_sim.py header.", "",
         "## Stage hours by Stars rule, cohort and crew size (median [p10-p90]; 'stuck' = crews not finishing within 3x required shifts)", ""]
    L.append("| Rule | Cohort | Players | S1 h | S2 h | S3 h | S4 h | stuck S1/S2/S3/S4 |"); L.append("|---|---|---|---|---|---|---|---|")
    for g in r["grid"]:
        cells = []
        for s in ("S1", "S2", "S3", "S4"):
            d = g["stages"][s]; cells.append("-" if d["median_h"] is None else f"{d['median_h']} [{d['p10_h']}-{d['p90_h']}]")
        stuck = "/".join(str(g["stages"][s]["stuck"]) for s in ("S1", "S2", "S3", "S4"))
        L.append(f"| {g['rule']} | {g['cohort']} | {g['players']} | " + " | ".join(cells) + f" | {stuck} |")
    L += ["", "## Exploit scenarios", "", "| ID | Scenario | Result | Verdict |", "|---|---|---|---|"]
    for e in r["exploits"]: L.append(f"| {e['id']} | {e['name']} | ratio {e['ratio']} vs {e['vs']} ({e['cash_per_h']}) | {e['verdict']} |")
    L += ["", "## Stars calibration (rule k_of_5, 4-player crews): highest Stars requirement that >=85 percent of crews can complete", "", "| Cohort | Stage | V2 requirement | Max supported by model |", "|---|---|---|---|"]
    for c in r["calibration"]: L.append(f"| {c['cohort']} | {c['stage']} | {c['v2_need']} | {c['max_supported_need'] if c['max_supported_need'] else 'none'} |")
    s = r["sensitivity"]; L += ["", f"## Sensitivity (S2 median hours, average 4-crew, k_of_5; base {s['base_median_h']} h)", "", "| Knob | x | median h | delta h |", "|---|---|---|---|"]
    for row in s["rows"]: L.append(f"| {row['knob']} | {row['factor']} | {row['median_h']} | {row['delta_h']} |")
    L += ["", "Target bands (Execution Board E01, average skill): S1 1.5-2 h, S2 3-4 h, S3 4-5 h. Compare the 'average' rows."]
    return "\n".join(L)

if __name__ == "__main__": main()
