"""Storefront props of the town kit: real 3-D food and goods, street furniture, a hanging sign and a lantern.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python props.py -- [Town_CafeSet ...] [--no-renders]

Blender space: metres, Z up, front faces -Y.  Free-standing props have their pivot on the ground at the centre of the
footprint.  The two wall props (Town_ShopSign, Town_WallLantern) have their pivot on the wall plane under the mount:
y = 0 is the wall, the prop reaches towards -Y, z = 0 is its lowest point.
PLACEMENTS says where each prop belongs, relative to a building pivot; review.py renders exactly these.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import kit as k  # noqa: E402
import arch as a  # noqa: E402
from mathutils import Vector  # noqa: E402

# building pivot -> (prop, x, y, z), Blender space.  Unity: position (-x, z, -y) in the building's frame, no rotation.
PLACEMENTS = {
    "BM_ShopHouse": [("Town_BreadShelf", -3.15, -3.36, 0.0), ("Town_PastryStand", 2.45, -3.55, 0.0)],
    "Town_Grocery": [("Town_FruitStand", -0.95, -3.42, 0.0)],          # (the hanging sign is a cup: the cafe only)
    "Town_Cafe": [("Town_CakeDisplay", -1.275, -2.57, 0.72), ("Town_CafeSet", -1.55, -5.05, 0.0),
                  ("Town_CafeSet", 1.6, -5.05, 0.0), ("Town_ShopSign", 2.55, -2.9, 3.62)],
    "Town_HouseWide": [("Town_WallLantern", -3.9, -2.9, 1.75), ("Town_WallLantern", 3.9, -2.9, 1.75)],
}


def side(x, y, z=0.0):
    """A face in the y-z plane looking towards +x (or use mirror)."""
    return a.Face((x, y, z), (0, 1, 0), (1, 0, 0))


FRONT = a.Face((0, 0, 0), (1, 0, 0), (0, -1, 0))


def plank(m, x0, x1, y0, y1, z0, z1, colour, c=0.012):
    if m.lod:
        a.box(m, x0, x1, y0, y1, z0, z1, colour, hide="b")
        return
    f = a.Face((0, y0, 0), (1, 0, 0), (0, -1, 0))
    a.extrude(m, f, a.rect_pts(x0, x1, z0, z1), y0 - y1, 0.0, colour, c=c, back=True)


def round_item(m, at, radii, colour, surface=None, sat=True):
    """Fruit and buns: a smooth ball near, a diamond far."""
    if m.lod:
        a.octa(m, at, radii, colour, surface=surface)
    else:
        a.ico(m, at, radii, colour, surface=surface, sat=sat)


def spindle(m, p0, p1, r, colour, segments=6, fat=1.0):
    """A loaf or baguette: a tapered bar with rounded ends from p0 to p1."""
    p0, p1 = Vector(p0), Vector(p1)
    shares = (0.0, 0.16, 0.84, 1.0) if m.lod == 0 else (0.0, 0.5, 1.0)
    radii = (0.35, 1.0 * fat, 1.0 * fat, 0.35) if m.lod == 0 else (0.4, fat, 0.4)
    a.tube(m, [p0.lerp(p1, t) for t in shares], r, colour, segments=segments, caps=True, radii=[r * s for s in radii])


def cuts(m, centre, length, z, count, colour, tilt=0.0):
    """Baker's slashes lying on top of a loaf."""
    if m.lod:
        return
    cx, cy = centre
    for i in range(count):
        x = cx + (i - (count - 1) / 2) * length / count
        a.add(m, [(x - 0.028, cy - 0.055, z), (x + 0.005, cy - 0.055, z), (x + 0.045, cy + 0.045, z + tilt),
                  (x + 0.012, cy + 0.045, z + tilt)], [(0, 1, 2, 3)], colour)


