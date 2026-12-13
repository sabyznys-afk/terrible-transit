"""Sculpted primitives for the town traffic and prop recipes, on top of the shared toybox kit (not edited).

Everything becomes ordinary parts of a tb.Model, so palette, surface families, softening and export stay the kit's.
Metres, Z up, front faces -Y.  Also: the produce step (footprint-centred pivot, measured thinnest part, manifest).
"""
import json
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "ASSET_PIPELINE_RECIPES/benchmarks/common"))

import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.geometry import tessellate_polygon  # noqa: E402

import toybox as tb  # noqa: E402

ART = ROOT / "Game/Assets/Art/WN/Town"
REPORTS = ROOT / "Reports/asset_pipeline/town"


def V(*a):
    return Vector(a)


def at(x=0.0, y=0.0, z=0.0, rx=0.0, ry=0.0, rz=0.0):
    """Translation after rotations in degrees (X, then Y, then Z)."""
    return (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rz), 4, "Z")
            @ Matrix.Rotation(math.radians(ry), 4, "Y") @ Matrix.Rotation(math.radians(rx), 4, "X"))


def min_width(verts, faces):
    """Smallest thickness of a solid: the least extent along any of its face normals."""
    best, seen = 1e9, set()
    for f in faces:
        pts = [verts[i] for i in f]
        n = Vector()
        for i, p in enumerate(pts):
            n += p.cross(pts[(i + 1) % len(pts)])
        if n.length < 1e-10:
            continue
        n.normalize()
        key = tuple(round(abs(a), 2) for a in n)
        if key in seen:
            continue
        seen.add(key)
        d = [v.dot(n) for v in verts]
        best = min(best, max(d) - min(d))
    return best


def note_thin(m, value, kind="toy"):
    if kind != "glass" and value > 1e-4:
        m.thin = min(getattr(m, "thin", 1e9), value)


