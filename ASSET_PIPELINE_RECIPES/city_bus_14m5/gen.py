"""Writes city_bus.sculta and collision.sculta from Game/Assets/Layout/city_bus_layout.json.

Every position that matters to play comes from that file, so the model and the tested layout cannot drift apart.
Sculta frame: Z up, front -Y, doors -X.  Unity (x, y, z) -> Sculta (-x, -z, y).
"""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
D = json.loads((REPO / "Game/Assets/Layout/city_bus_layout.json").read_text(encoding="utf-8"))

HALF_L, HALF_W, BELLY, ROOF = D["bodyLength"] / 2, D["bodyWidth"] / 2, 0.28, D["roofY"]
IN_W, IN_L, FLOOR, CEIL = D["halfWidth"], D["halfLength"], D["floorY"], D["ceilingY"]
WHEEL_R, AXLES = 0.40, {"f": 4.40, "m": -3.95, "r": -5.20}   # radius chosen so the rear wheel boxes stay under the seat cushions
ROLE = {"Driver": ("role_white", (0.96, 0.945, 0.90)), "Navigator": ("role_orange", (0.95, 0.53, 0.17)),
        "Conductor": ("role_gold", (0.96, 0.77, 0.09)), "DoorOperator": ("role_green", (0.27, 0.70, 0.35)),
        "Mechanic": ("role_seagreen", (0.12, 0.65, 0.63)), "RoofOperator": ("role_blue", (0.30, 0.49, 0.94)),
        "Entertainer": ("role_violet", (0.64, 0.36, 0.84)), "Supervisor": ("role_pink", (0.93, 0.44, 0.69))}
# name: (colour sRGB-as-authored, extra mat() arguments)
MATS = {
    "teal": ((0.02, 0.46, 0.50), ""), "amber": ((0.98, 0.65, 0.08), ""), "white": ((0.93, 0.93, 0.90), ""),
    "dark": ((0.15, 0.16, 0.18), ""), "black": ((0.06, 0.065, 0.075), ""), "floor": ((0.25, 0.27, 0.31), ""),
    "yellow": ((0.96, 0.74, 0.05), ""), "metal": ((0.70, 0.73, 0.77), ""), "red": ((0.85, 0.12, 0.08), ""),
    "tan": ((0.72, 0.52, 0.32), ""), "plum": ((0.45, 0.22, 0.42), ""), "navy": ((0.12, 0.22, 0.45), ""),
    "glass": ((0.42, 0.56, 0.62), ", alpha=0.28, double_sided=true"),
    "lamp": ((0.98, 0.96, 0.86), ", emissive=(0.85,0.82,0.68)"), "blink": ((1.0, 0.55, 0.03), ", emissive=(0.5,0.22,0.0)"),
    "tail": ((0.85, 0.03, 0.02), ", emissive=(0.5,0.0,0.0)"), "sign": ((1.0, 0.66, 0.05), ", emissive=(1.0,0.55,0.0)"),
    "screen": ((0.15, 0.75, 0.65), ", emissive=(0.1,0.55,0.45)"),
}
MATS.update({name: (colour, "") for name, colour in ROLE.values()})


def n(v):
    return f"{v:.4f}".rstrip("0").rstrip(".") or "0"


def m(name, expr):
    return f"m_{name}({expr})"


def box(x, y, z, w, h, l, r=0.0, edges="sharp", segs=2):
    """Box given by its Unity centre and Unity size (width, height, length), edges rounded by r."""
    s = f"box({n(w)},{n(l)},{n(h)})"
    r = min(r, 0.45 * min(w, h, l))
    if r > 0.004:
        s += f" | bevel({edges}, {n(r)}, segs={segs})"
    return f"({s} | move({n(-x)},{n(-z)},{n(y)}))"


