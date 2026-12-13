"""BM_ShopHouse: a 9 m city building bay (shop, two flats above, roof) in the Toybox Transit style, in three variants.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [--quick] [--shots a,b|none]
--quick builds and exports but renders only the hero views.

Blender space: metres, Z up, front faces -Y, pivot on the ground at the centre of the wall footprint.
Tiling rule: everything that reaches the party line stops at |x| = 4.5 m; side walls sit at |x| = 4.4 m so that side
windows and pipes stay inside the bay, and the corner strips and cornices close the 9 m face.

VARIANTS differ in shop name, house number, wall, shopfront, awning, shutter and roof colours, window display and
roofline.  BM_ShopHouse is the bakery; the other two are separate FBX files in the same folder.

The parts (walls with real openings, windows with reveals, lit shop windows with shelves, raised lettering, awning,
roofs) are shared with the town kit: ASSET_PIPELINE_RECIPES/town/buildings/arch.py.

Colliders: the 9 x 6 x 9.6 m body, and the awning above head height.
"""
import json
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "ASSET_PIPELINE_RECIPES/town/buildings"))
import kit as k    # noqa: E402   (review materials: clear shop glass, gentle glow)
import arch as a   # noqa: E402

tb = k.tb
NAME = "BM_ShopHouse"
OUT = ROOT / "Game/Assets/Art/WN/Benchmarks" / NAME
REPORT = ROOT / "Reports/asset_pipeline/benchmarks" / NAME
QUICK = "--quick" in sys.argv
# --shots a,b renders only those review images (--shots none: build and export only); the default is all of them
SHOTS = set(sys.argv[sys.argv.index("--shots") + 1].split(",")) if "--shots" in sys.argv else None
_render = tb.render


def render(path, *args, **kwargs):
    if SHOTS is None or Path(path).stem in SHOTS:
        _render(path, *args, **kwargs)


tb.render = render

VARIANTS = [
    {"name": NAME, "key": "bakery", "sign": "BAKERY", "number": "12", "roofline": "eaves",
     "wall": "brick", "shop": "leaf_dark", "shop_light": "leaf", "awning": ("leaf", "flour"), "shutter": "leaf_dark",
     "door": "wood", "door_panel": "wood_dark", "board": "flour", "ink": "chocolate", "roof": "slate",
     "roof_dark": "slate_dark", "back": "chocolate"},
    {"name": NAME + "_Flowers", "key": "flowers", "sign": "FLOWERS", "number": "14", "roofline": "front_gable",
     "wall": "ochre", "shop": "dusty_blue", "shop_light": "window", "awning": ("window_dark", "paper"),
     "shutter": "window_dark", "door": "slate", "door_panel": "slate_dark", "board": "paper", "ink": "navy",
     "roof": "brick_dark", "roof_dark": "wood_dark", "back": "wood_dark"},
    {"name": NAME + "_Books", "key": "books", "sign": "BOOKS", "number": "16", "roofline": "parapet",
     "wall": "sage", "shop": "brick_dark", "shop_light": "brick", "awning": ("brick_dark", "cream"),
     "shutter": "wood_dark", "door": "wood_dark", "door_panel": "wood", "board": "cream", "ink": "wood_dark",
     "roof": "slate_dark", "roof_dark": "slate", "back": "wood_dark"},
]
V = dict(VARIANTS[0])

HALF = 4.5            # party line
WALL_X = 4.4          # side walls
WALL_Y = 2.9          # front and back walls
FLOOR1, FLOOR2, EAVE = 3.4, 6.4, 9.4
EAVE_Y, EAVE_Z, RIDGE_Z = 3.17, 9.45, 11.1
GABLE_Z = 11.66
BUDGETS = {"LOD0": 3000, "LOD1": 800, "LOD2": 40, "materials": 4}
LOD_SCREEN_HEIGHT = {"LOD1_below": 0.40, "LOD2_below": 0.12, "cull_below": 0.015}  # about 27 m and 90 m at 60 deg fov
COLLIDERS = [((9.0, 6.0, 9.6), (0, 0, 4.8)),
             ((6.9, 0.96, 0.66), (-0.69, -3.41, 2.46))]        # the awning, from 2.13 m up: heads pass under it
SECTIONS = {}
USED = []

FRONT, BACK, RIGHT, LEFT = a.faces_of(WALL_X, WALL_Y)


def mark(m, label):
    table = SECTIONS.setdefault((V["key"], m.lod), {})
    table[label] = m.triangles() - sum(table.values())


