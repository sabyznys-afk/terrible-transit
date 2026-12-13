"""Generate all 52 Toybox city expansion buildings (Residential, Commercial, Civic, Industrial, Landmarks).

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make_expansion.py -- [--no-renders] [--only A,B]
"""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import kit as k  # noqa: E402
from civic import CIVIC_BUILDINGS  # noqa: E402
from commercial import COMMERCIAL_BUILDINGS  # noqa: E402
from industrial import INDUSTRIAL_BUILDINGS  # noqa: E402
from landmarks import LANDMARK_BUILDINGS  # noqa: E402
from make import views  # noqa: E402
from residential import RESIDENTIAL_BUILDINGS  # noqa: E402

HERO_WIDTHS = set()
GROUPS = [
    ("residential", RESIDENTIAL_BUILDINGS, {"LOD0": 3000, "LOD1": 800, "LOD2": 40}),
    ("commercial", COMMERCIAL_BUILDINGS, {"LOD0": 3000, "LOD1": 800, "LOD2": 40}),
    ("civic", CIVIC_BUILDINGS, {"LOD0": 4500, "LOD1": 1200, "LOD2": 60}),
    ("industrial", INDUSTRIAL_BUILDINGS, {"LOD0": 4500, "LOD1": 1200, "LOD2": 60}),
    ("landmarks", LANDMARK_BUILDINGS, {"LOD0": 4500, "LOD1": 1200, "LOD2": 60}),
]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    no_renders = "--no-renders" in args
    only = set()
    if "--only" in args:
        only = {s.strip() for s in args[args.index("--only") + 1].split(",") if s.strip()}

    failures = []
    built = 0
    for group_name, table, default_budgets in GROUPS:
        for name, (build, width, colliders) in table.items():
            if only and name not in only:
                continue
            budgets = {"LOD0": 4500, "LOD1": 1200, "LOD2": 60} if width > 9.5 or group_name in ("civic", "industrial", "landmarks") else default_budgets
            report, over = k.produce(
                name, build, colliders, "building", [] if no_renders else views(name, width),
                budgets=budgets,
                extra={"group": group_name, "footprint_m": [width, 6.0], "tiles_on": f"{width:g} m in X, 3 m grid"},
            )
            built += 1
            if report["bounds_zup_m"]["min"][2] < -0.001:
                failures.append(f"{name}: grounded z_min {report['bounds_zup_m']['min'][2]} < 0")
            failures += [f"{name}: {o}" for o in over]
    print(f"EXPANSION_BUILT={built}")
    print("BUDGET ALL", failures or "all within budget")
    if failures:
        raise SystemExit(2)


main()