# ---------------------------------------------------------------- bread shelf
def bread_shelf(m):
    w = 0.6
    for x in (-w, w):                                                   # raked side frames
        prof = [(-0.27, 0.0), (0.24, 0.0), (0.24, 1.22), (0.08, 1.22), (-0.27, 0.6)]
        a.extrude_x(m, prof, x - 0.035, x + 0.035, "wood_dark")
    tiers = ((0.3, -0.27, 0.2), (0.66, -0.2, 0.21), (0.99, -0.06, 0.22))
    for z, y0, y1 in tiers:
        plank(m, -w, w, y0, y1, z - 0.045, z, "wood")
        if m.lod == 0:
            plank(m, -w, w, y0 - 0.02, y0 + 0.02, z, z + 0.06, "wood")
    if m.lod == 0:
        plank(m, -w, w, 0.2, 0.235, 0.3, 1.2, "wood", c=0)
    # round boules on the bottom shelf
    for i, x in enumerate((-0.4, -0.13, 0.14, 0.41)):
        round_item(m, (x, -0.07 + 0.03 * (i % 2), 0.385), (0.125, 0.125, 0.1), "crust" if i % 2 else "bread")
        cuts(m, (x, -0.07 + 0.03 * (i % 2)), 0.12, 0.486, 1, "dough")
    # long loaves on the middle shelf, ends to the street
    for i, x in enumerate((-0.42, -0.21, 0.0, 0.21, 0.42) if m.lod == 0 else (-0.36, 0.0, 0.36)):
        spindle(m, (x, -0.17, 0.74), (x, 0.17, 0.75), 0.085, "bread" if i % 2 == 0 else "crust")
        if m.lod == 0:
            for y in (-0.07, 0.04):
                a.add(m, [(x - 0.055, y - 0.015, 0.828), (x + 0.04, y + 0.025, 0.828), (x + 0.04, y + 0.06, 0.828),
                          (x - 0.055, y + 0.02, 0.828)], [(0, 1, 2, 3)], "dough")
    # baguettes standing in a basket on top
    a.lathe(m, (-0.24, 0.06, 0.99), [(0.13, 0), (0.17, 0.19), (0.185, 0.22)], "mustard", segments=8, top=False,
            surface="wood")
    for i, (dx, dy, lx, ly) in enumerate(((-0.06, -0.02, -0.14, -0.06), (0.06, -0.03, 0.12, -0.05), (0.0, 0.05, 0.02, 0.03),
                                          (-0.04, 0.02, -0.04, -0.03), (0.07, 0.04, 0.17, 0.05))[:5 if m.lod == 0 else 2]):
        base = Vector((-0.24 + dx, 0.06 + dy, 1.08))
        spindle(m, base, base + Vector((lx, ly, 0.46 - 0.04 * (i % 3))), 0.042, "crust" if i % 2 else "bread", segments=5)
    for i, x in enumerate((0.14, 0.37)):
        round_item(m, (x, 0.07, 1.075), (0.11, 0.11, 0.085), "crust" if i else "dough")
    # a price card with a raised loaf
    a.slab(m, FRONT, -0.22, 0.22, 0.1, 0.27, 0.27, 0.3, "cream", c=0.012)
    a.extrude(m, FRONT, [(-0.14, 0.14), (0.14, 0.14), (0.12, 0.21), (0.05, 0.235), (-0.05, 0.235), (-0.12, 0.21)], 0.3,
              0.33, "crust")


# ---------------------------------------------------------------- pastry stand
def croissant(m, at, size, yaw, colour="bread"):
    c = Vector(at)
    u = Vector((math.cos(yaw), math.sin(yaw), 0))
    v = Vector((-u.y, u.x, 0))
    shape = ((-1.0, 0.45), (-0.55, -0.05), (0.0, -0.25), (0.55, -0.05), (1.0, 0.45))
    radii = (0.12, 0.34, 0.46, 0.34, 0.12)
    if m.lod:
        shape, radii = (shape[0], shape[2], shape[4]), (0.15, 0.46, 0.15)
    pts = [c + u * (x * size) + v * (y * size) for x, y in shape]
    a.tube(m, pts, size * 0.46, colour, segments=4, caps=True, radii=[size * r for r in radii])


def cupcake(m, at, icing, case="cream", topping="berry"):
    a.lathe(m, at, [(0.045, 0), (0.065, 0.075)], case, segments=6, top=False)
    if m.lod:
        a.lathe(m, at, [(0.075, 0.075), (0.01, 0.15)], icing, segments=6, top=False)
        return
    a.lathe(m, at, [(0.078, 0.075), (0.052, 0.12), (0.01, 0.15)], icing, segments=6, top=False)
    if m.lod == 0:
        a.octa(m, (at[0], at[1], at[2] + 0.158), (0.02, 0.02, 0.02), topping)


def plate(m, z, r, colour="paper"):
    a.lathe(m, (0, 0, z), [(r * 0.86, -0.025), (r, 0.0), (r, 0.022)], colour, segments=10, bottom=m.lod == 0,
            surface="plastic")


