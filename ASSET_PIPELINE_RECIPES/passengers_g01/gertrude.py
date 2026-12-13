"""Finished model of "gertrude" (benchmark character): short, round, stooped older lady with a stick, a hip handbag and a bun or hat.

make.py calls this when the archetype carries the "finished" flag; the skeleton, object names and clips are the shared ones.
Everything is written here: lofted rounded forms with blended weights, faces as shapes lying on the head, colours as palette cells.
Z up, facing -Y, metres.  lod 0/1/2 use different segment counts and drop small detail.

Corrective shapes (blend shapes in Unity): skinning alone cannot make a round skirt sit on a seat, so "pose_sit" reshapes the
skirt into a lap, keeps her within the seat's width and in front of the backrest, moves the bag onto the lap and brings her
hands to the bag and to the stick, which stands between her knees ("pose_sleep" is the same for the slumped sleeping pose);
"pose_angry", "pose_complain" and "pose_cheer" only turn the stick.  The game code switches them.
"""
import copy
import math

from mathutils import Matrix, Quaternion, Vector

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
TAU = 2 * math.pi

# Extra palette cells, appended after the cells of all eight archetypes so that nobody else's UVs move.
EXTRA = {
    "white": (0.97, 0.96, 0.92), "lid": (0.89, 0.64, 0.52), "brow": (0.47, 0.42, 0.43), "lip": (0.72, 0.27, 0.30),
    "tongue": (0.90, 0.45, 0.45), "cheek": (0.95, 0.58, 0.52), "collar": (0.99, 0.96, 0.88), "brass": (0.96, 0.72, 0.22),
    "gem": (0.14, 0.56, 0.68), "hem": (0.66, 0.50, 0.38), "stocking": (0.76, 0.58, 0.48), "leather": (0.40, 0.21, 0.12),
    "bag": (0.20, 0.40, 0.30), "bagdark": (0.12, 0.27, 0.20), "wood": (0.55, 0.31, 0.13), "hairshade": (0.64, 0.64, 0.70),
    "sweat": (0.55, 0.80, 0.98),
}
SHADE = {"trim": 0.70, "hat": 0.82}      # variants of the top colour; they follow palette b and turn red when upset


def cells(cell, name, a):
    """Register Gertrude's extra cells and return every cell index she uses."""
    c = {k: cell(f"g:{k}", v) for k, v in EXTRA.items()}
    for key, factor in SHADE.items():
        c[key] = cell(f"top:{name}:{key}", tuple(v * factor for v in a["top"]))
    c.update(top=cell(f"top:{name}", a["top"]), skirt=cell(f"legs:{name}", a["legs"]), hair=cell(f"hair:{name}", a["hair"]),
             dark=cell(f"accent:{name}", a["accent"]), skin=cell(f"skin{a['skin']}", None), sole=cell("shoe", None),
             pupil=cell("eye", None), mouth=cell("mouth", None))
    return c


# ------------------------------------------------------------------ primitives
class Kit:
    def __init__(self, body, seats):
        self.body = body
        self.seats = seats        # shape name -> (Pose of the seated figure, the same with her arms where the shape wants them)
        self.torso = False        # while True, what is added must stay inside the seat when seated
        self.arm = False          # while True, what is added is arm or hand
        self.shapes = {}          # group -> shape name -> {vertex index: bind-space position}

    def add(self, group, verts, faces, colour, weights, outward=None, alt=None):
        """colour: cell or one per face.  weights: bone name, {bone: w}, or one per vertex.  outward(point) orients an open sheet;
        a closed shell (outward None) is turned so that its signed volume is positive (Unity culls back faces).
        alt: {shape name: (Pose, posed position of every vertex)}."""
        verts = [Vector(v) for v in verts]
        faces = [list(f) for f in faces]
        colours = colour if isinstance(colour, list) else [colour] * len(faces)
        per_vertex = weights if isinstance(weights, list) else [weights] * len(verts)
        if outward is None:
            volume = 0.0
            for f in faces:
                for i in range(1, len(f) - 1):
                    volume += verts[f[0]].dot(verts[f[i]].cross(verts[f[i + 1]]))
            if volume < 0:
                faces = [f[::-1] for f in faces]
        else:
            for k, f in enumerate(faces):
                normal = Vector()
                for i in range(len(f)):
                    p, q = verts[f[i]], verts[f[(i + 1) % len(f)]]
                    normal += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
                centre = sum((verts[i] for i in f), Vector()) / len(f)
                if normal.dot(outward(centre)) < 0:
                    faces[k] = f[::-1]
        store_v, store_f = self.body.parts.setdefault(group, ([], []))
        base = len(store_v)
        store_v.extend(zip(verts, per_vertex))
        store_f.extend(([base + i for i in f], c) for f, c in zip(faces, colours))
        if (self.torso or self.arm) and not alt:
            alt = {name: (seat, [seat.within_seat((arms if self.arm else seat).posed(v, w)) for v, w in zip(verts, per_vertex)])
                   for name, (seat, arms) in self.seats.items()}
        for name, (pose, targets) in (alt or {}).items():
            store = self.shapes.setdefault(group, {}).setdefault(name, {})
            for i, (v, w, target) in enumerate(zip(verts, per_vertex, targets)):
                bind = pose.bind(Vector(target), w)
                if (bind - v).length > 1e-5:
                    store[base + i] = bind

    def loft(self, group, rings, colour, weights, start=None, end=None, alt=None, start_weight=None, start_colour=None):
        """Closed rings of equal length, joined by quads, with a fan to `start` and `end`.  colour(band) or a cell; weights per ring.
        alt: {shape name: (Pose, posed rings, posed start, posed end)}."""
        n = len(rings[0])
        verts = [p for r in rings for p in r]
        per = []
        for k, r in enumerate(rings):
            w = weights[k] if isinstance(weights, list) else weights
            per += w if isinstance(w, list) else [w] * n
        faces, colours = [], []
        pick = colour if callable(colour) else (lambda band: colour)
        for k in range(len(rings) - 1):
            for i in range(n):
                faces.append((k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i))
                colours.append(pick(k))
        extra = {name: (entry[0], [p for r in entry[1] for p in r]) for name, entry in (alt or {}).items()}
        for point, k, band, which in ((start, 0, 0, 2), (end, len(rings) - 1, len(rings) - 2, 3)):
            if point is None:
                continue
            index = len(verts)
            verts.append(point)
            per.append(start_weight if start_weight and which == 2 else per[k * n])
            for name in extra:
                extra[name][1].append(alt[name][which])
            for i in range(n):
                pair = (k * n + i, k * n + (i + 1) % n)
                faces.append((index, pair[1], pair[0]) if k == 0 else (index, pair[0], pair[1]))
                colours.append(start_colour if start_colour is not None and which == 2 else pick(band))
        self.add(group, verts, faces, colours, per, alt=extra or None)

    def ellipsoid(self, group, centre, radii, segs, rings, colour, weights, rot=None, lumps=None):
        centre = Vector(centre)
        rot = rot or Quaternion()

        def point(theta, phi):
            k = 1.0 if lumps is None else lumps(theta, phi)
            local = Vector((radii[0] * math.sin(theta) * math.cos(phi), radii[1] * math.sin(theta) * math.sin(phi), radii[2] * math.cos(theta)))
            return centre + rot @ (local * k)

        loops = [[point(math.pi * r / rings, TAU * i / segs) for i in range(segs)] for r in range(1, rings)]
        self.loft(group, loops, colour, weights, start=point(0, 0), end=point(math.pi, 0))

    def tube(self, group, points, radii, sides, colour, weights, caps=True, alt=None):
        """alt: {shape name: (Pose, posed path with as many points)}."""
        radii = radii if isinstance(radii, (list, tuple)) else [radii] * len(points)

        def build(path):
            path = [Vector(p) for p in path]
            rings, normal = [], None
            for k, p in enumerate(path):
                tangent = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
                if normal is None:
                    normal = tangent.orthogonal().normalized()
                normal = (normal - tangent * normal.dot(tangent)).normalized()
                other = tangent.cross(normal)
                rings.append([p + (normal * math.cos(TAU * i / sides) + other * math.sin(TAU * i / sides)) * radii[k] for i in range(sides)])
            tail = (path[-1] - path[-2]).normalized()
            head = (path[0] - path[1]).normalized()
            return (rings, path[0] + head * radii[0] * 0.6 if caps else None, path[-1] + tail * radii[-1] * 0.6 if caps else None)

        rings, first, last = build(points)
        self.loft(group, rings, colour, weights, start=first, end=last,
                  alt={name: (pose,) + build(path) for name, (pose, path) in (alt or {}).items()} or None)

    def torus(self, group, centre, u, v, radius_u, radius_v, thick, segs, sides, colour, weights):
        centre, u, v = Vector(centre), Vector(u).normalized(), Vector(v).normalized()
        axis = u.cross(v)
        rings = []
        for i in range(segs):
            a = TAU * i / segs
            mid = centre + u * radius_u * math.cos(a) + v * radius_v * math.sin(a)
            out = (u * math.cos(a) + v * math.sin(a)).normalized()
            rings.append([mid + (out * math.cos(TAU * s / sides) + axis * math.sin(TAU * s / sides)) * thick for s in range(sides)])
        n = sides
        verts = [p for r in rings for p in r]
        faces = [(k * n + i, k * n + (i + 1) % n, ((k + 1) % segs) * n + (i + 1) % n, ((k + 1) % segs) * n + i) for k in range(segs) for i in range(n)]
        self.add(group, verts, faces, colour, weights)


