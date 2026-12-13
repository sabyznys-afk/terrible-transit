"""Low-polygon architectural parts of the Toybox Transit town (buildings and storefront props).

Used by town/buildings/make.py, town/buildings/props.py and benchmarks/building/make.py.  Everything feeds the shared
kit (benchmarks/common/toybox.py, read only): one palette, three materials, surface families, weighted normals.

Blender space: metres, Z up, front faces -Y.  A wall is a Face: u runs to the right as seen from outside, z is up,
d is the distance out of the wall (negative = behind the wall face).  Parts fixed to something are built without the
hidden back faces.  Every primitive knows the level of detail: m.lod 0 is the full part, 1 a flat stand-in.

Lettering is our own stroke alphabet on a 4 x 6 grid, raised from its board (the style bible forbids engine fonts).
"""
import math
import sys
from pathlib import Path

from mathutils import Vector
from mathutils.geometry import tessellate_polygon

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "ASSET_PIPELINE_RECIPES/benchmarks/common"))
import toybox as tb  # noqa: E402

UP = Vector((0, 0, 1))


# ---------------------------------------------------------------- the basic part
def _newell(points):
    n = Vector((0, 0, 0))
    for a, b in zip(points, points[1:] + points[:1]):
        n += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
    return n


def add(m, verts, faces, colour, kind="toy", smooth=False, thick=None, surface=None):
    """Appends one part.  Polygons with more than four corners are triangulated here, so concave ones are safe."""
    assert colour in tb.PALETTE, colour
    verts = [Vector(v) for v in verts]
    out = []
    for face in faces:
        if len(face) <= 4:
            out.append(tuple(face))
            continue
        pts = [verts[i] for i in face]
        normal = _newell(pts)
        for tri in tessellate_polygon([pts]):
            a, b, c = (pts[i] for i in tri)
            flip = (b - a).cross(c - a).dot(normal) < 0
            out.append(tuple(face[i] for i in (reversed(tri) if flip else tri)))
    if thick is not None:
        m.smallest = min(m.smallest, abs(thick))
    family = surface or ("lamp" if kind == "glow" else tb.FAMILY_OF.get(colour, "matte"))
    m.parts.append((verts, out, colour, kind, smooth, family))


class Face:
    def __init__(self, origin, u, n):
        self.o, self.u, self.n = Vector(origin), Vector(u).normalized(), Vector(n).normalized()

    def p(self, u, z, d=0.0):
        return self.o + self.u * u + UP * z + self.n * d


def faces_of(half_x, half_y, cx=0.0, cy=0.0):
    """Front, back, right (+X) and left wall planes of a box."""
    return (Face((cx, cy - half_y, 0), (1, 0, 0), (0, -1, 0)), Face((cx, cy + half_y, 0), (-1, 0, 0), (0, 1, 0)),
            Face((cx + half_x, cy, 0), (0, 1, 0), (1, 0, 0)), Face((cx - half_x, cy, 0), (0, -1, 0), (-1, 0, 0)))


def rect_pts(u0, u1, z0, z1):
    return [(u0, z0), (u1, z0), (u1, z1), (u0, z1)]


def arch_pts(u0, u1, z0, z1, rise=None, n=4):
    """A window or door outline with an arched head; rise = height of the arch (default a half circle)."""
    w = (u1 - u0) / 2
    rise = w if rise is None else rise
    cu, spring = (u0 + u1) / 2, z1 - rise
    arc = [(cu + w * math.cos(math.pi * i / n), spring + rise * math.sin(math.pi * i / n)) for i in range(n + 1)]
    return [(u0, z0), (u1, z0)] + arc


def offset(outline, dist):
    """Mitred offset of a counter-clockwise outline; positive = inwards."""
    out, n = [], len(outline)
    for i in range(n):
        p, a, b = Vector(outline[i]), Vector(outline[i - 1]), Vector(outline[(i + 1) % n])
        d0, d1 = (p - a).normalized(), (b - p).normalized()
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        mid = n0 + n1
        mid = n0 if mid.length < 1e-6 else mid.normalized()
        out.append(tuple(p + mid * (dist / max(0.45, mid.dot(n0)))))
    return out


def poly(m, f, pts, d, colour, kind="toy", surface=None):
    """A flat polygon [(u, z)], counter-clockwise, facing out of the wall."""
    add(m, [f.p(u, z, d) for u, z in pts], [tuple(range(len(pts)))], colour, kind, surface=surface)


def quad(m, f, u0, u1, z0, z1, d, colour, kind="toy", surface=None):
    poly(m, f, rect_pts(u0, u1, z0, z1), d, colour, kind, surface)


def paint(m, f, a, b, width, d, colour, kind="toy"):
    """A painted line: one flat quad, lengthened by half its width."""
    du, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(du, dz)
    du, dz, h = du / length * width / 2, dz / length * width / 2, width / 2
    poly(m, f, [(a[0] - du + dz, a[1] - dz - du), (b[0] + du + dz, b[1] + dz - du),
                (b[0] + du - dz, b[1] + dz + du), (a[0] - du - dz, a[1] - dz + du)], d, colour, kind)


def band(m, f, outer, inner, d_outer, d_inner, colour, surface=None, thick=None):
    """Quads joining two outlines with the same number of corners (frames, chamfers, sides, reveals)."""
    n = len(outer)
    verts = [f.p(u, z, d_outer) for u, z in outer] + [f.p(u, z, d_inner) for u, z in inner]
    add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], colour, surface=surface, thick=thick)


def extrude(m, f, outline, d0, d1, colour, c=0.0, kind="toy", skip=(), surface=None, smooth=False, back=False):
    """An outline raised from d0 to d1 with an optional chamfer on the front edge; skip = edge indices not built."""
    n = len(outline)
    c = c if m.lod == 0 else 0
    rings = [(outline, d0), (outline, d1 - c), (offset(outline, c), d1)] if c else [(outline, d0), (outline, d1)]
    verts = [f.p(u, z, d) for ring, d in rings for u, z in ring]
    faces = []
    for r in range(len(rings) - 1):
        faces += [(r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i)
                  for i in range(n) if i not in skip]
    top = (len(rings) - 1) * n
    faces.append(tuple(range(top, top + n)))
    if back:
        faces.append(tuple(reversed(range(n))))
    add(m, verts, faces, colour, kind, smooth, thick=d1 - d0, surface=surface)