def pastry_stand(m):
    # a small draped table
    a.lathe(m, (0, 0, 0), [(0.43, 0.0), (0.36, 0.45), (0.4, 0.7), (0.4, 0.74)], "rose", segments=10, surface="fabric")
    if m.lod == 0:
        a.lathe(m, (0, 0, 0), [(0.43, 0.7), (0.43, 0.76)], "flour", segments=10, surface="fabric")
    a.tube(m, [(0, 0, 0.74), (0, 0, 1.52)], 0.025, "mustard", segments=5, surface="metal")
    round_item(m, (0, 0, 1.54), (0.04, 0.04, 0.05), "mustard", surface="metal")
    plate(m, 0.83, 0.38)
    plate(m, 1.11, 0.28)
    plate(m, 1.36, 0.18)
    for i in range(5):                                                   # croissants round the lowest plate
        ang = math.tau * i / 5 + 0.3
        croissant(m, (0.255 * math.cos(ang), 0.255 * math.sin(ang), 0.9), 0.11, ang + math.pi / 2,
                  "bread" if i % 2 else "crust")
    for i, icing in enumerate(("icing_pink", "mint", "butter", "chocolate")):
        ang = math.tau * i / 4 - 0.6
        cupcake(m, (0.19 * math.cos(ang), 0.19 * math.sin(ang), 1.132), icing, case="petrol" if i % 2 else "cream")
    for i in range(3):                                                   # iced buns on top
        ang = math.tau * i / 3 - math.pi / 2
        x, y = 0.1 * math.cos(ang), 0.1 * math.sin(ang)
        round_item(m, (x, y, 1.41), (0.068, 0.068, 0.045), "bread")
        if m.lod == 0:
            a.lathe(m, (x, y, 1.435), [(0.05, 0), (0.025, 0.022)], ("icing_pink", "chocolate", "flour")[i], segments=6)


# ---------------------------------------------------------------- cake display
def tier(m, at, r, h, sponge, icing, drip=True):
    x, y, z = at
    a.lathe(m, (x, y, z), [(r, 0), (r, h)], sponge, segments=10, top=False)
    a.lathe(m, (x, y, z), [(r + 0.014, h - 0.035), (r + 0.014, h), (r - 0.012, h + 0.022)], icing, segments=10)
    if drip and m.lod == 0:
        for i in range(5):
            ang = math.tau * (i + 0.5) / 5 - math.pi / 2
            px, py = x + (r + 0.012) * math.cos(ang), y + (r + 0.012) * math.sin(ang)
            t = Vector((-math.sin(ang), math.cos(ang), 0)) * 0.028
            drop = 0.05 + 0.025 * (i % 2)
            a.add(m, [Vector((px, py, z + h - 0.03)) - t, Vector((px, py, z + h - 0.03 - drop)), Vector((px, py, z + h - 0.03)) + t],
                  [(0, 1, 2)], icing)


