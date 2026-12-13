"""BM_ShopHouse: a 9 m city building bay (shop, two flats above, roof) in the Toybox Transit style, in three variants.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [--quick] [--shots a,b|none]
--quick builds and exports but renders only the three hero views.

Blender space: metres, Z up, front faces -Y, pivot on the ground at the centre of the wall footprint.
Tiling rule: everything that reaches the party line stops at |x| = 4.5 m; side walls sit at |x| = 4.4 m so that side
windows and pipes stay inside the bay, and the corner strips and cornices close the 9 m face.

Variants (VARIANTS below) differ in shop name, house number, wall, shopfront, awning, shutter and roof colours, shop
window display and roofline.  BM_ShopHouse is the bakery; the other two are separate FBX files in the same folder.

Lettering is the stroke font of the bus (ASSET_PIPELINE_RECIPES/city_bus_14m5/kit.py: GLYPHS, strokes, ribbon), drawn
as flat mitred polygons; the letters the bus does not use are added here on the same 4 x 6 grid.

The budget (3000 triangles) does not allow a bevelled closed box per part, so parts fixed to a wall are built here as
open-backed pieces with a chamfer only on the edges a player can see.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE.parent / "common"))
sys.path.append(str(HERE.parents[1] / "city_bus_14m5"))
sys.dont_write_bytecode = True
import toybox as tb  # noqa: E402
import kit as font   # noqa: E402  (only its stroke font is used)

font.GLYPHS.update({                        # same 4 x 6 grid and chamfered corners as the bus letters
    "E": ["46 06 00 40", "03 33"], "F": ["46 06 00", "03 33"], "K": ["00 06", "46 02", "13.5 40"],
    "L": ["06 00 40"], "S": ["45 36 16 05 04 13 33 42 41 30 10 01"], "W": ["06 10 23 30 46"], "Y": ["06 23 46", "23 20"],
})

NAME = "BM_ShopHouse"
OUT = ROOT / "Game/Assets/Art/WN/Benchmarks" / NAME
REPORT = ROOT / "Reports/asset_pipeline/benchmarks" / NAME
QUICK = "--quick" in sys.argv
# --shots a,b renders only those review images (--shots none: build and export only); the default is all of them
SHOTS = set(sys.argv[sys.argv.index("--shots") + 1].split(",")) if "--shots" in sys.argv else None
SAMPLES = 24          # EEVEE samples for review renders
_studio, _render = tb.studio, tb.render


def studio():
    _studio()
    bpy.context.scene.eevee.taa_render_samples = SAMPLES


def render(path, *args, **kwargs):
    if SHOTS is None or Path(path).stem in SHOTS:
        _render(path, *args, **kwargs)


tb.studio, tb.render = studio, render

VARIANTS = [
    {"name": NAME, "key": "bakery", "sign": "BAKERY", "number": "12", "display": "bakery", "roofline": "eaves",
     "wall": "brick", "shop": "leaf_dark", "shop_light": "leaf", "awning": "leaf", "awning_2": "paper",
     "shutter": "leaf_dark", "shutter_bar": "leaf", "door": "wood", "door_panel": "wood_dark",
     "sign_frame": "wood", "ink": "brick_dark", "roof": "slate", "roof_dark": "slate_dark"},
    {"name": NAME + "_Flowers", "key": "flowers", "sign": "FLOWERS", "number": "14", "display": "flowers",
     "roofline": "front_gable",
     "wall": "ochre", "shop": "dusty_blue", "shop_light": "window", "awning": "window_dark", "awning_2": "paper",
     "shutter": "window_dark", "shutter_bar": "window", "door": "slate", "door_panel": "slate_dark",
     "sign_frame": "slate", "ink": "slate_dark", "roof": "brick_dark", "roof_dark": "wood_dark"},
    {"name": NAME + "_Books", "key": "books", "sign": "BOOKS", "number": "16", "display": "books", "roofline": "parapet",
     "wall": "sage", "shop": "brick_dark", "shop_light": "brick", "awning": "brick_dark", "awning_2": "cream",
     "shutter": "wood_dark", "shutter_bar": "wood", "door": "wood_dark", "door_panel": "wood",
     "sign_frame": "wood_dark", "ink": "wood_dark", "roof": "slate_dark", "roof_dark": "slate"},
]
V = dict(VARIANTS[0])

HALF = 4.5            # party line
WALL_X = 4.4          # side walls
WALL_Y = 2.9          # front and back walls
FLOOR1, FLOOR2, EAVE = 3.4, 6.4, 9.4
SEAM_Z = 3.5          # the ground and upper wall boxes meet here, hidden inside the string course (3.44..3.62)
EAVE_Y, EAVE_Z, RIDGE_Z = 3.17, 9.52, 11.12       # underside of the roof slabs
GABLE_Z = 11.66                                   # underside of the street-facing gable at its apex
ROOF_T = 0.13
BUDGETS = {"LOD0": 3000, "LOD1": 800, "LOD2": 40, "materials": 4}
LOD_SCREEN_HEIGHT = {"LOD1_below": 0.40, "LOD2_below": 0.12, "cull_below": 0.015}  # about 27 m and 90 m at 60 deg fov
SECTIONS = {}
USED = []


# ---------------------------------------------------------------- primitives
def add(m, verts, faces, colour, kind="toy", smooth=False, thickness=None):
    assert colour in tb.PALETTE, colour
    if thickness is not None:
        m.smallest = min(m.smallest, thickness)
    m.parts.append(([Vector(v) for v in verts], faces, colour, kind, smooth))


class Face:
    """A wall plane: u runs to the right as seen from outside, z is up, d is the distance out of the wall."""

    def __init__(self, origin, u, n):
        self.o, self.u, self.n = Vector(origin), Vector(u), Vector(n)

    def p(self, u, z, d):
        return self.o + self.u * u + Vector((0, 0, z)) + self.n * d

    def rect(self, u0, u1, z0, z1, d):
        return [self.p(u0, z0, d), self.p(u1, z0, d), self.p(u1, z1, d), self.p(u0, z1, d)]


FRONT = Face((0, -WALL_Y, 0), (1, 0, 0), (0, -1, 0))
BACK = Face((0, WALL_Y, 0), (-1, 0, 0), (0, 1, 0))
RIGHT = Face((WALL_X, 0, 0), (0, 1, 0), (1, 0, 0))
LEFT = Face((-WALL_X, 0, 0), (0, -1, 0), (-1, 0, 0))


def band(a, b):
    """Quads joining two 4-point loops (a behind, b in front)."""
    return [(a + i, a + (i + 1) % 4, b + (i + 1) % 4, b + i) for i in range(4)]


def ccw(profile):
    """The profile in counter-clockwise order."""
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(profile, profile[1:] + profile[:1]))
    return profile if area > 0 else list(reversed(profile))


def slab(m, f, u0, u1, z0, z1, d0, d1, colour, c=0.02, hide="", kind="toy"):
    """An open-backed block on a wall.  c = chamfer of the front edges.
    hide = sides never seen (B bottom, R right, T top, L left): they are not built."""
    c = c if m.lod == 0 else 0
    seen = [s not in hide for s in "BRTL"]
    verts = f.rect(u0, u1, z0, z1, d0)
    if c:
        verts += f.rect(u0, u1, z0, z1, d1 - c)
        verts += f.rect(u0 + c * seen[3], u1 - c * seen[1], z0 + c * seen[0], z1 - c * seen[2], d1)
        faces = [q for i, q in enumerate(band(0, 4)) if seen[i]] + [q for i, q in enumerate(band(4, 8)) if seen[i]]
        faces.append((8, 9, 10, 11))
    else:
        verts += f.rect(u0, u1, z0, z1, d1)
        faces = [q for i, q in enumerate(band(0, 4)) if seen[i]] + [(4, 5, 6, 7)]
    add(m, verts, faces, colour, kind, thickness=min(u1 - u0, z1 - z0, abs(d1 - d0)))


def frame(m, f, u0, u1, z0, z1, border, d0, d1, colour, c=0.02, sill=False):
    """A rectangular surround (window or sign), open at the back."""
    c = c if m.lod == 0 else 0
    verts = f.rect(u0, u1, z0, z1, d0)
    faces, base = [], 0
    if c:
        verts += f.rect(u0, u1, z0, z1, d1 - c) + f.rect(u0 + c, u1 - c, z0 + c, z1 - c, d1)
        faces = band(0, 4) + band(4, 8)
        base = 8
    else:
        verts += f.rect(u0, u1, z0, z1, d1)
        faces = band(0, 4)
        base = 4
    k = len(verts)
    verts += f.rect(u0 + border, u1 - border, z0 + border, z1 - border, d1)
    verts += f.rect(u0 + border, u1 - border, z0 + border, z1 - border, d0)
    faces += band(base, k)                    # flat front
    faces += band(k, k + 4)                   # reveal
    if sill:                                   # the outer underside is buried in the sill
        del faces[0]
    add(m, verts, faces, colour, thickness=min(border, d1 - d0))


def decal(m, f, points, d, colour, kind="toy"):
    """A flat polygon [(u, z)] counter-clockwise, for glazing and painted shapes."""
    add(m, [f.p(u, z, d) for u, z in points], [tuple(range(len(points)))], colour, kind)


def pane(m, f, u0, u1, z0, z1, d, colour="window", kind="toy"):
    decal(m, f, [(u0, z0), (u1, z0), (u1, z1), (u0, z1)], d, colour, kind)


def disc(m, f, cu, cz, r, d, colour, n=6, squash=1.0):
    decal(m, f, [(cu + r * math.cos(math.tau * i / n), cz + r * squash * math.sin(math.tau * i / n)) for i in range(n)],
          d, colour)


def paint(m, f, a, b, width, d, colour, kind="toy"):
    """A painted line: one flat quad, lengthened by half its width so that corners close."""
    du, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(du, dz)
    du, dz, h = du / length * width / 2, dz / length * width / 2, width / 2
    decal(m, f, [(a[0] - du + dz, a[1] - dz - du), (b[0] + du + dz, b[1] + dz - du),
                 (b[0] + du - dz, b[1] + dz + du), (a[0] - du - dz, a[1] - dz + du)], d, colour, kind)


def simplified(line, tolerance):
    """Drops the corner points that move a polyline by less than `tolerance` (lettering at LOD1)."""
    pts = [Vector(p) for p in line]
    while len(pts) > 3:
        def off(i):
            a, b, p = pts[i - 1], pts[i + 1], pts[i]
            ab = b - a
            return (p - a).length if ab.length < 1e-6 else abs(ab.x * (p.y - a.y) - ab.y * (p.x - a.x)) / ab.length
        best = min(range(1, len(pts) - 1), key=off)
        if off(best) > tolerance:
            break
        del pts[best]
    return pts


def words(m, f, text, height, stroke_w, cu, cz, colour, d, fit=None):
    """Centred lettering in the bus's stroke font, as flat mitred polygons."""
    if fit:
        k = min(1.0, fit / font.text_width(text, height, stroke_w))
        height, stroke_w = height * k, stroke_w * k
    for number, line in enumerate(font.strokes(text, height, stroke_w)):
        if m.lod:
            line = simplified(line, height * 0.14)
        left, right, closed = font.ribbon(line, stroke_w)
        n, lift = len(left), d + 0.0004 * (number % 4)
        verts = [f.p(cu + p.x, cz + p.y, lift) for p in left] + [f.p(cu + p.x, cz + p.y, lift) for p in right]
        faces = [(n + i, n + (i + 1) % n, (i + 1) % n, i) for i in range(n if closed else n - 1)]
        add(m, verts, faces, colour)


