"""BM_BusStop: one complete Toybox Transit bus stop (benchmark candidate, not production).

Run headless from this folder:
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [--route 11]
        [--no-renders] [--samples 32] [--shots view_07,view_09]

Blender space: metres, Z up, front (road) faces -Y, pivot on the pavement surface.  Kerb line at y = -1.2.
Traffic is right-hand, so a bus reaches this stop coming from +X and halts with its nose at the sign (-X end).

The stop is five separate props (shelter, sign, bench, bin, board) plus one flat paving decal, each with its own
pivot, LODs and colliders:
    BM_BusStop.fbx              the assembled stop, one object per prop and level
    BM_BusStop_<Prop>.fbx       the same prop alone at its own origin, so it can be placed and culled by itself

The main sign is a 1.36 m disc with our own bus symbol, so that the stop reads from 80 m.

Everything is generated from code.  The shared kit (../common/toybox.py and surfaces.py, not edited) gives palette,
surface families, edge softening, materials, box and export.  The route digits use the city bus's own stroke font (read from ../../city_bus_14m5/kit.py, not edited).  The
palette atlas has the kit's colours in the kit's cells, plus darker rows below each cell centre for baked occlusion;
UVs at a cell centre, as the kit writes them, still give the flat colour.
"""
import hashlib
import json
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True                    # never write into another recipe's folder
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE.parent / "common"))
sys.path.insert(0, str(ROOT / "ASSET_PIPELINE_RECIPES/city_bus_14m5"))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402
from mathutils.geometry import normal as polygon_normal  # noqa: E402
from mathutils.geometry import tessellate_polygon  # noqa: E402

import kit as busfont  # noqa: E402   (only GLYPHS, strokes, ribbon and text_width are used)
import toybox as tb  # noqa: E402

OUT = ROOT / "Game/Assets/Art/WN/Benchmarks/BM_BusStop"
REPORT = ROOT / "Reports/asset_pipeline/benchmarks/BM_BusStop"
NAME = "BM_BusStop"


def argument(flag, default):
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return args[args.index(flag) + 1] if flag in args else default


ROUTE = argument("--route", "11").upper()
assert 1 <= len(ROUTE) <= 3 and all(ch in busfont.GLYPHS for ch in ROUTE), "route must be 1-3 characters of the bus font"
NO_RENDERS = "--no-renders" in sys.argv

GLASS_ALPHA = 0.15                                # the kit's 0.38 made passengers behind the panes look like ghosts
tb.GLASS_ALPHA = GLASS_ALPHA
GLASS_TINT = "kerb"                               # a neutral light grey cell instead of the bluish "glass" cell

# ------------------------------------------------------------------ layout (metres)
XL, XM, XR = -0.75, 1.20, 3.15                    # shelter post lines
YF, YB = -0.05, 1.00                              # front and back post lines
ROOF_X0, ROOF_X1 = XL - 0.20, XR + 0.20
ROOF_Y0, ROOF_Y1 = -0.42, 1.20
ROOF_EAVE, ROOF_RISE, ROOF_T = 2.34, 0.26, 0.08
BEAM_Z, BEAM_H = 2.23, 0.08                       # the eaves beams; every outer post ends inside them
SIGN = (-3.02, -0.45)                             # the head stays 35 cm back from the kerb line
PLATE_Z0, PLATE_Z1 = 3.98, 4.34                   # route plate, wholly above the 3.96 m bus
HEAD_R, HEAD_Z = 0.68, 5.10                       # sign disc: radius and centre height; it faces along the road
HEAD_HX = 0.11                                    # half depth of its rim
HEAD_TOP = HEAD_Z + HEAD_R + 0.14                 # lamp on top
BOARD = (-2.18, 0.45)
BIN = (-1.36, 0.22)


# Everything here that is stone-coloured, cream or ochre is painted tin, not masonry or plaster; teal and amber are
# painted metal.  (The Toybox shader would otherwise draw ashlar joints on them.)
PAINTED = {"stone": "matte", "cream": "matte", "ochre": "matte", "teal": "paint_vehicle", "amber": "paint_vehicle",
           "slate_dark": "plastic", "slate": "plastic", "kerb": "concrete"}


# ------------------------------------------------------------------ geometry helpers
def put(m, verts, faces, colour, kind="toy", smooth=False, surface=None):
    assert colour in tb.PALETTE, colour
    if faces:
        family = surface or PAINTED.get(colour) or ("lamp" if kind == "glow" else tb.FAMILY_OF.get(colour, "matte"))
        m.parts.append(([Vector(v) for v in verts], [list(f) for f in faces], colour, kind, smooth, family))


def solid(m, verts, faces, colour_of, kind="toy"):
    """A closed shell: fix normals, then split into parts by colour_of(face_index) -> (colour, smooth)."""
    bm = bmesh.new()
    bv = [bm.verts.new(v) for v in verts]
    made = [bm.faces.new([bv[i] for i in f]) for f in faces]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    groups = {}
    for index, face in enumerate(made):
        groups.setdefault(colour_of(index), []).append(face)
    for (colour, smooth), group in groups.items():
        used, out_v, out_f = {}, [], []
        for face in group:
            loop = []
            for v in face.verts:
                if v not in used:
                    used[v] = len(out_v)
                    out_v.append(v.co.copy())
                loop.append(used[v])
            out_f.append(loop)
        put(m, out_v, out_f, colour, kind, smooth)
    bm.free()


def inset(profile, c):
    """Offset a simple 2-D polygon inwards by c (mitred)."""
    n = len(profile)
    area = sum(profile[i][0] * profile[(i + 1) % n][1] - profile[(i + 1) % n][0] * profile[i][1] for i in range(n))
    turn = 1.0 if area > 0 else -1.0
    out = []
    for i in range(n):
        p, a, b = Vector(profile[i]), Vector(profile[i - 1]), Vector(profile[(i + 1) % n])
        d0, d1 = (p - a).normalized(), (b - p).normalized()
        n0 = Vector((-d0.y, d0.x)) * turn
        n1 = Vector((-d1.y, d1.x)) * turn
        out.append(p + (n0 + n1) * (c / max(0.35, 1.0 + n0.dot(n1))))
    return out


def extrude(m, profile, axis, lo, hi, colour, c=0.012, kind="toy"):
    """A 2-D profile extruded along one axis with chamfered end rims.  axis X: (y,z); Y: (x,z); Z: (x,y)."""
    m.smallest = min(m.smallest, hi - lo)

    def point(u, v, t):
        return (t, u, v) if axis == "X" else (u, t, v) if axis == "Y" else (u, v, t)

    n = len(profile)
    if m.lod == 0 and c:
        small = inset(profile, c)
        rings = [(small, lo), (profile, lo + c), (profile, hi - c), (small, hi)]
    else:
        rings = [(profile, lo), (profile, hi)]
    verts = [point(p[0], p[1], t) for ring, t in rings for p in ring]
    faces = []
    for r in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
    for r in (0, len(rings) - 1):
        flat = [Vector((p[0], p[1], 0)) for p in rings[r][0]]
        faces += [tuple(r * n + i for i in tri) for tri in tessellate_polygon([flat])]
    solid(m, verts, faces, lambda i: (colour, False), kind)