def span(x0, x1, y0, y1, z0, z1, r=0.0):
    return box((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, r)


def cyl(x, y, z, r, h, axis="y", segs=12):
    """Cylinder with a Unity axis: x across, y up, z along the bus."""
    a = {"x": "x", "y": "z", "z": "y"}[axis]
    return f"cyl({n(r)},{n(h)}, axis={a}, at=({n(-x)},{n(-z)},{n(y)}), segs={segs})"


def ball(x, y, z, r, segs=12):
    return f"(sphere({n(r)}, segs={segs}, rings={segs // 2}) | move({n(-x)},{n(-z)},{n(y)}))"


def pivot(x, y, z):
    return f" | pivot(({n(-x)},{n(-z)},{n(y)}))"


def parts(items):
    """Join (material, expr) pairs into one named part."""
    first = m(*items[0])
    return first + "".join(f" | add({m(*i)})" for i in items[1:])


SEGMENTS = {1: "bc", 2: "abged", 3: "abgcd", 4: "fgbc", 5: "afgcd", 6: "afgedc", 7: "abc", 8: "abcdefg"}


def digit(value, x, y, z, face):
    """Seven-segment numeral of our own boxes on a plate. face: 'x' (side wall) or 'z' (end wall)."""
    w, h, t = 0.07, 0.12, 0.022
    place = {"a": (0, h / 2, w, t), "g": (0, 0, w, t), "d": (0, -h / 2, w, t), "b": (w / 2, h / 4, t, h / 2),
             "c": (w / 2, -h / 4, t, h / 2), "f": (-w / 2, h / 4, t, h / 2), "e": (-w / 2, -h / 4, t, h / 2)}
    out = []
    for s in SEGMENTS[value]:
        dx, dy, sw, sh = place[s]
        if face == "x":   # reading direction runs along the bus; mirrored per side so it reads from the aisle
            sign = 1 if x < 0 else -1
            out.append(box(x, y + dy, z + sign * dx, 0.012, sh, sw))
        else:
            out.append(box(x - dx if face == "-z" else x + dx, y + dy, z, sw, sh, 0.012))
    return "[" + ", ".join(out) + "]"


def solids():
    return {s["id"]: s for s in D["solids"]}


def station(i):
    return next(s for s in D["stations"] if s["id"] == i)


# ------------------------------------------------------------------ shell
def shell():
    L = ["# --- materials ---"]
    for name, (c, extra) in MATS.items():
        L.append(f'def m_{name}(g) = g | mat("tt_{name}", color=({c[0]},{c[1]},{c[2]}), roughness=0.6{extra})')
    height = ROOF - BELLY
    L += ["# --- body ---",
          f"_outer = box({n(2 * HALF_W)},{n(2 * HALF_L)},{n(height)}) | bevel(vertical, 0.36, segs=4) | bevel(top_rim, 0.20, segs=4) | move(0,0,{n(BELLY + height / 2)})",
          f"_inner = box({n(2 * IN_W)},{n(2 * IN_L)},{n(CEIL - FLOOR + 0.04)}) | bevel(vertical, 0.18, segs=3) | move(0,0,{n((CEIL + FLOOR - 0.04) / 2)})"]
    kerb = [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 0.55), (2.05, 3.7), (3.8, 5.4)]
    other = [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 1.4), (1.5, 3.1), (3.2, 4.8), (4.9, 6.5)]
    cuts, panes = [], {"left": [], "right": []}
    for side, x, spans in (("right", HALF_W, kerb), ("left", -HALF_W, other)):
        for z0, z1 in spans:
            cuts.append(box(x, 1.80, (z0 + z1) / 2, 0.5, 1.10, z1 - z0, 0.10, "sharp", 1))
            panes[side].append(box(x - 0.045 * (1 if x > 0 else -1), 1.80, (z0 + z1) / 2, 0.012, 1.14, z1 - z0 + 0.04))
    for door in D["doors"]:
        cuts.append(box(HALF_W, FLOOR + D["doorHeight"] / 2, door["z"], 0.6, D["doorHeight"], door["width"]))
    cuts.append(box(0, 1.775, HALF_L, 2.18, 1.35, 0.9, 0.16, "sharp", 2))          # windscreen
    cuts.append(box(0, 2.22, -HALF_L, 1.80, 0.46, 0.9, 0.12, "sharp", 2))          # rear window, above the mechanic's panel
    arches = [cyl(sx * 1.125, WHEEL_R, z, WHEEL_R + 0.07, 0.56, "x", 28) for z in AXLES.values() for sx in (-1, 1)]
    hatch = D["hatch"]
    cuts.append(box(hatch["x"], (CEIL + ROOF) / 2, hatch["z"], hatch["size"], 0.7, hatch["size"]))
    L += [f"_open = [{', '.join(cuts)}]", f"_arch = [{', '.join(arches)}]",
          "_shell = _outer | cut(_inner) | cut(_open) | cut(_arch)",
          f"_band_s = [{box(HALF_W, 1.80, -0.35, 0.5, 1.28, 13.5)}, {box(-HALF_W, 1.80, -0.35, 0.5, 1.28, 13.5)}]",
          f"_band = {box(0, 1.90, HALF_L, 2.9, 1.80, 0.9)} | add(_band_s)",
          f'body_lower = m_teal(_shell | intersect(box(3.0,16,0.72, at=(0,0,{n(0.98 - 0.36)})))) | smooth(35)',
          'body_stripe = m_amber(_shell | intersect(box(3.0,16,0.12, at=(0,0,1.04))))',
          'body_upper = m_white(_shell | intersect(box(3.0,16,1.9, at=(0,0,2.05))) | cut(_band)) | smooth(35)',
          'body_window_band = m_black(_shell | intersect(box(3.0,16,1.9, at=(0,0,2.05))) | intersect(_band)) | smooth(35)',
          "_core = _inner | scale(0.985,0.999,1.0) | move(0,0,-0.012)",
          f"interior_lining = m_white(_inner | cut(_core) | cut(_open) | cut(_arch) | intersect(box(3.0,16,{n(CEIL - FLOOR - 0.05)}, at=(0,0,{n((CEIL + FLOOR + 0.05) / 2)}))))",
          "# --- glass ---",
          f"glass_side_right = m_glass([{', '.join(panes['right'])}])",
          f"glass_side_left = m_glass([{', '.join(panes['left'])}])",
          f"glass_windscreen = m_glass({box(0, 1.775, HALF_L - 0.05, 2.20, 1.37, 0.012)})",
          f"glass_rear = m_glass({box(0, 2.22, -HALF_L + 0.05, 1.82, 0.48, 0.012)})"]
    return L


