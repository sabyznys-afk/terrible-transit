"""Removes triangles nobody can see, and gives every face its Toybox surface family.

merge_flat   joins coplanar faces of one colour (the wall grids are split far finer than their shape needs).
cull_hidden  drops faces that are buried: from every sample point on them, every direction is blocked at once.
             Only parts that are on screen whenever the face's own part is on screen may hide it, so nothing
             disappears when the game takes the roof off, opens a door, deploys the ramp or lifts the hatch.
family_of    surface family of a face (ASSET_PIPELINE_RECIPES/benchmarks/common/surfaces.py), from colour and part.
"""
import math

import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from layout import R2

# parts the game or the review views take away together (DemoArt.cs, CityBus14Builder.HiddenWithRoof)
LID = ("body_upper", "interior_lining", "roof_", "ceiling_", "destination_sign_front", "route_number_rear")
CUT = ("body_window_band", "glass_", "mirror_")
MOVING = ("door_front_", "door_middle_", "wheel_fl_", "wheel_fr_", "wheel_ml_", "wheel_mr_", "wheel_rl_", "wheel_rr_",
          "control_", "ramp_middle", "roof_hatch_lid", "roof_bag_")

NEAR, BACK = 0.030, 0.20          # blocked: any surface this close, or the inside of a solid this close
SPACING = 0.035                   # distance between sample points on a face


def _class(name):
    if name.startswith("roof_access_ladder"):
        return 0
    return 1 if name.startswith(LID) else 2 if name.startswith(CUT) else 0


def _moving_group(name):
    if name.startswith("door_pedestal") or name.startswith("door_sill"):
        return None
    if not name.startswith(MOVING):
        return None
    if name.startswith("wheel_"):
        return name[:8]                        # tyre and rim turn together
    return name


def normal_of(verts, face):
    n = Vector()
    for i in range(len(face)):
        n += verts[face[i]].cross(verts[face[(i + 1) % len(face)]])
    return n.normalized() if n.length > 1e-10 else Vector()


# ------------------------------------------------------------------ 1 coplanar faces
def merge_flat(part):
    """Coplanar neighbours of one colour become one polygon.  Region boundaries keep all their vertices (no T-junctions)."""
    groups, keep = {}, []
    for i, face in enumerate(part.faces):
        ao = part.ao[i]
        if ao is None:
            key = (part.colour[i], part.kind[i], None)
        elif min(ao) > 0.999:
            key = (part.colour[i], part.kind[i], 1.0)
        else:
            keep.append(i)
            continue
        groups.setdefault(key, []).append(i)
    faces = [(part.faces[i], part.colour[i], part.kind[i], part.ao[i]) for i in keep]
    for (colour, kind, flat), members in groups.items():
        bm, at, source = bmesh.new(), {}, {}
        spare = []
        for i in members:
            loop = []
            for v in part.faces[i]:
                key = tuple(round(c, 4) for c in part.verts[v])
                if key not in at:
                    at[key] = bm.verts.new(part.verts[v])
                    source[at[key]] = v
                loop.append(at[key])
            try:
                if len(set(loop)) < 3:
                    raise ValueError
                bm.faces.new(loop)
            except ValueError:
                spare.append(i)
        bm.normal_update()
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.15), use_dissolve_boundaries=False,
                                 verts=list(bm.verts), edges=list(bm.edges))
        big = [f for f in bm.faces if len(f.verts) > 4]
        if big:
            bmesh.ops.triangulate(bm, faces=big, quad_method="BEAUTY", ngon_method="EAR_CLIP")
        merged = [[source[v] for v in f.verts] for f in bm.faces]
        bm.free()
        before = sum(len(part.faces[i]) - 2 for i in members)
        if sum(len(f) - 2 for f in merged) + sum(len(part.faces[i]) - 2 for i in spare) < before:
            faces += [(f, colour, kind, None if flat is None else [flat] * len(f)) for f in merged]
            faces += [(part.faces[i], colour, kind, part.ao[i]) for i in spare]
        else:
            faces += [(part.faces[i], colour, kind, part.ao[i]) for i in members]
    part.faces = [f[0] for f in faces]
    part.colour = [f[1] for f in faces]
    part.kind = [f[2] for f in faces]
    part.ao = [f[3] for f in faces]


# ------------------------------------------------------------------ 2 buried faces
def _rays():
    out = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(20):                                  # over the hemisphere (y is the normal)
        y = 1.0 - (i + 0.5) / 22.0
        r = math.sqrt(1 - y * y)
        out.append(Vector((r * math.cos(i * golden), y, r * math.sin(i * golden))))
    for i in range(12):                                  # grazing, to find open slits
        a = 2 * math.pi * (i + 0.37) / 12
        out.append(Vector((math.cos(a), 0.05, math.sin(a))).normalized())
    return out


RAYS = _rays()