def cake_display(m):
    w = 0.98
    # a panelled counter
    plank(m, -w, w, -0.24, 0.24, 0.0, 0.07, "wood_dark")
    plank(m, -w + 0.04, w - 0.04, -0.21, 0.21, 0.07, 0.34, "cream", c=0)
    plank(m, -w, w, -0.25, 0.25, 0.34, 0.4, "wood")
    for x in (-0.66, 0.0, 0.66) if m.lod == 0 else ():
        a.slab(m, FRONT, x - 0.25, x + 0.25, 0.11, 0.3, 0.21, 0.24, "petrol", c=0.012)
    top = 0.4
    # three-tier celebration cake
    a.lathe(m, (-0.52, 0, top), [(0.13, 0), (0.05, 0.08), (0.33, 0.1), (0.33, 0.12)], "silver", segments=10,
            surface="metal")
    tier(m, (-0.52, 0, top + 0.12), 0.27, 0.17, "flour", "icing_pink")
    tier(m, (-0.52, 0, top + 0.31), 0.19, 0.15, "flour", "icing_pink")
    tier(m, (-0.52, 0, top + 0.48), 0.11, 0.12, "flour", "icing_pink", drip=False)
    round_item(m, (-0.52, 0, top + 0.67), (0.045, 0.045, 0.045), "berry")
    # a chocolate gateau under a glass dome
    a.lathe(m, (0.1, 0, top), [(0.25, 0), (0.25, 0.03)], "wood_dark", segments=10)
    tier(m, (0.1, 0, top + 0.03), 0.18, 0.14, "chocolate", "chocolate", drip=False)
    for i in range(6 if m.lod == 0 else 0):
        ang = math.tau * i / 6
        a.octa(m, (0.1 + 0.11 * math.cos(ang), 0.11 * math.sin(ang), top + 0.215), (0.032, 0.032, 0.032), "berry")
    a.lathe(m, (0.1, 0, top), [(0.235, 0.03), (0.235, 0.2), (0.17, 0.3), (0.06, 0.35)], "glass", segments=10, kind="glass")
    if m.lod == 0:
        round_item(m, (0.1, 0, top + 0.38), (0.035, 0.035, 0.035), "mustard", surface="metal")
    # a berry tart and a row of cupcakes
    a.lathe(m, (0.56, -0.02, top), [(0.17, 0), (0.2, 0.08)], "crust", segments=10, top=False)
    a.lathe(m, (0.56, -0.02, top), [(0.19, 0.065), (0.02, 0.08)], "butter", segments=10, top=False)
    for i in range(5 if m.lod == 0 else 3):
        ang = math.tau * i / 5
        a.octa(m, (0.56 + 0.095 * math.cos(ang), -0.02 + 0.095 * math.sin(ang), top + 0.1), (0.046, 0.046, 0.04),
               "berry" if i % 2 else "plum")
    for i, icing in enumerate(("mint", "icing_pink") if m.lod == 0 else ("mint",)):
        cupcake(m, (0.84, -0.1 + i * 0.2, top), icing)


# ---------------------------------------------------------------- fruit and vegetable stand
def fruit_stand(m):
    w = 1.1
    for x in (-w + 0.08, w - 0.08):                                      # trestles
        for y, z in ((-0.33, 0.5), (0.27, 0.78)):
            plank(m, x - 0.035, x + 0.035, y - 0.035, y + 0.035, 0.0, z, "wood_dark", c=0)
    fill = (("terracotta", "rose"), ("butter", "leaf_light"), ("berry", "forest"))
    for i in range(3):
        x0, x1 = -w + i * (2 * w / 3) + 0.015, -w + (i + 1) * (2 * w / 3) - 0.015
        # a raked crate: floor, front, back and sides
        prof = [(-0.4, 0.5), (0.32, 0.78), (0.32, 0.83), (-0.4, 0.55)]
        a.extrude_x(m, a.ccw(prof), x0, x1, "wood", caps=False)
        a.extrude_x(m, a.ccw([(-0.43, 0.5), (-0.39, 0.5), (-0.39, 0.68), (-0.43, 0.68)]), x0, x1, "wood")
        a.extrude_x(m, a.ccw([(0.3, 0.78), (0.35, 0.78), (0.35, 1.0), (0.3, 1.0)]), x0, x1, "wood", caps=m.lod == 0)
        for x in (x0, x1 - 0.03) if m.lod == 0 else ():
            a.extrude_x(m, a.ccw([(-0.4, 0.55), (0.3, 0.83), (0.3, 0.98), (-0.4, 0.68)]), x, x + 0.03, "wood",
                        caps=True)
        # three staggered rows of whole fruit, standing clear of the crate floor so each reads as a ball
        cx = (x0 + x1) / 2
        spots = ((-0.205, -0.25), (0.0, -0.27), (0.205, -0.25), (-0.105, -0.03), (0.115, -0.04), (-0.11, 0.17),
                 (0.11, 0.16))
        for n, (dx, y) in enumerate(spots if m.lod == 0 else spots[::3]):
            at = (cx + dx, y, 0.55 + (y + 0.4) * 0.39 + 0.1)
            colour = fill[i][1] if n == (i + 1) % 5 else fill[i][0]
            tall = 1.25 if fill[i][0] == "butter" else 1.0
            if m.lod:
                a.octa(m, at, (0.15, 0.15, 0.13), colour, surface="plastic")
            else:
                a.ico(m, at, (0.112, 0.112, 0.105 * tall), colour, surface="plastic", yaw=0.6 * n)
                if i == 0:
                    a.paint(m, a.Face((at[0], at[1], at[2] + 0.108), (1, 0, 0), (0, -1, 0)), (0.0, -0.01), (0.008, 0.012), 0.03,
                            0.0, "leaf_dark")
        # price card
        a.slab(m, FRONT, cx - 0.12, cx + 0.12, 0.52, 0.66, 0.43, 0.46, "paper", c=0)
        if m.lod == 0 and i == 1:
            a.paint(m, FRONT, (cx - 0.07, 0.59), (cx + 0.07, 0.59), 0.035, 0.464, "ink")
    # a sack of potatoes and a crate of cabbages underneath
    a.lathe(m, (-0.68, -0.02, 0.0), [(0.2, 0), (0.24, 0.2), (0.15, 0.36), (0.2, 0.42)], "dough", segments=8, top=False,
            surface="fabric")
    plank(m, 0.34, 0.94, -0.26, 0.18, 0.0, 0.12, "wood_dark")
    for x in (0.64,):
        round_item(m, (x, -0.04, 0.24), (0.16, 0.16, 0.13), "leaf" if x < 0.6 else "leaf_light", surface="vegetation")


