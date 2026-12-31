"""The finished-bus pass of the 14.5 m city bus (F12): roof equipment, lamps, mirrors, window seals, doors, wheels and the cab and saloon fittings.

Only the city bus uses this (layout.FINISH); the other four buses are built by the older functions they were built with.
No new node names: every piece goes into a part the game already knows, so the damage, roof-off and LOD rules still apply to it.
Positions that matter to play (seats, stations, doors, roof solids, the guard rail's height) come from the layout, as before.
"""
import math

from mathutils import Matrix, Vector

import kit
from kit import RX, RY, State, T, lettering, rounded_rect
from layout import (ARCH_R, AXLES, BELLY, CEIL, D, FLOOR, HALF_L, HALF_W, HATCH, IN_L, IN_W, R2, ROOF, STATIONS, V,
                    WHEEL_R, WINDOWS)

F, R = HALF_L, -HALF_L
DOOR_TOP = FLOOR + D["doorHeight"]


# ------------------------------------------------------------------ flat decals: seams, marks, screens (2 triangles each)
def face(part, points, colour, toward, kind=None):
    part.add(points, [list(range(len(points)))], colour, kind=kind, solid=False, hint=lambda c, t=toward: t)


def xface(part, x, z0, z1, y0, y1, colour, sx, kind=None):
    face(part, [(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], colour, (sx, 0, 0), kind)


def zface(part, z, x0, x1, y0, y1, colour, sz, kind=None):
    face(part, [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], colour, (0, 0, sz), kind)


def yface(part, y, x0, x1, z0, z1, colour, sy, kind=None):
    face(part, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], colour, (0, sy, 0), kind)


def loft(part, rings, colour):
    """A closed bar through cross-sections with the same number of points."""
    n = len(rings[0])
    verts = [p for ring in rings for p in ring]
    faces = []
    for i in range(len(rings) - 1):
        for k in range(n):
            j = (k + 1) % n
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
    faces.append(tuple(range(n))[::-1])
    faces.append(tuple((len(rings) - 1) * n + k for k in range(n)))
    part.add(verts, faces, colour)


# ================================================================== outside
# ------------------------------------------------------------------ roof edge, lamps, hatches
def fairing(part, sx, z0, z1, taper0=0.0, taper1=0.0):
    """The low cowl along the roof edge that hides the edge of the roof and frames the equipment."""
    base = ROOF - 0.05
    section = ((1.195, -0.005), (1.182, 0.135), (1.150, 0.168), (1.100, 0.170), (1.060, 0.045))

    def ring(z, k):
        return [(sx * x, base + y * k, z) for x, y in section]

    rings = []
    if taper0:
        rings.append(ring(z0, 0.30))
    rings.append(ring(z0 + taper0, 1.0))
    rings.append(ring(z1 - taper1, 1.0))
    if taper1:
        rings.append(ring(z1, 0.30))
    loft(part, rings, "off_white")
    if State.lod < 2:                                    # the pinstripe that carries the livery onto the roof
        a, b = z0 + taper0, z1 - taper1
        line = [(a, 1.0), (b, 1.0)] + ([(z1, 0.30)] if taper1 else [])
        if taper0:
            line.insert(0, (z0, 0.30))
        for (u, k), (v, m) in zip(line, line[1:]):
            face(part, [(sx * 1.1945, ROOF - 0.015, u), (sx * 1.1945, ROOF - 0.015, v), (sx * 1.1915, base + 0.07 * m, v),
                        (sx * 1.1915, base + 0.07 * k, u)], "teal", (sx, 0.1, 0))


def clearance_lamp(part, x, y, z, facing, colour):
    """A flush lens in a black seat, on the front or rear of the roof edge."""
    part.box((0.15, 0.040, 0.024), (x, y, z - facing * 0.004), "rubber", r=0)
    part.box((0.095, 0.022, 0.014), (x, y, z + facing * 0.008), colour, r=0, kind="glow")


def roof_hatch(part, z):
    """A closed emergency ventilator hatch, the kind with a low rounded lid."""
    part.prism(rounded_rect(-0.40, 0.40, z - 0.33, z + 0.33, 0.09, 2), ROOF - 0.01, ROOF + 0.022, "slate", plane="xz",
               chamfer=0.01, low_edge=False, caps=(False, True))
    part.prism(rounded_rect(-0.35, 0.35, z - 0.28, z + 0.28, 0.08, 2), ROOF + 0.02, ROOF + 0.065, "off_white", plane="xz",
               chamfer=0.028, low_edge=False, caps=(False, True))
    if State.lod == 0:
        for x in (-0.22, 0.22):
            part.box((0.09, 0.022, 0.035), (x, ROOF + 0.030, z - 0.33), "slate_dark", r=0)
        yface(part, ROOF + 0.0655, -0.25, 0.25, z - 0.006, z + 0.006, "panel", 1)


def roof_edge(upper):
    """What body_details() draws on the roof of the older buses (drip rail, ribs, block lamps, vents, mast), done properly."""
    for sx in (-1, 1):
        # three lengths with a shut line between them; the ends slope down into the roof corners
        spans = ((-6.78, -2.314, 0.45, 0.0), (-2.306, 2.186, 0.0, 0.0), (2.194, 6.70, 0.0, 0.55))
        for z0, z1, t0, t1 in spans:
            fairing(upper, sx, z0, z1, t0, t1)
        if State.lod == 0:
            for z in V["marker_z"]:                      # small side clearance lights set into the cowl
                upper.box((0.012, 0.028, 0.10), (sx * 1.192, ROOF + 0.055, z), "lamp_amber", r=0, kind="glow")
            upper.box((0.016, 0.022, V["drip"]), (sx * (HALF_W + 0.001), 2.715, 0), "metal_dark", r=0)     # a slim rain gutter
    if State.lod < 2:
        for x in (-0.82, 0.82):
            clearance_lamp(upper, x, 2.765, F - 0.002, 1, "lamp_amber")
            clearance_lamp(upper, x, 2.765, R + 0.002, -1, "red")
        for z in V["vents"]:
            roof_hatch(upper, z)
    ax, az = V["aerial"]                                 # a shark-fin antenna for radio and positioning
    upper.prism([(az - 0.16, ROOF - 0.01), (az + 0.14, ROOF - 0.01), (az + 0.02, ROOF + 0.06), (az - 0.11, ROOF + 0.135),
                 (az - 0.16, ROOF + 0.12)], ax - 0.028, ax + 0.028, "slate_dark", plane="zy", chamfer=0.012, low_edge=False)


def hvac(unit, solid, fans):
    """A roof air conditioning or equipment pack inside its collision box: shell, side louvres, top grilles."""
    w, l = solid["w"], solid["l"]
    za, zb = solid["z"] - l / 2, solid["z"] + l / 2
    ya, yb = ROOF - 0.01, solid["y"] + solid["h"] / 2
    half = w / 2
    side = [(za, ya), (zb, ya), (zb - 0.02, ya + 0.06), (zb - 0.20, yb - 0.025), (zb - 0.30, yb), (za + 0.18, yb), (za + 0.03, yb - 0.06)]
    unit.prism(side, -half, half, "off_white", plane="zy", chamfer=0.035)
    if State.lod == 2:
        return
    for sx in (-1, 1):                                   # the louvred intake on each flank
        x = sx * (half + 0.001)
        xface(unit, x, za + 0.14, zb - 0.34, ROOF + 0.035, yb - 0.065, "slate_dark", sx)
        if State.lod == 0:
            n = int((l - 0.50) / 0.085)
            for i in range(n):
                z = za + 0.18 + i * (l - 0.54) / max(1, n - 1)
                xface(unit, x + sx * 0.002, z, z + 0.022, ROOF + 0.045, yb - 0.075, "metal_dark", sx)
            xface(unit, x, za + 0.10, zb - 0.28, yb - 0.048, yb - 0.036, "teal", sx)
    mid = (za + zb) / 2 - 0.05
    if fans:
        for x in (-0.44, 0.44):                          # condenser fans under round guards
            unit.cyl(0.29, 0.008, (x, yb + 0.001, mid), "slate_dark", sides=18, bevel=0)
            unit.torus(0.29, 0.014, (x, yb + 0.007, mid), "slate", sides=18, section=4)
            if State.lod == 0:
                unit.torus(0.17, 0.007, (x, yb + 0.008, mid), "metal_dark", sides=12, section=3)
                for k in range(3):
                    unit.box((0.56, 0.006, 0.014), (x, yb + 0.010, mid), "metal_dark", r=0, rot=RY(60 * k + 15))
            unit.cyl(0.055, 0.020, (x, yb + 0.010, mid), "slate", sides=10)
        if State.lod == 0:
            yface(unit, yb + 0.001, -0.008, 0.008, za + 0.20, zb - 0.32, "panel", 1)
    else:                                                # the battery pack: two lids with shut lines and a vent strip each
        for x in (-0.40, 0.40):
            unit.box((0.66, 0.012, l - 0.56), (x, yb + 0.002, mid - 0.02), "off_white", r=0)
            if State.lod == 0:
                for k in range(4):
                    yface(unit, yb + 0.0085, x - 0.22, x + 0.22, za + 0.26 + k * 0.075, za + 0.285 + k * 0.075, "slate", 1)
                yface(unit, yb + 0.0085, x - 0.29, x + 0.29, zb - 0.46, zb - 0.445, "teal", 1)


