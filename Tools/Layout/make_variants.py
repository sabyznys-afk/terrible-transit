"""Derives the 12 m and 18 m comparison layouts from the 14.5 m one, with the same station bays and spacing rules.

python Tools/Layout/make_variants.py
"""
import copy
import json
from pathlib import Path

DIR = Path(__file__).resolve().parents[2] / "Game/Assets/Layout"
BASE = json.loads((DIR / "city_bus_layout.json").read_text(encoding="utf-8"))
ROW_PITCH, JOINT = 0.75, (-3.40, -2.00)


def variant(length, joint=None):
    d = copy.deepcopy(BASE)
    half = round((length - 0.28) / 2, 2)
    delta = round(half - BASE["halfLength"], 2)
    d["name"] = f"City Bus {length} m comparison variant"
    d["bodyLength"], d["halfLength"] = length, half

    def shift(item, by=delta):
        item["z"] = round(item["z"] + by, 3)

    # the front half moves with the front of the bus, the mechanic's end with the rear
    d["solids"] = [s for s in d["solids"] if not s["id"].startswith("wheelbox_rear")]
    for s in d["solids"]:
        shift(s, -delta if s["id"] == "mechanic_panel" else delta)
    for s in d["stations"]:
        by = -delta if s["id"] == "Mechanic" else delta
        shift(s, by)
        s["cz"] = round(s["cz"] + by, 3)
    for item in d["doors"] + [d["hatch"], d["roofWork"]]:
        shift(item)
    d["roofWork"]["cz"] = d["roofWork"]["z"]
    d["roofWalk"]["z0"] = round(d["roofWalk"]["z0"] + delta, 3)
    d["roofWalk"]["z1"] = round(d["roofWalk"]["z1"] + delta, 3)
    d["roofSolids"] = []

    front = BASE["seats"][:9]
    seats = [dict(s) for s in front]
    for s in seats:
        shift(s)
    mechanic = next(s for s in d["stations"] if s["id"] == "Mechanic")
    limit = mechanic["z"] + d["crewRadius"] + 0.15
    z = -2.80 + delta
    while z - d["seatLength"] / 2 >= limit - 1e-6:
        in_joint = joint and z + d["seatLength"] / 2 > joint[0] and z - d["seatLength"] / 2 < joint[1]
        if not in_joint:
            seats += [{"x": x, "z": round(z, 3)} for x in (-0.96, -0.52, 0.955)]
        z -= ROW_PITCH
    d["seats"] = seats
    return d


if __name__ == "__main__":
    out = DIR / "variants"
    out.mkdir(exist_ok=True)
    for name, length, joint in (("city_bus_12m", 12.0, None), ("city_bus_18m", 18.0, JOINT)):
        data = variant(length, joint)
        (out / f"{name}.json").write_text(json.dumps(data, indent=1), encoding="utf-8", newline="\n")
        print(name, "seats", len(data["seats"]))