def slab(m, f, u0, u1, z0, z1, d0, d1, colour, c=0.02, hide="", kind="toy", surface=None):
    """A block on a wall; hide = sides never seen (B bottom, R right, T top, L left)."""
    if m.lod:
        c = 0
    skip = tuple(i for i, s in enumerate("BRTL") if s in hide)
    m.smallest = min(m.smallest, u1 - u0, z1 - z0)
    extrude(m, f, rect_pts(u0, u1, z0, z1), d0, d1, colour, c=c, kind=kind, skip=skip, surface=surface)


def moulding(m, f, u0, u1, profile, colour, caps=True, surface=None):
    """A profile [(d, z)] from bottom to top, run along the wall from u0 to u1 (cornices, sills, string courses)."""
    if m.lod and len(profile) > 4:
        dmax = max(d for d, _ in profile) * 0.85
        profile = [profile[0], (dmax, profile[0][1]), (dmax, profile[-1][1]), profile[-1]]
    n = len(profile)
    verts = [f.p(u0, z, d) for d, z in profile] + [f.p(u1, z, d) for d, z in profile]
    faces = [(i, n + i, n + i + 1, i + 1) for i in range(n - 1)]
    if caps:
        faces += [tuple(range(n)), tuple(reversed(range(n, 2 * n)))]
    add(m, verts, faces, colour, thick=max(d for d, _ in profile), surface=surface)


def extrude_x(m, profile, x0, x1, colour, caps=True, skip=(), surface=None):
    """A (y, z) profile, counter-clockwise seen from +X, run along X."""
    n = len(profile)
    verts = [(x0, y, z) for y, z in profile] + [(x1, y, z) for y, z in profile]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n) if i not in skip]
    if caps:
        faces += [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    add(m, verts, faces, colour, surface=surface)


def extrude_y(m, profile, y_front, y_back, colour, front=True, back=False, skip=(), surface=None):
    """An (x, z) profile, counter-clockwise seen from the front, run from y_front back to y_back."""
    n = len(profile)
    verts = [(x, y_front, z) for x, z in profile] + [(x, y_back, z) for x, z in profile]
    faces = [(n + i, n + (i + 1) % n, (i + 1) % n, i) for i in range(n) if i not in skip]
    if front:
        faces.append(tuple(range(n)))
    if back:
        faces.append(tuple(reversed(range(n, 2 * n))))
    add(m, verts, faces, colour, thick=abs(y_back - y_front), surface=surface)


def ccw(profile):
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(profile, profile[1:] + profile[:1]))
    return profile if area > 0 else list(reversed(profile))


def box(m, x0, x1, y0, y1, z0, z1, colour, hide="b", surface=None, kind="toy"):
    """A plain axis-aligned box; hide: b bottom, t top, f front(-y), k back, l left(-x), r right."""
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    all_faces = {"b": (0, 3, 2, 1), "t": (4, 5, 6, 7), "f": (0, 1, 5, 4), "k": (2, 3, 7, 6), "l": (3, 0, 4, 7),
                 "r": (1, 2, 6, 5)}
    add(m, v, [face for key, face in all_faces.items() if key not in hide], colour, kind,
        thick=min(x1 - x0, y1 - y0, z1 - z0), surface=surface)


def tube(m, path, radius, colour, segments=8, caps=False, surface=None, radii=None, kind="toy"):
    """A round bar along 3-D points; radii = one radius per point (tapered loaves, horns, stems)."""
    if m.lod:
        segments = 4
    pts = [Vector(p) for p in path]
    closed = (pts[0] - pts[-1]).length < 1e-6
    if closed:
        pts = pts[:-1]
    n = len(pts)
    dirs = [((pts[(i + 1) % n] if closed or i < n - 1 else pts[i]) -
             (pts[i - 1] if closed or i > 0 else pts[i])).normalized() for i in range(n)]
    ref = Vector((0, 0, 1)) if abs(dirs[0].z) < 0.9 else Vector((1, 0, 0))
    side = dirs[0].cross(ref).normalized()
    verts = []
    for i in range(n):
        side = (side - dirs[i] * side.dot(dirs[i])).normalized()
        other = dirs[i].cross(side)
        r = radii[i] if radii else radius
        verts += [pts[i] + (side * math.cos(math.tau * k / segments) + other * math.sin(math.tau * k / segments)) * r
                  for k in range(segments)]
    faces = []
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        faces += [(i * segments + k, i * segments + (k + 1) % segments, j * segments + (k + 1) % segments,
                   j * segments + k) for k in range(segments)]
    if caps and not closed:
        faces += [tuple(reversed(range(segments))), tuple(range((n - 1) * segments, n * segments))]
    add(m, verts, faces, colour, kind, True, thick=2 * (max(radii) if radii else radius), surface=surface)


def lathe(m, centre, profile, colour, segments=10, top=True, bottom=False, surface=None, kind="toy", arc=1.0, turn=0.0):
    """A turned shape: profile [(radius, z)] from bottom to top around a vertical axis."""
    if m.lod:
        segments = 5 if segments >= 10 else 4
        if len(profile) > 3:
            profile = [profile[0], max(profile[1:-1], key=lambda p: p[0]), profile[-1]]
    cx, cy, cz = centre
    full = arc >= 0.999
    count = segments if full else segments + 1
    verts = []
    for r, z in profile:
        verts += [(cx + r * math.cos(turn + math.tau * arc * k / segments),
                   cy + r * math.sin(turn + math.tau * arc * k / segments), cz + z) for k in range(count)]
    faces = []
    for i in range(len(profile) - 1):
        for k in range(segments):
            a, b = i * count + k, i * count + (k + 1) % count
            faces.append((a, b, b + count, a + count))
    if top and profile[-1][0] > 1e-4:
        faces.append(tuple(range((len(profile) - 1) * count, len(profile) * count)))
    if bottom and profile[0][0] > 1e-4:
        faces.append(tuple(reversed(range(count))))
    add(m, verts, faces, colour, kind, True, surface=surface)


_T = (1 + 5 ** 0.5) / 2
_ICO = [Vector(v).normalized() for v in ((-1, _T, 0), (1, _T, 0), (-1, -_T, 0), (1, -_T, 0), (0, -1, _T), (0, 1, _T),
                                         (0, -1, -_T), (0, 1, -_T), (_T, 0, -1), (_T, 0, 1), (-_T, 0, -1), (-_T, 0, 1))]
