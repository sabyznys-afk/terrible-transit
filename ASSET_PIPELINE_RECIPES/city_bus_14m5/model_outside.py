"""Everything seen from the street: trim, lamps, signs, mirrors, wheel arches, wheels and the roof."""
import math

from mathutils import Matrix, Vector

import kit
from kit import RX, RY, RZ, State, T, circle, lettering, rounded_rect, text_width
from layout import ARCH_R, AXLES, BELLY, D, FINISH, FLOOR, HALF_L, HALF_W, HATCH, LIFT, R2, ROOF, V, WHEEL_R
from model_shell import OUTER, DOOR_TOP
import model_city
import model_r2

F, R = HALF_L, -HALF_L


def sweep(part, s_values, section, colour, ends=True):
    """A cross-section of (out, height) points carried along the body outline."""
    n = len(section)
    verts = []
    for s in s_values:
        for out, y in section:
            (x, z), _ = OUTER.point(s, out)
            verts.append((x, y, z))
    faces = []
    for i in range(len(s_values) - 1):
        for k in range(n):
            j = (k + 1) % n
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
    if ends:
        faces.append(tuple(range(n))[::-1])
        faces.append(tuple((len(s_values) - 1) * n + k for k in range(n)))
    part.add(verts, faces, colour)


def bumpers(parts):
    for name, wall, end in (("bumper_front", "front", F), ("bumper_rear", "rear", R)):
        part = parts[name]
        mid = 0.0 if wall == "front" else OUTER.rear_mid
        # walk from one corner to the other through the middle of the end wall
        n = 5 if State.lod == 0 else 3
        corner = OUTER.r * math.asin(min(1.0, (V["bumper_corner"] - OUTER.a) / OUTER.r))
        offsets = [-(OUTER.a + corner * k / n) for k in range(n, 0, -1)] + [-OUTER.a, 0.0, OUTER.a] + [OUTER.a + corner * k / n for k in range(1, n + 1)]
        values = [mid + o for o in offsets]
        section = [(-0.03, 0.31), (0.035, 0.30), (0.066, 0.35), (0.066, 0.60), (0.035, 0.655), (-0.03, 0.645)]
        sweep(part, values, section, "rubber")
        if State.lod == 0:
            sweep(part, values, [(0.060, 0.455), (0.074, 0.465), (0.074, 0.505), (0.060, 0.515)], "metal")
            for x in (-0.78, 0.78):
                part.box((0.16, 0.05, 0.03), (x, 0.375, end + (0.062 if end > 0 else -0.062)), "metal_dark", r=0.01)


def plates(parts):
    for name, z, facing in (("number_plate_front", F + 0.079, 1), ("number_plate_rear", R - 0.079, -1)):
        part = parts[name]
        part.box((0.52, 0.12, 0.012), (0, 0.50, z + facing * 0.004), "paper", r=0.004)
        if State.lod == 0:
            lettering(part, V["plate"], 0.075, 0.013, lambda u, v, d, z=z, f=facing: (-f * u, 0.50 + v, z + f * (0.0095 + d)), 0.0025, "ink", kind="toy")


def grilles(parts):
    front = parts["front_grille"]
    front.box((0.90, 0.18, 0.03), (0, 0.84, F + 0.004), "rubber", r=0.012)
    if State.lod < 2:
        for i in range(3):
            front.box((0.80, 0.018, 0.012), (0, 0.79 + i * 0.05, F + 0.0188), "metal", r=0.004)
        front.cyl(0.05, 0.014, (0, 0.84, F + 0.0215), "amber", axis="z", sides=14)
        front.cyl(0.027, 0.006, (0, 0.84, F + 0.0305), "teal", axis="z", sides=12)
    rear = parts["rear_engine_grille"]
    rear.box((1.30, 0.40, 0.016), (0, 0.98, R - 0.002), "teal_dark", r=0.007)
    for i in range(5):
        rear.box((1.14, 0.036, 0.022), (0, 0.83 + i * 0.072, R - 0.0145), "rubber", r=0.008)
    if State.lod == 0:
        for x in (-0.61, 0.61):
            for y in (0.815, 1.145):
                rear.cyl(0.014, 0.008, (x, y, R - 0.012), "metal", axis="z", sides=8)