def guard_rails(part):
    """The roof walkway's safety rail: steel posts on bolted shoes, a tube at the layout's height, a toe board and a tread deck."""
    walk = D["roofWalk"]
    rr = 0.030
    top = ROOF + walk["rail"] + 0.025 - rr
    x0, x1, z0, z1 = walk["x0"] - 0.02, walk["x1"] + 0.02, walk["z0"], walk["z1"]
    part.tube([(x0, top, z1), (x0, top, z0), (x1, top, z0), (x1, top, z1)], rr, "metal", sides=8, fillet=0.18, fillet_steps=3)
    knee = ROOF + (top - ROOF) * 0.52
    part.tube([(x0, knee, z1), (x0, knee, z0), (x1, knee, z0), (x1, knee, z1)], 0.017, "metal", sides=6, fillet=0.18, fillet_steps=3)
    for x in (x0, x1):
        for z in (z0 + 0.20, (z0 + z1) / 2, z1):
            part.cyl(0.026, top - ROOF, (x, (ROOF + top) / 2, z), "metal_dark", sides=8, bevel=0)
            part.box((0.11, 0.022, 0.14), (x, ROOF + 0.011, z), "slate_dark", r=0)
            part.cyl(0.036, 0.07, (x, ROOF + 0.055, z), "slate_dark", sides=8, bevel=0)
            part.cyl(0.036, 0.06, (x, top, z), "yellow", axis="z", sides=8, bevel=0)     # the marked joint you grab
            part.cyl(0.024, 0.045, (x, knee, z), "slate_dark", axis="z", sides=6, bevel=0)
        if State.lod < 2:
            xface(part, x, z0 + 0.20, z1, ROOF + 0.015, ROOF + 0.075, "slate", 1)        # toe board, seen from both sides
            xface(part, x - 0.004, z0 + 0.20, z1, ROOF + 0.015, ROOF + 0.075, "slate", -1)
    if State.lod == 0:                                   # tread panels, stopping short of the hatch
        a, b = z0 + 0.14, HATCH["z"] - HATCH["size"] / 2 - 0.16
        n = 4
        for i in range(n):
            u, v = a + (b - a) * i / n + 0.012, a + (b - a) * (i + 1) / n - 0.012
            yface(part, ROOF + 0.004, x0 + 0.08, x1 - 0.08, u, v, "slate", 1)
            for k in range(3):
                q = u + (v - u) * (k + 0.5) / 3
                yface(part, ROOF + 0.006, x0 + 0.14, x1 - 0.14, q - 0.016, q + 0.016, "slate_dark", 1)


def hatch(rim, lid):
    h, size = HATCH, HATCH["size"]
    x, z = h["x"], h["z"]
    rim.ring(rounded_rect(x - size / 2 - 0.05, x + size / 2 + 0.05, z - size / 2 - 0.05, z + size / 2 + 0.05, 0.08, 3),
             rounded_rect(x - size / 2, x + size / 2, z - size / 2, z + size / 2, 0.02, 3),
             0.0, 0.04, "slate", chamfer=0.01, mapping=lambda p, d: (p[0], ROOF + d, p[1]))
    lid.prism(rounded_rect(x - size / 2 - 0.03, x + size / 2 + 0.03, z - size / 2 - 0.03, z + size / 2 + 0.03, 0.09, 3),
              ROOF + 0.04, ROOF + 0.085, "off_white", plane="xz", chamfer=0.022)
    lid.prism(rounded_rect(x - size / 2 + 0.08, x + size / 2 - 0.08, z - size / 2 + 0.08, z + size / 2 - 0.16, 0.06, 3),
              ROOF + 0.08, ROOF + 0.095, "teal", plane="xz", chamfer=0.008)
    hz = z + 0.23
    lid.tube([(x - 0.13, ROOF + 0.075, hz), (x - 0.13, ROOF + 0.11, hz), (x + 0.13, ROOF + 0.11, hz), (x + 0.13, ROOF + 0.075, hz)],
             0.016, "yellow", sides=8, fillet=0.03)
    for dx in (-0.22, 0.22):
        lid.cyl(0.018, 0.12, (x + dx, ROOF + 0.055, z - size / 2 - 0.028), "metal_dark", axis="x", sides=8)


def luggage(rack, bar, solids, work):
    s = solids["luggage_rack"]
    base = s["y"] - s["h"] / 2
    for i in range(7):                                   # extruded aluminium slats
        rack.box((s["w"], 0.030, 0.085), (s["x"], base + 0.03, s["z"] - s["l"] / 2 + 0.1 + i * (s["l"] - 0.2) / 6), "metal", r=0.008)
    for dx in (-s["w"] / 2, s["w"] / 2):
        rack.box((0.036, 0.032, s["l"]), (s["x"] + dx, base + 0.125, s["z"]), "slate_dark", r=0.010)
        rack.box((0.036, 0.03, s["l"]), (s["x"] + dx, base + 0.03, s["z"]), "slate_dark", r=0.008)
        for i in range(5):
            rack.box((0.030, 0.09, 0.034), (s["x"] + dx, base + 0.08, s["z"] - s["l"] / 2 + 0.03 + i * (s["l"] - 0.06) / 4), "slate_dark", r=0)
    for dz in (-s["l"] / 2 + 0.02, s["l"] / 2 - 0.02):
        rack.box((s["w"], 0.030, 0.036), (s["x"], base + 0.125, s["z"] + dz), "slate_dark", r=0.010)
        rack.box((s["w"] - 0.02, 0.10, 0.028), (s["x"], base + 0.085, s["z"] + dz), "slate", r=0.01)
    for dx in (-s["w"] / 2, s["w"] / 2):
        for dz in (-s["l"] / 2 + 0.02, s["l"] / 2 - 0.02):
            rack.cyl(0.026, 0.20, (s["x"] + dx, base + 0.11, s["z"] + dz), "slate_dark", sides=8)
    for dz in (-0.7, 0.7):                               # the feet that carry it on the roof
        for dx in (-s["w"] / 2, s["w"] / 2):
            rack.box((0.09, max(0.02, base + 0.03 - ROOF), 0.12), (s["x"] + dx, (ROOF + base + 0.03) / 2, s["z"] + dz), "slate_dark", r=0)

    s = solids["rack_rail"]
    bar.cyl(0.028, s["l"], (s["x"], s["y"], s["z"]), "metal_dark", axis="z", sides=10)
    bar.cyl(0.036, 0.46, (s["x"], s["y"], work["cz"]), "yellow", axis="z", sides=10)
    for dz in (-s["l"] / 2 + 0.01, s["l"] / 2 - 0.01):
        bar.cyl(0.026, s["y"] - ROOF, (s["x"], (ROOF + s["y"]) / 2, s["z"] + dz), "slate_dark", sides=8)
        bar.box((0.10, 0.024, 0.12), (s["x"], ROOF + 0.012, s["z"] + dz), "slate_dark", r=0)
        bar.cyl(0.036, 0.06, (s["x"], s["y"], s["z"] + dz), "slate_dark", axis="z", sides=8)


def bags(parts):
    """The model's own suitcases (the game hides them and places its own; the garage and the studio show them)."""
    base = next(s for s in D["roofSolids"] if s["id"] == "luggage_rack")
    y = base["y"] - base["h"] / 2 + 0.05
    spec = (("amber", "teal_dark", 0.50, 0.30, 0.55), ("plum", "tan", 0.46, 0.34, 0.40), ("navy", "amber", 0.52, 0.24, 0.62),
            ("tan", "wood_dark", 0.44, 0.31, 0.45), ("teal", "off_white", 0.48, 0.28, 0.50))
    for i, (colour, strap, w, ht, l) in enumerate(spec):
        z = base["z"] - base["l"] / 2 + 0.34 + i * V["bag_step"]
        l *= V["bag_length"]
        bag, x = parts[f"roof_bag_{i + 1}"], base["x"]
        bag.box((w, ht, l), (x, y + ht / 2, z), colour, r=0.05)
        if State.lod == 0:
            for dz in (-l * 0.26, l * 0.26):
                bag.box((w + 0.012, ht + 0.012, 0.045), (x, y + ht / 2, z + dz), strap, r=0)
            bag.tube([(x - 0.08, y + ht - 0.005, z), (x - 0.07, y + ht + 0.035, z), (x + 0.07, y + ht + 0.035, z),
                      (x + 0.08, y + ht - 0.005, z)], 0.014, "rubber", sides=6, fillet=0.03)


def roof(parts):
    solids = {s["id"]: s for s in D["roofSolids"]}
    guard_rails(parts["roof_guard_rails"])
    hatch(parts["roof_hatch_rim"], parts["roof_hatch_lid"])
    luggage(parts["roof_luggage_rack"], parts["roof_rack_rail"], solids, D["roofWork"])
    bags(parts)
    hvac(parts["roof_hvac_rear"], solids["hvac_rear"], True)
    hvac(parts["roof_pod_front"], solids["pod_front"], False)


# ------------------------------------------------------------------ front and rear
BUMPER = [(-0.03, 0.31), (0.030, 0.30), (0.058, 0.345), (0.064, 0.52), (0.056, 0.60), (0.024, 0.648), (-0.03, 0.645)]
BUMPER_STRIP = [(0.056, 0.585), (0.066, 0.588), (0.060, 0.615), (0.050, 0.612)]


def bumper_detail(part, rear):
    """What both the clean and the damaged bumper carry, apart from the swept section itself."""
    z = (R - 0.064) if rear else (F + 0.064)
    s = -1 if rear else 1
    for x in (-0.80, 0.80):
        if rear:                                         # red reflectors
            zface(part, z + s * 0.002, x - 0.11, x + 0.11, 0.40, 0.44, "red", s)
        else:                                            # fog lamps in dark sockets
            part.box((0.19, 0.075, 0.016), (x, 0.42, z - s * 0.001), "ink", r=0)
            part.cyl(0.028, 0.012, (x, 0.42, z + s * 0.008), "lamp", axis="z", sides=10, bevel=0, kind="glow")
    part.box((0.11, 0.07, 0.010), (0.42 if not rear else -0.42, 0.39, z), "slate_dark", r=0)     # the towing eye cover


