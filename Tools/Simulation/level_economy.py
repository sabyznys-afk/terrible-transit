#!/usr/bin/env python3
"""
Level economy model (E10). MODEL, NOT MEASUREMENT: nothing here was played.
Reads the level rewards from LevelTable.cs and the bus prices/gates from Garage.cs (so it cannot drift from the code) and answers:
  at which level can a company that passes every level in order, on the first try, afford each bus?
  what changes if the crew needs 1/p attempts (p = the campaign simulator's average-crew pass rate for the city bus, DR-0009)?
Deterministic: no random numbers, so no seeds. Usage: python level_economy.py [--md]
"""
import re, sys, pathlib
ROOT = pathlib.Path(__file__).resolve().parents[2] / "Game" / "Assets" / "Scripts"
table = (ROOT / "Levels" / "LevelTable.cs").read_text(encoding="utf-8")
REWARD = [int(m.group(1)) for m in re.finditer(r"new LevelSpec\(\s*\d+,.*?LevelSky\.\w+,\s*(\d+),", table)]
assert len(REWARD) == 20, REWARD
garage = (ROOT / "Meta" / "Garage.cs").read_text(encoding="utf-8")
BUSES = [(m.group(1), int(m.group(2)), int(m.group(3)), int(m.group(4))) for m in re.finditer(r'new ShopItem\("bus\.(\w+)", Currency\.Cash, (\d+), (\d+), (\d+)', garage)]
LEVELS_PER_STAGE = 5          # DemoGame.LevelsPerStage
FAIL_SHARE, FAIL_PROGRESS = 0.35, 0.5       # LevelProgress.FailKeptShare; the share of a failed level driven is ASSUMED 0.5
# city bus, average crew, mean over crew sizes, percent (DR-0009 "After" row, 120 attempts per cell, MODEL)
PASS = [88, 85, 80, 78, 67, 58, 53, 44, 25, 23, 16, 14, 9, 8, 7, 4, 4, 5, 3, 2]
REP_PER_STAR = 10; NEEDED = [0, 40, 100, 200, 320, 460, 620, 800, 1000, 1250]
def rank(rep):
    r = 1
    while r < 10 and rep >= NEEDED[r]: r += 1
    return r

def run(quality, with_fails, stars=4):
    cash, rep, rows, bought, fail_cash = 0.0, 0, [], {}, 0.0
    for lv in range(1, 21):
        r = REWARD[lv - 1] * max(0.4, min(1.3, quality / 0.8))
        cash += r; rep += stars * REP_PER_STAR
        if with_fails:
            p = PASS[lv - 1] / 100.0
            fail_cash += (1 / p - 1) * FAIL_SHARE * FAIL_PROGRESS * REWARD[lv - 1]; cash += (1 / p - 1) * FAIL_SHARE * FAIL_PROGRESS * REWARD[lv - 1]   # failed attempts pay a share; reputation of a fail not modelled (0)
        rows.append((lv, cash, rank(rep)))
        for name, price, stage, rk in BUSES:      # buy as soon as affordable and open, cheapest gate first, in order
            if name in bought or name == "city": continue
            if lv // LEVELS_PER_STAGE >= stage and rank(rep) >= rk and cash >= price:
                cash -= price; bought[name] = lv
    return rows, bought, cash, fail_cash

if __name__ == "__main__":
    print("level rewards:", REWARD, "sum", sum(REWARD))
    print("buses (name, price, stage, rank):", BUSES)
    for label, q, fails in [("nominal x1.0, first-try passes", 0.8, False), ("x0.75 (quality 0.6), first-try passes", 0.6, False), ("x1.3 (top quality), first-try passes", 1.04, False), ("nominal x1.0, attempts as the city-bus average-crew pass rates", 0.8, True)]:
        rows, bought, left, fc = run(q, fails)
        print(f"\n[{label}] bought at level: {bought}; cash left after level 20: {left:.0f}; paid by failed attempts alone: {fc:.0f}")
        print("  level: cash(before buying later buses) / rank at 4 stars a pass:", " ".join(f"L{lv}:{c:.0f}/R{rk}" for lv, c, rk in rows if lv % 5 == 0))
