"""Hand props for the town and the bus: fourteen assets, interaction objects at about 1.3 x real size.

    blender --background --factory-startup --python-exit-code 1 --python make.py -- [Prop_Mop ...]

Blender space: metres, Z up, front faces -Y, pivot on the ground at the centre of the footprint.  Whatever a player
holds is yellow (#F5BD0D).  Red is kept for the fire extinguishers (an alarm object).  LOD0 <= 800, LOD1 <= 300.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

import shapes as S  # noqa: E402
from shapes import V  # noqa: E402

HOLD = "yellow_hold"


def arc(cx, cz, rx, rz, a0, a1, n, y=0.0):
    """Points of an elliptic arc in the XZ plane, degrees."""
    return [V(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), y,
              cz + rz * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def disc(m, radius, depth, centre, colour, seg=10, axis="Y", surface=None, e=0.008):
    """A short cylinder with a chamfered face."""
    d = depth / 2
    prof = [(radius - e, -d), (radius, -d + e), (radius, d - e), (radius - e, d)] if m.lod == 0 and e else \
        [(radius, -d), (radius, d)]
    S.lathe(m, prof, centre, colour, seg, axis=axis, surface=surface)


def suitcase(m):
    """Rolling case with a drawn-up telescopic handle."""
    w, d, h, z0 = 0.54, 0.3, 0.68, 0.085
    cz = z0 + h / 2
    S.rbox(m, (w, d, h), (0, 0, cz), "berry", r=0.11, e=0.05, surface="plastic")
    S.rbox(m, (w + 0.024, 0.04, h + 0.024), (0, 0.0, cz), "charcoal", r=0.12, e=0, k=1)        # zip welt
    for x in (-0.13, 0.0, 0.13):
        S.rbox(m, (0.055, 0.045, 0.46), (x, -d / 2 - 0.002, cz - 0.02), "rose", r=0.025, k=1, e=0)
    for x in (-0.19, 0.19):
        for y in (-0.085, 0.085):
            disc(m, 0.045, 0.045, (x, y, 0.045), "rubber", 8, "X", "rubber", 0)
            if m.lod == 0:
                S.rbox(m, (0.06, 0.06, 0.05), (x, y, z0), "charcoal", r=0.018, k=1, e=0)
    for x in (-0.11, 0.11):                                                                      # handle rods
        S.tube(m, [(x, 0.08, z0 + h - 0.02), (x, 0.08, 1.04)], 0.022, "silver", 6, "metal")
    S.tube(m, [(-0.16, 0.08, 1.05), (-0.11, 0.08, 1.075), (0.11, 0.08, 1.075), (0.16, 0.08, 1.05)], 0.033, HOLD, 8,
           "plastic")
    S.tube(m, [(-0.1, -0.05, z0 + h - 0.01), (-0.075, -0.05, z0 + h + 0.05), (0.075, -0.05, z0 + h + 0.05),
               (0.1, -0.05, z0 + h - 0.01)], 0.024, HOLD, 6, "plastic")
    if m.lod == 0:                                                                               # travel label
        disc(m, 0.075, 0.03, (0.13, -d / 2 - 0.02, cz + 0.22), "paper", 10)
        disc(m, 0.045, 0.03, (0.13, -d / 2 - 0.028, cz + 0.22), "mustard", 8)


def suitcase_old(m):
    """Leather case: straps, brass catches, corner caps, stickers."""
    w, d, h = 0.84, 0.27, 0.56
    cz = h / 2 + 0.025
    S.rbox(m, (w, d, h), (0, 0, cz), "wood", r=0.08, e=0.045, surface="plastic")
    S.rbox(m, (w + 0.016, 0.035, h + 0.016), (0, 0.02, cz), "wood_dark", r=0.085, e=0.008, k=1, surface="plastic")
    for x in (-0.24, 0.24):                                                                      # straps
        S.rbox(m, (0.075, d + 0.035, h + 0.035), (x, 0, cz), "wood_dark", r=0.035, axis="X", k=0 if m.lod else 1, e=0,
               surface="fabric")
        if m.lod == 0:
            S.rbox(m, (0.1, 0.035, 0.075), (x, -d / 2 - 0.028, cz + 0.07), "mustard", r=0.018, k=1, e=0,
                   surface="metal")
    for x in (-1, 1):
        for z in (-1, 1):
            S.rbox(m, (0.11, d + 0.02, 0.11), (x * (w / 2 - 0.047), 0, cz + z * (h / 2 - 0.047)), "crust", r=0.04,
                   k=0 if m.lod else 1, e=0, surface="plastic")
    for x in (-0.14, 0.14):
        S.rbox(m, (0.075, 0.075, 0.05), (x, 0, cz + h / 2 + 0.01), "mustard", r=0.018, axis="Z", k=1, e=0,
               surface="metal")
    S.tube(m, [(-0.14, 0, cz + h / 2 + 0.01), (-0.105, 0, cz + h / 2 + 0.1), (0.105, 0, cz + h / 2 + 0.1),
               (0.14, 0, cz + h / 2 + 0.01)], 0.033, HOLD, 8, "plastic")
    for z in (-0.19, 0.19):
        disc(m, 0.03, 0.05, (0, -d / 2 - 0.005, cz + z), "mustard", 8, "Y", "metal", 0)
    if m.lod == 0:                                                                               # stickers
        disc(m, 0.085, 0.03, (-0.07, -d / 2 - 0.004, cz + 0.08), "dusty_blue", 10)
        disc(m, 0.045, 0.03, (-0.07, -d / 2 - 0.012, cz + 0.08), "paper", 8)
        S.rbox(m, (0.16, 0.03, 0.1), (0.08, -d / 2 - 0.004, cz - 0.1), "salmon", r=0.025, k=1, e=0, rot=S.at(ry=-14))


def backpack(m):
    """A plump hiking pack with a bedroll."""
    sections = [(0.02, 0.34, 0.21), (0.06, 0.42, 0.28), (0.2, 0.47, 0.33), (0.38, 0.44, 0.3), (0.52, 0.37, 0.24),
                (0.585, 0.26, 0.16)]
    if m.lod:
        sections = [sections[0], sections[2], sections[4], sections[5]]
    k = 2 if m.lod == 0 else 1
    S.loft(m, [[V(x, y, z) for x, y in S.outline(w, d, d * 0.42, k)] for z, w, d in sections], "forest", "fabric")
    S.rbox(m, (0.31, 0.12, 0.22), (0, -0.17, 0.2), "mustard", r=0.075, e=0.035, surface="fabric")        # pocket
    S.rbox(m, (0.34, 0.055, 0.055), (0, -0.215, 0.305), "crust", r=0.022, k=1, e=0, surface="fabric")
    S.rbox(m, (0.4, 0.31, 0.11), (0, -0.015, 0.52), "leaf_dark", r=0.05, e=0.03, axis="Z", k=2,
           surface="fabric")                                                                              # lid
    disc(m, 0.095, 0.5, (0, 0.02, 0.655), "terracotta", 10, "X", "fabric", 0.025)                        # bedroll
    for x in (-0.14, 0.14):
        disc(m, 0.105, 0.045, (x, 0.02, 0.655), "wood_dark", 10, "X", "fabric", 0)
        if m.lod == 0:
            S.tube(m, [(x, -0.19, 0.5), (x, -0.205, 0.36), (x, -0.235, 0.27)], 0.022, "wood_dark", 4, "fabric")
            disc(m, 0.033, 0.035, (x, -0.245, 0.27), "silver", 6, "Y", "metal", 0)
        S.tube(m, [(x * 0.9, 0.12, 0.53), (x, 0.215, 0.42), (x, 0.225, 0.2), (x * 1.2, 0.14, 0.07)], 0.032, "charcoal",
               6, "fabric")
    if m.lod == 0:
        for x in (-0.255, 0.255):                                                                # side pockets
            S.rbox(m, (0.09, 0.17, 0.19), (x, 0, 0.16), "leaf_dark", r=0.035, axis="Z", k=1, e=0,
                   surface="fabric")
    S.tube(m, [(-0.07, 0.09, 0.57), (-0.06, 0.12, 0.79), (0.06, 0.12, 0.79), (0.07, 0.09, 0.57)], 0.022, HOLD, 6,
           "fabric")


def toolbox(m):
    """Barn-lid metal toolbox with two catches and a yellow grip."""
    S.rbox(m, (0.68, 0.32, 0.22), (0, 0, 0.14), "terracotta", r=0.035, e=0.02, axis="Y",
           surface="paint_vehicle")
    for x in (-0.25, 0.25):
        S.rbox(m, (0.09, 0.25, 0.04), (x, 0, 0.02), "rubber", r=0.012, k=0, e=0)
    S.rbox(m, (0.71, 0.345, 0.04), (0, 0, 0.255), "charcoal", r=0.016, k=1, e=0.008)                  # seam
    lid = [(0.34, 0.165, 0.27), (0.34, 0.165, 0.3), (0.31, 0.085, 0.39)]
    S.loft(m, [[V(x, y, z) for x, y in S.outline(2 * a, 2 * b, 0.04, 1)] for a, b, z in lid], "terracotta",
           "paint_vehicle")
    for x in (-0.22, 0.22):
        S.rbox(m, (0.085, 0.045, 0.11), (x, -0.17, 0.255), "silver", r=0.02, k=1, e=0.008, surface="metal")
        if m.lod == 0:
            S.rbox(m, (0.055, 0.035, 0.035), (x, -0.195, 0.27), "charcoal", r=0.01, k=0, e=0)
            disc(m, 0.028, 0.08, (x, 0.17, 0.27), "silver", 6, "X", "metal", 0)                      # hinges
    for x in (-0.18, 0.18):
        S.rbox(m, (0.065, 0.085, 0.05), (x, 0, 0.405), "charcoal", r=0.015, axis="Z", k=1, e=0)
    S.tube(m, [(-0.18, 0, 0.4), (-0.15, 0, 0.49), (0.15, 0, 0.49), (0.18, 0, 0.4)], 0.034, HOLD, 8, "plastic")
    if m.lod == 0:
        S.rbox(m, (0.2, 0.03, 0.07), (0, -0.166, 0.13), "paper", r=0.016, k=1, e=0)


def cleaning_cart(m):
    """Janitor's cart: two buckets, a tray of bottles, a rubbish sack and a yellow push bar."""
    S.rbox(m, (0.92, 0.56, 0.07), (0, 0, 0.19), "slate", r=0.06, e=0, axis="Z", k=0 if m.lod else 1)
    for x in (-0.37, 0.37):
        for y in (-0.2, 0.2):
            if m.lod:
                S.rbox(m, (0.055, 0.15, 0.15), (x, y, 0.075), "rubber", r=0, k=0, e=0)
            else:
                disc(m, 0.075, 0.055, (x, y, 0.075), "rubber", 8, "X", "rubber", 0)
            if m.lod == 0:
                S.rbox(m, (0.08, 0.055, 0.075), (x, y, 0.13), "silver", r=0.014, k=0, e=0)
    for x in (-0.4, 0.4):                                                                        # uprights
        for y in (-0.22, 0.22):
            S.tube(m, [(x, y, 0.2), (x, y, 0.9)], 0.024, "silver", 6 if m.lod == 0 else 4, "metal")
    S.rbox(m, (0.88, 0.54, 0.075), (0, 0, 0.9), "dusty_blue", r=0.06, e=0, axis="Z", k=0 if m.lod else 1, surface="plastic")
    S.tube(m, [(0.4, -0.22, 0.88), (0.58, -0.22, 1.08), (0.58, 0.22, 1.08), (0.4, 0.22, 0.88)], 0.032, HOLD, 6,
           "plastic")
    for x, colour in ((-0.18, "mustard"), (0.2, "navy")):                                        # buckets
        S.lathe(m, [(0.13, 0.0), (0.182, 0.29), (0.172, 0.315), (0.135, 0.2)]
                if m.lod == 0 else [(0.13, 0.0), (0.175, 0.3)], (x, 0, 0.225), colour, 9, surface="plastic")
        if m.lod == 0:
            S.tube(m, [(x - 0.18, 0, 0.51), (x - 0.11, -0.12, 0.575), (x + 0.11, -0.12, 0.575), (x + 0.18, 0, 0.51)],
                   0.022, "silver", 4, "metal")
    for x, y, colour in ((-0.2, -0.08, "leaf_light"), (-0.06, 0.1, "icing_pink")):               # spray bottles
        S.lathe(m, [(0.065, 0.0), (0.065, 0.15), (0.028, 0.2), (0.028, 0.23)] if m.lod == 0 else
                [(0.065, 0.0), (0.028, 0.23)], (x, y, 0.935), colour, 7,
                surface="plastic")
        if m.lod == 0:
            S.rbox(m, (0.11, 0.05, 0.05), (x + 0.025, y, 1.185), "charcoal", r=0.014, k=0, e=0)
    if m.lod == 0:
        S.rbox(m, (0.24, 0.3, 0.09), (0.2, 0, 0.975), "butter", r=0.035, e=0, axis="Z", k=0 if m.lod else 1, surface="fabric")
    S.lathe(m, [(0.05, 0.0), (0.16, 0.06), (0.19, 0.3), (0.135, 0.56), (0.17, 0.62)], (-0.6, 0, 0.27), "stone_dark", 8,
            surface="fabric", scale=(0.85, 1.05))                                                # rubbish sack
    S.tube(m, [(-0.44, -0.18, 0.89), (-0.6, -0.18, 0.89), (-0.6, 0.18, 0.89), (-0.44, 0.18, 0.89)], 0.024, "silver",
           4, "metal")