# ---------------------------------------------------------------- the trade's own picture (fascia and hanging sign)
def emblem(m, f, cu, cz, s, d0, d1):
    """A raised picture about 0.6 s wide and 0.3 s tall, centred on (cu, cz)."""
    def pts(seq):
        return [(cu + u * s, cz + z * s) for u, z in seq]

    if m.lod:                                                   # one flat patch of the picture's colour
        a.quad(m, f, cu - 0.24 * s, cu + 0.24 * s, cz - 0.12 * s, cz + 0.12 * s, d1,
               {"bakery": "bread", "flowers": "berry", "books": "brick"}[V["key"]])
        return

    if V["key"] == "bakery":
        a.extrude(m, f, pts([(-0.28, -0.15), (0.28, -0.15), (0.31, -0.01), (0.2, 0.13), (-0.2, 0.13), (-0.31, -0.01)]),
                  d0, d1, "bread", c=0)
        if m.lod == 0:
            for du in (-0.16, -0.02, 0.12):
                a.paint(m, f, (cu + du * s, cz - 0.01 * s), (cu + (du + 0.06) * s, cz + 0.09 * s), 0.045 * s,
                        d1 + 0.003, "crust")
    elif V["key"] == "flowers":
        a.poly(m, f, pts([((0.19 if i % 2 == 0 else 0.11) * math.cos(math.tau * i / 10),
                           (0.19 if i % 2 == 0 else 0.11) * math.sin(math.tau * i / 10)) for i in range(10)]),
               d1, "berry")                                             # painted petals round a raised heart
        a.octa(m, f.p(cu, cz, d1), (0.06 * s, 0.06 * s, 0.06 * s), "butter")
    else:
        for u0, u1, z0, z1, colour in ((-0.3, 0.26, -0.15, -0.0, "slate"), (-0.24, 0.3, 0.0, 0.14, "brick")):
            a.extrude(m, f, pts([(u0, z0), (u1, z0), (u1, z1), (u0, z1)]), d0, d1, colour)


# ---------------------------------------------------------------- window displays
def bakery_goods(m):
    f = FRONT
    for z in (0.72, 1.45):
        if z > 1:
            a.shelf(m, f, -3.95, -1.27, z, -0.52, -0.14)
        for i, u in enumerate((-3.45, -2.61, -1.77)):
            if i == (1 if z < 1 else 0):                                # a long loaf with a pointed end each side
                p = [f.p(u - 0.34, z + 0.08, -0.34), f.p(u - 0.18, z + 0.12, -0.3), f.p(u + 0.18, z + 0.12, -0.24),
                     f.p(u + 0.34, z + 0.08, -0.2)]
                a.tube(m, p, 0.12, "bread", segments=5, caps=True, radii=[0.05, 0.12, 0.12, 0.05])
                a.paint(m, f, (u - 0.07, z + 0.15), (u + 0.07, z + 0.22), 0.045, -0.13, "dough")
            else:                                                       # a round one, scored across
                a.ico(m, f.p(u, z + 0.11, -0.28), (0.23, 0.18, 0.15), "crust" if z < 1 else "bread", sat=True)
                a.paint(m, f, (u - 0.08, z + 0.2), (u + 0.08, z + 0.2), 0.04, -0.105, "dough")
    # a tiered cake on a stand
    at = f.p(1.02, 0.72, -0.3)
    a.lathe(m, at, [(0.12, 0), (0.05, 0.12), (0.37, 0.15)], "silver", segments=6, surface="metal")
    for z0, h, r in ((0.15, 0.25, 0.31), (0.4, 0.21, 0.22), (0.61, 0.18, 0.13)):
        a.lathe(m, at, [(r, z0), (r, z0 + h - 0.05)], "flour", segments=6, top=False)
        a.lathe(m, at, [(r + 0.018, z0 + h - 0.05), (r, z0 + h)], "icing_pink", segments=6)
    a.octa(m, f.p(1.02, 1.56, -0.3), (0.06, 0.06, 0.06), "berry")
    # baguettes standing in a basket
    a.lathe(m, f.p(1.95, 0.72, -0.3), [(0.2, 0), (0.27, 0.36)], "mustard", segments=7, top=False, surface="wood")
    for i, (du, lean) in enumerate(((-0.13, -0.14), (0.01, 0.02), (0.14, 0.18))):
        p0 = f.p(1.95 + du, 0.95, -0.3 + 0.05 * (i % 2))
        p1 = f.p(1.95 + du + lean, 1.75 + 0.08 * (i % 2), -0.3 + 0.05 * (i % 2))
        a.tube(m, [p0, p0.lerp(p1, 0.8), p1], 0.065, "crust" if i % 2 else "bread", segments=4, caps=True,
               radii=[0.055, 0.065, 0.025])