def _samples(points):
    centre = sum(points, Vector()) / len(points)
    out = [centre]
    for i in range(len(points)):
        a, b = points[i], points[(i + 1) % len(points)]
        steps_u = max(1, int((b - a).length / SPACING))
        mid = (a + b) / 2
        steps_v = max(1, int((mid - centre).length / SPACING))
        for u in range(steps_u + 1):
            edge = a.lerp(b, 0.03 + 0.94 * u / steps_u)
            for v in range(steps_v):
                out.append(edge.lerp(centre, 0.04 + 0.96 * v / steps_v))
    return out


def _blocked(origin, direction, tree):
    hit, normal, _, dist = tree.ray_cast(origin, direction, BACK)
    if hit is None:
        return False
    if dist < 0.0015:                                    # the face's own plane (or a twin of it): look past
        again, normal2, _, dist2 = tree.ray_cast(hit + direction * 0.0008, direction, BACK)
        if again is None:
            return False
        dist, normal = dist + dist2, normal2
    return dist < NEAR or normal.dot(direction) > 0


def _hidden(points, n, tree):
    ref = Vector((0, 1, 0)) if abs(n.y) < 0.9 else Vector((1, 0, 0))
    tx = ref.cross(n).normalized()
    tz = n.cross(tx)
    directions = [tx * r.x + n * r.y + tz * r.z for r in RAYS]
    for p in _samples(points):
        origin = p + n * 0.0006
        for direction in directions:
            if not _blocked(origin, direction, tree):
                return False
    return True


def _tree(parts):
    verts, faces = [], []
    for part in parts:
        base = len(verts)
        verts += part.verts
        faces += [[base + i for i in f] for f, kind in zip(part.faces, part.kind) if kind != "glass"]
    return BVHTree.FromPolygons(verts, faces) if faces else None


def _drop(part, gone):
    for name in ("faces", "colour", "kind", "ao"):
        setattr(part, name, [v for i, v in enumerate(getattr(part, name)) if i not in gone])


def cull_hidden(parts, ground=0.36):
    """parts: {name: kit.Part}.  Returns the number of triangles removed."""
    fixed = {c: [p for n, p in parts.items() if _moving_group(n) is None and _class(n) == c and not n.startswith("glass_")]
             for c in (0, 1, 2)}
    trees = {0: _tree(fixed[0]), 1: _tree(fixed[0] + fixed[1] + fixed[2]), 2: _tree(fixed[0] + fixed[2])}
    groups = {}
    for name, part in parts.items():
        if _moving_group(name):
            groups.setdefault(_moving_group(name), []).append(part)
    moving = {g: _tree(members) for g, members in groups.items()}
    decided, removed = {}, 0
    for name, part in parts.items():
        if name.startswith("glass_"):
            continue
        group = _moving_group(name)
        tree = moving[group] if group else trees[_class(name)]
        gone = set()
        for i, face in enumerate(part.faces):
            points = [part.verts[v] for v in face]
            n = normal_of(part.verts, face)
            if n.length == 0:
                gone.add(i)
                continue
            under = n.y < -0.9 and max(p.y for p in points) < ground and not name.startswith(("wheel_", "bumper_", "mirror_"))
            if under or _hidden(points, n, tree):
                gone.add(i)
        decided[name] = gone
    for name, gone in decided.items():
        removed += sum(len(parts[name].faces[i]) - 2 for i in gone)
        _drop(parts[name], gone)
    return removed


def cull_alone(part):
    """A repeated prototype (the passenger seat) may only be hidden by itself."""
    tree = _tree([part])
    gone = {i for i, face in enumerate(part.faces)
            if _hidden([part.verts[v] for v in face], normal_of(part.verts, face), tree)}
    removed = sum(len(part.faces[i]) - 2 for i in gone)
    _drop(part, gone)
    return removed


# ------------------------------------------------------------------ 3 surface families
BY_COLOUR = {"rubber": "rubber", "metal": "metal", "metal_dark": "plastic", "seat_fabric": "fabric", "seat_fabric_light": "fabric",
             "wood": "wood", "wood_dark": "wood", "paper": "matte", "floor": "rubber", "runner": "rubber",
             "runner_dark": "rubber"}
PAINT = {"teal", "teal_dark", "teal_light", "amber", "off_white", "yellow", "red"}
OUTSIDE = ("body_", "bumper_", "mirror_", "door_front_", "door_middle_", "headlight", "tail_light", "destination_sign",
           "route_number", "front_grille", "rear_engine", "number_plate", "roof_", "windscreen")


def family_of(part, colour, kind):
    if kind == "glow":
        return "lamp"
    if R2 and colour == "metal" and part.startswith("wheel_"):
        return "paint_vehicle"      # as metal the rims came out black in Unity: they have little to reflect
    if part.startswith("roof_bag_"):
        return "rubber" if colour == "rubber" else "metal" if colour == "metal" else "fabric"
    if colour in BY_COLOUR:
        return BY_COLOUR[colour]
    if colour in PAINT:
        return "paint_vehicle"
    if colour == "ink" and part.startswith(OUTSIDE):
        return "paint_vehicle"
    return "plastic"