def front(parts):
    for side, x in () if R2 else (("left", -V["lamp_x"]), ("right", V["lamp_x"])):      # R2: model_r2.headlights
        head = parts[f"headlight_{side}"]
        out = 1 if x > 0 else -1
        head.prism(rounded_rect(x - 0.228, x + 0.228, 0.735, 0.955, 0.075, 3 if State.lod == 0 else 1), F - 0.012, F + 0.026,
                   "rubber", plane="xy", chamfer=0.014, low_edge=False)
        for dx, radius in ((-0.085, 0.064), (0.055, 0.053)):
            at = (x + out * dx, 0.832, F + 0.026)
            head.lathe([(radius + 0.012, -0.004), (radius + 0.008, 0.008), (radius, 0.010), (radius, 0.0)], at, "metal", axis="z", sides=14)
            head.lathe([(radius, 0.002), (radius * 0.80, 0.011), (radius * 0.48, 0.013)], at, "slate_dark", axis="z", sides=14)
            head.lathe([(radius * 0.48, 0.012), (radius * 0.30, 0.018), (0, 0.020)], at, "lamp", axis="z", sides=14, kind="glow")
        head.box((0.052, 0.10, 0.016), (x + out * 0.170, 0.832, F + 0.028), "lamp_amber", r=0, kind="glow")
        zface(head, F + 0.0275, x - 0.165, x + 0.165, 0.918, 0.933, "lamp", 1, kind="glow")     # the daytime running strip

    grille = parts["front_grille"]
    grille.box((0.92, 0.17, 0.022), (0, 0.832, F + 0.002), "rubber", r=0.009)
    if State.lod < 2:
        for y in (0.775, 0.885):
            zface(grille, F + 0.0138, -0.43, 0.43, y, y + 0.010, "metal_dark", 1)
        lettering(grille, "TT", 0.074, 0.016, lambda u, v, d: (-u, 0.833 + v, F + 0.0135 + d), 0.004, "metal", kind="toy")

    for name, wall in (("bumper_front", "front"), ("bumper_rear", "rear")):
        bumper(parts[name], wall == "rear")

    wide, inner, number_x = V["sign_front"]
    number, place = V.get("sign", ("11", "HARBOUR"))
    sign = parts["destination_sign_front"]
    sign.box((wide, 0.235, 0.055), (0, 2.592, F - 0.040), "rubber", r=0.018)
    sign.box((inner, 0.19, 0.012), (0, 2.592, F - 0.007), "ink", r=0.004)
    lettering(sign, number, 0.125, 0.024, lambda u, v, d: (number_x - u, 2.592 + v, F - 0.0012 + d), 0.006, "sign")
    lettering(sign, place, 0.125, 0.021, lambda u, v, d: (-0.13 - u, 2.592 + v, F - 0.0012 + d), 0.006, "sign")
    if State.lod == 0:
        zface(sign, F - 0.0005, number_x - 0.19, number_x - 0.182, 2.515, 2.67, "slate_dark", 1)


def bumper(part, rear):
    from model_outside import sweep
    from model_shell import OUTER
    mid = OUTER.rear_mid if rear else 0.0
    n = 5 if State.lod == 0 else 3
    corner = OUTER.r * math.asin(min(1.0, (V["bumper_corner"] - OUTER.a) / OUTER.r))
    offsets = [-(OUTER.a + corner * k / n) for k in range(n, 0, -1)] + [-OUTER.a, 0.0, OUTER.a] + [OUTER.a + corner * k / n for k in range(1, n + 1)]
    values = [mid + o for o in offsets]
    sweep(part, values, BUMPER, "rubber")
    if State.lod == 0:
        sweep(part, values, BUMPER_STRIP, "metal_dark", ends=False)
        bumper_detail(part, rear)


def rear(parts):
    for side, x in (("left", -V["lamp_x"]), ("right", V["lamp_x"])):
        tail = parts[f"tail_light_{side}"]
        tx = x * 1.2
        tail.prism(rounded_rect(tx - 0.095, tx + 0.095, 0.74, 1.37, 0.06, 2 if State.lod == 0 else 1), R - 0.034, R + 0.012,
                   "rubber", plane="xy", chamfer=0.014, caps=(True, False))
        for y0, y1, colour in ((0.79, 0.99, "red"), (1.02, 1.14, "lamp_amber"), (1.17, 1.24, "lamp")):
            tail.box((0.12, y1 - y0, 0.014), (tx, (y0 + y1) / 2, R - 0.038), colour, r=0, kind="glow" if colour != "lamp" else None)
        tail.cyl(0.040, 0.012, (tx, 1.305, R - 0.038), "red", axis="z", sides=12, bevel=0, kind="glow")
        if State.lod < 2 and not R2:                     # half of the high brake light, so it lights with the rest
            out = 1 if x > 0 else -1
            a, b = sorted((out * 0.004, out * 0.30))
            zface(tail, R - 0.004, a - 0.012 * (out < 0), b + 0.012 * (out > 0), 2.503, 2.535, "rubber", -1)
            zface(tail, R - 0.006, a, b, 2.510, 2.528, "red", -1, kind="glow")

    grille = parts["rear_engine_grille"]                 # the engine hatch: a framed lid with two banks of louvres
    grille.box((1.36, 0.50, 0.014), (0, 0.985, R - 0.001), "teal_dark", r=0.006)
    grille.box((1.30, 0.44, 0.010), (0, 0.985, R - 0.009), "teal", r=0.004)
    if State.lod < 2:
        for x in (-0.31, 0.31):
            zface(grille, R - 0.0145, x - 0.27, x + 0.27, 0.86, 1.11, "ink", -1)
            if State.lod == 0:
                for i in range(5):
                    grille.box((0.52, 0.018, 0.010), (x, 0.880 + i * 0.050, R - 0.018), "slate", r=0)
        grille.box((0.20, 0.035, 0.016), (0, 1.165, R - 0.018), "slate_dark", r=0)

    route = parts["route_number_rear"]
    number = V.get("sign", ("11", "HARBOUR"))[0]
    route.box((0.44, 0.19, 0.05), (0, 2.655, R + 0.004), "rubber", r=0.016)
    route.box((0.36, 0.15, 0.012), (0, 2.655, R - 0.022), "ink", r=0.004)
    lettering(route, number, 0.11, 0.022, lambda u, v, d: (u, 2.655 + v, R - 0.0275 - d), 0.005, "sign")


# ------------------------------------------------------------------ flanks
def side_sign(upper):
    number, place = V.get("sign", ("11", "HARBOUR"))
    z = V["side_sign_z"]
    upper.box((0.02, 0.165, 0.92), (HALF_W + 0.006, 2.585, z), "rubber", r=0.008)
    upper.box((0.008, 0.13, 0.86), (HALF_W + 0.016, 2.585, z), "ink", r=0.003)
    if State.lod < 2:
        lettering(upper, f"{number} {place}", 0.082, 0.014, lambda u, v, d: (HALF_W + 0.0202 + d, 2.585 + v, z + u), 0.003, "sign")


def panel_gaps():
    """z of the posts between neighbouring openings, per side: where real body panels are joined."""
    out = {}
    for side in ("right", "left"):
        spans = sorted(WINDOWS[side] + ([(d["z"] - d["width"] / 2, d["z"] + d["width"] / 2) for d in D["doors"]] if side == "right" else []))
        out[side] = [(a1 + b0) / 2 for (a0, a1), (b0, b1) in zip(spans, spans[1:]) if b0 - a1 < 0.3]
    return out


def flanks(lower, upper):
    """Shut lines between the body panels, the service flaps, the marker lamps and the fuel flap."""
    doors = [(d["z"] - d["width"] / 2 - 0.06, d["z"] + d["width"] / 2 + 0.06) for d in D["doors"]]
    clear = lambda sx, z, m: not any(abs(z - a) < ARCH_R + m for a in AXLES.values()) and not (sx > 0 and any(a < z < b for a, b in doors))
    seam, seam_half, roof_seam = ("ink", 0.006, "panel_dark") if R2 else ("teal_dark", 0.004, "panel")
    for side, sx in (("right", 1), ("left", -1)):
        x = sx * (HALF_W + 0.0025)
        for z in panel_gaps()[side]:
            if clear(sx, z, 0.10):
                xface(lower, x, z - seam_half, z + seam_half, 0.31, 0.975, seam, sx)
            xface(upper, x, z - 0.003, z + 0.003, 2.45, 2.70, roof_seam, sx)
        start = -V["skirt_z"]                            # the skirt panels' upper shut line
        gaps = sorted([(a - ARCH_R - 0.11, a + ARCH_R + 0.11) for a in AXLES.values()] + (doors if sx > 0 else []))
        for a, b in gaps + [(V["skirt_z"], 99.0)]:
            if a - start > 0.15:
                xface(lower, x, start, a, 0.462, 0.470, seam, sx)
                lower.box((0.014, 0.042, a - start), (sx * (HALF_W + 0.002), 0.56, (a + start) / 2), "rubber", r=0)
            start = max(start, b)
    for sx, z0, z1 in () if R2 else V["hatches"]:        # flush service flaps: a shut line and a small latch (R2: model_r2)
        x = sx * (HALF_W + 0.001)
        lower.ring(rounded_rect(z0, z1, 0.63, 0.90, 0.035, 1), rounded_rect(z0 + 0.010, z1 - 0.010, 0.640, 0.890, 0.028, 1),
                   0.0, 0.003, "teal_dark", chamfer=0, mapping=lambda p, d, x=x, s=sx: (x + s * d, p[1], p[0]))
        lower.box((0.010, 0.022, 0.09), (x + sx * 0.003, 0.855, (z0 + z1) / 2), "slate_dark", r=0)
    for sx in () if R2 else (-1, 1):
        for z in V["marker_z"]:
            lower.box((0.010, 0.038, 0.105), (sx * (HALF_W + 0.003), 0.70, z), "rubber", r=0)
            xface(lower, sx * (HALF_W + 0.009), z - 0.038, z + 0.038, 0.689, 0.711, "lamp_amber", sx, kind="glow")
    lower.cyl(0.075, 0.008, (-HALF_W - 0.002, 0.76, V["filler_z"]), "teal_dark", axis="x", sides=14, bevel=0)
    lower.cyl(0.058, 0.010, (-HALF_W - 0.004, 0.76, V["filler_z"]), "teal", axis="x", sides=14, bevel=0)

    if R2:
        return                                           # model_r2.rear_wall has the rear's own joints
    for x in (-0.87, 0.87):                              # the rear wall's panel joints
        zface(upper, R - 0.002, x - 0.004, x + 0.004, 1.10, 2.72, "panel", -1)
    zface(upper, R - 0.002, -0.87, 0.87, 1.735, 1.743, "panel", -1)