def lamps(parts):
    for side, x in (("left", -V["lamp_x"]), ("right", V["lamp_x"])):
        head = parts[f"headlight_{side}"]
        outboard = 1 if x > 0 else -1
        head.box((0.42, 0.22, 0.05), (x, 0.84, F - 0.000), "off_white", r=0.02, seg=2)
        head.torus(0.076, 0.013, (x - outboard * 0.065, 0.84, F + 0.026), "metal", axis="z", sides=14, section=4)
        head.lathe([(0, 0.0), (0.066, 0.0), (0.066, 0.012), (0.045, 0.028), (0, 0.035)], (x - outboard * 0.065, 0.84, F + 0.014),
                   "lamp", axis="z", sides=16, kind="glow")
        head.box((0.085, 0.13, 0.026), (x + outboard * 0.115, 0.84, F + 0.028), "lamp_amber", r=0.012, kind="glow")
        if State.lod < 2:
            head.ring(rounded_rect(x - 0.232, x + 0.232, 0.707, 0.973, 0.085, 2), rounded_rect(x - 0.196, x + 0.196, 0.743, 0.937, 0.055, 2),
                      F - 0.005, F + 0.037, "metal", chamfer=0.012)
        tail = parts[f"tail_light_{side}"]
        tx = x * 1.2
        if State.lod < 2:
            tail.ring(rounded_rect(tx - 0.11, tx + 0.11, 0.725, 1.375, 0.09, 2), rounded_rect(tx - 0.078, tx + 0.078, 0.757, 1.343, 0.06, 2),
                      R + 0.005, R - 0.038, "metal", chamfer=0.012)
        tail.box((0.19, 0.62, 0.05), (tx, 1.05, R - 0.000), "off_white", r=0.022, seg=2)
        tail.box((0.12, 0.26, 0.036), (tx, 0.92, R - 0.028), "lamp_tail", r=0.016, kind="glow")
        tail.box((0.12, 0.13, 0.036), (tx, 1.15, R - 0.028), "lamp_amber", r=0.016, kind="glow")
        tail.box((0.12, 0.075, 0.03), (tx, 1.285, R - 0.030), "lamp", r=0.012)


def signs(parts):
    front = parts["destination_sign_front"]
    wide, inner, number_x = V["sign_front"]
    number, place = V.get("sign", ("11", "HARBOUR"))
    front.box((wide, 0.245, 0.065), (0, 2.592, F - 0.040), "off_white", r=0.022, seg=2)
    front.box((inner, 0.19, 0.012), (0, 2.592, F - 0.007), "ink", r=0.004)
    front.box((0.26, 0.15, 0.008), (number_x, 2.592, F + 0.002), "sign", r=0.004, kind="glow")
    # viewed from ahead, the reader's right is the driver side (-x)
    lettering(front, number, 0.11, 0.022, lambda u, v, d: (number_x - u, 2.592 + v, F + 0.006 + d), 0.004, "ink", kind="toy")
    lettering(front, place, 0.125, 0.021, lambda u, v, d: (-0.13 - u, 2.592 + v, F - 0.0012 + d), 0.006, "sign")

    rear = parts["route_number_rear"]
    rear.box((0.44, 0.19, 0.06), (0, 2.625, R - 0.000), "off_white", r=0.02, seg=2)
    rear.box((0.36, 0.15, 0.012), (0, 2.625, R - 0.030), "ink", r=0.004)
    lettering(rear, number, 0.11, 0.022, lambda u, v, d: (u, 2.625 + v, R - 0.0355 - d), 0.005, "sign")

    side = parts["body_upper"]
    side.box((0.02, 0.17, 0.92), (HALF_W + 0.007, 2.585, V["side_sign_z"]), "off_white", r=0.008)
    side.box((0.008, 0.13, 0.84), (HALF_W + 0.017, 2.585, V["side_sign_z"]), "ink", r=0.003)
    if State.lod < 2:
        lettering(side, f"{number} {place}", 0.082, 0.014, lambda u, v, d: (HALF_W + 0.0212 + d, 2.585 + v, V["side_sign_z"] + u), 0.003, "sign")


def mirrors(parts):
    for name, s in (("mirror_left", -1), ("mirror_right", 1)):
        part = parts[name]
        root, elbow, tip, foot = V["mirror_x"]
        part.tube([(s * root, 2.62, F - 0.30), (s * elbow, 2.638, F + 0.06), (s * tip, 2.46, F + 0.19), (s * tip, 2.34, F + 0.20)],
                  0.030, "rubber", sides=8, fillet=0.09)
        part.cyl(0.055, 0.04, (s * foot, 2.62, F - 0.30), "rubber", axis="x", sides=10)
        cx, cy, cz = s * tip, 2.12, F + 0.20
        outline = rounded_rect(cx - 0.095, cx + 0.095, cy - 0.25, cy + 0.25, 0.085, 4 if State.lod == 0 else 1)
        part.prism(outline, cz - 0.07, cz + 0.07, "teal", plane="xy", chamfer=0.035)
        part.prism(rounded_rect(cx - 0.072, cx + 0.072, cy - 0.205, cy + 0.205, 0.065, 4 if State.lod == 0 else 1),
                   cz - 0.078, cz - 0.066, "metal", plane="xy", chamfer=0.004)
        part.box((0.13, 0.05, 0.016), (cx, cy - 0.18, cz + 0.068), "lamp_amber", r=0.0, kind="glow")
        if State.lod < 2:
            part.ring(rounded_rect(cx - 0.084, cx + 0.084, cy - 0.218, cy + 0.218, 0.072, 1),
                      rounded_rect(cx - 0.068, cx + 0.068, cy - 0.20, cy + 0.20, 0.06, 1),
                      cz - 0.066, cz - 0.090, "rubber", chamfer=0.006)
            part.box((0.022, 0.011, 0.02), (cx - s * 0.02, cy + 0.11, cz - 0.075), "paper", r=0)      # a glint
            part.tube([(cx, cy - 0.24, cz), (cx, cy - 0.31, cz)], 0.018, "rubber", sides=6)
            part.lathe([(0, -0.05), (0.064, -0.045), (0.075, 0.0), (0.062, 0.03), (0, 0.04)], (cx, cy - 0.37, cz), "teal", axis="z", sides=8)
            part.lathe([(0, -0.072), (0.038, -0.064), (0.054, -0.048), (0, -0.046)], (cx, cy - 0.37, cz), "metal", axis="z", sides=8)