def doors():
    L = ["# --- doors: two leaves each, pivot on the outer hinge edge; ramp at the middle door ---"]
    x, top = HALF_W - 0.040, FLOOR + D["doorHeight"]
    for door in D["doors"]:
        half = door["width"] / 2
        for leaf, direction in (("a", 1), ("b", -1)):
            zc = door["z"] + direction * half / 2
            name = f"door_{door['id']}_leaf_{leaf}"
            frame = f"m_teal({box(x, (FLOOR + top) / 2, zc, 0.045, top - FLOOR - 0.04, half - 0.006, 0.015)}) | cut({box(x, 1.62, zc, 0.2, 1.50, half - 0.16, 0.08)})"
            glass = f"m_glass({box(x, 1.62, zc, 0.012, 1.52, half - 0.14)})"
            handle = f"m_yellow({cyl(x - 0.055, 1.30, door['z'] + direction * 0.09, 0.022, 0.70)})"
            L.append(f"{name} = {frame} | add({glass}) | add({handle}){pivot(x, FLOOR, door['z'] + direction * half)}")
    mid = D["doors"][1]
    L.append(f"ramp_middle = m_dark({box(0.93, FLOOR - 0.02, mid['z'], 0.46, 0.03, 1.10, 0.008)}) | add(m_yellow({box(1.14, FLOOR - 0.004, mid['z'], 0.04, 0.012, 1.10)})){pivot(1.17, FLOOR, mid['z'])}")
    return L


def wheels():
    k = WHEEL_R / 0.50
    L = ["# --- wheels: pivot on the axle ---",
         "_tyre0 = revolve([(0.30,-0.135),(0.44,-0.150),(0.484,-0.126),(0.50,-0.092),(0.50,0.092),(0.484,0.126),(0.44,0.150),(0.30,0.135)], segs=28) | cut(cyl(0.315,0.6, segs=28))",
         "_rim0 = revolve([(0.0,-0.11),(0.318,-0.11),(0.322,0.11),(0.33,0.138),(0.30,0.142),(0.285,0.10),(0.20,0.055),(0.145,0.065),(0.13,0.12),(0.075,0.135),(0.0,0.135)], segs=28) | cut([cyl(0.048,0.5, at=(0.222*cos(i*pi/3),0.222*sin(i*pi/3),0), segs=10) for i in range(6)])"]
    for axle, z in AXLES.items():
        for side, sx, ry in (("l", -1, 90), ("r", 1, -90)):
            x = sx * 1.09
            for part, proto, mat in (("tyre", "_tyre0", "black"), ("rim", "_rim0", "metal")):
                # side 'l' is the driver side (Unity -x), as in the 12 m recipe
                L.append(f"wheel_{axle}{side}_{part} = m_{mat}({proto}) | scale({n(k)},{n(k)},1.0) | rot(0,{ry},0) | move({n(-x)},{n(-z)},{n(WHEEL_R)}) | smooth(40){pivot(x, WHEEL_R, z)}")
    ring = f"_ring = pipe({n(WHEEL_R + 0.13)},{n(WHEEL_R + 0.065)},0.02, segs=28) | rot(0,90,0) | cut(box(0.2,1.3,0.6, at=(0,0,-0.46)))"
    trims = [f"_ring | move({n(-sx * (HALF_W - 0.002))},{n(-z)},{n(WHEEL_R)})" for z in AXLES.values() for sx in (-1, 1)]
    L += [ring, f"wheel_arch_trims = m_dark([{', '.join(trims)}])"]
    return L