def stroke(m, f, a, b, width, d0, d1, colour, ends=True):
    """A thick line a->b in the wall plane, raised from d0 to d1 (muntins, slats)."""
    du, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(du, dz)
    du, dz = du / length, dz / length
    h = width / 2
    a = (a[0] - du * h, a[1] - dz * h)
    b = (b[0] + du * h, b[1] + dz * h)
    pts = [(a[0] + dz * h, a[1] - du * h), (b[0] + dz * h, b[1] - du * h),
           (b[0] - dz * h, b[1] + du * h), (a[0] - dz * h, a[1] + du * h)]
    verts = [f.p(u, z, d0) for u, z in pts] + [f.p(u, z, d1) for u, z in pts]
    add(m, verts, [q for i, q in enumerate(band(0, 4)) if ends or i in (0, 2)] + [(4, 5, 6, 7)], colour,
        thickness=min(width, d1 - d0))


def puff(m, f, outline, d0, d1, colour, inner=None, shrink=0.62, open_bottom=True, face=None):
    """A soft rounded solid against a wall plane: the outline at the back, again as a shoulder, then a smaller front
    cap.  outline is counter-clockwise; with open_bottom the underside behind its first edge is not built.
    face = a second colour for the front cap, so the rounding still reads where the light is flat."""
    n = len(outline)
    cu, cz = sum(p[0] for p in outline) / n, sum(p[1] for p in outline) / n
    inner = inner or [(cu + (u - cu) * shrink, cz + (z - cz) * shrink) for u, z in outline]
    shoulder = d0 + (d1 - d0) * 0.6
    verts = ([f.p(u, z, d0) for u, z in outline] + [f.p(u, z, shoulder) for u, z in outline]
             + [f.p(u, z, d1) for u, z in inner])
    faces = [(a + i, a + (i + 1) % n, a + n + (i + 1) % n, a + n + i)
             for a in (0, n) for i in range(1 if open_bottom and a == 0 else 0, n)]
    cap = tuple(range(2 * n, 3 * n))
    add(m, verts, faces + ([] if face else [cap]), colour, smooth=True, thickness=abs(d1 - d0))
    if face:
        add(m, verts[2 * n:], [tuple(range(n))], face)


def tier(m, cu, z0, z1, r, depth, colour, back=-0.44, n=5, drip=0.0, top=True):
    """The front half of a round thing in a shop window (cake tiers, flower buckets, plant pots)."""
    f = FRONT
    ring = [(cu - r * math.cos(math.pi * i / n), back + depth * math.sin(math.pi * i / n)) for i in range(n + 1)]
    low = [f.p(u, z0 - (drip if i % 2 else 0), d) for i, (u, d) in enumerate(ring)]
    high = [f.p(u, z1, d) for u, d in ring]
    add(m, low + high, [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)], colour, smooth=True, thickness=z1 - z0)
    if top:                                    # not built where something sits on it
        add(m, high, [tuple(range(n + 1))], colour)


def bar_x(m, profile, x0, x1, colour, caps=True, smooth=False, skip=()):
    """A (y, z) profile, counter-clockwise seen from +X, extruded along X with square ends so bays butt together."""
    n = len(profile)
    verts = [(x0, y, z) for y, z in profile] + [(x1, y, z) for y, z in profile]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n) if i not in skip]
    if caps:
        faces += [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    add(m, verts, faces, colour, smooth=smooth)


def extrude_y(m, profile, y_front, y_back, colour, back=False, skip=(), kind="toy"):
    """An (x, z) profile, counter-clockwise seen from the front, extruded from y_front back to y_back."""
    n = len(profile)
    verts = [(x, y_front, z) for x, z in profile] + [(x, y_back, z) for x, z in profile]
    faces = [(n + i, n + (i + 1) % n, (i + 1) % n, i) for i in range(n) if i not in skip]
    faces.append(tuple(range(n)))
    if back:
        faces.append(tuple(reversed(range(n, 2 * n))))
    add(m, verts, faces, colour, kind, thickness=abs(y_back - y_front))


def chamfer_rect(y0, y1, z0, z1, c):
    return [(y0 + c, z0), (y1 - c, z0), (y1, z0 + c), (y1, z1 - c), (y1 - c, z1), (y0 + c, z1), (y0, z1 - c), (y0, z0 + c)]


def prism_up(m, x, y, z0, h, r0, r1, colour, segments=6):
    """An upright tapered prism standing on something: a top, no bottom (chimney pots, roof vent)."""
    ring = [(math.cos(math.tau * i / segments), math.sin(math.tau * i / segments)) for i in range(segments)]
    verts = [(x + r0 * c, y + r0 * s_, z0) for c, s_ in ring] + [(x + r1 * c, y + r1 * s_, z0 + h) for c, s_ in ring]
    faces = [(i, (i + 1) % segments, segments + (i + 1) % segments, segments + i) for i in range(segments)]
    faces.append(tuple(range(segments, 2 * segments)))
    add(m, verts, faces, colour, thickness=min(2 * r1, h))


def stump(m, x, y, z0, w, d, h, colour):
    """A square block standing on something: four sides and a top."""
    ring = [(x - w / 2, y - d / 2), (x + w / 2, y - d / 2), (x + w / 2, y + d / 2), (x - w / 2, y + d / 2)]
    verts = [(px, py, z0) for px, py in ring] + [(px, py, z0 + h) for px, py in ring]
    faces = [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4, 5, 6, 7)]
    add(m, verts, faces, colour, thickness=min(w, d, h))


def ledge(m, f, u0, u1, z0, z1, d, colour="stone"):
    """A window ledge for the back and sides: front, top and underside only."""
    verts = f.rect(u0, u1, z0, z1, 0.0) + f.rect(u0, u1, z0, z1, d)
    add(m, verts, [(4, 5, 6, 7), (7, 6, 2, 3), (0, 1, 5, 4)], colour, thickness=min(z1 - z0, d))


def pipe(m, x, y, z0, z1, radius=0.055, colour="slate_dark", segments=6):
    """A drain pipe: an open-ended prism (its ends are buried in the gutter and the ground)."""
    ring = [(x + radius * math.cos(2 * math.pi * i / segments), y + radius * math.sin(2 * math.pi * i / segments))
            for i in range(segments)]
    verts = [(px, py, z0) for px, py in ring] + [(px, py, z1) for px, py in ring]
    faces = [(i, (i + 1) % segments, segments + (i + 1) % segments, segments + i) for i in range(segments)]
    add(m, verts, faces, colour, smooth=True, thickness=2 * radius)


def mark(m, label):
    table = SECTIONS.setdefault((V["key"], m.lod), {})
    table[label] = m.triangles() - sum(table.values())


# ---------------------------------------------------------------- the trade's own picture (sign, hanging sign, advert)
def emblem(m, f, cu, cz, s, d, detail=True, small=False):
    """A flat picture about 0.6 s wide and 0.3 s tall, centred on (cu, cz)."""
    def pts(seq):
        return [(cu + u * s, cz + z * s) for u, z in seq]

    if V["display"] == "bakery":
        decal(m, f, pts([(-0.28, -0.15), (0.28, -0.15), (0.31, -0.01), (0.23, 0.11), (0.09, 0.16), (-0.09, 0.16),
                         (-0.23, 0.11), (-0.31, -0.01)]), d, "ochre")
        if detail:
            for du in (-0.16, -0.02, 0.12):
                paint(m, f, (cu + du * s, cz - 0.01 * s), (cu + (du + 0.06) * s, cz + 0.1 * s), 0.04 * s, d + 0.004, "wood")
    elif V["display"] == "flowers":
        flowers = ((-0.19, -0.03, 0.11, "ochre"), (0.19, -0.03, 0.11, "ochre"), (0.0, 0.02, 0.16, "brick"))
        for du, dz, r, colour in flowers[2:] if small else flowers:
            decal(m, f, pts([(du + (r if i % 2 == 0 else r * 0.6) * math.cos(math.tau * i / 10),
                              dz + (r if i % 2 == 0 else r * 0.6) * math.sin(math.tau * i / 10)) for i in range(10)]),
                  d, colour)
        disc(m, f, cu, cz + 0.02 * s, 0.05 * s, d + 0.004, "window_lit")
    else:
        for u0, u1, z0, z1, colour in ((-0.3, 0.26, -0.15, -0.05, "slate"), (-0.24, 0.3, -0.05, 0.05, "brick"),
                                       (-0.27, 0.2, 0.05, 0.15, "leaf_dark")):
            decal(m, f, pts([(u0, z0), (u1, z0), (u1, z1), (u0, z1)]), d, colour)
            if detail:
                paint(m, f, (cu + (u0 + 0.07) * s, cz + z0 * s + 0.02 * s), (cu + (u0 + 0.07) * s, cz + z1 * s - 0.02 * s),
                      0.025 * s, d + 0.004, "cream")


# ---------------------------------------------------------------- windows
def window(m, f, cu, z0, w, h, front=False, cross=True, trim="cream", glint=True, header=False, sill=True,
           buried=False):
    """Oversized toy window: deep surround, glazing, muntins and a proud sill."""
    u0, u1, z1 = cu - w / 2, cu + w / 2, z0 + h
    border = 0.13 if front else 0.11
    frame(m, f, u0, u1, z0, z1, border, 0.0, 0.09, trim, c=0.022 if front and z0 < FLOOR2 else 0,
          sill=sill or buried)
    pane(m, f, u0 + border, u1 - border, z0 + border, z1 - border, 0.02, "window")
    if glint:                                  # the painted-toy reflection
        iu, iz = u0 + border, z1 - border
        decal(m, f, [(iu, iz - 0.62), (iu + 0.5, iz), (iu, iz)], 0.024, "glass")
    if cross:
        zt = z0 + h * 0.66
        if front and z0 < FLOOR2:              # raised where they are seen close
            stroke(m, f, (cu, z0 + border), (cu, z1 - border), 0.06, 0.02, 0.055, trim, ends=False)
            stroke(m, f, (u0 + border, zt), (u1 - border, zt), 0.06, 0.02, 0.056, trim, ends=False)
        else:
            paint(m, f, (cu, z0 + border), (cu, z1 - border), 0.06, 0.04, trim)
            paint(m, f, (u0 + border, zt), (u1 - border, zt), 0.06, 0.042, trim)
    if sill:
        slab(m, f, u0 - 0.08, u1 + 0.08, z0 - 0.1, z0 + 0.02, 0.0, 0.15 if front else 0.095, "stone", c=0)
    if header:
        slab(m, f, u0 - 0.05, u1 + 0.05, z1, z1 + 0.16, 0.0, 0.11, "stone", c=0)