def flower_goods(m):
    f = FRONT
    a.shelf(m, f, -3.95, -1.27, 1.42, -0.52, -0.14)
    spots = ((-3.5, 0.72, 1.0, "metal", "rose"), (-2.6, 0.72, 1.15, "petrol", "butter"),
             (-1.7, 0.72, 1.0, "metal", "paper"), (-2.6, 1.42, 0.85, "terracotta", "berry"),
             (1.02, 0.72, 1.35, "petrol", "butter"),
             (1.93, 0.72, 1.2, "metal", "rose"))
    for u, z, s, pot, bloom in spots:
        at = f.p(u, z, -0.3)
        a.lathe(m, at, [(0.13 * s, 0), (0.19 * s, 0.28 * s)], pot, segments=6, top=False)
        a.ico(m, f.p(u, z + 0.4 * s, -0.3), (0.27 * s, 0.19 * s, 0.2 * s), "leaf" if pot != "petrol" else "leaf_dark",
              sat=True)
        for du, dz in ((-0.14, 0.52), (0.15, 0.45)):
            a.octa(m, f.p(u + du * s, z + dz * s, -0.3 + 0.19 * s), (0.11 * s, 0.08 * s, 0.11 * s), bloom)


def book_goods(m):
    f = FRONT
    colours = ("brick", "slate", "mustard", "forest", "dusty_blue", "flour", "plum", "leaf", "petrol")
    for row, z0 in enumerate((0.72, 1.45)):
        if row:
            a.shelf(m, f, -3.95, -1.27, z0, -0.52, -0.14)
        u, i = -3.82 + row * 0.12, row * 4
        while u < -1.66:
            w, h = (0.27, 0.35, 0.3, 0.38)[i % 4], (0.5, 0.6, 0.44, 0.55, 0.48)[i % 5]
            a.slab(m, f, u, u + w, z0, z0 + h, -0.42, -0.2, colours[i % len(colours)], c=0, hide="B")
            if i % 3 == 0:
                a.quad(m, f, u + 0.03, u + w - 0.03, z0 + h * 0.68, z0 + h * 0.8, -0.197, "paper")
            u += w + 0.02 if i % 4 != 3 else w + 0.14
            i += 1
    for i, (u0, u1, colour) in enumerate(((0.62, 1.42, "slate"), (0.7, 1.36, "brick"), (0.6, 1.28, "forest"),
                                          (0.74, 1.38, "mustard"))):
        a.slab(m, f, u0, u1, 0.72 + i * 0.14, 0.72 + (i + 1) * 0.14, -0.42, -0.2 - 0.012 * i, colour, c=0, hide="B")
    a.ico(m, f.p(1.02, 1.55, -0.3), (0.22, 0.18, 0.22), "window")               # a globe on the pile
    a.octa(m, f.p(0.98, 1.58, -0.14), (0.09, 0.04, 0.11), "leaf")
    a.lathe(m, f.p(1.95, 0.72, -0.3), [(0.2, 0), (0.04, 0.06), (0.035, 0.45)], "wood_dark", segments=6, top=False)
    for s in (-1, 1):                                                           # an open book on a lectern
        a.extrude(m, f, a.ccw([(1.95, 1.18), (1.95 + s * 0.4, 1.28), (1.95 + s * 0.4, 1.72), (1.95, 1.62)]), -0.34,
                  -0.27, "paper")


GOODS = {"bakery": bakery_goods, "flowers": flower_goods, "books": book_goods}