def exterior():
    f, r = HALF_L, -HALF_L
    L = ["# --- bumpers, lamps, signs, mirrors ---",
         f"bumper_front = m_dark({box(0, 0.48, f - 0.08, 2.48, 0.36, 0.30, 0.13, 'sharp', 3)} | cut(_outer)) | smooth(35)",
         f"bumper_rear = m_dark({box(0, 0.48, r + 0.08, 2.48, 0.36, 0.30, 0.13, 'sharp', 3)} | cut(_outer)) | smooth(35)",
         f"front_grille = m_black({box(0, 0.84, f + 0.004, 0.90, 0.18, 0.03, 0.012)})",
         "rear_engine_grille = m_black([" + ", ".join(box(0, 0.80 + i * 0.09, r - 0.006, 1.30, 0.045, 0.03, 0.012) for i in range(5)) + "])",
         f"number_plate_front = m_white({box(0, 0.50, f + 0.085, 0.52, 0.12, 0.012)})",
         f"number_plate_rear = m_white({box(0, 0.50, r - 0.085, 0.52, 0.12, 0.012)})"]
    for side, x in (("left", -0.78), ("right", 0.78)):
        L.append(f"headlight_{side} = " + parts([("black", box(x, 0.84, f - 0.01, 0.42, 0.22, 0.07, 0.03)),
                                                  ("lamp", cyl(x, 0.84, f + 0.025, 0.075, 0.035, "z", 20)),
                                                  ("blink", box(x + (0.15 if x > 0 else -0.15), 0.84, f + 0.025, 0.07, 0.12, 0.03, 0.012))]))
        L.append(f"tail_light_{side} = " + parts([("black", box(x * 1.2, 1.05, r + 0.01, 0.19, 0.62, 0.07, 0.03)),
                                                   ("tail", box(x * 1.2, 0.93, r - 0.025, 0.12, 0.28, 0.03, 0.012)),
                                                   ("blink", box(x * 1.2, 1.19, r - 0.025, 0.12, 0.14, 0.03, 0.012))]))
    # our own polygon lettering, copied from the 12 m recipe (no engine font)
    old = (HERE.parent / "bus" / "bus.sculta").read_text(encoding="utf-8").splitlines()
    L += [x for x in old if x.startswith("_dest_text") or x.startswith("_route_text")]
    L += [f"destination_sign_front = m_black({box(0, 2.56, f - 0.06, 1.72, 0.23, 0.07, 0.02)}) | add(m_sign(union(_dest_text) | rot(90,0,0) | move(0,{n(-(f - 0.022))},2.56)))",
          f"route_number_rear = m_black({box(0, 2.62, r + 0.03, 0.44, 0.20, 0.07, 0.02)}) | add(m_sign(union(_route_text) | rot(90,0,180) | move(0,{n(f + 0.008)},2.62)))"]
    for side, s in (("left", 1), ("right", -1)):
        L.append(f"mirror_{side} = m_black(tube([({n(s * 1.19)},{n(-f + 0.30)},2.62),({n(s * 1.40)},{n(-f - 0.06)},2.64),({n(s * 1.43)},{n(-f - 0.19)},2.46),({n(s * 1.43)},{n(-f - 0.20)},2.34)], r=0.028)) "
                 f"| add(m_teal(box(0.19,0.14,0.50, at=({n(s * 1.43)},{n(-f - 0.20)},2.12)) | bevel(sharp, 0.055, segs=2))) | add(m_metal(box(0.14,0.014,0.40, at=({n(s * 1.43)},{n(-f - 0.128)},2.12))))")
    L.append(f"windscreen_wipers = m_black([tube([(0.72,{n(-f - 0.004)},1.06),(0.30,{n(-f + 0.02)},1.66)], r=0.016), tube([(-0.22,{n(-f - 0.004)},1.06),(-0.64,{n(-f + 0.02)},1.66)], r=0.016)])")
    return L


def roof():
    w, h = D["roofWalk"], D["hatch"]
    top = D["roofY"] + w["rail"]
    posts = [cyl(x, (D["roofY"] + top) / 2, z, 0.025, w["rail"]) for z in (w["z0"], (w["z0"] + w["z1"]) / 2, w["z1"]) for x in (w["x0"] - 0.02, w["x1"] + 0.02)]
    rails = [cyl(w["x0"] - 0.02, top, (w["z0"] + w["z1"]) / 2, 0.025, w["z1"] - w["z0"], "z"),
             cyl(w["x1"] + 0.02, top, (w["z0"] + w["z1"]) / 2, 0.025, w["z1"] - w["z0"], "z"),
             cyl((w["x0"] + w["x1"]) / 2, top, w["z0"], 0.025, w["x1"] - w["x0"] + 0.04, "x")]
    L = ["# --- roof: guard rails, hatch lid, luggage rack and bags, units ---",
         f"roof_guard_rails = m_yellow([{', '.join(posts + rails)}])",
         f"roof_hatch_rim = m_dark({box(h['x'], D['roofY'] + 0.02, h['z'], h['size'] + 0.10, 0.04, h['size'] + 0.10, 0.012)}) | cut({box(h['x'], D['roofY'] + 0.02, h['z'], h['size'], 0.2, h['size'])})",
         f"roof_hatch_lid = m_teal({box(h['x'], D['roofY'] + 0.065, h['z'], h['size'] + 0.06, 0.05, h['size'] + 0.06, 0.02)}) | add(m_yellow({cyl(h['x'], D['roofY'] + 0.11, h['z'] + 0.22, 0.02, 0.30, 'x')})){pivot(h['x'], D['roofY'] + 0.05, h['z'] - h['size'] / 2 - 0.03)}"]
    for s in D["roofSolids"]:
        mat = {"rack": "dark", "rail": "yellow", "hvac": "white"}[s["kind"]]
        if s["kind"] == "rack":
            slats = [box(s["x"], s["y"] - s["h"] / 2 + 0.03, s["z"] - s["l"] / 2 + 0.1 + i * (s["l"] - 0.2) / 6, s["w"], 0.04, 0.10, 0.012) for i in range(7)]
            sides = [box(s["x"] + dx, s["y"] - s["h"] / 2 + 0.09, s["z"], 0.04, 0.10, s["l"], 0.012) for dx in (-s["w"] / 2, s["w"] / 2)]
            L.append(f"roof_luggage_rack = m_dark([{', '.join(slats + sides)}])")
        elif s["kind"] == "rail":
            legs = [cyl(s["x"], (D["roofY"] + s["y"]) / 2, s["z"] + dz, 0.02, s["y"] - D["roofY"]) for dz in (-s["l"] / 2, 0, s["l"] / 2)]
            L.append(f"roof_rack_rail = m_yellow([{cyl(s['x'], s['y'], s['z'], 0.035, s['l'], 'z')}, {', '.join(legs)}])")
        else:
            L.append(f"roof_{s['id']} = m_{mat}({box(s['x'], s['y'], s['z'], s['w'], s['h'], s['l'], 0.08, 'sharp', 3)}) | smooth(35)")
    rack = next(s for s in D["roofSolids"] if s["kind"] == "rack")
    base = rack["y"] - rack["h"] / 2 + 0.05
    for i, (mat, w_, h_, l_) in enumerate((("amber", 0.50, 0.30, 0.55), ("plum", 0.46, 0.38, 0.40), ("navy", 0.52, 0.24, 0.62), ("tan", 0.44, 0.34, 0.45), ("teal", 0.48, 0.28, 0.50))):
        z = rack["z"] - rack["l"] / 2 + 0.34 + i * 0.58
        L.append(f"roof_bag_{i + 1} = " + parts([(mat, box(rack["x"], base + h_ / 2, z, w_, h_, l_, 0.09, "sharp", 3)),
                                                  ("black", box(rack["x"], base + h_ + 0.015, z, 0.14, 0.04, 0.05, 0.012))]) + pivot(rack["x"], base, z))
    return L


