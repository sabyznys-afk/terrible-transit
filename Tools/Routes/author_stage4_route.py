#!/usr/bin/env python3
"""K05: author the Stage 4 intercity route (RouteF_Intercity, 20 chunks + spawn tables + .meta files). Stdlib only.

Usage: python Tools/Routes/author_stage4_route.py [--check]
  default  writes Game/Assets/Routes/Stage4/RouteF_Intercity/* (keeps existing .meta GUIDs; creates missing ones)
  --check  writes nothing; exits 1 if any generated chunk/spawn file differs from disk
The baked/*.chunk.yaml files are written by the C# RouteBaker (Unity menu "Terrible Transit/Routes/Bake all routes"),
not by this script; this script only adds missing .meta files for them.

ALL numbers here (turns, stop positions, obstacle/hazard ramp) are PROVISIONAL: nobody has playtested them.
Difficulty ramp: obstacles per chunk = min(3, 1 + i // 5), hazards per chunk = min(4, 1 + i // 4).
Turns stay within +-50 degrees and change by at most 70 degrees from one chunk to the next: BusRouteFollower overshoots
the ChaosMonkeyTests jump limit slightly after large flips at a chunk boundary (see author_stage3_route.py). Only existing spawn kinds and placeholder asset ids are used; no new graphics.
"""
import os, sys

from author_stage3_route import ROOT, TEXT_META, DEFAULT_META, FOLDER_META, write, ensure_meta

STAGE_DIR = os.path.join(ROOT, "Stage4")
ROUTE = "RouteF_Intercity"
DIR = os.path.join(STAGE_DIR, ROUTE)

# (turn degrees, stops); turn 0 = straight. PROVISIONAL.
CHUNKS = [
    (0, [0.6]), (20, [0.5]), (-35, [0.5]), (0, [0.4]), (45, [0.6]),
    (30, [0.25, 0.75]), (-40, [0.4]), (-25, [0.6]), (0, [0.5]), (40, [0.25, 0.75]),
    (-30, [0.4]), (30, [0.6]), (-30, [0.5]), (0, [0.25, 0.75]), (45, [0.4]),
    (-25, [0.6]), (35, [0.5]), (-35, [0.25, 0.75]), (25, [0.4]), (0, [0.6]),
]
OBSTACLE_SLOTS = [(0.20, -3.20, "car_parked"), (0.45, 3.20, "van_parked"), (0.85, -3.20, "crate_stack")]
HAZARD_SLOTS = [(0.15, 0.60, "pothole"), (0.35, -0.60, "puddle"), (0.55, 0.60, "oil_slick"), (0.95, -0.60, "pothole")]
DRESSING = [[(0.3, -7.5, "greenery"), (0.7, 7.5, "fence")], [(0.3, -7.5, "billboard"), (0.7, 7.5, "street_lights")]]
PEDS = ["ped_commuter", "ped_tourist", "ped_dockworker"]


def chunk_yaml(i):
    turn, stops = CHUNKS[i]
    lines = ["# Stage 4, %s, chunk %d (authored by Tools/Routes/author_stage4_route.py for K05; PROVISIONAL; edit freely)" % (ROUTE, i),
             "id: s4f_c%02d" % i, "stage: 4"]
    if i == 0:
        lines += ["start: [0, 0, 0]", "heading_degrees: 0"]
    lines += ["generate:", "  kind: " + ("arc" if turn else "straight")]
    if turn:
        lines.append("  turn_degrees: %d" % turn)
    lines.append("stops: [%s]" % ", ".join(str(s) for s in stops))
    return "\n".join(lines) + "\n"


def spawn_yaml(i):
    stops = CHUNKS[i][1]
    out = ["# Spawn table for s4f_c%02d (K05, authored by script; PROVISIONAL). Positions: t along chunk, lateral metres (+ = right)." % i,
           "chunk: s4f_c%02d" % i, "half_width: 8", "road_half_width: 4", "lane_center: 0", "lane_half_width: 1.75", "collision: [0, 150]"]
    for t, lat, hook in DRESSING[i % 2]:
        out.append("dressing: [%s, %s, %s]" % (t, lat, hook))
    out.append("spawns:")
    row = "  - {kind: %s, t: %.3f, lateral: %.2f, radius: %.2f, asset: %s}"
    for k, s in enumerate(stops):
        out.append(row % ("stop", s, 5.5, 1.5, "stop_pole" if i % 3 == 0 else "stop_shelter"))
        out.append(row % ("pedestrian", s - 0.04, 6.3, 0.5, PEDS[(i + k) % 3]))
        out.append(row % ("pedestrian", s + 0.04, 5.2, 0.5, PEDS[(i + k + 1) % 3]))
    for t, lat, asset in OBSTACLE_SLOTS[:min(3, 1 + i // 5)]:
        out.append(row % ("obstacle", t, lat, 1.0, asset))
    for t, lat, asset in HAZARD_SLOTS[:min(4, 1 + i // 4)]:
        out.append(row % ("hazard", t, lat, 0.6, asset))
    out.append(row % ("prop", 0.1, -6.8, 0.3, "tree_roadside"))
    out.append(row % ("prop", 0.9, -6.8, 0.3, "lamp_post"))
    return "\n".join(out) + "\n"


def files():
    for i in range(len(CHUNKS)):
        base = "%02d_s4f_c%02d" % (i, i)
        yield os.path.join(DIR, base + ".yaml"), chunk_yaml(i), TEXT_META
        yield os.path.join(DIR, base + ".spawns.yml"), spawn_yaml(i), DEFAULT_META


def main(argv):
    if "--check" in argv:
        bad = [p for p, text, _ in files() if not os.path.exists(p) or open(p, encoding="ascii", newline="").read() != text]
        for p in bad:
            print("differs:", p)
        print("OK" if not bad else "FAIL")
        return 1 if bad else 0
    for d in (STAGE_DIR, DIR):
        os.makedirs(d, exist_ok=True)
        ensure_meta(d, FOLDER_META)
    for p, text, meta in files():
        write(p, text)
        ensure_meta(p, meta)
    baked = os.path.join(DIR, "baked")
    if os.path.isdir(baked):
        ensure_meta(baked, FOLDER_META)
        for name in sorted(os.listdir(baked)):
            if name.endswith(".chunk.yaml"):
                ensure_meta(os.path.join(baked, name), TEXT_META)
    print("wrote %d chunks to %s" % (len(CHUNKS), DIR))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