# ---------------------------------------------------------------- the bay
def shopfront(m, wall):
    f = FRONT
    shop = V["shop"]
    for u0, u1, bars in ((-3.95, -1.27, (-2.61,)), (0.47, 2.47, ())):
        a.display(m, wall, u0, u1, 0.72, 2.45, depth=0.55, back=V["back"], lining="wood", floor="wood", bars=bars,
                  transom=2.14)
        a.stall_riser(m, f, u0 - 0.09, u1 + 0.09, 0.66, shop, V["shop_light"], panels=1)
    mark(m, "shopfront")
    if m.lod == 0:
        start = len(m.parts)
        GOODS[V["key"]](m)
        a.lit(m, start, dim=a.SPOTLIT)
    elif m.lod == 1:
        for u, z, w in ((-3.3, 0.72, 0.75), (-1.95, 0.72, 0.75), (-2.6, 1.45, 0.8), (1.02, 0.72, 0.6), (1.95, 0.72, 0.6)):
            a.poly(m, f, [(u - w / 2, z), (u + w / 2, z), (u, z + 0.55)], 0.04,
                   {"bakery": "crust", "flowers": "leaf", "books": "slate"}[V["key"]])
    mark(m, "display")
    a.door(m, wall, -0.4, 1.1, 2.5, V["door"], panel=V["door_panel"], trim="cream", depth=0.3)
    a.door(m, wall, 3.43, 0.98, 2.3, V["door_panel"], panel=V["door"], trim="cream", depth=0.3, glazed=False,
           simple=True)
    mark(m, "doors")
    for u in (-4.22, -1.13, 0.3, 2.71):
        a.pilaster(m, f, u, 2.74, shop, "stone", w=0.2 if -2 < u < 1 else 0.24)
    a.fascia(m, f, -3.45, 1.95, 2.76, 3.34, V["board"], V["sign"], V["ink"], shop, d=0.12, stroke=0.068, fit=3.4)
    a.moulding(m, f, -4.34, -3.45, [(0, 2.76), (0.1, 2.78), (0.1, 3.36), (0.17, 3.42), (0, 3.48)], shop)
    a.moulding(m, f, 1.95, 4.34, [(0, 2.76), (0.1, 2.78), (0.1, 3.36), (0.17, 3.42), (0, 3.48)], shop)
    for u in (-2.9, 1.4):
        emblem(m, f, u, 3.06, 1.0, 0.12, 0.17)
    mark(m, "fascia")
    a.awning(m, f, -4.1, 2.72, 2.78, 0.42, 0.95, V["awning"], n=7)
    mark(m, "awning")
    # number plate above the flats' door
    a.slab(m, f, 3.18, 3.68, 2.86, 3.28, 0.1, 0.15, "cream", c=0)
    a.letters(m, f, V["number"], 0.25, 0.045, 3.43, 3.07, "ink", 0.15, 0.17)
    # the hanging sign
    a.tube(m, [(-4.3, -WALL_Y, 4.72), (-4.3, -3.85, 4.72)], 0.028, "slate_dark", segments=5, caps=True, surface="metal")
    a.tube(m, [(-4.3, -WALL_Y, 4.34), (-4.3, -3.18, 4.62), (-4.3, -3.34, 4.72)], 0.018, "slate_dark", segments=4)
    seg = 8
    for side in (-1, 1):
        face = a.Face((-4.3, -3.48, 0), (0, side, 0), (side, 0, 0))
        ring = [(0.36 * math.cos(math.tau * i / seg), 4.22 + 0.36 * math.sin(math.tau * i / seg)) for i in range(seg)]
        if m.lod == 0:
            a.extrude(m, face, ring, 0.0, 0.045, shop)
            a.poly(m, face, a.offset(ring, 0.06), 0.048, "cream")
        else:
            a.poly(m, face, ring, 0.045, shop)
        emblem(m, face, 0.0, 4.22, 0.8 if V["key"] != "flowers" else 1.25, 0.048, 0.095)
    mark(m, "signs")


def upper_front(m, wall):
    f = FRONT
    for cu in (-2.72, 0.0, 2.72):
        a.window(m, wall, cu, 4.16, 1.34, 1.74, head="stone", depth=0.18, fine=False, keystone=False)
        a.window_box(m, f, cu, 4.05, 1.52,
                     blooms={"bakery": ("paper", "butter"), "flowers": ("rose", "paper"), "books": ("butter", "paper")}
                     [V["key"]], lean=True)
        a.window(m, wall, cu, 7.02, 1.2, 1.74, shutters=V["shutter"], depth=0.18, casing=False)
    mark(m, "front_windows")


