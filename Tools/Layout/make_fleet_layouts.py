"""Builds the layouts of the fleet expansion buses (the greybox "recipes": data only, no art).

python Tools/Layout/make_fleet_layouts.py

  hopper_bus_layout.json       9.2 m x 2.32 m narrow urban midibus, derived from the minibus body
  heritage_bus_layout.json     10.6 m x 2.45 m older-generation high-floor bus (three steps at the doors)
  articulated_bus_layout.json  18 m articulated bus, derived from the city bus, completing variants/city_bus_18m.json

Stations and consoles move with the end of the bus they belong to; seats and standing places are placed by rule and
checked by Tests/Fleet.DotNet with the same walking simulation the game uses. All dimensions are ASSUMED game values.
"""
import copy
import json
import math
from pathlib import Path

DIR = Path(__file__).resolve().parents[2] / "Game/Assets/Layout"
FRONT_SIDE = 0.3            # items further from the centre line than this move in or out with the wall


def load(name):
    return json.loads((DIR / f"{name}_layout.json").read_text(encoding="utf-8"))


def r3(v):
    return round(v + 0.0, 3)


def narrow(x, delta):
    return r3(x - math.copysign(delta, x)) if abs(x) > FRONT_SIDE else x


def reshape(d, name, length, width, shift, dx=0.0, dy=0.0):
    """shift(z) -> metres to move an item standing at z; dx: how much each wall moves inwards; dy: change of floor height."""
    d["name"], d["bodyLength"], d["bodyWidth"] = name, length, width
    d["halfLength"], d["halfWidth"] = r3((length - 0.28) / 2), r3((width - 0.19) / 2)
    for key in ("floorY", "ceilingY", "roofY", "bodyHeight"):
        d[key] = r3(d[key] + dy)
    for part in d["solids"]:
        by = shift(part["z"])
        part["x"], part["y"], part["z"] = narrow(part["x"], dx), r3(part["y"] + dy), r3(part["z"] + by)
    for s in d["stations"]:
        by = shift(s["z"])
        s["x"], s["cx"] = narrow(s["x"], dx), narrow(s["cx"], dx)
        s["y"], s["cy"] = r3(s["y"] + dy), r3(s["cy"] + dy)
        s["z"], s["cz"] = r3(s["z"] + by), r3(s["cz"] + by)
    for door in d["doors"]:
        door["z"] = r3(door["z"] + shift(door["z"]))
    by = shift(d["hatch"]["z"])
    d["hatch"] = {"x": narrow(d["hatch"]["x"], dx), "z": r3(d["hatch"]["z"] + by), "size": d["hatch"]["size"]}
    w = d["roofWalk"]
    w.update(x0=narrow(w["x0"], dx), x1=narrow(w["x1"], dx), z0=r3(w["z0"] + by), z1=r3(w["z1"] + by))
    work = d["roofWork"]
    work.update(z=r3(work["z"] + by), cz=r3(work["cz"] + by), cy=r3(work["cy"] + dy))
    return d


def keep_aisle(d, base, dx):
    """A narrower body keeps the aisle of the one it comes from: the furniture along the walls gets shallower by dx and the
    stations stay as far from the centre line. Stations moved in with the walls leave no way past two standing colleagues."""
    for part in d["solids"]:
        if part["kind"] != "dashboard" and abs(part["x"]) > FRONT_SIDE and part["w"] < 0.5:
            part["w"] = r3(part["w"] - dx)
            part["x"] = r3(part["x"] + math.copysign(dx / 2, part["x"]))
    at = {s["id"]: s for s in base["stations"]}
    for s in d["stations"]:
        s["x"] = at[s["id"]]["x"]


def roof(d, rack_z, rack_length, hvac_z, pod_z):
    y = d["roofY"]
    d["roofSolids"] = [
        {"id": "luggage_rack", "kind": "rack", "x": -0.73, "y": r3(y + 0.15), "z": rack_z, "w": 0.55, "h": 0.3, "l": rack_length},
        {"id": "rack_rail", "kind": "rail", "x": -0.42, "y": r3(y + 0.73), "z": rack_z, "w": 0.08, "h": 0.08, "l": rack_length},
        {"id": "hvac_rear", "kind": "hvac", "x": 0.0, "y": r3(y + 0.1), "z": hvac_z, "w": 1.6, "h": 0.2, "l": 1.1},
        {"id": "pod_front", "kind": "hvac", "x": 0.0, "y": r3(y + 0.065), "z": pod_z, "w": 1.6, "h": 0.13, "l": 1.2},
    ]