def mop(m):
    """String mop standing on its head."""
    S.tube(m, [(0, 0, 0.26), (0, 0, 1.32)], 0.028, "wood", 8, "wood")
    S.tube(m, [(0, 0, 1.3), (0, 0, 1.6)], 0.038, HOLD, 8, "plastic")
    disc(m, 0.045, 0.045, (0, 0, 1.62), "charcoal", 8, "Z", "plastic", 0.012)
    S.lathe(m, [(0.05, 0.0), (0.085, 0.035), (0.085, 0.08), (0.035, 0.13)], (0, 0, 0.2), "navy", 10,
            surface="plastic")
    n = 14 if m.lod == 0 else 0
    if m.lod:                                                           # far away the strands are one skirt
        S.lathe(m, [(0.25, 0.015), (0.22, 0.07), (0.06, 0.24)], (0, 0, 0), "cream", 12, surface="fabric")
    for i in range(n):
        a = math.tau * i / n
        for ring, (reach, lift, twist) in enumerate(((0.27, 0.0, 0.0),) + (((0.18, 0.008, 0.22),) if m.lod == 0 else ())):
            if ring and i % 2:
                continue
            c, s = math.cos(a), math.sin(a)
            c2, s2 = math.cos(a + 0.25 + twist), math.sin(a + 0.25 + twist)
            path = [(0.055 * c, 0.055 * s, 0.24), (reach * 0.62 * c, reach * 0.62 * s, 0.15 + lift),
                    (reach * c2, reach * s2, 0.028 + lift)]
            if m.lod:
                path = [path[0], path[2]]
            S.tube(m, path, 0.03 if not m.lod else 0.045, "flour" if i % 2 else "cream", 4, "fabric")


