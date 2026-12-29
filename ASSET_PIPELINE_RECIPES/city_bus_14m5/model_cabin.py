"""The passenger cabin: floor, wheel boxes, seats, rails with straps and the ceiling lamps."""
import math

import kit
from kit import RX, State, T, circle, rounded_rect
from layout import (CEIL, D, FINISH, FLOOR, HALF_W, HATCH, IN_L, IN_W, SOLIDS, V)
import model_city


def breaks(lo, hi, step, extra=()):
    values = sorted({lo, hi, *[v for v in extra if lo < v < hi]})
    out = []
    for a, b in zip(values, values[1:]):
        n = max(1, math.ceil((b - a) / step - 1e-6))
        out += [a + (b - a) * k / n for k in range(n)]
    return out + [values[-1]]


def floor(parts):
    part = parts["floor"]
    y = FLOOR
    edge = V["floor_edge"]
    xs = [-IN_W, -edge, -0.46, -0.43, -0.40, -0.245, -0.215, -0.017, 0.017, 0.215, 0.245, 0.40, 0.43, 0.46, edge, IN_W]
    joints = V["joints"]
    zs = breaks(-IN_L, IN_L, 1.8 if State.lod == 0 else 3.0, [z for j in joints for z in (j - 0.014, j + 0.014)])
    if State.lod == 2:
        xs, zs = [-IN_W, -0.43, 0.43, IN_W], [-IN_L, IN_L]

    def shade(p):
        side = min(1.0, max(0.0, (IN_W - abs(p.x)) / 0.11))
        end = min(1.0, max(0.0, (IN_L - abs(p.z)) / 0.25))
        return 0.72 + 0.28 * min(side, end)

    for x0, x1 in zip(xs, xs[1:]):
        xm = (x0 + x1) / 2
        for z0, z1 in zip(zs, zs[1:]):
            zm = (z0 + z1) / 2
            if abs(xm) > 0.46:
                colour = "floor"
            elif abs(xm) > 0.40:
                colour = "metal_dark"
            elif any(abs(zm - j) < 0.014 for j in joints):
                colour = "runner_dark" if FINISH else "metal"
            elif abs(xm) < 0.017 or 0.215 < abs(xm) < 0.245:
                colour = "runner_dark"
            else:
                colour = "runner"
            part.add([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], [[0, 1, 2, 3]], colour, solid=False,
                     hint=lambda c: (0, 1, 0), ao=shade)
    for door in D["doors"]:
        part.box((0.09, 0.04, door["width"]), (V["sill_x"][0], FLOOR - 0.02, door["z"]), "metal_dark", r=0.008)
    if State.lod == 0:
        for z in V["manholes"]:
            part.cyl(0.20, 0.006, (0, FLOOR + 0.001, z), "metal_dark", sides=14, bevel=0)
            part.cyl(0.165, 0.004, (0, FLOOR + 0.003, z), "runner", sides=14, bevel=0)
            for k in range(4):
                a = math.pi / 4 + math.pi / 2 * k
                part.cyl(0.014, 0.004, (0.135 * math.cos(a), FLOOR + 0.0045, z + 0.135 * math.sin(a)), "metal", sides=6, bevel=0)

    sills = parts["door_sill_marks"]
    for door in D["doors"]:
        sills.box((0.05, 0.008, door["width"]), (V["sill_x"][1], FLOOR + 0.002, door["z"]), "yellow", r=0.003)
        if State.lod == 0:
            for i in range(8):
                x, z = V["sill_x"][1], door["z"] - door["width"] / 2 + 0.1 + i * 0.158
                sills.add([(x - 0.025, FLOOR + 0.0062, z - 0.014), (x + 0.025, FLOOR + 0.0062, z - 0.014), (x + 0.025, FLOOR + 0.0062, z + 0.014),
                           (x - 0.025, FLOOR + 0.0062, z + 0.014)], [[0, 1, 2, 3]], "rubber", solid=False, hint=lambda c: (0, 1, 0))