# ---------------------------------------------------------------- café table, chairs, parasol
def chair(m, x, facing):
    """facing +1: the sitter looks towards +x (the back rest is on the -x side)."""
    bx = x - facing * 0.19
    a.lathe(m, (x, 0, 0), [(0.21, 0.43), (0.23, 0.47)], "petrol", segments=10, bottom=True, surface="metal")
    for dx, dy in ((-1, -1), (1, -1), (-1, 1), (1, 1)) if m.lod == 0 else ((-1, -1), (1, 1)):
        a.tube(m, [(x + dx * 0.19, dy * 0.17, 0.004), (x + dx * 0.13, dy * 0.12, 0.44)], 0.018, "slate_dark", segments=4)
    hoop = [(bx, -0.17, 0.46), (bx - facing * 0.03, -0.19, 0.78), (bx - facing * 0.05, -0.1, 0.92),
            (bx - facing * 0.05, 0.1, 0.92), (bx - facing * 0.03, 0.19, 0.78), (bx, 0.17, 0.46)]
    a.tube(m, hoop, 0.022, "petrol", segments=5, surface="metal")
    a.tube(m, [(bx - facing * 0.035, -0.19, 0.74), (bx - facing * 0.035, 0.19, 0.74)], 0.022, "petrol", segments=4,
           surface="metal")
    if m.lod == 0:
        a.tube(m, [(bx - facing * 0.02, 0, 0.47), (bx - facing * 0.05, 0, 0.92)], 0.018, "petrol", segments=4)


def cafe_set(m):
    a.lathe(m, (0, 0, 0), [(0.24, 0.0), (0.06, 0.07)], "slate_dark", segments=10)
    a.tube(m, [(0, 0, 0.05), (0, 0, 0.72)], 0.035, "slate_dark", segments=6)
    a.lathe(m, (0, 0, 0), [(0.4, 0.71), (0.42, 0.75)], "flour", segments=14, bottom=True, surface="plastic")
    chair(m, -0.66, 1)
    chair(m, 0.66, -1)
    for x, y, c in ((-0.19, -0.07, "icing_pink"), (0.18, 0.1, "mint")) if m.lod == 0 else ():
        a.lathe(m, (x, y, 0.75), [(0.085, 0), (0.095, 0.012)], "paper", segments=8)
        a.lathe(m, (x, y, 0.762), [(0.035, 0), (0.055, 0.085)], c, segments=8, top=False)
        a.lathe(m, (x, y, 0.82), [(0.045, 0)], "chocolate", segments=8)
        if m.lod == 0:
            a.tube(m, [(x + 0.05, y, 0.83), (x + 0.09, y, 0.81), (x + 0.045, y, 0.785)], 0.015, c, segments=4)
    a.lathe(m, (0.02, -0.21, 0.75), [(0.09, 0), (0.1, 0.012)], "paper", segments=8)
    round_item(m, (0.02, -0.21, 0.8), (0.07, 0.06, 0.05), "bread")
    # parasol: striped panels, inside and out, with a scalloped edge
    a.tube(m, [(0, 0, 0.75), (0, 0, 2.5)], 0.024, "silver", segments=5)
    n, r, z_edge, z_top = 8, 0.98, 2.14, 2.5
    for i in range(n):
        a0, a1 = math.tau * (i + 0.5) / n, math.tau * (i + 1.5) / n
        am = (a0 + a1) / 2
        p0 = Vector((r * math.cos(a0), r * math.sin(a0), z_edge))
        p1 = Vector((r * math.cos(a1), r * math.sin(a1), z_edge))
        q0 = Vector((p0.x * 0.58, p0.y * 0.58, z_top - 0.09))
        q1 = Vector((p1.x * 0.58, p1.y * 0.58, z_top - 0.09))
        apex = Vector((0, 0, z_top))
        colour = "salmon" if i % 2 else "flour"
        drop = Vector((r * 1.02 * math.cos(am), r * 1.02 * math.sin(am), z_edge - 0.16))
        a.add(m, [p0, p1, q1, q0, apex], [(0, 1, 2, 3), (3, 2, 4)], colour, surface="fabric")
        low = Vector((0, 0, -0.035))
        if m.lod == 0:                                                   # the underside, seen from the chairs
            a.add(m, [p0 + low, p1 + low, q1 + low, q0 + low, apex + low], [(3, 2, 1, 0), (4, 2, 3)], colour,
                  surface="fabric")
        a.add(m, [p0, drop, p1], [(0, 1, 2)], colour, surface="fabric")
        if m.lod == 0:
            a.add(m, [p0, drop, p1], [(2, 1, 0)], colour, surface="fabric")
            a.tube(m, [apex + Vector((0, 0, -0.04)), q0 + Vector((0, 0, -0.04))], 0.015, "silver", segments=3)
    round_item(m, (0, 0, z_top + 0.05), (0.045, 0.045, 0.07), "petrol")