def beam(m, size, centre, colour, axis="Z", c=0.012):
    """Box with only its four long edges chamfered (28 triangles): for members whose ends sit inside other parts."""
    k = "XYZ".index(axis)
    u, v = [i for i in range(3) if i != k] if axis != "Y" else (0, 2)
    m.smallest = min(m.smallest, *size)
    a, b = size[u] / 2, size[v] / 2
    cu, cv = centre[u], centre[v]
    if m.lod == 0:
        profile = [(cu - a + c, cv - b), (cu + a - c, cv - b), (cu + a, cv - b + c), (cu + a, cv + b - c),
                   (cu + a - c, cv + b), (cu - a + c, cv + b), (cu - a, cv + b - c), (cu - a, cv - b + c)]
    else:
        profile = [(cu - a, cv - b), (cu + a, cv - b), (cu + a, cv + b), (cu - a, cv + b)]
    extrude(m, profile, axis, centre[k] - size[k] / 2, centre[k] + size[k] / 2, colour, c=0)


def lathe(m, centre, profile, segments, colour, smooth=True, kind="toy", turn=0.0):
    """Turned shape: profile [(radius, z), ...] bottom to top.  Each band is its own part, so bands stay crisp."""
    n = segments if segments <= 4 else m.segments(segments)          # a square stays square at every level
    cx, cy = centre
    ang = [2 * math.pi * (i + turn) / n for i in range(n)]
    for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
        verts, faces = [], []
        for r, z in ((r0, z0), (r1, z1)):
            if r <= 1e-6:
                verts.append((cx, cy, z))
            else:
                verts += [(cx + r * math.cos(a), cy + r * math.sin(a), z) for a in ang]
        for i in range(n):
            j = (i + 1) % n
            if r0 <= 1e-6:
                faces.append((0, 1 + j, 1 + i))
            elif r1 <= 1e-6:
                faces.append((i, j, n))
            else:
                faces.append((i, j, n + j, n + i))
        put(m, verts, faces, colour, kind, smooth and abs(z1 - z0) > 1e-6)


def paint(m, frame, polygon, colour, lift=0.006, kind="toy"):
    """Flat painted graphic (not a physical part) on a face.  frame = (origin, u_axis, v_axis); normal = u x v."""
    origin, u, v = (Vector(a) for a in frame)
    normal = u.cross(v).normalized()
    verts = [origin + u * p[0] + v * p[1] + normal * lift for p in polygon]
    faces = []
    for tri in tessellate_polygon([[Vector((p[0], p[1], 0)) for p in polygon]]):
        a, b, c = (verts[i] for i in tri)
        faces.append(tri if (b - a).cross(c - a).dot(normal) > 0 else (tri[0], tri[2], tri[1]))
    put(m, verts, faces, colour, kind)
    m.painted.add(len(m.parts) - 1)


def lettering(m, frame, text, height, stroke, ink, lift, max_width):
    """The bus's stroke font, painted flat and centred on the frame origin."""
    scale = min(1.0, max_width / busfont.text_width(text, height, stroke))
    for line in busfont.strokes(text, height * scale, stroke * scale):
        left, right, closed = busfont.ribbon(line, stroke * scale)
        n = len(left)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            paint(m, frame, [left[i], left[j], right[j], right[i]], ink, lift)


def tube(m, x, y, side, height, colour, c=0.02):
    """A square post with chamfered corners and no end caps (both ends are buried or on the ground)."""
    m.smallest = min(m.smallest, side)
    a = side / 2
    if m.lod == 0:
        profile = [(-a + c, -a), (a - c, -a), (a, -a + c), (a, a - c), (a - c, a), (-a + c, a), (-a, a - c), (-a, -a + c)]
    else:
        profile = [(-a, -a), (a, -a), (a, a), (-a, a)]
    n = len(profile)
    verts = [(x + u, y + v, z) for z in (0.0, height) for u, v in profile]
    put(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], colour)


def sleeve(m, centre, width, height, length, colour, c=0.012):
    """A beam along Y without end caps, for a member whose two ends are buried."""
    m.smallest = min(m.smallest, width, height, length)
    cx, cy, cz = centre
    a, b = width / 2, height / 2
    if m.lod == 0:
        profile = [(-a + c, -b), (a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c)]
    else:
        profile = [(-a, -b), (a, -b), (a, b), (-a, b)]
    n = len(profile)
    verts = [(cx + u, cy + t, cz + v) for t in (-length / 2, length / 2) for u, v in profile]
    put(m, verts, [(n + i, n + (i + 1) % n, (i + 1) % n, i) for i in range(n)], colour)


def pane(m, normal_axis, at, lo, hi, z0=0.445, z1=2.205, half=0.015):
    """A 3 cm glass pane as its two faces only; its four edges are buried in the frame."""
    for side in (-1, 1):
        d = at + side * half
        pts = [(lo, d, z0), (hi, d, z0), (hi, d, z1), (lo, d, z1)] if normal_axis == "Y" else \
              [(d, lo, z0), (d, hi, z0), (d, hi, z1), (d, lo, z1)]
        outward = Vector((0, side, 0)) if normal_axis == "Y" else Vector((side, 0, 0))
        n = (Vector(pts[1]) - Vector(pts[0])).cross(Vector(pts[2]) - Vector(pts[0]))
        put(m, pts, [(0, 1, 2, 3) if n.dot(outward) > 0 else (3, 2, 1, 0)], GLASS_TINT, "glass")


def rect(u0, v0, u1, v1):
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def rounded(u0, v0, u1, v1, rb, rt=None, steps=3):
    """Rounded rectangle, counter-clockwise; rb bottom radius, rt top radius."""
    rt = rb if rt is None else rt
    out = []
    for cu, cv, r, start in ((u1 - rb, v0 + rb, rb, -90), (u1 - rt, v1 - rt, rt, 0),
                             (u0 + rt, v1 - rt, rt, 90), (u0 + rb, v0 + rb, rb, 180)):
        for s in range(steps + 1):
            a = math.radians(start + 90 * s / steps)
            out.append((cu + r * math.cos(a), cv + r * math.sin(a)))
    return out


def disc(cu, cv, r, n=8):
    return [(cu + r * math.cos(2 * math.pi * (i + 0.5) / n), cv + r * math.sin(2 * math.pi * (i + 0.5) / n))
            for i in range(n)]