_ICO_F = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
          (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7),
          (9, 8, 1)]
# an icosahedron standing on a point, without the five faces underneath: fruit and foliage resting on something
_R, _H = 2 / 5 ** 0.5, 1 / 5 ** 0.5
_DOME = ([Vector((0, 0, 1))]
         + [Vector((_R * math.cos(math.tau * i / 5), _R * math.sin(math.tau * i / 5), _H)) for i in range(5)]
         + [Vector((_R * math.cos(math.tau * (i + 0.5) / 5), _R * math.sin(math.tau * (i + 0.5) / 5), -_H))
            for i in range(5)])
_DOME_F = ([(0, 1 + i, 1 + (i + 1) % 5) for i in range(5)]
           + [(1 + i, 6 + i, 1 + (i + 1) % 5) for i in range(5)]
           + [(6 + i, 6 + (i + 1) % 5, 1 + (i + 1) % 5) for i in range(5)])
_OCT = [Vector(v) for v in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
_OCT_F = [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)]


def ico(m, centre, radii, colour, surface=None, kind="toy", yaw=0.0, sat=False):
    """A 20-triangle smooth ball (fruit, loaves, foliage); sat = it rests in a heap, so the underside is left out."""
    c, s = math.cos(yaw), math.sin(yaw)
    verts = []
    for v in _DOME if sat else _ICO:
        x, y = v.x * radii[0], v.y * radii[1]
        verts.append(Vector(centre) + Vector((x * c - y * s, x * s + y * c, v.z * radii[2])))
    add(m, verts, _DOME_F if sat else _ICO_F, colour, kind, True, thick=2 * min(radii), surface=surface)


def octa(m, centre, radii, colour, surface=None, kind="toy"):
    """An 8-triangle bud or knob."""
    add(m, [Vector(centre) + Vector((v.x * radii[0], v.y * radii[1], v.z * radii[2])) for v in _OCT], _OCT_F, colour,
        kind, True, thick=2 * min(radii), surface=surface)


# ---------------------------------------------------------------- lettering
GLYPHS = {
    "A": ["00 04 16 36 44 40", "02 42"], "B": ["00 06 36 45 44 33 03", "33 42 41 30 00"],
    "C": ["45 36 16 05 01 10 30 41"], "D": ["00 06 26 44 42 20 00"], "E": ["46 06 00 40", "03 33"],
    "F": ["46 06 00", "03 33"], "G": ["45 36 16 05 01 10 30 41 43 23"], "H": ["00 06", "40 46", "03 43"],
    "I": ["20 26"], "K": ["00 06", "46 02", "13 40"], "L": ["06 00 40"], "M": ["00 06 23 46 40"],
    "N": ["00 06 40 46"], "O": ["10 30 41 45 36 16 05 01 10"], "P": ["00 06 36 45 44 33 03"],
    "R": ["00 06 36 45 44 33 03", "23 40"], "S": ["45 36 16 05 04 13 33 42 41 30 10 01"], "T": ["06 46", "26 20"],
    "U": ["06 01 10 30 41 46"], "V": ["06 20 46"], "W": ["06 10 23 30 46"], "Y": ["06 23 46", "23 20"],
    "0": ["10 30 41 45 36 16 05 01 10"], "1": ["15 26 20"], "2": ["05 16 36 45 44 00 40"],
    "3": ["05 16 36 45 44 33 13", "33 42 41 30 10 01"], "4": ["30 36 02 42"], "5": ["46 06 04 34 43 41 30 00"],
    "6": ["36 16 05 01 10 30 41 42 33 03"], "7": ["06 46 10"],
    "8": ["13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33"], "9": ["10 30 41 45 36 16 05 04 13 43"],
}


def text_width(text, height, stroke):
    unit = height / 6
    total = 0.0
    for ch in text:
        total += 3 * unit if ch == " " else (0.0 if ch == "I" else 2 * unit if ch == "1" else 4 * unit) + stroke + 1.2 * unit
    return total - 1.2 * unit


def _lines(text, height, stroke):
    unit = height / 6
    u = -text_width(text, height, stroke) / 2 + stroke / 2
    for ch in text:
        if ch == " ":
            u += 3 * unit
            continue
        shift = -2 * unit if ch == "I" else -1.0 * unit if ch == "1" else 0.0
        for path in GLYPHS[ch]:
            yield [(u + shift + int(t[0]) * unit, (int(t[1]) - 3) * unit) for t in path.split()]
        u += (0.0 if ch == "I" else 2 * unit if ch == "1" else 4 * unit) + stroke + 1.2 * unit


def _simplified(line, tolerance):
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


def _ribbon(line, width):
    pts = [Vector(p) for p in line]
    closed = len(pts) > 3 and (pts[0] - pts[-1]).length < 1e-6
    if closed:
        pts = pts[:-1]
    n = len(pts)
    left, right = [], []
    for i in range(n):
        d0 = (pts[i] - pts[i - 1]).normalized() if (closed or i > 0) else None
        d1 = (pts[(i + 1) % n] - pts[i]).normalized() if (closed or i < n - 1) else None
        d0, d1 = d0 or d1, d1 or d0
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        mid = n0 + n1
        mid = n0 if mid.length < 1e-6 else mid.normalized()
        off = mid * (width / 2 / max(0.5, mid.dot(n0)))
        p = pts[i]
        if not closed and i == 0:
            p = p - d1 * width / 2
        if not closed and i == n - 1:
            p = p + d0 * width / 2
        left.append(p + off)
        right.append(p - off)
    return left, right, closed