def lock(kit, group, head, points, width, thick, colour, sides=4):
    """A tapered flat lock of hair along 3-D points: wide across the head, thin off it, ending in a tip."""
    points = [Vector(p) for p in points]
    taper = [0.55 + 0.45 * math.sin(math.pi * min(0.75, (i + 0.35) / len(points))) for i in range(len(points) - 1)]
    rings = []
    for i, p in enumerate(points[:-1]):
        tangent = (points[i + 1] - points[max(i - 1, 0)]).normalized()
        normal = p - head.c
        normal = (normal - tangent * normal.dot(tangent)).normalized()
        across = tangent.cross(normal).normalized()
        rings.append([p + (across * math.cos(TAU * s / sides) * width + normal * math.sin(TAU * s / sides) * thick) * taper[i] for s in range(sides)])
    kit.loft(group, rings, colour, "Head", start=points[0] + (points[0] - points[1]).normalized() * thick * 0.5, end=points[-1])


def lerp_table(table, x):
    """Piecewise-linear lookup in [(x, value or tuple)], sorted by x."""
    if x <= table[0][0]:
        return table[0][1]
    for (x0, v0), (x1, v1) in zip(table, table[1:]):
        if x <= x1:
            t = (x - x0) / (x1 - x0)
            return tuple(a + (b - a) * t for a, b in zip(v0, v1)) if isinstance(v0, tuple) else v0 + (v1 - v0) * t
    return table[-1][1]


def blend(a, b, t):
    t = min(1.0, max(0.0, t))
    if t <= 0.0:
        return a
    if t >= 1.0:
        return b
    return {a: 1.0 - t, b: t}


# ------------------------------------------------------------------ poses of the corrective shapes
SEAT_HIPS = 0.575                # height of the Hips bone above the figure root when seated: the game code lifts her to this
BACKREST = (0.094, 0.13)         # furthest back the clothes may reach behind the thigh joints: at the joints, and per metre above
SEAT_HALF_WIDTH = 0.212          # a bus seat and its share of the wall are 0.22 m to each side
WALL_RAIL = (0.184, 0.80, 0.92)  # on window seats a rail stands out of the wall: half width there, and its heights above the anchor
# seated, from the point between the thigh joints (+x = her left, -y = forwards)
BAG_ON_LAP = Vector((-0.092, -0.268, 0.214))
HAND_ON_BAG = Vector((-0.128, -0.262, 0.318))
STICK_GRIP = Vector((0.090, -0.452, 0.198))
HAND_ON_STICK = Vector((0.128, -0.408, 0.212))


class Pose:
    """One pose of make.py's clips as matrices: where a bound point goes, and the way back."""

    def __init__(self, j, bones, pose, arguments):
        rotations, hips = pose(**arguments)
        turn, head, self.m = {}, {}, {}
        for bone, parent, _ in bones:
            q = rotations.get(bone, Quaternion())
            if parent is None:
                turn[bone], head[bone] = q, j[bone] + hips
            else:
                turn[bone], head[bone] = turn[parent] @ q, head[parent] + turn[parent] @ (j[bone] - j[parent])
            self.m[bone] = Matrix.Translation(head[bone]) @ turn[bone].to_matrix().to_4x4() @ Matrix.Translation(-j[bone])
        self.joint = self.m["Hips"] @ Vector((0, 0, j["UpperLegL"].z))      # between the thigh joints

    def matrix(self, weights):
        if not isinstance(weights, dict):
            return self.m[weights]
        total = Matrix.Diagonal((0.0, 0.0, 0.0, 0.0))
        for bone, w in weights.items():
            total = total + self.m[bone] * w
        return total

    def posed(self, v, weights):
        return self.matrix(weights) @ v

    def bind(self, target, weights):
        return self.matrix(weights).inverted() @ target

    def within_seat(self, p):
        limit = self.joint.y + BACKREST[0] + BACKREST[1] * max(0.0, p.z - self.joint.z)
        narrow, low, high = WALL_RAIL
        near = max(0.0, 1.0 - max(0.0, low - p.z, p.z - high) / 0.07)
        half = SEAT_HALF_WIDTH + (narrow - SEAT_HALF_WIDTH) * min(1.0, near * 1.6)
        return Vector((max(-half, min(half, p.x)), min(p.y, limit), p.z))

    def reaching(self, j, side, target):
        """A copy of this pose with one arm re-aimed (two bones) so that the hand lands on `target`."""
        out = copy.copy(self)
        out.m = dict(self.m)
        upper, lower, hand = f"UpperArm{side}", f"LowerArm{side}", f"Hand{side}"
        grip = j[hand].lerp(j[f"HandEnd{side}"], 0.55) + Vector((0, 0, ARM_OUT))
        shoulder = self.m[f"Shoulder{side}"] @ j[upper]
        a, b = (j[lower] - j[upper]).length, (grip - j[lower]).length
        line = target - shoulder
        far = min(line.length, a + b - 0.004)
        line.normalize()
        along = (a * a - b * b + far * far) / (2 * far)
        pole = Vector((0.5 if side == "L" else -0.5, 0.5, -0.7))             # the elbow points out, back and down
        pole = (pole - line * pole.dot(line)).normalized()
        elbow = shoulder + line * along + pole * math.sqrt(max(0.0, a * a - along * along))
        end = shoulder + line * far

        def aim(bone, origin, rest_to, posed_to):
            turn = (rest_to - j[bone]).rotation_difference(posed_to - origin)
            return Matrix.Translation(origin) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-j[bone])

        out.m[upper] = aim(upper, shoulder, j[lower], elbow)
        out.m[lower] = out.m[hand] = aim(lower, elbow, grip, end)
        return out


def poses(j, bones, pose, clips):
    def arguments(clip, key):
        return dict(clips[clip][1][key][1])

    def seated(clip):
        a = arguments(clip, 0)
        a["hips"] = (0, a["hips"][1], SEAT_HIPS - j["Hips"].z)
        return Pose(j, bones, pose, a)

    return {"pose_sit": seated("sit_idle"), "pose_sleep": seated("sleep"), "pose_angry": Pose(j, bones, pose, arguments("angry_idle", 0)),
            "pose_complain": Pose(j, bones, pose, arguments("react_complain", 1)), "pose_cheer": Pose(j, bones, pose, arguments("react_cheer", 1))}


# ------------------------------------------------------------------ level-of-detail settings
LOD = (
    dict(torso=18, skirt=18, arm=10, leg=8, hand=(8, 5), head=(18, 11), shell=(18, 4)),
    dict(torso=12, skirt=10, arm=6, leg=5, hand=(6, 4), head=(12, 8), shell=(10, 3)),
    dict(torso=8, skirt=8, arm=4, leg=4, hand=(5, 3), head=(9, 6), shell=(8, 2)),
)


# ------------------------------------------------------------------ torso, skirt, limbs
# z, half width, front depth, back depth, centre y  (the back bulges high up: the stoop)
TORSO = [(0.655, (0.240, 0.216, 0.204, 0.000)), (0.700, (0.240, 0.224, 0.202, 0.000)), (0.780, (0.244, 0.248, 0.202, -0.004)),
         (0.875, (0.230, 0.236, 0.196, -0.016)), (0.955, (0.214, 0.212, 0.196, -0.034)), (1.035, (0.212, 0.184, 0.200, -0.050)),
         (1.110, (0.198, 0.150, 0.178, -0.068)), (1.172, (0.164, 0.120, 0.142, -0.081)), (1.222, (0.078, 0.072, 0.078, -0.094))]
SKIRT = [(0.320, (0.292, 0.262, 0.256, 0.0)), (0.375, (0.284, 0.256, 0.248, 0.0)), (0.415, (0.278, 0.251, 0.243, 0.0)),
         (0.510, (0.262, 0.238, 0.228, 0.0)), (0.600, (0.242, 0.222, 0.208, 0.0)), (0.665, (0.218, 0.200, 0.186, 0.0))]