def advert(m, f):
    """A painted wall advertisement behind a moulded frame: the one large feature of a gable side."""
    u0, u1, z0, z1 = -1.95, 1.95, 4.2, 8.75
    a.quad(m, f, u0, u1, z0, z1, 0.012, "flour")
    a.quad(m, f, u0 + 0.12, u1 - 0.12, z0 + 0.12, z0 + 1.1, 0.018, V["shop"])      # a plain painted foot
    outer, inner = a.rect_pts(u0 - 0.06, u1 + 0.06, z0 - 0.06, z1 + 0.06), a.rect_pts(u0 + 0.1, u1 - 0.1, z0 + 0.1, z1 - 0.1)
    a.band(m, f, outer, inner, 0.035, 0.035, V["shop"])
    if V["key"] == "bakery":                                                        # a tin loaf with a domed top
        loaf = [(-1.5, 5.8), (1.5, 5.8), (1.62, 7.0), (1.3, 7.6), (0.6, 7.95), (-0.6, 7.95), (-1.3, 7.6), (-1.62, 7.0)]
        a.poly(m, f, a.offset(loaf, -0.14), 0.02, "crust")
        a.poly(m, f, loaf, 0.026, "bread")
        if m.lod == 0:
            for du in (-0.9, -0.15, 0.6):
                a.paint(m, f, (du, 6.75), (du + 0.42, 7.55), 0.22, 0.031, "dough")
    else:
        ring = [(1.1 * math.cos(math.tau * i / 8), 6.9 + 1.25 * math.sin(math.tau * i / 8)) for i in range(8)]
        a.poly(m, f, ring, 0.02, "butter")
        emblem(m, f, 0.0, 6.9, 4.2, 0.02, 0.028)


def sides_and_back(m, right, left, back):
    f = BACK
    advert(m, LEFT)
    a.window(m, left, 0.0, 1.15, 1.2, 1.3, plain=True, depth=0.11)
    for z0 in (4.2,):
        a.window(m, right, -0.9, z0, 1.0, 1.45, plain=True, casing=False, depth=0.11)
    for cu in (-2.7, 2.7):
        for z0 in (4.2, 7.05):
            a.window(m, back, cu, z0, 1.3, 1.6, plain=True, casing=False, depth=0.12)
    a.window(m, back, 0.0, 4.3, 1.2, 4.1, arch=0.6, plain=True, casing=False, depth=0.12)                  # the stairs
    a.window(m, back, -1.9, 1.05, 1.6, 1.35, plain=True, casing=False, depth=0.12)
    a.door(m, back, 1.25, 1.1, 2.25, V["shop"], glazed=False, depth=0.16, simple=True)
    a.moulding(m, f, 0.45, 2.05, [(0, 2.45), (0.45, 2.48), (0.45, 2.55), (0, 2.75)], V["roof"])
    a.box(m, 3.12, 3.68, 2.95, 3.55, 0.0, 0.95, "slate", hide="bf")               # a wheelie bin
    if m.lod == 0:
        a.box(m, 3.09, 3.71, 2.92, 3.6, 0.95, 1.05, "slate_dark")
    for face in (right, left) if m.lod == 0 else ():
        a.moulding(m, face.f, -WALL_Y, WALL_Y, [(0, 0), (0.05, 0), (0.05, 0.38), (0, 0.44)], "stone_dark", caps=False)


def trims(m):
    # corner strips to the party line, plinth blocks, string course and cornice
    for sx in (-1, 1):
        for sy in (-1, 1):
            if m.lod:
                f = FRONT if sy < 0 else BACK
                u0, u1 = sorted((sx * sy * -4.14, sx * sy * -HALF))
                a.quad(m, f, u0, u1, 0.0, 9.3, 0.08, "stone")
                continue
            x0, x1 = sorted((sx * 4.14, sx * HALF))
            y0, y1 = sorted((sy * (WALL_Y - 0.14), sy * (WALL_Y + 0.08)))
            a.box(m, x0, x1, y0, y1, 0.0, 9.3, "stone", hide="bt")
        if m.lod == 0:
            x0, x1 = sorted((sx * 4.1, sx * (HALF - 0.004)))
            a.box(m, x0, x1, -WALL_Y - 0.19, -WALL_Y, 0.0, 0.42, "stone_dark", hide="bk")
    course = [(0, 3.48), (0.09, 3.5), (0.13, 3.56), (0.13, 3.64), (0, 3.68)]
    cornice = [(0, 9.12), (0.07, 9.2), (0.09, 9.3), (0.2, 9.38), (0.2, 9.48), (0, 9.52)]
    for f, half in ((FRONT, HALF), (BACK, HALF)):
        a.moulding(m, f, -half, half, course, "stone")
        a.moulding(m, f, -half, half, cornice, "cream")
    for f in (RIGHT, LEFT) if m.lod == 0 else ():
        a.moulding(m, f, -WALL_Y, WALL_Y, [(min(d, 0.1), z) for d, z in cornice], "cream", caps=False)
        if m.lod == 0:
            a.moulding(m, f, -WALL_Y, WALL_Y, [(0, 3.48), (0.1, 3.52), (0.1, 3.66), (0, 3.68)], "stone", caps=False)