def letters(m, f, text, height, stroke, cu, cz, colour, d0, d1, fit=None, kind="toy"):
    """Raised capitals centred on (cu, cz): front faces at d1 with side walls down to d0."""
    if fit:
        k = min(1.0, fit / text_width(text, height, stroke))
        height, stroke = height * k, stroke * k
    for number, line in enumerate(_lines(text, height, stroke)):
        if m.lod:
            line = _simplified(line, height * 0.14)
        left, right, closed = _ribbon(line, stroke)
        n = len(left)
        front = d1 + 0.0006 * (number % 3)
        verts = [f.p(cu + p.x, cz + p.y, front) for p in left] + [f.p(cu + p.x, cz + p.y, front) for p in right]
        steps = range(n if closed else n - 1)
        faces = [(n + i, n + (i + 1) % n, (i + 1) % n, i) for i in steps]
        if m.lod == 0:
            verts += [f.p(cu + p.x, cz + p.y, d0) for p in left] + [f.p(cu + p.x, cz + p.y, d0) for p in right]
            for i in steps:
                j = (i + 1) % n
                faces.append((3 * n + i, 3 * n + j, n + j, n + i))        # lower edge
                if len(text) < 7 and left[j].y + left[i].y < right[j].y + right[i].y + height * 0.02:
                    faces.append((2 * n + j, 2 * n + i, i, j))            # the other edge, unless it faces the sky
            if not closed:
                faces.append((2 * n, 3 * n, n, 0))
                faces.append((4 * n - 1, 3 * n - 1, n - 1, 2 * n - 1))
        add(m, verts, faces, colour, kind, thick=stroke)


# ---------------------------------------------------------------- walls and openings
class Wall:
    """A rectangular wall with openings; windows and doors register their hole, emit() builds what is left."""

    def __init__(self, f, u0, u1, z0, z1, colour, d=0.0, surface=None):
        self.f, self.ext, self.colour, self.d, self.surface = f, (u0, u1, z0, z1), colour, d, surface
        self.holes = []

    def hole(self, u0, u1, z0, z1):
        self.holes.append((u0, u1, z0, z1))

    def emit(self, m):
        u0, u1, z0, z1 = self.ext
        if m.lod:
            quad(m, self.f, u0, u1, z0, z1, self.d, self.colour, surface=self.surface)
            return
        cuts = sorted({z0, z1} | {min(max(z, z0), z1) for h in self.holes for z in h[2:]})
        open_, done = {}, []
        for za, zb in zip(cuts, cuts[1:]):
            spans, at = [], u0
            for a, b, c, d in sorted(self.holes):
                if c < zb - 1e-6 and d > za + 1e-6:
                    if a > at + 1e-6:
                        spans.append((at, a))
                    at = max(at, b)
            if at < u1 - 1e-6:
                spans.append((at, u1))
            for key in list(open_):
                if key not in spans:
                    done.append((key, open_.pop(key), za))
            for key in spans:
                open_.setdefault(key, za)
        done += [(key, start, z1) for key, start in open_.items()]
        for (a, b), za, zb in done:
            quad(m, self.f, a, b, za, zb, self.d, self.colour, surface=self.surface)


def _spandrels(m, wall, u0, u1, z1, outline):
    """Wall pieces between an arched head and the rectangle that was cut for it."""
    arc = outline[2:]                                   # right springing ... left springing
    half = len(arc) // 2
    for corner, part in (((u1, z1), arc[:half + 1]), ((u0, z1), arc[half:])):
        pts = [wall.f.p(corner[0], corner[1], wall.d)] + [wall.f.p(u, z, wall.d) for u, z in part]
        add(m, pts, [(0, i + 1, i) for i in range(1, len(part))], wall.colour, surface=wall.surface)


def window(m, wall, cu, z0, w, h, trim="cream", glass="window", style="cross", arch=None, casing=True, sill="stone",
           head=None, shutters=None, depth=0.15, glint=True, lit=False, fine=None, plain=False, keystone=True):
    """A window with a real reveal: the frame and glazing sit `depth` behind the wall face.
    arch = height of an arched head; head = colour of a lintel with a keystone."""
    f, u0, u1, z1 = wall.f, cu - w / 2, cu + w / 2, z0 + h
    outline = arch_pts(u0, u1, z0, z1, arch) if arch else rect_pts(u0, u1, z0, z1)
    d = wall.d
    kind = "glow" if lit else "toy"
    glass = "window_lit" if lit else glass
    spring = z1 - (arch or 0)
    fine = casing if fine is None else fine             # chamfered sill and lintel, casing edges
    if plain and m.lod == 0:                            # yard and side windows: reveal, glass, painted bars, sill
        wall.hole(u0, u1, z0, z1)
        if arch:
            _spandrels(m, wall, u0, u1, z1, outline)
        back, n = d - depth, len(outline)
        verts = [f.p(u, z, d) for u, z in outline] + [f.p(u, z, back) for u, z in outline]
        add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n) if not (sill and i == 0)], trim)
        poly(m, f, outline, back, glass, kind)
        paint(m, f, (cu, z0 + 0.02), (cu, z1 - 0.07), 0.07, back + 0.004, trim)
        paint(m, f, (u0 + 0.03, z0 + h * 0.62), (u1 - 0.03, z0 + h * 0.62), 0.07, back + 0.006, trim)
        if sill:
            slab(m, f, u0 - 0.08, u1 + 0.08, z0 - 0.1, z0 + 0.005, back, d + 0.1, sill, c=0, hide="")
        return
    if m.lod:
        poly(m, f, offset(outline, -0.1) if casing else outline, d + 0.012, trim)
        poly(m, f, offset(outline, 0.07), d + 0.028, glass, kind)
        if style != "plain" and casing:
            paint(m, f, (cu, z0 + 0.1), (cu, z1 - 0.1), 0.06, d + 0.036, trim)
            paint(m, f, (u0 + 0.1, z0 + h * 0.64), (u1 - 0.1, z0 + h * 0.64), 0.06, d + 0.04, trim)
        if sill and casing:
            quad(m, f, u0 - 0.12, u1 + 0.12, z0 - 0.11, z0, d + 0.09, sill)
    else:
        wall.hole(u0, u1, z0, z1)
        if arch:
            _spandrels(m, wall, u0, u1, z1, outline)
        back = d - depth
        skip = (0,) if sill else ()
        n = len(outline)                                                              # the reveal
        verts = [f.p(u, z, d) for u, z in outline] + [f.p(u, z, back + 0.045) for u, z in outline]
        add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n) if i not in skip], trim)
        inner = offset(outline, 0.075)
        band(m, f, outline, inner, back + 0.045, back + 0.045, trim)                  # frame
        if casing:
            band(m, f, inner, inner, back + 0.045, back, trim)
        poly(m, f, inner, back, glass, kind)
        if glint and not lit:
            poly(m, f, [(u0 + 0.075, spring - 0.6), (u0 + 0.52, spring - 0.08), (u0 + 0.075, spring - 0.08)], back + 0.004,
                 "glass")
        iz1 = z1 - 0.075
        if style in ("cross", "sash", "tee"):
            zt = z0 + h * (0.5 if style == "sash" else 0.66)
            slab(m, f, u0 + 0.075, u1 - 0.075, zt - 0.03, zt + 0.03, back, back + 0.035, trim, c=0, hide="RL")
            if style != "sash":
                slab(m, f, cu - 0.03, cu + 0.03, z0 + 0.075, zt - 0.03 if style == "tee" else iz1, back, back + 0.03, trim,
                     c=0, hide="BT")
        if casing:
            outer = offset(outline, -0.1)
            band(m, f, outer, outline, d + 0.05, d + 0.05, trim)
            verts = [f.p(u, z, d) for u, z in outer] + [f.p(u, z, d + 0.05) for u, z in outer]
            hidden = {0} if sill else set()
            if not fine:
                hidden |= {0, 1, n - 1} if not arch else {0}
            add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n) if i not in hidden], trim)
        if sill:
            slab(m, f, u0 - 0.14, u1 + 0.14, z0 - 0.11, z0 + 0.005, back + 0.045, d + 0.13, sill, c=0.025 if fine else 0)
        if head:
            top = z1 + (0.1 if casing else 0)
            slab(m, f, u0 - 0.15, u1 + 0.15, top, top + 0.13, d, d + 0.085, head, c=0.025 if fine else 0, hide="B")
            if keystone:
                extrude(m, f, [(cu - 0.08, top - 0.04), (cu + 0.08, top - 0.04), (cu + 0.13, top + 0.19),
                               (cu - 0.13, top + 0.19)], d, d + 0.12, head, c=0)
    if shutters:
        for side in (-1, 1):
            a = cu + side * (w / 2 + (0.13 if casing else 0.04))
            a, b = sorted((a, a + side * w * 0.3))
            slab(m, f, a, b, z0, spring, d, d + 0.06, shutters, c=0, hide="L" if side > 0 else "R")
            if m.lod == 0:
                for k in range(3):                                                    # louvres
                    z = z0 + (spring - z0) * (0.11 + k * 0.3)
                    verts = [f.p(a + 0.05, z, d + 0.06), f.p(b - 0.05, z, d + 0.06), f.p(b - 0.05, z + 0.03, d + 0.095),
                             f.p(a + 0.05, z + 0.03, d + 0.095), f.p(a + 0.05, z + 0.17, d + 0.062),
                             f.p(b - 0.05, z + 0.17, d + 0.062)]
                    add(m, verts, [(0, 1, 2, 3), (3, 2, 5, 4)], shutters)