# her back is kept shallow: lying down, a deep back would hold every body on the shared clips off the floor
TORSO = [(z, (rx, front, min(back, 0.158), cy)) for z, (rx, front, back, cy) in TORSO]
SKIRT = [(z, (rx, front, min(back, 0.165), cy)) for z, (rx, front, back, cy) in SKIRT]


def torso_weight(z):
    if z <= 0.75:
        return "Hips"
    if z < 0.86:
        return blend("Hips", "Spine", (z - 0.75) / 0.10)
    if z < 0.90:
        return "Spine"
    if z < 1.04:
        return blend("Spine", "Chest", (z - 0.90) / 0.12)
    return "Chest" if z < 1.185 else {"Chest": 0.65, "Neck": 0.35}


def torso_point(z, angle, lift=0.0):
    """Surface of the cardigan; angle 0 = +X, -90 degrees = front."""
    rx, front, back, cy = lerp_table(TORSO, z)
    c, s = math.cos(angle), math.sin(angle)
    ry = back if s > 0 else front
    return Vector(((rx + lift) * c, cy + (ry + lift) * s, z))


def torso_front(x, z, lift=0.0):
    rx, front, _, cy = lerp_table(TORSO, z)
    k = max(0.0, 1.0 - (x / rx) ** 2)
    return Vector((x, cy - front * math.sqrt(k) - lift, z))


def torso_out(p):
    cy = lerp_table(TORSO, p.z)[3]
    return Vector((p.x, p.y - cy, 0.05))


# how much the skirt goes with the thigh, by height: most over the knees, less at the hem so that it hangs down when she sits
DRAPE_FRONT = [(0.320, 0.42), (0.415, 0.62), (0.510, 0.82), (0.600, 0.64), (0.665, 0.0)]
DRAPE_BACK = [(0.320, 0.42), (0.510, 0.46), (0.600, 0.28), (0.665, 0.0)]
# The seated skirt, by the ring's height when standing: centre behind (-) the thigh joints and above them, tilt of the ring from
# lying flat (0) to upright across the lap (90 degrees), half width, depth of the cloth on the front and on the back side
SEATED_SKIRT = [(0.320, (-0.362, -0.004, 45, 0.232, 0.095, 0.064)), (0.375, (-0.312, 0.040, 80, 0.235, 0.092, 0.085)),
                (0.415, (-0.232, 0.042, 90, 0.240, 0.090, 0.088)), (0.510, (-0.142, 0.042, 90, 0.245, 0.095, 0.088)),
                (0.600, (-0.058, 0.040, 45, 0.232, 0.108, 0.110)), (0.665, (0.000, 0.000, 0, 0.212, 0.190, 0.095))]


def skirt_weight(p):
    back = min(1.0, max(0.0, (p.y + 0.10) / 0.20))
    t = lerp_table(DRAPE_FRONT, p.z) * (1.0 - back) + lerp_table(DRAPE_BACK, p.z) * back
    left = min(1.0, max(0.0, 0.5 + p.x / 0.30))      # wide: the hem does not split between the legs
    w = {"Hips": 1.0 - t, "UpperLegL": t * left, "UpperLegR": t * (1.0 - left)}
    return {k: v for k, v in w.items() if v > 0.001} if t > 0.001 else "Hips"


def body_shape(kit, c, j, lod):
    L = LOD[lod]
    # cardigan: one continuous loft, ribbed hem band in the darker shade
    heights = [z for z, _ in TORSO] if lod == 0 else [0.655, 0.70, 0.80, 0.955, 1.11, 1.222] if lod == 1 else [0.655, 0.80, 1.05, 1.222]
    n = L["torso"]
    rings = [[torso_point(z, TAU * i / n - math.pi / 2) for i in range(n)] for z in heights]
    kit.torso = True
    kit.loft("body", rings, lambda band: c["trim"] if band == 0 and lod < 2 else c["collar"] if band == len(heights) - 2 and lod < 2 else c["top"], [torso_weight(z) for z in heights],
             start=Vector((0, 0, 0.668)), end=Vector((0, -0.094, 1.232)))
    kit.torso = False
    # skirt with box pleats that open towards the hem, a plum stripe, a turned-in hem and a petticoat closing the underside
    n = L["skirt"]

    def skirt_ring(z, shrink=1.0, seat=None):
        rx, front, back, _ = lerp_table(SKIRT, z)
        pleat = 0.0 if lod == 2 else min(1.0, max(0.0, (0.60 - z) / 0.25)) * 0.068
        out = []
        for i in range(n):
            a = TAU * i / n - math.pi / 2
            k = shrink * (1.0 + (pleat if i % 2 else -pleat))
            ca, sa = math.cos(a), math.sin(a)
            if seat is None:
                out.append(Vector((rx * k * ca, (back if sa > 0 else front) * k * sa, z)))
                continue
            y, up, tilt, width, deep_front, deep_back = lerp_table(SEATED_SKIRT, 0.320 if shrink < 1.0 else z)
            ahead = Vector((0, -math.cos(math.radians(tilt)), math.sin(math.radians(tilt))))
            h = math.copysign(abs(sa) ** 0.75, -sa) * (deep_front if sa < 0 else deep_back)
            p = seat.joint + Vector((width * k * math.copysign(abs(ca) ** 0.75, ca), y, up)) + ahead * h * k
            out.append(seat.within_seat(p))
        return out

    if lod == 0:
        levels = [(0.335, 0.86), (0.308, 0.965), (0.320,), (0.375,), (0.415,), (0.51,), (0.60,), (0.665,)]
        stripe, shade, under = (3,), (1,), (0,)
    elif lod == 1:
        levels = [(0.335, 0.88), (0.318,), (0.375,), (0.415,), (0.53,), (0.665,)]
        stripe, shade, under = (2,), (), (0,)
    else:
        levels = [(0.32,), (0.50,), (0.665,)]
        stripe, shade, under = (), (), ()
    rings = [skirt_ring(*v) for v in levels]
    seat_alt = {name: (seat, [skirt_ring(*v, seat=seat) for v in levels], seat.joint + Vector((0, -0.29, 0.015)), None)
                for name, (seat, _) in kit.seats.items()}
    kit.loft("body", rings, lambda band: c["trim"] if band in stripe or band in under else c["hem"] if band in shade else c["skirt"],
             [[skirt_weight(p) for p in r] for r in rings], start=Vector((0, 0, 0.405)), start_colour=c["trim"],
             start_weight={"Hips": 0.5, "UpperLegL": 0.25, "UpperLegR": 0.25}, alt=seat_alt)

    arms_and_hands(kit, c, j, lod)
    legs_and_shoes(kit, c, j, lod)


def arms_and_hands(kit, c, j, lod):
    L = LOD[lod]
    kit.arm = True
    for s, k in (("L", 1), ("R", -1)):
        y, z = j[f"UpperArm{s}"].y, j[f"UpperArm{s}"].z
        sh, up, low, hand = f"Shoulder{s}", f"UpperArm{s}", f"LowerArm{s}", f"Hand{s}"
        # x from the centre, radius, weight: puffy shoulder, soft elbow, ribbed cuff
        path = [(0.138, 0.052, {sh: 0.6, up: 0.4}), (0.182, 0.067, {sh: 0.2, up: 0.8}), (0.250, 0.064, up),
                (0.380, 0.058, {up: 0.85, low: 0.15}), (0.413, 0.057, {up: 0.5, low: 0.5}), (0.446, 0.057, {up: 0.15, low: 0.85}),
                (0.564, 0.050, low), (0.574, 0.062, low), (0.620, 0.059, {low: 0.6, hand: 0.4}), (0.632, 0.032, {low: 0.5, hand: 0.5})]
        if lod == 1:
            path = [path[i] for i in (0, 1, 2, 4, 6, 7, 8, 9)]
        if lod == 2:
            path = [path[i] for i in (0, 1, 4, 8)]
        n = L["arm"]
        out = [0.0 if x < 0.2 else ARM_OUT for x, _, _ in path]          # "up" in the T-pose is "outwards" when the arm hangs
        rings = [[Vector((k * x, y + r * math.cos(TAU * i / n), z + o + r * math.sin(TAU * i / n))) for i in range(n)] for (x, r, _), o in zip(path, out)]
        cuff = next((i for i, p in enumerate(path) if p[0] >= 0.56), len(path) - 1)
        kit.loft("body", rings, lambda band, cuff=cuff: c["trim"] if band >= cuff - (lod > 0) else c["top"], [w for _, _, w in path],
                 start=Vector((k * 0.125, y, z)), end=Vector((k * 0.640, y, z + ARM_OUT)))
        # mitten hand with a thumb that points forward
        centre = Vector((k * 0.677, y, z + ARM_OUT - 0.002))
        segs, ringsn = L["hand"]
        kit.ellipsoid("body", centre, (0.062, 0.051, 0.038), segs, ringsn, c["skin"], hand)
        if lod == 0:
            kit.tube("body", [centre + Vector((-k * 0.030, -0.022, -0.004)), centre + Vector((-k * 0.004, -0.058, -0.012)),
                              centre + Vector((k * 0.020, -0.067, -0.014))], [0.022, 0.020, 0.017], 5, c["skin"], hand)
    kit.arm = False