def mirrors(parts):
    """Forward-hung heads on black arms: a painted shell, a tall main glass and a small wide-angle glass under it."""
    for name, s in (("mirror_left", -1), ("mirror_right", 1)):
        part = parts[name]
        rootx, elbow, tip, foot = V["mirror_x"]
        part.tube([(s * rootx, 2.62, F - 0.30), (s * elbow, 2.638, F + 0.06), (s * tip, 2.50, F + 0.19), (s * tip, 2.34, F + 0.20)],
                  0.026, "rubber", sides=8, fillet=0.09)
        part.box((0.05, 0.09, 0.13), (s * foot, 2.62, F - 0.30), "rubber", r=0.015)
        cx, cy, cz = s * tip, 2.10, F + 0.20
        # the head, narrower at the foot; the outer edge sets the bus's overall width
        head = [(cx - 0.070, cy - 0.33), (cx + 0.070, cy - 0.33), (cx + 0.095, cy - 0.24), (cx + 0.095, cy + 0.22),
                (cx + 0.060, cy + 0.27), (cx - 0.060, cy + 0.27), (cx - 0.095, cy + 0.22), (cx - 0.095, cy - 0.24)]
        part.prism(head, cz - 0.045, cz + 0.070, "teal", plane="xy", chamfer=0.038)
        part.prism([(cx + (x - cx) * 0.93, cy + (y - cy) * 0.97) for x, y in head], cz - 0.066, cz - 0.040, "rubber", plane="xy",
                   chamfer=0.006, caps=(True, False))
        if State.lod < 2:
            zface(part, cz - 0.0668, cx - 0.066, cx + 0.066, cy - 0.11, cy + 0.215, "metal", -1)
            zface(part, cz - 0.0668, cx - 0.058, cx + 0.058, cy - 0.29, cy - 0.135, "metal", -1)
            face(part, [(cx - 0.050, cy + 0.20, cz - 0.0672), (cx - 0.030, cy + 0.20, cz - 0.0672), (cx - 0.060, cy + 0.06, cz - 0.0672),
                        (cx - 0.066, cy + 0.11, cz - 0.0672)], "paper", (0, 0, -1))      # a sky glint
            part.box((0.105, 0.028, 0.016), (cx, cy - 0.215, cz + 0.068), "lamp_amber", r=0, kind="glow")     # the turn repeater


# ------------------------------------------------------------------ wheels
def arches(trim_part):
    n = 14 if State.lod == 0 else 8
    a0, a1 = math.radians(-14), math.radians(194)
    for z in AXLES.values():
        for sx in (-1, 1):
            section = [(ARCH_R - 0.014, HALF_W - 0.004), (ARCH_R - 0.012, HALF_W + 0.006), (ARCH_R + 0.038, HALF_W + 0.010),
                       (ARCH_R + 0.052, HALF_W - 0.006)]
            verts = []
            for i in range(n + 1):
                a = a0 + (a1 - a0) * i / n
                for radius, out in section:
                    verts.append((sx * out, WHEEL_R + radius * math.sin(a), z + radius * math.cos(a)))
            m = len(section)
            faces = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n) for k in range(m)]
            faces += [tuple(range(m))[::-1], tuple(n * m + k for k in range(m))]
            trim_part.add(verts, faces, "rubber")
            well(trim_part, sx, z, 10 if State.lod == 0 else 7)


def well(trim, sx, z, n):
    """The wheel well, as arches() of the older buses builds it: a dark half drum and the ring that closes the gap to the opening."""
    inner = WHEEL_R + 0.012
    x_in, x_out = sx * V["well_x"], sx * (HALF_W - 0.012)
    arc = [(WHEEL_R + inner * math.sin(math.pi * i / n), z + inner * math.cos(math.pi * i / n)) for i in range(n + 1)]
    arc = [(BELLY, z + inner)] + arc + [(BELLY, z - inner)]
    for (y0, z0), (y1, z1) in zip(arc, arc[1:]):
        trim.add([(x_in, y0, z0), (x_out, y0, z0), (x_out, y1, z1), (x_in, y1, z1)], [[0, 1, 2, 3]], "rubber",
                 solid=False, hint=lambda c, z=z: (0, WHEEL_R - 0.1 - c.y, z - c.z))
    trim.add([(x_in, y, q) for y, q in arc], [list(range(len(arc)))], "rubber", solid=False, hint=lambda c, s=sx: (s, 0, 0))
    for i in range(n):
        p, q = math.pi * i / n, math.pi * (i + 1) / n
        quad = [(x_out, WHEEL_R + rr * math.sin(t), z + rr * math.cos(t)) for rr, t in
                ((inner, p), (ARCH_R + 0.004, p), (ARCH_R + 0.004, q), (inner, q))]
        trim.add(quad, [[0, 1, 2, 3]], "rubber", solid=False, hint=lambda c, s=sx: (s, 0, 0))


def wheels(parts):
    sides = 28 if State.lod == 1 else 26          # kit halves these at LOD1, so LOD1 gets 14 and 12
    hub = 24 if State.lod == 1 else 20
    for axle, z in AXLES.items():
        for side, sx in (("l", -1), ("r", 1)):
            hub_x = V["wheel_x"]
            centre = (sx * hub_x, WHEEL_R, z)
            tyre = parts[f"wheel_{axle}{side}_tyre"]
            # a truck tyre: square shoulders, two tread grooves, a moulded ring on the wall
            profile = [(0.255, -0.13), (0.345, -0.150), (0.384, -0.138), (0.40, -0.108), (0.40, -0.044), (0.384, -0.032),
                       (0.384, 0.032), (0.40, 0.044), (0.40, 0.108), (0.384, 0.138), (0.345, 0.150), (0.318, 0.142), (0.255, 0.13)]
            if State.lod:
                profile = [(0.255, -0.13), (0.34, -0.15), (0.40, -0.11), (0.40, 0.11), (0.34, 0.15), (0.255, 0.13), (0.255, -0.13)]
            tyre.lathe(profile, centre, "rubber", axis="x", sides=sides)
            rim = parts[f"wheel_{axle}{side}_rim"]
            # outward from the axle plane: flange, deep dish, then the hub boss (the dish stays outside x = 1.18)
            shape = [(0, -0.10), (0.255, -0.10), (0.262, 0.124), (0.262, 0.140), (0.243, 0.142), (0.232, 0.116), (0.212, 0.098),
                     (0.135, 0.098), (0.118, 0.120), (0.082, 0.124), (0, 0.124)]
            if State.lod:
                shape = [(0, -0.10), (0.255, -0.10), (0.264, 0.138), (0.22, 0.104), (0.09, 0.112), (0, 0.120)]
            rim.lathe([(r, sx * h) for r, h in shape], centre, "metal", axis="x", sides=hub)
            rim.lathe([(r, sx * h) for r, h in [(0.066, 0.122), (0.060, 0.142), (0.036, 0.152), (0, 0.154)]], centre,
                      "metal_dark", axis="x", sides=12)
            if State.lod == 0:
                for i in range(8):                       # ventilation holes in the dish
                    a = math.pi * i / 4 + math.pi / 8
                    face(rim, [(sx * (hub_x + 0.1003), WHEEL_R + rr * math.sin(a + da), z + rr * math.cos(a + da))
                               for rr, da in ((0.150, -0.10), (0.195, -0.13), (0.205, 0.0), (0.195, 0.13), (0.150, 0.10))],
                         "slate_dark", (sx, 0, 0))
                for i in range(10):                      # wheel nuts
                    a = math.pi * i / 5
                    rim.lathe([(0.015, 0.0), (0.011, sx * 0.020), (0, sx * 0.022)],
                              (sx * (hub_x + 0.122), WHEEL_R + 0.098 * math.sin(a), z + 0.098 * math.cos(a)), "metal", axis="x", sides=5)


# ------------------------------------------------------------------ glazing seals and doors
SIDE_SEAL = [(0.036, -0.004, "rubber"), (0.031, 0.013, "rubber"), (0.005, 0.013, "slate_dark"), (0.002, -0.004, None)]
SCREEN_SEAL = [(0.058, -0.006, "rubber"), (0.052, 0.014, "rubber"), (0.030, 0.022, "rubber"), (0.010, 0.022, "slate_dark"),
               (-0.004, 0.016, "rubber"), (-0.012, 0.006, "rubber"), (-0.012, -0.006, "rubber")]
REAR_SEAL = [(0.040, -0.004, "rubber"), (0.034, 0.012, "rubber"), (0.004, 0.012, "slate_dark"), (0.002, -0.004, None)]


def door_leaf(part, door, leaf, direction):
    """A mostly glazed leaf in a slim painted frame with black seals, the livery's amber line across the glass."""
    x = HALF_W - 0.040
    half = door["width"] / 2
    zc = door["z"] + direction * half / 2
    z0, z1 = zc - (half - 0.006) / 2, zc + (half - 0.006) / 2
    y0, y1 = FLOOR + 0.02, DOOR_TOP - 0.02
    n = 2 if State.lod == 0 else 1
    bottom, top = 0.60, y1 - 0.085
    outer = rounded_rect(z0, z1, y0, y1, 0.02, n)
    inner = rounded_rect(z0 + 0.062, z1 - 0.062, bottom, top, 0.055, n)
    part.ring(outer, inner, 0.0, 0.017, "teal", chamfer=0.008, mapping=lambda p, d: (x + d, p[1], p[0]))
    part.ring(outer, inner, 0.0, 0.0225, "slate", chamfer=0.008, mapping=lambda p, d: (x - d, p[1], p[0]))
    part.box((0.010, top - bottom + 0.02, half - 0.11), (x, (bottom + top) / 2, zc), "glass", r=0, kind="glass")
    part.box((0.034, 0.065, half - 0.008), (x, 1.04, zc), "amber", r=0.004)
    if State.lod < 2:
        part.ring(rounded_rect(z0 + 0.040, z1 - 0.040, bottom - 0.022, top + 0.022, 0.07, n), inner, 0.012, 0.0205, "rubber",
                  chamfer=0, mapping=lambda p, d: (x + d, p[1], p[0]))
        part.box((0.006, 0.13, half - 0.05), (x + 0.018, y0 + 0.085, zc), "slate_dark", r=0)          # scuff plates
        part.box((0.006, 0.13, half - 0.05), (x - 0.0235, y0 + 0.085, zc), "metal_dark", r=0)
        meet = door["z"] + direction * 0.012
        part.box((0.03, y1 - y0, 0.022), (x + 0.0075, (y0 + y1) / 2, meet), "rubber", r=0.008)
        hinge = door["z"] + direction * (half - 0.012)
        part.box((0.03, y1 - y0, 0.02), (x + 0.0075, (y0 + y1) / 2, hinge), "rubber", r=0.006)
    hz = door["z"] + direction * 0.10                    # the inside grab bar across the lower glass
    part.cyl(0.015, 0.62, (x - 0.050, 1.34, hz), "yellow", sides=8, bevel=0)
    for y in (1.05, 1.63):
        part.cyl(0.013, 0.036, (x - 0.034, y, hz), "slate_dark", axis="x", sides=8)
    bz = door["z"] + direction * 0.13
    part.box((0.012, 0.085, 0.085), (x + 0.022, 0.86, bz), "rubber", r=0)                             # the outside push button
    part.cyl(0.028, 0.014, (x + 0.031, 0.86, bz), "screen", axis="x", sides=10, bevel=0, kind="glow")
    if State.lod < 2:
        hinge = door["z"] + direction * (half - 0.05)
        for y in (y0 + 0.09, y1 - 0.09):
            part.cyl(0.030, 0.07, (x - 0.045, y, hinge), "metal_dark", sides=8)
            part.box((0.02, 0.045, 0.16), (x - 0.028, y, hinge - direction * 0.08), "slate_dark", r=0)