def door(m, wall, cu, w, h, colour, trim="cream", panel=None, z0=0.0, arch=None, glazed=True, depth=0.24, step="stone_dark",
         hood=None, simple=False):
    """A panelled front door set back in a reveal, with a handle, letter plate and doorstep."""
    f, d = wall.f, wall.d
    u0, u1, z1 = cu - w / 2, cu + w / 2, z0 + h
    outline = arch_pts(u0, u1, z0, z1, arch) if arch else rect_pts(u0, u1, z0, z1)
    panel = panel or colour
    spring = z1 - (arch or 0)
    leaf_top = z0 + min(h, 2.25) if not arch else spring
    if m.lod:
        poly(m, f, [(u, max(z0, z)) for u, z in offset(outline, -0.11)], d + 0.014, trim)
        poly(m, f, outline, d + 0.028, colour)
        if glazed:
            quad(m, f, cu - w * 0.27, cu + w * 0.27, z0 + 1.2, leaf_top - 0.2, d + 0.036, "window")
        return
    wall.hole(u0, u1, z0, z1)
    if arch:
        _spandrels(m, wall, u0, u1, z1, outline)
    back = d - depth
    n = len(outline)
    verts = [f.p(u, z, d) for u, z in outline] + [f.p(u, z, back) for u, z in outline]
    add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(1, n)], trim)
    outer = [(u, max(z0, z)) for u, z in offset(outline, -0.11)]
    band(m, f, outer, outline, d + 0.06, d + 0.06, trim)
    verts = [f.p(u, z, d) for u, z in outer] + [f.p(u, z, d + 0.06) for u, z in outer]
    add(m, verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(1, n)], trim)
    poly(m, f, outline, back, colour)
    if simple:                                                         # a yard door: leaf, one panel and a knob
        quad(m, f, u0 + 0.16, u1 - 0.16, z0 + 0.25, z0 + 0.95, back + 0.006, panel)
        quad(m, f, u0 + 0.22, u1 - 0.22, z0 + 1.3, leaf_top - 0.25, back + 0.006, "window")
        octa(m, f.p(u1 - 0.14, z0 + 1.05, back + 0.05), (0.045, 0.045, 0.045), "mustard", surface="metal")
        if step:
            slab(m, f, u0 - 0.16, u1 + 0.16, z0, z0 + 0.08, back, d + 0.16, step, c=0, hide="B")
        return
    if h > 2.3 or arch:                                                # transom bar and fanlight
        slab(m, f, u0, u1, leaf_top, leaf_top + 0.08, back, back + 0.06, trim, c=0, hide="RL")
        top = arch_pts(u0 + 0.08, u1 - 0.08, leaf_top + 0.13, z1 - 0.08, max(0.06, arch - 0.08)) if arch else \
            rect_pts(u0 + 0.08, u1 - 0.08, leaf_top + 0.13, z1 - 0.07)
        poly(m, f, top, back + 0.004, "window")
    for a, b, za, zb in ((u0 + 0.13, cu - 0.04, z0 + 0.22, z0 + 0.86), (cu + 0.04, u1 - 0.13, z0 + 0.22, z0 + 0.86)):
        slab(m, f, a, b, za, zb, back, back + 0.035, panel, c=0.02)
    if glazed:
        slab(m, f, u0 + 0.13, u1 - 0.13, z0 + 1.12, leaf_top - 0.14, back, back + 0.03, trim, c=0.012)
        quad(m, f, u0 + 0.19, u1 - 0.19, z0 + 1.18, leaf_top - 0.2, back + 0.033, "window")
        paint(m, f, (u0 + 0.27, z0 + 1.55), (cu + 0.05, leaf_top - 0.32), 0.07, back + 0.037, "glass")
    else:
        for a, b in ((u0 + 0.13, cu - 0.04), (cu + 0.04, u1 - 0.13)):
            slab(m, f, a, b, z0 + 1.14, leaf_top - 0.15, back, back + 0.035, panel, c=0.02)
    hu = u1 - 0.14                                                     # handle: rose, stem and lever
    slab(m, f, hu - 0.035, hu + 0.035, z0 + 0.93, z0 + 1.13, back, back + 0.035, "mustard", c=0, surface="metal")
    tube(m, [f.p(hu, z0 + 1.06, back + 0.02), f.p(hu, z0 + 1.06, back + 0.1), f.p(hu - 0.13, z0 + 1.05, back + 0.1)],
         0.022, "mustard", segments=4, caps=True, surface="metal")
    quad(m, f, cu - 0.16, cu + 0.04, z0 + 0.94, z0 + 0.99, back + 0.004, "mustard", surface="metal")
    if step:
        slab(m, f, u0 - 0.16, u1 + 0.16, z0, z0 + 0.08, back, d + 0.16, step, c=0.025, hide="B")
    if hood:
        top = z1 + 0.2
        moulding(m, f, u0 - 0.28, u1 + 0.28, [(0, top - 0.1), (0.1, top - 0.02), (0.36, top + 0.02), (0.36, top + 0.09),
                                              (0, top + 0.24)], hood)
        for a in (u0 - 0.2, u1 + 0.12):                               # brackets
            poly_bracket(m, f, a, a + 0.08, top - 0.32, top - 0.01, 0.24, trim)