ARM_OUT = 0.014
# y, half width, height
SHOE_RINGS = [(0.082, 0.042, 0.074), (0.058, 0.068, 0.106), (-0.004, 0.076, 0.116), (-0.070, 0.082, 0.098), (-0.128, 0.078, 0.082), (-0.162, 0.050, 0.060)]


def legs_and_shoes(kit, c, j, lod):
    L = LOD[lod]
    for s, k in (("L", 1), ("R", -1)):
        x = j[f"UpperLeg{s}"].x
        up, low, foot = f"UpperLeg{s}", f"LowerLeg{s}", f"Foot{s}"
        path = [(0.565, 0.046, up), (0.450, 0.048, up), (0.374, 0.052, {up: 0.5, low: 0.5}), (0.280, 0.060, low), (0.150, 0.045, low), (0.080, 0.042, {low: 0.5, foot: 0.5})]
        path = [path[i] for i in ((0, 2, 3, 4, 5), (0, 2, 3, 5), (0, 2, 5))[lod]]
        n = L["leg"]
        rings = [[Vector((x + r * math.cos(TAU * i / n), r * math.sin(TAU * i / n), z)) for i in range(n)] for z, r, _ in path]
        import people          # here, not at the top: people.py builds on this module
        hip_z, knee_z, ankle_z = (j[f"{name}{s}"].z for name in ("UpperLeg", "LowerLeg", "Foot"))
        stations = [((hip_z - z) / (hip_z - knee_z) if z >= knee_z else 1.0 + (knee_z - z) / (knee_z - ankle_z), r, None) for z, r, _ in path]
        spec = {"h": ankle_z / 0.055}
        alt = {name: (seat,) + people.seated_leg(seat, j, s, spec, stations, 1.0, n) for name, (seat, _) in kit.seats.items()}
        kit.loft("body", rings, c["stocking"], [w for _, _, w in path], start=Vector((x, 0, 0.58)), end=Vector((x, 0, 0.07)), alt=alt)

        def to_floor(verts):
            out = {}
            for name, (seat, _) in kit.seats.items():
                knee = seat.m[f"LowerLeg{s}"] @ j[f"LowerLeg{s}"]
                move = Vector((knee.x, knee.y - 0.035, people.SEAT_FLOOR + j[foot].z)) - seat.m[foot] @ j[foot]
                out[name] = (seat, [seat.posed(Vector(v), foot) + move for v in verts])
            return out
        # rounded shoe, flat sole on the floor
        half = [(0.0, 0.0), (0.78, 0.0), (1.0, 0.22), (0.92, 0.66), (0.56, 0.93), (0.0, 1.0)]
        if lod == 1:
            half = [(0.0, 0.0), (0.82, 0.0), (1.0, 0.34), (0.70, 0.90), (0.0, 1.0)]
        if lod == 2:
            half = [(0.0, 0.0), (0.90, 0.0), (0.80, 0.82), (0.0, 1.0)]
        shape = half + [(-a, b) for a, b in half[-2:0:-1]]
        stations = SHOE_RINGS if lod == 0 else [SHOE_RINGS[i] for i in (0, 2, 4, 5)] if lod == 1 else [SHOE_RINGS[i] for i in (0, 2, 5)]
        rings = [[Vector((x + a * w, y, b * h)) for a, b in shape] for y, w, h in stations]
        verts = [p for r in rings for p in r]
        n = len(shape)
        faces = [[r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i] for r in range(len(rings) - 1) for i in range(n)]
        faces += [list(range(n))[::-1], [(len(rings) - 1) * n + i for i in range(n)]]
        colours = [c["sole"] if sum(verts[i].z for i in f) / len(f) < 0.016 else c["leather"] for f in faces]
        kit.add("body", verts, faces, colours, foot, alt=to_floor(verts))
        if lod == 0:      # a buckle on the vamp
            a, b, cc = (Vector(q) for q in ((x - 0.026, -0.108, 0.094), (x + 0.026, -0.108, 0.094), (x + 0.026, -0.074, 0.104)))
            buckle = [a, b, cc, Vector((x - 0.026, -0.074, 0.104))]
            kit.add("body", buckle, [(0, 1, 2, 3)], c["brass"], foot, outward=lambda p: Z, alt=to_floor(buckle))


# ------------------------------------------------------------------ clothing detail
def on_torso(kit, c, grid, colour, lift):
    """A sheet lying on the cardigan front: grid = rows of (x, z), weights follow the torso."""
    n = len(grid[0])
    verts = [torso_front(x, z, lift) for row in grid for x, z in row]
    faces = [(r * n + i, r * n + i + 1, (r + 1) * n + i + 1, (r + 1) * n + i) for r in range(len(grid) - 1) for i in range(n - 1)]
    kit.add("body", verts, faces, colour, [torso_weight(v.z) for v in verts], outward=torso_out)


def button(kit, group, x, z, radius, colour, lift, weights=None, sides=8):
    centre = torso_front(x, z, lift + 0.010)
    rim = [torso_front(x + radius * math.cos(TAU * i / sides), z + radius * math.sin(TAU * i / sides), lift) for i in range(sides)]
    verts = [centre] + rim
    faces = [(0, 1 + i, 1 + (i + 1) % sides) for i in range(sides)]
    kit.add(group, verts, faces, colour, weights or torso_weight(z), outward=lambda p: -Y)


def clothes(kit, c, j, lod):
    if lod == 2:      # far away: just the white V of the collar
        kit.torso = True
        points = [torso_front(x, z, 0.018) for x, z in ((-0.150, 1.176), (0.0, 1.196), (0.150, 1.176), (0.0, 1.035))]
        kit.add("body", points, [(0, 3, 1), (1, 3, 2)], c["collar"], [torso_weight(p.z) for p in points], outward=torso_out)
        kit.torso = False
        return
    kit.torso = True
    # round white collar lying on the shoulders, open at the front
    n = 18 if lod == 0 else 10
    gap = math.radians(9)
    inner, middle, outer, weights = [], [], [], []
    for i in range(n + 1):
        a = -math.pi / 2 + gap + (TAU - 2 * gap) * i / n
        front = max(0.0, -math.sin(a))
        round_off = 0.020 if i in (0, n) else 0.0
        low = 1.182 - 0.064 * front ** 2 + round_off
        inner.append(Vector((0.070 * math.cos(a), -0.094 + 0.074 * math.sin(a), 1.240 - 0.012 * front)))
        outer.append(torso_point(low, a, 0.010))
        middle.append(torso_point(low + (1.222 - low) * 0.55, a, 0.024))
    verts = inner + middle + outer
    m = n + 1
    faces = [(r * m + i, r * m + i + 1, (r + 1) * m + i + 1, (r + 1) * m + i) for r in range(2) for i in range(n)]
    kit.add("body", verts, faces, c["collar"], "Chest", outward=lambda p: Vector((p.x, p.y + 0.09, 0.12)))
    if lod == 0:      # piping in the cardigan's darker shade, so the collar reads against the blouse
        edge = [p + Vector((p.x, p.y + 0.09, 0.3)).normalized() * 0.004 for p in outer]
        inset = [e.lerp(q, 0.34) + Vector((0, -0.001, 0.004)) for e, q in zip(edge, middle)]
        kit.add("body", edge + inset, [(i, i + 1, m + i + 1, m + i) for i in range(n)], c["trim"], "Chest", outward=lambda p: Vector((p.x, p.y + 0.09, 0.12)))
    # blouse showing in the V of the cardigan, its two edges and the button placket
    rows = [(1.222, 0.030), (1.172, 0.054), (1.150, 0.062), (1.105, 0.045), (1.022, 0.002)]
    on_torso(kit, c, [[(-w, z), (0.0, z), (w, z)] for z, w in reversed(rows)], c["collar"], 0.005)
    for k in (-1, 1):
        on_torso(kit, c, [[(k * w, z), (k * (w + 0.028), z)] for z, w in reversed(rows[2:])], c["trim"], 0.008)
    on_torso(kit, c, [[(-0.016, z), (0.016, z)] for z in (0.668, 0.78, 0.87, 0.95, 1.022)], c["trim"], 0.007)
    for z in (0.970, 0.872, 0.774):
        button(kit, "body", 0.0, z, 0.023, c["brass"], 0.008, sides=8 if lod == 0 else 5)
    for k in (-1, 1):
        on_torso(kit, c, [[(k * x, z) for x in (0.064, 0.118, 0.172)] for z in (0.706, 0.776)], c["trim"], 0.006)
        if lod == 0:
            kit.tube("body", [torso_front(k * x, 0.784, 0.008) for x in (0.062, 0.118, 0.174)], 0.010, 3, c["top"], "Hips")
    # brooch: brass with a blue stone
    button(kit, "body", 0.108, 1.066, 0.036, c["brass"], 0.012, sides=10 if lod == 0 else 6)
    if lod == 0:
        button(kit, "body", 0.108, 1.066, 0.018, c["gem"], 0.023, sides=8)
    kit.torso = False