# ---------------------------------------------------------------- hanging sign
def shop_sign(m):
    """A big cup and saucer on a round board under a wrought bracket (the café's sign)."""
    zc, yc = 0.4, -0.52                                                  # board centre; z = 0 is its lowest point
    a.slab(m, FRONT, -0.06, 0.06, 0.62, 1.1, 0.0, 0.035, "slate_dark", c=0.012)
    a.tube(m, [(0, 0, 0.99), (0, -0.94, 0.99), (0, -0.99, 1.04)], 0.028, "slate_dark", segments=6, caps=True,
           surface="metal")
    a.tube(m, [(0, -0.02, 0.66), (0, -0.2, 0.72), (0, -0.42, 0.92), (0, -0.55, 0.97)], 0.018, "slate_dark", segments=5,
           surface="metal")
    if m.lod == 0:
        curl = [(0, -0.3 - 0.08 * math.cos(t), 0.87 + 0.08 * math.sin(t)) for t in (i * 0.8 for i in range(6))]
        a.tube(m, curl, 0.015, "slate_dark", segments=4)
    for y in (-0.3, -0.74):                                              # hangers
        a.tube(m, [(0, y, 0.99), (0, y, 0.72 if y == -0.3 else 0.71)], 0.016, "slate_dark", segments=4)
    seg = 16 if m.lod == 0 else 8
    for sign in (1, -1):
        f = a.Face((0, yc, 0), (0, sign, 0), (sign, 0, 0))
        ring = [(0.4 * math.cos(math.tau * i / seg), zc + 0.4 * math.sin(math.tau * i / seg)) for i in range(seg)]
        inner = a.offset(ring, 0.055)
        a.band(m, f, ring, ring, 0.0, 0.05, "petrol")
        a.band(m, f, ring, inner, 0.05, 0.05, "petrol")
        a.poly(m, f, inner, 0.038, "cream")
        cup = [(-0.17, zc + 0.07), (-0.14, zc - 0.09), (-0.08, zc - 0.15), (0.08, zc - 0.15), (0.14, zc - 0.09),
               (0.17, zc + 0.07)]
        a.extrude(m, f, cup, 0.038, 0.1, "berry", c=0.018)
        a.extrude(m, f, a.rect_pts(-0.19, 0.19, zc + 0.07, zc + 0.11), 0.038, 0.108, "flour", c=0.01)
        a.extrude(m, f, [(-0.22, zc - 0.19), (0.22, zc - 0.19), (0.25, zc - 0.15), (-0.25, zc - 0.15)], 0.038, 0.09,
                  "berry", c=0.01)
        if m.lod:
            continue
        a.tube(m, [f.p(0.16, zc + 0.04, 0.07), f.p(0.26, zc + 0.02, 0.07), f.p(0.24, zc - 0.07, 0.07),
                   f.p(0.13, zc - 0.08, 0.07)], 0.024, "berry", segments=4)
        for du in (-0.07, 0.06):
            a.tube(m, [f.p(du, zc + 0.14, 0.058), f.p(du + 0.035, zc + 0.19, 0.058), f.p(du - 0.02, zc + 0.245, 0.058),
                       f.p(du + 0.015, zc + 0.295, 0.058)], 0.017, "petrol", segments=4, caps=True)