def wipers(parts):
    """Parked along the bottom of the windscreen, clear of the driver's view."""
    part = parts["windscreen_wipers"]
    z = F + 0.020
    for bx, tx in ((0.74, 0.34), (-0.12, -0.52)):
        part.cyl(0.030, 0.035, (bx, 0.985, F + 0.010), "rubber", axis="z", sides=10)
        part.tube([(bx, 0.985, z + 0.010), (tx, 1.004, z + 0.016)], 0.013, "rubber", sides=6)
        part.tube([(tx - 0.27, 1.006, z + 0.004), (tx + 0.27, 1.006, z + 0.004)], 0.016, "rubber", sides=6)
        part.box((0.035, 0.034, 0.02), (tx, 1.004, z + 0.014), "metal_dark", r=0)


def arches(parts):
    trim = parts["wheel_arch_trims"]
    n = 9 if State.lod == 0 else 7
    a0, a1 = math.radians(-20), math.radians(200)
    for z in AXLES.values():
        for sx in (-1, 1):
            # flared half ring around the opening
            section = [(ARCH_R - 0.012, HALF_W - 0.004), (ARCH_R - 0.012, HALF_W + 0.004), (ARCH_R + 0.008, HALF_W + 0.008),
                       (WHEEL_R + 0.115, HALF_W + 0.008), (WHEEL_R + 0.132, HALF_W - 0.006)]
            verts = []
            for i in range(n + 1):
                a = a0 + (a1 - a0) * i / n
                for radius, out in section:
                    verts.append((sx * out, WHEEL_R + radius * math.sin(a), z + radius * math.cos(a)))
            m = len(section)
            faces = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n) for k in range(m)]
            faces += [tuple(range(m))[::-1], tuple(n * m + k for k in range(m))]
            trim.add(verts, faces, "slate_dark")
            # wheel well: a dark half drum inside the body and the ring that closes the gap to the opening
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


def body_details(parts):
    lower, upper, band = parts["body_lower"], parts["body_upper"], parts["body_window_band"]
    if State.lod == 2:
        return
    # rubbing strip along the skirt, between doors and wheels
    for sx in (-1, 1) if V.get("rubbing_strip", True) else ():
        gaps = [(z - 0.55, z + 0.55) for z in AXLES.values()]
        if sx > 0:
            gaps += [(d["z"] - d["width"] / 2 - 0.02, d["z"] + d["width"] / 2 + 0.02) for d in D["doors"]]
        gaps.sort()
        start = -V["skirt_z"]
        for a, b in gaps + [(V["skirt_z"], 9.0)]:
            if a - start > 0.15:
                lower.box((0.016, 0.055, a - start), (sx * (HALF_W + 0.002), 0.55, (a + start) / 2), "rubber", r=0.006)
            start = max(start, b)
    if State.lod == 0:
        # service hatches: a proud frame, a handle and marker lamps
        for sx, z0, z1 in V["hatches"]:
            x = sx * (HALF_W + 0.001)
            n = 2
            lower.ring(rounded_rect(z0, z1, 0.60, 0.90, 0.05, n), rounded_rect(z0 + 0.016, z1 - 0.016, 0.616, 0.884, 0.035, n),
                       0.0, 0.005, "teal_dark", chamfer=0, mapping=lambda p, d, x=x, s=sx: (x + s * d, p[1], p[0]))
            lower.box((0.012, 0.03, 0.13), (x + sx * 0.004, 0.84, (z0 + z1) / 2), "metal", r=0.004)
        for sx in (-1, 1):
            for z in V["marker_z"]:
                lower.box((0.012, 0.055, 0.11), (sx * (HALF_W + 0.004), 0.68, z), "lamp_amber", r=0.005, kind="glow")
        lower.cyl(0.07, 0.012, (-HALF_W - 0.004, 0.76, V["filler_z"]), "metal", axis="x", sides=14)
        lower.cyl(0.02, 0.008, (-HALF_W - 0.012, 0.76, V["filler_z"]), "metal_dark", axis="x", sides=8)
    # drip rail under the roof edge and ribs on the roof
    for sx in (-1, 1):
        upper.box((0.02, 0.028, V["drip"]), (sx * (HALF_W + 0.002), 2.705, 0), "metal", r=0.008)
    for x in (-V["rib_x"], V["rib_x"]):
        for z0, z1 in V["ribs"]:
            upper.box((0.07, 0.022, z1 - z0), (x, ROOF + 0.006, (z0 + z1) / 2), "off_white", r=0.009)
    # marker lamps at the four corners of the roof edge, two roof vents and a radio aerial
    for sx in (-1, 1):
        for z, colour in ((HALF_L - 0.42, "lamp_amber"), (-HALF_L + 0.42, "lamp_tail")):
            upper.box((0.075, 0.045, 0.17), (sx * (HALF_W - 0.075), ROOF - 0.022, z), "metal", r=0.016)
            upper.box((0.055, 0.04, 0.12), (sx * (HALF_W - 0.060), ROOF + 0.002, z), colour, r=0.018, kind="glow")
    for z in V["vents"]:
        upper.prism(rounded_rect(-0.42, 0.42, z - 0.30, z + 0.30, 0.12, 2), ROOF - 0.01, ROOF + 0.05, "off_white", plane="xz",
                    chamfer=0.022, low_edge=False, caps=(False, True))
        for k in range(3):
            upper.box((0.52, 0.016, 0.05), (0, ROOF + 0.05, z - 0.13 + k * 0.13), "slate", r=0)
    ax, az = V["aerial"]
    upper.cyl(0.07, 0.05, (ax, ROOF + 0.02, az), "slate_dark", sides=10)
    upper.tube([(ax, ROOF + 0.03, az), (ax, ROOF + 0.36, az - 0.15)], 0.016, "rubber", sides=5)
    upper.ball(0.032, (ax, ROOF + 0.36, az - 0.15), "amber", sides=8, rings=4)

    # door tracks and steps
    for door in D["doors"]:
        band.box((0.03, 0.065, door["width"] + 0.06), (HALF_W + 0.001, DOOR_TOP + 0.04, door["z"]), "metal_dark", r=0.01)
        lower.box((0.03, 0.05, door["width"] + 0.02), (HALF_W - 0.006, FLOOR - 0.045, door["z"]), "metal", r=0.008)