def shutters(m, f, cu, z0, w, h):
    for side in (-1, 1):
        a = cu + side * (w / 2 + 0.03)
        b = cu + side * (w / 2 + 0.43)
        u0, u1 = min(a, b), max(a, b)
        slab(m, f, u0, u1, z0, z0 + h, 0.0, 0.06, V["shutter"], c=0, hide="T" + ("L" if side > 0 else "R"))
        pane(m, f, u0 + 0.07, u1 - 0.07, z0 + h * 0.62, z0 + h * 0.62 + 0.09, 0.063, V["shutter_bar"])


def flower_box(m, f, cu, z0, w):
    slab(m, f, cu - w / 2, cu + w / 2, z0 - 0.34, z0 - 0.09, 0.0, 0.25, "wood", c=0.02)
    base = z0 - 0.09
    hump = [(-0.64, 0.0), (0.64, 0.0), (0.6, 0.16), (0.44, 0.25), (0.23, 0.13), (0.0, 0.23), (-0.24, 0.12),
            (-0.46, 0.25)]
    extrude_y(m, [(cu + du, base + dz) for du, dz in hump], -WALL_Y - 0.21, -WALL_Y - 0.05, "leaf", skip=(0,))
    blooms = {"bakery": ("paper", "ochre"), "flowers": ("paper", "brick"), "books": ("window_lit", "paper")}[V["display"]]
    for i, (du, dz) in enumerate(((-0.42, 0.14), (0.02, 0.1), (0.43, 0.15))):
        disc(m, f, cu + du, base + dz, 0.075, 0.215, blooms[i % 2])


# ---------------------------------------------------------------- the bay
def corner(m, f, u0, u1, inner, z0, z1, d):
    """A corner strip: chamfered towards the wall face, square on the party line."""
    c = 0.03 if m.lod == 0 else 0
    a, b = inner if c else (u0, u1)
    verts = [f.p(u0, z0, 0), f.p(u0, z0, d - c if a > u0 else d), f.p(a, z0, d), f.p(b, z0, d),
             f.p(u1, z0, d - c if b < u1 else d), f.p(u1, z0, 0)]
    verts += [v + Vector((0, 0, z1 - z0)) for v in verts]
    add(m, verts, [(i, i + 1, i + 7, i + 6) for i in range(5)], "stone", thickness=d)


def walls(m):
    wall = V["wall"]
    m.box((2 * WALL_X, 2 * WALL_Y, EAVE - SEAM_Z), (0, 0, (SEAM_Z + EAVE) / 2), wall, bevel=0)
    inner = -2.45                              # the shop is 45 cm deep behind the front
    m.box((2 * WALL_X, WALL_Y - inner, SEAM_Z), (0, (WALL_Y + inner) / 2, SEAM_Z / 2), wall, bevel=0)
    for side in (-1, 1):                       # the side walls run on to the front face at street level
        x = side * WALL_X
        ys = (-WALL_Y, inner) if side > 0 else (inner, -WALL_Y)
        add(m, [(x, ys[0], 0), (x, ys[1], 0), (x, ys[1], SEAM_Z), (x, ys[0], SEAM_Z)], [(0, 1, 2, 3)], wall)
    # corner strips: close the 9 m face on all four corners, up to the party line
    for f in (FRONT, BACK):
        for side in (-1, 1):                   # the outer face stays square so neighbouring bays butt together
            u0, u1 = sorted((side * 4.15, side * HALF))
            corner(m, f, u0, u1, (u0 + 0.03 if side > 0 else u0, u1 - 0.03 if side < 0 else u1), 0.0, 9.272, 0.11)
    for side in (-1, 1):                       # plinth blocks under the front strips
        u0, u1 = sorted((side * 4.08, side * (HALF - 0.004)))
        slab(m, FRONT, u0, u1, 0.0, 0.42, 0.1, 0.15, "stone_dark", c=0.02, hide="B" + ("R" if side > 0 else "L"))
    bar_x(m, chamfer_rect(-3.07, 3.07, 3.44, 3.62, 0.035), -HALF, HALF, "stone")
    bar_x(m, chamfer_rect(-3.09, 3.09, 9.27, 9.52, 0.05), -HALF, HALF, "cream")


def shopfront(m):
    f = FRONT
    colour = V["shop"]
    # piers, stall risers and fascia around the openings: their sides are the 45 cm reveals.
    # The piers run 7 cm up over the fascia (1 mm proud of it) so that no slit or line is left at the joint.
    for u0, u1, outer in ((-WALL_X, -3.95, "L"), (-1.27, -1.05, ""), (0.25, 0.47, ""), (2.47, 2.92, ""),
                          (3.94, WALL_X, "R")):
        slab(m, f, u0, u1, 0.0, 2.52, -0.45, 0.001, colour, c=0.025, hide="BT" + outer)
    slab(m, f, -WALL_X, WALL_X, 2.45, SEAM_Z, -0.45, 0.0, colour, c=0.025, hide="TLR")
    for u0, u1 in ((-3.95, -1.27), (0.47, 2.47)):
        pane(m, f, u0, u1, 0.0, 0.62, -0.02, colour)
        slab(m, f, u0 + 0.14, u1 - 0.14, 0.12, 0.46, -0.02, 0.02, V["shop_light"], c=0)   # raised panel
        slab(m, f, u0, u1, 0.58, 0.66, -0.15, 0.07, "cream", c=0.02)                      # sill
        frame(m, f, u0, u1, 0.62, 2.45, 0.09, -0.19, -0.09, "cream", c=0.02)
        stroke(m, f, (u0 + 0.06, 2.0), (u1 - 0.06, 2.0), 0.06, -0.15, -0.105, "cream", ends=False)
        pane(m, f, u0 + 0.09, u1 - 0.09, 2.0, 2.36, -0.15, "glass", kind="glass")        # transom
        paint(m, f, (u0 + 0.17, 1.79), (u0 + 0.33, 1.95), 0.075, -0.15, "glass", "glass")  # short double shine, high
        paint(m, f, (u0 + 0.31, 1.79), (u0 + 0.40, 1.88), 0.038, -0.15, "glass", "glass")
        pane(m, f, u0, u1, 0.62, 2.45, -0.445, "wood_dark")                              # dark interior, light goods
    mark(m, "shopfront")
    {"bakery": bakery_display, "flowers": flower_display, "books": book_display}[V["display"]](m)
    mark(m, "display")


def bakery_display(m):
    f = FRONT

    def loaf(cu, z, w, h, crust, face, cut):
        """A round-shouldered loaf, smooth shaded: darker sides and foot, a lighter crown with three cuts."""
        profile = ((0.0, -0.22), (0.38, -0.17), (0.78, -0.20), (1.0, -0.30))          # (height share, depth)
        ends = ((-0.5, 0.34), (-0.44, 0.72), (-0.28, 1.0), (0.28, 1.0), (0.44, 0.72), (0.5, 0.34))  # (width, size)
        verts = [f.p(cu + x * w, z + v * h * k, d - (1.0 - k) * 0.09) for x, k in ends for v, d in profile]
        quads = {crust: [], face: []}
        for i in range(5):
            for j in range(3):
                a = i * 4 + j
                quads[face if 0 < i < 4 and j else crust].append((a, a + 4, a + 5, a + 1))
        quads[crust] += [(0, 1, 2, 3), (23, 22, 21, 20)]                              # the two ends
        for colour, faces in quads.items():
            used = sorted({i for quad in faces for i in quad})
            add(m, [verts[i] for i in used], [tuple(used.index(i) for i in quad) for quad in faces], colour,
                smooth=True, thickness=h)
        for du in (-0.2, -0.04, 0.12):                                                 # cuts across the crown
            low, high = 0.46, 0.75
            depth = [-0.17 - 0.03 * (v - 0.38) / 0.4 + 0.006 for v in (low, high)]
            add(m, [f.p(cu + (du - 0.03) * w, z + low * h, depth[0]), f.p(cu + (du + 0.04) * w, z + low * h, depth[0]),
                    f.p(cu + (du + 0.13) * w, z + high * h, depth[1]), f.p(cu + (du + 0.06) * w, z + high * h, depth[1])],
                [(0, 1, 2, 3)], cut, thickness=h)

    slab(m, f, -3.86, -1.36, 1.26, 1.33, -0.445, -0.17, "cream", c=0)                    # shelf
    stroke(m, f, (-2.61, 0.71), (-2.61, 1.97), 0.06, -0.15, -0.107, "cream", ends=False)
    loaf(-3.27, 1.33, 0.58, 0.37, "wood", "ochre", "wood")
    loaf(-1.98, 1.33, 0.62, 0.33, "wood_dark", "wood", "wood_dark")
    loaf(-3.3, 0.66, 0.6, 0.41, "wood_dark", "wood", "wood_dark")
    loaf(-2.27, 0.66, 0.54, 0.39, "wood", "ochre", "wood")
    loaf(-1.66, 0.66, 0.5, 0.34, "wood", "ochre", "wood")
    # baguettes leaning in a basket (their front stays behind the basket's)
    for i, (du, lean) in enumerate(((0.78, -0.16), (0.96, 0.02), (1.14, 0.17))):
        base, length, r = 0.84, 0.84 + 0.09 * (i % 2), 0.082

        def along(x, t, du=du, lean=lean, base=base):
            return du + x + lean * t, base + t

        shape = [(-0.6 * r, 0), (0.6 * r, 0), (r, length - 0.11), (0.62 * r, length - 0.025), (0, length),
                 (-0.62 * r, length - 0.025), (-r, length - 0.11)]
        core = [(x * 0.62, min(t, length - 0.06)) for x, t in shape]
        front = -0.205 + 0.008 * i
        puff(m, f, [along(x, t) for x, t in shape], front - 0.12, front, "wood",
             inner=[along(x, t) for x, t in core], face="ochre")
        for t in (0.26, 0.44, 0.62):
            paint(m, f, along(-0.038, t), along(0.038, t + 0.09), 0.032, front + 0.004, "wood")
    slab(m, f, 0.6, 1.34, 0.66, 0.99, -0.44, -0.17, "wood", c=0)                         # basket
    pane(m, f, 0.64, 1.30, 0.86, 0.92, -0.166, "wood_dark")
    # a three tier cake on a stand
    cu = 1.93
    tier(m, cu, 0.66, 0.77, 0.09, 0.08, "metal", top=False)
    tier(m, cu, 0.77, 0.82, 0.39, 0.27, "metal")
    for z0, z1, r in ((0.82, 1.04, 0.33), (1.10, 1.27, 0.23), (1.33, 1.46, 0.14)):
        tier(m, cu, z0, z1, r, r * 0.76, "paper", top=False)
        tier(m, cu, z1 - 0.005, z1 + 0.06, r + 0.012, r * 0.76 + 0.012, "brick", drip=0.045)
    for du in (-0.085, 0.09):
        paint(m, f, (cu + du, 1.515), (cu + du, 1.615), 0.03, -0.37, "cream")            # candles
        disc(m, f, cu + du, 1.665, 0.03, -0.37, "window_lit", n=4)
    disc(m, f, cu, 1.565, 0.06, -0.34, "brick_dark")                                     # the cherry