def poly_bracket(m, f, u0, u1, z0, z1, d, colour):
    """A small scroll bracket under a ledge: a triangle in section."""
    pts = [(0, z0), (d * 0.3, z0 + (z1 - z0) * 0.15), (d, z1), (0, z1)]
    n = len(pts)
    verts = [f.p(u0, z, dd) for dd, z in pts] + [f.p(u1, z, dd) for dd, z in pts]
    add(m, verts, [(0, n, n + 1, 1), (1, n + 1, n + 2, 2), tuple(range(n)), tuple(reversed(range(n, 2 * n)))], colour,
        thick=u1 - u0)


def display(m, wall, u0, u1, z0, z1, depth=0.55, back="salmon", lining="wood", floor="wood", frame="cream", bars=(),
            transom=None, lamp=True, glint=True):
    """A lit shop window: a recess with a warm back wall, a frame and real glass.  Goods go in it afterwards.
    bars = u positions of mullions; transom = height of a horizontal bar."""
    f, d = wall.f, wall.d
    if m.lod:
        quad(m, f, u0 - 0.08, u1 + 0.08, z0 - 0.08, z1 + 0.08, d + 0.012, frame)
        quad(m, f, u0, u1, z0, z1, d + 0.028, back, "glow")
        if transom:
            paint(m, f, (u0 + 0.04, transom), (u1 - 0.04, transom), 0.07, d + 0.05, frame)
        return
    wall.hole(u0, u1, z0, z1)
    far = d - depth
    quad(m, f, u0, u1, z0, z1, far, back, "glow")
    loop = rect_pts(u0, u1, z0, z1)
    colours = (floor, lining, lining, lining)
    for i in range(4):
        a, b = loop[i], loop[(i + 1) % 4]
        add(m, [f.p(*a, d), f.p(*b, d), f.p(*b, far), f.p(*a, far)], [(0, 1, 2, 3)], colours[i])
    outer = offset(loop, -0.07)
    inner = offset(loop, 0.05)
    band(m, f, outer, inner, d + 0.05, d + 0.05, frame)
    band(m, f, outer, outer, d, d + 0.05, frame)
    band(m, f, inner, inner, d + 0.05, d - 0.05, frame)
    quad(m, f, u0 + 0.05, u1 - 0.05, z0 + 0.05, z1 - 0.05, d - 0.02, "glass", "glass")
    for u in bars:
        slab(m, f, u - 0.03, u + 0.03, z0 + 0.05, z1 - 0.05, d - 0.02, d + 0.035, frame, c=0.012, hide="BT")
    if transom:
        slab(m, f, u0 + 0.05, u1 - 0.05, transom - 0.035, transom + 0.035, d - 0.02, d + 0.035, frame, c=0.012, hide="RL")
    if glint:
        for a, b, width in ((0.16, 0.42, 0.09), (0.35, 0.5, 0.04)):
            top = z1 - 0.12
            paint(m, f, (u0 + a, top - (b - a) - 0.05), (u0 + b, top - 0.05), width, d - 0.015, "glass", "glass")
    if lamp:                                                           # a shaded lamp strip under the head
        slab(m, f, u0 + 0.25, u1 - 0.25, z1 - 0.1, z1 - 0.04, far + 0.06, d - 0.12, "lamp", c=0, hide="T", kind="glow")


def lit(m, start, keep=("wood",)):
    """The goods added since part `start` are lit by the window's own lamps: they move to the glow material (half
    strength in the game), so they do not sink into the shade of the recess."""
    m.parts[start:] = [p if p[2] in keep else (p[0], p[1], p[2], "glow", p[4], p[5]) for p in m.parts[start:]]


def shelf(m, f, u0, u1, z, d_back, d_front, colour="wood"):
    """A shelf inside a display window."""
    if m.lod:
        quad(m, f, u0, u1, z - 0.05, z, d_front, colour)
        return
    slab(m, f, u0, u1, z - 0.05, z, d_back, d_front, colour, c=0, hide="RL")