def floor_and_seats():
    s = solids()
    boxes = [v for v in s.values() if v["kind"] == "wheelbox" and v["id"] != "conductor_counter"] + [s["conductor_counter"]]
    houses = []
    for v in boxes:
        top = 0.81 if "rear" in v["id"] else v["y"] + v["h"] / 2          # rear boxes carry seat cushions
        houses.append((v, top))
    L = ["# --- floor, wheel boxes, seats, rails ---",
         "_houses = [" + ", ".join(span(v["x"] - v["w"] / 2, v["x"] + v["w"] / 2, FLOOR - 0.02, t, v["z"] - v["l"] / 2, v["z"] + v["l"] / 2, 0.05) for v, t in houses) + "]",
         "wheel_housings = m_dark(union(_houses) | cut(_arch))"]
    sills = [box(1.215, FLOOR - 0.02, d["z"], 0.09, 0.04, d["width"]) for d in D["doors"]]
    L.append(f"floor = m_floor({box(0, FLOOR - 0.02, 0, 2 * IN_W, 0.04, 2 * IN_L)} | add([{', '.join(sills)}]))")
    L.append("door_sill_marks = m_yellow([" + ", ".join(box(1.13, FLOOR + 0.002, d["z"], 0.05, 0.008, d["width"]) for d in D["doors"]) + "])")
    at = ",".join(f"({n(-p['x'])},{n(-p['z'])},{n(FLOOR)})" for p in D["seats"])
    L.append(f'inst(_seat, at=[{at}], name="seat_p")')
    rails = [cyl(sx * 0.46, 2.22, -0.4, 0.022, 11.4, "z") for sx in (-1, 1)]
    struts = [cyl(sx * 0.46, (2.22 + CEIL) / 2, z, 0.018, CEIL - 2.22) for sx in (-1, 1) for z in (-5.9, -3.3, -1.0, 1.9, 4.9)]
    posts = [cyl(1.12, (FLOOR + CEIL) / 2, d["z"] + dz, 0.024, CEIL - FLOOR) for d in D["doors"] for dz in (-d["width"] / 2 - 0.05, d["width"] / 2 + 0.05)]
    L.append(f"grab_rails = m_yellow([{', '.join(rails + struts + posts)}])")
    L.append("ceiling_lights = m_lamp([" + ", ".join(box(sx * 0.70, CEIL - 0.012, -0.2, 0.12, 0.022, 12.6, 0.008) for sx in (-1, 1)) + "])")
    return L