def flower_display(m):
    f = FRONT

    def bunch(cu, z0, w, h, bucket, petals):
        tier(m, cu, z0, z0 + 0.32, w * 0.34, 0.2, bucket, n=4)
        outline = [(cu + u * w, z0 + 0.3 + v * h) for u, v in ((-0.3, 0), (0.3, 0), (0.52, 0.45), (0.24, 0.92),
                                                               (-0.26, 0.96), (-0.52, 0.42))]
        puff(m, f, outline, -0.38, -0.25, "leaf")
        for (du, dz), colour in zip(((-0.24, 0.45), (0.14, 0.8), (0.22, 0.3)), petals):
            u, z = cu + du * w, z0 + 0.3 + dz * h
            disc(m, f, u, z, 0.09, -0.235, colour)
            disc(m, f, u, z, 0.03, -0.231, "window_lit" if colour != "window_lit" else "wood", n=4)

    slab(m, f, -3.86, -1.36, 1.28, 1.34, -0.445, -0.19, "cream", c=0)
    bunch(-3.42, 0.66, 0.6, 0.34, "metal", ("brick", "paper", "brick", "brick"))
    bunch(-2.66, 0.66, 0.6, 0.38, "window_dark", ("ochre", "window_lit", "ochre", "ochre"))
    bunch(-1.82, 0.66, 0.66, 0.34, "metal", ("paper", "paper", "brick", "paper"))
    bunch(-3.0, 1.34, 0.56, 0.3, "stone", ("paper", "window_lit", "paper", "paper"))
    bunch(-2.02, 1.34, 0.56, 0.34, "brick", ("brick", "ochre", "brick", "brick"))
    bunch(0.98, 0.66, 0.72, 0.72, "slate", ("ochre", "paper", "ochre", "ochre"))
    bunch(1.96, 0.66, 0.72, 0.5, "metal", ("brick", "brick", "paper", "brick"))


def book_display(m):
    f = FRONT
    colours = ("brick", "slate", "ochre", "leaf_dark", "dusty_blue", "cream", "brick", "leaf", "stone")
    for row, z0 in enumerate((0.66, 1.36)):
        slab(m, f, -3.86, -1.36, z0 - 0.05, z0, -0.445, -0.18, "wood", c=0)
        u, i = -3.78 + row * 0.12, row * 3
        while u < -1.66:
            w, h = (0.15, 0.2, 0.17, 0.23)[i % 4], (0.48, 0.56, 0.42, 0.52, 0.46)[i % 5]
            slab(m, f, u, u + w, z0, z0 + h, -0.42, -0.22, colours[i % len(colours)], c=0, hide="B")
            pane(m, f, u + 0.03, u + w - 0.03, z0 + h * 0.68, z0 + h * 0.8, -0.216, "paper")
            u += w + 0.015 if i % 5 != 4 else w + 0.13
            i += 1
    for i, (u0, u1, colour) in enumerate(((0.66, 1.36, "slate"), (0.72, 1.3, "brick"), (0.64, 1.24, "leaf_dark"),
                                          (0.76, 1.32, "ochre"))):
        slab(m, f, u0, u1, 0.66 + i * 0.13, 0.66 + (i + 1) * 0.13, -0.42, -0.2 - 0.008 * i, colour, c=0, hide="B")
        pane(m, f, u1 - 0.09, u1 - 0.02, 0.675 + i * 0.13, 0.775 + i * 0.13, -0.196 - 0.008 * i, "paper")
    # an open book on a lectern and a globe
    slab(m, f, 0.95, 1.05, 1.18, 1.42, -0.4, -0.3, "wood", c=0, hide="B")
    decal(m, f, [(1.0, 1.4), (1.36, 1.47), (1.36, 1.84), (1.0, 1.76)], -0.25, "paper")
    decal(m, f, [(1.0, 1.76), (0.64, 1.84), (0.64, 1.47), (1.0, 1.4)], -0.25, "paper")
    for side in (-1, 1):
        for z in (1.55, 1.65):
            paint(m, f, (1.0 + side * 0.07, z), (1.0 + side * 0.29, z + 0.04), 0.03, -0.246, "stone_dark")
    tier(m, 1.95, 0.66, 0.72, 0.2, 0.16, "wood_dark")
    tier(m, 1.95, 0.72, 0.98, 0.04, 0.05, "wood_dark")
    globe = [(1.95 + 0.33 * math.cos(math.tau * (i + 0.5) / 9), 1.3 + 0.33 * math.sin(math.tau * (i + 0.5) / 9))
             for i in range(9)]
    puff(m, f, globe, -0.38, -0.18, "window", shrink=0.68, open_bottom=False)
    decal(m, f, [(1.8, 1.3), (1.93, 1.24), (2.0, 1.36), (1.9, 1.47), (1.82, 1.42)], -0.175, "leaf")
    decal(m, f, [(2.02, 1.18), (2.11, 1.2), (2.12, 1.3), (2.04, 1.27)], -0.175, "leaf")


def doors(m):
    """The shop door, the flats' own door with its hood and number, and the lantern."""
    f = FRONT
    # shop door, 1.1 x 2.2 m, set back in its reveal
    slab(m, f, -1.05, -0.95, 0.0, 2.29, -0.3, -0.099, "cream", c=0.02, hide="BTL")
    slab(m, f, 0.15, 0.25, 0.0, 2.29, -0.3, -0.099, "cream", c=0.02, hide="BTR")
    slab(m, f, -1.05, 0.25, 2.25, 2.45, -0.3, -0.1, "cream", c=0.02, hide="TLR")
    pane(m, f, -0.95, 0.15, 0.05, 2.25, -0.24, V["door"])
    frame(m, f, -0.82, 0.02, 0.92, 2.1, 0.07, -0.24, -0.19, "cream", c=0.015)
    pane(m, f, -0.75, -0.05, 0.99, 2.03, -0.225, "window")
    paint(m, f, (-0.66, 1.66), (-0.45, 1.91), 0.08, -0.222, "glass")
    paint(m, f, (-0.49, 1.66), (-0.36, 1.81), 0.035, -0.222, "glass")
    slab(m, f, -0.8, 0.0, 0.2, 0.68, -0.24, -0.2, V["door_panel"], c=0)
    slab(m, f, -0.05, 0.02, 0.72, 0.88, -0.24, -0.15, "metal", c=0.015)
    slab(m, f, -1.05, 0.25, 0.0, 0.06, -0.45, 0.1, "stone_dark", c=0, hide="B")            # step
    # the flats' own door, fanlight and hood
    slab(m, f, 2.92, 3.94, 2.28, 2.45, -0.3, -0.06, "cream", c=0.02, hide="TLR")
    slab(m, f, 2.92, 3.02, 0.0, 2.32, -0.3, -0.059, "cream", c=0.02, hide="BTL")
    slab(m, f, 3.84, 3.94, 0.0, 2.32, -0.3, -0.059, "cream", c=0.02, hide="BTR")
    pane(m, f, 3.02, 3.84, 0.05, 2.28, -0.22, V["door_panel"])
    for z0, z1 in ((0.25, 0.95), (1.1, 1.65)):
        pane(m, f, 3.14, 3.72, z0, z1, -0.215, V["door"])
    pane(m, f, 3.16, 3.70, 1.83, 2.14, -0.215, "window")
    slab(m, f, 3.68, 3.76, 1.0, 1.1, -0.22, -0.13, "metal", c=0.015)
    slab(m, f, 2.92, 3.94, 0.0, 0.07, -0.45, 0.14, "stone_dark", c=0, hide="B")
    bar_x(m, [(-WALL_Y - 0.42, 2.44), (-WALL_Y, 2.44), (-WALL_Y, 2.66), (-WALL_Y - 0.42, 2.5)], 2.86, 4.0, "slate")
    # house number plate above the hood
    slab(m, f, 3.16, 3.70, 2.78, 3.2, 0.0, 0.04, "cream", c=0)
    words(m, f, V["number"], 0.28, 0.05, 3.43, 2.99, "ink", 0.043)
    # lantern beside the door
    slab(m, f, 2.6, 2.8, 1.82, 2.12, 0.0, 0.14, "lamp", c=0.04, kind="glow")
    slab(m, f, 2.57, 2.83, 2.12, 2.19, 0.0, 0.17, "slate_dark", c=0)
    mark(m, "doors")


def awning(m):
    u0, u1, count = -4.1, 2.72, 9
    step = (u1 - u0) / count
    y0, y1 = -WALL_Y, -WALL_Y - 0.96
    for i in range(count):
        a, b = u0 + i * step, u0 + (i + 1) * step
        colour = V["awning_2"] if i % 2 else V["awning"]
        top = [(a, y0, 2.81), (a, y1, 2.52), (b, y1, 2.52), (b, y0, 2.81)]
        low = [(a, y0, 2.74), (a, y1, 2.45), (b, y1, 2.45), (b, y0, 2.74)]
        add(m, top, [(0, 1, 2, 3)], colour, thickness=0.07)
        add(m, low, [(3, 2, 1, 0)], colour)
        extrude_y(m, [(a, 2.33), ((a + b) / 2, 2.23), (b, 2.33), (b, 2.52), (a, 2.52)],
                  y1 - 0.035, y1, colour, back=True, skip=(3,))
        if i == 0:
            add(m, [low[0], low[1], top[1], top[0]], [(0, 1, 2, 3)], colour)
        if i == count - 1:
            add(m, [low[3], low[2], top[2], top[3]], [(3, 2, 1, 0)], colour)
    mark(m, "awning")


def signs(m):
    f = FRONT
    u0, u1 = -3.45, 1.95
    pane(m, f, u0 + 0.05, u1 - 0.05, 2.89, 3.39, 0.045, "cream")
    frame(m, f, u0, u1, 2.84, 3.44, 0.07, 0.0, 0.085, V["sign_frame"], c=0.02)
    words(m, f, V["sign"], 0.36, 0.072, (u0 + u1) / 2, 3.14, V["ink"], 0.052, fit=3.3)
    for cu in (u0 + 0.55, u1 - 0.55):
        emblem(m, f, cu, 3.14, 1.0, 0.052)
    # hanging sign on the corner strip
    x = -4.3
    m.box((0.05, 0.85, 0.05), (x, -3.38, 4.62), "slate_dark", bevel=0)
    m.box((0.03, 0.09, 0.16), (x, -3.46, 4.53), "slate_dark", bevel=0)
    m.cylinder(0.36, 0.07, (x, -3.46, 4.11), V["shop"], axis="X", segments=10, bevel=0)
    for side in (-1, 1):
        face = Face((x + side * 0.035, -3.46, 0), (0, side, 0), (side, 0, 0))
        disc(m, face, 0.0, 4.11, 0.29, 0.003, "cream", n=10)
        emblem(m, face, 0.0, 4.11, 0.72 if V["display"] != "flowers" else 1.3, 0.007, detail=False, small=True)
    mark(m, "signs")


def upper_front(m):
    w, h = 1.5, 1.78
    for cu in (-2.72, 0.0, 2.72):
        window(m, FRONT, cu, FLOOR1 + 0.78, w, h, front=True, header=True)
        flower_box(m, FRONT, cu, FLOOR1 + 0.78, 1.36)
        window(m, FRONT, cu, FLOOR2 + 0.62, w, h, front=True)
        shutters(m, FRONT, cu, FLOOR2 + 0.62, w, h)
    mark(m, "front_windows")