def emit(m, bm, groups, xform=None, thin=None, smooth=True):
    """Split a finished solid into one Model part per face group (face.material_index indexes `groups`).

    A group is (colour, surface or None, kind).
    """
    bm.normal_update()
    bm.verts.index_update()
    if xform is not None:
        bmesh.ops.transform(bm, matrix=xform, verts=bm.verts)
    bm.verts.index_update()
    verts = [v.co.copy() for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    owner = [f.material_index for f in bm.faces]
    bm.free()
    note_thin(m, thin if thin is not None else min_width(verts, faces), groups[0][2])
    for g, (colour, surface, kind) in enumerate(groups):
        used, out_faces, out_verts = {}, [], []
        for f, o in zip(faces, owner):
            if o != g:
                continue
            face = []
            for i in f:
                if i not in used:
                    used[i] = len(out_verts)
                    out_verts.append(verts[i])
                face.append(used[i])
            out_faces.append(face)
        if out_faces:
            family = surface or ("lamp" if kind == "glow" else tb.FAMILY_OF.get(colour, "matte"))
            m.parts.append((out_verts, out_faces, colour, kind, smooth, family))


def loft(m, rings, colour, surface=None, kind="toy", caps=True, xform=None, groups=None, group_of=None, thin=None,
         closed=False, orient=True):
    """Skin consecutive closed rings.  group_of(strip, edge) picks a group index for two-colour solids."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rings[0])
    count = len(rings) if closed else len(rings) - 1
    for s in range(count):
        a, b = vs[s], vs[(s + 1) % len(rings)]
        for e in range(n):
            f = bm.faces.new((a[e], a[(e + 1) % n], b[(e + 1) % n], b[e]))
            f.material_index = group_of(s, e) if group_of else 0
    if caps and not closed:
        for ring, s, flip in ((vs[0], 0, True), (vs[-1], len(rings) - 2, False)):
            f = bm.faces.new(list(reversed(ring)) if flip else ring)
            f.material_index = group_of(s, -1) if group_of else 0
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0006)
    if orient:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    emit(m, bm, groups or [(colour, surface, kind)], xform, thin)


def panel(m, points, colour, surface=None, kind="glass", facing=None, xform=None):
    """A single pane (window glass, painted graphic on a surface), wound to face `facing`."""
    pts = [Vector(p) for p in points]
    n = Vector()
    for i, p in enumerate(pts):
        n += p.cross(pts[(i + 1) % len(pts)])
    if facing is not None and n.dot(Vector(facing)) < 0:
        pts.reverse()
    if xform is not None:
        pts = [xform @ p for p in pts]
    family = surface or tb.FAMILY_OF.get(colour, "matte")
    m.parts.append((pts, [list(range(len(pts)))], colour, kind, False, family))


def outline(w, h, r, k):
    """Rounded rectangle, counter-clockwise, k segments per corner (k=0: sharp rectangle)."""
    r = max(0.0, min(r, w / 2 - 1e-4, h / 2 - 1e-4))
    if k == 0 or r == 0:
        return [(w / 2, h / 2), (-w / 2, h / 2), (-w / 2, -h / 2), (w / 2, -h / 2)]
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                       (w / 2 - r, -h / 2 + r, 270)):
        for i in range(k + 1):
            a = math.radians(a0 + 90 * i / k)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def rbox(m, size, centre, colour, r=0.04, e=0.015, axis="Y", k=2, surface=None, kind="toy", rot=None, taper=1.0):
    """A moulded block: rounded outline in the plane across `axis`, chamfered caps.  taper scales the +axis end."""
    sx, sy, sz = size
    w, h, d = {"X": (sy, sz, sx), "Y": (sx, sz, sy), "Z": (sx, sy, sz)}[axis]
    k = k if m.lod == 0 else min(k, 1) if m.lod == 1 else 0
    e = min(e, w * 0.3, h * 0.3, d * 0.3) if m.lod == 0 else 0.0

    def point(a, b, t):
        return {"X": V(t, a, b), "Y": V(a, t, b), "Z": V(a, b, t)}[axis]

    levels = ((-d / 2, e, 1.0), (-d / 2 + e, 0, 1.0), (d / 2 - e, 0, taper), (d / 2, e, taper)) if e else \
        ((-d / 2, 0, 1.0), (d / 2, 0, taper))
    rings = [[point(a * s, b * s, t) for a, b in outline(w - 2 * inset, h - 2 * inset, r - inset, k)]
             for t, inset, s in levels]
    x = Matrix.Translation(Vector(centre)) @ (rot if rot is not None else Matrix())
    loft(m, rings, colour, surface, kind, xform=x)


def tube(m, path, radius, colour, sides=6, surface=None, kind="toy", closed=False, radii=None, xform=None):
    """A round bar along a polyline; `radii` gives one radius per point."""
    pts = [Vector(p) for p in path]
    sides = sides if m.lod == 0 else 4 if m.lod == 1 else 3
    n = len(pts)
    rings, normal = [], None
    for i, p in enumerate(pts):
        before = pts[(i - 1) % n] if (closed or i > 0) else None
        after = pts[(i + 1) % n] if (closed or i < n - 1) else None
        d0 = (p - before).normalized() if before is not None else None
        d1 = (after - p).normalized() if after is not None else None
        t = ((d0 or d1) + (d1 or d0))
        t = (d1 or d0) if t.length < 1e-6 else t.normalized()
        if normal is None:
            ref = V(0, 0, 1) if abs(t.z) < 0.9 else V(1, 0, 0)
            normal = ref.cross(t).normalized()
        else:
            normal = (normal - t * normal.dot(t)).normalized()
        side = t.cross(normal).normalized()
        cos_half = max(0.5, abs(t.dot(d0 or d1)))                   # keep the thickness through a bend
        rad = (radii[i] if radii else radius)
        ring = []
        for k in range(sides):
            a = 2 * math.pi * (k + 0.5) / sides
            off = (normal * math.cos(a) + side * math.sin(a)) * rad
            if d0 is not None and d1 is not None:
                bend = (d1 - d0)
                if bend.length > 1e-4:
                    bend.normalize()
                    off += bend * off.dot(bend) * (1 / cos_half - 1)
            ring.append(p + off)
        rings.append(ring)
    low = min(radii) if radii else radius
    loft(m, rings, colour, surface, kind, xform=xform, closed=closed, thin=2 * low * math.cos(math.pi / sides)
         if m.lod == 0 else 1.0)


def lathe(m, profile, centre, colour, seg=12, axis="Z", surface=None, kind="toy", xform=None, groups=None,
          group_of=None, scale=(1.0, 1.0), thin=None):
    """Revolve [(radius, height)] around `axis`.  A radius of 0 closes to a point."""
    seg = seg if m.lod == 0 else max(5, seg * 2 // 3) if m.lod == 1 else max(4, seg // 3)
    rings = []
    for r, h in profile:
        ring = []
        for i in range(seg):
            a = 2 * math.pi * (i + 0.5) / seg
            c, s = r * math.cos(a) * scale[0], r * math.sin(a) * scale[1]
            ring.append(V(c, s, h) if axis == "Z" else V(h, c, s) if axis == "X" else V(c, h, s))
        rings.append(ring)
    x = Matrix.Translation(Vector(centre))
    if xform is not None:
        x = xform @ x
    caps = profile[0][0] > 1e-6 and profile[-1][0] > 1e-6
    if not caps and (profile[0][0] > 1e-6 or profile[-1][0] > 1e-6):
        end, idx = (rings[0], 0) if profile[0][0] > 1e-6 else (rings[-1], -1)
        h = profile[idx][1]
        point = V(0, 0, h) if axis == "Z" else V(h, 0, 0) if axis == "X" else V(0, h, 0)
        rings.insert(0 if idx == 0 else len(rings), [point.copy() for _ in end])
        if idx == 0 and group_of:
            inner = group_of
            group_of = lambda s, e: inner(max(0, s - 1), e)      # noqa: E731
        caps = False
    loft(m, rings, colour, surface, kind, caps=caps, xform=x, groups=groups, group_of=group_of, thin=thin)


def slab(m, poly, z0, thickness, colour, e=0.008, surface=None, kind="toy", xform=None, thin=None):
    """A flat cut-out shape (x, y), counter-clockwise, lying from z0 upwards with chamfered edges."""
    n = len(poly)

    def inset(d):
        out = []
        for i in range(n):
            a, b, c = V(*poly[i - 1], 0), V(*poly[i], 0), V(*poly[(i + 1) % n], 0)
            n0, n1 = (b - a).normalized(), (c - b).normalized()
            m0, m1 = V(-n0.y, n0.x, 0), V(-n1.y, n1.x, 0)
            mm = m0 + m1
            mm = m0 if mm.length < 1e-6 else mm.normalized()
            out.append(b + mm * min(d / max(0.45, mm.dot(m0)), d * 2))
        return out

    e = e if m.lod == 0 else 0.0
    levels = [(z0, e), (z0 + e, 0), (z0 + thickness - e, 0), (z0 + thickness, e)] if e else [(z0, 0), (z0 + thickness, 0)]
    rings = [[V(p.x, p.y, z) for p in inset(d)] for z, d in levels]
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    for a, b in zip(vs, vs[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    for ring, flip in ((vs[0], True), (vs[-1], False)):
        for tri in tessellate_polygon([[v.co for v in ring]]):
            pick = [ring[i] for i in tri]
            nz = (pick[1].co - pick[0].co).cross(pick[2].co - pick[0].co).z
            if (nz > 0) == flip:
                pick.reverse()
            bm.faces.new(pick)
    emit(m, bm, [(colour, surface, kind)], xform, thin if thin is not None else thickness)


def ball(m, radii, centre, colour, seg=8, rings=5, surface=None, kind="toy"):
    seg = seg if m.lod == 0 else max(5, seg * 2 // 3) if m.lod == 1 else 4
    rings = rings if m.lod == 0 else max(3, rings * 2 // 3) if m.lod == 1 else 2
    profile = [(math.sin(math.pi * i / rings), -math.cos(math.pi * i / rings)) for i in range(rings + 1)]
    profile[0], profile[-1] = (0.0, -1.0), (0.0, 1.0)
    pts = []
    for r, h in profile:
        pts.append([V(centre[0] + radii[0] * r * math.cos(2 * math.pi * i / seg),
                      centre[1] + radii[1] * r * math.sin(2 * math.pi * i / seg),
                      centre[2] + radii[2] * h) for i in range(seg)])
    note_thin(m, 2 * min(radii), kind)
    loft(m, pts, colour, surface, kind, caps=False, thin=1.0)


def shift(model, offset):
    model.parts = [([v - offset for v in p[0]],) + tuple(p[1:]) for p in model.parts]


def extent(model):
    vs = [v for p in model.parts for v in p[0]]
    return (Vector([min(v[i] for v in vs) for i in range(3)]), Vector([max(v[i] for v in vs) for i in range(3)]))


def centred(design):
    """The design as a tb build function with its pivot moved to the centre of the footprint, on the ground."""
    probe = tb.Model(0)
    design(probe)
    low, high = extent(probe)
    offset = V((low.x + high.x) / 2, (low.y + high.y) / 2, low.z)
    seen = {"thin": probe.thin, "size": high - low}

    def build(m):
        design(m)
        shift(m, offset)

    return build, offset, seen


def make(name, design, category, colliders, lods, lod_heights, glass_alpha=tb.GLASS_ALPHA, recipe="props"):
    """Produce one asset and check its budgets.  colliders are (size, centre) in the design's own coordinates."""
    build, offset, seen = centred(design)
    if colliders is None:                                     # one box around the whole asset
        size = seen["size"]
        colliders = [(tuple(size), tuple(offset + V(0, 0, size.z / 2)))]
    hulls = [(size, tuple(Vector(c) - offset)) for size, c in colliders]
    report = tb.produce(name, build, ART / name, REPORTS / name, lods=lods, colliders=hulls, category=category,
                        glass_alpha=glass_alpha, lod_heights=lod_heights,
                        extra={"thinnest_part_m": round(seen["thin"], 4),
                               "thinnest_note": "least width of each modelled solid; glass panes excluded",
                               "size_zup_m": [round(a, 3) for a in seen["size"]]})
    path = ART / name / "manifest.json"
    manifest = json.loads(path.read_text(encoding="utf-8"))
    manifest["provenance"] = (f"Generated by ASSET_PIPELINE_RECIPES/town/{recipe}/make.py with Blender. "
                              "No external models, textures, fonts or AI generation.")
    manifest["stage"] = "town candidate: not production until the owner approves it"
    path.write_text(json.dumps(manifest, indent=1) + "\n", encoding="utf-8")
    budget = {"prop": (800, 300), "vehicle": (3000, 1200)}[category]
    over = [f"{name} {lv} {report['triangles'][lv]} > {limit}" for lv, limit in zip(("LOD0", "LOD1"), budget)
            if report["triangles"].get(lv, 0) > limit]
    print("TT_ASSET", name, report["triangles"], "thin", report["thinnest_part_m"], "size", report["size_zup_m"],
          "OVER " + "; ".join(over) if over else "ok")
    return over