def wheels(parts):
    sides = 28 if State.lod == 1 else 20       # the middle level halves these, so it asks for more to stay round
    hub = 24 if State.lod == 1 else 14
    for axle, z in AXLES.items():
        for side, sx in (("l", -1), ("r", 1)):
            hub_x = V["wheel_x"]
            centre = (sx * hub_x, WHEEL_R, z)
            tyre = parts[f"wheel_{axle}{side}_tyre"]
            profile = [(0.255, -0.13), (0.345, -0.15), (0.40, -0.11), (0.40, -0.035), (0.384, 0.0), (0.40, 0.035), (0.40, 0.11),
                       (0.345, 0.15), (0.255, 0.13)]          # the bore is filled by the rim, so it has no faces
            if State.lod:
                profile = [(0.255, -0.13), (0.34, -0.15), (0.40, -0.11), (0.40, 0.11), (0.34, 0.15), (0.255, 0.13), (0.255, -0.13)]
            tyre.lathe(profile, centre, "rubber", axis="x", sides=sides)
            if State.lod == 0:
                for i in range(18):                             # a flat painted ring, not a solid torus
                    a, b = math.pi * i / 9, math.pi * (i + 1) / 9
                    tyre.add([(sx * (hub_x + 0.1497), WHEEL_R + rr * math.sin(t), z + rr * math.cos(t))
                              for rr, t in ((0.318, a), (0.345, a), (0.345, b), (0.318, b))], [[0, 1, 2, 3]], "off_white",
                             solid=False, hint=lambda c, s=sx: (s, 0, 0))
            rim = parts[f"wheel_{axle}{side}_rim"]
            # profile measured outward from the axle centre plane
            # the dish stays outside x = 1.09 + 0.09: the cabin's inner wall runs behind the wheel at x = 1.18
            shape = [(0, -0.10), (0.255, -0.10), (0.262, 0.12), (0.264, 0.138), (0.236, 0.142), (0.218, 0.116), (0.17, 0.100),
                     (0.11, 0.104), (0.092, 0.122), (0.075, 0.128), (0, 0.130)]
            if State.lod:
                shape = [(0, -0.10), (0.255, -0.10), (0.264, 0.138), (0.22, 0.108), (0.08, 0.108), (0, 0.125)]
            rim.lathe([(r, sx * h) for r, h in shape], centre, "metal", axis="x", sides=hub)
            rim.lathe([(r, sx * h) for r, h in [(0, 0.12), (0.058, 0.12), (0.052, 0.142), (0.030, 0.153), (0, 0.156)]], centre,
                      "amber", axis="x", sides=10)
            if State.lod == 0:
                for i in range(6):                              # hand holes, flat on the dish
                    a = math.pi * i / 3 + math.pi / 2
                    rim.add([(sx * (hub_x + 0.108 + max(0.0, rr - 0.17) * 0.35), WHEEL_R + rr * math.sin(a + da), z + rr * math.cos(a + da))
                             for rr, da in ((0.140, 0.0), (0.160, -0.20), (0.196, -0.17), (0.210, 0.0), (0.196, 0.17), (0.160, 0.20))],
                            [[0, 1, 2, 3, 4, 5]], "slate_dark", solid=False, hint=lambda c, s=sx: (s, 0, 0))
                for i in range(8):                              # wheel nuts round the cap
                    a = math.pi * i / 4
                    rim.lathe([(0.020, 0.0), (0.013, sx * 0.024), (0, sx * 0.026)],
                              (sx * (hub_x + 0.116), WHEEL_R + 0.090 * math.sin(a), z + 0.090 * math.cos(a)), "metal_dark", axis="x", sides=5)


