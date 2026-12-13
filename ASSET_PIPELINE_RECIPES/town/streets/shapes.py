"""Shapes shared by the town recipes (streets and vegetation), on top of ../../benchmarks/common/toybox.py.

Every function takes a toybox Model first.  Metres, Z up, front faces -Y.  Parts go through Model.add, so each one
carries its palette colour and surface family.  Higher LODs drop chamfers and use fewer segments.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "ASSET_PIPELINE_RECIPES/benchmarks/common"))
sys.path.append(str(ROOT / "ASSET_PIPELINE_RECIPES/city_bus_14m5"))
import toybox as tb  # noqa: E402
import kit as busfont  # noqa: E402   (only GLYPHS, strokes, ribbon and text_width are used)

busfont.GLYPHS.update({                       # the bus font's 4 x 6 grid, letters the bus does not use
    "E": ["46 06 00 40", "03 33"], "K": ["00 06", "46 02", "13.5 40"], "M": ["00 06 23 46 40"],
    "P": ["00 06 36 45 44 33 03"], "S": ["45 36 16 05 04 13 33 42 41 30 10 01"],
})

OUT = ROOT / "Game/Assets/Art/WN/Town"
REPORT = ROOT / "Reports/asset_pipeline/town"


def part(m, verts, faces, colour, kind="toy", surface=None, thickness=None, closed=False):
    """Raw polygons.  Winding must already face outwards unless closed=True, which recomputes it."""
    if not faces:
        return
    if thickness is not None:
        m.smallest = min(m.smallest, thickness)
    bm = bmesh.new()
    made = [bm.verts.new(v) for v in verts]
    for f in faces:
        bm.faces.new([made[i] for i in f])
    if closed:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m.add(bm, colour, kind, surface=surface)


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


def extrude(m, profile, axis, lo, hi, colour, c=0.012, kind="toy", surface=None, caps=True):
    """A 2-D profile extruded along one axis with chamfered end rims.  axis X: (y,z); Y: (x,z); Z: (x,y)."""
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
    if caps:
        for r in (0, len(rings) - 1):
            flat = [Vector((p[0], p[1], 0)) for p in rings[r][0]]
            faces += [tuple(r * n + i for i in tri) for tri in tessellate_polygon([flat])]
    part(m, verts, faces, colour, kind, surface, thickness=hi - lo, closed=True)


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


def rect(u0, v0, u1, v1):
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def disc(cu, cv, r, n=8):
    return [(cu + r * math.cos(2 * math.pi * (i + 0.5) / n), cv + r * math.sin(2 * math.pi * (i + 0.5) / n))
            for i in range(n)]


def rbox(m, size, centre, colour, c=0.02, axis="X", surface=None, kind="toy"):
    """A box with chamfers on the long edges and end rims (60 triangles at LOD0, 12 above)."""
    m.smallest = min(m.smallest, *size)
    k = "XYZ".index(axis)
    u, v = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[k]
    a, b = size[u] / 2, size[v] / 2
    c = min(c, 0.3 * min(size))
    cu, cv = centre[u], centre[v]
    if m.lod == 0:
        profile = [(cu - a + c, cv - b), (cu + a - c, cv - b), (cu + a, cv - b + c), (cu + a, cv + b - c),
                   (cu + a - c, cv + b), (cu - a + c, cv + b), (cu - a, cv + b - c), (cu - a, cv - b + c)]
    else:
        profile = rect(cu - a, cv - b, cu + a, cv + b)
    extrude(m, profile, axis, centre[k] - size[k] / 2, centre[k] + size[k] / 2, colour, c=c, surface=surface, kind=kind)


TO_FRONT = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))       # local +Z becomes -Y (a proper rotation)


def lathe(m, centre, profile, segments, colour, kind="toy", surface=None, turn=0.0, front=False, scale_y=1.0):
    """Turned shape, profile [(radius, z), ...] traced from the bottom centre outwards and up.

    front=True turns the axis to face -Y (lenses, hubs); centre is then the point the profile's z = 0 sits at.
    """
    n = segments if segments <= 4 else m.segments(segments)
    centre = Vector(centre)
    ang = [2 * math.pi * (i + turn) / n for i in range(n)]
    rows, verts = [], []
    for r, z in profile:
        base = len(verts)
        if r <= 1e-6:
            points = [Vector((0, 0, z))]
        else:
            points = [Vector((r * math.cos(a), r * math.sin(a) * scale_y, z)) for a in ang]
        verts += [centre + (TO_FRONT @ p if front else p) for p in points]
        rows.append(list(range(base, len(verts))))
    faces = []
    for low, high in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n
            if len(low) == 1 and len(high) > 1:
                faces.append((low[0], high[j], high[i]))
            elif len(high) == 1 and len(low) > 1:
                faces.append((low[i], low[j], high[0]))
            elif len(low) > 1:
                faces.append((low[i], low[j], high[j], high[i]))
    part(m, verts, faces, colour, kind, surface)


def post(m, x, y, z0, z1, r, colour, segments=8, r_top=None, surface=None, cap=False):
    """A round post without bottom cap."""
    m.smallest = min(m.smallest, 2 * r)
    profile = [(r, z0), (r if r_top is None else r_top, z1)]
    if cap:
        profile.append((0, z1))
    lathe(m, (x, y, 0), profile, segments, colour, surface=surface)


def sweep(m, points, radii, segments, colour, caps=(True, True), surface=None, turn=0.0):
    """A tube along a path; radii is one number or one per point."""
    points = [Vector(p) for p in points]
    radii = [radii] * len(points) if isinstance(radii, (int, float)) else radii
    n = segments if segments <= 4 else m.segments(segments)
    tangents = []
    for i in range(len(points)):
        a, b = points[max(0, i - 1)], points[min(len(points) - 1, i + 1)]
        tangents.append((b - a).normalized())
    u = Vector((1, 0, 0)) if abs(tangents[0].x) < 0.9 else Vector((0, 1, 0))
    verts, rows = [], []
    for p, t, r in zip(points, tangents, radii):
        u = (u - t * u.dot(t)).normalized()
        v = t.cross(u)
        base = len(verts)
        verts += [p + (u * math.cos(2 * math.pi * (i + turn) / n) + v * math.sin(2 * math.pi * (i + turn) / n)) * r
                  for i in range(n)]
        rows.append(list(range(base, base + n)))
    faces = []
    for low, high in zip(rows, rows[1:]):
        faces += [(low[i], low[(i + 1) % n], high[(i + 1) % n], high[i]) for i in range(n)]
    if caps[0]:
        faces.append(tuple(reversed(rows[0])))
    if caps[1]:
        faces.append(tuple(rows[-1]))
    part(m, verts, faces, colour, surface=surface)


def ball(m, centre, radius, colour, segments=8, rings=6, surface=None):
    m.ball((radius, radius, radius), centre, colour, segments=segments, rings=rings, surface=surface)


def paint(m, frame, polygon, colour, lift=0.004, kind="toy", surface=None):
    """Flat painted graphic on a face.  frame = (origin, u_axis, v_axis); the normal is u x v."""
    origin, u, v = (Vector(a) for a in frame)
    normal = u.cross(v).normalized()
    verts = [origin + u * p[0] + v * p[1] + normal * lift for p in polygon]
    faces = []
    for tri in tessellate_polygon([[Vector((p[0], p[1], 0)) for p in polygon]]):
        a, b, c = (verts[i] for i in tri)
        faces.append(tri if (b - a).cross(c - a).dot(normal) > 0 else (tri[0], tri[2], tri[1]))
    part(m, verts, faces, colour, kind, surface)


def lettering(m, frame, text, height, stroke, ink, lift=0.006, max_width=10.0):
    """The bus's stroke font, painted flat and centred on the frame origin."""
    scale = min(1.0, max_width / busfont.text_width(text, height, stroke))
    for line in busfont.strokes(text, height * scale, stroke * scale):
        left, right, closed = busfont.ribbon(line, stroke * scale)
        n = len(left)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            paint(m, frame, [left[i], left[j], right[j], right[i]], ink, lift)