def rails(d, rail_x, z0, z1, posts):
    """Grab poles beside every doorway, two ceiling rails and the posts that hang them."""
    floor, ceiling, y = d["floorY"], d["ceilingY"], r3(d["floorY"] + 1.84)
    wall = r3(d["halfWidth"] - 0.06)
    poles = []
    for door in d["doors"]:
        for side in (-1, 1):
            z = r3(door["z"] + side * (door["width"] / 2 + 0.05))
            if abs(z) < d["halfLength"] - 0.05:
                poles.append({"x": wall, "z": z, "y0": floor, "y1": ceiling, "r": 0.024})
    for x in (-rail_x, rail_x):
        for z in (z0, z1):
            poles.append({"x": x, "z": z, "y0": y, "y1": ceiling, "r": 0.023})
        for z in posts:
            poles.append({"x": x, "z": z, "y0": y, "y1": ceiling, "r": 0.018})
    d["poles"] = poles
    d["rails"] = [{"x": x, "y": y, "z0": z0, "z1": z1, "r": 0.023} for x in (-rail_x, rail_x)]


def box_distance(x, z, cx, cz, w, l):
    return math.hypot(max(0.0, abs(x - cx) - w / 2), max(0.0, abs(z - cz) - l / 2))


def seat_fits(d, seats, x, z):
    w, l = d["seatWidth"], d["seatLength"]
    if abs(x) + w / 2 > d["halfWidth"] + 1e-6 or abs(z) + l / 2 > d["halfLength"] + 1e-6:
        return False
    if any(abs(x - s["x"]) < w - 1e-6 and abs(z - s["z"]) < l - 1e-6 for s in seats):
        return False
    if x > 0 and any(abs(z - door["z"]) < (door["width"] + l) / 2 for door in d["doors"]):
        return False
    for part in d["solids"]:
        if part["kind"] == "wheelbox":          # seats stand on the wheel boxes
            continue
        if abs(x - part["x"]) < (w + part["w"]) / 2 - 1e-6 and abs(z - part["z"]) < (l + part["l"]) / 2 - 1e-6:
            return False
    return all(box_distance(s["x"], s["z"], x, z, w, l) >= d["crewRadius"] + 0.005 for s in d["stations"])


def place_seats(d, count, columns, front, pitch, keep_out=None):
    """Rows from front to back; columns is a list of (x, frontmost z of that column)."""
    seats = []
    z = front
    while z >= -d["halfLength"] and len(seats) < count:
        for x, start in columns:
            if len(seats) >= count or z > start:
                continue
            if keep_out and z + d["seatLength"] / 2 > keep_out[0] and z - d["seatLength"] / 2 < keep_out[1]:
                continue
            if seat_fits(d, seats, x, r3(z)):
                seats.append({"x": x, "z": r3(z)})
        z = round(z - 0.05, 3) if not any(abs(s["z"] - z) < 1e-6 for s in seats) else round(z - pitch, 3)
    for i in range(int(2 * d["halfLength"] / 0.01) + 1):    # the rows left some out: fill single places from the back
        for x, start in columns:
            z = r3(-d["halfLength"] + 0.01 * i)
            if len(seats) < count and z <= start and not keep_out and seat_fits(d, seats, x, z):
                seats.append({"x": x, "z": z})
    if len(seats) < count:
        raise SystemExit(f"{d['name']}: only {len(seats)} of {count} seats fit")
    for s in seats:                         # exactly at a doorway's edge reads as inside it in single precision
        for door in d["doors"]:
            if s["x"] > 0 and abs(abs(s["z"] - door["z"]) - (door["width"] + d["seatLength"]) / 2) < 1e-6:
                s["z"] = r3(s["z"] + (0.001 if s["z"] > door["z"] else -0.001))
    d["seats"] = seats


def standing_fits(d, spots, x, z):
    r = d["passengerRadius"]
    if abs(x) + r > d["halfWidth"] or abs(z) + r > d["halfLength"]:
        return False
    if any(math.hypot(x - a["x"], z - a["z"]) < 2 * r for a in spots):
        return False
    if any(math.hypot(x - s["x"], z - s["z"]) < r + d["crewRadius"] + 0.01 for s in d["stations"]):
        return False
    if any(box_distance(x, z, p["x"], p["z"], p["w"], p["l"]) < r for p in d["solids"]):
        return False
    if any(box_distance(x, z, s["x"], s["z"], d["seatWidth"], d["seatLength"]) < r for s in d["seats"]):
        return False
    return not any(x > 0.4 and abs(z - door["z"]) < door["width"] / 2 + r for door in d["doors"])


def place_standing(d, count):
    """Against a wall before the middle of the aisle, and near a door first."""
    hw, hl = d["halfWidth"], d["halfLength"]
    grid = [(r3(-hw + 0.23 + 0.05 * i), r3(-hl + 0.25 + 0.05 * j))
            for i in range(int((2 * hw - 0.46) / 0.05) + 1) for j in range(int((2 * hl - 0.5) / 0.05) + 1)]
    grid.sort(key=lambda p: (-round(abs(p[0]), 1), min(abs(p[1] - door["z"]) for door in d["doors"]), p[1], p[0]))
    spots = []
    for x, z in grid:
        if len(spots) < count and standing_fits(d, spots, x, z):
            spots.append({"x": x, "z": z})
    if len(spots) < count:
        raise SystemExit(f"{d['name']}: only {len(spots)} of {count} standing places fit")
    d["standing"] = spots