# ---------------------------------------------------------------- shopfront dressing
def awning(m, f, u0, u1, z_top, drop, out, colours, n=9, thick=0.05, valance=0.2):
    """A striped canvas awning with a belly, real thickness, scalloped valance, end cheeks and a front rail."""
    step = (u1 - u0) / n
    prof = [(0.02, z_top), (out * 0.55, z_top - drop * 0.34), (out, z_top - drop)]
    if m.lod:
        prof = [prof[0], prof[2]]
    zf = prof[-1][1]
    for i in range(n):
        a, b = u0 + i * step, u0 + (i + 1) * step
        colour = colours[i % len(colours)]
        k = len(prof)
        top = [f.p(a, z, d) for d, z in prof] + [f.p(b, z, d) for d, z in prof]
        add(m, top, [(j, j + 1, k + j + 1, k + j) for j in range(k - 1)], colour, surface="fabric")
        under = [f.p(a, z - thick, d) for d, z in prof] + [f.p(b, z - thick, d) for d, z in prof]
        add(m, under, [(j, k + j, k + j + 1, j + 1) for j in range(k - 1)], colour, surface="fabric")
        mid = (a + b) / 2
        flap = [(a, zf - valance * 0.62), (a + step * 0.22, zf - valance), (mid + step * 0.28, zf - valance),
                (b, zf - valance * 0.62), (b, zf), (a, zf)]
        if m.lod:
            flap = [(a, zf - valance), (b, zf - valance), (b, zf), (a, zf)]
            poly(m, f, flap, out, colour, surface="fabric")
            continue
        extrude(m, f, flap, out - 0.035, out, colour, skip=(3, 4, 5), back=True, surface="fabric")
    if m.lod == 0:
        for a, sign, colour in ((u0, -1, colours[0]), (u1, 1, colours[(n - 1) % len(colours)])):
            pts = [f.p(a, z, d) for d, z in prof] + [f.p(a, z - thick - 0.12, d) for d, z in reversed(prof)]
            order = tuple(range(len(pts)))
            add(m, pts, [order if sign < 0 else tuple(reversed(order))], colour, surface="fabric")
            add(m, pts, [tuple(reversed(order)) if sign < 0 else order], colour, surface="fabric")
        tube(m, [f.p(u0 - 0.03, zf - thick / 2, out - 0.02), f.p(u1 + 0.03, zf - thick / 2, out - 0.02)], 0.03, "metal",
             segments=6, caps=True)
        for u in (u0 + 0.05, u1 - 0.05):                              # folding arms
            tube(m, [f.p(u, z_top - drop - 0.28, 0.05), f.p(u, zf - thick, out - 0.08)], 0.02, "slate_dark", segments=4)


def fascia(m, f, u0, u1, z0, z1, board, text, ink, frame, d=0.1, stroke=None, fit=None):
    """A sign board with a moulded cap and raised lettering."""
    h = z1 - z0
    slab(m, f, u0, u1, z0, z1, 0.0, d, board, c=0.03)
    moulding(m, f, u0 - 0.06, u1 + 0.06, [(0, z1), (d + 0.02, z1), (d + 0.09, z1 + 0.06), (d + 0.09, z1 + 0.11),
                                          (0, z1 + 0.14)], frame)
    if m.lod == 0:
        moulding(m, f, u0, u1, [(d, z0), (d + 0.035, z0 + 0.02), (d, z0 + 0.06)], frame)
    letters(m, f, text, h * 0.58, stroke or h * 0.115, (u0 + u1) / 2, (z0 + z1) / 2 + 0.015, ink, d, d + 0.05,
            fit=fit or (u1 - u0) - 0.4)


def pilaster(m, f, cu, z1, colour, cap, w=0.24, d=0.13, z0=0.0):
    """A pier at a shopfront's side with a plinth and a capital."""
    if m.lod:
        quad(m, f, cu - w / 2, cu + w / 2, z0, z1, d, colour)
        return
    slab(m, f, cu - w / 2, cu + w / 2, z0, z1, 0.0, d, colour, c=0.035, hide="BT")
    slab(m, f, cu - w / 2 - 0.035, cu + w / 2 + 0.035, z0, z0 + 0.32, 0.0, d + 0.04, cap, c=0, hide="B")
    slab(m, f, cu - w / 2 - 0.035, cu + w / 2 + 0.035, z1 - 0.16, z1, 0.0, d + 0.05, cap, c=0)


def stall_riser(m, f, u0, u1, z1, colour, panel, panels=None):
    """The panelled base under a shop window."""
    if m.lod:
        quad(m, f, u0, u1, 0.0, z1, 0.07, colour)
        return
    slab(m, f, u0, u1, 0.0, z1, 0.0, 0.07, colour, c=0.02, hide="BRL")
    count = panels or max(1, int((u1 - u0) / 1.0))
    w = (u1 - u0 - 0.1) / count
    for i in range(count):
        a = u0 + 0.05 + i * w
        slab(m, f, a + 0.07, a + w - 0.07, 0.14, z1 - 0.14, 0.07, 0.11, panel, c=0.025)
    moulding(m, f, u0, u1, [(0, z1 - 0.04), (0.17, z1 - 0.02), (0.17, z1 + 0.05), (0, z1 + 0.07)], "stone", caps=False)


# ---------------------------------------------------------------- upper details
def window_box(m, f, cu, z0, w, blooms=("paper", "butter"), box_colour="wood", d=0.0, lean=False):
    """A planter under a sill with rounded foliage and flower heads."""
    slab(m, f, cu - w / 2, cu + w / 2, z0 - 0.3, z0 - 0.06, d, d + 0.27, box_colour, c=0, hide="")
    if m.lod:
        quad(m, f, cu - w / 2 + 0.05, cu + w / 2 - 0.05, z0 - 0.06, z0 + 0.14, d + 0.2, "leaf")
        return
    for i, du in enumerate((-0.23, 0.23)):
        ico(m, f.p(cu + du * w, z0 - 0.02 + 0.03 * i, d + 0.15), (w * 0.29, 0.12, 0.13), "leaf" if i == 0 else "leaf_dark",
            sat=lean)
    for i, (du, dz) in enumerate(((-0.34, 0.11), (0.33, 0.14)) if lean else ((-0.34, 0.11), (0.02, 0.12), (0.33, 0.14))):
        octa(m, f.p(cu + du * w, z0 + dz - 0.02, d + 0.25), (0.06, 0.05, 0.06), blooms[i % len(blooms)])


def quoins(m, f, u_edge, side, z0, z1, colour="stone", d=0.06, step=0.42):
    """Alternating long and short corner stones; side +1 = they run to the right of u_edge."""
    if m.lod:
        a, b = sorted((u_edge, u_edge + side * 0.3))
        quad(m, f, a, b, z0, z1, d, colour)
        return
    z, i = z0, 0
    while z < z1 - 0.1:
        a, b = sorted((u_edge, u_edge + side * (0.42 if i % 2 == 0 else 0.26)))
        top = min(z1, z + step - 0.04)
        slab(m, f, a, b, z, top, 0.0, d, colour, c=0.022, hide="R" if side < 0 else "L")
        z += step
        i += 1