OVER = []                                     # budget breaches, asserted by each recipe after the whole set


def produce(name, build, category, views, colliders=(), lod_heights=(0.25, 0.09, 0.01), extra=None,
            recipe="ASSET_PIPELINE_RECIPES/town/streets/make.py", budget=800, lod1_budget=300):
    """tb.produce into Town/<name>, then correct the manifest's provenance and check the budgets."""
    if "--no-renders" in sys.argv:
        views = ()
    only = sys.argv[sys.argv.index("--only") + 1].split(",") if "--only" in sys.argv else None
    if only and name not in only:
        return None
    report = tb.produce(name, build, OUT / name, REPORT / name, colliders=colliders,
                        views=[(f"{name}_{stem}", p, t, lens) for stem, p, t, lens in views],
                        category=category, lod_heights=lod_heights, extra=extra)
    if report["thinnest_part_m"] > 1e8:           # only raw polygons and turned shapes: nothing was measured
        report["thinnest_part_m"] = None
        (REPORT / name / "report.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    path = OUT / name / "manifest.json"
    manifest = json.loads(path.read_text(encoding="utf-8"))
    manifest["stage"] = "candidate: not production until the owner approves it"
    manifest["provenance"] = (f"Generated by {recipe} with Blender. No external models, textures, engine fonts or "
                              "AI generation.")
    if extra:
        manifest.update(extra)
    path.write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    tris = report["triangles"]
    if tris["LOD0"] > budget or (category != "road" and tris["LOD1"] > lod1_budget):
        OVER.append((name, tris))
    if len(report["materials"]) > (2 if category == "vegetation" else 3):
        OVER.append((name, report["materials"]))
    return report