def advert(m, f, detail=True):
    """A painted wall advertisement: the one large feature of each gable side."""
    u0, u1, z0, z1 = -1.95, 1.95, 4.2, 8.75
    if m.lod == 0:
        pane(m, f, u0 + 0.14, u1 - 0.14, z0 + 0.14, z1 - 0.14, 0.014, "cream")
        frame(m, f, u0, u1, z0, z1, 0.14, 0.0, 0.03, V["shop"], c=0)
    else:
        pane(m, f, u0, u1, z0, z1, 0.008, V["shop"])
        pane(m, f, u0 + 0.14, u1 - 0.14, z0 + 0.14, z1 - 0.14, 0.014, "cream")
    pane(m, f, u0 + 0.14, u1 - 0.14, z0 + 0.14, z0 + 1.05, 0.02, V["shop"])
    words(m, f, V["sign"], 0.58, 0.13, 0.0, 7.95, V["ink"], 0.022, fit=3.25)
    disc(m, f, 0.0, 6.42, 1.08, 0.018, "window_lit", n=10 if detail else 8, squash=0.92)
    emblem(m, f, 0.0, 6.42, 4.4, 0.024, detail=detail)
    words(m, f, V["number"], 0.55, 0.11, 0.0, z0 + 0.6, "cream", 0.026)


def sides(m):
    for f, mirror in ((RIGHT, 1), (LEFT, -1)):
        advert(m, f)
        window(m, f, 0.55 * mirror, 1.15, 1.2, 1.3, front=False, glint=True)
        slab(m, f, -WALL_Y, WALL_Y, 0.0, 0.42, 0.0, 0.05, "stone_dark", c=0.02, hide="BLR")
        # meter cupboard and vent
        slab(m, f, -1.75 * mirror - 0.34, -1.75 * mirror + 0.34, 0.75, 1.55, 0.0, 0.09, "metal", c=0)
        pane(m, f, -1.75 * mirror - 0.22, -1.75 * mirror + 0.22, 1.15, 1.25, 0.093, "slate_dark")
    pipe(m, 4.44, 2.3, 0.0, 9.35, radius=0.052)
    mark(m, "sides")


STAIR = [(-0.75, 4.15), (0.75, 4.15), (0.75, 8.3), (0.55, 8.78), (0.0, 9.02), (-0.55, 8.78), (-0.75, 8.3)]
STAIR_GLASS = [(u * 0.82, 4.29 + (z - 4.15) * 0.955) for u, z in STAIR]


def stair_window(m, f):
    """The tall arched window of the stairwell, with the flight of stairs behind it."""
    n = len(STAIR)
    verts = ([f.p(u, z, 0.0) for u, z in STAIR] + [f.p(u, z, 0.09) for u, z in STAIR]
             + [f.p(u, z, 0.09) for u, z in STAIR_GLASS] + [f.p(u, z, 0.02) for u, z in STAIR_GLASS])
    faces = [(a + i, a + (i + 1) % n, a + n + (i + 1) % n, a + n + i) for a in (0, n, 2 * n) for i in range(n)]
    add(m, verts, faces, "cream", thickness=0.09)
    decal(m, f, STAIR_GLASS, 0.02, "window")
    for i in range(5):
        pane(m, f, -0.6 + i * 0.24, -0.36 + i * 0.24, 4.75 + i * 0.22, 5.15 + i * 0.44, 0.024, "window_dark")
    paint(m, f, (-0.6, 5.5), (0.6, 7.6), 0.07, 0.027, "window_dark")                   # the handrail above the flight
    for z in (5.45, 6.7, 7.95):
        paint(m, f, (-0.58, z), (0.58, z), 0.08, 0.05, "cream")
    paint(m, f, (0.0, 4.33), (0.0, 8.72), 0.06, 0.047, "cream")
    ledge(m, f, -0.85, 0.85, 4.04, 4.16, 0.13)


def back(m):
    f = BACK
    for cu in (-2.7, 2.7):
        for z0 in (FLOOR1 + 0.82, FLOOR2 + 0.68):
            window(m, f, cu, z0, 1.4, 1.65, cross=True, glint=False, sill=False, buried=True)
            ledge(m, f, cu - 0.78, cu + 0.78, z0 - 0.09, z0 + 0.01, 0.12)
    stair_window(m, f)
    window(m, f, -1.9, 1.05, 1.7, 1.35, front=False, glint=True)
    # back door, hood and step
    slab(m, f, 0.55, 1.95, 2.25, 2.4, 0.0, 0.08, "cream", c=0)
    slab(m, f, 0.55, 0.68, 0.0, 2.25, 0.0, 0.08, "cream", c=0, hide="BT")
    slab(m, f, 1.82, 1.95, 0.0, 2.25, 0.0, 0.08, "cream", c=0, hide="BT")
    pane(m, f, 0.68, 1.82, 0.05, 2.25, 0.045, V["shop"])
    pane(m, f, 0.92, 1.58, 1.45, 1.95, 0.05, "window")
    slab(m, f, 1.62, 1.72, 1.0, 1.12, 0.045, 0.1, "metal", c=0)
    slab(m, f, 0.45, 2.05, 0.0, 0.09, 0.0, 0.4, "stone_dark", c=0, hide="B")
    bar_x(m, [(WALL_Y, 2.5), (WALL_Y + 0.5, 2.5), (WALL_Y + 0.5, 2.56), (WALL_Y, 2.76)], -2.1, -0.4, "slate")
    # a wheelie bin, inside the bay
    for u, colour in ((3.4, "slate"),):
        stump(m, -u, 3.25, 0.0, 0.56, 0.6, 0.95, colour)
        stump(m, -u, 3.26, 0.95, 0.62, 0.68, 0.09, "slate_dark")
    pipe(m, 4.02, 3.08, 0.0, 9.35)
    mark(m, "back")


def front_pipe(m):
    pipe(m, 4.28, -3.1, 0.0, 9.5, radius=0.06)
    for z in (0.9, 6.2):
        stump(m, 4.28, -3.06, z - 0.035, 0.19, 0.16, 0.07, "slate")
    mark(m, "front_pipe")


# ---------------------------------------------------------------- rooflines
def slope_z(y):
    """Top surface of the eaves-to-street roof at y."""
    return EAVE_Z + ROOF_T + (RIDGE_Z - EAVE_Z) * (1 - abs(y) / EAVE_Y)


def chimney(m, x, y, z0, h, pots):
    stump(m, x, y, z0, 0.85, 0.55, h, "brick_dark")
    stump(m, x, y, z0 + h - 0.01, 1.0, 0.7, 0.14, "stone")
    for i in range(pots):
        prism_up(m, x + (i - (pots - 1) / 2) * 0.27, y, z0 + h + 0.12, 0.34, 0.095, 0.07, "brick")


def round_window(m, f, z, r):
    ring = [(r * math.cos(math.tau * i / 8), z + r * math.sin(math.tau * i / 8)) for i in range(8)]
    verts = [f.p(u, v, 0.0) for u, v in ring] + [f.p(u, v, 0.07) for u, v in ring]
    add(m, verts, [(i, (i + 1) % 8, 8 + (i + 1) % 8, 8 + i) for i in range(8)] + [tuple(range(8, 16))], "cream",
        thickness=0.07)
    decal(m, f, [(u * 0.7, z + (v - z) * 0.7) for u, v in ring], 0.074, "window")


def dormer_roof(m, x, yf, top):
    for s in (-1, 1):
        eave, peak = (x + s * 0.8, top - 0.1), (x, top + 0.42)
        extrude_y(m, ccw([eave, peak, (peak[0], peak[1] + 0.1), (eave[0], eave[1] + 0.1)]), yf - 0.14, -0.7,
                  V["roof_dark"])


def roof_eaves(m):
    rise = RIDGE_Z - EAVE_Z
    pitch = math.degrees(math.atan2(rise, EAVE_Y))
    # gable walls
    wall_z = EAVE_Z + rise * (1 - WALL_Y / EAVE_Y)
    profile = [(-WALL_Y, EAVE - 0.02), (WALL_Y, EAVE - 0.02), (WALL_Y, wall_z + 0.01), (0, RIDGE_Z + 0.01),
               (-WALL_Y, wall_z + 0.01)]
    bar_x(m, profile, -WALL_X, WALL_X, V["wall"], skip=(0,))
    for side in (-1, 1):                       # round loft window in each gable
        round_window(m, Face((side * WALL_X, 0, 0), (0, side, 0), (side, 0, 0)), 10.02, 0.36)
    # slabs and raised slate courses
    for s in (-1, 1):
        bar_x(m, ccw([(s * EAVE_Y, EAVE_Z), (0, RIDGE_Z), (0, RIDGE_Z + ROOF_T), (s * EAVE_Y, EAVE_Z + ROOF_T)]),
              -HALF, HALF, V["roof"])
        for k in (0.32, 0.66):
            ya, yb = s * EAVE_Y * (1 - k), s * EAVE_Y * (1 - k - 0.1)
            bar_x(m, ccw([(ya, slope_z(ya) - 0.005), (ya, slope_z(ya) + 0.05), (yb, slope_z(yb) - 0.005)]),
                  -HALF + 0.003, HALF - 0.003, V["roof_dark"])
        y0, y1 = s * EAVE_Y - 0.08, s * EAVE_Y + 0.08
        bar_x(m, [(y0 + 0.05, EAVE_Z - 0.03), (y1 - 0.05, EAVE_Z - 0.03), (y1, EAVE_Z + 0.12), (y0, EAVE_Z + 0.12)],
              -HALF + 0.004, HALF - 0.004, V["roof_dark"], caps=False)
    bar_x(m, chamfer_rect(-0.15, 0.15, RIDGE_Z + 0.04, RIDGE_Z + 0.22, 0.06), -HALF + 0.002, HALF - 0.002,
          "brick_dark")
    mark(m, "roof")
    for x, y, pots in ((-3.45, 0.75, 2), (3.4, 0.9, 1)):      # chimneys, seated in the back slope
        chimney(m, x, y, 10.45, 1.35, pots)
    mark(m, "chimneys")
    # dormer on the street side
    x, yf = -1.35, -2.42
    base = slope_z(yf) - 0.08
    top = 10.86
    profile = [(x - 0.62, base), (x + 0.62, base), (x + 0.62, top), (x, top + 0.4), (x - 0.62, top)]
    extrude_y(m, profile, yf, -0.9, "cream", skip=(0,))
    dormer_roof(m, x, yf, top)
    face = Face((x, yf, 0), (1, 0, 0), (0, -1, 0))
    frame(m, face, -0.42, 0.42, base + 0.16, top + 0.02, 0.08, 0.0, 0.07, V["shop"], c=0)
    pane(m, face, -0.34, 0.34, base + 0.24, top - 0.06, 0.02, "window")
    stroke(m, face, (0, base + 0.26), (0, top - 0.08), 0.05, 0.02, 0.05, V["shop"])
    # skylight
    y = -1.75
    m.box((0.95, 0.85, 0.1), (2.0, y, slope_z(y) + 0.02), "metal", bevel=0, pitch=pitch)
    n = Vector((0, -math.sin(math.radians(pitch)), math.cos(math.radians(pitch))))
    along = Vector((0, math.cos(math.radians(pitch)), math.sin(math.radians(pitch))))
    c = Vector((2.0, y, slope_z(y) + 0.02)) + n * 0.054
    add(m, [c + Vector((dx, 0, 0)) + along * dy for dx, dy in ((-0.38, -0.33), (0.38, -0.33), (0.38, 0.33), (-0.38, 0.33))],
        [(0, 1, 2, 3)], "window")
    mark(m, "roof_clutter")