# ---------------------------------------------------------------- wall lantern
def wall_lantern(m):
    y, z = -0.27, 0.2                                                   # lamp axis
    a.slab(m, FRONT, -0.08, 0.08, 0.0, 0.36, 0.0, 0.03, "slate_dark", c=0.014)
    a.tube(m, [(0, -0.02, 0.07), (0, -0.13, 0.04), (0, -0.25, 0.09), (0, y, z - 0.03)], 0.022, "slate_dark", segments=6)
    if m.lod == 0:
        curl = [(0, -0.115 - 0.05 * math.cos(t), 0.13 + 0.05 * math.sin(t)) for t in (i * 0.9 for i in range(6))]
        a.tube(m, curl, 0.015, "slate_dark", segments=4)
    at = (0, y, z)
    a.lathe(m, at, [(0.02, -0.07), (0.085, -0.02), (0.085, 0.01)], "slate_dark", segments=6, bottom=True,
            surface="metal")
    a.lathe(m, at, [(0.078, 0.01), (0.135, 0.27)], "lamp", segments=6, top=False, kind="glow")
    for i in range(6):
        ang = math.tau * i / 6
        c, s = math.cos(ang), math.sin(ang)
        a.tube(m, [(0.08 * c, y + 0.08 * s, z + 0.01), (0.14 * c, y + 0.14 * s, z + 0.27)], 0.015, "slate_dark",
               segments=3)
    a.lathe(m, at, [(0.175, 0.27), (0.175, 0.3), (0.06, 0.4), (0.04, 0.42)], "slate_dark", segments=6, bottom=True,
            surface="metal")
    round_item(m, (0, y, z + 0.45), (0.03, 0.03, 0.045), "mustard", surface="metal")


PROPS = {
    # name: (build, colliders [(size, centre)])
    "Town_BreadShelf": (bread_shelf, [((1.28, 0.6, 1.55), (0, -0.02, 0.775))]),
    "Town_PastryStand": (pastry_stand, [((0.86, 0.86, 1.58), (0, 0, 0.79))]),
    "Town_CakeDisplay": (cake_display, [((1.96, 0.5, 1.1), (0, 0, 0.55))]),
    "Town_FruitStand": (fruit_stand, [((2.22, 0.82, 1.02), (0, -0.04, 0.51))]),
    "Town_CafeSet": (cafe_set, [((1.8, 0.86, 0.94), (0, 0, 0.47)), ((0.12, 0.12, 1.6), (0, 0, 1.74))]),
    "Town_ShopSign": (shop_sign, [((0.24, 0.9, 1.1), (0, -0.55, 0.55))]),
    "Town_WallLantern": (wall_lantern, [((0.36, 0.45, 0.68), (0, -0.225, 0.34))]),
}


def views(name):
    target, reach = {"Town_BreadShelf": ((0, 0, 0.7), 2.3), "Town_PastryStand": ((0, 0, 0.82), 2.2),
                     "Town_CakeDisplay": ((0, 0, 0.55), 2.3), "Town_FruitStand": ((0, 0, 0.55), 2.8),
                     "Town_CafeSet": ((0, 0, 1.25), 4.4), "Town_ShopSign": ((0, -0.5, 0.55), 2.4),
                     "Town_WallLantern": ((0, -0.2, 0.3), 1.2)}[name]
    t = Vector(target)
    hero = (-0.55, -0.8, 0.42) if name not in ("Town_ShopSign", "Town_WallLantern") else (-0.85, -0.45, 0.1)
    reach *= 1.5
    return [("hero", tuple(t + Vector(hero) * reach), target, 50),
            ("front", tuple(t + Vector((0.15, -1.0, 0.3)) * reach * 1.05), target, 50)]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = [n for n in args if n in PROPS] or list(PROPS)
    failures = []
    for name in names:
        build, colliders = PROPS[name]
        _, over = k.produce(name, build, colliders, "prop", [] if "--no-renders" in args else views(name), lods=(0, 1),
                            budgets={"LOD0": 800, "LOD1": 300})
        failures += [f"{name}: {o}" for o in over]
    print("BUDGET ALL", failures or "all within budget")


if __name__ == "__main__":
    main()