def drainpipe(m, x, y, z0, z1, wall_dir=(0, 1, 0), colour="slate_dark", simple=False):
    """A round downpipe with a hopper head, shoe and two clips; wall_dir points from the pipe into the wall."""
    w = Vector(wall_dir)
    top, foot = Vector((x, y, z1)), Vector((x, y, z0 + 0.18))
    if simple:                                                      # a yard pipe
        if m.lod == 0:
            tube(m, [foot - Vector((0, 0, 0.18)), top], 0.05, colour, segments=6, surface="metal")
        return
    tube(m, [foot - w * 0.12 + Vector((0, 0, -0.13)), foot, top - Vector((0, 0, 0.18)), top + w * 0.1], 0.05, colour,
         segments=6, caps=True, surface="metal")
    if m.lod:
        return
    lathe(m, (x, y, z1 - 0.3), [(0.055, 0), (0.1, 0.13), (0.1, 0.2)], colour, segments=6, top=False, surface="metal")
    for z in (z0 + (z1 - z0) * 0.2, z0 + (z1 - z0) * 0.68):
        lathe(m, (x, y, z), [(0.068, 0), (0.068, 0.07)], "slate", segments=6, top=False, surface="metal")


def chimney(m, x, y, z0, z1, pots=2, colour="brick_dark", cap="stone", w=0.8, dep=0.52):
    box(m, x - w / 2, x + w / 2, y - dep / 2, y + dep / 2, z0, z1, colour, hide="bt")
    if m.lod:
        box(m, x - w / 2 - 0.07, x + w / 2 + 0.07, y - dep / 2 - 0.07, y + dep / 2 + 0.07, z1, z1 + 0.14, cap)
        return
    f = Face((x, y - dep / 2 - 0.08, 0), (1, 0, 0), (0, -1, 0))
    extrude(m, f, rect_pts(-w / 2 - 0.08, w / 2 + 0.08, z1, z1 + 0.14), -dep - 0.16, 0.0, cap, c=0.035, back=True)
    for i in range(pots):
        px = x + (i - (pots - 1) / 2) * 0.28
        lathe(m, (px, y, z1 + 0.14), [(0.1, 0), (0.075, 0.26), (0.095, 0.33)], "terracotta", segments=6)


def lantern(m, f, cu, z, d=0.0, colour="slate_dark"):
    """A wall lantern on a curved arm: tapered glass body, cap and finial."""
    if m.lod:
        slab(m, f, cu - 0.1, cu + 0.1, z - 0.15, z + 0.15, d, d + 0.2, "lamp", c=0, kind="glow")
        return
    slab(m, f, cu - 0.07, cu + 0.07, z - 0.14, z + 0.2, d, d + 0.04, colour, c=0.012)
    tube(m, [f.p(cu, z - 0.05, d + 0.03), f.p(cu, z - 0.1, d + 0.12), f.p(cu, z - 0.02, d + 0.19)], 0.022, colour,
         segments=4)
    c = f.p(cu, z, d + 0.19)
    lathe(m, c, [(0.035, -0.04), (0.075, 0.0)], colour, segments=6, top=False, bottom=True)
    lathe(m, c, [(0.075, 0.0), (0.115, 0.22)], "lamp", segments=6, top=False, kind="glow")
    lathe(m, c, [(0.15, 0.22), (0.05, 0.31), (0.03, 0.35)], colour, segments=6, bottom=True)


def pitched_roof(m, t0, t1, half, eave_z, ridge_z, colour, axis="x", courses=4, thick=0.13, ridge=None, centre=0.0,
                 lip=0.05, sides=(-1, 1)):
    """Two slopes of stepped tile courses.  axis = direction of the ridge; t0..t1 along it; half = eave distance from
    the ridge line, which stands at `centre` on the other axis."""
    def build(prof):
        prof = ccw(prof)
        if axis == "x":
            extrude_x(m, [(centre + s, z) for s, z in prof], t0, t1, colour)
        else:
            extrude_y(m, [(centre + s, z) for s, z in prof], t0, t1, colour, back=True)

    rise = ridge_z - eave_z
    for side in sides:
        pts = [(side * half, eave_z)]
        steps = courses if m.lod == 0 else 1
        for k in range(steps):
            a, b = k / steps, (k + 1) / steps
            pts.append((side * half * (1 - a), eave_z + rise * a + thick + (lip if m.lod == 0 else 0)))
            pts.append((side * half * (1 - b), eave_z + rise * b + thick))
        pts.append((0.0, ridge_z))
        build(pts)
    if ridge:
        z = ridge_z + thick
        cap = [(-0.16, z - 0.06), (0.16, z - 0.06), (0.1, z + 0.1), (-0.1, z + 0.1)]
        if axis == "x":
            extrude_x(m, [(centre + s, zz) for s, zz in cap], t0 - 0.02, t1 + 0.02, ridge)
        else:
            extrude_y(m, [(centre + s, zz) for s, zz in cap], t0 - 0.02, t1 + 0.02, ridge, back=True)


def dormer(m, x, y_front, y_back, z0, w, h, wall_colour, roof_colour, trim="cream", rise=0.4):
    """A gabled roof window standing on a slope."""
    face = Face((x, y_front, 0), (1, 0, 0), (0, -1, 0))
    top = z0 + h
    prof = [(x - w / 2, z0), (x + w / 2, z0), (x + w / 2, top), (x, top + rise * 0.85), (x - w / 2, top)]
    wall = Wall(face, -w / 2, w / 2, z0, top, wall_colour)
    extrude_y(m, prof, y_front, y_back, wall_colour, front=False, skip=(0,))
    window(m, wall, 0.0, z0 + 0.14, w - 0.36, h - 0.2, trim=trim, style="cross", casing=False, depth=0.08, glint=False,
           sill=trim)
    wall.emit(m)
    poly(m, face, [(-w / 2, top), (w / 2, top), (0, top + rise * 0.85)], 0.0, wall_colour)
    for s in (-1, 1):
        eave, peak = (x + s * (w / 2 + 0.16), top - rise * 0.32), (x, top + rise)
        extrude_y(m, ccw([eave, peak, (peak[0], peak[1] + 0.1), (eave[0], eave[1] + 0.1)]), y_front - 0.16, y_back,
                  roof_colour)