def door_gear(band):
    """The drive above each doorway, under a cover, with its emergency release."""
    for door in D["doors"]:
        z, w = door["z"], door["width"]
        band.box((0.075, 0.13, w + 0.06), (IN_W - 0.040, DOOR_TOP + 0.090, z), "slate", r=0.028)
        xface(band, IN_W - 0.078, z - w / 2 + 0.05, z + w / 2 - 0.05, DOOR_TOP + 0.083, DOOR_TOP + 0.089, "slate_dark", -1)
        band.cyl(0.024, w * 0.40, (IN_W - 0.092, DOOR_TOP + 0.045, z - 0.14), "metal", axis="z", sides=8)
        band.cyl(0.011, w * 0.28, (IN_W - 0.092, DOOR_TOP + 0.045, z + 0.22), "metal_dark", axis="z", sides=6)
        for dz in (-w / 2 + 0.09, w / 2 - 0.09):         # link arms down to the leaf pivots
            band.box((0.022, 0.07, 0.04), (IN_W - 0.095, DOOR_TOP + 0.015, z + dz), "metal_dark", r=0)
        band.box((0.014, 0.05, 0.05), (IN_W - 0.084, DOOR_TOP + 0.11, z + 0.46), "lamp_amber", r=0, kind="glow")
        band.box((0.030, 0.085, 0.12), (IN_W - 0.092, DOOR_TOP + 0.095, z - 0.40), "red", r=0)        # emergency release
        xface(band, IN_W - 0.108, z - 0.44, z - 0.36, DOOR_TOP + 0.083, DOOR_TOP + 0.107, "paper", -1)


# ================================================================== inside
# ------------------------------------------------------------------ passenger seat
def seat(part):
    """One seat standing on y = 0, facing +z: moulded shell, upholstered inserts with a woven stripe, a top grab loop."""
    if State.lod == 2:
        part.box((0.07, 0.38, 0.16), (0, 0.19, -0.03), "metal_dark", r=0)
        part.box((0.42, 0.10, 0.40), (0, 0.43, 0.0), "seat_fabric", r=0)
        part.box((0.42, 0.62, 0.07), (0, 0.74, -0.215), "slate", r=0, rot=RX(-9))
        return
    part.box((0.16, 0.018, 0.26), (0, 0.009, -0.03), "slate_dark", r=0)
    part.prism([(-0.09, 0.015), (0.055, 0.015), (0.02, 0.385), (-0.135, 0.385)], -0.032, 0.032, "metal_dark", plane="zy", chamfer=0.012)
    part.prism(rounded_rect(-0.215, 0.215, -0.195, 0.215, 0.07, 1), 0.374, 0.430, "slate_dark", plane="xz", chamfer=0.020,
               low_edge=False)
    part.prism([(-0.17, 0.428), (0.214, 0.428), (0.222, 0.458), (0.195, 0.482), (0.02, 0.488), (-0.155, 0.482), (-0.17, 0.465)],
               -0.195, 0.195, "seat_fabric", plane="zy", chamfer=0.022)                               # a waterfall front edge
    back = T(0, 0.42, -0.17) @ RX(-9)
    shell = [(-0.165, 0.0), (0.165, 0.0), (0.215, 0.11), (0.215, 0.53), (0.165, 0.625), (0.09, 0.66), (-0.09, 0.66), (-0.165, 0.625),
             (-0.215, 0.53), (-0.215, 0.11)]
    part.prism(shell, -0.034, 0.020, "slate", plane="xy", chamfer=0.016, matrix=back)
    part.prism(rounded_rect(-0.180, 0.180, 0.075, 0.475, 0.07, 1), 0.016, 0.050, "seat_fabric", plane="xy", chamfer=0.018,
               matrix=back, caps=(False, True), low_edge=False)
    pad = [(-0.115, 0.505), (0.115, 0.505), (0.130, 0.540), (0.115, 0.605), (-0.115, 0.605), (-0.130, 0.540)]   # headrest
    part.prism(pad, 0.016, 0.040, "seat_fabric", plane="xy", chamfer=0.010, matrix=back, caps=(False, True), low_edge=False)
    for x0, x1, colour in ((-0.115, -0.092, "seat_fabric_light"), (-0.075, -0.064, "amber"), (0.064, 0.075, "amber"),
                           (0.092, 0.115, "seat_fabric_light")):          # the company's moquette stripes
        part.add([(x0, 0.10, 0.0508), (x1, 0.10, 0.0508), (x1, 0.450, 0.0508), (x0, 0.450, 0.0508)], [[0, 1, 2, 3]], colour,
                 matrix=back, solid=False, hint=lambda c: (0, 0.16, 1))
    flat = rounded_rect(-0.165, 0.165, 0.11, 0.50, 0.07, 1)                  # teal panel seen from behind
    part.add([(x, y, -0.0355) for x, y in flat], [list(range(len(flat)))], "teal", matrix=back, solid=False, hint=lambda c: (0, 0, -1))
    part.tube([(-0.155, 1.025, -0.262), (-0.11, 1.108, -0.278), (0.11, 1.108, -0.278), (0.155, 1.025, -0.262)], 0.016, "yellow", sides=4)


# ------------------------------------------------------------------ hand holds and stop buttons
def strap(part, x, y, z):
    part.box((0.056, 0.056, 0.042), (x, y, z), "rubber", r=0)
    part.box((0.008, 0.125, 0.026), (x, y - 0.088, z), "slate", r=0)
    for dz in (-0.066, 0.066):
        part.tube([(x, y - 0.150, z), (x, y - 0.238, z + dz)], 0.009, "yellow", sides=4)
    part.cyl(0.019, 0.15, (x, y - 0.240, z), "yellow", axis="z", sides=6, bevel=0)


def stop_button(part, at, facing):
    """A red request-stop unit on a pole or a post; facing = the unit normal (x or z) it looks along."""
    x, y, z = at
    fx, fz = facing
    size = (0.034, 0.095, 0.058) if fx else (0.058, 0.095, 0.034)
    part.box(size, (x, y, z), "red", r=0)
    part.cyl(0.018, 0.010, (x + fx * 0.020, y - 0.012, z + fz * 0.020), "paper", axis="x" if fx else "z", sides=8, bevel=0)
    if fx:
        xface(part, x + fx * 0.018, z - 0.020, z + 0.020, y + 0.018, y + 0.034, "yellow", fx)
    else:
        zface(part, z + fz * 0.018, x - 0.020, x + 0.020, y + 0.018, y + 0.034, "yellow", fz)


def rail_details(part):
    """Collars where the tubes meet, and the stop buttons on the door poles."""
    rx, y = V["rail_x"], 2.22
    for sx in (-1, 1):
        for z in V["rail_posts"]:
            if not (sx > 0 and abs(z - HATCH["z"]) < 0.5):
                part.cyl(0.030, 0.07, (sx * rx, y, z), "slate_dark", axis="z", sides=8, bevel=0)
    for door in D["doors"]:
        for dz in (-door["width"] / 2 - 0.05, door["width"] / 2 + 0.05):
            stop_button(part, (V["pole_x"] - 0.034, 1.38, door["z"] + dz), (-1, 0))


# ------------------------------------------------------------------ ceiling, lights and passenger displays
def display(part, z, text):
    """A two-sided stop display hung under the ceiling; the riders, facing forward, read the side that faces aft."""
    y = 2.50
    part.box((0.68, 0.165, 0.055), (0, y, z), "rubber", r=0.016)
    for x in (-0.24, 0.24):
        part.box((0.028, CEIL - y - 0.08, 0.028), (x, (CEIL + y + 0.08) / 2, z), "slate_dark", r=0)
    zface(part, z - 0.0285, -0.315, 0.315, y - 0.062, y + 0.062, "screen_dark", -1, kind="glow")
    zface(part, z + 0.0285, -0.315, 0.315, y - 0.062, y + 0.062, "screen_dark", 1, kind="glow")
    if State.lod == 0:
        for sz in (-1, 1):
            lettering(part, text, 0.068, 0.012, lambda u, v, d, s=sz: (-s * u, y + 0.014 + v, z + s * (0.0288 + d)), 0.002, "sign")
            zface(part, z + sz * 0.029, -0.27, 0.27, y - 0.046, y - 0.043, "screen", sz, kind="glow")
            for k in range(5):                           # the line's stops along the foot
                a = -0.27 + k * 0.132
                zface(part, z + sz * 0.0292, a, a + 0.012, y - 0.053, y - 0.036, "sign" if k == 1 else "screen", sz, kind="glow")