def housings(parts):
    part = parts["wheel_housings"]

    def house(x0, x1, z0, z1, top, cap="slate", side="slate_dark", aisle=None):
        part.span(x0, x1, FLOOR - 0.02, top - 0.035, z0, z1, side, r=0.04)
        part.span(x0 - 0.008 if aisle == -1 else x0, x1 + 0.008 if aisle == 1 else x1, top - 0.038, top, z0, z1, cap, r=0.014)
        if State.lod == 0:
            face = x0 if aisle == -1 else x1
            part.span(face - 0.007, face + 0.007, FLOOR, FLOOR + 0.07, z0 + 0.04, z1 - 0.04, "metal_dark", r=0.005)
            n = 1
            for k in range(n):
                a = z0 + 0.07 + k * (z1 - z0 - 0.07) / n
                b = z0 + (k + 1) * (z1 - z0 - 0.07) / n
                part.ring(rounded_rect(a, b, FLOOR + 0.12, top - 0.10, 0.05, 2),
                          rounded_rect(a + 0.018, b - 0.018, FLOOR + 0.138, top - 0.118, 0.035, 2), 0.0, 0.006, "panel_dark",
                          chamfer=0, mapping=lambda p, d, f=face, s=aisle: (f + s * d, p[1], p[0]))

    for name, v in SOLIDS.items():
        if v["kind"] != "wheelbox":
            continue
        x0, x1 = v["x"] - v["w"] / 2, v["x"] + v["w"] / 2
        z0, z1 = v["z"] - v["l"] / 2, v["z"] + v["l"] / 2
        aisle = 1 if v["x"] < 0 else -1
        if name == "wheelbox_front_left":
            # the two seats here sit on the box, so only its front end stays high (a parcel shelf)
            split = min(V["split_front_box"], z1)
            house(x0, x1, z0, split, 0.81, aisle=aisle)
            if split < z1:
                house(x0, x1, split, z1, v["y"] + v["h"] / 2, cap="wood", aisle=aisle)
        elif name == "conductor_counter":
            house(x0, x1, z0, z1, v["y"] + v["h"] / 2, cap="wood", side="teal_dark", aisle=aisle)
        else:
            house(x0, x1, z0, z1, 0.81, aisle=aisle)       # rear boxes carry seat cushions