# ------------------------------------------------------------------ roof
def roof(parts):
    walk, h = D["roofWalk"], HATCH
    solids = {s["id"]: s for s in D["roofSolids"]}
    # guard rail: one bent 7 cm tube at one height on four posts (the mid rail and the middle posts are gone)
    rails = parts["roof_guard_rails"]
    rr = 0.035
    top = ROOF + walk["rail"] + 0.025 - rr
    x0, x1, z0, z1 = walk["x0"] - 0.02, walk["x1"] + 0.02, walk["z0"], walk["z1"]
    rails.tube([(x0, top, z1), (x0, top, z0), (x1, top, z0), (x1, top, z1)], rr, "yellow", sides=8, fillet=0.18, fillet_steps=3)
    for z in (z0 + 0.20, z1):
        for x in (x0, x1):
            rails.cyl(0.034, top - ROOF, (x, (ROOF + top) / 2, z), "yellow", sides=8, bevel=0)
            rails.cyl(0.065, 0.026, (x, ROOF + 0.013, z), "metal", sides=10, bevel=0)
    for x in (x0, x1):
        rails.ball(rr, (x, top, z1), "yellow", sides=10, rings=4)

    # hatch
    size = h["size"]
    rim = parts["roof_hatch_rim"]
    rim.ring(rounded_rect(h["x"] - size / 2 - 0.05, h["x"] + size / 2 + 0.05, h["z"] - size / 2 - 0.05, h["z"] + size / 2 + 0.05, 0.08, 3),
             rounded_rect(h["x"] - size / 2, h["x"] + size / 2, h["z"] - size / 2, h["z"] + size / 2, 0.02, 3),
             0.0, 0.04, "metal", chamfer=0.01, mapping=lambda p, d: (p[0], ROOF + d, p[1]))
    lid = parts["roof_hatch_lid"]
    lid.prism(rounded_rect(h["x"] - size / 2 - 0.03, h["x"] + size / 2 + 0.03, h["z"] - size / 2 - 0.03, h["z"] + size / 2 + 0.03, 0.09, 3),
              ROOF + 0.04, ROOF + 0.085, "teal", plane="xz", chamfer=0.016)
    lid.prism(rounded_rect(h["x"] - size / 2 + 0.07, h["x"] + size / 2 - 0.07, h["z"] - size / 2 + 0.07, h["z"] + size / 2 - 0.12, 0.07, 3),
              ROOF + 0.08, ROOF + 0.10, "teal_light", plane="xz", chamfer=0.01)
    hz = h["z"] + 0.22
    lid.tube([(h["x"] - 0.15, ROOF + 0.075, hz), (h["x"] - 0.15, ROOF + 0.11, hz), (h["x"] + 0.15, ROOF + 0.11, hz),
              (h["x"] + 0.15, ROOF + 0.075, hz)], 0.02, "yellow", sides=8, fillet=0.03)
    for x in (h["x"] - 0.22, h["x"] + 0.22):
        lid.cyl(0.022, 0.11, (x, ROOF + 0.055, h["z"] - size / 2 - 0.028), "metal", axis="x", sides=8)

    # luggage rack
    s = solids["luggage_rack"]
    rack = parts["roof_luggage_rack"]
    base = s["y"] - s["h"] / 2
    for i in range(7):
        rack.box((s["w"], 0.04, 0.10), (s["x"], base + 0.03, s["z"] - s["l"] / 2 + 0.1 + i * (s["l"] - 0.2) / 6), "wood", r=0.012)
    for dx in (-s["w"] / 2, s["w"] / 2):
        rack.box((0.04, 0.035, s["l"]), (s["x"] + dx, base + 0.125, s["z"]), "slate_dark", r=0.012)
        rack.box((0.04, 0.03, s["l"]), (s["x"] + dx, base + 0.03, s["z"]), "slate_dark", r=0.01)
        for i in range(5):
            rack.box((0.034, 0.09, 0.04), (s["x"] + dx, base + 0.08, s["z"] - s["l"] / 2 + 0.03 + i * (s["l"] - 0.06) / 4), "slate_dark", r=0)
    for dz in (-s["l"] / 2 + 0.02, s["l"] / 2 - 0.02):
        rack.box((s["w"], 0.035, 0.04), (s["x"], base + 0.125, s["z"] + dz), "slate_dark", r=0.012)

    rack.box((s["w"] - 0.02, 0.17, 0.045), (s["x"], base + 0.12, s["z"] + s["l"] / 2 - 0.02), "wood", r=0.018)
    rack.box((s["w"] - 0.02, 0.17, 0.045), (s["x"], base + 0.12, s["z"] - s["l"] / 2 + 0.02), "wood", r=0.018)
    for dx in (-s["w"] / 2, s["w"] / 2):
        for dz in (-s["l"] / 2 + 0.02, s["l"] / 2 - 0.02):
            rack.cyl(0.034, 0.22, (s["x"] + dx, base + 0.12, s["z"] + dz), "slate_dark", sides=8)
            rack.ball(0.042, (s["x"] + dx, base + 0.235, s["z"] + dz), "amber", sides=8, rings=4)

    # the rail luggage is strapped to: rack-coloured, so that only the guard rail reads as a railing; the grip where
    # the roof operator works is yellow (something you can hold)
    s = solids["rack_rail"]
    bar = parts["roof_rack_rail"]
    work = D["roofWork"]
    bar.cyl(0.033, s["l"], (s["x"], s["y"], s["z"]), "metal_dark", axis="z", sides=10)
    bar.cyl(0.040, 0.46, (s["x"], s["y"], work["cz"]), "yellow", axis="z", sides=10)
    for dz in (-s["l"] / 2 + 0.01, s["l"] / 2 - 0.01):
        bar.cyl(0.030, s["y"] - ROOF, (s["x"], (ROOF + s["y"]) / 2, s["z"] + dz), "slate_dark", sides=8)
        bar.cyl(0.040, 0.024, (s["x"], ROOF + 0.012, s["z"] + dz), "metal", sides=10)
        bar.ball(0.040, (s["x"], s["y"], s["z"] + dz), "metal", sides=8, rings=4)

    # suitcases
    base = solids["luggage_rack"]["y"] - solids["luggage_rack"]["h"] / 2 + 0.05
    rack_s = solids["luggage_rack"]
    bags = (("amber", "teal_dark", 0.50, 0.30, 0.55), ("plum", "tan", 0.46, 0.38, 0.40), ("navy", "amber", 0.52, 0.24, 0.62),
            ("tan", "wood_dark", 0.44, 0.34, 0.45), ("teal", "off_white", 0.48, 0.28, 0.50))
    for i, (colour, strap, w, ht, l) in enumerate(bags):
        z = rack_s["z"] - rack_s["l"] / 2 + 0.34 + i * V["bag_step"]
        l *= V["bag_length"]
        bag = parts[f"roof_bag_{i + 1}"]
        x = rack_s["x"]
        bag.box((w, ht, l), (x, base + ht / 2, z), colour, r=0.07)
        if State.lod == 0:
            for dz in (-l * 0.26, l * 0.26):
                bag.box((w + 0.012, ht + 0.012, 0.05), (x, base + ht / 2, z + dz), strap, r=0)
                bag.box((0.035, 0.04, 0.062), (x + w / 2 + 0.006, base + ht * 0.62, z + dz), "metal", r=0.008)
            bag.tube([(x - 0.08, base + ht - 0.005, z), (x - 0.07, base + ht + 0.035, z), (x + 0.07, base + ht + 0.035, z),
                      (x + 0.08, base + ht - 0.005, z)], 0.016, "rubber", sides=6, fillet=0.03)

    # rear air conditioning unit with two fans
    s = solids["hvac_rear"]
    unit = parts["roof_hvac_rear"]
    za, zb, ya, yb = s["z"] - s["l"] / 2, s["z"] + s["l"] / 2, ROOF - 0.01, s["y"] + s["h"] / 2
    side = [(za, ya), (zb, ya), (zb - 0.04, ya + 0.09), (zb - 0.22, yb - 0.012), (zb - 0.30, yb), (za + 0.16, yb), (za + 0.04, yb - 0.05)]
    unit.prism(side, -s["w"] / 2, s["w"] / 2, "off_white", plane="zy", chamfer=0.045)
    if State.lod < 2:
        for x in (-0.46, 0.46):
            unit.cyl(0.30, 0.008, (x, yb - 0.001, s["z"] - 0.08), "slate_dark", sides=16, bevel=0)
            unit.torus(0.30, 0.012, (x, yb + 0.004, s["z"] - 0.08), "metal", sides=12, section=3)
            for i in range(4):
                a = math.pi * i / 4
                unit.box((0.58, 0.008, 0.045), (x, yb + 0.006, s["z"] - 0.08), "metal", r=0, rot=RY(math.degrees(a)))
            unit.cyl(0.07, 0.024, (x, yb + 0.010, s["z"] - 0.08), "amber", sides=10)
        for sx in (-1, 1):
            for i in range(4):
                unit.box((0.012, 0.026, 0.14), (sx * (s["w"] / 2 + 0.001), ROOF + 0.085, za + 0.22 + i * 0.22), "slate_dark", r=0.005)

    # streamlined pod over the front half
    s = solids["pod_front"]
    pod = parts["roof_pod_front"]
    za, zb, ya, yb = s["z"] - s["l"] / 2, s["z"] + s["l"] / 2, ROOF - 0.01, s["y"] + s["h"] / 2
    side = [(za, ya), (zb, ya), (zb - 0.08, ya + 0.05), (zb - 0.42, yb - 0.008), (zb - 0.55, yb), (za + 0.14, yb), (za + 0.03, yb - 0.035)]
    pod.prism(side, -s["w"] / 2, s["w"] / 2, "off_white", plane="zy", chamfer=0.04)
    if State.lod < 2:
        for i in range(5):
            pod.box((1.1, 0.01, 0.05), (0, yb - 0.002, za + 0.24 + i * 0.12), "slate", r=0.004)
        for x in (-0.70, 0.70):
            pod.box((0.12, 0.035, 0.09), (x, yb - 0.018, za + 0.10), "lamp_amber", r=0.012, kind="glow")
        pod.box((0.10, 0.012, 1.0), (-0.72, yb - 0.002, s["z"] - 0.1), "teal", r=0.005)
        pod.box((0.10, 0.012, 1.0), (0.72, yb - 0.002, s["z"] - 0.1), "teal", r=0.005)