def bus_pictogram(m, frame, s, body, cut, lamp, lift=0.006):
    """Our own front view of a toy bus: round shoulders, one-piece windscreen, mirror ears, stubby wheels."""
    def q(poly):
        return [(u * s, v * s) for u, v in poly]

    if m.lod == 1:                                                              # flat shapes only, same silhouette
        paint(m, frame, q(rounded(-0.29, -0.27, 0.29, 0.34, 0.05, 0.14, 1)), body, lift)
        paint(m, frame, q(rect(-0.23, -0.01, 0.23, 0.20)), cut, lift + 0.004)
        paint(m, frame, q(rect(-0.29, -0.075, 0.29, -0.04)), lamp, lift + 0.004)
        for side in (-1, 1):
            for lo_u, hi_u, lo_v, hi_v, colour, up in ((0.13, 0.25, -0.375, -0.255, body, 0.0),
                                                       (0.315, 0.405, 0.00, 0.19, body, 0.0),
                                                       (0.11, 0.22, -0.21, -0.10, lamp, 0.004)):
                lo, hi = sorted((side * lo_u, side * hi_u))
                paint(m, frame, q(rect(lo, lo_v, hi, hi_v)), colour, lift + up)
        return
    steps = 3 if m.lod == 0 else 1
    paint(m, frame, q(rounded(-0.29, -0.27, 0.29, 0.34, 0.05, 0.14, steps)), body, lift)
    paint(m, frame, q(rounded(-0.23, -0.01, 0.23, 0.20, 0.035, 0.06, max(1, steps - 1))), cut, lift + 0.004)
    for side in (-1, 1):
        lo, hi = sorted((side * 0.13, side * 0.25))
        paint(m, frame, q(rect(lo, -0.375, hi, -0.255)), body, lift)
    if m.lod == 2:
        return
    for side in (-1, 1):
        lo, hi = sorted((side * 0.335, side * 0.405))
        paint(m, frame, q(rounded(lo, 0.00, hi, 0.19, 0.03, steps=1)), body, lift)
        lo, hi = sorted((side * 0.27, side * 0.35))
        paint(m, frame, q(rect(lo, 0.145, hi, 0.185)), body, lift)
        paint(m, frame, q(disc(side * 0.165, -0.155, 0.055, 8)), lamp, lift + 0.004)
    paint(m, frame, q(rect(-0.15, 0.235, 0.15, 0.28)), cut, lift + 0.004)      # destination strip
    paint(m, frame, q(rect(-0.29, -0.075, 0.29, -0.04)), lamp, lift + 0.004)   # company stripe
    paint(m, frame, q(rect(-0.065, -0.185, 0.065, -0.135)), cut, lift + 0.004)  # grille


# ------------------------------------------------------------------ components
# Colour roles (style bible 4.1): the company's teal, amber and off-white are used on the sign and on signage only.
# Shelter, bench, bin, paving and the board's frame are world colours: slate, stone, cream, ochre, wood.
def roof_z(y):
    c, half = (ROOF_Y0 + ROOF_Y1) / 2, (ROOF_Y1 - ROOF_Y0) / 2
    return ROOF_EAVE + ROOF_RISE * (1 - ((y - c) / half) ** 2)


def roof(m):
    """A thick barrel-vault tin roof with rolled front and back edges and a standing seam."""
    n = {0: 7, 1: 4, 2: 3}[m.lod]
    c = (ROOF_Y0 + ROOF_Y1) / 2
    ys = [ROOF_Y0 + (ROOF_Y1 - ROOF_Y0) * i / (n - 1) for i in range(n)]
    mid = lambda y: roof_z(y) - ROOF_T / 2
    top = [(y, roof_z(y)) for y in ys]
    under = [(y, roof_z(y) - ROOF_T) for y in reversed(ys)]
    nose = 0.06
    back = [(ROOF_Y1 + nose * 0.8, mid(ROOF_Y1) + 0.03), (ROOF_Y1 + nose * 0.8, mid(ROOF_Y1) - 0.03)] if m.lod == 0 else []
    front = [(ROOF_Y0 - nose * 0.8, mid(ROOF_Y0) - 0.03), (ROOF_Y0 - nose * 0.8, mid(ROOF_Y0) + 0.03)] if m.lod == 0 else []
    profile = top + back + under + front
    size = len(profile)
    k = 0.028 if m.lod == 0 else 0.0
    small = inset(profile, k) if k else profile
    rings = [(small, ROOF_X0), (profile, ROOF_X0 + k), (profile, ROOF_X1 - k), (small, ROOF_X1)] if k else \
        [(profile, ROOF_X0), (profile, ROOF_X1)]
    verts = [(x, p[0], p[1]) for ring, x in rings for p in ring]
    faces, tags = [], []
    for r in range(len(rings) - 1):
        chamfer = k and r in (0, len(rings) - 2)
        for i in range(size):
            j = (i + 1) % size
            faces.append((r * size + i, r * size + j, (r + 1) * size + j, (r + 1) * size + i))
            tags.append(("slate", True) if i < n - 1 and not chamfer else ("stone", True))
    for r in (0, len(rings) - 1):
        flat = [Vector((p[0], p[1], 0)) for p in rings[r][0]]
        for tri in tessellate_polygon([flat]):
            faces.append(tuple(r * size + i for i in tri))
            tags.append(("stone", False))
    solid(m, verts, faces, lambda i: tags[i])
    if m.lod == 0:                                        # one standing seam, on the same stations as the skin
        rv = [(XM + dx, y, roof_z(y) + dz) for y in ys for dx, dz in ((-0.04, -0.004), (0.0, 0.03), (0.04, -0.004))]
        rf = []
        for i in range(len(ys) - 1):
            a, b = 3 * i, 3 * i + 3
            rf += [(a, a + 1, b + 1, b), (a + 1, a + 2, b + 2, b + 1)]
        rf += [(0, 2, 1), (len(rv) - 3, len(rv) - 2, len(rv) - 1)]
        put(m, rv, rf, "slate_dark")


FASCIA_Z0, FASCIA_Z1 = 2.232, 2.30
SCALLOPS = 7


def valance(m):
    """A straight fascia along the whole front eave, scallops hanging from it in one plane, corners turned back."""
    width = (ROOF_X1 - ROOF_X0) / SCALLOPS
    colour = lambda k: "ochre" if k % 2 == 0 else "cream"
    y_face, y0, y1 = ROOF_Y0 - 0.016, ROOF_Y0 - 0.014, ROOF_Y0 + 0.036
    if m.lod == 2:
        beam(m, (ROOF_X1 - ROOF_X0, 0.05, 0.17), ((ROOF_X0 + ROOF_X1) / 2, ROOF_Y0 + 0.01, 2.215), "ochre", axis="X")
        return
    beam(m, (ROOF_X1 - ROOF_X0, 0.06, FASCIA_Z1 - FASCIA_Z0),
         ((ROOF_X0 + ROOF_X1) / 2, y_face + 0.03, (FASCIA_Z0 + FASCIA_Z1) / 2), "slate_dark", axis="X", c=0.012)
    top, joint, drop = FASCIA_Z0 + 0.012, FASCIA_Z0 - 0.028, 0.105          # top is buried in the fascia
    us = (0.0, 0.18, 0.82, 1.0) if m.lod == 0 else (0.0, 0.16, 0.84, 1.0)
    bow = lambda u: joint - drop * math.sqrt(max(0.0, 1 - (2 * u - 1) ** 2))
    m.smallest = min(m.smallest, y1 - y0)
    for k in range(SCALLOPS):
        xs = [ROOF_X0 + width * (k + u) for u in us]
        zs = [bow(u) for u in us]
        if m.lod == 1:                                                 # one slanted quad per scallop, both sides
            pts = [(xs[0], top), (xs[1], zs[1]), (xs[2], zs[2]), (xs[3], top)]
            put(m, [(x, y, z) for y in (y0, y1) for x, z in pts], [(0, 1, 2, 3), (7, 6, 5, 4)], colour(k))
            continue
        verts, faces = [], []
        for x, z in zip(xs, zs):
            verts += [(x, y0, z), (x, y0, top), (x, y1, z), (x, y1, top)]
        for i in range(len(xs) - 1):
            a, b = 4 * i, 4 * (i + 1)
            faces.append((a, b, b + 1, a + 1))                             # front (-Y)
            faces.append((b + 2, a + 2, a + 3, b + 3))                     # back
            if m.lod == 0:
                faces.append((a, a + 2, b + 2, b))                         # scallop edge
        if k == 0:
            faces.append((2, 0, 1, 3))
        if k == SCALLOPS - 1:
            e = 4 * (len(xs) - 1)
            faces.append((e, e + 2, e + 3, e + 1))
        put(m, verts, faces, colour(k))
    # corner returns: one scallop back along each end, under a fascia that follows the arch up into the roof
    if m.lod:
        return
    length = 0.34
    vs = (0.0, 0.2, 0.8, 1.0)
    for x, outward, k in ((ROOF_X0, -1, 0), (ROOF_X1, 1, SCALLOPS - 1)):
        x_in, x_out = x - outward * 0.026, x + outward * 0.004
        ys = [ROOF_Y0 - 0.004 + length * v for v in vs]
        scallop, fascia = [], []
        for xx in (x_out, x_in):
            scallop += [(xx, y, bow(v)) for v, y in zip(vs, ys)]
        nv = len(vs)
        sfaces = []
        for i in range(nv - 1):
            top_i = [2 * nv + i, 2 * nv + i + 1]
            sfaces.append((i, i + 1, top_i[1], top_i[0]))                      # outer face
            sfaces.append((nv + i + 1, nv + i, 3 * nv + i, 3 * nv + i + 1))    # inner face
            sfaces.append((i, nv + i, nv + i + 1, i + 1))                      # scallop edge
        scallop += [(x_out, y, top) for y in ys] + [(x_in, y, top) for y in ys]
        sfaces.append((nv - 1, 2 * nv - 1, 4 * nv - 1, 3 * nv - 1))            # back end
        oriented = []
        for f in sfaces:
            pts = [Vector(scallop[i]) for i in f]
            n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
            centre = sum(pts, Vector()) / len(pts)
            inside = Vector(((x_in + x_out) / 2, centre.y - (0.3 if abs(centre.y - ys[-1]) < 1e-4 else 0.0),
                             centre.z + (0.05 if n.z and abs(n.z) > abs(n.x) else 0.0)))
            oriented.append(f if n.dot(centre - inside) > 0 else tuple(reversed(f)))
        put(m, scallop, oriented, colour(k))
        y_a, y_b = ys[0], ys[-1]
        profile = [(y_a, FASCIA_Z0), (y_b, FASCIA_Z0), (y_b, roof_z(y_b) - 0.045), (y_a, roof_z(y_a) - 0.045)]
        extrude(m, profile, "X", min(x - outward * 0.028, x + outward * 0.008),
                max(x - outward * 0.028, x + outward * 0.008), "slate_dark", c=0)