def handbag(kit, c, lod):
    """A clasp bag on the right hip, behind the hanging arm, on a strap from the shoulder; seated, it lies on the lap."""
    standing = Vector((-0.318, 0.072, 0.540))
    n = (10, 6, 4)[lod]
    levels = [(-0.078, 0.070, 0.032), (-0.050, 0.092, 0.047), (0.000, 0.090, 0.045), (0.046, 0.074, 0.032), (0.064, 0.070, 0.022)]
    if lod:
        levels = [levels[i] for i in (0, 2, 4)]
    side = -math.pi / 3         # on the hip the front of the bag faces outwards and a little forwards
    laps = {name: seat.joint + BAG_ON_LAP for name, (seat, _) in kit.seats.items()}

    def turned(centre, yaw, x, y, z):
        return centre + Quaternion(Z, yaw) @ Vector((x, y, z))

    def rings(centre, yaw):
        out = []
        for z, w, d in levels:
            ring = []
            for i in range(n):
                a = TAU * i / n + TAU / (2 * n)
                ca, sa = math.cos(a), math.sin(a)
                ring.append(turned(centre, yaw, w * math.copysign(abs(ca) ** 0.6, ca), d * math.copysign(abs(sa) ** 0.6, sa), z))
            out.append(ring)
        return out

    def moved(points):
        """{shape: (pose, the points of a tube as the bag carries them on the lap)}"""
        return {name: (seat, [turned(laps[name], 0.0, *p) for p in points]) for name, (seat, _) in kit.seats.items()}

    kit.loft("prop", rings(standing, side), lambda band: c["bagdark"] if band >= len(levels) - 2 else c["bag"], "Hips",
             start=turned(standing, side, 0, 0, -0.084), end=turned(standing, side, 0, 0, 0.070),
             alt={name: (seat, rings(laps[name], 0.0), turned(laps[name], 0.0, 0, 0, -0.084), turned(laps[name], 0.0, 0, 0, 0.070))
                  for name, (seat, _) in kit.seats.items()})
    if lod < 2:       # clasp frame and knob
        rim = [(-0.062, -0.018, 0.064), (0.062, -0.018, 0.064)]
        kit.tube("prop", [turned(standing, side, *p) for p in rim], 0.015, 5 if lod == 0 else 3, c["brass"], "Hips", alt=moved(rim))
        knob = [(0, -0.022, 0.064), (0, -0.022, 0.092)]
        kit.tube("prop", [turned(standing, side, *p) for p in knob], 0.016, 4 if lod == 0 else 3, c["brass"], "Hips", alt=moved(knob))
    # strap: over the right shoulder, down the front of the cardigan, then round to the bag
    front = [torso_front(x, z, 0.015) for x, z in ((-0.130, 1.160), (-0.140, 1.095), (-0.158, 0.990), (-0.176, 0.880))]
    waist = torso_point(0.775, math.radians(207), 0.018)
    over = [torso_point(1.178, math.radians(186), 0.006), torso_point(1.190, math.radians(150), 0.0)]
    path = [turned(standing, side, 0.0, 0.0, 0.064), waist] + front[::-1] + over
    weights = [("Hips" if p.z < 0.75 else torso_weight(p.z)) for p in path]
    keep = (0, 2, 4, 5, 6, 7) if lod else range(len(path))
    alt = {}
    for name, (seat, _) in kit.seats.items():
        seated = [seat.posed(p, w) for p, w in zip(path, weights)]
        clasp = laps[name] + Vector((0.0, 0.010, 0.064))
        belly = seat.posed(torso_front(-0.176, 0.880, 0.02), torso_weight(0.880))
        seated[0], seated[1], seated[2] = clasp, clasp.lerp(belly, 0.5) + Vector((-0.03, 0.0, 0.035)), belly
        alt[name] = (seat, [seated[i] for i in keep])
    kit.tube("prop", [path[i] for i in keep], 0.0155, (4, 3, 3)[lod], c["leather"], [weights[i] for i in keep], alt=alt)


def walking_stick(kit, c, j, shapes, lod):
    """Held in the left hand (the right one is free for the rail), just under the crook, which curls forwards in front of the
    cuff.  It is designed upright in the idle pose and carried back into the T-pose through that pose's arm rotations.  In the
    poses with a bent or raised arm a corrective shape turns it about the grip."""
    shoulder, elbow = j["UpperArmL"], j["LowerArmL"]
    hand = j["HandL"].lerp(j["HandEndL"], 0.55) + Vector((0, 0, ARM_OUT))
    upper = Quaternion(Y, math.radians(80))                          # pose(): lift 0 = arm hanging
    lower = Quaternion(Z, math.radians(-8))                          # pose(): 8 degrees of elbow
    posed = shoulder + upper @ (elbow - shoulder) + upper @ lower @ (hand - elbow)

    def bind(p):
        return elbow + (upper @ lower).inverted() @ (p - shoulder - upper @ (elbow - shoulder))

    grip = posed + Vector((0.012, -0.078, 0.0))
    tip = Vector((grip.x + 0.086, grip.y - 0.038, 0.030))
    top = grip + Vector((0.0, 0.0, 0.052))
    axis = (grip - tip).normalized()
    length = (grip - tip).length

    def held(name):
        """(pose, design point -> posed point of the shape): the grip in the hand, the foot where the pose wants it."""
        pose = shapes[name]
        centre = pose.posed(bind(posed), "HandL")
        if name in ("pose_sit", "pose_sleep"):       # upright between the knees, clear of the hem
            new_grip = pose.joint + STICK_GRIP
            foot = Vector((new_grip.x - 0.006, new_grip.y - 0.042, 0.040))      # the bus floor lies 1 cm above the anchor, and her breathing dips the hand
        elif name == "pose_cheer":                   # hangs from the raised hand, clear of the head
            new_grip = centre + Vector((0.050, -0.040, 0.0))
            foot = new_grip + Vector((0.34, -0.06, -0.94)).normalized() * 0.56
        else:                                        # stands on the floor in front of her
            new_grip = centre + Vector((0.052, -0.050, 0.012))
            foot = Vector((new_grip.x + 0.050, new_grip.y - 0.030, 0.012))
        new_axis = (new_grip - foot).normalized()
        turn = axis.rotation_difference(new_axis)
        stretch = (new_grip - foot).length / length

        def move(p):
            d = p - grip
            along = d.dot(axis)
            return new_grip + turn @ (d - axis * along) + new_axis * (along * stretch if along < 0 else along)

        return pose, move

    moves = {name: held(name) for name in shapes}

    def stick(points, radius, sides, colour, caps=True):
        kit.tube("prop", [bind(p) for p in points], radius, sides, colour, "HandL", caps=caps,
                 alt={name: (pose, [move(p) for p in points]) for name, (pose, move) in moves.items()})

    shaft = [tip + Vector((0, 0, 0.040)), tip.lerp(grip, 0.55), grip, top]
    if lod == 0:
        curve = [top, top + Vector((0.0, -0.022, 0.040)), top + Vector((0.0, -0.064, 0.044)), top + Vector((0.0, -0.094, 0.018)), top + Vector((0.0, -0.098, -0.022))]
    elif lod == 1:
        curve = [top, top + Vector((0.0, -0.038, 0.042)), top + Vector((0.0, -0.094, -0.006))]
    else:
        curve = [top, top + Vector((0.0, -0.082, 0.014))]
    sides = (6, 4, 3)[lod]
    stick(shaft + curve[1:], 0.019, sides, c["wood"])
    if lod < 2:       # rubber ferrule
        stick([tip + Vector((0, 0, -0.008)), tip + Vector((0, 0, 0.050))], 0.025, sides, c["sole"], caps=False)
    if lod == 0:
        stick([grip.lerp(tip, 0.13), grip.lerp(tip, 0.18)], 0.027, 6, c["brass"])