def arch_y(z):
    """The top of the wheel arch over z, or the bottom edge of the body."""
    return max([BELLY] + [WHEEL_R + math.sqrt(ARCH_R ** 2 - (z - a) ** 2) for a in AXLES.values() if abs(z - a) < ARCH_R])


def coach(parts):
    """What only a coach has, all in road coordinates: the skirt round the luggage hold, the hold doors, the livery on its
    sides, the steps in the door wells and the lower panel of each door leaf."""
    skirt = parts["body_skirt"]
    paint = V["paint"]
    top = BELLY + LIFT                                       # where the raised upper body starts
    doors = [(d["z"] - d["width"] / 2, d["z"] + d["width"] / 2) for d in D["doors"]]
    corner = 5 if State.lod == 0 else 3 if State.lod == 1 else 2
    values = list(OUTER.breaks(corner))
    for a, b in doors:
        values += [OUTER.s("right", a), OUTER.s("right", b)]
    steps = 10 if State.lod == 0 else 6 if State.lod == 1 else 4
    for z in AXLES.values():
        for k in range(steps + 1):
            c = z - ARCH_R * math.cos(math.pi * k / steps)
            values += [OUTER.s("right", c), OUTER.s("left", c)]
    values = sorted(values)
    values = [values[0]] + [b for a, b in zip(values, values[1:]) if b - a > 0.004]
    for s0, s1 in zip(values, values[1:]):
        (p0, n0), (p1, _), (pm, n) = OUTER.point(s0), OUTER.point(s1), OUTER.point((s0 + s1) / 2)
        if n[0] > 0.99 and any(a < pm[1] < b for a, b in doors):
            continue
        low0, low1 = (arch_y(p[1]) if abs(n[0]) > 0.99 else BELLY for p in (p0, p1))
        if min(low0, low1) >= top - 1e-4:
            continue
        verts = [(p0[0], min(low0, top), p0[1]), (p1[0], min(low1, top), p1[1]), (p1[0], top, p1[1]), (p0[0], top, p0[1])]
        skirt.add(verts, [[0, 1, 2, 3]], paint["teal"], solid=False, hint=lambda c, n=n: (n[0], 0, n[1]),
                  ao=lambda p: 0.80 + 0.20 * min(1.0, max(0.0, (p.y - BELLY) / 0.45)))
    skirt.box((V["pan"][0], 0.06, V["pan"][1] - 0.3), (0, 0.31, 0), "rubber", r=0)

    # step wells and the lower half of the door leaves
    floor = FLOOR + LIFT
    rises = max(2, round(LIFT / 0.22))
    for door, (a, b) in zip(D["doors"], doors):
        for k in range(rises):
            y = BELLY + 0.04 + (floor - BELLY - 0.04) * k / rises
            deep = 0.50 * (rises - k) / rises
            skirt.box((deep, 0.04, door["width"] - 0.04), (HALF_W - 0.07 - 0.5 + deep / 2, y, door["z"]), "metal_dark", r=0.008)
            if State.lod < 2:
                skirt.box((0.05, 0.02, door["width"] - 0.06), (HALF_W - 0.07 - 0.5 + deep, y + 0.028, door["z"]), "yellow", r=0.004)
        for z in (a + 0.012, b - 0.012):
            skirt.box((0.55, floor - BELLY, 0.024), (HALF_W - 0.34, (floor + BELLY) / 2, z), "slate_dark", r=0)
        half = door["width"] / 2
        for leaf, direction in (("a", 1), ("b", -1)):
            part = parts[f"door_{door['id']}_leaf_{leaf}"]
            zc = door["z"] + direction * half / 2
            h = floor + 0.02 - (BELLY + 0.03)
            part.box((0.036, h, half - 0.008), (HALF_W - 0.040, BELLY + 0.03 + h / 2, zc), paint["teal"], r=0.012)
            if State.lod < 2:
                part.box((0.016, h - 0.16, half - 0.16), (HALF_W - 0.020, BELLY + 0.03 + h / 2, zc), "glass", r=0, kind="glass")

    if State.lod == 2:
        return
    # luggage hold doors: a proud frame, two hinges and a handle
    y0, y1 = BELLY + 0.07, min(top - 0.04, BELLY + 0.86)
    for sx in (-1, 1):
        for z0, z1 in V["bays"]:
            if sx > 0 and any(a < z1 and z0 < b for a, b in doors):
                continue
            x = sx * (HALF_W + 0.001)
            skirt.ring(rounded_rect(z0, z1, y0, y1, 0.07, 2), rounded_rect(z0 + 0.03, z1 - 0.03, y0 + 0.03, y1 - 0.03, 0.05, 2),
                       0.0, 0.012, "metal", chamfer=0.004, mapping=lambda p, d, x=x, s=sx: (x + s * d, p[1], p[0]))
            skirt.box((0.024, 0.04, 0.22), (x + sx * 0.008, y1 - 0.11, (z0 + z1) / 2), "rubber", r=0.008)
    door_z0, door_z1 = -V["skirt_z"], V["skirt_z"]
    for sx in (-1, 1):
        gaps = sorted([(z - ARCH_R - 0.08, z + ARCH_R + 0.08) for z in AXLES.values()] +
                      ([(a - 0.03, b + 0.03) for a, b in doors] if sx > 0 else []))
        start = door_z0
        for a, b in gaps + [(door_z1, 99.0)]:
            if a - start > 0.15:                         # a bright rail along the foot of the skirt
                skirt.box((0.018, 0.045, a - start), (sx * (HALF_W + 0.003), BELLY + 0.035, (a + start) / 2), "metal", r=0.006)
            start = max(start, b)