def pipes(m):
    a.drainpipe(m, 4.3, -WALL_Y - 0.15, 0.0, 9.3, simple=True)
    a.drainpipe(m, 4.02, WALL_Y + 0.11, 0.0, 9.3, wall_dir=(0, -1, 0), simple=True)


# ---------------------------------------------------------------- rooflines
def slope_z(y):
    """Top surface of the eaves-to-street roof at y."""
    return EAVE_Z + 0.13 + (RIDGE_Z - EAVE_Z) * (1 - abs(y) / EAVE_Y)


def roof_eaves(m):
    a.pitched_roof(m, -HALF, HALF, EAVE_Y, EAVE_Z, RIDGE_Z, V["roof"], axis="x", courses=4, ridge="brick_dark")
    wall_z = EAVE_Z + (RIDGE_Z - EAVE_Z) * (1 - WALL_Y / EAVE_Y)
    for f, side in ((RIGHT, 1), (LEFT, -1)):
        a.poly(m, f, [(-WALL_Y, EAVE), (WALL_Y, EAVE), (WALL_Y, wall_z), (0, RIDGE_Z + 0.01), (-WALL_Y, wall_z)], 0.0,
               V["wall"])
        ring = [(0.36 * math.cos(math.tau * i / 6), 10.05 + 0.36 * math.sin(math.tau * i / 6)) for i in range(6)]
        a.poly(m, f, ring, 0.03, "cream")
        a.poly(m, f, a.offset(ring, 0.11), 0.04, "window")
    a.dormer(m, -1.35, -2.45, -0.9, slope_z(-2.45) - 0.12, 1.3, 1.02, "cream", V["roof_dark"], trim=V["shop"], rise=0.38)
    a.chimney(m, -3.45, 0.75, 10.2, 11.75, pots=1)
    a.chimney(m, 3.4, 0.9, 10.2, 11.65, pots=1)


def roof_front_gable(m):
    for f in (FRONT, BACK):
        a.poly(m, f, [(-WALL_X, EAVE), (WALL_X, EAVE), (0, GABLE_Z + 0.02)], 0.0, V["wall"])
        ring = [(0.5 * math.cos(math.tau * i / 10), 10.35 + 0.5 * math.sin(math.tau * i / 10)) for i in range(10)]
        inner = a.offset(ring, 0.13)
        if m.lod == 0 and f is FRONT:
            a.band(m, f, ring, inner, 0.09, 0.09, "cream")
            a.band(m, f, ring, ring, 0.0, 0.09, "cream")
            a.band(m, f, inner, inner, 0.09, 0.02, "cream")
            a.paint(m, f, (-0.34, 10.35), (0.34, 10.35), 0.05, 0.035, "cream")
            a.paint(m, f, (0, 10.01), (0, 10.69), 0.05, 0.036, "cream")
        else:
            a.poly(m, f, ring, 0.03, "cream")
        a.poly(m, f, inner, 0.025 if m.lod == 0 and f is FRONT else 0.05, "window")
    a.pitched_roof(m, -EAVE_Y + 0.04, EAVE_Y - 0.04, HALF, EAVE_Z, GABLE_Z, V["roof"], axis="y", courses=4,
                   ridge=V["roof_dark"])
    for y0, y1 in ((-EAVE_Y - 0.03, -EAVE_Y + 0.14), (EAVE_Y - 0.14, EAVE_Y + 0.03)):      # bargeboards
        for s in (-1, 1):
            a.extrude_y(m, a.ccw([(s * HALF, EAVE_Z - 0.04), (0, GABLE_Z - 0.04), (0, GABLE_Z + 0.22),
                                  (s * HALF, EAVE_Z + 0.22)]), y0, y1, "cream", front=True, back=True)
    a.octa(m, (0, -EAVE_Y, GABLE_Z + 0.45), (0.13, 0.13, 0.26), "cream")
    a.chimney(m, -2.3, 0.9, 10.1, 11.6, pots=2)
    a.chimney(m, 2.5, -0.7, 10.0, 11.45, pots=1)


PARAPET = [(-4.4, 9.5), (4.4, 9.5), (4.4, 10.1), (2.7, 10.1), (2.7, 10.65), (1.35, 10.65), (1.35, 11.2),
           (-1.35, 11.2), (-1.35, 10.65), (-2.7, 10.65), (-2.7, 10.1), (-4.4, 10.1)]