def gable_slope_z(x):
    """Top surface of the street-gable roof at x."""
    return EAVE_Z + ROOF_T + (GABLE_Z - EAVE_Z) * (1 - abs(x) / HALF)


def roof_front_gable(m):
    for f in (FRONT, BACK):
        decal(m, f, [(-WALL_X, EAVE), (WALL_X, EAVE), (0, GABLE_Z + 0.02)], 0.0, V["wall"])
        round_window(m, f, 10.35, 0.46)
    for s in (-1, 1):
        profile = [(s * HALF, EAVE_Z), (0, GABLE_Z), (0, GABLE_Z + ROOF_T), (s * HALF, EAVE_Z + ROOF_T)]
        extrude_y(m, ccw(profile), -EAVE_Y, EAVE_Y, V["roof"], back=True)
        for k in (0.3, 0.64):                      # raised tile courses
            xa, xb = s * HALF * (1 - k), s * HALF * (1 - k - 0.07)
            course = ccw([(xa, gable_slope_z(xa) - 0.005), (xa, gable_slope_z(xa) + 0.06), (xb, gable_slope_z(xb) - 0.005)])
            extrude_y(m, course, -EAVE_Y + 0.02, EAVE_Y - 0.02, V["roof_dark"], back=True)
        for f in (FRONT, BACK):                    # cream bargeboards
            edge = ccw([(s * 4.36, EAVE_Z - 0.02), (0, GABLE_Z - 0.08), (0, GABLE_Z + 0.02), (s * HALF, EAVE_Z + 0.02)])
            n = len(edge)
            verts = [f.p(u, z, 0.0) for u, z in edge] + [f.p(u, z, 0.3) for u, z in edge]
            add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n, 2 * n))],
                "cream", thickness=0.1)
    ridge = [(-0.15, GABLE_Z + 0.06), (0.15, GABLE_Z + 0.06), (0.09, GABLE_Z + 0.24), (-0.09, GABLE_Z + 0.24)]
    extrude_y(m, ridge, -EAVE_Y - 0.01, EAVE_Y + 0.01, V["roof_dark"], back=True)
    mark(m, "roof")
    chimney(m, -2.3, 0.9, 10.1, 1.35, 2)
    chimney(m, 2.5, -0.7, 10.0, 1.3, 1)
    mark(m, "chimneys")


PARAPET = [(-4.4, 9.5), (4.4, 9.5), (4.4, 10.1), (2.7, 10.1), (2.7, 10.65), (1.35, 10.65), (1.35, 11.2),
           (-1.35, 11.2), (-1.35, 10.65), (-2.7, 10.65), (-2.7, 10.1), (-4.4, 10.1)]
COPINGS = [(-4.45, -2.66, 10.1), (-2.74, -1.31, 10.65), (-1.42, 1.42, 11.2), (1.31, 2.74, 10.65), (2.66, 4.45, 10.1)]


def flat_roof(m):
    add(m, [(-WALL_X, -WALL_Y, 9.53), (WALL_X, -WALL_Y, 9.53), (WALL_X, WALL_Y, 9.53), (-WALL_X, WALL_Y, 9.53)],
        [(0, 1, 2, 3)], V["roof"])
    extrude_y(m, PARAPET, -WALL_Y, -WALL_Y + 0.26, V["wall"], back=True, skip=(0,))     # stepped front parapet


def roof_parapet(m):
    flat_roof(m)
    for u0, u1, z in COPINGS:
        y0, y1 = -WALL_Y - 0.09, -WALL_Y + 0.32        # chamfered on the street side only
        bar_x(m, [(y0 + 0.04, z - 0.01), (y1, z - 0.01), (y1, z + 0.13), (y0 + 0.04, z + 0.13), (y0, z + 0.09),
                  (y0, z + 0.03)], u0, u1, "cream")
    round_window(m, FRONT, 10.4, 0.46)
    for x in (-WALL_X + 0.13, WALL_X - 0.13):
        stump(m, x, 0.0, 9.5, 0.26, 2 * WALL_Y - 0.5, 0.5, V["wall"])
        stump(m, x, 0.0, 10.0, 0.36, 2 * WALL_Y - 0.46, 0.1, "stone")
    stump(m, 0.0, WALL_Y - 0.13, 9.5, 2 * WALL_X, 0.26, 0.5, V["wall"])
    stump(m, 0.0, WALL_Y - 0.13, 10.0, 2 * WALL_X + 0.1, 0.36, 0.1, "stone")
    mark(m, "roof")
    chimney(m, -3.2, 1.2, 9.52, 1.35, 2)
    chimney(m, 3.1, 1.0, 9.52, 1.15, 1)
    mark(m, "chimneys")
    stump(m, -0.3, 0.7, 9.52, 1.5, 1.4, 1.0, "stone_dark")                              # roof hatch
    stump(m, -0.3, 0.7, 10.51, 1.7, 1.6, 0.12, "slate")
    prism_up(m, 1.5, 0.3, 9.52, 0.55, 0.18, 0.18, "metal")
    prism_up(m, 1.5, 0.3, 10.05, 0.18, 0.3, 0.06, "slate")
    mark(m, "roof_clutter")


ROOFS = {"eaves": roof_eaves, "front_gable": roof_front_gable, "parapet": roof_parapet}


# ---------------------------------------------------------------- lower levels of detail
def lod1(m):
    wall = V["wall"]
    for f, half, depth in ((FRONT, WALL_X, 0.0), (BACK, WALL_X, 0.0), (RIGHT, WALL_Y, 0.0), (LEFT, WALL_Y, 0.0)):
        pane(m, f, -half, half, 0.0, EAVE, depth, wall)                    # wall colour on sides and rear, as LOD0
    pane(m, FRONT, -WALL_X, WALL_X, 0.0, FLOOR1, 0.02, V["shop"])          # the shopfront is on the street face only
    for f in (FRONT, BACK):
        for side in (-1, 1):
            u0, u1 = sorted((side * 4.15, side * HALF))
            slab(m, f, u0, u1, 0.0, 9.272, 0.0, 0.1, "stone", hide="BT")
    bar_x(m, [(-3.07, 3.44), (3.07, 3.44), (3.07, 3.62), (-3.07, 3.62)], -HALF, HALF, "stone")
    bar_x(m, [(-3.09, 9.27), (3.09, 9.27), (3.09, 9.52), (-3.09, 9.52)], -HALF, HALF, "cream")

    def win(f, cu, z0, w, h, cross=False):
        pane(m, f, cu - w / 2, cu + w / 2, z0, z0 + h, 0.03, "cream")
        pane(m, f, cu - w / 2 + 0.13, cu + w / 2 - 0.13, z0 + 0.13, z0 + h - 0.13, 0.05, "window")
        if cross:                                  # keeps the muntins when the detail level switches
            paint(m, f, (cu, z0 + 0.16), (cu, z0 + h - 0.16), 0.06, 0.055, "cream")
            paint(m, f, (cu - w / 2 + 0.16, z0 + h * 0.66), (cu + w / 2 - 0.16, z0 + h * 0.66), 0.06, 0.057, "cream")

    for cu in (-2.72, 0.0, 2.72):
        for z0 in (FLOOR1 + 0.78, FLOOR2 + 0.62):
            win(FRONT, cu, z0, 1.5, 1.78, cross=True)
            pane(m, FRONT, cu - 0.83, cu + 0.83, z0 - 0.1, z0 + 0.02, 0.08, "stone")
        pane(m, FRONT, cu - 0.68, cu + 0.68, FLOOR1 + 0.44, FLOOR1 + 0.69, 0.1, "wood")
        pane(m, FRONT, cu - 0.6, cu + 0.6, FLOOR1 + 0.66, FLOOR1 + 0.86, 0.11, "leaf")
        for s in (-1, 1):
            u0, u1 = sorted((cu + s * 0.78, cu + s * 1.18))
            pane(m, FRONT, u0, u1, FLOOR2 + 0.62, FLOOR2 + 2.4, 0.05, V["shutter"])
    for cu in (-2.7, 2.7):
        for z0 in (FLOOR1 + 0.82, FLOOR2 + 0.68):
            win(BACK, cu, z0, 1.4, 1.65)
    decal(m, BACK, STAIR, 0.03, "cream")
    decal(m, BACK, STAIR_GLASS, 0.05, "window")
    for f in (RIGHT, LEFT):
        advert(m, f, detail=False)
        win(f, 0.55 if f is RIGHT else -0.55, 1.15, 1.2, 1.3)
    win(BACK, -1.9, 1.05, 1.7, 1.35)
    # shopfront
    for u0, u1 in ((-3.95, -1.27), (0.47, 2.47)):
        pane(m, FRONT, u0, u1, 0.62, 2.45, 0.025, "cream")
        pane(m, FRONT, u0 + 0.09, u1 - 0.09, 0.71, 2.36, 0.035, "wood_dark")
    goods = {"bakery": [(-3.3, 1.33, 0.52, "ochre"), (-2.0, 1.33, 0.56, "wood"), (-3.3, 0.66, 0.54, "wood"),
                        (-2.27, 0.66, 0.5, "ochre"), (1.9, 0.82, 0.62, "paper")],
             "flowers": [(-3.42, 0.9, 0.56, "brick"), (-2.66, 0.9, 0.56, "ochre"), (-1.82, 0.9, 0.6, "paper"),
                         (-2.5, 1.55, 0.56, "leaf"), (1.0, 1.1, 0.7, "ochre"), (1.95, 0.95, 0.66, "brick")],
             "books": [(-3.2, 0.66, 0.9, "brick"), (-2.0, 0.66, 0.8, "slate"), (-2.9, 1.36, 0.9, "ochre"),
                       (1.0, 0.66, 0.66, "leaf_dark"), (1.95, 1.0, 0.56, "window")]}[V["display"]]
    for u, z, w, colour in goods:
        decal(m, FRONT, [(u - w / 2, z), (u + w / 2, z), (u + w * 0.34, z + 0.36), (u - w * 0.34, z + 0.36)], 0.045, colour)
    # doors
    pane(m, FRONT, -0.95, 0.15, 0.05, 2.25, 0.03, V["door"])
    pane(m, FRONT, -0.82, 0.02, 0.92, 2.1, 0.04, "cream")
    pane(m, FRONT, -0.75, -0.05, 0.99, 2.03, 0.05, "window")
    pane(m, FRONT, 2.92, 3.94, 0.0, 2.45, 0.03, "cream")
    pane(m, FRONT, 3.02, 3.84, 0.05, 2.28, 0.04, V["door_panel"])
    pane(m, FRONT, 3.16, 3.70, 1.83, 2.14, 0.05, "window")
    pane(m, FRONT, 3.16, 3.70, 2.78, 3.2, 0.04, "cream")
    words(m, FRONT, V["number"], 0.28, 0.05, 3.43, 2.99, "ink", 0.048)
    bar_x(m, [(-WALL_Y - 0.42, 2.44), (-WALL_Y, 2.44), (-WALL_Y, 2.66)], 2.86, 4.0, "slate", caps=False)
    # awning
    for i in range(9):
        step = 6.82 / 9
        a, b = -4.1 + i * step, -4.1 + (i + 1) * step
        colour = V["awning_2"] if i % 2 else V["awning"]
        bar_x(m, [(-3.86, 2.45), (-2.9, 2.74), (-2.9, 2.81), (-3.86, 2.52)], a, b, colour, caps=i in (0, 8), skip=(1,))
        pane(m, FRONT, a, b, 2.29, 2.52, 0.995, colour)
    # sign, lettered in the same font
    pane(m, FRONT, -3.45, 1.95, 2.84, 3.44, 0.06, V["sign_frame"])
    pane(m, FRONT, -3.38, 1.88, 2.91, 3.37, 0.07, "cream")
    words(m, FRONT, V["sign"], 0.36, 0.072, -0.75, 3.14, V["ink"], 0.08, fit=3.3)
    for cu in (-2.9, 1.4):
        emblem(m, FRONT, cu, 3.14, 1.0, 0.08, detail=False, small=True)
    # hanging sign and pipes
    paint(m, Face((-4.3, -3.38, 0), (0, -1, 0), (-1, 0, 0)), (-0.4, 4.62), (0.4, 4.62), 0.05, 0.0, "slate_dark")
    m.cylinder(0.36, 0.07, (-4.3, -3.46, 4.11), V["shop"], axis="X", segments=12, bevel=0)
    for side in (-1, 1):
        disc(m, Face((-4.3 + side * 0.035, -3.46, 0), (0, side, 0), (side, 0, 0)), 0.0, 4.11, 0.22, 0.004, "cream")
    pipe(m, 4.28, -3.1, 0.0, 9.5, radius=0.06, segments=4)
    pipe(m, 4.02, 3.08, 0.0, 9.35, segments=4)
    pipe(m, 4.44, 2.3, 0.0, 9.35, radius=0.052, segments=4)
    # back door and bins
    pane(m, BACK, 0.55, 1.95, 0.0, 2.4, 0.03, "cream")
    pane(m, BACK, 0.68, 1.82, 0.05, 2.25, 0.045, V["shop"])
    stump(m, -3.4, 3.26, 0.0, 0.58, 0.64, 1.04, "slate")
    mark(m, "body")
    lod1_roof(m)
    mark(m, "roof")