def livery(parts):
    """Coach graphics on the side walls (modelled at city heights, so they rise with the body)."""
    part = parts["body_lower"]
    if State.lod == 2:
        return
    doors = [(d["z"] - d["width"] / 2 - 0.03, d["z"] + d["width"] / 2 + 0.03) for d in D["doors"]]
    end = HALF_L - 0.45
    n = 24
    for sx in (-1, 1):
        for i in range(n):
            z0, z1 = -end + 2 * end * i / n, -end + 2 * end * (i + 1) / n
            if sx > 0 and any(a < z1 and z0 < b for a, b in doors):
                continue
            if V["stripes"] == "swoosh":                     # two ribbons sweeping up towards the tail
                def height(z, base, rise):
                    t = (end - z) / (2 * end)
                    return base + rise * t ** 3
                bands = [(height(z0, 0.50, 0.55), height(z1, 0.50, 0.55), 0.13, "red"),
                         (height(z0, 0.70, 0.46), height(z1, 0.70, 0.46), 0.05, "off_white")]
            else:
                bands = [(0.80, 0.80, 0.045, "tan"), (0.89, 0.89, 0.022, "off_white")]
            for a, b, wide, colour in bands:
                x = sx * (HALF_W + 0.006)
                part.add([(x, a, z0), (x, b, z1), (x, b + wide, z1), (x, a + wide, z0)], [[0, 1, 2, 3]], colour,
                         solid=False, hint=lambda c, s=sx: (s, 0, 0))