def broom(m):
    """Wide yard broom with tufted bristles."""
    S.rbox(m, (0.62, 0.13, 0.09), (0, 0, 0.215), "wood", r=0.035, e=0.016, surface="wood")
    nx, rows = (8, (-0.038, 0.038)) if m.lod == 0 else (4, (0.0,))
    for i in range(nx):
        for y in rows:
            x = -0.27 + 0.54 * i / (nx - 1) if m.lod == 0 else -0.23 + 0.46 * i / (nx - 1)
            wx, wy = (0.062, 0.058) if m.lod == 0 else (0.13, 0.11)
            top = [V(x + a, y + b, 0.185) for a, b in S.outline(wx, wy, 0, 0)]
            low = [V(x * 1.16 + a * 1.12, y * 2.0 + b * 1.15, 0.0 + 0.012 * (i % 2))
                   for a, b in S.outline(wx, wy, 0, 0)]
            S.loft(m, [low, top], "mustard" if (i + (y > 0)) % 2 else "ochre", "fabric", thin=0.055)
    S.lathe(m, [(0.05, 0.0), (0.036, 0.09)], (0, 0, 0.25), "charcoal", 8, surface="plastic")
    S.tube(m, [(0, 0, 0.3), (0, 0.14, 1.33)], 0.028, "wood", 8, "wood")
    S.tube(m, [(0, 0.137, 1.31), (0, 0.177, 1.6)], 0.038, HOLD, 8, "plastic")
    S.ball(m, (0.045, 0.045, 0.035), (0, 0.181, 1.625), "charcoal", 8, 4)