def lod1_roof(m):
    if V["roofline"] == "eaves":
        bar_x(m, [(-WALL_Y, EAVE), (WALL_Y, EAVE), (0, RIDGE_Z)], -WALL_X, WALL_X, V["wall"], skip=(0,))
        for s in (-1, 1):
            bar_x(m, ccw([(s * EAVE_Y, EAVE_Z), (0, RIDGE_Z), (0, RIDGE_Z + ROOF_T), (s * EAVE_Y, EAVE_Z + ROOF_T)]),
                  -HALF, HALF, V["roof"])
        for x, y in ((-3.45, 0.75), (3.4, 0.9)):
            stump(m, x, y, 10.45, 0.85, 0.55, 1.35, "brick_dark")
            stump(m, x, y, 11.8, 1.0, 0.7, 0.13, "stone")
        # the dormer keeps its pitched roof
        x, yf, base, top = -1.35, -2.42, slope_z(-2.42) - 0.08, 10.86
        extrude_y(m, [(x - 0.62, base), (x + 0.62, base), (x + 0.62, top), (x, top + 0.4), (x - 0.62, top)], yf, -0.9,
                  "cream", skip=(0,))
        dormer_roof(m, x, yf, top)
        face = Face((x, yf, 0), (1, 0, 0), (0, -1, 0))
        pane(m, face, -0.42, 0.42, base + 0.16, top + 0.02, 0.02, V["shop"])
        pane(m, face, -0.34, 0.34, base + 0.24, top - 0.06, 0.04, "window")
    elif V["roofline"] == "front_gable":
        for f in (FRONT, BACK):
            decal(m, f, [(-WALL_X, EAVE), (WALL_X, EAVE), (0, GABLE_Z + 0.02)], 0.0, V["wall"])
            disc(m, f, 0.0, 10.35, 0.46, 0.03, "cream", n=8)
            disc(m, f, 0.0, 10.35, 0.32, 0.05, "window", n=8)
        for s in (-1, 1):
            profile = [(s * HALF, EAVE_Z), (0, GABLE_Z), (0, GABLE_Z + ROOF_T), (s * HALF, EAVE_Z + ROOF_T)]
            extrude_y(m, ccw(profile), -EAVE_Y, EAVE_Y, V["roof"], back=True)
            for f in (FRONT, BACK):
                decal(m, f, ccw([(s * 4.36, EAVE_Z - 0.02), (0, GABLE_Z - 0.08), (0, GABLE_Z + 0.04),
                                 (s * HALF, EAVE_Z + 0.04)]), 0.31, "cream")
        for x, y, z, h in ((-2.3, 0.9, 10.1, 1.48), (2.5, -0.7, 10.0, 1.43)):
            stump(m, x, y, z, 0.9, 0.6, h, "brick_dark")
    else:
        flat_roof(m)
        for u0, u1, z in COPINGS:
            bar_x(m, [(-WALL_Y - 0.09, z), (-WALL_Y + 0.32, z), (-WALL_Y + 0.32, z + 0.13), (-WALL_Y - 0.09, z + 0.13)],
                  u0, u1, "cream", caps=False, skip=(0, 1))
        disc(m, FRONT, 0.0, 10.4, 0.46, 0.03, "cream", n=8)
        disc(m, FRONT, 0.0, 10.4, 0.32, 0.05, "window", n=8)
        for x in (-WALL_X + 0.13, WALL_X - 0.13):
            stump(m, x, 0.0, 9.5, 0.3, 2 * WALL_Y - 0.5, 0.6, V["wall"])
        stump(m, 0.0, WALL_Y - 0.13, 9.5, 2 * WALL_X, 0.3, 0.6, V["wall"])
        for x, y, h in ((-3.2, 1.2, 1.48), (3.1, 1.0, 1.28)):
            stump(m, x, y, 9.52, 0.9, 0.6, h, "brick_dark")
        stump(m, -0.3, 0.7, 9.52, 1.5, 1.4, 1.1, "stone_dark")


def lod2(m):
    """At most 40 triangles: walls, roofline, shopfront with sign and windows, six windows, rear bands, side adverts."""
    top = EAVE
    for f in (FRONT, BACK):
        pane(m, f, -HALF, HALF, 0.0, top, 0.1, V["wall"])
    for f in (Face((HALF - 0.03, 0, 0), (0, 1, 0), (1, 0, 0)), Face((0.03 - HALF, 0, 0), (0, -1, 0), (-1, 0, 0))):
        pane(m, f, -3.0, 3.0, 0.0, top, 0.0, V["wall"])
        pane(m, f, -1.95, 1.95, 4.2, 8.75, 0.03, "cream")          # the advert ends on the party line
    pane(m, FRONT, -4.15, 4.15, 0.0, 3.4, 0.16, V["shop"])
    pane(m, FRONT, -3.45, 1.95, 2.84, 3.44, 0.2, "cream")                  # the sign
    pane(m, FRONT, -3.95, 2.47, 0.62, 2.45, 0.2, "wood_dark")              # the shop windows
    for cu in (-2.72, 0.0, 2.72):
        for z0 in (FLOOR1 + 0.78, FLOOR2 + 0.62):
            pane(m, FRONT, cu - 0.7, cu + 0.7, z0, z0 + 1.75, 0.18, "window")
    for z0 in (FLOOR1 + 0.82, FLOOR2 + 0.68):
        pane(m, BACK, -3.3, 3.3, z0 + 0.1, z0 + 1.5, 0.16, "window_dark")
    if V["roofline"] == "eaves":
        bar_x(m, [(-EAVE_Y, EAVE), (EAVE_Y, EAVE), (0, RIDGE_Z + ROOF_T)], -HALF, HALF, V["roof"], skip=(0,))
    elif V["roofline"] == "front_gable":
        extrude_y(m, [(-HALF, EAVE), (HALF, EAVE), (0, GABLE_Z + ROOF_T)], -3.0, 3.0, V["roof"], back=True, skip=(0,))
    else:
        add(m, [(-HALF, -3.0, top), (HALF, -3.0, top), (HALF, 3.0, top), (-HALF, 3.0, top)], [(0, 1, 2, 3)], V["roof"])
        pane(m, FRONT, -2.0, 2.0, top, 11.1, 0.1, V["wall"])


def build(m):
    _build(m)
    used = {p[2] for p in m.parts}
    reserved = used & {"teal", "amber", "red_trouble", "yellow_hold"}
    assert not reserved, f"{V['name']} LOD{m.lod} uses reserved colours {reserved}"
    USED[:] = sorted(set(USED) | used)


def _build(m):
    if m.lod == 2:
        lod2(m)
        return
    if m.lod == 1:
        lod1(m)
        return
    walls(m)
    mark(m, "walls_trim")
    shopfront(m)
    doors(m)
    awning(m)
    signs(m)
    upper_front(m)
    front_pipe(m)
    sides(m)
    back(m)
    ROOFS[V["roofline"]](m)


# ---------------------------------------------------------------- review renders (never exported)
def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return [o for o in bpy.data.objects if o not in before]


def with_kit_materials(path):
    """Import a shared-kit FBX for review and give it this scene's palette materials back."""
    made = import_fbx(path)
    for o in [o for o in made if o.type == "MESH"]:
        for slot in o.material_slots:
            slot.material = bpy.data.materials[slot.material.name.split(".")[0]]
    return made


def only_lod0(objects):
    """Lower levels and colliders of an imported asset are removed."""
    keep = []
    for o in objects:
        if o.name.startswith("UCX") or "_LOD1" in o.name or "_LOD2" in o.name:
            bpy.data.objects.remove(o, do_unlink=True)
        else:
            keep.append(o)
    return keep


def holder(objects, location, yaw):
    root = bpy.data.objects.new("review_holder", None)
    bpy.context.scene.collection.objects.link(root)
    for o in objects:
        if o.parent is None:
            o.parent = root
    root.location = location
    root.rotation_euler = (0, 0, math.radians(yaw))
    return root


def copy_of(source, location, yaw=0.0):
    obj = source.copy()
    obj.location = location
    obj.rotation_euler = (0, 0, yaw)
    obj.hide_render = False
    bpy.context.scene.collection.objects.link(obj)
    return obj