def door_tracks(parts):
    for door in D["doors"]:
        parts["body_window_band"].box((0.03, 0.065, door["width"] + 0.06), (HALF_W + 0.001, DOOR_TOP + 0.04, door["z"]), "rubber", r=0.01)
        parts["body_lower"].box((0.03, 0.05, door["width"] + 0.02), (HALF_W - 0.006, FLOOR - 0.045, door["z"]), "metal_dark", r=0.008)


def finished(parts):
    """The city bus: the same street furniture in its finished form (model_city.py)."""
    model_city.front(parts)
    model_city.rear(parts)
    plates(parts)
    model_city.mirrors(parts)
    wipers(parts)
    model_city.arches(parts["wheel_arch_trims"])
    model_city.side_sign(parts["body_upper"])
    if State.lod < 2:
        model_city.flanks(parts["body_lower"], parts["body_upper"])
        model_city.roof_edge(parts["body_upper"])
        door_tracks(parts)
    model_city.wheels(parts)
    model_city.roof(parts)
    if R2:
        model_r2.build(parts)


def build(parts):
    if FINISH:
        return finished(parts)
    bumpers(parts)
    plates(parts)
    grilles(parts)
    lamps(parts)
    signs(parts)
    mirrors(parts)
    wipers(parts)
    arches(parts)
    body_details(parts)
    wheels(parts)
    roof(parts)