def hopper():
    d = reshape(copy.deepcopy(load("minibus")), "Narrow urban midibus 9.2 m, eight-station layout", 9.2, 2.32,
                lambda z: 0.5 if z > 0.5 else -0.5, dx=0.065)
    hw = d["halfWidth"]
    keep_aisle(d, load("minibus"), 0.065)
    roof(d, rack_z=-2.95, rack_length=2.4, hvac_z=0.2, pod_z=2.9)
    rails(d, 0.40, -3.45, 2.65, posts=(-2.5, 1.7))
    place_seats(d, 11, [(r3(-hw + 0.225), 9), (r3(hw - 0.225), 9)], front=2.3, pitch=0.55)
    place_standing(d, 7)
    d["axles"] = {"f": 1.9, "r": -2.5}
    return d


def heritage():
    d = reshape(copy.deepcopy(load("regional_coach")), "Older-generation high-floor bus 10.6 m, eight-station layout", 10.6, 2.45,
                lambda z: -0.2 if z > 1.5 else (0.2 if z < -1.5 else 0.0), dx=0.04, dy=-0.06)
    hw = d["halfWidth"]
    for door in d["doors"]:
        door["width"] = 0.9                                     # the narrow folding doors of the period
    roof(d, rack_z=-2.6, rack_length=2.4, hvac_z=-0.25, pod_z=3.9)
    rails(d, 0.42, -4.0, 3.1, posts=(-2.8, -0.95, 1.7))
    # one seat a side: a pair beside the rear stations left no way past a standing colleague
    place_seats(d, 18, [(r3(-hw + 0.225), 9), (r3(hw - 0.225), 9)], front=3.0, pitch=0.52)
    place_standing(d, 6)
    d["axles"] = {"f": 2.7, "r": -2.8}
    return d


# the articulated bus: the hitch, the bellows either side of it (no seats there) and the three axles
HITCH_Z, BELLOWS = -1.65, (-2.35, -0.95)
ARTIC_AXLES = {"f": 6.15, "m": 0.25, "r": -5.75}


def articulated():
    base = load("city_bus")
    base["solids"] = [p for p in base["solids"] if not p["id"].startswith("wheelbox_rear")]
    d = reshape(copy.deepcopy(base), "Articulated city bus 18 m, eight-station layout", 18.0, 2.55,
                lambda z: -1.75 if z < -6.0 else 1.75)
    hw = d["halfWidth"]
    solids = {p["id"]: p for p in d["solids"]}
    # the dispatch desk goes to the rear section, ahead of the mechanic
    solids["supervisor_desk"]["z"] = -7.35
    for s in d["stations"]:
        if s["id"] == "Supervisor":
            s["z"] = s["cz"] = -7.35
    for tag, z, length in (("middle", 0.2, 1.0), ("rear", ARTIC_AXLES["r"], 1.2)):
        for side, x in (("left", -0.96), ("right", 0.96)):
            d["solids"].append({"id": f"wheelbox_{tag}_{side}", "kind": "wheelbox", "x": x, "y": 0.62, "z": z, "w": 0.44, "h": 0.48, "l": length})
    d["doors"].append({"id": "rear", "z": -4.0, "width": 1.3})
    # the walkable roof is the front section only
    d["roofWalk"].update(z0=-0.85, z1=1.4)
    d["roofWork"].update(z=-0.2, cz=-0.2)
    roof(d, rack_z=-0.05, rack_length=1.6, hvac_z=-7.8, pod_z=5.5)
    d["roofSolids"][0].update(x=-0.775, w=0.65)
    rails(d, 0.46, -7.85, 7.05, posts=(-6.2, -5.0, -3.0, 0.45, 3.65, 5.25))
    d["poles"] = [p for p in d["poles"] if not BELLOWS[0] < p["z"] < BELLOWS[1]]
    d["rails"] = [{"x": x, "y": 2.22, "z0": z0, "z1": z1, "r": 0.023}
                  for x in (-0.46, 0.46) for z0, z1 in ((-7.85, BELLOWS[0]), (BELLOWS[1], 7.05))]
    for x in (-0.46, 0.46):
        for z in BELLOWS:
            d["poles"].append({"x": x, "z": z, "y0": 2.22, "y1": 2.69, "r": 0.023})
    place_seats(d, 38, [(r3(-hw + 0.225), 9), (r3(hw - 0.225), 9), (r3(-hw + 0.675), -2.4)], front=6.0, pitch=0.55, keep_out=BELLOWS)
    place_standing(d, 18)
    d["axles"] = ARTIC_AXLES
    d["joint"] = {"hitchZ": HITCH_Z, "z0": BELLOWS[0], "z1": BELLOWS[1]}
    return d


BUSES = {"hopper_bus": hopper, "heritage_bus": heritage, "articulated_bus": articulated}

if __name__ == "__main__":
    for name, make in BUSES.items():
        data = make()
        (DIR / f"{name}_layout.json").write_text(json.dumps(data, indent=1) + "\n", encoding="utf-8", newline="\n")
        print(name, "seats", len(data["seats"]), "standing", len(data["standing"]))
