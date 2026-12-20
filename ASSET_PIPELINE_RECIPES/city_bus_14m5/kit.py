"""Modelling kit of the 14.5 m city bus: palette atlas with baked-occlusion rows, soft-edged primitives, stroke lettering.

Everything is authored in Unity bus-local axes (x right/kerb, y up, z forward), the axes of city_bus_layout.json.
to_blender() is the only place that changes frame: Unity (x, y, z) -> Blender (-x, -z, y).
No external models, textures or fonts.
"""
import math

from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

from layout import V

# ------------------------------------------------------------------ palette (sRGB as authored; the project is Gamma)
ROLE_COLOURS = {"Driver": "#F5F1E6", "Navigator": "#F2872B", "Conductor": "#F5C518", "DoorOperator": "#46B35A",
                "Mechanic": "#1FA7A0", "RoofOperator": "#4C7CF0", "Entertainer": "#A45BD6", "Supervisor": "#EC6FB0"}
PALETTE = {
    # company (Documentation/ART_STYLE_BIBLE.md 4.1), shared with the other benchmarks
    "teal": "#05757F", "amber": "#FAA614", "off_white": "#EDEDE5", "yellow": "#F5BD0D", "red": "#D91F14",
    "teal_dark": "#04555E", "teal_light": "#2C929A",
    # trim
    "cream": "#F3EBD6", "panel": "#9DB9BC", "panel_dark": "#6F9297", "slate": "#5C6675", "slate_dark": "#3E4654",
    "rubber": "#262930", "ink": "#22303A", "metal": "#B4BCC5", "metal_dark": "#7D8793", "paper": "#F7F4EC",
    "floor": "#59606E", "runner": "#7A7F8A", "runner_dark": "#686D79",
    "wood": "#B07A48", "wood_dark": "#7A5232", "seat_fabric": "#10707E", "seat_fabric_light": "#1D8792",
    "plum": "#7C4670", "plum_dark": "#5A3052", "tan": "#C99A66", "navy": "#2A4578",
    # lamps, signs, screens (drawn with the glow material)
    "lamp": "#FFF2D2", "lamp_amber": "#FFA31A", "lamp_tail": "#EE6A14", "sign": "#FFB81F", "screen": "#2FC4AC",
    "screen_dark": "#14584F",
    "glass": "#8CB8CC",
}
for _k, _v in ROLE_COLOURS.items():
    PALETTE["role_" + _k] = _v
PALETTE.update(V.get("palette", {}))               # a bus's own colours go last, so the others keep their cells
COLOURS = list(PALETTE)
GRID, CELL = 8, 64                                # 8 x 8 cells of 64 px: a 512 px atlas
assert len(COLOURS) <= GRID * GRID
AO_MIN = 0.60                                     # bottom row of every cell: colour x 0.60; top row: colour x 1.00
AO_ROWS = (2, CELL - 3)                           # rows used, so point sampling never reaches a neighbour cell


def rgb(name):
    h = PALETTE[name].lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def atlas_pixels():
    pixels = [0.5, 0.5, 0.5, 1.0] * (GRID * CELL) ** 2
    lo, hi = AO_ROWS
    for index, name in enumerate(COLOURS):
        colour = rgb(name)
        cx, cy = index % GRID, index // GRID
        for row in range(CELL):
            t = min(1.0, max(0.0, (row - lo) / (hi - lo)))
            k = AO_MIN + (1.0 - AO_MIN) * t
            # occluded rows lean a little cool, like light from the sky missing a crease
            r, g, b = colour[0] * k, colour[1] * k, colour[2] * min(1.0, k + 0.035 * (1 - t))
            start = ((cy * CELL + row) * GRID * CELL + cx * CELL) * 4
            pixels[start:start + CELL * 4] = [r, g, b, 1.0] * CELL
    return pixels


def uv_of(name, ao, corner, corners):
    """A tiny, never degenerate UV polygon inside the colour's cell, at the row that matches the occlusion."""
    index = COLOURS.index(name)
    cx, cy = index % GRID, index // GRID
    lo, hi = AO_ROWS
    t = min(1.0, max(0.0, (ao - AO_MIN) / (1.0 - AO_MIN)))
    angle = 2 * math.pi * corner / corners
    u = ((cx + 0.5) * CELL + 9.0 * math.cos(angle)) / (GRID * CELL)
    v = (cy * CELL + lo + t * (hi - lo) + 0.5 + 0.3 * math.sin(angle)) / (GRID * CELL)
    return u, v


