#!/usr/bin/env python3
"""Asset budget linter for the buses: triangle, material and file-size budgets as recorded in each asset's manifest.json.

    python Tools/Validation/asset_budget.py

Exit 0: every bus is inside its budget and its files match the manifest.  Exit 1: something is over, stale or missing.
The triangle budgets are the ones the bus recipe's verify.py fails on (Documentation/ASSET_ACCEPTANCE_CRITERIA.md);
the size budget is PROVISIONAL.
"""
import hashlib
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
BUSES = ("CityBus14", "Minibus", "RegionalCoach", "HighwayCoach", "PartyBus")
TRIANGLES = {"LOD0": 60000, "LOD1": 30000, "LOD2": 12000}
MATERIALS, BYTES = 12, 8 * 1024 * 1024
# the damage models every bus carries (ASSET_PIPELINE_RECIPES/city_bus_14m5/model_damage.py): one per state, plus the two replacement bumpers
DAMAGE_PARTS = ("damage_light", "damage_heavy", "damage_wrecked", "damage_heavy_bumper_rear", "damage_wrecked_bumper_front")
LEVELS = ("", "_LOD1", "_LOD2")


def problems(folder):
    path = folder / "manifest.json"
    if not path.is_file():
        return ["no manifest.json"]
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    found = []
    for level, limit in TRIANGLES.items():
        count = data.get("triangles", {}).get(level)
        if not count or count > limit:
            found.append(f"{level}: {count} triangles, budget {limit}")
    if not 0 < len(data.get("materials", ())) <= MATERIALS:
        found.append(f"materials: {len(data.get('materials', ()))}, budget {MATERIALS}")
    if not data.get("colliders"):
        found.append("no colliders recorded")
    total = 0
    for entry in data.get("files", ()):
        target = folder / entry["file"]
        if not target.is_file():
            found.append(entry["file"] + ": missing")
            continue
        blob = target.read_bytes()
        total += len(blob)
        # a checkout that has not fetched LFS holds pointer files: nothing to compare
        if not blob.startswith(b"version https://git-lfs") and hashlib.sha256(blob).hexdigest() != entry["sha256"]:
            found.append(entry["file"] + ": differs from the manifest")
    if not data.get("files") or total > BYTES:
        found.append(f"files: {total} bytes, budget {BYTES}")
    found += damage_problems(folder, data)
    return found


def damage_problems(folder, data):
    """Every bus has its damage states at every level of detail, and a number plate of its own."""
    found = []
    if not data.get("number_plate"):
        found.append("no number_plate recorded")
    for level, count in (data.get("damage_triangles") or {}).items():
        if not count:
            found.append(f"damage {level}: no triangles")
    if not data.get("damage_triangles"):
        found.append("no damage_triangles recorded")
    fbx = folder / data.get("file", "")
    if fbx.is_file():
        blob = fbx.read_bytes()
        if not blob.startswith(b"version https://git-lfs"):
            for part in DAMAGE_PARTS:
                for level in LEVELS:
                    # the exporter writes a node name as "name\x00\x01Model" in the binary FBX
                    if (part + level).encode() + b"\x00\x01Model" not in blob:
                        found.append(f"{part}{level}: not in the FBX")
    return found


def main():
    bad, plates = 0, {}
    for name in BUSES:
        found = problems(REPO / "Game/Assets/Art/WN" / name)
        manifest = REPO / "Game/Assets/Art/WN" / name / "manifest.json"
        if manifest.is_file():
            plate = json.loads(manifest.read_text(encoding="utf-8-sig")).get("number_plate")
            if plate in plates:
                found.append(f"number plate {plate} is also {plates[plate]}'s")
            plates[plate] = name
        print(f"{name}: {'ok' if not found else '; '.join(found)}")
        bad += bool(found)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
