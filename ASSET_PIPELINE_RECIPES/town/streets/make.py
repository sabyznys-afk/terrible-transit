"""The Toybox Transit street kit: road pieces and street props, one FBX per asset in Game/Assets/Art/WN/Town/<Name>/.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [--no-renders] [--only A,B]

Metres, Z up, pivot on the ground at the centre of the footprint.  Road pieces are 6 m long along Blender Y (Unity Z).
Blender -Y arrives in Unity as +Z and Blender +X as Unity -X.

Heights (above the pivot): road surface 0.05 at the edges and 0.09 on the crown; pavement 0.20, so the kerb step from
the road edge is 0.15.  The sidewalk's kerb is on its Blender +X side (Unity -X): unrotated it lies on the Unity +x
side of a road, the doors side in right-hand traffic.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

from mathutils import Vector  # noqa: E402

from shapes import (ball, disc, extrude, lathe, lettering, paint, part, post, produce, rbox, rect, rounded,  # noqa: E402
                    sweep, OVER)

ROAD_HALF, ROAD_EDGE, CROWN = 3.5, 0.05, 0.04
HALF_LEN = 3.0
WALK_TOP = 0.20
ROAD_LODS = (0.20, 0.05, 0.0)                 # road pieces are never culled


# ------------------------------------------------------------------ road pieces
def road_z(x):
    return ROAD_EDGE + CROWN * (1 - (x / ROAD_HALF) ** 2)


def stations(m):
    """Cross-section break points; markings reuse them, so paint follows the crown exactly."""
    if m.lod < 2:
        return [-3.5, -3.3, -2.2, -1.1, 0.0, 1.1, 2.2, 3.3, 3.5]
    return [-3.5, -3.3, 0.0, 3.3, 3.5]


def road_body(m):
    xs = stations(m)
    for x0, x1 in zip(xs, xs[1:]):
        gutter = abs(x0 + x1) / 2 > 3.3
        part(m, [(x0, -HALF_LEN, road_z(x0)), (x1, -HALF_LEN, road_z(x1)), (x1, HALF_LEN, road_z(x1)),
                 (x0, HALF_LEN, road_z(x0))], [(0, 1, 2, 3)], "slate_dark" if gutter else "asphalt", surface="asphalt")
        for y, order in ((-HALF_LEN, (0, 1, 2, 3)), (HALF_LEN, (3, 2, 1, 0))):       # end faces
            part(m, [(x0, y, 0), (x1, y, 0), (x1, y, road_z(x1)), (x0, y, road_z(x0))], [order], "slate_dark",
                 surface="asphalt")
    for x, order in ((-ROAD_HALF, (3, 2, 1, 0)), (ROAD_HALF, (0, 1, 2, 3))):           # outer sides
        part(m, [(x, -HALF_LEN, 0), (x, HALF_LEN, 0), (x, HALF_LEN, road_z(x)), (x, -HALF_LEN, road_z(x))], [order],
             "slate_dark", surface="asphalt")


def stripe(m, x0, x1, y0, y1, colour="off_white", lift=0.005):
    """A thin painted road marking that follows the crown."""
    xs = [x0] + [x for x in stations(m) if x0 < x < x1] + [x1]

    def z(x):                                  # height of the road mesh, which is piecewise linear
        s = stations(m)
        for a, b in zip(s, s[1:]):
            if a <= x <= b:
                return road_z(a) + (road_z(b) - road_z(a)) * (x - a) / (b - a) + lift
        return road_z(x) + lift

    for a, b in zip(xs, xs[1:]):
        part(m, [(a, y0, z(a)), (b, y0, z(b)), (b, y1, z(b)), (a, y1, z(a))], [(0, 1, 2, 3)], colour,
             surface="asphalt")


def edge_lines(m, y0=-HALF_LEN, y1=HALF_LEN):
    for side in (-1, 1):
        lo, hi = sorted((side * 3.06, side * 3.18))
        stripe(m, lo, hi, y0, y1)


def road(m):
    road_body(m)
    edge_lines(m)
    for y in (-2.5, 0.5):                      # 2 m dash, 1 m gap, continues across sections
        stripe(m, -0.07, 0.07, y, y + 2.0)


def crossing(m):
    road_body(m)
    edge_lines(m, -HALF_LEN, -1.7)
    edge_lines(m, 1.7, HALF_LEN)
    for k in range(-3, 4):
        stripe(m, k * 0.86 - 0.24, k * 0.86 + 0.24, -1.6, 1.6)
    stripe(m, 0.12, 3.06, -2.45, -2.15)        # stop line for traffic heading +Y (its right-hand lane is +X)
    stripe(m, -3.06, -0.12, 2.15, 2.45)        # and for traffic heading -Y
    stripe(m, -0.07, 0.07, -HALF_LEN, -2.45)
    stripe(m, -0.07, 0.07, 2.45, HALF_LEN)


def sidewalk(m):
    # slab: the shader draws the paving joints on its top face
    body = WALK_TOP - 0.004
    part(m, [(-1.5, -3, body), (-1.32, -3, body), (-1.32, 3, body), (-1.5, 3, body)], [(0, 1, 2, 3)], "stone_dark",
         surface="concrete")
    part(m, [(-1.32, -3, body), (1.2, -3, body), (1.2, 3, body), (-1.32, 3, body)], [(0, 1, 2, 3)], "paving")
    for y, order in ((-3, (0, 1, 2, 3)), (3, (3, 2, 1, 0))):
        part(m, [(-1.5, y, 0), (1.2, y, 0), (1.2, y, body), (-1.5, y, body)], [order], "stone_dark", surface="concrete")
    part(m, [(-1.5, -3, 0), (-1.5, 3, 0), (-1.5, 3, body), (-1.5, -3, body)], [(3, 2, 1, 0)], "stone_dark",
         surface="concrete")
    # six kerb stones with a rounded nose towards the road
    nose = [(1.2, 0.0), (1.5, 0.0), (1.5, 0.155), (1.485, 0.185), (1.455, WALK_TOP), (1.2, WALK_TOP)]
    count = 6 if m.lod < 2 else 1
    size = 6.0 / count
    for k in range(count):
        y = -3.0 + k * size
        gap = 0.006 if m.lod == 0 else 0.0
        extrude(m, nose, "Y", y + gap, y + size - gap, "kerb", c=0.012)
    if m.lod == 0:                             # mortar bed seen in the joints
        part(m, [(1.2, -3, 0.17), (1.47, -3, 0.17), (1.47, 3, 0.17), (1.2, 3, 0.17)], [(0, 1, 2, 3)], "stone_dark",
             surface="concrete")


def manhole(m):
    """Cast-iron cover with our own wheel pattern.  Sits on the road surface."""
    lathe(m, (0, 0, 0), [(0.39, 0.0), (0.375, 0.022), (0.345, 0.028), (0.33, 0.016)], 20, "metal", surface="metal")
    lathe(m, (0, 0, 0), [(0.33, 0.016), (0.305, 0.022), (0.0, 0.022)], 20, "slate_dark", surface="metal")
    m.smallest = min(m.smallest, 0.03)
    if m.lod == 2:
        return
    lathe(m, (0, 0, 0), [(0.095, 0.022), (0.082, 0.032), (0.0, 0.032)], 12, "metal", surface="metal")
    count = 8 if m.lod == 0 else 4
    for k in range(count):
        a = 2 * math.pi * k / count
        da = 0.20
        pts = [(0.13, a - da * 1.3), (0.28, a - da), (0.28, a + da), (0.13, a + da * 1.3)]
        top = [(r * math.cos(b), r * math.sin(b), 0.031) for r, b in pts]
        low = [(r * 1.0 * math.cos(b), r * math.sin(b), 0.022) for r, b in pts]
        part(m, top + low, [(0, 1, 2, 3), (4, 5, 1, 0), (5, 6, 2, 1), (6, 7, 3, 2), (7, 4, 0, 3)], "slate",
             surface="metal", closed=False)


def drain(m):
    """Kerb-side grate, long side along the kerb (Y)."""
    for x in (-0.17, 0.17):
        rbox(m, (0.05, 0.64, 0.032), (x, 0, 0.016), "metal", c=0.008, axis="Y", surface="metal")
    for y in (-0.295, 0.295):
        rbox(m, (0.29, 0.05, 0.032), (0, y, 0.016), "metal", c=0.008, axis="X", surface="metal")
    part(m, [(-0.15, -0.27, 0.006), (0.15, -0.27, 0.006), (0.15, 0.27, 0.006), (-0.15, 0.27, 0.006)],
         [(0, 1, 2, 3)], "rubber")
    if m.lod == 2:
        return
    for k in range(6):
        rbox(m, (0.30, 0.040, 0.030), (0, -0.225 + k * 0.09, 0.015), "slate_dark", c=0.008, axis="X",
             surface="metal")


# ------------------------------------------------------------------ props
def lamp(m):
    """A cast-iron post with a four-sided glowing lantern."""
    at = (0, 0, 0)
    lathe(m, at, [(0.24, 0.0), (0.24, 0.08), (0.17, 0.13), (0.125, 0.48), (0.15, 0.53), (0.15, 0.58), (0.085, 0.68)],
          10, "slate_dark")
    post(m, 0, 0, 0.66, 3.55, 0.08, "slate_dark", 8, r_top=0.055)
    for z in ((1.15, 3.05) if m.lod == 0 else ()):
        lathe(m, at, [(0.065, z - 0.06), (0.11, z - 0.02), (0.11, z + 0.02), (0.06, z + 0.06)], 8, "slate_dark")
    if m.lod == 0:                             # ladder rest
        sweep(m, [(-0.36, 0, 3.28), (0.36, 0, 3.28)], 0.024, 6, "slate_dark", caps=(False, False))
        for x in (-0.37, 0.37):
            ball(m, (x, 0, 3.28), 0.05, "mustard", 8, 5)
    lathe(m, at, [(0.06, 3.50), (0.14, 3.67)], 8, "slate_dark")
    lathe(m, at, [(0.0, 3.66), (0.19, 3.66), (0.255, 3.72), (0.245, 3.765), (0.0, 3.765)], 4, "slate_dark", turn=0.5)
    # glowing body, wider at the top
    lathe(m, at, [(0.215, 3.75), (0.355, 4.27)], 4, "lamp", kind="glow", turn=0.5)
    if m.lod < 2:
        for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            sweep(m, [(0.152 * sx, 0.152 * sy, 3.74), (0.253 * sx, 0.253 * sy, 4.28)], 0.022, 4, "slate_dark",
                  caps=(False, False), turn=0.5)
        for side in (-1, 1) if m.lod == 0 else ():        # a glazing bar on each face
            sweep(m, [(0, side * 0.156, 3.75), (0, side * 0.254, 4.27)], 0.016, 4, "slate_dark", caps=(False, False))
            sweep(m, [(side * 0.156, 0, 3.75), (side * 0.254, 0, 4.27)], 0.016, 4, "slate_dark", caps=(False, False))
    # hat: eave, bell roof, chimney, finial
    lathe(m, at, [(0.0, 4.26), (0.42, 4.26), (0.43, 4.30), (0.39, 4.33)], 4, "slate_dark", turn=0.5)
    lathe(m, at, [(0.37, 4.32), (0.27, 4.42), (0.15, 4.50), (0.09, 4.56)], 8, "slate")
    if m.lod == 0:
        lathe(m, at, [(0.09, 4.56), (0.09, 4.62), (0.12, 4.64), (0.04, 4.70)], 8, "slate_dark")
    ball(m, (0, 0, 4.75), 0.065, "mustard", 8, 6)


def traffic_light(m):
    """Three lenses facing -Y.  The green one glows; a game that switches lights needs its own lamp objects."""
    lathe(m, (0, 0, 0), [(0.20, 0.0), (0.20, 0.06), (0.11, 0.16), (0.085, 0.22)], 10, "slate_dark")
    post(m, 0, 0, 0.2, 2.68, 0.07, "slate", 8)
    for z in ((0.55, 0.95) if m.lod == 0 else (0.75,)):
        lathe(m, (0, 0, 0), [(0.07, z - 0.02), (0.085, z), (0.085, z + 0.14), (0.07, z + 0.16)], 10, "paper")
    steps = 2 if m.lod == 0 else 1
    extrude(m, rounded(-0.21, 2.66, 0.21, 3.78, 0.09, 0.19, steps), "Y", -0.15, 0.14, "charcoal", c=0.03)
    for z, on, colour, off in ((3.54, False, "red_trouble", "brick_dark"), (3.22, False, "amber", "wood"),
                               (2.90, True, "leaf_light", "forest")):
        if m.lod == 0:
            lathe(m, (0, -0.148, z), [(0.125, 0.0), (0.12, 0.022), (0.10, 0.026)], 10, "slate_dark", front=True)
        lathe(m, (0, -0.148, z), [(0.102, 0.018), (0.080, 0.050), (0.045, 0.066), (0.0, 0.072)], 10,
              colour if on else off, kind="glow" if on else "toy", surface="lamp" if on else "plastic", front=True)
        if m.lod == 2:
            continue
        n = 6 if m.lod == 0 else 3
        angles = [math.radians(15 + 150 * i / n) for i in range(n + 1)]
        hood = [(0.160 * math.cos(a), z + 0.152 * math.sin(a)) for a in angles]
        hood += [(0.130 * math.cos(a), z + 0.122 * math.sin(a)) for a in reversed(angles)]
        extrude(m, hood, "Y", -0.27, -0.145, "charcoal", c=0)
    lathe(m, (0, 0, 0), [(0.10, 3.77), (0.07, 3.83), (0.0, 3.86)], 10, "slate_dark")


def sign_stop(m):
    """Our own stop sign: a rounded shield in terracotta with a big open hand."""
    lathe(m, (0, 0, 0), [(0.16, 0.0), (0.16, 0.05), (0.075, 0.12)], 10, "slate_dark")
    post(m, 0, 0.0, 0.1, 2.14, 0.05, "metal", 8)
    steps = 4 if m.lod == 0 else 2 if m.lod == 1 else 1

    def shield(k):
        # bottom: a soft point; top: two round shoulders
        outline = [(0.0, -0.47), (0.36, -0.34), (0.43, -0.08)]
        outline += [(x, z) for x, z in rounded(-0.43, -0.10, 0.43, 0.43, 0.02, 0.17, steps)
                    if z > 0.0]
        outline += [(-0.43, -0.08), (-0.36, -0.34)]
        return [(x * k, 2.55 + z * k) for x, z in outline]

    extrude(m, shield(1.0), "Y", -0.075, -0.005, "paper", c=0.018)
    face = ((0, -0.075, 0.0), (1, 0, 0), (0, 0, 1))
    paint(m, face, shield(0.86), "terracotta", lift=0.004)
    # the hand, with the word under it
    def hand(poly):
        return [(x * 0.88, 2.66 + (z - 2.56) * 0.88) for x, z in poly]

    round_steps = 2 if m.lod == 0 else 1
    paint(m, face, hand(rounded(-0.13, 2.33, 0.12, 2.56, 0.10, 0.02, round_steps)), "paper", lift=0.008)
    for x, top in ((-0.10, 2.73), (-0.037, 2.78), (0.026, 2.77), (0.089, 2.70)):
        paint(m, face, hand(rounded(x - 0.028, 2.50, x + 0.028, top, 0.005, 0.028, round_steps)), "paper",
              lift=0.0084)
    paint(m, face, hand([(0.08, 2.38), (0.21, 2.52), (0.205, 2.575), (0.16, 2.58), (0.09, 2.50)]), "paper",
          lift=0.0092)
    if m.lod < 2:
        lettering(m, ((0, -0.075, 2.32), (1, 0, 0), (0, 0, 1)), "STOP", 0.11, 0.028, "paper", lift=0.008)
    ball(m, (0, -0.04, 3.04), 0.045, "slate_dark", 8, 5)


def arrow_board(m, z, direction, colour, text, icon):
    """A fingerpost board pointing along +X or -X with its name and our own picture on both faces."""
    d = direction
    outline = [(0.06, -0.135), (0.98, -0.135), (1.18, 0.0), (0.98, 0.135), (0.06, 0.135)]
    profile = [(d * x, z + v) for x, v in outline]
    if d < 0:
        profile.reverse()
    extrude(m, profile, "Y", -0.035, 0.035, colour, c=0.012)
    if m.lod == 2:
        return
    ink = "ink" if colour == "mustard" else "paper"
    for side in (-1, 1):                       # -1: the face towards -Y
        u = (1, 0, 0) if side < 0 else (-1, 0, 0)
        y = side * 0.035

        def frame(x):
            return ((x, y, z), u, (0, 0, 1))

        # the picture sits by the post, the name fills the rest, on both faces
        icon(m, frame(d * 0.20), ink)
        if m.lod:
            continue
        lettering(m, frame(d * 0.66), text, 0.12, 0.027, ink, lift=0.005, max_width=0.62)


def icon_harbour(m, f, ink):                   # a little boat
    paint(m, f, [(-0.08, -0.02), (0.08, -0.02), (0.05, -0.07), (-0.05, -0.07)], ink)
    paint(m, f, [(-0.005, 0.0), (0.065, 0.0), (-0.005, 0.085)], ink)


def icon_market(m, f, ink):                    # a stall awning
    paint(m, f, [(-0.085, 0.015), (0.085, 0.015), (0.06, 0.075), (-0.06, 0.075)], ink)
    for x in (-0.06, 0.045):
        paint(m, f, rect(x, -0.075, x + 0.016, 0.01), ink)
    paint(m, f, rect(-0.075, -0.03, 0.075, -0.01), ink)


def icon_park(m, f, ink):                      # a tree
    paint(m, f, disc(0.0, 0.02, 0.062, 8), ink)
    paint(m, f, rect(-0.012, -0.08, 0.012, -0.02), ink)


def sign_direction(m):
    lathe(m, (0, 0, 0), [(0.17, 0.0), (0.17, 0.06), (0.09, 0.14), (0.065, 0.2)], 10, "slate_dark")
    post(m, 0, 0, 0.18, 3.02, 0.058, "slate_dark", 8)
    arrow_board(m, 2.82, 1, "petrol", "HARBOUR", icon_harbour)
    arrow_board(m, 2.50, -1, "mustard", "MARKET", icon_market)
    arrow_board(m, 2.18, 1, "forest", "PARK", icon_park)
    ball(m, (0, 0, 3.08), 0.085, "mustard", 10, 7)


def bench(m):
    """A park bench with curled cast-iron ends."""
    side = [(-0.30, 0.0), (-0.22, 0.0), (-0.17, 0.28), (0.12, 0.28), (0.20, 0.0), (0.29, 0.0), (0.24, 0.40),
            (0.36, 0.90), (0.33, 0.95), (0.29, 0.92), (0.16, 0.45), (-0.27, 0.45), (-0.31, 0.40), (-0.25, 0.34)]
    for x in (-0.82, 0.82):
        extrude(m, side, "X", x - 0.035, x + 0.035, "forest", c=0.014, surface="paint_vehicle")
        # armrest: a swept bar curling down at the front
        path = [(x, -0.22, 0.44), (x, -0.27, 0.62), (x, -0.20, 0.68), (x, 0.02, 0.69), (x, 0.24, 0.70)]
        sweep(m, path if m.lod == 0 else path[::2], 0.032, 6, "forest", surface="paint_vehicle")

    def slat(y, z, depth, height, pitch=0.0):
        c, s = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
        a, b, k = depth / 2, height / 2, 0.016 if m.lod == 0 else 0.0
        if m.lod == 0:
            pts = [(-a + k, -b), (a - k, -b), (a, -b + k), (a, b - k), (a - k, b), (-a + k, b), (-a, b - k),
                   (-a, -b + k)]
        else:
            pts = rect(-a, -b, a, b)
        extrude(m, [(y + u * c - v * s, z + u * s + v * c) for u, v in pts], "X", -0.91, 0.91, "wood", c=0.012)

    if m.lod == 2:
        slat(-0.05, 0.47, 0.42, 0.05)
        slat(0.27, 0.73, 0.05, 0.36, -14)
        return
    for y in (-0.215, -0.075, 0.065):
        slat(y, 0.475, 0.12, 0.05)
    for y, z in ((0.235, 0.62), (0.285, 0.80)):
        slat(y, z, 0.05, 0.15, -15)


def litter_bin(m):
    at = (0, 0, 0)
    lathe(m, at, [(0.22, 0.0), (0.23, 0.05), (0.19, 0.09)], 12, "slate_dark")
    lathe(m, at, [(0.215, 0.085), (0.262, 0.16), (0.278, 0.74), (0.255, 0.80)], 14, "forest", surface="paint_vehicle")
    for z, r in ((0.22, 0.285), (0.68, 0.295)) if m.lod == 0 else ((0.68, 0.295),):
        lathe(m, at, [(r - 0.03, z - 0.035), (r, z - 0.015), (r, z + 0.015), (r - 0.03, z + 0.035)], 14, "mustard")
    if m.lod == 0:
        for k in range(10):                    # raised staves
            a = 2 * math.pi * k / 10
            sweep(m, [(0.268 * math.cos(a), 0.268 * math.sin(a), 0.26), (0.280 * math.cos(a), 0.280 * math.sin(a), 0.64)],
                  0.022, 4, "forest", surface="paint_vehicle")
    lathe(m, at, [(0.255, 0.80), (0.20, 0.81), (0.20, 0.90), (0.0, 0.90)], 10, "rubber")          # the mouth
    lathe(m, at, [(0.21, 0.95), (0.30, 0.955), (0.305, 0.99), (0.25, 1.06), (0.13, 1.11), (0.0, 1.12)], 14,
          "slate_dark")
    lathe(m, at, [(0.0, 0.95), (0.21, 0.95)], 14, "slate_dark")
    for side in (-1, 1) if m.lod < 2 else ():
        rbox(m, (0.05, 0.08, 0.22), (side * 0.235, 0, 0.89), "slate_dark", c=0.012, axis="Z")
    ball(m, (0, 0, 1.14), 0.05, "mustard", 8, 5)


def mailbox(m):
    """Our own pillar box: mustard, domed, with an envelope."""
    at = (0, 0, 0)
    lathe(m, at, [(0.31, 0.0), (0.31, 0.08), (0.265, 0.13), (0.245, 0.17)], 16, "slate_dark")
    lathe(m, at, [(0.245, 0.17), (0.245, 1.14)], 16, "mustard", surface="paint_vehicle")
    if m.lod == 0:
        lathe(m, at, [(0.24, 0.30), (0.265, 0.32), (0.265, 0.37), (0.24, 0.39)], 16, "slate_dark")
    lathe(m, at, [(0.245, 1.12), (0.30, 1.15), (0.305, 1.22), (0.265, 1.25)], 16, "slate_dark")
    lathe(m, at, [(0.265, 1.25), (0.21, 1.35), (0.11, 1.41), (0.0, 1.43)], 16, "mustard", surface="paint_vehicle")
    ball(m, (0, 0, 1.46), 0.055, "slate_dark", 8, 6)
    # posting slot: a raised lip around a dark mouth, on the front
    rbox(m, (0.27, 0.06, 0.035), (0, -0.25, 1.045), "slate_dark", c=0.01, axis="X")
    if m.lod == 0:
        rbox(m, (0.27, 0.05, 0.03), (0, -0.245, 0.975), "slate_dark", c=0.008, axis="X")
    paint(m, ((0, -0.247, 0), (1, 0, 0), (0, 0, 1)), rect(-0.115, 0.988, 0.115, 1.03), "ink", lift=0.006)
    # door with the envelope
    extrude(m, rounded(-0.15, 0.46, 0.15, 0.90, 0.03, 0.09, 3 if m.lod == 0 else 1), "Y", -0.265, -0.20,
            "butter", c=0.012)
    f = ((0, -0.265, 0), (1, 0, 0), (0, 0, 1))
    paint(m, f, rect(-0.105, 0.62, 0.105, 0.77), "slate_dark", lift=0.004)
    paint(m, f, [(-0.093, 0.758), (0.093, 0.758), (0.0, 0.685)], "paper", lift=0.008)
    paint(m, f, [(-0.093, 0.632), (0.093, 0.632), (0.093, 0.742), (0.0, 0.668), (-0.093, 0.742)], "paper", lift=0.008)
    if m.lod == 0:
        ball(m, (0.08, -0.27, 0.53), 0.022, "slate_dark", 6, 4)


def utility_box(m):
    rbox(m, (0.98, 0.46, 0.12), (0, 0, 0.06), "stone_dark", c=0.025, axis="X", surface="concrete")
    rbox(m, (0.88, 0.38, 1.02), (0, 0, 0.62), "sage", c=0.045, axis="Z", surface="paint_vehicle")
    extrude(m, [(-0.235, 1.11), (0.235, 1.11), (0.245, 1.15), (0.12, 1.21), (-0.12, 1.21), (-0.245, 1.15)], "X",
            -0.49, 0.49, "slate_dark", c=0.022)
    for x in (-0.215, 0.215):                  # two doors, proud of the body
        extrude(m, rounded(x - 0.20, 0.18, x + 0.20, 1.06, 0.03, steps=2 if m.lod == 0 else 1), "Y", -0.215, -0.185,
                "sage", c=0.01, surface="paint_vehicle")
    if m.lod == 2:
        return
    for x in (-0.215, 0.215):
        for k in range(3):
            z = 0.30 + k * 0.075
            extrude(m, [(-0.215, z + 0.035), (-0.245, z), (-0.215, z)], "X", x - 0.13, x + 0.13, "forest", c=0)
    for x in (-0.05, 0.05):
        rbox(m, (0.03, 0.035, 0.13), (x, -0.228, 0.70), "metal", c=0.008, axis="Z", surface="metal")
    f = ((0.215, -0.215, 0.83), (1, 0, 0), (0, 0, 1))
    paint(m, f, [(0.0, 0.135), (0.12, -0.075), (-0.12, -0.075)], "ink", lift=0.004)
    paint(m, f, [(0.0, 0.10), (0.092, -0.058), (-0.092, -0.058)], "amber", lift=0.008)
    paint(m, f, [(0.012, 0.062), (-0.030, -0.004), (-0.002, -0.004), (-0.016, -0.048), (0.030, 0.018), (0.002, 0.018)],
          "ink", lift=0.012)


def fence(m):
    """3 m of painted railing; the end posts sit inside the 3 m, so sections tile side by side."""
    for x in (-1.45, 1.45):
        rbox(m, (0.10, 0.10, 1.05), (x, 0, 0.525), "forest", c=0.022, axis="Z", surface="paint_vehicle")
        if m.lod == 0:
            lathe(m, (x, 0, 0), [(0.085, 0.0), (0.085, 0.04), (0.055, 0.08)], 8, "slate_dark")
        ball(m, (x, 0, 1.11), 0.07, "mustard", 8, 6)
    for z in (0.22, 0.86):
        rbox(m, (2.80, 0.05, 0.05), (0, 0, z), "forest", c=0.014, axis="X", surface="paint_vehicle")
    count = 11
    for k in range(count):
        x = -1.45 + 2.90 * (k + 1) / (count + 1)
        sweep(m, [(x, 0, 0.10), (x, 0, 0.98)], 0.023, 6 if m.lod == 0 else 4, "forest", caps=(False, False),
              surface="paint_vehicle")
        if m.lod == 0:
            lathe(m, (x, 0, 0), [(0.021, 0.97), (0.038, 1.0), (0.0, 1.07)], 6, "forest", surface="paint_vehicle")


def bollard(m):
    at = (0, 0, 0)
    lathe(m, at, [(0.15, 0.0), (0.15, 0.05), (0.115, 0.09), (0.105, 0.14)], 14, "slate_dark")
    lathe(m, at, [(0.105, 0.14), (0.082, 0.66)], 14, "slate_dark")
    lathe(m, at, [(0.082, 0.66), (0.102, 0.68), (0.102, 0.74), (0.082, 0.76)], 14, "paper")
    lathe(m, at, [(0.082, 0.76), (0.080, 0.82), (0.105, 0.85), (0.075, 0.89)], 14, "slate_dark")
    ball(m, (0, 0, 0.95), 0.092, "slate_dark", 14, 9)


def barrier(m):
    """A road-works barrier: two boards with slanted stripes and an amber warning lamp."""
    for x in (-0.82, 0.82):
        rbox(m, (0.14, 0.55, 0.09), (x, 0, 0.045), "charcoal", c=0.03, axis="Y")
        rbox(m, (0.08, 0.07, 0.95), (x, 0, 0.55), "slate", c=0.018, axis="Z")
    for z0, z1 in ((0.38, 0.54), (0.74, 0.98)):
        rbox(m, (1.86, 0.06, z1 - z0), (0, 0, (z0 + z1) / 2), "paper", c=0.015, axis="X")
        for side in (-1, 1):
            u = (1, 0, 0) if side < 0 else (-1, 0, 0)
            f = ((0, side * 0.03, 0), u, (0, 0, 1))
            lean = z1 - z0
            count = 4 if m.lod < 2 else 2
            step = 1.80 / count
            for k in range(count):
                a = -0.90 + k * step
                paint(m, f, [(a, z0 + 0.018), (a + step / 2, z0 + 0.018),
                             (min(0.91, a + step / 2 + lean * 0.8), z1 - 0.018), (a + lean * 0.8, z1 - 0.018)],
                      "terracotta", lift=0.004)
    lathe(m, (0.82, 0, 0), [(0.05, 1.02), (0.11, 1.04), (0.11, 1.09), (0.075, 1.11)], 10, "charcoal")
    lathe(m, (0.82, 0, 0), [(0.085, 1.11), (0.09, 1.16), (0.065, 1.22), (0.0, 1.245)], 10, "amber", kind="glow")


def _junction_pad(m, arm_px=True, arm_nx=True, arm_py=True, arm_ny=True):
    """Shared 13x13 m junction builder: 7 m wide road arms meeting at a crowned pad, with kerbside corner sidewalks."""
    # Core 7x7 m road intersection square + subtle crown
    h, r = 6.5, ROAD_HALF
    z_mid = ROAD_EDGE + CROWN * 0.65
    pts = [(-r, -r), (r, -r), (r, r), (-r, r)]
    for i in range(4):
        a, b = pts[i], pts[(i + 1) % 4]
        part(m, [(a[0], a[1], ROAD_EDGE), (b[0], b[1], ROAD_EDGE), (0, 0, z_mid)], [(0, 1, 2)], "asphalt", surface="asphalt")
    # Road arms (3 m long each from +-3.5 to +-6.5)
    arms = []
    if arm_ny:
        arms.append(((-r, -h), (r, -h), (r, -r), (-r, -r), "y", -1))
    if arm_py:
        arms.append(((-r, r), (r, r), (r, h), (-r, h), "y", 1))
    if arm_px:
        arms.append(((r, -r), (h, -r), (h, r), (r, r), "x", 1))
    if arm_nx:
        arms.append(((-h, -r), (-r, -r), (-r, r), (-h, r), "x", -1))
    for p0, p1, p2, p3, axis, sgn in arms:
        part(m, [(p0[0], p0[1], ROAD_EDGE), (p1[0], p1[1], ROAD_EDGE), (p2[0], p2[1], ROAD_EDGE), (p3[0], p3[1], ROAD_EDGE)],
             [(0, 1, 2, 3)], "asphalt", surface="asphalt")
        # Stop line & short crosswalk dash hint on each entry
        if axis == "y":
            y_bar = sgn * (r + 1.1)
            part(m, [(0.15 * -sgn if sgn < 0 else -3.0, y_bar - 0.16, ROAD_EDGE + 0.006),
                     (3.0 if sgn < 0 else -0.15, y_bar - 0.16, ROAD_EDGE + 0.006),
                     (3.0 if sgn < 0 else -0.15, y_bar + 0.16, ROAD_EDGE + 0.006),
                     (0.15 * -sgn if sgn < 0 else -3.0, y_bar + 0.16, ROAD_EDGE + 0.006)], [(0, 1, 2, 3)], "off_white", surface="asphalt")
        else:
            x_bar = sgn * (r + 1.1)
            y0, y1 = (-3.0, -0.15) if sgn < 0 else (0.15, 3.0)
            part(m, [(x_bar - 0.16, y0, ROAD_EDGE + 0.006), (x_bar + 0.16, y0, ROAD_EDGE + 0.006),
                     (x_bar + 0.16, y1, ROAD_EDGE + 0.006), (x_bar - 0.16, y1, ROAD_EDGE + 0.006)], [(0, 1, 2, 3)], "off_white", surface="asphalt")

    # Helper for a 3x3 m kerb corner or straight edge sidewalk slab
    def walk_block(x0, x1, y0, y1):
        body = WALK_TOP - 0.004
        part(m, [(x0, y0, body), (x1, y0, body), (x1, y1, body), (x0, y1, body)], [(0, 1, 2, 3)], "paving")
        for p, q in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
            part(m, [(p[0], p[1], 0), (q[0], q[1], 0), (q[0], q[1], body), (p[0], p[1], body)], [(0, 1, 2, 3)],
                 "stone_dark", surface="concrete")

    # 4 corner blocks at |x| in [3.5, 6.5], |y| in [3.5, 6.5]
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * r, sx * h))
            y0, y1 = sorted((sy * r, sy * h))
            walk_block(x0, x1, y0, y1)
            # Kerb edging towards road sides
            if m.lod < 2:
                kx0, kx1 = sorted((sx * r, sx * (r + 0.28)))
                ky0, ky1 = sorted((sy * r, sy * (r + 0.28)))
                rbox(m, (kx1 - kx0, y1 - y0, WALK_TOP), ((kx0 + kx1) / 2, (y0 + y1) / 2, WALK_TOP / 2), "kerb", c=0.012)
                rbox(m, (x1 - x0, ky1 - ky0, WALK_TOP), ((x0 + x1) / 2, (ky0 + ky1) / 2, WALK_TOP / 2), "kerb", c=0.012)

    # Closed sidewalk strip for any blocked arm
    if not arm_nx:
        walk_block(-h, -r, -r, r)
        if m.lod < 2:
            rbox(m, (0.28, r * 2, WALK_TOP), (-r - 0.14, 0, WALK_TOP / 2), "kerb", c=0.012)
    if not arm_px:
        walk_block(r, h, -r, r)
        if m.lod < 2:
            rbox(m, (0.28, r * 2, WALK_TOP), (r + 0.14, 0, WALK_TOP / 2), "kerb", c=0.012)


def intersection(m):
    """13x13 m four-way intersection (7 m roads + 3 m corner sidewalks)."""
    _junction_pad(m, arm_px=True, arm_nx=True, arm_py=True, arm_ny=True)


def t_junction(m):
    """13x13 m three-way T-junction (road arms on -Y, +Y, +X; continuous sidewalk on -X)."""
    _junction_pad(m, arm_px=True, arm_nx=False, arm_py=True, arm_ny=True)


def sidewalk_corner(m):
    """3x3 m rounded-kerb corner sidewalk piece."""
    body = WALK_TOP - 0.004
    part(m, [(-1.5, -1.5, body), (1.5, -1.5, body), (1.5, 1.5, body), (-1.5, 1.5, body)], [(0, 1, 2, 3)], "paving")
    for p, q in (((-1.5, -1.5), (1.5, -1.5)), ((1.5, -1.5), (1.5, 1.5)), ((1.5, 1.5), (-1.5, 1.5)), ((-1.5, 1.5), (-1.5, -1.5))):
        part(m, [(p[0], p[1], 0), (q[0], q[1], 0), (q[0], q[1], body), (p[0], p[1], body)], [(0, 1, 2, 3)],
             "stone_dark", surface="concrete")
    rbox(m, (0.28, 3.0, WALK_TOP), (1.36, 0, WALK_TOP / 2), "kerb", c=0.012)
    rbox(m, (3.0, 0.28, WALK_TOP), (0, -1.36, WALK_TOP / 2), "kerb", c=0.012)


def parking_bay(m):
    """3x6 m kerbside parking bay with painted stall lines."""
    part(m, [(-1.5, -3.0, ROAD_EDGE), (1.5, -3.0, ROAD_EDGE), (1.5, 3.0, ROAD_EDGE), (-1.5, 3.0, ROAD_EDGE)],
         [(0, 1, 2, 3)], "asphalt", surface="asphalt")
    rbox(m, (0.28, 6.0, WALK_TOP), (-1.36, 0, WALK_TOP / 2), "kerb", c=0.012)
    for y in (-2.9, 0.0, 2.9):
        part(m, [(-1.15, y - 0.06, ROAD_EDGE + 0.006), (1.4, y - 0.06, ROAD_EDGE + 0.006),
                 (1.4, y + 0.06, ROAD_EDGE + 0.006), (-1.15, y + 0.06, ROAD_EDGE + 0.006)],
             [(0, 1, 2, 3)], "off_white", surface="asphalt")


# ------------------------------------------------------------------ views and export
def around(width, height, distance=None):
    """Two review views: three-quarter close up and from 15 m behind and 7 m up (the game's chase distance)."""
    d = distance or max(width * 1.8, height * 2.4)
    mid = height * 0.5
    return [("close", (d * 0.55, -d * 0.85, mid + d * 0.28), (0, 0, mid), 50),
            ("game", (5.0, -15.0, 7.0), (0, 0, mid), 36)]


ROAD_VIEWS = [("close", (5.5, -7.5, 4.0), (0, -0.4, 0), 35), ("game", (1.75, -15.0, 7.0), (0, 0, 0), 36)]

# name, builder, category, colliders, views, lod screen heights, road/walk surface top
ASSETS = [
    ("Street_Road", road, "road", [((7.0, 6.0, 0.07), (0, 0, 0.035))], ROAD_VIEWS, ROAD_LODS,
     {"top_edge_m": ROAD_EDGE, "top_crown_m": ROAD_EDGE + CROWN, "collider_top_m": 0.07}),
    ("Street_Crossing", crossing, "road", [((7.0, 6.0, 0.07), (0, 0, 0.035))], ROAD_VIEWS, ROAD_LODS,
     {"top_edge_m": ROAD_EDGE, "top_crown_m": ROAD_EDGE + CROWN, "collider_top_m": 0.07}),
    ("Street_Sidewalk", sidewalk, "road", [((3.0, 6.0, WALK_TOP), (0, 0, WALK_TOP / 2))], ROAD_VIEWS, ROAD_LODS,
     {"top_m": WALK_TOP, "kerb_side_blender": "+X", "kerb_step_above_road_edge_m": WALK_TOP - ROAD_EDGE}),
    ("Street_Manhole", manhole, "road", [], [("close", (0.8, -1.1, 0.9), (0, 0, 0), 50)], (0.1, 0.04, 0.01),
     {"top_m": 0.032, "placed_on": "road or pavement surface"}),
    ("Street_Drain", drain, "road", [], [("close", (0.8, -1.1, 0.9), (0, 0, 0), 50)], (0.1, 0.04, 0.01),
     {"top_m": 0.032, "placed_on": "road gutter, long side along the kerb"}),
    ("Street_Lamp", lamp, "prop", [((0.30, 0.30, 4.5), (0, 0, 2.25))],
     around(0.9, 4.9, 12.0) + [("lantern", (1.3, -1.9, 4.2), (0, 0, 4.1), 50)], (0.2, 0.07, 0.01), None),
    ("Street_TrafficLight", traffic_light, "prop", [((0.20, 0.20, 2.66), (0, 0, 1.33)),
                                                    ((0.42, 0.30, 1.2), (0, 0, 3.26))],
     around(0.6, 3.9, 9.5) + [("head", (0.7, -2.2, 3.5), (0, 0, 3.22), 55)], (0.2, 0.07, 0.01), None),
    ("Street_Sign_Stop", sign_stop, "prop", [((0.12, 0.12, 2.1), (0, 0, 1.05)), ((0.86, 0.09, 0.9), (0, -0.04, 2.55))],
     around(0.9, 3.1, 7.0), (0.2, 0.07, 0.01), None),
    ("Street_Sign_Direction", sign_direction, "prop", [((0.14, 0.14, 3.1), (0, 0, 1.55))],
     [("close", (1.2, -4.6, 2.9), (0.0, 0, 2.4), 50), ("back", (-1.2, 4.6, 2.9), (0.0, 0, 2.4), 50),
      ("game", (5.0, -15.0, 7.0), (0, 0, 1.6), 36)], (0.2, 0.07, 0.01), None),
    ("Street_Bench", bench, "prop", [((1.90, 0.62, 0.95), (0, 0.03, 0.475))], around(1.9, 1.0, 3.6),
     (0.15, 0.05, 0.01), None),
    ("Street_Bin", litter_bin, "prop", [((0.60, 0.60, 1.15), (0, 0, 0.575))], around(0.6, 1.2, 2.8),
     (0.12, 0.04, 0.01), None),
    ("Street_Mailbox", mailbox, "prop", [((0.60, 0.60, 1.45), (0, 0, 0.725))], around(0.65, 1.5, 3.2),
     (0.14, 0.05, 0.01), None),
    ("Street_UtilityBox", utility_box, "prop", [((0.98, 0.49, 1.2), (0, 0, 0.6))], around(1.0, 1.2, 3.0),
     (0.14, 0.05, 0.01), None),
    ("Street_Fence", fence, "prop", [((3.0, 0.12, 1.12), (0, 0, 0.56))], around(3.0, 1.2, 4.2),
     (0.15, 0.05, 0.01), None),
    ("Street_Bollard", bollard, "prop", [((0.30, 0.30, 1.04), (0, 0, 0.52))], around(0.35, 1.05, 2.4),
     (0.1, 0.04, 0.01), None),
    ("Street_Barrier", barrier, "prop", [((1.9, 0.55, 1.0), (0, 0, 0.5))], around(1.9, 1.25, 3.8),
     (0.15, 0.05, 0.01), None),
    ("Street_Intersection", intersection, "road", [((13.0, 13.0, 0.07), (0, 0, 0.035))], ROAD_VIEWS, ROAD_LODS,
     {"top_edge_m": ROAD_EDGE, "size_m": 13.0}),
    ("Street_TJunction", t_junction, "road", [((13.0, 13.0, 0.07), (0, 0, 0.035))], ROAD_VIEWS, ROAD_LODS,
     {"top_edge_m": ROAD_EDGE, "size_m": 13.0}),
    ("Street_SidewalkCorner", sidewalk_corner, "road", [((3.0, 3.0, WALK_TOP), (0, 0, WALK_TOP / 2))], ROAD_VIEWS, ROAD_LODS,
     {"top_m": WALK_TOP, "size_m": 3.0}),
    ("Street_ParkingBay", parking_bay, "road", [((3.0, 6.0, 0.07), (0, 0, 0.035))], ROAD_VIEWS, ROAD_LODS,
     {"top_edge_m": ROAD_EDGE, "footprint_m": [3.0, 6.0]}),
]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set()
    if "--only" in args:
        only = {s.strip() for s in args[args.index("--only") + 1].split(",") if s.strip()}
    totals = {}
    for name, build, category, colliders, views, heights, extra in ASSETS:
        if only and name not in only:
            continue
        report = produce(name, build, category, views, colliders, heights, extra)
        if report:
            totals[name] = report["triangles"]
    print("TT_TOTALS", totals)
    assert not OVER, OVER


if __name__ == "__main__":
    main()