def seat_prototype(part):
    """One passenger seat standing on y = 0, facing +z."""
    if State.lod == 2:
        part.box((0.07, 0.38, 0.16), (0, 0.19, -0.03), "metal_dark", r=0)
        part.box((0.42, 0.10, 0.40), (0, 0.43, 0.0), "seat_fabric", r=0)
        part.box((0.42, 0.62, 0.07), (0, 0.74, -0.215), "slate", r=0, rot=RX(-9))
        return
    part.box((0.19, 0.024, 0.28), (0, 0.012, -0.03), "metal_dark", r=0)
    part.box((0.074, 0.36, 0.17), (0, 0.20, -0.035), "metal_dark", r=0)
    part.prism(rounded_rect(-0.22, 0.22, -0.20, 0.215, 0.07, 1), 0.372, 0.428, "slate", plane="xz", chamfer=0.018,
               low_edge=False)
    part.prism(rounded_rect(-0.19, 0.19, -0.155, 0.208, 0.06, 1), 0.425, 0.488, "seat_fabric", plane="xz", chamfer=0.022,
               caps=(False, True), low_edge=False)
    back = T(0, 0.42, -0.17) @ RX(-9)
    shell = [(-0.205, 0.0), (0.205, 0.0), (0.22, 0.10), (0.22, 0.55), (0.13, 0.645), (-0.13, 0.645), (-0.22, 0.55), (-0.22, 0.10)]
    part.prism(shell, -0.028, 0.028, "slate", plane="xy", chamfer=0.016, matrix=back)
    part.prism(rounded_rect(-0.17, 0.17, 0.09, 0.47, 0.07, 1), 0.022, 0.056, "seat_fabric", plane="xy", chamfer=0.016, matrix=back,
               caps=(False, True), low_edge=False)
    part.lathe([(0, -0.175), (0.037, -0.16), (0.037, 0.16), (0, 0.175)], (0, 0.452, 0.185), "seat_fabric", axis="x", sides=5)
    for sx in (-1, 1):                                                        # bolsters: a ridge, three faces to each end
        ridge = [(sx * 0.215, 0.07, 0.028), (sx * 0.135, 0.07, 0.028), (sx * 0.185, 0.11, 0.078),
                 (sx * 0.215, 0.48, 0.028), (sx * 0.135, 0.48, 0.028), (sx * 0.185, 0.44, 0.078)]
        part.add(ridge, [(0, 1, 2), (3, 5, 4), (0, 2, 5, 3), (2, 1, 4, 5), (0, 3, 4, 1)], "seat_fabric", matrix=back)
    pad = [(-0.135, 0.52), (-0.11, 0.497), (0.11, 0.497), (0.135, 0.52), (0.135, 0.585), (0.11, 0.612), (-0.11, 0.612), (-0.135, 0.585)]
    face = [(x * 0.80, 0.5545 + (y - 0.5545) * 0.66) for x, y in pad]        # a padded headrest: bevelled slopes and a face
    part.add([(x, y, 0.028) for x, y in pad] + [(x, y, 0.064) for x, y in face],
             [(i, (i + 1) % 8, 8 + (i + 1) % 8, 8 + i) for i in range(8)] + [tuple(range(8, 16))], "seat_fabric_light", matrix=back,
             solid=False, hint=lambda c: (c.x * 0.2, 0.16, 1))
    strip = [(-0.16, 0.473), (0.16, 0.473), (0.16, 0.489), (-0.16, 0.489)]
    part.add([(x, y, 0.059) for x, y in strip], [[0, 1, 2, 3]], "amber", matrix=back, solid=False, hint=lambda c: (0, 0.16, 1))
    flat = rounded_rect(-0.165, 0.165, 0.11, 0.50, 0.07, 1)                  # teal panel seen from behind
    part.add([(x, y, -0.0295) for x, y in flat], [list(range(len(flat)))], "teal", matrix=back, solid=False, hint=lambda c: (0, 0, -1))
    part.tube([(-0.15, 1.015, -0.262), (-0.11, 1.108, -0.278), (0.11, 1.108, -0.278), (0.15, 1.015, -0.262)], 0.018, "yellow", sides=4)


def rails(parts):
    part = parts["grab_rails"]
    y, r = 2.22, 0.023
    z0, z1 = V["rail_z"]
    posts, rx = V["rail_posts"], V["rail_x"]
    for sx in (-1, 1):
        x = sx * rx
        part.tube([(x, CEIL, z0), (x, y, z0), (x, y, z1), (x, CEIL, z1)], r, "yellow", sides=8, fillet=0.16, fillet_steps=3)
        for z in posts:
            if sx > 0 and abs(z - HATCH["z"]) < 0.5:
                continue
            part.cyl(0.018, CEIL - y, (x, (y + CEIL) / 2, z), "yellow", sides=8, bevel=0)
        for z in (z0, *posts, z1):
            if State.lod < 2:
                part.cyl(0.045, 0.02, (x, CEIL - 0.01, z), "metal", sides=8, bevel=0)
    for door in D["doors"]:
        for dz in (-door["width"] / 2 - 0.05, door["width"] / 2 + 0.05):
            z = door["z"] + dz
            part.cyl(0.024, CEIL - FLOOR, (V["pole_x"], (FLOOR + CEIL) / 2, z), "yellow", sides=8, bevel=0)
            if State.lod < 2:
                part.cyl(0.048, 0.018, (V["pole_x"], FLOOR + 0.009, z), "metal", sides=8, bevel=0)
                part.cyl(0.048, 0.018, (V["pole_x"], CEIL - 0.009, z), "metal", sides=8, bevel=0)
    if State.lod == 2:
        return
    # hanging straps, clear of every station
    for sx in (-1, 1):
        x = sx * rx
        z = z0 + 0.55
        while z < z1 - 0.4:
            busy = any(abs(s["x"] - x) < 0.55 and abs(s["z"] - z) < 0.55 for s in D["stations"])
            busy = busy or any(abs(z - q) < 0.14 for q in posts)
            if not busy and FINISH:
                model_city.strap(part, x, y, z)
            elif not busy:
                part.box((0.062, 0.062, 0.05), (x, y, z), "rubber", r=0)
                part.box((0.012, 0.13, 0.032), (x, y - 0.085, z), "slate_dark", r=0)
                part.torus(0.056, 0.0135, (x, y - 0.20, z), "yellow", axis="x", sides=9, section=3)
            z += 1.15
    if FINISH and State.lod == 0:
        model_city.rail_details(part)