def wrench(m):
    """A big spanner: open jaws one end, a ring the other, yellow grip."""
    t = 0.055
    head = [V(0.25 + 0.125 * math.cos(math.radians(a)), 0.125 * math.sin(math.radians(a)), 0)
            for a in ((32, 62, 92, 122, 150, 210, 238, 268, 298, 328) if m.lod == 0 else (32, 100, 150, 210, 260, 328))]
    poly = [(p.x, p.y) for p in head] + [(0.31, -0.052), (0.235, -0.04), (0.235, 0.04), (0.31, 0.052)]
    S.slab(m, poly, 0.0, t, "metal", 0.012, "metal")
    S.slab(m, [(-0.24, -0.034), (0.15, -0.048), (0.15, 0.048), (-0.24, 0.034)], 0.004, t - 0.008, "metal", 0.01, "metal")
    n = 12 if m.lod == 0 else 7
    rings = []
    for i in range(n):
        a = math.tau * i / n
        section = [(0.052, 0.0), (0.108, 0.0), (0.118, 0.012), (0.118, t - 0.012), (0.108, t), (0.052, t)] \
            if m.lod == 0 else [(0.052, 0.0), (0.118, 0.0), (0.118, t), (0.052, t)]
        rings.append([V(-0.32 + r * math.cos(a), r * math.sin(a), z) for r, z in section])
    S.loft(m, rings, "metal", "metal", closed=True)
    S.rbox(m, (0.27, 0.108, t + 0.028), (-0.055, 0, (t + 0.028) / 2), HOLD, r=0.032, axis="X", k=2, e=0.018,
           surface="plastic")
    if m.lod == 0:
        for x in (-0.13, -0.055, 0.02):
            S.rbox(m, (0.03, 0.114, t + 0.034), (x, 0, (t + 0.028) / 2), "charcoal", r=0.033, axis="X", k=1, e=0)


