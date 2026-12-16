#!/usr/bin/env python3
"""K04: author the Stage 3 route (RouteE_Quarry, 12 chunks + spawn tables + .meta files). Stdlib only.

Usage: python Tools/Routes/author_stage3_route.py [--check]
  default  writes Game/Assets/Routes/Stage3/RouteE_Quarry/* (keeps existing .meta GUIDs; creates missing ones)
  --check  writes nothing; exits 1 if any generated chunk/spawn file differs from disk

Difficulty ramp (higher than Stage 2, which has at most 1 obstacle + 1 hazard per chunk):
  obstacles per chunk = 1 + i // 4  (1..3), hazards per chunk = 1 + i // 3  (1..4), turns up to +-50 degrees.
Turns are capped at +-50 (the Stage 2 RouteD_Ridge envelope, max 100 degree swing at a chunk boundary): BusRouteFollower's
Frenet progress uses the look-ahead curvature, so at a boundary where a 60 degree arc flips into a -60 one the pose
overshoots one tick of travel by a hair (ChaosMonkeyTests seed 24: 0.5104 m > 0.51 m).
Only existing spawn kinds and placeholder asset ids (SpawnAssetRegistry.Placeholder) are used; no new graphics.
"""
import os, sys, uuid

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "Game", "Assets", "Routes"))
STAGE_DIR = os.path.join(ROOT, "Stage3")
ROUTE = "RouteE_Quarry"
DIR = os.path.join(STAGE_DIR, ROUTE)

# (generate kind, turn degrees, stops)
CHUNKS = [
    ("arc", 10, [0.4]), ("arc", -30, [0.5]), ("arc", 50, [0.25, 0.75]), ("straight", 0, [0.6]),
    ("arc", -50, [0.4]), ("arc", 45, [0.25, 0.75]), ("arc", -45, [0.6]), ("arc", 50, [0.4]),
    ("arc", -50, [0.25, 0.75]), ("arc", 30, [0.5]), ("arc", -45, [0.4]), ("straight", 0, [0.6]),
]
OBSTACLE_SLOTS = [(0.20, -3.20, "rock_slide"), (0.45, 3.20, "van_parked"), (0.85, -3.20, "crate_stack")]
HAZARD_SLOTS = [(0.15, 0.60, "pothole"), (0.35, -0.60, "puddle"), (0.55, 0.60, "oil_slick"), (0.95, -0.60, "pothole")]
DRESSING = [[(0.3, -7.5, "cliff"), (0.7, 7.5, "fence")], [(0.3, -7.5, "billboard"), (0.7, 7.5, "greenery")]]
PEDS = ["ped_commuter", "ped_dockworker", "ped_tourist"]

TEXT_META = "fileFormatVersion: 2\nguid: {g}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
DEFAULT_META = "fileFormatVersion: 2\nguid: {g}\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
FOLDER_META = "fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def chunk_yaml(i):
    kind, turn, stops = CHUNKS[i]
    lines = ["# Stage 3, %s, chunk %d (authored by Tools/Routes/author_stage3_route.py for K04; edit freely)" % (ROUTE, i),
             "id: s3e_c%02d" % i, "stage: 3"]
    if i == 0:
        lines += ["start: [0, 0, 0]", "heading_degrees: 0"]
    lines += ["generate:", "  kind: " + kind]
    if kind == "arc":
        lines.append("  turn_degrees: %d" % turn)
    lines.append("stops: [%s]" % ", ".join(str(s) for s in stops))
    return "\n".join(lines) + "\n"


def spawn_yaml(i):
    _, _, stops = CHUNKS[i]
    out = ["# Spawn table for s3e_c%02d (K04, authored by script; edit freely). Positions: t along chunk, lateral metres (+ = right)." % i,
           "chunk: s3e_c%02d" % i, "half_width: 8", "road_half_width: 4", "lane_center: 0", "lane_half_width: 1.75", "collision: [0, 150]"]
    for t, lat, hook in DRESSING[i % 2]:
        out.append("dressing: [%s, %s, %s]" % (t, lat, hook))
    out.append("spawns:")
    row = "  - {kind: %s, t: %.3f, lateral: %.2f, radius: %.2f, asset: %s}"
    for k, s in enumerate(stops):
        out.append(row % ("stop", s, 5.5, 1.5, "stop_pole" if i % 3 == 0 else "stop_shelter"))
        out.append(row % ("pedestrian", s - 0.04, 6.3, 0.5, PEDS[(i + k) % 3]))
        out.append(row % ("pedestrian", s + 0.04, 5.2, 0.5, PEDS[(i + k + 1) % 3]))
    for t, lat, asset in OBSTACLE_SLOTS[:1 + i // 4]:
        out.append(row % ("obstacle", t, lat, 1.0, asset))
    for t, lat, asset in HAZARD_SLOTS[:1 + i // 3]:
        out.append(row % ("hazard", t, lat, 0.6, asset))
    out.append(row % ("prop", 0.1, -6.8, 0.3, "tree_roadside"))
    out.append(row % ("prop", 0.9, -6.8, 0.3, "lamp_post"))
    return "\n".join(out) + "\n"


def files():
    for i in range(len(CHUNKS)):
        base = "%02d_s3e_c%02d" % (i, i)
        yield os.path.join(DIR, base + ".yaml"), chunk_yaml(i), TEXT_META
        yield os.path.join(DIR, base + ".spawns.yml"), spawn_yaml(i), DEFAULT_META


def write(path, text):
    with open(path, "w", encoding="ascii", newline="\n") as f:
        f.write(text)


def ensure_meta(path, template):
    meta = path + ".meta"
    if not os.path.exists(meta):
        write(meta, template.format(g=uuid.uuid4().hex))


def main(argv):
    check = "--check" in argv
    if check:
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
    print("wrote %d chunks to %s" % (len(CHUNKS), DIR))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