def ceiling(part):
    n, z_from, z_to = V["lamp_rows"]
    step = (z_to - z_from) / n
    hz0, hz1 = HATCH["z"] - 0.45, HATCH["z"] + 0.45
    for sx in (-1, 1):                                   # two continuous light lines in shallow extrusions
        x = sx * V["lamp_strip_x"]
        for i in range(n):
            z = z_from + step * (i + 0.5)
            if sx > 0 and hz0 < z + step / 2 and z - step / 2 < hz1:
                continue
            part.box((0.215, 0.020, step - 0.008), (x, CEIL - 0.008, z), "metal", r=0.008)
            part.box((0.135, 0.012, step - 0.045), (x, CEIL - 0.022, z), "lamp", r=0, kind="glow")
            if State.lod == 0:
                for e in (-1, 1):
                    yface(part, CEIL - 0.0185, x + e * 0.082, x + e * 0.090, z - step / 2 + 0.03, z + step / 2 - 0.03, "slate", -1)
    if State.lod == 2:
        return
    for i in range(n):                                   # the air duct down the middle, with its slot outlets
        z = z_from + step * (i + 0.5)
        if hz0 < z + 0.7 and z - 0.7 < hz1:
            continue
        part.box((0.52, 0.026, step - 0.012), (-0.02, CEIL - 0.008, z), "cream", r=0.012)
        if State.lod:
            continue
        for x in (-0.235, 0.195):
            yface(part, CEIL - 0.0215, x, x + 0.022, z - step / 2 + 0.12, z + step / 2 - 0.12, "slate_dark", -1)
        if i % 2 == 0:
            for k in range(4):
                yface(part, CEIL - 0.0215, -0.16, 0.12, z - 0.12 + k * 0.065, z - 0.095 + k * 0.065, "slate", -1)
        else:                                            # a loudspeaker
            part.cyl(0.070, 0.006, (-0.02, CEIL - 0.022, z), "metal", sides=14, bevel=0)
            part.cyl(0.048, 0.006, (-0.02, CEIL - 0.025, z), "slate_dark", sides=14, bevel=0)
    if State.lod == 0:
        for i in range(n + 1):                           # ceiling panel joints
            z = z_from + step * i
            if not hz0 - 0.1 < z < hz1 + 0.1:
                for x0, x1 in ((-1.03, -0.81), (-0.59, -0.29), (0.25, 0.59), (0.81, 1.03)):
                    yface(part, CEIL - 0.0012, x0, x1, z - 0.005, z + 0.005, "panel_dark", -1)
    number, place = V.get("sign", ("11", "HARBOUR"))
    for z in (5.02, 0.02):
        display(part, z, f"{number} {place}")


# ------------------------------------------------------------------ saloon fittings on the walls
def saloon(part):
    """Route strips above the windows, stop buttons and emergency hammers on the posts, exit signs, the wheelchair rest."""
    if State.lod == 2:
        return
    gaps = panel_gaps()
    for side, sx in (("right", 1), ("left", -1)):
        x = sx * (IN_W - 0.005)
        windows = [(a, b) for a, b in WINDOWS[side] if b - a > 1.2]
        for k, (z0, z1) in enumerate(windows):
            a, b = z0 + 0.12, z1 - 0.12
            xface(part, x, a, b, 2.385, 2.505, "paper", -sx)
            if State.lod:
                continue
            xf = x - sx * 0.0015
            if k % 2 == 0:                               # the line diagram
                xface(part, xf, a + 0.06, b - 0.06, 2.438, 2.452, "teal", -sx)
                for i in range(6):
                    z = a + 0.06 + i * (b - a - 0.15) / 5
                    xface(part, xf - sx * 0.001, z, z + 0.030, 2.430, 2.460, "amber" if i == 2 else "teal_dark", -sx)
            else:                                        # a company poster
                xface(part, xf, a + 0.04, a + 0.24, 2.400, 2.490, "teal", -sx)
                for i in range(3):
                    xface(part, xf, a + 0.30, b - 0.06 - i * 0.14, 2.468 - i * 0.030, 2.480 - i * 0.030, "slate", -sx)
        posts = [z for z in gaps[side] if not any(abs(z - s["z"]) < 0.3 and s["x"] * sx > 0 for s in D["stations"])]
        for k, z in enumerate(posts):
            if k % 2 == 0:
                stop_button(part, (sx * (IN_W - 0.014), 1.42, z), (-sx, 0))
            elif State.lod == 0:                         # an emergency hammer in its holder
                part.box((0.022, 0.21, 0.085), (sx * (IN_W - 0.010), 2.08, z), "paper", r=0)
                part.box((0.028, 0.14, 0.026), (sx * (IN_W - 0.030), 2.06, z), "red", r=0)
                part.box((0.030, 0.042, 0.072), (sx * (IN_W - 0.032), 2.145, z), "red", r=0)
        if State.lod == 0 and windows:                   # the green exit marks over two windows
            z0, z1 = windows[0]
            z = (z0 + z1) / 2
            xface(part, x - sx * 0.003, z - 0.11, z + 0.11, 2.392, 2.497, "role_DoorOperator", -sx)
            face(part, [(x - sx * 0.005, 2.420, z - 0.05), (x - sx * 0.005, 2.420, z + 0.02), (x - sx * 0.005, 2.402, z + 0.02),
                        (x - sx * 0.005, 2.4445, z + 0.075), (x - sx * 0.005, 2.487, z + 0.02), (x - sx * 0.005, 2.469, z + 0.02),
                        (x - sx * 0.005, 2.469, z - 0.05)], "paper", (-sx, 0, 0))
    # the wheelchair and pram bay opposite the middle door: a padded rest on the wall and a rail over it
    part.box((0.055, 0.34, 0.52), (-IN_W + 0.028, 1.02, 0.35), "seat_fabric", r=0.022)
    part.box((0.030, 0.40, 0.58), (-IN_W + 0.012, 1.02, 0.35), "slate_dark", r=0)
    part.tube([(-IN_W, 1.30, -0.06), (-IN_W + 0.065, 1.30, -0.02), (-IN_W + 0.065, 1.30, 0.74), (-IN_W, 1.30, 0.78)], 0.018,
              "yellow", sides=6, fillet=0.03)


def header(part):
    """The fitted panel over the windscreen with the driver's radio and the sun blinds."""
    part.box((2.04, 0.155, 0.10), (0, 2.585, IN_L - 0.055), "slate", r=0.03)
    z = IN_L - 0.106
    zface(part, z, -0.96, -0.40, 2.535, 2.640, "slate_dark", -1)
    zface(part, z - 0.001, -0.90, -0.68, 2.560, 2.615, "screen_dark", -1, kind="glow")
    zface(part, z - 0.0015, -0.87, -0.76, 2.583, 2.592, "screen", -1, kind="glow")
    if State.lod == 0:
        for i in range(5):
            zface(part, z - 0.001, -0.63 + i * 0.045, -0.605 + i * 0.045, 2.570, 2.605, "metal", -1)
        for i in range(6):
            zface(part, z, 0.34 + i * 0.09, 0.385 + i * 0.09, 2.545, 2.625, "slate_dark", -1)
        for x0, x1 in ((-1.02, -0.30), (-0.24, 0.48)):     # rolled-up sun blinds
            part.cyl(0.022, x1 - x0, ((x0 + x1) / 2, 2.488, IN_L - 0.07), "slate_dark", axis="x", sides=8, bevel=0)
            part.box((0.05, 0.022, 0.02), ((x0 + x1) / 2, 2.462, IN_L - 0.07), "metal_dark", r=0)


def floor_marks(part):
    """Edge trims along the walls, the bay outline with its wheelchair sign, and the line that keeps the cab clear."""
    y = FLOOR + 0.0015
    for sx in (-1, 1):
        yface(part, y, sx * (IN_W - 0.075), sx * (IN_W - 0.050), -IN_L + 0.2, IN_L - 1.4, "metal_dark", 1)
    x0, x1, z0, z1 = -1.08, -0.56, -0.08, 0.83
    for a, b, c, d in ((x0, x1, z0, z0 + 0.035), (x0, x1, z1 - 0.035, z1), (x0, x0 + 0.035, z0, z1), (x1 - 0.035, x1, z0, z1)):
        yface(part, y, a, b, c, d, "yellow", 1)
    cx, cz = -0.82, 0.375
    yface(part, y, cx - 0.17, cx + 0.17, cz - 0.20, cz + 0.20, "navy", 1)
    y += 0.001
    n = 12
    for i in range(n):                                   # the chair's wheel
        a, b = 2 * math.pi * i / n * 0.75 - math.pi * 0.2, 2 * math.pi * (i + 1) / n * 0.75 - math.pi * 0.2
        face(part, [(cx + r * math.cos(t), y, cz - 0.045 + r * math.sin(t)) for r, t in ((0.070, a), (0.098, a), (0.098, b), (0.070, b))],
             "paper", (0, 1, 0))
    yface(part, y, cx - 0.018, cx + 0.018, cz - 0.040, cz + 0.105, "paper", 1)                        # back
    yface(part, y, cx - 0.018, cx + 0.100, cz - 0.050, cz - 0.014, "paper", 1)                        # seat
    face(part, [(cx + 0.030 * math.cos(2 * math.pi * i / 8), y, cz + 0.145 + 0.030 * math.sin(2 * math.pi * i / 8)) for i in range(8)],
         "paper", (0, 1, 0))
    if R2:                                               # the leg and foot: without them it reads as something else from behind
        face(part, [(cx + 0.066, y, cz - 0.030), (cx + 0.096, y, cz - 0.016), (cx + 0.132, y, cz - 0.118), (cx + 0.102, y, cz - 0.132)],
             "paper", (0, 1, 0))
        yface(part, y + 0.0002, cx + 0.102, cx + 0.148, cz - 0.160, cz - 0.128, "paper", 1)


def partition_kit(part, pz):
    """Fire extinguisher and first-aid box on the saloon face of the driver's partition, under the map desk."""
    z = pz - 0.015
    x = -1.06
    part.cyl(0.062, 0.36, (x, FLOOR + 0.24, z - 0.066), "red", sides=12, bevel=0.02)
    part.cyl(0.024, 0.05, (x, FLOOR + 0.445, z - 0.066), "metal", sides=8, bevel=0)
    part.box((0.085, 0.028, 0.030), (x + 0.012, FLOOR + 0.485, z - 0.066), "rubber", r=0)
    part.tube([(x + 0.045, FLOOR + 0.475, z - 0.066), (x + 0.082, FLOOR + 0.42, z - 0.072), (x + 0.074, FLOOR + 0.28, z - 0.085)],
              0.011, "rubber", sides=5)
    for y in (FLOOR + 0.14, FLOOR + 0.34):
        part.box((0.14, 0.030, 0.016), (x, y, z - 0.128), "slate_dark", r=0)
    zface(part, z - 0.1285, x - 0.032, x + 0.032, FLOOR + 0.215, FLOOR + 0.285, "paper", -1)
    part.box((0.24, 0.18, 0.075), (-0.72, 0.80, z - 0.037), "paper", r=0.02)
    zface(part, z - 0.076, -0.745, -0.695, 0.775, 0.825, "red", -1)
    zface(part, z - 0.0762, -0.733, -0.707, 0.750, 0.850, "red", -1)
    zface(part, z - 0.0764, -0.770, -0.670, 0.787, 0.813, "red", -1)