def review_box(name, size, centre, colour):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    linear = [((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in colour]
    bsdf.inputs["Base Color"].default_value = (*linear, 1)
    bsdf.inputs["Roughness"].default_value = 0.8
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def textured(name, image_path):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = bpy.data.images.load(str(image_path)), "Closest"
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    return mat


def gertrude(location, yaw, palette="a"):
    """The project's own passenger Gertrude, in her idle pose (yaw 0 faces -Y), for scale."""
    folder = ROOT / "Game/Assets/Art/WN/Passengers"
    anims = import_fbx(folder / "passenger_anims.fbx")
    action = next((a for a in bpy.data.actions if a.name.split("|")[-1] == "idle"), None)
    for o in anims:
        bpy.data.objects.remove(o, do_unlink=True)
    skin = textured("review_gertrude_" + palette, folder / f"passenger_palette_{palette}.png")
    keep = []
    for o in import_fbx(folder / "gertrude.fbx"):
        if o.type == "MESH" and o.name.split(".")[0] not in ("body", "face_calm", "hair_a", "prop"):
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        if o.type == "MESH":
            for slot in o.material_slots:
                slot.material = skin
            if o.data.shape_keys:              # Blender's FBX import leaves every blend shape at 1
                for block in o.data.shape_keys.key_blocks:
                    block.value = 0.0
        keep.append(o)
    rig = next(o for o in keep if o.type == "ARMATURE")
    if action:
        rig.animation_data_create()
        rig.animation_data.action = action
        if action.slots:
            rig.animation_data.action_slot = action.slots[0]
    bpy.context.scene.frame_set(1)
    return holder(keep, location, yaw)


def load_bus(location, yaw):
    """The current 14.5 m bus from the staging mirror, its LOD0 only.  yaw 90 drives to +X, -90 to -X."""
    folder = ROOT / "Game/Assets/Art/WN/CityBus14"
    new = only_lod0(import_fbx(folder / "TT_CityBus14.fbx"))
    image = bpy.data.images.load(str(folder / "TT_CityBus14_textures/TT_CityBus14_tt_palette.png"))
    for mat in {s.material for o in new if o.type == "MESH" for s in o.material_slots if s.material}:
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        if "glass" in mat.name:
            bsdf.inputs["Base Color"].default_value = (0.26, 0.48, 0.60, 1)
            bsdf.inputs["Alpha"].default_value = 0.25
            mat.blend_method, mat.use_backface_culling = "BLEND", True
            continue
        tex = nodes.new("ShaderNodeTexImage")
        tex.image, tex.interpolation = image, "Closest"
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return holder(new, location, yaw)


def street_setting():
    made = [review_box("pavement_a", (70, 4.5, 0.14), (0, -5.15, -0.07), (0.73, 0.71, 0.68)),
            review_box("pavement_b", (70, 4.5, 0.14), (0, -17.65, -0.07), (0.73, 0.71, 0.68)),
            review_box("road", (80, 8.0, 0.02), (0, -11.4, -0.13), (0.29, 0.31, 0.34))]
    return made + [review_box("dash", (1.6, 0.14, 0.01), (i * 3.2, -11.4, -0.11), (0.9, 0.9, 0.86))
                   for i in range(-12, 13)]


def reviews():
    ground = bpy.data.objects["ground"]
    kinds = [bpy.data.objects[NAME]]
    lower = [[bpy.data.objects[NAME + "_LOD1"], bpy.data.objects[NAME + "_LOD2"]]]
    for spec in VARIANTS[1:]:
        imported = {o.name: o for o in with_kit_materials(OUT / f"{spec['name']}.fbx")}
        for o in imported.values():
            o.hide_render = True
        kinds.append(imported[spec["name"]])
        lower.append([imported[spec["name"] + "_LOD1"], imported[spec["name"] + "_LOD2"]])
    for o in kinds:
        o.hide_render = True
    # every level of every variant: columns LOD0, LOD1, LOD2
    for stem, lod0, others in zip(("lods", "lods_flowers", "lods_books"), kinds, lower):
        shown = [copy_of(source, ((col - 1) * 11.0, 0, 0)) for col, source in enumerate([lod0] + others)]
        tb.render(REPORT / f"{stem}.png", (-15, -40, 14), (0, 0, 5), 55, size=(1600, 800))
        if stem == "lods":
            tb.render(REPORT / "lods_rear.png", (30, 38, 14), (0, 0, 5), 55, size=(1600, 800))
        for o in shown:
            bpy.data.objects.remove(o, do_unlink=True)
    # the three variants side by side, exactly 9 m apart
    row = [copy_of(o, (x, 0, 0)) for o, x in zip(kinds, (-9.0, 0.0, 9.0))]
    tb.render(REPORT / "tiling_front.png", (0, -60, 6.2), (0, 0, 6.2), 80, size=(1800, 900), ortho=28.5)
    tb.render(REPORT / "tiling_three_quarter.png", (-27, -27, 14), (0, 0, 5), 55, size=(1600, 900))
    tb.render(REPORT / "tiling_seam_close.png", (-5.6, -8.4, 3.6), (-4.5, -3.0, 3.1), 50, size=(1000, 800))
    tb.render(REPORT / "tiling_back.png", (22, 30, 13), (0, 0, 5), 55, size=(1600, 900))
    tb.render(REPORT / "shopfront_flowers.png", (-3.0, -9.4, 2.1), (-0.7, -3.0, 2.0), 35)
    tb.render(REPORT / "shopfront_books.png", (5.5, -9.4, 2.1), (8.3, -3.0, 2.0), 35)
    for o in row:
        bpy.data.objects.remove(o, do_unlink=True)

    # ---- in the game: final bus, Gertrude, stop and buildings under the same light (vertical fov 60 = 19.5 mm)
    ground.location.z = -0.15
    flat = street_setting()
    near = [copy_of(kinds[i], (x, 0, 0)) for x, i in ((-18.0, 2), (-9.0, 1), (0.0, 0), (9.0, 1), (18.0, 2))]
    street = [copy_of(kinds[i], (x, -22.8, 0), math.pi)
              for x, i in ((-18.0, 1), (-9.0, 0), (0.0, 2), (9.0, 1), (18.0, 0))]
    stop = only_lod0(with_kit_materials(ROOT / "Game/Assets/Art/WN/Benchmarks/BM_BusStop/BM_BusStop.fbx"))
    for o in stop:
        o.hide_render = False
    stop_root = holder(stop, (9.2, -5.9, 0.0), 0)
    people = [gertrude((-0.45, -3.75, 0.0), 0), gertrude((6.6, -6.6, 0.0), -35, "b"),
              gertrude((10.6, -5.5, 0.0), 0)]
    bus = load_bus((-6.0, -9.3, -0.12), 90)
    game = (1600, 1000)
    tb.render(REPORT / "ingame_chase.png", (-22.0, -10.6, 7.0), (-4.0, -8.6, 1.6), 19.5, size=game)
    tb.render(REPORT / "ingame_from_bus.png", (2.4, -10.9, 2.3), (-0.3, -3.0, 2.7), 19.5, size=game)
    tb.render(REPORT / "ingame_pavement.png", (-5.8, -6.6, 1.7), (-0.4, -3.1, 2.4), 19.5, size=game)
    tb.render(REPORT / "scale_door.png", (-2.0, -7.0, 1.6), (0.5, -3.0, 1.55), 30, size=(1280, 900))
    family_lineup(ground, kinds[0], stop_root, bus, people, near + street + flat)


def family_lineup(ground, building, stop, bus, people, others):
    """Building, Gertrude, stop and bus side by side on one ground line, under the same sun."""
    for o in others:
        o.hide_render = True
    for extra in people[1:]:
        for o in extra.children_recursive:
            o.hide_render = True
    ground.location.z = -0.001
    copy_of(building, (-10.5, 0.0, 0))
    people[0].location = (-4.6, -4.2, 0.0)
    stop.location = (-0.2, -3.6, 0.0)
    bus.location, bus.rotation_euler.z = (13.0, -4.2, 0.0), math.radians(90)
    bpy.context.view_layer.update()
    parts = [o for o in bus.children_recursive if o.type == "MESH" and not o.hide_render]
    low = min((o.matrix_world @ Vector(c)).x for o in parts for c in o.bound_box)
    bus.location.x += 4.6 - low                                            # the bus starts just right of the stop
    tb.render(REPORT / "family_lineup.png", (-3.0, -66.0, 9.0), (2.6, 0.0, 4.6), 62, size=(1920, 900))


def produce(spec, report_dir, views):
    V.clear()
    V.update(spec)
    report = tb.produce(spec["name"], build, OUT, report_dir, lods=(0, 1, 2),
                        colliders=[((9.0, 6.0, 9.6), (0, 0, 4.8))], views=views,
                        extra={"footprint_m": [9.0, 6.0], "tiles_on": "9.0 m in X, 3 m grid", "budgets": BUDGETS})
    report["lod0_triangles_by_section"] = SECTIONS.get((spec["key"], 0), {})
    print("SECTIONS", spec["key"], report["triangles"], report["lod0_triangles_by_section"],
          SECTIONS.get((spec["key"], 1), {}))
    return report


def main():
    hero = ((-14.5, -22.0, 8.0), (0.2, 0, 5.8), 43)
    reports = {}
    for spec in VARIANTS[1:]:
        views = [("hero_front_three_quarter", *hero)]
        if not QUICK:
            views += [("back_three_quarter", (13.5, 18.5, 9.0), (0, 0, 5.7), 37)]
        reports[spec["name"]] = produce(spec, REPORT / "variants" / spec["key"], views)
    views = [("hero_front_three_quarter", *hero)]
    if not QUICK:
        views += [("front", (0, -30, 6.2), (0, 0, 6.1), 46),
                  ("back_three_quarter", (13.5, 18.5, 9.0), (0, 0, 5.7), 37),
                  ("side_left", (-25, -3.5, 7.5), (0, 0, 5.9), 37),
                  ("roof_high", (10, -13, 22), (0, 0.2, 9.0), 55),
                  ("shopfront_close", (-4.2, -8.6, 2.2), (-0.7, -3.0, 2.2), 35),
                  ("display_close", (-2.2, -6.2, 1.6), (-2.4, -2.9, 1.35), 40),
                  ("display_close_right", (1.0, -6.2, 1.6), (1.45, -2.9, 1.35), 40)]
    main_report = produce(VARIANTS[0], REPORT, views)
    # the main report and manifest also list the variants
    main_report["variants"] = {k: {"triangles": r["triangles"], "bounds_zup_m": r["bounds_zup_m"],
                                   "materials": r["materials"], "thinnest_part_m": r["thinnest_part_m"],
                                   "lod0_triangles_by_section": r["lod0_triangles_by_section"]}
                               for k, r in reports.items()}
    main_report["palette_colours_used"] = USED
    main_report["lod_screen_relative_height"] = LOD_SCREEN_HEIGHT
    (REPORT / "report.json").write_text(json.dumps(main_report, indent=1) + "\n", encoding="utf-8")
    manifest = json.loads((OUT / "manifest.json").read_text(encoding="utf-8"))
    for name, r in reports.items():
        path = OUT / f"{name}.fbx"
        manifest["files"].append({"file": path.name, "bytes": path.stat().st_size, "sha256": tb.sha256(path)})
    manifest["variants"] = {name: r["triangles"] for name, r in reports.items()}
    manifest["lod_screen_relative_height"] = LOD_SCREEN_HEIGHT
    manifest["provenance"] += " Lettering: the stroke font of ASSET_PIPELINE_RECIPES/city_bus_14m5/kit.py."
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    over = [f"{name} {level} {r['triangles'][level]} > {BUDGETS[level]}"
            for name, r in [(NAME, main_report), *reports.items()] for level in ("LOD0", "LOD1", "LOD2")
            if r["triangles"][level] > BUDGETS[level]]
    print("BUDGET", over or "all within budget")
    if not QUICK and SHOTS != {"none"}:
        reviews()
    assert not over, over


main()