# ------------------------------------------------------------------ head and face
class Head:
    """An egg with full cheeks; face parts are placed by (u = sideways, v = height from the centre, lift above the skin)."""

    def __init__(self, j):
        self.rz = 0.5 * (j["HeadTop"].z - j["Head"].z)
        self.c = Vector((0, j["Head"].y, j["Head"].z + self.rz))
        self.rx, self.ry = 0.155, 0.146

    def full(self, t):
        return 1.0 + 0.095 * math.exp(-((t + 0.38) / 0.34) ** 2)

    def at(self, theta, phi, scale=1.0):
        """theta from the crown, phi around from the front (-Y) towards +X."""
        t = math.cos(theta)
        d = Vector((math.sin(theta) * math.sin(phi) * self.rx * self.full(t), -math.sin(theta) * math.cos(phi) * self.ry, t * self.rz))
        return self.c + d * scale

    def on(self, u, v, lift=0.0):
        t = max(-0.999, min(0.999, v / self.rz))
        rx = self.rx * self.full(t)
        k = max(0.02, 1.0 - (u / rx) ** 2 - t ** 2)
        p = Vector((u, -self.ry * math.sqrt(k), v))
        normal = Vector((p.x / rx ** 2, p.y / self.ry ** 2, p.z / self.rz ** 2)).normalized()
        return self.c + p + normal * lift


def head_shape(kit, c, head, lod):
    segs, ringsn = LOD[lod]["head"]
    loops = [[head.at(math.pi * r / ringsn, TAU * i / segs) for i in range(segs)] for r in range(1, ringsn)]
    kit.loft("body", loops, c["skin"], "Head", start=head.at(0, 0), end=head.at(math.pi, 0))
    n = (10, 6, 4)[lod]
    neck = [[Vector((r * math.cos(TAU * i / n), -0.094 + r * math.sin(TAU * i / n), z)) for i in range(n)] for z, r in ((1.19, 0.068), (1.232, 0.066), (1.264, 0.066))]
    kit.loft("body", neck, c["skin"], [{"Chest": 0.3, "Neck": 0.7}, "Neck", {"Neck": 0.4, "Head": 0.6}])
    for k in (-1, 1):       # ears, with a pearl
        kit.ellipsoid("body", head.c + Vector((k * 0.156, 0.012, -0.012)), (0.022, 0.032, 0.042), (7, 6, 4)[lod], (4, 4, 3)[lod], c["skin"], "Head",
                      rot=Quaternion(Z, math.radians(-k * 14)))
        if lod == 0:
            kit.ellipsoid("body", head.c + Vector((k * 0.167, 0.000, -0.058)), (0.0165, 0.0165, 0.0165), 6, 4, c["white"], "Head")
    kit.ellipsoid("body", head.on(0, -0.030, 0.008), (0.027, 0.028, 0.024), (8, 6, 4)[lod], (5, 4, 3)[lod], c["skin"], "Head")


def glasses(kit, c, head, lod):
    """An object of their own, so that the game can stop them casting streaks across her cheeks."""
    if lod == 2:      # far away: one dark bar of two quads across the top of the eyes, part of the body
        v = EYE_V + 0.028
        verts = [head.on(u, v + h, 0.022) for h in (-0.008, 0.010) for u in (-0.106, 0.0, 0.106)]
        kit.add("body", verts, [(0, 1, 4, 3), (1, 2, 5, 4)], c["dark"], "Head", outward=lambda p: p - head.c)
        return
    segs, sides = ((11, 4), (8, 3))[lod]
    rims = {}
    for k in (-1, 1):
        base = head.on(k * 0.056, 0.012)
        normal = (head.on(k * 0.056, 0.012, 0.01) - base).normalized()
        facing = (normal * 0.45 - Y * 0.55).normalized()
        centre = base + facing * 0.030
        side = facing.cross(Z).normalized()
        if side.x < 0:
            side = -side
        upward = side.cross(facing).normalized()
        if upward.z < 0:
            upward = -upward
        kit.torus("glasses", centre, side, upward, 0.047, 0.047, 0.0062, segs, sides, c["dark"], "Head")
        rims[k] = (centre, side)
    inner = [rims[k][0] - rims[k][1] * k * 0.045 + Vector((0, 0, 0.008)) for k in (-1, 1)]
    kit.tube("glasses", [inner[0], (inner[0] + inner[1]) / 2 + Vector((0, -0.010, 0.008)), inner[1]], 0.0062, sides, c["dark"], "Head")
    for k in (-1, 1):
        outer = rims[k][0] + rims[k][1] * k * 0.046 + Vector((0, 0, 0.006))
        kit.tube("glasses", [outer, head.c + Vector((k * 0.160, -0.050, 0.020)), head.c + Vector((k * 0.167, 0.028, 0.012))], 0.0062, sides, c["dark"], "Head")


def fan(kit, group, head, points, colour, lift, dome):
    """A filled face shape: points (u, v) around a centre, raised in the middle so it catches light."""
    cu = sum(p[0] for p in points) / len(points)
    cv = sum(p[1] for p in points) / len(points)
    verts = [head.on(cu, cv, dome)] + [head.on(u, v, lift) for u, v in points]
    faces = [(0, 1 + i, 1 + (i + 1) % len(points)) for i in range(len(points))]
    kit.add(group, verts, faces, colour, "Head", outward=lambda p: p - head.c)


def oval(cu, cv, ru, rv, n=12):
    return [(cu + ru * math.cos(TAU * i / n), cv + rv * math.sin(TAU * i / n)) for i in range(n)]


def stroke(kit, group, head, path, width, colour, lift, ridge=0.005):
    """A rounded line on the face through (u, v) points, thinner at its ends."""
    verts = []
    for i, (u, v) in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        length = math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
        nu, nv = -(b[1] - a[1]) / length, (b[0] - a[0]) / length
        w = width * (0.55 if i in (0, len(path) - 1) else 1.0) / 2
        verts += [head.on(u - nu * w, v - nv * w, lift), head.on(u, v, lift + ridge), head.on(u + nu * w, v + nv * w, lift)]
    faces = [(3 * i + r, 3 * i + r + 1, 3 * i + r + 4, 3 * i + r + 3) for i in range(len(path) - 1) for r in (0, 1)]
    kit.add(group, verts, faces, colour, "Head", outward=lambda p: p - head.c)


def curve(u0, u1, f, n=6):
    return [(u0 + (u1 - u0) * i / n, f((i / n) * 2 - 1)) for i in range(n + 1)]


EYE_U, EYE_V, EYE_RU, EYE_RV = 0.056, 0.012, 0.031, 0.035


def open_eye(kit, c, group, head, k, ru=EYE_RU, rv=EYE_RV, pupil=(0.017, 0.020), look=(-0.004, -0.004)):
    u = k * EYE_U
    fan(kit, group, head, oval(u, EYE_V, ru, rv, 14), c["white"], 0.004, 0.010)
    pu, pv = u + k * look[0], EYE_V + look[1]
    fan(kit, group, head, oval(pu, pv, pupil[0], pupil[1], 10), c["pupil"], 0.0115, 0.0140)
    fan(kit, group, head, oval(pu + 0.005, pv + 0.007, 0.0050, 0.0055, 6), c["white"], 0.0150, 0.0158)
    return u


def lid(kit, c, group, head, k, inner, outer, ru=EYE_RU, rv=EYE_RV):
    """Upper lid down to a straight lash line; inner/outer are the line's height as a fraction of the eye (1 = fully open)."""
    u = k * EYE_U
    ru, rv = ru * 1.07, rv * 1.07
    left, right = (inner, outer) if k > 0 else (outer, inner)
    a0 = math.asin(max(-0.95, min(0.95, right)))
    a1 = math.pi - math.asin(max(-0.95, min(0.95, left)))
    arc = [(u + ru * math.cos(a0 + (a1 - a0) * i / 8), EYE_V + rv * math.sin(a0 + (a1 - a0) * i / 8)) for i in range(9)]
    fan(kit, group, head, arc, c["lid"], 0.0165, 0.0175)
    stroke(kit, group, head, [arc[-1], ((arc[0][0] + arc[-1][0]) / 2, (arc[0][1] + arc[-1][1]) / 2), arc[0]], 0.0085, c["pupil"], 0.0180, 0.002)


def brows(kit, c, group, head, inner, middle, outer, width=0.017):
    for k in (-1, 1):
        stroke(kit, group, head, [(k * 0.022, inner), (k * 0.042, (inner + middle) / 2 + 0.002), (k * 0.060, middle), (k * 0.078, (middle + outer) / 2), (k * 0.096, outer)],
               width, c["brow"], 0.006, 0.007)