def gable(m, x):
    """Arched tin end plate between the side beam and the roof."""
    n = {0: 4, 1: 3, 2: 3}[m.lod]
    y0, y1 = YF - 0.045, YB + 0.045
    ys = [y0 + (y1 - y0) * i / (n - 1) for i in range(n)]
    bottom = BEAM_Z + 0.02
    profile = [(y0, bottom), (y1, bottom)] + [(y, roof_z(y) - ROOF_T + 0.012) for y in reversed(ys)]
    extrude(m, profile, "X", x - 0.028, x + 0.028, "stone", c=0)          # edges are buried in beams and roof


def emblem(m, frame, ink, ground, stripe, lift=0.004):
    """A small, bold toy bus: gable ends of the shelter and the back of the timetable."""
    paint(m, frame, rounded(-0.12, -0.072, 0.12, 0.108, 0.02, 0.055, 1), ink, lift)
    paint(m, frame, rect(-0.085, 0.008, 0.085, 0.068), ground, lift + 0.004)
    paint(m, frame, rect(-0.12, -0.028, 0.12, -0.012), stripe, lift + 0.004)
    for side in (-1, 1):
        lo, hi = sorted((side * 0.05, side * 0.095))
        paint(m, frame, rect(lo, -0.102, hi, -0.066), ink, lift)
        lo, hi = sorted((side * 0.135, side * 0.165))
        paint(m, frame, rect(lo, 0.0, hi, 0.062), ink, lift)


def glint(m, frame, u, v, height, width):
    """A painted shine stripe on a pane, in the glass material so it stays see-through."""
    lean = 0.45 * height
    paint(m, frame, [(u, v), (u + width, v), (u + width + lean, v + height), (u + lean, v + height)], "paper",
          0.004, kind="glass")