def stations():
    s = solids()
    L = ["# --- the eight crew stations; control_<Station> is the part the player operates ---"]

    def solid(i, mat="dark", r=0.05):
        v = s[i]
        return (mat, box(v["x"], v["y"], v["z"], v["w"], v["h"], v["l"], r, "sharp", 2))

    def c(i):
        st = station(i)
        return st["cx"], st["cy"], st["cz"]

    # 1 driver
    st = station("Driver")
    dd, dk = s["dashboard_driver"], s["dashboard_kerb"]
    L.append("dashboard = " + parts([solid("dashboard_driver", "dark", 0.12), solid("dashboard_kerb", "dark", 0.07),
                                      ("screen", box(dd["x"], dd["y"] + dd["h"] / 2 + 0.03, dd["z"] + 0.05, 0.42, 0.07, 0.10, 0.02)),
                                      ("red", cyl(dd["x"] + 0.34, dd["y"] + dd["h"] / 2 + 0.015, dd["z"] - 0.10, 0.045, 0.04)),
                                      ("amber", cyl(dd["x"] - 0.34, dd["y"] + dd["h"] / 2 + 0.015, dd["z"] - 0.10, 0.045, 0.04))]))
    L.append(f"driver_seat = _driver_seat | move({n(-st['x'])},{n(-(st['z'] - 0.06))},{n(FLOOR)}){pivot(st['x'], FLOOR, st['z'] - 0.06)}")
    x, y, z = c("Driver")
    L.append(f"control_Driver = _steering | scale(1.15,1.15,1.15) | rot(-35,0,0) | move({n(-x)},{n(-z)},{n(y)}){pivot(x, y, z)}")
    L.append(f"steering_column = m_dark(tube([({n(-x)},{n(-(z + 0.30))},0.86),({n(-x)},{n(-(z + 0.012))},{n(y - 0.02)})], r=0.045))")
    pv = s["driver_partition"]
    L.append("driver_partition = " + parts([solid("driver_partition", "teal", 0.015), ("glass", box(pv["x"], 1.84, pv["z"], 0.66, 0.55, 0.012)),
                                             ("yellow", cyl(pv["x"] + pv["w"] / 2, 1.27, pv["z"], 0.022, 1.78))]))
    # 2 navigator: map desk and call-out microphone
    nd, (x, y, z) = s["navigator_desk"], c("Navigator")
    top = nd["y"] + nd["h"] / 2
    L.append("navigator_desk = " + parts([solid("navigator_desk", "dark", 0.03),
                                           ("white", box(nd["x"] - 0.08, top + 0.006, nd["z"], 0.46, 0.012, nd["l"])),
                                           ("amber", box(nd["x"] - 0.16, top + 0.014, nd["z"] + 0.02, 0.22, 0.006, 0.03)),
                                           ("teal", box(nd["x"] + 0.02, top + 0.014, nd["z"] - 0.02, 0.18, 0.006, 0.03))]))
    L.append("control_Navigator = " + parts([("dark", cyl(x, top + 0.02, z + 0.02, 0.035, 0.04)), ("metal", cyl(x, top + 0.05, z + 0.02, 0.016, 0.10)),
                                              ("role_orange", ball(x, top + 0.11, z, 0.055))]) + pivot(x, top, z + 0.02))
    # 3 conductor: fare box with a big crank lever on the wheel-box counter
    cc, (x, y, z) = s["conductor_counter"], c("Conductor")
    top = cc["y"] + cc["h"] / 2
    L.append("fare_box = " + parts([("amber", box(x + 0.16, top + 0.13, z + 0.20, 0.30, 0.26, 0.30, 0.06)), ("black", box(x + 0.16, top + 0.265, z + 0.20, 0.16, 0.012, 0.035)),
                                     ("metal", box(x + 0.10, top + 0.02, z - 0.22, 0.30, 0.04, 0.26, 0.015)), ("tan", box(x + 0.10, top + 0.055, z - 0.22, 0.14, 0.03, 0.10, 0.008))]))
    L.append("control_Conductor = " + parts([("metal", cyl(x + 0.05, (top + y) / 2, z, 0.022, y - top)), ("role_gold", ball(x + 0.05, y + 0.02, z, 0.060))]) + pivot(x + 0.05, top, z))
    # 4 entertainer: radio and karaoke deck, speaker, microphone
    ec, (x, y, z) = s["entertainer_console"], c("Entertainer")
    top, face = ec["y"] + ec["h"] / 2, ec["x"] + ec["w"] / 2
    L.append("entertainer_console = " + parts([solid("entertainer_console", "plum", 0.08), ("screen", box(face + 0.004, 1.18, z, 0.012, 0.14, 0.34)),
                                                ("black", cyl(face + 0.006, 0.78, z - 0.34, 0.17, 0.02, "x", 24)), ("black", cyl(face + 0.006, 0.78, z + 0.34, 0.17, 0.02, "x", 24)),
                                                ("amber", cyl(x - 0.07, top + 0.025, z - 0.30, 0.055, 0.05)), ("amber", cyl(x - 0.07, top + 0.025, z - 0.46, 0.055, 0.05))]))
    L.append("control_Entertainer = " + parts([("metal", cyl(x - 0.04, top + 0.07, z, 0.018, 0.14)), ("role_violet", ball(x, top + 0.15, z, 0.065))]) + pivot(x - 0.04, top, z))
    # 5 door operator: two long levers
    dp, (x, y, z) = s["door_pedestal"], c("DoorOperator")
    top = dp["y"] + dp["h"] / 2
    L.append("door_pedestal = " + parts([solid("door_pedestal", "dark", 0.07), ("screen", cyl(dp["x"] - dp["w"] / 2 - 0.006, 1.12, z - 0.10, 0.045, 0.02, "x")),
                                          ("amber", cyl(dp["x"] - dp["w"] / 2 - 0.006, 1.12, z + 0.10, 0.045, 0.02, "x"))]))
    levers = []
    for dz in (-0.11, 0.11):
        levers += [("metal", cyl(x + 0.08, top + 0.09, z + dz, 0.022, 0.20)), ("role_green", ball(x + 0.08, top + 0.20, z + dz, 0.060))]
    L.append("control_DoorOperator = " + parts(levers) + pivot(x + 0.08, top, z))
    # 6 roof operator: ladder up to the hatch, pull handle
    lad, (x, y, z) = s["roof_ladder"], c("RoofOperator")
    side = [cyl(lad["x"], (FLOOR + CEIL) / 2, z + dz, 0.025, CEIL - FLOOR) for dz in (-lad["l"] / 2, lad["l"] / 2)]
    rungs = [cyl(lad["x"], FLOOR + 0.28 + i * 0.29, z, 0.020, lad["l"], "z") for i in range(8)]
    L.append(f"roof_access_ladder = m_yellow([{', '.join(side + rungs)}])")
    L.append("control_RoofOperator = " + parts([("role_blue", cyl(x, y, z, 0.035, 0.30, "z")), ("metal", box(x + 0.03, y, z - 0.14, 0.06, 0.04, 0.04)),
                                                 ("metal", box(x + 0.03, y, z + 0.14, 0.06, 0.04, 0.04))]) + pivot(x, y, z))
    # 7 supervisor: dispatch desk, rule cards, rubber stamp
    sd, (x, y, z) = s["supervisor_desk"], c("Supervisor")
    top = sd["y"] + sd["h"] / 2
    cards = [("white", box(x - 0.06, top + 0.012 + i * 0.012, z - 0.30 + i * 0.02, 0.18, 0.012, 0.24)) for i in range(3)]
    L.append("supervisor_desk = " + parts([solid("supervisor_desk", "dark", 0.06), ("screen", box(sd["x"] - 0.12, top + 0.16, z + 0.30, 0.04, 0.26, 0.34, 0.012))] + cards))
    L.append("control_Supervisor = " + parts([("dark", box(x - 0.04, top + 0.03, z, 0.11, 0.05, 0.13, 0.012)), ("metal", cyl(x - 0.04, top + 0.09, z, 0.025, 0.09)),
                                               ("role_pink", ball(x - 0.04, top + 0.16, z, 0.060))]) + pivot(x - 0.04, top, z))
    # 8 mechanic: engine hatch, fuse box, coolant valve wheel
    mp, (x, y, z) = s["mechanic_panel"], c("Mechanic")
    face = mp["z"] + mp["l"] / 2
    switches = [("amber" if i % 3 else "red", box(-0.72 + (i % 4) * 0.10, 1.50 - (i // 4) * 0.14, face + 0.03, 0.05, 0.08, 0.04, 0.012)) for i in range(8)]
    L.append("mechanic_panel = " + parts([solid("mechanic_panel", "dark", 0.05), ("metal", box(0, 0.74, face + 0.008, 1.20, 0.56, 0.025, 0.012)),
                                           ("yellow", cyl(0, 0.94, face + 0.012, 0.022, 0.44, "x")), ("black", box(-0.57, 1.43, face + 0.008, 0.50, 0.38, 0.025, 0.012)),
                                           ("screen", box(0.62, 1.52, face + 0.012, 0.34, 0.20, 0.025, 0.012))] + switches))
    spokes = [("metal", box(x, y, face + 0.05, 0.30, 0.030, 0.030, 0.008)), ("metal", box(x, y, face + 0.05, 0.030, 0.30, 0.030, 0.008))]
    L.append(f"control_Mechanic = m_role_seagreen(torus(0.15,0.028, segs=20, rings=8) | rot(90,0,0) | move({n(-x)},{n(-(face + 0.05))},{n(y)}))"
             + "".join(f" | add({m(*p)})" for p in spokes) + pivot(x, y, face))
    # numbered plates in the role colour, on the wall at each station
    for number, st in enumerate(D["stations"], 1):
        mat = ROLE[st["id"]][0]
        ink = "black"
        if st["id"] == "Mechanic":
            plate, num = box(0.0, 2.02, face - 0.02, 0.22, 0.20, 0.02, 0.008), digit(number, 0.0, 2.02, face - 0.004, "z")
        elif st["id"] == "Driver":
            pz = pv["z"] - 0.03
            plate, num = box(pv["x"], 1.40, pz, 0.22, 0.20, 0.02, 0.008), digit(number, pv["x"], 1.40, pz + 0.016, "z")
        elif st["id"] == "Navigator":
            pz = pv["z"] - 0.03
            plate, num = box(pv["x"], 0.98, pz - 0.0, 0.22, 0.20, 0.02, 0.008), digit(number, pv["x"], 0.98, pz - 0.016, "-z")
        else:
            wall = 1.150 if st["x"] > 0 else -1.150
            plate, num = box(wall, 2.14, st["z"], 0.02, 0.20, 0.22, 0.008), digit(number, wall - 0.016 if wall > 0 else wall + 0.016, 2.14, st["z"], "x")
        L.append(f"station_plate_{st['id']} = m_{mat}({plate}) | add(m_{ink}({num}))")
    return L


def collision():
    """Boxes at the layout's own dimensions: the same shapes the greybox tests walk around."""
    L = ["# generated by gen.py: collision proxies in the layout's dimensions"]
    t = 0.08

    def add(name, expr):
        L.append(f"col_{name} = {expr}")

    add("floor", span(-IN_W, IN_W, FLOOR - 0.10, FLOOR, -IN_L, IN_L))
    h = D["hatch"]
    x0, x1, z0, z1 = h["x"] - h["size"] / 2, h["x"] + h["size"] / 2, h["z"] - h["size"] / 2, h["z"] + h["size"] / 2
    add("roof_back", span(-IN_W, IN_W, CEIL, ROOF, -IN_L, z0))
    add("roof_front", span(-IN_W, IN_W, CEIL, ROOF, z1, IN_L))
    add("roof_left", span(-IN_W, x0, CEIL, ROOF, z0, z1))
    add("roof_right", span(x1, IN_W, CEIL, ROOF, z0, z1))
    add("wall_left", span(-IN_W - t, -IN_W, FLOOR, CEIL, -IN_L, IN_L))
    edge = -IN_L
    for i, d in enumerate(sorted(D["doors"], key=lambda d: d["z"])):
        a, b = d["z"] - d["width"] / 2, d["z"] + d["width"] / 2
        add(f"wall_right_{i}", span(IN_W, IN_W + t, FLOOR, CEIL, edge, a))
        add(f"header_{d['id']}", span(IN_W, IN_W + t, FLOOR + D["doorHeight"], CEIL, a, b))
        edge = b
    add("wall_right_end", span(IN_W, IN_W + t, FLOOR, CEIL, edge, IN_L))
    add("wall_rear", span(-IN_W, IN_W, FLOOR, CEIL, -IN_L - t, -IN_L))
    add("wall_front_low", span(-IN_W, IN_W, FLOOR, 1.08, IN_L, IN_L + t))
    add("wall_front_header", span(-IN_W, IN_W, 2.45, CEIL, IN_L, IN_L + t))
    for s in D["solids"]:
        add(s["id"], box(s["x"], s["y"], s["z"], s["w"], s["h"], s["l"]))
    for i, p in enumerate(D["seats"]):
        add(f"seat_{i:02d}", box(p["x"], FLOOR + D["seatHeight"] / 2, p["z"], D["seatWidth"], D["seatHeight"], D["seatLength"]))
    for d in D["doors"]:
        half = d["width"] / 2
        for leaf, direction in (("a", 1), ("b", -1)):
            add(f"door_{d['id']}_leaf_{leaf}", box(HALF_W - 0.040, FLOOR + D["doorHeight"] / 2, d["z"] + direction * half / 2, 0.045, D["doorHeight"] - 0.04, half - 0.006))
    for axle, z in AXLES.items():
        for side, sx in (("l", -1), ("r", 1)):
            add(f"wheel_{axle}{side}_tyre", cyl(sx * 1.09, WHEEL_R, z, WHEEL_R, 0.30, "x", 16))
    w = D["roofWalk"]
    top = ROOF + w["rail"]
    add("guard_left", span(w["x0"] - 0.04, w["x0"], top - 0.04, top, w["z0"], w["z1"]))
    add("guard_right", span(w["x1"], w["x1"] + 0.04, top - 0.04, top, w["z0"], w["z1"]))
    add("guard_back", span(w["x0"], w["x1"], top - 0.04, top, w["z0"] - 0.04, w["z0"]))
    for s in D["roofSolids"]:
        add(s["id"], box(s["x"], s["y"], s["z"], s["w"], s["h"], s["l"]))
    return L


def main():
    props = (HERE.parent / "bus" / "props.sculta").read_text(encoding="utf-8")
    body = []
    for section in (shell, doors, wheels, exterior, roof, floor_and_seats, stations):
        body += section()
    # materials come first, then the shared seat/driver-seat/steering prototypes, then the bus
    split = body.index("# --- body ---")
    (HERE / "city_bus.sculta").write_text("\n".join(body[:split]) + "\n" + props + "\n" + "\n".join(body[split:]) + "\n", encoding="utf-8", newline="\n")
    (HERE / "collision.sculta").write_text("\n".join(collision()) + "\n", encoding="utf-8", newline="\n")
    print("wrote city_bus.sculta and collision.sculta")


if __name__ == "__main__":
    main()