def cheeks(kit, c, group, head, v, ru, rv):
    for k in (-1, 1):
        fan(kit, group, head, oval(k * 0.094, v, ru, rv, 10), c["cheek"], 0.0035, 0.0065)


def faces(kit, c, head, lashes=False, brow=1.0, eye=1.0):
    """The five expressions.  Made to read at bus distance: large eyes, heavy brows, big mouths."""
    ru, rv = EYE_RU * 1.08 * eye, EYE_RV * 1.10 * eye
    bw = 0.0215 * brow

    def lash(group, k, v=0.0):
        if lashes:
            u = k * EYE_U
            stroke(kit, group, head, [(u + k * ru * 0.80, EYE_V + rv * 0.50 + v), (u + k * (ru + 0.012), EYE_V + rv * 0.72 + v),
                                      (u + k * (ru + 0.022), EYE_V + rv * 1.04 + v)], 0.009, c["pupil"], 0.016, 0.002)

    # calm: relaxed lids, soft arched brows, an easy smile
    for k in (-1, 1):
        open_eye(kit, c, "face_calm", head, k, ru, rv, pupil=(0.020 * eye, 0.024 * eye))
        lid(kit, c, "face_calm", head, k, 0.62, 0.62, ru, rv)
        lash("face_calm", k)
    brows(kit, c, "face_calm", head, 0.072, 0.087, 0.072, bw)
    stroke(kit, "face_calm", head, curve(-0.047, 0.047, lambda s: -0.081 + 0.022 * s * s, 8), 0.016, c["lip"], 0.006)
    cheeks(kit, c, "face_calm", head, -0.042, 0.022, 0.015)

    # angry: brows in a steep V, lids cutting down to the nose, bared teeth in a roaring frown
    for k in (-1, 1):
        open_eye(kit, c, "face_angry", head, k, ru, rv, pupil=(0.015 * eye, 0.017 * eye), look=(-0.008, -0.010))
        lid(kit, c, "face_angry", head, k, -0.05, 0.78, ru, rv)
    brows(kit, c, "face_angry", head, 0.036, 0.070, 0.100, bw * 1.45)
    top = [(u, -0.060 - 0.026 * (u / 0.058) ** 2) for u in (-0.058, -0.040, -0.020, 0.0, 0.020, 0.040, 0.058)]
    bottom = [(0.044, -0.104), (0.0, -0.108), (-0.044, -0.104)]
    fan(kit, "face_angry", head, top + bottom, c["mouth"], 0.005, 0.008)
    fan(kit, "face_angry", head, [(-0.038, -0.071), (0.0, -0.064), (0.038, -0.071), (0.034, -0.078), (0.0, -0.075), (-0.034, -0.078)], c["white"], 0.010, 0.012)
    stroke(kit, "face_angry", head, top + bottom + [top[0]], 0.010, c["lip"], 0.009, 0.003)

    # asleep: closed lids with a downward curve, low brows, a snoring mouth and a bubble
    for k in (-1, 1):
        u = k * EYE_U
        stroke(kit, "face_asleep", head, curve(u - ru * 1.05, u + ru * 1.05, lambda s: EYE_V - 0.022 + 0.022 * s * s, 6), 0.015, c["pupil"], 0.007, 0.004)
        lash("face_asleep", k, -0.050)
    brows(kit, c, "face_asleep", head, 0.060, 0.070, 0.056, bw * 0.9)
    fan(kit, "face_asleep", head, oval(0.006, -0.080, 0.022, 0.026, 12), c["mouth"], 0.005, 0.007)
    stroke(kit, "face_asleep", head, oval(0.006, -0.080, 0.025, 0.029, 12) + [(0.031, -0.080)], 0.009, c["lip"], 0.006, 0.003)
    cheeks(kit, c, "face_asleep", head, -0.042, 0.024, 0.016)
    bubble = head.on(0.040, -0.050, 0.050)
    kit.ellipsoid("face_asleep", bubble, (0.034, 0.030, 0.034), 8, 5, c["sweat"], "Head")
    kit.ellipsoid("face_asleep", bubble + Vector((-0.012, -0.029, 0.012)), (0.008, 0.004, 0.008), 5, 3, c["white"], "Head")

    # delighted: happy arcs for eyes, high brows, a huge grin with teeth and tongue
    for k in (-1, 1):
        u = k * EYE_U
        stroke(kit, "face_delighted", head, curve(u - ru * 1.05, u + ru * 1.05, lambda s: EYE_V + 0.020 - 0.040 * s * s, 8), 0.019, c["pupil"], 0.008, 0.005)
        lash("face_delighted", k, -0.030)
    brows(kit, c, "face_delighted", head, 0.080, 0.100, 0.084, bw)
    upper = curve(-0.068, 0.068, lambda s: -0.066 + 0.012 * s * s, 6)
    lower = [(0.068 * math.cos(a), -0.056 - 0.064 * math.sin(a)) for a in [math.pi * i / 8 for i in range(1, 8)]]
    fan(kit, "face_delighted", head, upper + lower, c["mouth"], 0.005, 0.008)
    fan(kit, "face_delighted", head, curve(-0.055, 0.055, lambda s: -0.068 + 0.009 * s * s, 4) + [(0.040, -0.083), (0.0, -0.086), (-0.040, -0.083)], c["white"], 0.010, 0.011)
    fan(kit, "face_delighted", head, oval(0.0, -0.105, 0.028, 0.012, 8), c["tongue"], 0.010, 0.011)
    stroke(kit, "face_delighted", head, [upper[-1]] + lower + [upper[0]], 0.011, c["lip"], 0.008, 0.003)
    cheeks(kit, c, "face_delighted", head, -0.034, 0.030, 0.022)

    # scared: huge eyes with pin pupils and no lids, brows up in the middle, a tall open mouth, drops of sweat
    for k in (-1, 1):
        open_eye(kit, c, "face_scared", head, k, ru * 1.18, rv * 1.24, pupil=(0.0095, 0.0105), look=(-0.002, 0.0))
        lash("face_scared", k, 0.012)
    brows(kit, c, "face_scared", head, 0.106, 0.092, 0.066, bw)
    fan(kit, "face_scared", head, oval(0.0, -0.090, 0.034, 0.042, 14), c["mouth"], 0.005, 0.009)
    fan(kit, "face_scared", head, oval(0.0, -0.116, 0.020, 0.011, 8), c["tongue"], 0.010, 0.011)
    stroke(kit, "face_scared", head, oval(0.0, -0.090, 0.037, 0.045, 14) + [(0.037, -0.090)], 0.010, c["lip"], 0.008, 0.003)
    # drops of sweat flying off the temples, clear of hair and glasses
    for k, high, size in ((1, 0.55, 1.0), (-1, 0.30, 0.75)):
        centre = head.c + Vector((k * head.rx * 1.42, -head.ry * 0.45, head.rz * high))
        tilt = Quaternion(Y, math.radians(k * 28))
        loops = [[centre + tilt @ Vector((r * math.cos(TAU * i / 6), r * math.sin(TAU * i / 6), z)) * size for i in range(6)]
                 for z, r in ((-0.022, 0.015), (-0.007, 0.022), (0.013, 0.012))]
        kit.loft("face_scared", loops, c["sweat"], "Head", start=centre + tilt @ Vector((0, 0, -0.032)) * size, end=centre + tilt @ Vector((0, 0, 0.048)) * size)


# ------------------------------------------------------------------ the two dressing variants
# cosine of the angle from the crown: highest in the middle, where the hair is parted and swept to both sides
HAIRLINE = [(0, 0.80), (18, 0.68), (36, 0.56), (54, 0.45), (68, 0.30), (90, 0.19), (106, -0.10), (132, -0.46), (180, -0.58)]


def hair_shell(kit, c, group, head, lod, top=0.0, scale=1.13, curl=0.026):
    """Hair lying on the head down to the hairline, with a soft wave and a tucked edge so it has thickness."""
    segs, rows = LOD[lod]["shell"]
    rings = []
    for r in range(1, rows + 2):
        ring = []
        for i in range(segs):
            phi = TAU * i / segs - math.pi
            low = math.acos(lerp_table(HAIRLINE, abs(math.degrees(phi))))
            if r <= rows:
                theta = top + (low - top) * r / rows
                wave = scale * (1.0 + curl * math.cos(phi * 7 + r * 1.9) * math.sin(theta)) - (0.025 if r == rows else 0.0)
                wave += 0.040 * math.exp(-((abs(math.degrees(phi)) - 82) / 26) ** 2) * math.sin(theta)      # fuller over the ears
                if abs(phi) < 0.02 and r < rows:
                    wave -= 0.050                                                                          # the parting
            else:
                theta, wave = low + 0.04, 0.99
            ring.append(head.at(theta, phi, wave))
        rings.append(ring)
    verts = [p for r in rings for p in r]
    faces = [(r * segs + i, r * segs + (i + 1) % segs, (r + 1) * segs + (i + 1) % segs, (r + 1) * segs + i) for r in range(len(rings) - 1) for i in range(segs)]
    colours = [c["hair"]] * len(faces)
    if top == 0.0:
        verts.append(head.at(0, 0, scale))
        crown = len(verts) - 1
        faces += [(crown, i, (i + 1) % segs) for i in range(segs)]
        colours += [c["hair"]] * segs
    kit.add(group, verts, faces, colours, "Head", outward=lambda p: p - head.c)