def extinguisher_rack(m):
    """Floor stand with two extinguishers under a flame sign."""
    S.rbox(m, (0.66, 0.34, 0.06), (0, 0, 0.03), "slate", r=0.07, e=0, axis="Z", k=0 if m.lod else 1)
    for x in (-0.3, 0.3):
        S.tube(m, [(x, 0.11, 0.04), (x, 0.11, 1.18)], 0.028, "slate_dark", 6, "metal")
    for z in (0.27, 0.66):
        S.rbox(m, (0.64, 0.05, 0.08), (0, 0.11, z), "silver", r=0.018, k=0 if m.lod else 1, e=0, surface="metal")
    S.rbox(m, (0.66, 0.07, 0.23), (0, 0.11, 1.17), "paper", r=0.06, e=0, k=1)                   # sign board
    S.lathe(m, [(0.0, -0.095), (0.078, -0.055), (0.086, 0.0), (0.045, 0.058), (0.0, 0.11)], (0, 0.07, 1.165),
            "red_trouble", 8, surface="plastic", scale=(1.0, 0.45))
    if m.lod == 0:
        S.lathe(m, [(0.0, -0.062), (0.045, -0.028), (0.032, 0.018), (0.0, 0.064)], (0.006, 0.033, 1.138), "mustard", 6,
                scale=(1.0, 0.45))
    for x in (-0.16, 0.16):
        y = -0.01
        S.lathe(m, [(0.09, 0.0), (0.108, 0.025), (0.108, 0.5), (0.085, 0.57), (0.035, 0.605)]
                if m.lod == 0 else [(0.108, 0.0), (0.108, 0.52), (0.04, 0.6)], (x, y, 0.06), "red_trouble", 10,
                surface="paint_vehicle")
        S.lathe(m, [(0.112, 0.0), (0.112, 0.15)], (x, y, 0.27), "paper", 10)                       # label
        if m.lod == 0:
            disc(m, 0.038, 0.06, (x, y, 0.685), "silver", 8, "Z", "metal", 0)
        S.rbox(m, (0.085, 0.085, 0.05 if m.lod == 0 else 0.14), (x, y, 0.73 if m.lod == 0 else 0.69), "charcoal",
               r=0.022, k=0 if m.lod else 1, e=0)
        S.tube(m, [(x, y + 0.03, 0.75), (x, y - 0.05, 0.785), (x, y - 0.12, 0.79)], 0.022, HOLD, 6, "plastic")
        if m.lod == 0:
            S.tube(m, [(x, y, 0.71), (x, y - 0.07, 0.73)], 0.022, "charcoal", 4)
        if m.lod == 0:                                                                            # hose
            side = 1 if x > 0 else -1
            S.tube(m, [(x + side * 0.03, y, 0.69), (x + side * 0.12, y - 0.04, 0.66),
                       (x + side * 0.118, y - 0.08, 0.38)], 0.022, "rubber", 4,
                   "rubber")
            S.rbox(m, (0.055, 0.055, 0.09), (x + side * 0.118, y - 0.08, 0.34), "charcoal", r=0.018, axis="Z", k=1, e=0)