# ================================================================== the cab
def steering_wheel(wheel, column, centre):
    """A city bus wheel about 0.5 m across (the size the game's first-person hands expect): thick rim, broad padded hub."""
    x, y, z = centre
    tilt = T(x, y, z) @ RX(-38)
    r = 0.232
    wheel.torus(r, 0.024, (0, 0, 0), "rubber", sides=30, section=8, rot=tilt)
    for start in (22, 112):                              # moulded grips at ten and two
        arc = [(r * math.cos(math.radians(a)), 0.0, r * math.sin(math.radians(a))) for a in range(start, start + 47, 9)]
        wheel.tube(arc, 0.0285, "slate_dark", sides=8, matrix=tilt)
    for angle, width in ((0, 0.050), (180, 0.050), (235, 0.038), (305, 0.038)):     # spokes, two level and two low
        a = math.radians(angle)
        u, v = math.cos(a), math.sin(a)
        outline = [(u * 0.05 - v * width, v * 0.05 + u * width), (u * (r - 0.012) - v * width * 0.55, v * (r - 0.012) + u * width * 0.55),
                   (u * (r - 0.012) + v * width * 0.55, v * (r - 0.012) - u * width * 0.55), (u * 0.05 + v * width, v * 0.05 - u * width)]
        wheel.prism(outline, -0.030, -0.006, "slate_dark", plane="xz", chamfer=0.008, matrix=tilt)
    pad = [(-0.098, 0.040), (-0.055, 0.075), (0.055, 0.075), (0.098, 0.040), (0.082, -0.060), (0.035, -0.088), (-0.035, -0.088),
           (-0.082, -0.060)]
    wheel.prism(pad, -0.050, 0.020, "slate_dark", plane="xz", chamfer=0.022, matrix=tilt)
    wheel.lathe([(0.036, 0.018), (0.034, 0.025), (0.027, 0.026), (0.027, 0.018)], (0, 0, 0), "metal", sides=16, rot=tilt)
    wheel.lathe([(0.027, 0.020), (0.022, 0.026), (0, 0.027)], (0, 0, 0), "teal", sides=16, rot=tilt)

    base, hub = Vector((x, 0.86, z + 0.30)), Vector((x, y - 0.02, z + 0.012))
    column.tube([base, hub], 0.038, "slate_dark", sides=10)
    column.tube([base.lerp(hub, 0.0), base.lerp(hub, 0.20)], 0.066, "rubber", sides=10)
    at = base.lerp(hub, 0.66)
    column.box((0.13, 0.09, 0.10), tuple(at), "slate", r=0.025, rot=RX(-52))             # the switch shroud
    for sx in (-1, 1):
        end = at + Vector((sx * 0.19, 0.030, -0.020))
        column.tube([at + Vector((sx * 0.05, 0, 0)), end], 0.015, "rubber", sides=6)
        column.tube([end, end + Vector((sx * 0.045, 0.004, -0.003))], 0.021, "slate_dark", sides=8)


def driver_seat(part, st):
    base = T(st["x"], FLOOR, st["z"] - 0.06)
    n = 2 if State.lod == 0 else 1

    def box(size, at, colour, r=0.02, rot=None, seg=1):
        part.box(size, (0, 0, 0), colour, r=r, rot=base @ T(*at) @ (rot or Matrix()), seg=seg)

    box((0.36, 0.035, 0.38), (0, 0.018, 0.0), "slate_dark", r=0.01)
    for i in range(4):                                   # the air suspension's bellows
        part.lathe([(0, 0.0), (0.088, 0.0), (0.112, 0.032), (0.088, 0.064), (0, 0.064)], (st["x"], FLOOR + 0.035 + i * 0.064, st["z"] - 0.06),
                   "rubber", sides=10)
    box((0.30, 0.10, 0.34), (0, 0.345, 0.0), "slate", r=0.025)
    part.prism(rounded_rect(-0.245, 0.245, -0.21, 0.25, 0.09, n), 0.395, 0.475, "slate_dark", plane="xz", chamfer=0.028, matrix=base)
    part.prism([(-0.17, 0.465), (0.22, 0.465), (0.245, 0.500), (0.21, 0.535), (0.05, 0.528), (-0.17, 0.525)], -0.155, 0.155,
               "seat_fabric", plane="zy", chamfer=0.026, matrix=base)
    for sx in (-1, 1):                                   # thigh bolsters
        box((0.085, 0.075, 0.40), (sx * 0.195, 0.505, 0.02), "slate", r=0.035, seg=2)
    lean = base @ T(0, 0.50, -0.21) @ RX(-10)
    shell = [(-0.19, 0.0), (0.19, 0.0), (0.245, 0.17), (0.215, 0.30), (0.245, 0.48), (0.20, 0.62), (0.11, 0.65), (-0.11, 0.65),
             (-0.20, 0.62), (-0.245, 0.48), (-0.215, 0.30), (-0.245, 0.17)]
    part.prism(shell, -0.065, 0.028, "slate_dark", plane="xy", chamfer=0.028, matrix=lean)
    part.prism(rounded_rect(-0.140, 0.140, 0.04, 0.58, 0.07, n), 0.022, 0.060, "seat_fabric", plane="xy", chamfer=0.022, matrix=lean)
    for sx in (-1, 1):                                   # side bolsters
        part.box((0.078, 0.44, 0.095), (sx * 0.185, 0.30, 0.040), "slate", r=0.035, seg=2, rot=lean)
    for x in (-0.055, 0.055):                            # the headrest on its two stems
        part.box((0.016, 0.09, 0.016), (x, 0.66, -0.02), "metal", r=0, rot=lean)
    part.box((0.25, 0.14, 0.085), (0, 0.745, -0.012), "slate_dark", r=0.036, seg=2, rot=lean)
    part.box((0.18, 0.085, 0.020), (0, 0.745, 0.032), "seat_fabric", r=0.008, rot=lean)
    for y in (0.20, 0.215):                              # lumbar stitching
        part.box((0.24, 0.006, 0.004), (0, y if y < 0.21 else 0.40, 0.061), "teal_dark", r=0, rot=lean)
    part.tube([(-0.165, 0.60, 0.035), (0.02, 0.35, 0.078), (0.175, 0.07, 0.072)], 0.012, "rubber", sides=4, matrix=lean)    # belt
    part.box((0.045, 0.06, 0.035), (0.19, 0.05, 0.075), "red", r=0, rot=lean)
    for sx in (-1, 1):                                   # armrests
        box((0.062, 0.050, 0.30), (sx * 0.285, 0.725, -0.03), "rubber", r=0.022, seg=2)
        box((0.035, 0.035, 0.05), (sx * 0.262, 0.70, -0.16), "metal_dark", r=0)
    part.tube([(st["x"] + 0.21, FLOOR + 0.42, st["z"] - 0.02), (st["x"] + 0.245, FLOOR + 0.40, st["z"] + 0.12)], 0.014, "slate_dark", sides=6)
    part.box((0.045, 0.040, 0.075), (st["x"] + 0.246, FLOOR + 0.40, st["z"] + 0.13), "metal", r=0.012)


def dial(dash, at, radius, needle, ticks=9):
    """A round gauge in the plane of `at` (local y out of the face, local z up)."""
    dash.lathe([(radius + 0.013, -0.006), (radius + 0.010, 0.012), (radius, 0.012), (radius, 0.002)], (0, 0, 0), "metal", sides=18, rot=at)
    dash.cyl(radius, 0.004, (0, 0.003, 0), "ink", sides=18, bevel=0, rot=at)
    if State.lod:
        return
    for k in range(ticks):
        a = math.radians(220 - k * 260 / (ticks - 1))
        c, s = math.cos(a), math.sin(a)
        pts = [(radius * rr * c - ww * s, 0.0056, radius * rr * s + ww * c) for rr, ww in
               ((0.70, 0.0028), (0.90, 0.0028), (0.90, -0.0028), (0.70, -0.0028))]
        dash.add(pts, [[0, 1, 2, 3]], "red" if k >= ticks - 2 else "paper", matrix=at, solid=False,
                 hint=lambda q, n=at.to_3x3() @ Vector((0, 1, 0)): n)
    a = math.radians(needle)
    c, s = math.cos(a), math.sin(a)
    dash.add([(-0.006 * s, 0.008, 0.006 * c), (radius * 0.80 * c, 0.008, radius * 0.80 * s), (0.006 * s, 0.008, -0.006 * c)], [[0, 1, 2]],
             "lamp_amber", kind="glow", matrix=at, solid=False, hint=lambda q, n=at.to_3x3() @ Vector((0, 1, 0)): n)
    dash.cyl(0.011, 0.008, (0, 0.010, 0), "metal_dark", sides=8, bevel=0, rot=at)


def cluster(dash, cx, y1, zf):
    """The instrument binnacle: two round gauges either side of a colour information screen, under a soft black visor."""
    face_at = T(cx, y1 + 0.052, zf + 0.165) @ RX(-60)
    dash.box((0.56, 0.030, 0.215), (0, -0.012, 0), "slate_dark", r=0.012, rot=face_at)
    hood = [(-0.30, y1 - 0.01), (0.30, y1 - 0.01), (0.295, y1 + 0.10), (0.22, y1 + 0.172), (-0.22, y1 + 0.172), (-0.295, y1 + 0.10)]
    dash.prism([(cx + px, py) for px, py in hood], zf + 0.222, zf + 0.300, "rubber", plane="xy", chamfer=0.026)
    for dx, needle in ((-0.175, 100), (0.175, 148)):
        dial(dash, face_at @ T(dx, 0.004, -0.004), 0.076, needle)

    def quad(x0, x1, z0, z1, lift, colour):
        dash.add([(x0, lift, z0), (x1, lift, z0), (x1, lift, z1), (x0, lift, z1)], [[0, 1, 2, 3]], colour, kind="glow", matrix=face_at,
                 solid=False, hint=lambda q, n=face_at.to_3x3() @ Vector((0, 1, 0)): n)

    dash.box((0.176, 0.010, 0.142), (0, 0.000, 0.004), "rubber", r=0, rot=face_at)
    quad(-0.080, 0.080, -0.060, 0.068, 0.0062, "screen_dark")
    if State.lod == 0:
        quad(-0.070, 0.070, 0.048, 0.056, 0.0072, "screen")
        if not R2:      # the second city bus leaves its screen blank: the game writes the speed there (DashReadout.cs)
            lettering(dash, "00", 0.042, 0.007, lambda u, v, d: tuple(face_at @ Vector((u, 0.0072 + d, 0.008 + v))), 0.002, "paper")
        for i, w in enumerate((0.11, 0.08, 0.10)):
            quad(-0.060, -0.060 + w, -0.028 - i * 0.012, -0.022 - i * 0.012, 0.0072, "screen" if i != 1 else "sign")
    for i, colour in enumerate(("screen", "lamp_amber", "lamp", "screen", "lamp_tail", "screen", "lamp_amber")):      # tell-tales
        x = -0.135 + i * 0.045
        quad(x - 0.011, x + 0.011, -0.099, -0.087, 0.0045, colour)