def ceiling(parts):
    part = parts["ceiling_lights"]
    n, z_from, z_to = V["lamp_rows"]
    wide, narrow, shift = V["duct"]
    step = (z_to - z_from) / n
    x0, x1, hz0, hz1 = HATCH["x"] - 0.45, HATCH["x"] + 0.45, HATCH["z"] - 0.45, HATCH["z"] + 0.45
    for sx in (-1, 1):
        x = sx * V["lamp_strip_x"]
        for i in range(n):
            z = z_from + step * (i + 0.5)
            length = step - 0.14
            if sx > 0 and hz0 < z + length / 2 and z - length / 2 < hz1:
                continue
            part.box((0.34, 0.026, length + 0.05), (x, CEIL - 0.010, z), "metal", r=0.012)
            colours = V.get("lamp_colours", ("lamp",))
            part.box((0.27, 0.022, length - 0.02), (x, CEIL - 0.022, z), colours[(i + (sx > 0)) % len(colours)], r=0, kind="glow")
    if State.lod == 2:
        return
    # ribs across the ceiling between the lamps, and a middle duct with vents and speakers
    for i in range(n + 1):
        z = z_from + step * i
        if hz0 - 0.1 < z < hz1 + 0.1:
            part.box((narrow, 0.016, 0.07), (shift, CEIL - 0.006, z), "off_white", r=0.007)
        else:
            part.box((wide, 0.016, 0.07), (0, CEIL - 0.006, z), "off_white", r=0.007)
    for i in range(n):
        z = z_from + step * (i + 0.5)
        x = -0.02
        if hz0 < z + 0.6 and z - 0.6 < hz1:
            continue
        part.box((0.46, 0.022, step - 0.30), (x, CEIL - 0.008, z), "cream", r=0.01)
        if State.lod:
            continue
        if i % 2 == 0:
            part.box((0.34, 0.008, 0.40), (x, CEIL - 0.020, z), "slate", r=0.003)
            for k in range(3):
                part.box((0.29, 0.008, 0.045), (x, CEIL - 0.025, z - 0.11 + k * 0.11), "metal", r=0.003)
        else:
            part.cyl(0.085, 0.012, (x, CEIL - 0.022, z), "metal", sides=12, bevel=0)
            part.cyl(0.062, 0.008, (x, CEIL - 0.029, z), "slate_dark", sides=12, bevel=0)


def build(parts, seat):
    floor(parts)
    housings(parts)
    (model_city.seat if FINISH else seat_prototype)(seat)
    rails(parts)
    if not FINISH:
        return ceiling(parts)
    model_city.ceiling(parts["ceiling_lights"])
    model_city.saloon(parts["interior_lining"])
    if State.lod < 2:
        model_city.header(parts["interior_lining"])
    if State.lod == 0:
        model_city.floor_marks(parts["floor"])