def shopping_bag(m):
    """Paper grocery bag: baguettes, leeks, a carton and yellow handles."""
    def ring(w, d, z, pinch):
        a, b = w / 2, d / 2
        return [V(a, b, z), V(-a, b, z), V(-a + pinch, 0, z), V(-a, -b, z), V(a, -b, z), V(a - pinch, 0, z)]

    S.loft(m, [ring(0.4, 0.23, 0.0, 0.0), ring(0.43, 0.25, 0.03, 0.01), ring(0.47, 0.25, 0.43, 0.045),
               ring(0.415, 0.195, 0.43, 0.045), ring(0.4, 0.19, 0.3, 0.03)], "ochre",
           caps=True, groups=[("ochre", "fabric", "toy"), ("wood_dark", "matte", "toy")],
           group_of=lambda s, e: 1 if s >= 3 else 0)
    for y in (-0.122, 0.122):                                                                    # handles
        path = [(-0.11, y, 0.37), (-0.085, y * 1.08, 0.52), (-0.035, y * 1.1, 0.565), (0.035, y * 1.1, 0.565),
                (0.085, y * 1.08, 0.52), (0.11, y, 0.37)]
        S.tube(m, path if m.lod == 0 else [path[0], path[2], path[3], path[5]], 0.022, HOLD, 6, "fabric")
    for x, lean in ((-0.11, -9), (-0.035, 4)):                                                   # baguettes
        base = V(x, 0.03, 0.3)
        direction = V(math.sin(math.radians(lean)), 0, math.cos(math.radians(lean)))
        path = [base + direction * t for t in (0.0, 0.07, 0.34, 0.41, 0.435)]
        radii = [0.04, 0.052, 0.052, 0.036, 0.018]
        if m.lod:
            path, radii = [path[0], path[2], path[4]], [radii[0], radii[2], radii[4]]
        S.tube(m, path, 0.05, "bread", 8, "matte", radii=radii)
        if m.lod == 0:
            for t in (0.22, 0.3, 0.38):
                p = base + direction * t + V(0, -0.047, 0)
                S.rbox(m, (0.075, 0.03, 0.03), p, "crust", r=0.01, k=0, e=0, rot=S.at(ry=-32))
    S.rbox(m, (0.11, 0.1, 0.24), (0.1, 0.02, 0.43), "paper", r=0.012, axis="Z", k=0 if m.lod else 1, e=0)   # carton
    S.rbox(m, (0.115, 0.105, 0.08), (0.1, 0.02, 0.45), "navy", r=0.013, axis="Z", k=0 if m.lod else 1, e=0)
    S.loft(m, [[V(0.1 + x, 0.02 + y, z) for x, y in S.outline(w, d, 0, 0)]
               for w, d, z in ((0.11, 0.1, 0.55), (0.11, 0.032, 0.62))], "paper")
    for x, y, z, r in ((0.04, -0.045, 0.45, 0.062), (0.15, -0.04, 0.41, 0.055)):
        S.ball(m, (r, r, r * 0.92), (x, y, z), "terracotta" if x < 0.1 else "leaf_light", 8, 5)
    for x, y, lean, colour in ((0.02, 0.06, -16, "leaf"), (0.055, 0.07, 3, "leaf_dark"), (0.0, 0.055, 14, "leaf_light"))[:3 if m.lod == 0 else 2]:
        base = V(x, y, 0.33)
        direction = V(math.sin(math.radians(lean)), 0.05, math.cos(math.radians(lean)))
        S.tube(m, [base + direction * t for t in (0.0, 0.2, 0.3)], 0.03, colour, 4, "vegetation",
               radii=[0.022, 0.03, 0.045])