COPINGS = [(-4.45, -2.66, 10.1), (-2.74, -1.31, 10.65), (-1.42, 1.42, 11.2), (1.31, 2.74, 10.65), (2.66, 4.45, 10.1)]


def roof_parapet(m):
    a.add(m, [(-WALL_X, -WALL_Y, 9.5), (WALL_X, -WALL_Y, 9.5), (WALL_X, WALL_Y, 9.5), (-WALL_X, WALL_Y, 9.5)],
          [(0, 1, 2, 3)], V["roof"])
    a.extrude_y(m, PARAPET, -WALL_Y, -WALL_Y + 0.26, V["wall"], back=True, skip=(0,))      # stepped front gable
    for u0, u1, z in COPINGS:
        a.box(m, u0, u1, -WALL_Y - 0.1, -WALL_Y + 0.34, z - 0.01, z + 0.14, "cream", hide="b" if m.lod else "")
    ring = [(0.46 * math.cos(math.tau * i / 10), 10.45 + 0.46 * math.sin(math.tau * i / 10)) for i in range(10)]
    inner = a.offset(ring, 0.12)
    if m.lod == 0:
        a.band(m, FRONT, ring, inner, 0.09, 0.09, "cream")
        a.band(m, FRONT, ring, ring, 0.0, 0.09, "cream")
        a.paint(m, FRONT, (-0.3, 10.45), (0.3, 10.45), 0.05, 0.035, "cream")
    else:
        a.poly(m, FRONT, ring, 0.03, "cream")
    a.poly(m, FRONT, inner, 0.025 if m.lod == 0 else 0.05, "window")
    for x in (-WALL_X + 0.13, WALL_X - 0.13):
        a.box(m, x - 0.13, x + 0.13, -WALL_Y + 0.26, WALL_Y - 0.26, 9.5, 10.0, V["wall"], hide="bfk")
        a.box(m, x - 0.18, x + 0.18, -WALL_Y + 0.3, WALL_Y - 0.3, 10.0, 10.1, "stone", hide="bfk")
    a.box(m, -WALL_X, WALL_X, WALL_Y - 0.26, WALL_Y, 9.5, 10.0, V["wall"])
    a.box(m, -WALL_X - 0.05, WALL_X + 0.05, WALL_Y - 0.31, WALL_Y + 0.05, 10.0, 10.1, "stone", hide="")
    a.chimney(m, -3.2, 1.2, 9.5, 10.9, pots=2)
    a.chimney(m, 3.1, 1.0, 9.5, 10.75, pots=1)
    a.box(m, -1.05, 0.45, 0.0, 1.4, 9.5, 10.45, "stone_dark")                              # roof hatch
    a.box(m, -1.15, 0.55, -0.1, 1.5, 10.45, 10.57, "slate", hide="")


ROOFS = {"eaves": roof_eaves, "front_gable": roof_front_gable, "parapet": roof_parapet}


def lod2(m):
    """At most 40 triangles: walls, roofline, shopfront with sign and windows, upper windows, side adverts."""
    k.shell_lod2(m, HALF, WALL_Y, EAVE, V["wall"], shop=V["shop"],
                 windows=[(u, z, 1.34) for u in (-2.72, 0.0, 2.72) for z in (4.2, 7.05)], sill_h=1.7)
    a.quad(m, FRONT, -3.45, 1.95, 2.8, 3.34, 0.2, V["board"])
    a.quad(m, LEFT, -1.95, 1.95, 4.2, 8.75, 0.12, "flour")
    if V["roofline"] == "eaves":
        a.extrude_x(m, [(-EAVE_Y, EAVE), (EAVE_Y, EAVE), (0, RIDGE_Z + 0.13)], -HALF, HALF, V["roof"], skip=(0,))
    elif V["roofline"] == "front_gable":
        a.extrude_y(m, [(-HALF, EAVE), (HALF, EAVE), (0, GABLE_Z + 0.13)], -3.0, 3.0, V["roof"], back=True, skip=(0,))
    else:
        a.quad(m, FRONT, -2.0, 2.0, EAVE, 11.2, 0.05, V["wall"])
        a.add(m, [(-HALF, -3.0, EAVE), (HALF, -3.0, EAVE), (HALF, 3.0, EAVE), (-HALF, 3.0, EAVE)], [(0, 1, 2, 3)],
              V["roof"])