def shelter(m):
    roof(m)
    valance(m)
    for x in (XL, XR):
        gable(m, x)
    # posts: the four corner posts stop inside the eaves beams; the middle back post runs up to the roof
    for x, y, height in ((XL, YF, BEAM_Z), (XR, YF, BEAM_Z), (XL, YB, BEAM_Z), (XR, YB, BEAM_Z),
                         (XM, YB, roof_z(YB) - ROOF_T + 0.012)):
        if m.lod == 2:
            tube(m, x, y, 0.11, height, "slate_dark")
            continue
        m.smallest = min(m.smallest, 0.12)
        lathe(m, (x, y), [(0.062, 0.0), (0.062, height)], 8, "slate_dark", turn=0.5)         # round tin post
        if m.lod == 0 and y == YF:                                                            # front posts only
            lathe(m, (x, y), [(0.11, 0.0), (0.063, 0.13)], 8, "slate_dark", turn=0.5)        # foot
            lathe(m, (x, y), [(0.06, BEAM_Z - 0.16), (0.092, BEAM_Z - 0.03)], 8, "stone", turn=0.5)
    # eaves beams, wider than the posts so that nothing pokes out of them; they never share a face
    for y in (YF, YB):
        beam(m, (XR - XL + 0.12, 0.116, BEAM_H), ((XL + XR) / 2, y, BEAM_Z), "slate_dark", axis="X")
    for x in (XL, XR):                                                 # side beams: ends butt into the other two
        sleeve(m, (x, (YF + YB) / 2, BEAM_Z), 0.114, BEAM_H - 0.004, YB - YF - 0.10, "slate_dark")
    # back and side walls: one stone kick panel with an ochre line, neutral glass above
    beam(m, (XR - XL - 0.04, 0.05, 0.34), ((XL + XR) / 2, YB, 0.28), "stone", axis="X", c=0.015)
    beam(m, (0.05, YB - YF - 0.04, 0.34), (XR, (YF + YB) / 2, 0.28), "stone", axis="Y", c=0.015)
    for x0, x1 in ((XL + 0.05, XM - 0.05), (XM + 0.05, XR - 0.05)):
        pane(m, "Y", YB, x0, x1)
    pane(m, "X", XR, YF + 0.035, YB - 0.035)
    if m.lod == 0:                                                     # rounded sills over the kick panels
        beam(m, (XR - XL - 0.06, 0.09, 0.05), ((XL + XR) / 2, YB, 0.47), "slate_dark", axis="X", c=0.016)
        sleeve(m, (XR, (YF + YB) / 2, 0.47), 0.09, 0.05, YB - YF - 0.10, "slate_dark", c=0.016)
    for x0, x1 in ((XL + 0.05, XM - 0.05), (XM + 0.05, XR - 0.05)) if m.lod != 1 else ():
        for sign_, u in ((-1, 1), (1, -1)):
            paint(m, (((x0 + x1) / 2, YB + sign_ * 0.025, 0.29), (u, 0, 0), (0, 0, 1)),
                  rect(-(x1 - x0) / 2 + 0.04, -0.035, (x1 - x0) / 2 - 0.04, 0.035), "ochre", 0.004)
    if m.lod == 0:
        for x0 in (XL + 0.05, XM + 0.05):
            frame = ((x0, YB - 0.015, 0.0), (1, 0, 0), (0, 0, 1))
            glint(m, frame, 0.10, 1.76, 0.40, 0.07)
        glint(m, ((XR + 0.015, YF + 0.035, 0.0), (0, 1, 0), (0, 0, 1)), 0.10, 1.76, 0.40, 0.07)
    # ceiling lamp: a shallow tray, so every visible edge is a slope (10 triangles, the top is buried in the roof)
    cy = (ROOF_Y0 + ROOF_Y1) / 2
    top = roof_z(cy) - ROOF_T + 0.008
    verts = [(XM + sx * hx, cy + sy * hy, z) for hx, hy, z in ((0.75, 0.085, top), (0.72, 0.055, top - 0.045))
             for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    put(m, verts, [(4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "lamp", "glow")


def bench(m):
    """Rounded timber slats on two curved cast-iron ends."""
    x0, x1 = 0.62, 2.82
    xc, length = (x0 + x1) / 2, x1 - x0
    if m.lod == 2:
        m.box((length, 0.40, 0.08), (xc, 0.70, 0.47), "wood")
        m.box((length, 0.06, 0.32), (xc, 0.90, 0.80), "wood")
        for x in (x0 + 0.1, x1 - 0.1):
            m.box((0.08, 0.34, 0.43), (x, 0.72, 0.215), "slate_dark")
        return

    def slat(y, z, depth, height):
        a, b, k = depth / 2, height / 2, min(depth, height) * 0.36
        m.smallest = min(m.smallest, depth, height)
        profile = [(y - a + k, z - b), (y + a - k, z - b), (y + a, z - b + k), (y + a, z + b - k),
                   (y + a - k, z + b), (y - a + k, z + b), (y - a, z + b - k), (y - a, z - b + k)]
        if m.lod:
            profile = [(y - a, z - b), (y + a, z - b), (y + a, z + b), (y - a, z + b)]
        extrude(m, profile, "X", x0, x1, "wood", c=0.016)

    for y in (0.548, 0.690, 0.832):
        slat(y, 0.475, 0.122, 0.062)
    for z, y in ((0.715, 0.880), (0.892, 0.905)):
        slat(y, z, 0.058, 0.148)
    side = [(0.52, 0.0), (0.64, 0.0), (0.66, 0.30), (0.72, 0.37), (0.80, 0.34), (0.85, 0.0), (0.97, 0.0),
            (0.945, 0.45), (0.975, 0.95), (0.945, 0.985), (0.915, 0.96), (0.86, 0.45), (0.54, 0.45), (0.51, 0.41)]
    for x in (x0 + 0.10, x1 - 0.10):
        extrude(m, side, "X", x - 0.04, x + 0.04, "slate_dark", c=0.016)
        # arm rest: one curled bar from the seat front to the back
        path = [(x, 0.57, 0.46), (x, 0.515, 0.62), (x, 0.56, 0.695), (x, 0.74, 0.69), (x, 0.90, 0.70)]
        sweep(m, path if m.lod == 0 else path[::2], 0.036, 6, "slate_dark")


def sweep(m, points, radius, segments, colour):
    """A capped round bar along a path in a Y-Z plane."""
    m.smallest = min(m.smallest, 2 * radius)
    n = segments if m.lod == 0 else 4
    pts = [Vector(p) for p in points]
    verts, faces = [], []
    for i, p in enumerate(pts):
        t = (pts[min(len(pts) - 1, i + 1)] - pts[max(0, i - 1)]).normalized()
        u = Vector((1, 0, 0))
        v = t.cross(u)
        verts += [p + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * radius for k in range(n)]
    for i in range(len(pts) - 1):
        a, b = i * n, (i + 1) * n
        faces += [(a + k, a + (k + 1) % n, b + (k + 1) % n, b + k) for k in range(n)]
    faces.append(tuple(reversed(range(n))))
    faces.append(tuple(range((len(pts) - 1) * n, len(pts) * n)))
    solid(m, verts, faces, lambda i: (colour, True))


def litter_bin(m):
    """A bellied tin bin with raised staves and a domed lid."""
    c = BIN
    n = 14
    if m.lod == 2:
        lathe(m, c, [(0.24, 0.0), (0.27, 0.86)], n, "slate", smooth=False)
        lathe(m, c, [(0.29, 0.98), (0.0, 1.17)], n, "slate_dark", smooth=False)
        return
    lathe(m, c, [(0.245, 0.0), (0.252, 0.05), (0.205, 0.085)], n, "slate_dark")
    lathe(m, c, [(0.208, 0.08), (0.258, 0.16), (0.272, 0.74), (0.255, 0.81)], n, "slate")
    for z, r in ((0.20, 0.284), (0.72, 0.294)) if m.lod == 0 else ((0.62, 0.290),):
        lathe(m, c, [(r - 0.03, z - 0.04), (r, z - 0.018), (r, z + 0.018), (r - 0.03, z + 0.04)], n, "ochre")
    if m.lod == 0:
        for k in range(8):                                             # staves
            a = 2 * math.pi * (k + 0.5) / 8
            dx, dy = math.cos(a), math.sin(a)
            tx, ty = -dy * 0.035, dx * 0.035
            verts = [(c[0] + dx * r + tx * s, c[1] + dy * r + ty * s, z)
                     for r, z in ((0.258, 0.24), (0.268, 0.68)) for s in (-1, 1)]
            verts += [(c[0] + dx * r, c[1] + dy * r, z) for r, z in ((0.292, 0.25), (0.302, 0.67))]
            put(m, verts, [(0, 4, 5, 2), (4, 1, 3, 5), (0, 1, 4), (2, 5, 3)], "slate")
    lathe(m, c, [(0.255, 0.81), (0.21, 0.82), (0.21, 0.875), (0.0, 0.875)], n, "ink", smooth=False)
    for dx in (-0.235, 0.235):
        beam(m, (0.055, 0.10, 0.22), (c[0] + dx, c[1], 0.93), "slate_dark")
    lathe(m, c, [(0.22, 1.01), (0.30, 1.015), (0.31, 1.05), (0.27, 1.11), (0.15, 1.165), (0.0, 1.18)], n, "slate_dark")
    lathe(m, c, [(0.0, 1.01), (0.22, 1.01)], n, "slate_dark", smooth=False)
    if m.lod == 0:
        lathe(m, c, [(0.035, 1.17), (0.06, 1.205), (0.045, 1.24), (0.0, 1.252)], 8, "ochre")


def board(m):
    """A framed timetable case under an arched hood, on two round legs."""
    x, y = BOARD
    for dx in (-0.30, 0.30):
        m.smallest = min(m.smallest, 0.08)
        lathe(m, (x + dx, y), [(0.04, 0.0), (0.04, 0.84)], 8, "slate_dark")
        if m.lod == 0:
            lathe(m, (x + dx, y), [(0.085, 0.0), (0.08, 0.035), (0.042, 0.085)], 8, "slate_dark")
    if m.lod == 0:
        m.box((0.60, 0.04, 0.05), (x, y, 0.38), "slate_dark", bevel=0, surface="plastic")
    m.box((0.82, 0.07, 1.00), (x, y, 1.35), "slate_dark", bevel=0.02, surface="plastic")      # case
    if m.lod < 2:                                                                            # raised frame
        for dx in (-0.425, 0.425):
            beam(m, (0.085, 0.14, 1.04), (x + dx, y, 1.35), "slate_dark", axis="Z", c=0.028)
        for z, h in ((0.845, 0.095), (1.845, 0.085)):
            beam(m, (0.94, 0.135, h), (x, y, z), "slate_dark", axis="X", c=0.028)
    arc = {0: (0.40, 0.22, 0.0, -0.22, -0.40), 1: (0.28, 0.0, -0.28), 2: (0.0,)}[m.lod]
    hood = [(x - 0.54, 1.88), (x + 0.54, 1.88), (x + 0.54, 1.945)]
    hood += [(x + u, 1.945 + 0.14 * (1 - (u / 0.54) ** 2)) for u in arc] + [(x - 0.54, 1.945)]
    extrude(m, hood, "Y", y - 0.105, y + 0.105, "slate", c=0.03)
    if m.lod == 0:
        lathe(m, (x, y), [(0.035, 2.08), (0.06, 2.115), (0.0, 2.165)], 8, "ochre")
    back = ((x, y + 0.035, 1.35), (-1, 0, 0), (0, 0, 1))
    if m.lod < 2:
        paint(m, back, rect(-0.38, -0.40, 0.38, -0.30), "ochre", 0.004)
    if m.lod == 0:
        paint(m, back, rounded(-0.23, -0.02, 0.23, 0.40, 0.08, steps=2), "stone", 0.004)
        emblem(m, ((x, y + 0.035, 1.35 + 0.17), (-1, 0, 0), (0, 0, 1)), "slate_dark", "stone", "ochre", lift=0.008)
    # front: signage, recessed inside the frame: the company header and the same amber route box as on the bus
    frame = ((x, y - 0.035, 1.35), (1, 0, 0), (0, 0, 1))
    paint(m, frame, rect(-0.38, -0.46, 0.38, 0.46), "paper", 0.004)
    paint(m, frame, rect(-0.38, 0.26, 0.38, 0.46), "teal", 0.008)
    bus_pictogram(m, ((x - 0.20, y - 0.035, 1.35 + 0.362), (1, 0, 0), (0, 0, 1)), 0.20, "off_white", "teal", "amber", 0.012)
    paint(m, frame, rect(0.02, 0.28, 0.35, 0.44), "amber", 0.012)
    lettering(m, ((x + 0.185, y - 0.035, 1.35 + 0.36), (1, 0, 0), (0, 0, 1)), ROUTE, 0.12, 0.022, "ink", 0.016, 0.28)
    if m.lod:
        for k in range(3):
            paint(m, frame, rect(-0.32, 0.13 - k * 0.17, 0.32, 0.19 - k * 0.17), "ink", 0.008)
        return
    widths = [(0.12, 0.10, 0.13), (0.10, 0.13, 0.09), (0.13, 0.09, 0.12), (0.09, 0.12, 0.11), (0.12, 0.11, 0.08),
              (0.11, 0.08, 0.13)]
    for row, cols in enumerate(widths):
        v = 0.18 - row * 0.08
        paint(m, frame, rect(-0.33, v, -0.23, v + 0.04), "slate", 0.008)
        for k, w in enumerate(cols):
            u = -0.18 + k * 0.18
            paint(m, frame, rect(u, v + 0.008, u + w, v + 0.032), "ink", 0.008)
    paint(m, frame, rect(-0.31, -0.385, 0.31, -0.355), "teal", 0.008)          # route diagram
    for k in range(5):
        u = -0.30 + k * 0.15
        paint(m, frame, disc(u, -0.37, 0.042 if k == 1 else 0.03, 8), "amber" if k == 1 else "teal", 0.012)


def side_frames(x, y, z, hx):
    """The two faces of a sign that look up and down the road (+X and -X)."""
    return [((x + hx, y, z), (0, 1, 0), (0, 0, 1)), ((x - hx, y, z), (0, -1, 0), (0, 0, 1))]


def sign_disc(m, x, y, z):
    """The sign head: a thick teal ring around two recessed amber faces, turned about the road (X) axis."""
    n = {0: 20, 1: 12, 2: 8}[m.lod]
    face_r, face_x = HEAD_R - 0.11, 0.07
    ring = [(face_r, -face_x), (face_r + 0.025, -HEAD_HX), (HEAD_R - 0.035, -HEAD_HX), (HEAD_R, -HEAD_HX + 0.04),
            (HEAD_R, HEAD_HX - 0.04), (HEAD_R - 0.035, HEAD_HX), (face_r + 0.025, HEAD_HX), (face_r, face_x)]
    if m.lod:
        ring = [ring[0], (HEAD_R, -HEAD_HX), (HEAD_R, HEAD_HX), ring[-1]]
    angle = [2 * math.pi * (i + 0.5) / n for i in range(n)]
    verts = [(x + dx, y + r * math.cos(a), z + r * math.sin(a)) for r, dx in ring for a in angle]
    faces = []
    for k in range(len(ring) - 1):
        a, b = k * n, (k + 1) * n
        faces += [(a + i, b + i, b + (i + 1) % n, a + (i + 1) % n) for i in range(n)]
    put(m, verts, faces, "teal", smooth=True)
    for side in (-1, 1):
        rim = [(x + side * face_x, y + face_r * math.cos(a), z + face_r * math.sin(a)) for a in angle]
        fan = [(i, (i + 1) % n, n) if side > 0 else ((i + 1) % n, i, n) for i in range(n)]
        put(m, rim + [(x + side * face_x, y, z)], fan, "amber")
        m.flat.add(len(m.parts) - 1)                           # no occlusion: the face must stay bright at distance


def sign(m):
    """A tall post, a two-sided route plate and a big round bus-stop disc, both facing along the road."""
    x, y = SIGN
    c = (x, y)
    lathe(m, c, [(0.22, 0.0), (0.22, 0.07), (0.17, 0.12), (0.095, 0.28)], 8, "slate_dark", smooth=False, turn=0.5)
    lathe(m, c, [(0.085, 0.12), (0.085, PLATE_Z0 + 0.01)], 10, "teal")
    if m.lod == 0:
        for z in (3.72,):
            lathe(m, c, [(0.085, z - 0.07), (0.112, z - 0.045), (0.112, z + 0.045), (0.085, z + 0.07)], 10, "amber")
    # route plate: the same amber box and ink digits as the bus's own route number
    mid = (PLATE_Z0 + PLATE_Z1) / 2
    m.box((0.16, 0.74, PLATE_Z1 - PLATE_Z0), (x, y, mid), "amber", bevel=0.045, surface="paint_vehicle")
    for frame in side_frames(x, y, mid, 0.08):
        lettering(m, frame, ROUTE, 0.23, 0.052, "ink", 0.005, 0.60)
    neck = HEAD_Z - HEAD_R - PLATE_Z1 + 0.08
    beam(m, (0.12, 0.16, neck), (x, y, PLATE_Z1 + neck / 2 - 0.02), "teal", c=0.03)
    sign_disc(m, x, y, HEAD_Z)
    for frame in side_frames(x, y, HEAD_Z + 0.02, 0.07):
        bus_pictogram(m, frame, 1.20, "ink", "amber", "paper")
    # a little lamp on top, so the stop can be found at night
    top = HEAD_Z + HEAD_R
    lathe(m, c, [(0.06, top - 0.02), (0.11, top + 0.02), (0.085, top + 0.04)], 8, "teal")
    lathe(m, c, [(0.085, top + 0.035), (0.07, top + 0.10), (0.0, HEAD_TOP - HEAD_R - HEAD_Z + top)], 8, "lamp",
          kind="glow")


def paving(m):
    """Painted kerb-side dashes and a ribbed boarding pad next to the sign.  No collider: it is walked over."""
    for k in range(10):
        paint(m, ((-3.36 + k * 0.70, -1.07, 0.0), (1, 0, 0), (0, 1, 0)), rect(0, -0.05, 0.44, 0.05), "paper", 0.012)
    m.box((1.20, 0.62, 0.03), (-2.05, -0.63, 0.015), "stone", bevel=0.01)
    if m.lod == 2:
        return
    for k in range(6):
        x = -2.05 - 0.475 + k * 0.19
        profile = [(x - 0.04, 0.018), (x + 0.04, 0.018), (x + 0.02, 0.05), (x - 0.02, 0.05)]
        extrude(m, profile, "Y", -0.89, -0.37, "kerb", c=0.008 if m.lod == 0 else 0)


# ------------------------------------------------------------------ props: pivot, builder, colliders (world space)
PROPS = [
    ("Shelter", ((XL + XR) / 2, (YF + YB) / 2, 0.0), shelter, [
        ((XR - XL + 0.10, 0.10, 2.35), ((XL + XR) / 2, YB, 1.175)),        # back wall with its posts
        ((0.08, YB - YF - 0.10, 2.10), (XR, (YF + YB) / 2, 1.05)),         # side wall
        ((0.10, 0.10, 2.27), (XL, YF, 1.135)),                             # front posts
        ((0.10, 0.10, 2.27), (XR, YF, 1.135))]),
    ("Sign", (SIGN[0], SIGN[1], 0.0), sign, [
        ((0.22, 0.22, PLATE_Z0), (SIGN[0], SIGN[1], PLATE_Z0 / 2)),        # post
        ((2 * HEAD_HX, 2 * HEAD_R, HEAD_TOP - PLATE_Z0), (SIGN[0], SIGN[1], (HEAD_TOP + PLATE_Z0) / 2))]),   # head
    ("Bench", (1.72, 0.74, 0.0), bench, [((2.20, 0.45, 0.96), (1.72, 0.74, 0.48))]),
    ("Bin", (BIN[0], BIN[1], 0.0), litter_bin, [((0.62, 0.62, 1.25), (BIN[0], BIN[1], 0.625))]),
    ("Board", (BOARD[0], BOARD[1], 0.0), board, [((1.08, 0.21, 2.16), (BOARD[0], BOARD[1], 1.08))]),
    ("Paving", (0.0, -0.75, 0.0), paving, []),
]
PROP_BUDGETS = {"LOD0": 800, "LOD1": 300}                          # style bible: prop 800 / 300 / culled
ASSET_BUDGETS = {"LOD0": 4000, "LOD1": 1500, "LOD2": 700}          # five props; the paving is counted inside these
LODS = (0, 1, 2)


# ------------------------------------------------------------------ baked occlusion into a superset of the kit atlas
AO_MIN, AO_FLOOR, AO_REACH, AO_STRENGTH, AO_INSET = 0.60, 0.68, 0.24, 0.80, 0.07
AO_ROWS = (4, 28)                                 # rows of a 64 px cell; the centre (32) and above are full colour


def hemisphere(count=32):
    out = []
    for i in range(count):
        r, a = math.sqrt((i + 0.5) / count), i * 2.399963229728653
        out.append(Vector((r * math.cos(a), math.sqrt(max(0.0, 1 - r * r)), r * math.sin(a))))
    return out


RAYS = hemisphere()


def save_atlas(path):
    image = bpy.data.images.new("tt_toybox_palette", tb.GRID * tb.CELL, tb.GRID * tb.CELL, alpha=False)
    size = tb.GRID * tb.CELL
    pixels = [0.5, 0.5, 0.5, 1.0] * size ** 2
    lo, hi = AO_ROWS
    for index, name in enumerate(tb.COLOURS):
        r, g, b = tb.srgb(name)
        for row in range(tb.CELL):
            t = min(1.0, max(0.0, (row - lo) / (hi - lo)))
            k = AO_MIN + (1.0 - AO_MIN) * t
            start = (((index // tb.GRID) * tb.CELL + row) * size + (index % tb.GRID) * tb.CELL) * 4
            pixels[start:start + tb.CELL * 4] = [r * k, g * k, b * min(1.0, k + 0.035 * (1 - t)), 1.0] * tb.CELL
    image.pixels = pixels
    image.filepath_raw = str(Path(path).resolve())
    image.file_format = "PNG"
    image.save()
    return image


def occlusion(model):
    """Per face corner light factor.  A prop is occluded by itself and by the ground, never by its neighbours."""
    verts, faces = [Vector(p) for p in ((-20, -20, -0.001), (20, -20, -0.001), (20, 20, -0.001), (-20, 20, -0.001))], []
    faces.append([0, 1, 2, 3])
    for index, (pv, pf, _, kind, _, _) in enumerate(model.parts):
        if kind == "glass" or index in model.painted:
            continue
        base = len(verts)
        verts += pv
        faces += [[base + i for i in f] for f in pf]
    tree = BVHTree.FromPolygons(verts, faces)
    result, cache = [], {}
    for index, (pv, pf, _, kind, _, _) in enumerate(model.parts):
        for f in pf:
            if kind != "toy" or index in model.flat:
                result.append([1.0] * len(f))
                continue
            pts = [pv[i] for i in f]
            n = polygon_normal(pts)
            centre = sum(pts, Vector()) / len(pts)
            values = []
            for p in pts:
                to = centre - p
                if to.length > 1e-6:
                    p = p + to * min(0.45, AO_INSET / to.length)
                key = (tuple(round(a, 3) for a in p), tuple(round(a, 2) for a in n))
                if key not in cache:
                    ref = Vector((0, 1, 0)) if abs(n.y) < 0.9 else Vector((1, 0, 0))
                    tx = ref.cross(n).normalized()
                    tz = n.cross(tx)
                    total, inside = 0.0, 0
                    for ray in RAYS:
                        d = tx * ray.x + n * ray.y + tz * ray.z
                        hit, hit_n, _, dist = tree.ray_cast(p + n * 0.004, d, AO_REACH)
                        if hit is not None:
                            back = hit_n.dot(d) > 0
                            inside += back
                            total += 1.0 - dist / AO_REACH
                    # a corner buried inside another part says nothing about the visible surface around it
                    cache[key] = None if inside > 0.5 * len(RAYS) else max(AO_FLOOR, 1.0 - AO_STRENGTH * total / len(RAYS))
                values.append(cache[key])
            seen = [v for v in values if v is not None]
            fill = sum(seen) / len(seen) if seen else 1.0
            result.append([fill if v is None else v for v in values])
    return result


def uv_of(colour, ao, corner, corners):
    """A tiny, never degenerate UV polygon inside the colour's cell, at the row that matches the occlusion."""
    index = tb.COLOURS.index(colour)
    cx, cy = index % tb.GRID, index // tb.GRID
    lo, hi = AO_ROWS
    t = min(1.0, max(0.0, (ao - AO_MIN) / (1.0 - AO_MIN)))
    angle = 2 * math.pi * corner / corners
    size = tb.GRID * tb.CELL
    return (((cx + 0.5) * tb.CELL + 9.0 * math.cos(angle)) / size,
            (cy * tb.CELL + lo + t * (hi - lo) + 0.5 + 0.3 * math.sin(angle)) / size)


def mesh_object(name, model, mats, pivot):
    """As tb.mesh_object, but local to the prop's pivot and with occlusion written into the UVs."""
    ao = occlusion(model)
    verts, faces, colours, face_mat, face_smooth, face_family = [], [], [], [], [], []
    used = [k for k in ("toy", "glass", "glow") if any(p[3] == k for p in model.parts)]
    offset = Vector(pivot)
    for part_verts, part_faces, colour, kind, smooth, family in model.parts:
        base = len(verts)
        verts += [v - offset for v in part_verts]
        for f in part_faces:
            faces.append([base + i for i in f])
            colours.append(colour)
            face_mat.append(used.index(kind))
            face_smooth.append(smooth)
            face_family.append(family)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    for kind in used:
        mesh.materials.append(mats[kind])
    uv = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.material_index = face_mat[poly.index]
        poly.use_smooth = face_smooth[poly.index]
        for k, loop in enumerate(poly.loop_indices):
            uv.data[loop].uv = uv_of(colours[poly.index], ao[poly.index][k], k, poly.loop_total)
    tb.surfaces.set_family(mesh, face_family)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = offset
    bpy.context.scene.collection.objects.link(obj)
    if model.lod < 2:
        tb.surfaces.soften(obj)
    return obj


def new_model(lod):
    model = tb.Model(lod)
    model.painted = set()
    model.flat = set()
    return model


# ------------------------------------------------------------------ build and export
def geometry_hash(objects):
    h = hashlib.sha256()
    for o in sorted(objects, key=lambda o: o.name):
        me = o.data
        h.update(o.name.encode())
        h.update(repr([tuple(round(c, 5) for c in v.co) for v in me.vertices]).encode())
        h.update(repr([(tuple(p.vertices), p.material_index) for p in me.polygons]).encode())
        for layer in me.uv_layers:
            h.update(repr([tuple(round(c, 5) for c in d.uv) for d in layer.data]).encode())
    return h.hexdigest()


def produce():
    OUT.mkdir(parents=True, exist_ok=True)
    REPORT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    atlas = save_atlas(OUT / "tt_toybox_palette.png")
    mats = tb.materials(atlas)
    made, hulls, smallest = {}, {}, 1e9
    for prop, pivot, builder, colliders in PROPS:
        for lod in LODS:
            model = new_model(lod)
            builder(model)
            suffix = "" if lod == 0 else f"_LOD{lod}"
            made[prop, lod] = mesh_object(f"{NAME}_{prop}{suffix}", model, mats, pivot)
            if lod == 0:
                smallest = min(smallest, model.smallest)
        hulls[prop] = []
        for i, (size, centre) in enumerate(colliders):
            model = new_model(2)
            model.box(size, centre, "slate", bevel=0)
            hulls[prop].append(mesh_object(f"UCX_{NAME}_{prop}_{i:02d}", model, mats, pivot))
    bpy.context.view_layer.update()
    lod0 = [made[prop, 0] for prop, *_ in PROPS]
    everything = list(made.values()) + [h for group in hulls.values() for h in group]
    digest = geometry_hash(everything)
    triangles = {f"LOD{lod}": {prop: len(made[prop, lod].data.loop_triangles) or
                               sum(len(p.vertices) - 2 for p in made[prop, lod].data.polygons) for prop, *_ in PROPS}
                 for lod in LODS}

    tb.export_fbx(OUT / f"{NAME}.fbx", everything)
    tb.export_glb(REPORT / f"{NAME}_LOD0.glb", lod0)
    files = [OUT / f"{NAME}.fbx"]
    for prop, pivot, *_ in PROPS:                                  # each prop alone, at its own origin
        group = [made[prop, lod] for lod in LODS] + hulls[prop]
        for o in group:
            o.location = (0, 0, 0)
        made[prop, 0].name = f"{NAME}_{prop}_LOD0"                 # Unity builds a LODGroup from these names
        tb.export_fbx(OUT / f"{NAME}_{prop}.fbx", group)
        tb.export_glb(REPORT / f"{NAME}_{prop}_LOD0.glb", [made[prop, 0]])
        made[prop, 0].name = f"{NAME}_{prop}"
        for o in group:
            o.location = pivot
        files.append(OUT / f"{NAME}_{prop}.fbx")
    files.append(OUT / "tt_toybox_palette.png")
    bpy.context.view_layer.update()

    corners = [o.matrix_world @ Vector(c) for o in lod0 for c in o.bound_box]
    low = [round(min(c[i] for c in corners), 4) for i in range(3)]
    high = [round(max(c[i] for c in corners), 4) for i in range(3)]
    totals = {level: sum(parts.values()) for level, parts in triangles.items()}
    materials_used = sorted({m.name for o in lod0 for m in o.data.materials})
    report = {
        "asset": NAME, "blender": bpy.app.version_string, "route": ROUTE, "triangles": totals,
        "components_triangles": triangles, "component_budgets": PROP_BUDGETS, "asset_budgets": ASSET_BUDGETS,
        "materials": materials_used, "glass_alpha": GLASS_ALPHA, "bounds_zup_m": {"min": low, "max": high},
        "size_zup_m": [round(high[i] - low[i], 4) for i in range(3)],
        "colliders": sum(len(g) for g in hulls.values()), "thinnest_part_m": round(smallest, 4),
        "lod0_objects": [o.name for o in lod0],
        "lower_levels": [[made[prop, lod].name for prop, *_ in PROPS] for lod in LODS[1:]],
        "pivots_zup_m": {prop: [round(a, 3) for a in pivot] for prop, pivot, *_ in PROPS},
        "geometry_sha256": digest,
        "painted_graphics_note": "pictograms, digits, shine stripes and timetable lines are flat paint, not parts",
        "review_note": "renders add a street, BM_ShopHouse, G01 gertrude and the 14.5 m bus; none of them is exported",
    }
    (REPORT / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    manifest = {"asset": NAME, "stage": "benchmark candidate: not production until the owner approves it",
                "units": "metres", "route": ROUTE, "glass_alpha": GLASS_ALPHA,
                "files": [{"file": f.name, "bytes": f.stat().st_size, "sha256": tb.sha256(f)} for f in files],
                "triangles": totals, "props": {prop: {level: triangles[level][prop] for level in triangles}
                                               for prop, *_ in PROPS},
                "materials": materials_used,
                "provenance": "Generated by ASSET_PIPELINE_RECIPES/benchmarks/bus_stop/make.py with Blender; route "
                              "digits use the city bus recipe's stroke font. No external models, textures, fonts or "
                              "AI generation."}
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    print("TT_REPORT " + json.dumps(report))
    for o in [made[prop, lod] for prop, *_ in PROPS for lod in LODS[1:]] + [h for g in hulls.values() for h in g]:
        o.hide_render = True
    return report, made


def main():
    report, made = produce()
    over = {f"{level} {prop}": n for level, limit in PROP_BUDGETS.items()
            for prop, n in report["components_triangles"][level].items() if n > limit}
    over.update({level: n for level, n in report["triangles"].items() if n > ASSET_BUDGETS[level]})
    print("TT_COMPONENTS", report["components_triangles"], report["triangles"], "OVER_BUDGET", over)
    if not NO_RENDERS:
        import review
        wanted = argument("--shots", "")
        (REPORT / "work").mkdir(exist_ok=True)
        review.renders(made, ROOT, REPORT / "work", [prop for prop, *_ in PROPS], int(argument("--samples", "32")),
                       tuple(wanted.split(",")) if wanted else ())
    assert not over, over


sys.path.insert(0, str(HERE))
main()