def umbrella(m):
    """An open umbrella left lying on its rim and its crooked handle."""
    tilt = S.at(rx=50, rz=-105)
    ribs = 8
    n = ribs * 2 if m.lod == 0 else ribs
    levels = [(0.0, 0.0), (0.23, -0.045), (0.42, -0.125), (0.55, -0.235)]
    if m.lod:
        levels = [levels[0], levels[2], levels[3]]

    def ring(r, z, drop=0.0):
        out = []
        for i in range(n):
            a = math.tau * i / n
            mid = m.lod == 0 and i % 2
            rr = r * (0.955 if mid else 1.0)
            out.append(V(rr * math.cos(a), rr * math.sin(a), z + (0.022 if mid else 0.0) * (r / 0.55) ** 2 - drop))
        return out

    outer = [ring(r, z) for r, z in levels]
    inner = [ring(r, z, 0.034) for r, z in reversed(levels)]
    rings = outer + inner
    per = 2 if m.lod == 0 else 1
    last = len(levels) - 1
    S.loft(m, rings, "berry", caps=False, xform=tilt,
           groups=[("berry", "fabric", "toy"), ("cream", "fabric", "toy"), ("plum", "fabric", "toy")],
           group_of=lambda s, e: 2 if s >= last else (e // per) % 2, thin=0.034)
    if m.lod == 0:
        for i in range(ribs):                                                                   # rib tips
            a = math.tau * i / ribs
            S.tube(m, [(0.52 * math.cos(a), 0.52 * math.sin(a), -0.232), (0.595 * math.cos(a), 0.595 * math.sin(a),
                       -0.275)], 0.022, "silver", 4, "metal", xform=tilt)
    S.tube(m, [(0, 0, 0.08), (0, 0, -0.02)], 0.026, "silver", 6, "metal", xform=tilt)
    S.tube(m, [(0, 0, -0.02), (0, 0, -0.72)], 0.024, "silver", 6, "metal", xform=tilt)
    S.tube(m, [(0, 0, -0.7), (0, 0, -0.86), (0, 0.028, -0.925), (0, 0.085, -0.945), (0, 0.14, -0.92),
               (0, 0.158, -0.86)], 0.036, HOLD, 8, "plastic", xform=tilt)
    if m.lod == 0:                                                                              # runner
        S.lathe(m, [(0.045, -0.36), (0.045, -0.29)], (0, 0, 0), "charcoal", 8, xform=tilt)
        for i in range(0, ribs, 2):
            a = math.tau * i / ribs
            S.tube(m, [(0.03 * math.cos(a), 0.03 * math.sin(a), -0.33), (0.33 * math.cos(a), 0.33 * math.sin(a),
                       -0.11)], 0.022, "silver", 4, "metal", xform=tilt)


def radio(m):
    """Chunky portable radio with a telescopic aerial."""
    S.rbox(m, (0.58, 0.2, 0.34), (0, 0, 0.2), "salmon", r=0.075, e=0.032, surface="plastic")
    for x in (-0.19, 0.19):
        S.rbox(m, (0.1, 0.15, 0.045), (x, 0, 0.022), "charcoal", r=0.016, k=0, e=0)
    S.rbox(m, (0.53, 0.035, 0.29), (0, -0.098, 0.2), "cream", r=0.055, e=0, k=0 if m.lod else 1)          # face
    S.lathe(m, [(0.118, 0.0), (0.108, -0.034), (0.09, -0.018)], (-0.115, -0.115, 0.2), "silver", 12, axis="Y",
            surface="metal")
    disc(m, 0.092, 0.03, (-0.115, -0.108, 0.2), "charcoal", 12, "Y", None, 0)
    for z, half in ((-0.045, 0.062), (0.0, 0.082), (0.045, 0.062)):
        if m.lod == 0:
            S.rbox(m, (2 * half, 0.035, 0.03), (-0.115, -0.128, 0.2 + z), "silver", r=0.008, k=0, e=0)
    S.rbox(m, (0.18, 0.035, 0.085), (0.135, -0.116, 0.265), "butter", r=0.025, k=0 if m.lod else 1, e=0)   # dial window
    if m.lod == 0:
        S.rbox(m, (0.03, 0.035, 0.065), (0.165, -0.13, 0.265), "brick", r=0.008, k=0, e=0)
    for x in (0.09, 0.19):                                                                      # knobs to turn
        disc(m, 0.038, 0.055, (x, -0.128, 0.135), HOLD, 9, "Y", "plastic", 0.01)
        if m.lod == 0:
            S.rbox(m, (0.03, 0.03, 0.04), (x, -0.155, 0.152), "charcoal", r=0.008, k=0, e=0)
    for x in (-0.21, 0.21):
        disc(m, 0.038, 0.06, (x, 0.0, 0.385), "charcoal", 8, "X", "plastic", 0)
    S.tube(m, [(-0.21, 0, 0.37), (-0.18, 0, 0.47), (0.18, 0, 0.47), (0.21, 0, 0.37)], 0.03, HOLD, 8, "plastic")
    S.tube(m, [(0.22, 0.07, 0.35), (0.28, 0.07, 0.55)], 0.026, "silver", 6, "metal")
    S.tube(m, [(0.28, 0.07, 0.55), (0.34, 0.07, 0.75)], 0.02, "silver", 6, "metal")
    if m.lod == 0:
        S.ball(m, (0.038, 0.038, 0.038), (0.343, 0.07, 0.76), "charcoal", 8, 4)


def crate_of_apples(m):
    """Slatted wooden crate, heaped."""
    w, d = 0.68, 0.48
    S.rbox(m, (w - 0.03, d - 0.03, 0.04), (0, 0, 0.035), "wood_dark", r=0.015, axis="Z", k=0, e=0)
    for x in (-1, 1):
        for y in (-1, 1):
            S.rbox(m, (0.055, 0.055, 0.31), (x * (w / 2 - 0.012), y * (d / 2 - 0.012), 0.155), "wood_dark", r=0.014,
                   axis="Z", k=0, e=0)
    for z in (0.075, 0.215) if m.lod == 0 else (0.14,):
        tall = 0.09 if m.lod == 0 else 0.22
        for y in (-1, 1):
            S.rbox(m, (w, 0.034, tall), (0, y * d / 2, z), "wood", r=0.012, k=0, e=0)
        for x in (-1, 1):
            S.rbox(m, (0.034, d, tall), (x * w / 2, 0, z), "wood", r=0.012, k=0, e=0)
    for x in (-1, 1):                                                                           # grips
        path = [(x * (w / 2 + 0.01), -0.11, 0.25), (x * (w / 2 + 0.055), -0.08, 0.25),
                (x * (w / 2 + 0.055), 0.08, 0.25), (x * (w / 2 + 0.01), 0.11, 0.25)]
        S.tube(m, path if m.lod == 0 else [path[0], path[1], path[3]], 0.024, HOLD, 4, "plastic")
    S.rbox(m, (w - 0.07, d - 0.07, 0.19 if m.lod == 0 else 0.23), (0, 0, 0.15 if m.lod == 0 else 0.17), "brick_dark", r=0.05, k=0, e=0)             # fruit below
    spots = [(-0.23, -0.13, 0), (-0.075, -0.14, 1), (0.085, -0.125, 0), (0.235, -0.135, 2), (-0.235, 0.015, 1),
             (-0.08, 0.005, 2), (0.08, 0.02, 1), (0.23, 0.01, 0), (-0.2, 0.135, 2), (-0.045, 0.14, 0),
             (0.11, 0.14, 2), (0.24, 0.135, 1), (-0.11, -0.055, 3), (0.06, 0.07, 3)]
    colours = ("terracotta", "leaf_light", "rose", "mustard")
    for i, (x, y, c) in enumerate(spots):
        high = 0.08 if c == 3 else 0.012 * (i % 3)
        big = 1.0 if m.lod == 0 else 1.3
        S.ball(m, (0.074 * big, 0.074 * big, 0.068 * big), (x, y, 0.285 + high), colours[c if c < 3 else 0],
               6 if m.lod == 0 else 5, 4 if m.lod == 0 else 2) if m.lod == 0 or i % 2 == 0 else None
        if m.lod == 0 and i in (1, 5, 8, 12):
            S.tube(m, [(x, y, 0.33 + high), (x + 0.018, y, 0.385 + high)], 0.031, "wood_dark", 3, "wood")


def folding_seat(m):
    """A folding stool-chair: crossed legs, slatted seat, a yellow rail to carry it by."""
    for x in (-0.27, 0.27):
        S.tube(m, [(x, -0.27, 0.02), (x, 0.2, 0.55), (x, 0.3, 1.0)], 0.028, "slate", 6, "metal")   # back leg
        inner = x * 0.83
        S.tube(m, [(inner, 0.29, 0.02), (inner, -0.2, 0.555)], 0.028, "slate", 6, "metal")        # front leg
        disc(m, 0.045, 0.1, (x * 0.93, 0.03, 0.305), "silver", 8, "X", "metal", 0.008 if m.lod == 0 else 0)
        for y in (-0.27, 0.29):
            if m.lod == 0:
                S.rbox(m, (0.08, 0.09, 0.045), (x if y < 0 else inner, y, 0.022), "rubber", r=0.018, axis="Z", k=1, e=0)
    for y, z in ((-0.225, 0.04), (0.245, 0.05)):
        S.tube(m, [(-0.26, y, z), (0.26, y, z)], 0.024, "slate", 4, "metal")
    for y in (-0.17, -0.04, 0.09):
        S.rbox(m, (0.54, 0.11, 0.045), (0, y, 0.575), "wood", r=0.018, axis="X", k=1, e=0.008, surface="wood")
    for z, y in ((0.76, 0.247), (0.875, 0.272)):
        S.rbox(m, (0.54, 0.038, 0.09), (0, y - 0.018, z), "wood", r=0.016, axis="X", k=1, e=0.006, surface="wood",
               rot=S.at(rx=-12))
    S.tube(m, [(-0.27, 0.29, 0.97), (-0.22, 0.31, 1.045), (0.22, 0.31, 1.045), (0.27, 0.29, 0.97)], 0.034, HOLD, 8,
           "plastic")


ASSETS = {f"Prop_{n}": (f, None) for n, f in (
    ("Suitcase", suitcase), ("SuitcaseOld", suitcase_old), ("Backpack", backpack), ("Toolbox", toolbox),
    ("CleaningCart", cleaning_cart), ("Mop", mop), ("Broom", broom), ("Wrench", wrench),
    ("ExtinguisherRack", extinguisher_rack), ("ShoppingBag", shopping_bag), ("Umbrella", umbrella), ("Radio", radio),
    ("CrateOfApples", crate_of_apples), ("FoldingSeat", folding_seat))}


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    over = []
    for name, (design, colliders) in ASSETS.items():
        if not wanted or name in wanted:
            over += S.make(name, design, "prop", colliders, (0, 1), (0.06, 0.02, 0.012))
    assert not over, over


if __name__ == "__main__":
    main()
