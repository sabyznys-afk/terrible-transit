"""Toy traffic for the town: Car_Hatch, Car_Saloon, Car_Classic, Van_Delivery, Truck_Service.

    blender --background --factory-startup --python-exit-code 1 --python make.py -- [Car_Hatch ...]

Blender space: metres, Z up, front faces -Y, pivot on the road at the centre of the footprint.  Right-hand traffic, so
the steering wheel is on +X.  Simpler than the company bus, and no vehicle uses teal.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "props"))

import shapes as S  # noqa: E402
from shapes import V  # noqa: E402


def interp(table, y):
    if y <= table[0][0]:
        return table[0][1]
    for (a, za), (b, zb) in zip(table, table[1:]):
        if y <= b:
            return za + (zb - za) * (y - a) / max(1e-6, b - a)
    return table[-1][1]


def body(m, c):
    """The painted shell up to the belt line (and a van's cargo box), with real wheel arches and dark wells."""
    W, sill, R, wz = c["W"], c["sill"], c["r"] + 0.065, c["r"]
    xi = W - c["tw"] - 0.09
    top, L = c["top"], c["L"]
    y0 = top[0][0]
    ys = {p[0] for p in top} | {y0 + 0.07, y0 + 0.24, L / 2 - 0.24, L / 2 - 0.07, L / 2}
    if m.lod:
        ys = {p[0] for p in top} | {y0 + 0.2, L / 2 - 0.2, L / 2}
        if len(top) > 6:
            ys -= {top[1][0], top[-2][0]} - set(c.get("cab", ()))
    if c.get("arches", True):
        angles = c.get("angles", (0, 36, 90, 144, 180)) if m.lod == 0 else (0, 50, 130, 180) if m.lod == 1 else (0, 90, 180)
        for yw in c["axles"]:
            ys = {y for y in ys if abs(y - yw) > R + 0.03 or y in {p[0] for p in top}}
            ys |= {yw + R * math.cos(math.radians(a)) for a in angles}
            if m.lod == 0:
                ys |= {yw - R - 0.006, yw + R + 0.006}
    ys = sorted(ys)
    rings = []
    for y in ys:
        wf = interp([(y0, 0.82), (y0 + 0.07, 0.93), (y0 + 0.24, 1.0), (L / 2 - 0.24, 1.0), (L / 2 - 0.07, 0.95),
                     (L / 2, 0.86)], y)
        zt = interp(top, y)
        zb = sill + interp([(y0, 0.1), (y0 + 0.24, 0.0), (L / 2 - 0.24, 0.0), (L / 2, 0.1)], y)
        za = zb
        if c.get("arches", True):
            for yw in c["axles"]:
                if abs(y - yw) <= R + 0.001:
                    za = max(zb, wz + math.sqrt(max(0.0, R * R - (y - yw) ** 2)))
        w = W * wf
        inner = min(xi, w - 0.1)
        zm = max(c["mid"], za + 0.05)
        half = [(0, zb), (inner, zb), (inner, za), (w - 0.045, za), (w, zm), (w, max(zt - 0.13, zm + 0.02)),
                (w - 0.035, max(zt - 0.035, zm + 0.04)), (w - 0.17, zt + 0.015), (0, zt + 0.04)]
        if m.lod:
            del half[6]
            del half[5]
        loop = half + [(-x, z) for x, z in reversed(half[1:-1])]
        rings.append([V(x, y, z) for x, z in loop])
    n = len(rings[0])
    last = (n // 2) - 1                                            # the edge that ends on the top centre line
    groups = [(c["paint"], "paint_vehicle", "toy"), ("charcoal", "matte", "toy"),
              (c.get("accent", c["paint"]), "paint_vehicle", "toy")]

    def group_of(s, e):
        if e < 0:
            return 0
        k = e if e <= last else n - 1 - e
        if k < 3:
            return 1
        cab = c.get("cab")
        if k >= last - (0 if m.lod else 1) and cab and cab[0] <= (ys[s] + ys[s + 1]) / 2 <= cab[1]:
            return 1                                                # dark cabin floor behind the glass
        if k == 3:
            return 2
        return 0

    S.loft(m, rings, c["paint"], groups=groups, group_of=group_of)


def arch_trim(m, c, colour="charcoal"):
    R, W = c["r"] + 0.065, c["W"]
    steps = c.get("trim_steps", 5) if m.lod == 0 else 3
    for yw in c["axles"]:
        for side in (-1, 1):
            rings = []
            for i in range(steps + 1):
                a = math.radians(-8 + 196 * i / steps)
                section = [(R - 0.012, W - 0.06), (R - 0.012, W + 0.022), (R + 0.03, W + 0.032),
                           (R + 0.07, W + 0.004), (R + 0.06, W - 0.06)]
                if m.lod:
                    section = [section[0], section[2], section[4]]
                rings.append([V(side * x, yw - rr * math.cos(a), c["r"] + rr * math.sin(a)) for rr, x in section])
            S.loft(m, rings, colour, "plastic")


def wheels(m, c, x=None):
    r, tw = c["r"], c["tw"]
    x = x if x is not None else c["W"] - tw / 2 - 0.005
    seg = c.get("seg", 12) if m.lod == 0 else 12 if m.lod == 1 else 18
    for yw in c["axles"]:
        for side in (-1, 1):
            if m.lod == 0:
                tyre = [(r - 0.06, -tw / 2), (r, -tw / 2 + 0.055), (r, tw / 2 - 0.055), (r - 0.055, tw / 2),
                        (r * 0.6, tw / 2)]
                hub = [(r * 0.6, tw / 2 - 0.012), (r * 0.52, tw / 2 + 0.024), (r * 0.18, tw / 2 + 0.045)]
            else:
                tyre = [(r - 0.02, -tw / 2), (r, 0.0), (r - 0.02, tw / 2)]
                hub = [(r * 0.62, tw / 2 - 0.01), (r * 0.45, tw / 2 + 0.035)]
            S.lathe(m, [(a, b * side) for a, b in tyre], (side * x, yw, r), "rubber", seg, axis="X", surface="rubber")
            if m.lod < 2:
                S.lathe(m, [(a, b * side) for a, b in hub], (side * x, yw, r), c.get("hub", "silver"), seg, axis="X",
                        surface="metal")


def greenhouse(m, c):
    """Roof, pillars, glass and (up close) what you see through it."""
    g = c["glass"]
    yb0, yt0, yt1, yb1, zb, zr, wb, wr = (g[k] for k in ("yb0", "yt0", "yt1", "yb1", "zb", "zr", "wb", "wr"))
    crown = g.get("crown", 0.1)
    roof = c.get("roof", c["paint"])
    stations = [(yt0 - 0.07, 0.93, -0.025), (yt0 + 0.05, 1.0, 0.0), ((yt0 + yt1) / 2, 1.02, 0.02), (yt1 - 0.05, 1.0, 0.0),
                (yt1 + 0.07, 0.93, -0.025)]
    if m.lod:
        stations = [stations[0], stations[2], stations[-1]]
    rings = []
    for y, wf, dz in stations:
        half = [(wr + 0.02, zr - 0.035), (wr + 0.045, zr + 0.02), (wr - 0.02, zr + 0.07), (wr * 0.55, zr + crown)]
        if m.lod:
            half = [half[0], half[2], half[3]]
        loop = [(x * wf, z + dz) for x, z in half]
        loop = loop + [(-x, z) for x, z in reversed(loop)]
        rings.append([V(x, y, z) for x, z in loop])
    S.loft(m, rings, roof, "paint_vehicle")
    mid = g.get("mid", (yt0 + yt1) / 2)
    pillars = [(yb0, yt0, c.get("pillar", c["paint"])), (mid, mid, "charcoal"), (yb1, yt1, c.get("pillar", c["paint"]))]
    for s in (-1, 1):
        for y_low, y_high, colour in pillars:
            S.tube(m, [(s * wb, y_low, zb - 0.02), (s * wr, y_high, zr)], 0.043, colour, 4, "paint_vehicle")
        if m.lod < 2:                                   # header rail closes the top of the side windows
            S.tube(m, [(s * wr, yt0, zr - 0.012), (s * wr, yt1, zr - 0.012)], 0.036, roof, 4, "paint_vehicle")
        for (a0, a1), (b0, b1) in (((yb0, yt0), (mid, mid)), ((mid, mid), (yb1, yt1))):
            S.panel(m, [(s * wb, a0, zb), (s * wb, b0, zb), (s * wr, b1, zr - 0.01), (s * wr, a1, zr - 0.01)],
                    "glass", facing=(s, 0, 0))
    if m.lod < 2:                                       # windscreen header and rear header
        for y in (yt0, yt1):
            S.tube(m, [(-wr, y, zr - 0.012), (wr, y, zr - 0.012)], 0.036, roof, 4, "paint_vehicle")
    S.panel(m, [(-wb, yb0, zb), (wb, yb0, zb), (wr, yt0, zr), (-wr, yt0, zr)], "glass", facing=(0, -1, 0.6))
    S.panel(m, [(wb, yb1, zb), (-wb, yb1, zb), (-wr, yt1, zr), (wr, yt1, zr)], "glass", facing=(0, 1, 0.6))
    if m.lod:
        return
    front = max(yb0 + 0.62, yt0 + 0.18)
    for s in (-1, 1):
        S.rbox(m, (0.34, 0.11, 0.34), (s * wb * 0.45, front, zb + 0.16), "wood_dark", r=0.1, surface="fabric", k=1, e=0)
    if yb1 - front > 0.75 and not c.get("no_rear"):
        S.rbox(m, (wb * 1.65, 0.12, 0.27), (0, min(yb1 - 0.22, front + 0.75), zb + 0.12), "wood_dark", r=0.09,
               surface="fabric", k=1, e=0)
    S.rbox(m, (wb * 1.85, 0.2, 0.09), (0, yb0 + 0.15, zb + 0.035), "charcoal", r=0.035, k=1, e=0)
    cx, cy, cz = wb * 0.45, yb0 + 0.33, zb + 0.14
    ring = [(cx + 0.13 * math.cos(a), cy + 0.05 * math.sin(a), cz + 0.12 * math.sin(a))
            for a in (math.tau * i / 6 for i in range(6))]
    S.tube(m, ring, 0.022, "ink", 4, closed=True)


def headlight(m, x, y, z, radius=0.11, bezel="silver"):
    if m.lod == 0:
        S.lathe(m, [(radius, 0.04), (radius * 0.86, -0.04)], (x, y, z), bezel, 9, axis="Y",
                surface="metal")
        S.lathe(m, [(radius * 0.74, -0.03), (radius * 0.6, -0.062), (radius * 0.25, -0.072)], (x, y, z), "lamp", 9,
                axis="Y", kind="glow")
    else:
        S.lathe(m, [(radius, 0.02), (radius * 0.8, -0.055)], (x, y, z), "lamp", 9, axis="Y", kind="glow")


def bumper(m, c, y, z, colour="charcoal", front=True, radius=0.07):
    W, d = c["W"], 1 if front else -1
    path = [(-W * 0.95, y + d * 0.24, z), (-W * 0.84, y + d * 0.03, z), (-W * 0.45, y - d * 0.035, z),
            (W * 0.45, y - d * 0.035, z), (W * 0.84, y + d * 0.03, z), (W * 0.95, y + d * 0.24, z)]
    if m.lod:
        path = [path[0], path[1], path[4], path[5]]
    S.tube(m, path, radius, colour, c.get("bumper_sides", 6), "metal" if colour == "silver" else "plastic")


def dressing(m, c, grille=True, lamps_z=None, tail_z=None, plate_z=None):
    """Lamps, grille, bumpers, plates, mirrors and handles."""
    W, L, sill = c["W"], c["L"], c["sill"]
    front, rear = c["top"][0][0], L / 2
    zh = lamps_z or interp(c["top"], front + 0.05) - 0.15
    for s in (-1, 1):
        headlight(m, s * W * 0.56, front - 0.005, zh)
        S.rbox(m, (0.2, 0.06, 0.15), (s * W * 0.6, rear + 0.012, tail_z or zh), "brick", r=0.05, surface="plastic",
               k=0 if m.lod else 1, e=0)
        if m.lod == 0:
            S.rbox(m, (0.09, 0.045, 0.07), (s * W * 0.71, front + 0.012, zh - 0.15), "mustard", r=0.02,
                   surface="plastic", k=1, e=0)
    if grille and m.lod < 2:
        S.rbox(m, (W * 0.62, 0.07, 0.19), (0, front + 0.008, zh - 0.02), "charcoal", r=0.06, k=0 if m.lod else 1, e=0)
        if m.lod == 0:
            for dz in (-0.04, 0.035):
                S.rbox(m, (W * 0.54, 0.035, 0.032), (0, front - 0.028, zh - 0.02 + dz), "silver", r=0.012, k=0, e=0)
    bumper(m, c, front, sill + 0.15, c.get("bumper", "charcoal"), True)
    bumper(m, c, rear, sill + 0.15, c.get("bumper", "charcoal"), False)
    if m.lod == 0:
        S.rbox(m, (0.4, 0.05, 0.11), (0, front - 0.1, sill + 0.16), "paper", r=0.02, k=1, e=0)
        S.rbox(m, (0.4, 0.05, 0.11), (0, rear + 0.1, plate_z or sill + 0.16), "paper", r=0.02, k=1, e=0)
    if m.lod == 0:
        g = c["glass"]
        for s in (-1, 1):
            x = s * (W + 0.1)
            S.rbox(m, (0.11, 0.09, 0.15), (x, g["yb0"] + 0.13, g["zb"] + 0.09), c["paint"], r=0.04,
                   surface="paint_vehicle", k=1, e=0)
            S.tube(m, [(s * (W - 0.05), g["yb0"] + 0.17, g["zb"] - 0.02), (x, g["yb0"] + 0.14, g["zb"] + 0.05)], 0.022,
                   "charcoal", 4)
            for yd in c.get("handles", []):
                S.rbox(m, (0.035, 0.14, 0.035), (s * (W + 0.006), yd, g["zb"] - 0.13), "silver", r=0.012, axis="X",
                       k=1, e=0)


def side_strip(m, c, z, colour="charcoal", radius=0.028):
    """A rubbing strip between the wheel arches."""
    if m.lod:
        return
    a, b = c["axles"][0] + c["r"] + 0.14, c["axles"][-1] - c["r"] - 0.14
    for s in (-1, 1):
        S.tube(m, [(s * (c["W"] + 0.004), a, z), (s * (c["W"] + 0.004), b, z)], radius, colour, 4, "plastic")


# ------------------------------------------------------------------ the five vehicles
HATCH = dict(L=3.5, W=0.84, sill=0.24, mid=0.6, r=0.34, tw=0.21, axles=(-1.12, 1.14), paint="terracotta",
             roof="cream", pillar="terracotta", handles=(0.02,),
             top=[(-1.75, 0.74), (-1.66, 0.84), (-1.35, 0.93), (-0.82, 1.0), (1.5, 1.02), (1.68, 0.98), (1.75, 0.86)],
             cab=(-0.82, 1.55),
             glass=dict(yb0=-0.82, yt0=-0.4, yt1=1.26, yb1=1.6, zb=1.01, zr=1.5, wb=0.76, wr=0.66, mid=0.34))
SALOON = dict(L=4.3, W=0.86, sill=0.23, mid=0.56, r=0.34, tw=0.21, axles=(-1.34, 1.34), paint="navy", accent="navy",
              pillar="navy", handles=(-0.14, 0.72), bumper="silver",
              top=[(-2.15, 0.7), (-2.05, 0.8), (-1.6, 0.88), (-0.92, 0.95), (1.14, 0.98), (1.75, 0.96), (2.06, 0.92),
                   (2.15, 0.78)],
              cab=(-0.92, 1.3),
              glass=dict(yb0=-0.9, yt0=-0.38, yt1=0.76, yb1=1.3, zb=0.97, zr=1.39, wb=0.76, wr=0.65, mid=0.2))


def car_hatch(m):
    c = HATCH
    body(m, c)
    greenhouse(m, c)
    arch_trim(m, c)
    wheels(m, c)
    dressing(m, c, tail_z=0.82, plate_z=0.62)
    side_strip(m, c, 0.56)
    if m.lod < 2:                                   # roof bars and a rear spoiler lip
        S.rbox(m, (1.1, 0.16, 0.05), (0, 1.36, 1.55), "charcoal", r=0.02, k=1)
    if m.lod == 0:
        for s in (-1, 1):
            S.tube(m, [(s * 0.46, -0.24, 1.58), (s * 0.46, -0.16, 1.645), (s * 0.46, 0.98, 1.645),
                       (s * 0.46, 1.06, 1.58)], 0.022, "silver", 4, "metal")


def car_saloon(m):
    c = SALOON
    body(m, c)
    greenhouse(m, c)
    arch_trim(m, c, "slate_dark")
    wheels(m, c)
    dressing(m, c, tail_z=0.78, plate_z=0.6)
    side_strip(m, c, 0.62, "silver")


CLASSIC = dict(L=3.7, W=0.64, sill=0.3, mid=0.62, r=0.33, tw=0.19, axles=(-1.14, 1.1), paint="dusty_blue",
               roof="cream", pillar="cream", arches=False, bumper="silver",
               top=[(-1.8, 0.56), (-1.68, 0.74), (-1.3, 0.91), (-0.72, 1.02), (0.85, 1.04), (1.4, 0.93), (1.72, 0.72),
                    (1.85, 0.56)],
               cab=(-0.72, 1.05),
               glass=dict(yb0=-0.7, yt0=-0.4, yt1=0.66, yb1=1.04, zb=1.03, zr=1.47, wb=0.6, wr=0.5, mid=0.2,
                          crown=0.19))


def car_classic(m):
    """Separate rounded mudguards, running boards, a domed cabin and pod headlamps."""
    c = CLASSIC
    body(m, c)
    greenhouse(m, c)
    wheels(m, c, x=0.72)
    r = c["r"]
    R = r + 0.06
    steps = 7 if m.lod == 0 else 3
    for yw, a0, a1 in ((c["axles"][0], -12, 180), (c["axles"][1], 0, 195)):
        for s in (-1, 1):
            rings = []
            for i in range(steps + 1):
                a = math.radians(a0 + (a1 - a0) * i / steps)
                section = [(R, 0.55), (R, 0.82), (R + 0.05, 0.875), (R + 0.135, 0.76), (R + 0.135, 0.55)]
                if m.lod:
                    section = [section[0], section[2], section[3], section[4]]
                rings.append([V(s * x, yw - rr * math.cos(a), r + rr * math.sin(a)) for rr, x in section])
            S.loft(m, rings, c["paint"], "paint_vehicle")
    for s in (-1, 1):
        S.rbox(m, (0.3, 1.36, 0.075), (s * 0.71, -0.02, 0.29), "charcoal", r=0.028, axis="Z", k=1)
        headlight(m, s * 0.66, -1.68, 0.8, radius=0.125)
        if m.lod < 2:                                  # the lamp's painted pod, sitting on the mudguard
            S.lathe(m, [(0.135, -0.01), (0.12, 0.09), (0.05, 0.19)], (s * 0.66, -1.63, 0.8), c["paint"], 9, axis="Y",
                    surface="paint_vehicle")
        S.rbox(m, (0.14, 0.06, 0.12), (s * 0.72, 1.56, 0.66), "brick", r=0.05, surface="plastic", k=1)
    bumper(m, c, -1.86, 0.36, "silver", True, 0.05)
    bumper(m, c, 1.88, 0.36, "silver", False, 0.05)
    if m.lod < 2:
        S.rbox(m, (0.44, 0.08, 0.33), (0, -1.73, 0.55), "silver", r=0.14, surface="metal", k=2)
        for x in ((-0.1, 0, 0.1) if m.lod == 0 else ()):
            S.rbox(m, (0.035, 0.035, 0.24), (x, -1.775, 0.55), "charcoal", r=0.012, k=0, e=0)
        S.rbox(m, (0.38, 0.05, 0.11), (0, -1.93, 0.36), "paper", r=0.02, k=1)
        S.rbox(m, (0.38, 0.05, 0.11), (0, 1.95, 0.36), "paper", r=0.02, k=1)
    if m.lod == 0:
        S.tube(m, [(0, -1.76, 0.76), (0, -1.3, 0.955), (0, -0.74, 1.065)], 0.022, "silver", 4, "metal")
        for s in (-1, 1):
            S.rbox(m, (0.035, 0.13, 0.035), (s * 0.65, 0.08, 0.9), "silver", r=0.012, axis="X", k=1, e=0)
            S.rbox(m, (0.1, 0.09, 0.11), (s * 0.73, -0.58, 1.13), "silver", r=0.045, surface="metal", k=1)
            S.tube(m, [(s * 0.6, -0.55, 1.02), (s * 0.73, -0.57, 1.09)], 0.022, "silver", 4, "metal")


VAN = dict(L=4.6, W=0.96, sill=0.28, mid=0.68, r=0.37, tw=0.23, axles=(-1.5, 1.42), paint="cream", accent="berry",
           pillar="cream", handles=(-0.62,),
           top=[(-2.3, 0.86), (-2.2, 1.0), (-1.95, 1.12), (-1.55, 1.2), (-0.42, 1.2), (-0.36, 2.16), (-0.24, 2.24),
                (2.18, 2.24), (2.3, 2.12)],
           cab=(-1.55, -0.4), no_rear=True, seg=11, trim_steps=4,
           glass=dict(yb0=-1.6, yt0=-1.2, yt1=-0.4, yb1=-0.4, zb=1.22, zr=1.93, wb=0.87, wr=0.8, mid=-0.66,
                      crown=0.14))


def van_delivery(m):
    """A bakery round: cream cargo box, berry skirt, a loaf medallion on each side."""
    c = VAN
    W = c["W"]
    body(m, c)
    greenhouse(m, c)
    arch_trim(m, c)
    wheels(m, c)
    dressing(m, c, tail_z=0.95, plate_z=0.75, lamps_z=0.79)
    side_strip(m, c, 0.66)
    for s in (-1, 1):
        if m.lod < 2:
            S.rbox(m, (0.036, 2.34, 0.12), (s * (W + 0.008), 0.96, 1.07), "berry", r=0, axis="X", k=0, e=0,
                   surface="paint_vehicle")
        S.lathe(m, [(0.43, -0.01 * s), (0.4, 0.03 * s)], (s * W, 0.95, 1.66), "berry", 12, axis="X")
        S.ball(m, (0.05, 0.31, 0.19), (s * (W + 0.03), 0.95, 1.65), "bread", 8, 4)
        if m.lod == 0:
            for dy in (-0.11, 0.09):                    # scored crust
                S.rbox(m, (0.03, 0.055, 0.19), (s * (W + 0.072), 0.95 + dy, 1.69), "crust", r=0, axis="X", k=0, e=0,
                       rot=S.at(rx=32))
    if m.lod < 2:                                       # rear doors: seam, handles, lamps high up
        S.tube(m, [(0, 2.305, 0.55), (0, 2.305, 2.1)], 0.022, "stone_dark", 4)
        for s in (-1, 1):
            S.rbox(m, (0.035, 0.05, 0.16), (s * 0.09, 2.31, 1.28), "charcoal", r=0.012, k=0, e=0)
    if m.lod == 0:
        for s in (-1, 1):
            S.tube(m, [(s * (W + 0.002), -0.32, 0.6), (s * (W + 0.002), -0.32, 1.95)], 0.022, "stone_dark", 4)


TRUCK = dict(L=5.2, W=1.02, sill=0.42, mid=0.76, r=0.43, tw=0.28, axles=(-1.72, 1.55), paint="mustard",
             accent="charcoal", pillar="mustard", handles=(-1.02,),
             top=[(-2.6, 1.08), (-2.5, 1.24), (-2.2, 1.34), (-0.62, 1.36), (-0.56, 1.0), (2.52, 1.0), (2.6, 0.92)],
             cab=(-2.18, -0.66), no_rear=True, seg=10, bumper_sides=4, angles=(0, 55, 125, 180), trim_steps=4,
             glass=dict(yb0=-2.24, yt0=-1.92, yt1=-0.72, yb1=-0.66, zb=1.38, zr=2.12, wb=0.93, wr=0.86, mid=-1.12,
                        crown=0.16))


def truck_service(m):
    """Municipal works truck: cab, drop-side bed with a locker, cones and a ladder rack, amber beacon."""
    c = TRUCK
    W = c["W"]
    body(m, c)
    greenhouse(m, c)
    arch_trim(m, c)
    wheels(m, c)
    dressing(m, c, grille=m.lod == 0, tail_z=0.76, plate_z=0.62, lamps_z=0.94)
    for s in (-1, 1):                                   # drop sides
        S.rbox(m, (0.09, 3.0, 0.36), (s * (W - 0.03), 1.05, 1.2), "mustard", r=0.035, axis="X", k=1, e=0,
               surface="paint_vehicle")
        if m.lod == 0:
            S.rbox(m, (0.11, 3.04, 0.06), (s * (W - 0.03), 1.05, 1.39), "silver", r=0.022, k=1, e=0)
            for y in (0.3, 1.6):
                S.rbox(m, (0.04, 0.09, 0.22), (s * (W + 0.022), y, 1.19), "charcoal", r=0, axis="X", k=0, e=0)
    S.rbox(m, (2 * W - 0.1, 0.09, 0.36), (0, 2.55, 1.2), "mustard", r=0.035, k=1, e=0, surface="paint_vehicle")
    if m.lod == 0:                                      # hazard bars on the tail board
        for x in (-0.38, 0.38):
            S.rbox(m, (0.12, 0.035, 0.34), (x, 2.605, 1.2), "charcoal", r=0, k=0, e=0, rot=S.at(ry=35))
    S.rbox(m, (1.62, 0.52, 0.58), (0, -0.22, 1.33), "slate", r=0.09, axis="X", k=1 if m.lod == 0 else 0, e=0)     # locker
    if m.lod == 0:
        for x in (-0.45, 0.45):
            S.rbox(m, (0.11, 0.05, 0.11), (x, 0.055, 1.43), "silver", r=0, k=0, e=0)
    for x, y in ((-0.45, 1.95), (0.5, 1.75)):                                                    # traffic cones
        if m.lod == 0:                                  # square foot
            S.rbox(m, (0.34, 0.34, 0.05), (x, y, 1.02), "charcoal", r=0, axis="Z", k=0, e=0)
        if m.lod < 2:
            S.lathe(m, [(0.14, 0.0), (0.035, 0.48)] if m.lod else [(0.14, 0.0), (0.09, 0.22), (0.072, 0.3), (0.035, 0.48)], (x, y, 1.08), "terracotta", 6,
                    groups=[("terracotta", "plastic", "toy"), ("paper", "plastic", "toy")],
                    group_of=lambda s, e: 1 if s == 1 and e >= 0 else 0)
    for s in (-1, 1):                                   # ladder rack from the bed over the cab
        x = s * 0.7
        S.tube(m, [(x, 0.3, 1.0), (x, 0.3, 2.34), (x, -1.9, 2.34)] if m.lod else [(x, 0.3, 1.0), (x, 0.3, 2.3)],
               0.038, "silver", 4 if m.lod else 6, "metal")
        if m.lod == 0:
            S.tube(m, [(x, 0.42, 2.34), (x, -1.9, 2.34)], 0.036, "silver", 4, "metal")
            S.tube(m, [(x, -1.75, 2.18), (x, -1.75, 2.34)], 0.03, "silver", 4, "metal")
    if m.lod == 0:
        for y in (-1.75, -0.75, 0.25):
            S.tube(m, [(-0.7, y, 2.37), (0.7, y, 2.37)], 0.026, "wood", 4, "wood")
    S.lathe(m, [(0.14, 0.0), (0.14, 0.05)], (0, -1.45, 2.26), "charcoal", 8)
    S.lathe(m, [(0.1, 0.05), (0.09, 0.18), (0.04, 0.22)], (0, -1.45, 2.26), "amber", 8, kind="glow")


def boxes(c, height, cab_height=None, cab_y=None):
    """Body box up to the belt and one for the cabin or cargo."""
    out = [((2 * c["W"], c["L"], height - 0.15), (0, 0, (height - 0.15) / 2 + 0.15))]
    if cab_height:
        y0, y1 = cab_y
        out.append(((2 * c["W"] - 0.15, y1 - y0, cab_height - height), (0, (y0 + y1) / 2, (cab_height + height) / 2)))
    return out


ASSETS = {
    "Car_Hatch": (car_hatch, boxes(HATCH, 1.02, 1.6, (-0.6, 1.5))),
    "Car_Saloon": (car_saloon, boxes(SALOON, 0.98, 1.49, (-0.65, 1.05))),
    "Car_Classic": (car_classic, [((1.75, 3.7, 0.85), (0, 0, 0.6)), ((1.2, 1.6, 0.62), (0, 0.12, 1.33))]),
    "Van_Delivery": (van_delivery, boxes(VAN, 1.2, 2.34, (-1.45, 2.3))),
    "Truck_Service": (truck_service, boxes(TRUCK, 1.36, 2.4, (-2.1, 0.45))),
}


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    over = []
    for name, (design, colliders) in ASSETS.items():
        if not wanted or name in wanted:
            over += S.make(name, design, "vehicle", colliders, (0, 1, 2), (0.14, 0.05, 0.006), glass_alpha=0.34,
                           recipe="traffic")
    assert not over, over


if __name__ == "__main__":
    main()