def build(m):
    if m.lod == 2:
        lod2(m)
    else:
        front = a.Wall(FRONT, -WALL_X, WALL_X, 0.0, EAVE, V["wall"])
        back = a.Wall(BACK, -WALL_X, WALL_X, 0.0, EAVE, V["wall"])
        right = a.Wall(RIGHT, -WALL_Y, WALL_Y, 0.0, EAVE, V["wall"])
        left = a.Wall(LEFT, -WALL_Y, WALL_Y, 0.0, EAVE, V["wall"])
        shopfront(m, front)
        upper_front(m, front)
        trims(m)
        mark(m, "trims")
        sides_and_back(m, right, left, back)
        mark(m, "sides_back")
        pipes(m)
        ROOFS[V["roofline"]](m)
        mark(m, "roof_pipes")
        for wall in (front, back, right, left):
            wall.emit(m)
        mark(m, "walls")
    used = {p[2] for p in m.parts}
    assert not used & k.RESERVED, f"{V['name']} LOD{m.lod} uses reserved colours {used & k.RESERVED}"
    USED[:] = sorted(set(USED) | used)


def produce(spec, report_dir, views):
    V.clear()
    V.update(spec)
    report = tb.produce(spec["name"], build, OUT, report_dir, lods=(0, 1, 2), colliders=COLLIDERS, views=views,
                        category="building", glass_alpha=k.GLASS, lod_heights=(0.40, 0.12, 0.015),
                        extra={"footprint_m": [9.0, 6.0], "tiles_on": "9.0 m in X, 3 m grid", "budgets": BUDGETS})
    report["lod0_triangles_by_section"] = SECTIONS.get((spec["key"], 0), {})
    print("SECTIONS", spec["key"], report["triangles"], report["lod0_triangles_by_section"])
    return report


def views(extra=True):
    hero = [("hero_front_three_quarter", (-14.5, -22.0, 8.0), (0.2, 0, 5.8), 43)]
    if QUICK or not extra:
        return hero
    return hero + [("front", (0, -30, 6.2), (0, 0, 6.1), 46),
                   ("back_three_quarter", (13.5, 18.5, 9.0), (0, 0, 5.7), 37),
                   ("side_left", (-25, -3.5, 7.5), (0, 0, 5.9), 37),
                   ("shopfront_close", (-4.2, -8.6, 2.2), (-0.7, -3.0, 2.2), 35),
                   ("display_close", (-2.0, -6.2, 1.7), (-2.4, -2.9, 1.45), 40),
                   ("display_close_right", (1.0, -6.2, 1.6), (1.45, -2.9, 1.4), 40)]


def main():
    reports = {}
    for spec in VARIANTS[1:]:
        shots = views(False)
        if not QUICK:
            shots += [("shopfront_close", (-4.2, -8.6, 2.2), (-0.7, -3.0, 2.2), 35),
                      ("back_three_quarter", (13.5, 18.5, 9.0), (0, 0, 5.7), 37)]
        reports[spec["name"]] = produce(spec, REPORT / "variants" / spec["key"], shots)
    main_report = produce(VARIANTS[0], REPORT, views())
    # the main report and manifest also list the variants
    main_report["variants"] = {key: {field: r[field] for field in ("triangles", "bounds_zup_m", "materials",
                                                                   "thinnest_part_m", "lod0_triangles_by_section")}
                               for key, r in reports.items()}
    main_report["palette_colours_used"] = USED
    main_report["lod_screen_relative_height"] = LOD_SCREEN_HEIGHT
    (REPORT / "report.json").write_text(json.dumps(main_report, indent=1) + "\n", encoding="utf-8")
    manifest = json.loads((OUT / "manifest.json").read_text(encoding="utf-8"))
    for name in reports:
        path = OUT / f"{name}.fbx"
        manifest["files"].append({"file": path.name, "bytes": path.stat().st_size, "sha256": tb.sha256(path)})
    manifest["variants"] = {name: r["triangles"] for name, r in reports.items()}
    manifest["lod_screen_relative_height"] = LOD_SCREEN_HEIGHT
    manifest["provenance"] = ("Generated by a script in ASSET_PIPELINE_RECIPES/benchmarks with Blender. No external "
                              "models, textures, fonts or AI generation.")
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    over = [f"{name} {level} {r['triangles'][level]} > {BUDGETS[level]}"
            for name, r in [(NAME, main_report), *reports.items()] for level in ("LOD0", "LOD1", "LOD2")
            if r["triangles"][level] > BUDGETS[level]]
    print("BUDGET", over or "all within budget")


main()