def bun_hair(kit, c, head, lod):
    group = "hair_a"
    hair_shell(kit, c, group, head, lod)
    centre = head.c + Vector((0, head.ry * 0.86, head.rz * 0.82))
    tilt = Quaternion(X, math.radians(-50))
    kit.ellipsoid(group, centre, (0.100, 0.096, 0.082), (10, 8, 6)[lod], (6, 5, 3)[lod], c["hair"], "Head", rot=tilt,
                  lumps=None if lod == 2 else lambda theta, phi: 1.0 + 0.055 * math.cos(3 * phi + 5 * theta) * math.sin(theta))
    if lod < 2:
        for k in (-1, 1):       # a swept lock on each side of the parting, rolling down to the ear
            steps = ((9, 0.83, 0.006), (28, 0.67, 0.019), (54, 0.47, 0.021), (82, 0.22, 0.008))
            path = [head.at(math.acos(h) - 0.09, math.radians(k * phi), 1.140) for phi, h, _ in steps]
            kit.tube(group, path, [r for _, _, r in steps], 5 if lod == 0 else 3, c["hair"], "Head")
            if lod == 0:        # a darker strand along the lock: it reads as hair, not as a folded scarf
                strand = [head.at(math.acos(h) - 0.09, math.radians(k * phi), 1.140 + r / 0.150) for phi, h, r in steps]
                kit.tube(group, strand, [0.002, 0.0042, 0.0042, 0.002], 3, c["hairshade"], "Head")
        if lod == 0:          # locks swept from the crown down to the nape, every other one a shade darker
            for n, phi in enumerate((-152, -124, -100, 100, 124, 152, 180)):
                sweep = [(30, phi * 1.04, 1.135), (62, phi, 1.165), (92, phi * 0.98, 1.150), (116 if abs(phi) > 110 else 100, phi * 0.93, 1.075)]
                lock(kit, group, head, [head.at(math.radians(t), math.radians(p), k) for t, p, k in sweep], 0.024, 0.009,
                     c["hairshade"] if n % 2 else c["hair"], 3)
            for k in (-1, 1):  # a loose curl in front of each ear
                curl = [(52, k * 62, 1.13), (76, k * 70, 1.17), (100, k * 66, 1.16), (112, k * 56, 1.12)]
                lock(kit, group, head, [head.at(math.radians(t), math.radians(p), sc) for t, p, sc in curl], 0.015, 0.008, c["hair"], 3)
        parting = [head.at(math.acos(h), 0.0, scale) for h, scale in ((0.79, 1.115), (0.93, 1.125), (0.995, 1.125))]
        kit.tube(group, parting, [0.004, 0.0065, 0.004], 3, c["hairshade"], "Head")
        # a bow sunk into the top of the bun
        facing = Vector((0.0, -0.30, 0.954)).normalized()
        knot = centre + facing * 0.082
        along = Vector((1, 0, 0))
        across = facing.cross(along).normalized()
        sides = (6, 4)[lod]
        for way in (-1, 1):          # two loops that widen away from the knot
            loops = [[knot + along * way * d + across * h * math.cos(TAU * i / sides) + facing * t * math.sin(TAU * i / sides) for i in range(sides)]
                     for d, h, t in ((0.010, 0.010, 0.010), (0.050, 0.032, 0.017), (0.068, 0.025, 0.012))]
            kit.loft(group, loops, c["top"], "Head", start=knot, end=knot + along * way * 0.064)
        kit.ellipsoid(group, knot + facing * 0.008, (0.019, 0.019, 0.019), 6, 3, c["trim"], "Head")


# radius, height above the hat's seat
HAT = [(0.136, 0.006), (0.210, -0.006), (0.211, 0.012), (0.156, 0.022), (0.150, 0.054), (0.136, 0.082), (0.098, 0.103), (0.050, 0.111)]


def hat_hair(kit, c, head, lod):
    group = "hair_b"
    hair_shell(kit, c, group, head, lod, top=math.radians(40), scale=1.095)
    if lod == 0:          # curls under the brim
        n = 0
        for phi in (-160, -132, -106, -82, -62, 62, 82, 106, 132, 160):
            curl = [(60, phi, 1.11), (84, phi + 6, 1.17), (104 if abs(phi) > 100 else 96, phi - 2, 1.15), (112 if abs(phi) > 100 else 98, phi - 10, 1.07)]
            n += 1
            lock(kit, group, head, [head.at(math.radians(t), math.radians(p), k) for t, p, k in curl], 0.020, 0.010, c["hairshade"] if n % 3 == 0 else c["hair"], 3)
    seat = head.c + Vector((0, 0.012, 0.094))
    tilt = Quaternion(X, math.radians(-8))
    segs = (18, 10, 8)[lod]
    profile = HAT if lod == 0 else [HAT[i] for i in (0, 1, 2, 3, 4, 6)] if lod == 1 else [HAT[i] for i in (1, 3, 5)]

    def place(r, z, a):
        return seat + tilt @ Vector((r * math.cos(a), r * math.sin(a) * 0.98, z))

    rings = [[place(r, z, TAU * i / segs) for i in range(segs)] for r, z in profile]

    def band_colour(k):
        r, z = profile[k]
        return c["collar"] if abs(r - 0.156) < 1e-6 and lod < 2 else c["hat"]      # far away the band would swallow the crown

    kit.loft(group, rings, band_colour, "Head", start=seat + tilt @ Vector((0, 0, 0.012)) if lod < 2 else seat,
             end=seat + tilt @ Vector((0, 0, profile[-1][1] + 0.004)))
    kit.ellipsoid(group, head.c + Vector((0, head.ry * 1.02, -head.rz * 0.30)), (0.084, 0.068, 0.064), (9, 7, 5)[lod], (5, 4, 3)[lod], c["hair"], "Head",
                  lumps=None if lod == 2 else lambda theta, phi: 1.0 + 0.07 * math.cos(3 * phi + 5 * theta) * math.sin(theta))
    # a felt flower on the left side of the band
    a = math.radians(-58)
    heart = place(0.161, 0.040, a)
    out = (heart - place(0.0, 0.040, a)).normalized()
    side = out.cross(Z).normalized()
    upward = side.cross(out).normalized()
    if lod < 2:
        petals = 6 if lod == 0 else 4
        for p in range(petals):
            angle = TAU * p / petals
            centre = heart + (side * math.cos(angle) + upward * math.sin(angle)) * 0.030
            rim = [centre + (side * math.cos(TAU * i / 6) + upward * math.sin(TAU * i / 6)) * 0.022 for i in range(6)]
            kit.add(group, [centre + out * 0.014] + rim, [(0, 1 + i, 1 + (i + 1) % 6) for i in range(6)], c["cheek"], "Head", outward=lambda q: out)
    kit.ellipsoid(group, heart + out * 0.010, (0.018, 0.018, 0.018), (6, 5, 4)[lod], (3, 3, 2)[lod], c["collar"], "Head")


# ------------------------------------------------------------------ entry
def build(body, joints, c, lod, bones, pose, clips):
    shapes = poses(joints, bones, pose, clips)
    seats = {name: (shapes[name], shapes[name].reaching(joints, "L", shapes[name].joint + HAND_ON_STICK)
                                  .reaching(joints, "R", shapes[name].joint + HAND_ON_BAG)) for name in ("pose_sit", "pose_sleep")}
    kit = Kit(body, seats)
    head = Head(joints)
    body_shape(kit, c, joints, lod)
    head_shape(kit, c, head, lod)
    clothes(kit, c, joints, lod)
    glasses(kit, c, head, lod)
    if lod == 0:
        faces(kit, c, head)
    if lod == 2:      # the far level has no face groups: two dots keep her from going blank
        for k in (-1, 1):
            fan(kit, "body", head, oval(k * EYE_U, EYE_V, 0.020, 0.024, 6), c["pupil"], 0.012, 0.016)
    bun_hair(kit, c, head, lod)
    hat_hair(kit, c, head, lod)
    handbag(kit, c, lod)
    walking_stick(kit, c, joints, shapes, lod)
    body.shapes = kit.shapes