def to_blender(p):
    return (-p[0], -p[2], p[1])


# ------------------------------------------------------------------ transforms (Unity frame)
def T(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation((x, y, z))


def RX(deg):
    return Matrix.Rotation(math.radians(deg), 4, "X")


def RY(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


def RZ(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


class State:
    lod = 0


def placed(centre, rot):
    """rot without translation turns the piece about its own centre; with one it is a frame and centre is local to it."""
    if rot is None:
        return T(*centre)
    return rot @ T(*centre) if rot.translation.length > 1e-6 else T(*centre) @ rot


def segs(full, minimum=4):
    return full if State.lod == 0 else max(minimum, full // 2) if State.lod == 1 else max(minimum, full // 3)


# ------------------------------------------------------------------ parts
class Part:
    """One exported node.  Verts are stored in Unity axes, in bus space."""

    def __init__(self, name, origin=(0.0, 0.0, 0.0), ao="ray"):
        self.name, self.origin, self.ao_mode = name, Vector(origin), ao
        self.verts, self.faces, self.colour, self.kind, self.ao = [], [], [], [], []

    # -- low level
    def add(self, verts, faces, colour, kind=None, matrix=None, solid=True, hint=None, ao=None):
        """solid: a closed piece, wound so its volume is positive.  hint(centre) -> wanted normal for open pieces."""
        if colour not in PALETTE:
            raise KeyError("unknown palette colour " + colour)
        kind = kind or "toy"
        pts = [matrix @ Vector(v) for v in verts] if matrix is not None else [Vector(v) for v in verts]
        faces = [list(f) for f in faces]
        if solid:
            volume = 0.0
            for f in faces:
                for i in range(1, len(f) - 1):
                    volume += pts[f[0]].dot(pts[f[i]].cross(pts[f[i + 1]]))
            if volume < 0:
                faces = [f[::-1] for f in faces]
        elif hint is not None:
            fixed = []
            for f in faces:
                centre = sum((pts[i] for i in f), Vector()) / len(f)
                n = Vector()
                for i in range(len(f)):
                    a, b = pts[f[i]], pts[f[(i + 1) % len(f)]]
                    n += a.cross(b)
                fixed.append(f if n.dot(Vector(hint(centre))) >= 0 else f[::-1])
            faces = fixed
        base = len(self.verts)
        self.verts.extend(pts)
        for k, f in enumerate(faces):
            self.faces.append([base + i for i in f])
            self.colour.append(colour)
            self.kind.append(kind)
            self.ao.append(None if ao is None else [ao(pts[i]) for i in f])

    def triangles(self):
        return sum(len(f) - 2 for f in self.faces)

    # -- boxes
    def box(self, size, centre, colour, r=0.012, seg=1, kind=None, rot=None, ao=None):
        """Box of Unity size (width x, height y, length z) with chamfered (seg 1) or rounded (seg 2+) edges."""
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        r = min(r, 0.45 * min(size))
        if min(size) < 0.036 or max(size) < 0.085:
            r = 0.0                          # a chamfer under a centimetre is not seen and costs 32 triangles
        if seg > 1 and r < 0.055:
            seg = 1                          # soft normals already round a small chamfer
        matrix = placed(centre, rot)
        if State.lod == 2 or (State.lod == 1 and (max(size) < 0.6 or min(size) < 0.06)) or r < 0.006:
            v = [(x, y, z) for x in (-hx, hx) for y in (-hy, hy) for z in (-hz, hz)]
            f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
            return self.add(v, f, colour, kind, matrix, ao=ao)
        if seg <= 1:
            verts, index = [], {}

            def vid(corner, axis):
                key = (corner, axis)
                if key not in index:
                    sx, sy, sz = corner
                    p = [sx * (hx - r), sy * (hy - r), sz * (hz - r)]
                    p[axis] = corner[axis] * (hx, hy, hz)[axis]
                    index[key] = len(verts)
                    verts.append(p)
                return index[key]

            faces = []
            corners = [(sx, sy, sz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
            for axis in range(3):
                a, b = [i for i in range(3) if i != axis]
                for s in (-1, 1):
                    quad = []
                    for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                        c = [0, 0, 0]
                        c[axis], c[a], c[b] = s, sa, sb
                        quad.append(vid(tuple(c), axis))
                    faces.append(quad)
            for axis in range(3):                      # twelve edge strips
                a, b = [i for i in range(3) if i != axis]
                for sa in (-1, 1):
                    for sb in (-1, 1):
                        c0, c1 = [0, 0, 0], [0, 0, 0]
                        c0[axis], c0[a], c0[b] = -1, sa, sb
                        c1[axis], c1[a], c1[b] = 1, sa, sb
                        faces.append([vid(tuple(c0), a), vid(tuple(c1), a), vid(tuple(c1), b), vid(tuple(c0), b)])
            for c in corners:
                faces.append([vid(c, 0), vid(c, 1), vid(c, 2)])
            # outward orientation per face (the piece is convex)
            oriented = []
            for f in faces:
                p = [Vector(verts[i]) for i in f]
                n = (p[1] - p[0]).cross(p[2] - p[0])
                centre_f = sum(p, Vector()) / len(p)
                oriented.append(f if n.dot(centre_f) > 0 else f[::-1])
            return self.add(verts, oriented, colour, kind, matrix, solid=False, ao=ao)
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for vert in bm.verts:
            vert.co = Vector((vert.co.x * size[0], vert.co.y * size[1], vert.co.z * size[2]))
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=r, segments=seg, affect="EDGES", profile=0.5)
        bm.verts.index_update()
        v = [vert.co.copy() for vert in bm.verts]
        f = [[vert.index for vert in face.verts] for face in bm.faces]
        bm.free()
        self.add(v, f, colour, kind, matrix, ao=ao)

    def span(self, x0, x1, y0, y1, z0, z1, colour, r=0.012, **kw):
        self.box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), colour, r, **kw)

    # -- extruded outlines
    def prism(self, outline, d0, d1, colour, plane="xz", chamfer=0.01, kind=None, matrix=None, ao=None, caps=(True, True),
              low_edge=True):
        """Extrude a 2D outline.  plane xz: (x, z) points extruded along y; xy: along z; zy: along x."""
        c = 0.0 if State.lod >= 1 else chamfer
        pts = [Vector((p[0], p[1])) for p in outline]
        if _area(pts) < 0:
            pts.reverse()
        n = len(pts)
        rings = [(d0, pts)] if c <= 0 or not low_edge else [(d0, _inset(pts, c)), (d0 + c, pts)]
        rings += [(d1, pts)] if c <= 0 else [(d1 - c, pts), (d1, _inset(pts, c))]

        def lift(p, d):
            return (p[0], d, p[1]) if plane == "xz" else (p[0], p[1], d) if plane == "xy" else (d, p[1], p[0])

        verts = [lift(p, d) for d, ring in rings for p in ring]
        faces = []
        for k in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
        tri = tessellate_polygon([[Vector((p.x, p.y, 0)) for p in rings[0][1]]])
        last = (len(rings) - 1) * n
        cap0 = [(a, b, c_) for a, b, c_ in tri]
        cap1 = [(last + a, last + b, last + c_) for a, b, c_ in tri]
        # orient the caps against the side winding (which runs ring 0 -> ring 1 along +outline)
        cap0 = [_cap(f, rings[0][1], 0, False) for f in cap0]
        cap1 = [_cap(f, rings[-1][1], last, True) for f in cap1]
        if caps[0]:
            faces += cap0
        if caps[1]:
            faces += cap1
        self.add(verts, faces, colour, kind, matrix, ao=ao)

    def ring(self, outer, inner, d0, d1, colour, plane="xy", chamfer=0.006, kind=None, matrix=None, mapping=None):
        """A frame between two outlines with the same number of points.  mapping(p2d, depth) places it on a surface."""
        c = 0.0 if State.lod >= 1 else chamfer
        n = len(outer)
        assert len(inner) == n
        o = [Vector((p[0], p[1])) for p in outer]
        i_ = [Vector((p[0], p[1])) for p in inner]

        def toward(a, b, amount):
            d = b - a
            return a + d * min(0.45, amount / max(d.length, 1e-6))

        rings = [(o, d0), (o, d1 - c), ([toward(o[k], i_[k], c) for k in range(n)], d1), (i_, d1), (i_, d0)]
        if c <= 0:
            rings = [(o, d0), (o, d1), (i_, d1), (i_, d0)]
        if mapping is None:
            def mapping(p, d):
                return (p[0], d, p[1]) if plane == "xz" else (p[0], p[1], d) if plane == "xy" else (d, p[1], p[0])
        verts = [mapping(p, d) for ring_, d in rings for p in ring_]
        faces = []
        for k in range(len(rings) - 1):
            for a in range(n):
                b = (a + 1) % n
                faces.append((k * n + a, k * n + b, (k + 1) * n + b, (k + 1) * n + a))
        # open at the back (against the wall): orient away from the middle of the frame section
        centre2d = [(o[k] + i_[k]) / 2 for k in range(n)]
        core = [Vector(mapping(centre2d[k], (d0 + d1) / 2)) for k in range(n)]

        def hint(at):
            nearest = min(core, key=lambda q: (q - at).length_squared)
            return at - nearest

        self.add(verts, faces, colour, kind, matrix, solid=False, hint=hint)

    # -- round things
    def lathe(self, profile, centre, colour, axis="y", sides=12, kind=None, rot=None, ao=None, phase=0.0):
        """profile: (radius, height along the axis) from one end to the other; radius 0 closes an end."""
        n = segs(sides, 5)
        matrix = placed(centre, rot)
        if axis == "x":
            matrix = matrix @ RZ(-90)
        elif axis == "z":
            matrix = matrix @ RX(90)
        verts, rings = [], []
        for radius, h in profile:
            if radius <= 1e-6:
                rings.append([len(verts)])
                verts.append((0.0, h, 0.0))
            else:
                ring = []
                for i in range(n):
                    a = 2 * math.pi * (i + phase) / n
                    ring.append(len(verts))
                    verts.append((radius * math.cos(a), h, radius * math.sin(a)))
                rings.append(ring)
        faces = []
        if len(rings) > 2 and len(rings[0]) == 1 and len(rings[1]) > 1 and abs(profile[0][1] - profile[1][1]) < 1e-9:
            faces.append(tuple(rings[1])[::-1])
            rings = rings[1:]
        if len(rings) > 2 and len(rings[-1]) == 1 and len(rings[-2]) > 1 and abs(profile[-1][1] - profile[-2][1]) < 1e-9:
            faces.append(tuple(rings[-2]))
            rings = rings[:-1]
        for a, b in zip(rings, rings[1:]):
            for i in range(n):
                j = (i + 1) % n
                if len(a) == 1 and len(b) == 1:
                    continue
                if len(a) == 1:
                    faces.append((a[0], b[j], b[i]))
                elif len(b) == 1:
                    faces.append((a[i], a[j], b[0]))
                else:
                    faces.append((a[i], a[j], b[j], b[i]))
        if len(profile) > 2 and profile[0] == profile[-1]:          # a closed ring section
            pass
        self.add(verts, faces, colour, kind, matrix, ao=ao)

    def cyl(self, radius, length, centre, colour, axis="y", sides=10, bevel=0.006, kind=None, rot=None, ao=None):
        h = length / 2
        sides = min(sides, 5 if radius < 0.016 else 6 if radius < 0.045 else 8 if radius < 0.07 else 10 if radius < 0.1 else sides)
        b = 0.0 if State.lod >= 1 or radius < 0.055 else min(bevel, radius * 0.4, h * 0.6)
        profile = [(0, -h), (radius - b, -h), (radius, -h + b), (radius, h - b), (radius - b, h), (0, h)] if b > 0.0015 else \
            [(0, -h), (radius, -h), (radius, h), (0, h)]
        self.lathe(profile, centre, colour, axis, sides, kind, rot, ao)

    def ball(self, radius, centre, colour, sides=10, rings=6, kind=None, squash=1.0):
        n = segs(rings, 3)
        profile = [(radius * math.sin(math.pi * i / n), -radius * squash * math.cos(math.pi * i / n)) for i in range(n + 1)]
        profile[0], profile[-1] = (0, -radius * squash), (0, radius * squash)
        self.lathe(profile, centre, colour, "y", sides, kind)

    def tube(self, points, radius, colour, sides=8, kind=None, closed=False, fillet=0.0, fillet_steps=3, matrix=None, ao=None):
        """A pipe along a polyline; fillet rounds the corners like a bent rail."""
        pts = [Vector(p) for p in points]
        if fillet > 0 and State.lod == 0 and len(pts) > 2:
            out = []
            count = len(pts)
            for i, p in enumerate(pts):
                if not closed and (i == 0 or i == count - 1):
                    out.append(p)
                    continue
                a, b = pts[i - 1], pts[(i + 1) % count]
                da, db = a - p, b - p
                if da.angle(db, math.pi) > math.radians(170):
                    out.append(p)
                    continue
                f = min(fillet, da.length * 0.45, db.length * 0.45)
                p0, p1 = p + da.normalized() * f, p + db.normalized() * f
                for k in range(fillet_steps + 1):
                    t = k / fillet_steps
                    out.append(p0 * (1 - t) * (1 - t) + p * 2 * t * (1 - t) + p1 * t * t)
            pts = out
        n = segs(sides, 4)
        count = len(pts)
        tangents = []
        for i in range(count):
            a = pts[i - 1] if (closed or i > 0) else pts[i]
            b = pts[(i + 1) % count] if (closed or i < count - 1) else pts[i]
            tangents.append((b - a).normalized())
        ref = Vector((0, 1, 0)) if abs(tangents[0].y) < 0.9 else Vector((1, 0, 0))
        normal = (ref - tangents[0] * ref.dot(tangents[0])).normalized()
        verts = []
        for i in range(count):
            t = tangents[i]
            normal = (normal - t * normal.dot(t)).normalized()
            side = t.cross(normal)
            for k in range(n):
                a = 2 * math.pi * k / n
                verts.append(pts[i] + (normal * math.cos(a) + side * math.sin(a)) * radius)
        faces = []
        for i in range(count if closed else count - 1):
            j = (i + 1) % count
            for k in range(n):
                m = (k + 1) % n
                faces.append((i * n + k, i * n + m, j * n + m, j * n + k))
        if not closed:
            faces.append(tuple(range(n))[::-1])
            faces.append(tuple((count - 1) * n + k for k in range(n)))
        self.add(verts, faces, colour, kind, matrix, ao=ao)

    def torus(self, major, minor, centre, colour, axis="y", sides=20, section=8, kind=None, rot=None):
        n, m = segs(sides, 8), segs(section, 3)
        matrix = placed(centre, rot)
        if axis == "x":
            matrix = matrix @ RZ(-90)
        elif axis == "z":
            matrix = matrix @ RX(90)
        verts = []
        for i in range(n):
            a = 2 * math.pi * i / n
            for k in range(m):
                b = 2 * math.pi * k / m
                r = major + minor * math.cos(b)
                verts.append((r * math.cos(a), minor * math.sin(b), r * math.sin(a)))
        faces = []
        for i in range(n):
            for k in range(m):
                j, l = (i + 1) % n, (k + 1) % m
                faces.append((i * m + k, j * m + k, j * m + l, i * m + l))
        self.add(verts, faces, colour, kind, matrix)


def _area(pts):
    return 0.5 * sum(pts[i].x * pts[(i + 1) % len(pts)].y - pts[(i + 1) % len(pts)].x * pts[i].y for i in range(len(pts)))


def _cap(face, ring, base, last):
    a, b, c = (ring[i - base] for i in face)
    ccw = (b - a).cross(c - a) > 0
    return face if ccw == last else face[::-1]


def _inset(pts, c):
    """Offset a counter-clockwise outline inward by c."""
    n = len(pts)
    out = []
    for i in range(n):
        a, p, b = pts[i - 1], pts[i], pts[(i + 1) % n]
        e0, e1 = (p - a).normalized(), (b - p).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        bis = n0 + n1
        if bis.length < 1e-6:
            out.append(p + n0 * c)
            continue
        bis.normalize()
        out.append(p + bis * (c / max(0.5, bis.dot(n0))))
    return out


# ------------------------------------------------------------------ 2D outlines
def rounded_rect(x0, x1, y0, y1, r, n=3):
    """Counter-clockwise, 4 * (n + 1) points (always the same count, so two of them make a ring)."""
    r = max(1e-4, min(r, (x1 - x0) / 2 - 1e-4, (y1 - y0) / 2 - 1e-4))
    out = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            out.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return out


def circle(cx, cy, r, n=10):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


# ------------------------------------------------------------------ our own stroke lettering, on a 4 x 6 grid
GLYPHS = {
    "0": ["10 30 41 45 36 16 05 01 10"], "1": ["14.6 26 20"], "2": ["05 16 36 45 44 00 40"],
    "3": ["06 46 23.6 33.6 42.6 41 30 10 01"], "4": ["30 36 02 42"], "5": ["46 06 03.5 33.5 42.5 41 30 00"],
    "6": ["36 16 04 01 10 30 41 42.4 33.4 03.4"], "7": ["06 46 10"],
    "8": ["13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33"], "9": ["10 30 41 45 36 16 05 03.6 12.6 42.6"],
    "H": ["00 06", "40 46", "03 43"], "A": ["00 04 26 44 40", "02.4 42.4"], "R": ["00 06 36 45 44 33 03", "23 40"],
    "B": ["00 06 36 45 44 33 03", "33 42 41 30 00"], "O": ["10 30 41 45 36 16 05 01 10"], "U": ["06 01 10 30 41 46"],
    "T": ["06 46", "26 20"], "-": ["13 33"],
    "E": ["46 06 00 40", "03 33"], "G": ["45 36 16 05 01 10 30 41 43 23"], "I": ["06 46", "26 20", "00 40"],
    "N": ["00 06 40 46"], "P": ["00 06 36 45 44 33 03"], "Y": ["06 23 46", "23 20"],
}


def _points(path):
    out = []
    for token in path.split():
        x = int(token[0])
        y = float(token[1:])
        out.append((x, y))
    return out


def text_width(text, height, stroke):
    unit = height / 6
    total = 0.0
    for ch in text:
        total += (3 * unit) if ch == " " else (2 * unit if ch == "1" else 4 * unit) + stroke + 1.1 * unit
    return total - 1.1 * unit


def strokes(text, height, stroke):
    """Polylines of a string centred on (0, 0), reading along +u."""
    unit = height / 6
    u = -text_width(text, height, stroke) / 2 + stroke / 2
    for ch in text:
        if ch == " ":
            u += 3 * unit
            continue
        shift = -1.6 * unit if ch == "1" else 0.0
        for path in GLYPHS[ch]:
            yield [(u + shift + x * unit, (y - 3) * unit) for x, y in _points(path)]
        u += (2 * unit if ch == "1" else 4 * unit) + stroke + 1.1 * unit


def ribbon(line, width):
    """Left and right edges of a mitred stroke."""
    pts = [Vector(p) for p in line]
    closed = len(pts) > 3 and (pts[0] - pts[-1]).length < 1e-6
    if closed:
        pts = pts[:-1]
    n = len(pts)
    left, right = [], []
    for i in range(n):
        d0 = (pts[i] - pts[i - 1]).normalized() if (closed or i > 0) else None
        d1 = (pts[(i + 1) % n] - pts[i]).normalized() if (closed or i < n - 1) else None
        d0 = d0 or d1
        d1 = d1 or d0
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        m = (n0 + n1)
        m = n0 if m.length < 1e-6 else m.normalized()
        off = m * (width / 2 / max(0.5, m.dot(n0)))
        p = pts[i]
        if not closed and i == 0:
            p = p - d1 * width / 2
        if not closed and i == n - 1:
            p = p + d0 * width / 2
        left.append(p + off)
        right.append(p - off)
    return left, right, closed


def lettering(part, text, height, stroke, place, depth, colour, kind="glow"):
    """place(u, v, d) -> Unity point; d runs out of the surface from 0 to depth."""
    for line in strokes(text, height, stroke):
        left, right, closed = ribbon(line, stroke)
        n = len(left)
        verts = []
        for d in (0.0, depth):
            verts += [place(p.x, p.y, d) for p in left]
            verts += [place(p.x, p.y, d) for p in right]
        L0, R0, L1, R1 = 0, n, 2 * n, 3 * n
        faces = []
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            faces.append((L1 + i, L1 + j, R1 + j, R1 + i))      # face
            if depth > 0.008:                                   # thinner side walls cannot be seen
                faces.append((L0 + i, L1 + i, L1 + j, L0 + j)[::-1])
                faces.append((R0 + i, R1 + i, R1 + j, R0 + j))
        if not closed and depth > 0.008:
            faces.append((L0, L1, R1, R0))
            faces.append((L0 + n - 1, R0 + n - 1, R1 + n - 1, L1 + n - 1))
        front = [Vector(place(0, 0, depth)) - Vector(place(0, 0, 0))][0]
        mids = [(Vector(verts[L0 + i]) + Vector(verts[R1 + i])) / 2 for i in range(n)]

        def hint(at, mids=mids, front=front, verts=verts):
            if abs((at - mids[0]).dot(front.normalized()) - depth / 2) < depth * 0.1:
                return front
            nearest = min(mids, key=lambda q: (q - at).length_squared)
            side = at - nearest
            return side - front.normalized() * side.dot(front.normalized())

        part.add(verts, faces, colour, kind, solid=False, hint=hint)