def cab(parts):
    """The driver's position: fascia, instruments, switchgear, screens, pedals, wheel and seat."""
    from layout import SOLIDS
    from model_stations import c, top
    dash = parts["dashboard"]
    dd, dk = SOLIDS["dashboard_driver"], SOLIDS["dashboard_kerb"]
    x0, x1 = dd["x"] - dd["w"] / 2, dd["x"] + dd["w"] / 2
    zf, zb = dd["z"] - dd["l"] / 2, dd["z"] + dd["l"] / 2
    y1 = top("dashboard_driver")
    cx = c("Driver")[0]
    side = [(zf + 0.02, 0.90), (zb, 0.90), (zb, y1), (zf + 0.20, y1), (zf + 0.04, y1 - 0.075), (zf, y1 - 0.14)]
    dash.prism(side, x0, x1, "slate", plane="zy", chamfer=0.035)
    for x in (x0 + 0.07, x1 - 0.07):
        dash.box((0.14, 0.54, 0.34), (x, FLOOR + 0.27, zb - 0.17), "slate_dark", r=0.04, seg=2)
    dash.box((x1 - x0 - 0.20, 0.50, 0.05), ((x0 + x1) / 2, FLOOR + 0.27, zb - 0.03), "rubber", r=0.012)
    dash.box((x1 - x0 - 0.04, 0.014, 0.016), ((x0 + x1) / 2, 0.958, zf + 0.012), "teal", r=0)
    cluster(dash, cx, y1, zf)

    ytop = y1
    if State.lod < 2:                                    # switch banks either side of the binnacle: small rockers with a light in each
        for bank, (bx0, cols) in enumerate(((cx + 0.335, 3), (x0 + 0.055, 3))):
            for row in range(2):
                bz = zf + 0.115 + row * 0.085
                if bank:
                    bz = zf + 0.215 + row * 0.075
                dash.box((cols * 0.052 + 0.014, 0.012, 0.068), (bx0 + (cols - 1) * 0.026, ytop + 0.002, bz), "rubber", r=0)
                for i in range(cols):
                    bx = bx0 + i * 0.052
                    dash.box((0.036, 0.020, 0.050), (bx, ytop + 0.014, bz), "slate_dark", r=0, rot=RX(10 if (i + row) % 2 else -10))
                    if State.lod == 0:
                        lit = ("screen", "lamp_amber", "screen", "lamp", "screen", "lamp_tail")[(i + 3 * row + 2 * bank) % 6]
                        yface(dash, ytop + 0.0285, bx - 0.010, bx + 0.010, bz - 0.006, bz + 0.004, lit, 1, kind="glow")
        hx, hz = x0 + 0.13, zf + 0.405                   # the hazard switch: red, with its triangle
        dash.cyl(0.048, 0.022, (hx, ytop + 0.010, hz), "metal_dark", sides=12)
        dash.cyl(0.034, 0.020, (hx, ytop + 0.026, hz), "red", sides=12)
        if State.lod == 0:
            face(dash, [(hx - 0.020, ytop + 0.0368, hz - 0.012), (hx + 0.020, ytop + 0.0368, hz - 0.012), (hx, ytop + 0.0368, hz + 0.022)],
                 "paper", (0, 1, 0))
    if State.lod == 0:                                   # demister slots along the foot of the windscreen
        for i in range(7):
            yface(dash, ytop + 0.0015, x0 + 0.08 + i * 0.125, x0 + 0.17 + i * 0.125, zb - 0.055, zb - 0.040, "rubber", 1)
        for i, colour in enumerate(("screen", "lamp_amber")):       # the two door buttons, beside the driver's right hand
            bx = x1 - 0.085 - i * 0.075
            dash.cyl(0.027, 0.014, (bx, ytop + 0.006, zf + 0.33), "metal", sides=10, bevel=0)
            dash.cyl(0.020, 0.014, (bx, ytop + 0.014, zf + 0.33), colour, sides=10, bevel=0, kind="glow")

    # the ticket and route terminal on its stalk, turned to the driver
    screen = T(x1 + 0.17, ytop + 0.10, zf + 0.37) @ RY(-20) @ RX(-12)
    dash.tube([(x1 + 0.17, ytop - 0.12, zf + 0.40), (x1 + 0.17, ytop + 0.04, zf + 0.39)], 0.018, "slate_dark", sides=6)
    dash.box((0.33, 0.165, 0.038), (0, 0, 0), "rubber", r=0.015, rot=screen)
    dash.box((0.29, 0.128, 0.006), (0, 0.002, -0.022), "screen_dark", r=0, rot=screen, kind="glow")
    if State.lod == 0:
        dash.box((0.26, 0.016, 0.002), (0.0, 0.052, -0.026), "screen", r=0, rot=screen, kind="glow")
        dash.box((0.22, 0.007, 0.002), (-0.015, -0.012, -0.026), "screen", r=0, rot=screen, kind="glow")
        for k in (-0.110, -0.035, 0.040, 0.095):
            dash.box((0.020, 0.020, 0.003), (k, -0.012, -0.027), "sign", r=0, rot=screen, kind="glow")
        for k in range(3):
            dash.box((0.070, 0.014, 0.002), (-0.085 + k * 0.085, -0.048, -0.026), "metal", r=0, rot=screen)

    # gear lever in its gate beside the driver, and the parking brake behind it
    gx, gz = x1 - 0.17, zf - 0.035
    dash.box((0.14, 0.10, 0.16), (gx, 0.93, zf + 0.04), "slate_dark", r=0.024)
    dash.box((0.03, 0.012, 0.11), (gx, 0.985, zf + 0.02), "ink", r=0)
    dash.tube([(gx, 0.97, zf + 0.03), (gx - 0.018, 1.155, gz)], 0.018, "metal", sides=8)
    dash.cyl(0.040, 0.060, (gx - 0.015, 1.02, zf + 0.022), "rubber", sides=10)
    dash.ball(0.047, (gx - 0.018, 1.185, gz), "rubber", sides=10, rings=6)
    dash.cyl(0.022, 0.006, (gx - 0.018, 1.232, gz), "metal", sides=10, bevel=0)
    dash.tube([(gx + 0.105, 0.92, zf + 0.02), (gx + 0.125, 1.08, zf - 0.035)], 0.018, "metal_dark", sides=8)
    dash.tube([(gx + 0.122, 1.055, zf - 0.027), (gx + 0.133, 1.14, zf - 0.056)], 0.028, "rubber", sides=8)
    dash.cyl(0.018, 0.012, (gx + 0.134, 1.147, zf - 0.059), "red", sides=8, bevel=0)

    # the low shelf on the kerb side
    k0, k1 = dk["x"] - dk["w"] / 2, dk["x"] + dk["w"] / 2
    zk, zk1, yk = dk["z"] - dk["l"] / 2, dk["z"] + dk["l"] / 2, top("dashboard_kerb")
    dash.box((k1 - k0, yk - FLOOR - 0.03, zk1 - zk - 0.02), ((k0 + k1) / 2, (FLOOR + yk - 0.03) / 2, (zk + zk1) / 2 + 0.01), "slate",
             r=0.035, seg=2)
    dash.box((k1 - k0 + 0.01, 0.035, zk1 - zk), ((k0 + k1) / 2, yk - 0.018, (zk + zk1) / 2), "slate_dark", r=0.012)
    if State.lod == 0:
        dash.box((0.46, 0.36, 0.012), (k0 + 0.30, 0.72, zk + 0.012), "slate_dark", r=0)        # fuse cover with its two locks
        for dx in (0.11, 0.49):
            dash.cyl(0.016, 0.010, (k0 + dx, 0.86, zk + 0.004), "metal", axis="z", sides=8, bevel=0)
        for i in range(5):
            zface(dash, zk + 0.0085, k1 - 0.42, k1 - 0.12, 0.60 + i * 0.052, 0.62 + i * 0.052, "rubber", -1)
        dash.cyl(0.034, 0.085, (k1 - 0.12, yk + 0.042, zk + 0.09), "teal", sides=12)            # the driver's mug
        dash.cyl(0.027, 0.004, (k1 - 0.12, yk + 0.086, zk + 0.09), "wood_dark", sides=12, bevel=0)
        dash.box((0.22, 0.006, 0.13), (k0 + 0.20, yk + 0.003, zk + 0.09), "paper", r=0, rot=RY(12))
        dash.box((0.14, 0.004, 0.014), (k0 + 0.20, yk + 0.008, zk + 0.10), "teal", r=0, rot=RY(12))

    pedals = parts["driver_pedals"]
    zped = zf + 0.04
    pedals.box((0.62, 0.02, 0.30), (cx + 0.02, FLOOR + 0.010, zped + 0.02), "slate_dark", r=0.006)
    for dx, w, h in ((-0.15, 0.15, 0.17), (0.17, 0.095, 0.24)):
        rot = T(cx + dx, FLOOR + 0.090, zped) @ RX(-38)
        pedals.box((w, 0.034, h), (0, 0, 0), "rubber", r=0.010, rot=rot)
        if State.lod == 0:
            for k in (-2, -1, 0, 1, 2):
                yface_at(pedals, rot, w * 0.40, k * h * 0.17, 0.006, "metal_dark")
        pedals.tube([(cx + dx, FLOOR + 0.015, zped + 0.06), (cx + dx, FLOOR + 0.078, zped + 0.02)], 0.014, "metal_dark", sides=6)

    centre = c("Driver")
    steering_wheel(parts["control_Driver"], parts["steering_column"], centre)
    driver_seat(parts["driver_seat"], STATIONS["Driver"])


def yface_at(part, rot, half, z, depth, colour):
    part.add([(-half, 0.0172, z - depth), (half, 0.0172, z - depth), (half, 0.0172, z + depth), (-half, 0.0172, z + depth)],
             [[0, 1, 2, 3]], colour, matrix=rot, solid=False, hint=lambda q, n=rot.to_3x3() @ Vector((0, 1, 0)): n)
