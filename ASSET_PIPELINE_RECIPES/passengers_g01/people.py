"""Parametric toy figure shared by the passengers and the crew, built on gertrude.py's lofts, faces and corrective shapes.

build(body, joints, spec, cells, lod, bones, pose, clips) writes the groups body, face_*, hair_a, hair_b, prop and glasses.
Every surface is a continuous loft with blended weights.  "pose_sit" and "pose_sleep" redraw the legs as one rounded bent
limb with the feet on the floor, put the hands and the bags on the lap and keep the figure inside a bus seat.
Z up, facing -Y, metres.  u = height / 1.75 scales the clothes; no external models, textures or fonts.
"""
import math

from mathutils import Quaternion, Vector

import gertrude as g
from gertrude import TAU, X, Y, Z, blend, fan, lerp_table, lock, oval, stroke

# per level of detail: segments of the lofts
SEG = (dict(torso=16, arm=10, leg=10, hand=(8, 5), head=(22, 12), ear=(7, 4), disc=10, tube=6),
       dict(torso=10, arm=6, leg=5, hand=(6, 4), head=(11, 7), ear=(5, 3), disc=6, tube=4),
       dict(torso=8, arm=4, leg=4, hand=(5, 3), head=(8, 5), ear=(4, 3), disc=5, tube=3))
# heights of the torso rings as fractions of the body height, and the rings each level keeps
TORSO_Z = (0.408, 0.430, 0.465, 0.520, 0.588, 0.655, 0.712, 0.744, 0.766)
TORSO_KEEP = (tuple(range(9)), (0, 2, 3, 5, 6, 8), (0, 2, 6, 8))
SEAT_FLOOR = 0.012          # the bus floor lies about 1 cm above a seat anchor
ARM_FAT, LEG_FAT = 1.10, 1.14   # toy limbs: chunkier than the spec's base radii
CUSHION = 0.452             # top of the seat cushion above the anchor: clothes are pressed flat onto it
BASE_HAIRLINES = {
    "short": [(0, 0.79), (22, 0.76), (38, 0.62), (55, 0.45), (68, 0.14), (78, -0.04), (86, 0.20), (100, 0.04), (118, -0.24), (140, -0.48), (180, -0.56)],
    "buzz": [(0, 0.74), (30, 0.66), (55, 0.45), (75, 0.22), (90, 0.20), (108, -0.08), (140, -0.34), (180, -0.40)],
    "long": [(0, 0.78), (28, 0.66), (48, 0.40), (66, -0.20), (90, -0.62), (130, -0.72), (180, -0.72)],
    "swept": [(0, 0.82), (30, 0.72), (55, 0.52), (75, 0.30), (90, 0.22), (108, -0.10), (140, -0.42), (180, -0.50)],
}


class SeatPose(g.Pose):
    """As gertrude.Pose, and cloth cannot sink into the seat cushion."""

    def within_seat(self, p):
        q = g.Pose.within_seat(self, p)
        q.z = max(CUSHION, q.z)
        return q


# ------------------------------------------------------------------ torso
class Torso:
    def __init__(self, spec, j, lod):
        h, u = spec["h"], spec["h"] / 1.75
        hip, waist, chest, shoulder = (v * u for v in spec["torso"])
        fh, belly, cf, back = (v * u for v in spec["depth"])
        leg = spec["leg"] * u * LEG_FAT
        rows = [(hip * 0.66, min(fh * 0.60, leg * 0.70), min(back * 0.66, leg * 0.74)), (hip * 0.96, min(fh * 0.93, leg * 1.04), min(back * 0.96, leg * 1.06)), (hip, fh, back), (waist, belly, back * 0.92),
                ((waist + chest) / 2 * 1.01, (belly + cf) / 2, back * 0.96), (chest, cf, back), (shoulder * 1.0, cf * 0.84, back * 0.92),
                (shoulder * 0.93, cf * 0.66, back * 0.74), (0.074 * u, 0.068 * u, 0.068 * u)]
        stoop = spec["stoop"]
        centre = [(0.45 * h, 0.0), (j["Chest"].z, -stoop * 0.4), (j["Neck"].z, -stoop)]
        self.keep = TORSO_KEEP[lod]
        self.z = [TORSO_Z[i] * h for i in self.keep]
        self.table = [(TORSO_Z[i] * h, (*rows[i], lerp_table(centre, TORSO_Z[i] * h))) for i in self.keep]
        self.e = spec.get("square", 0.9)
        self.j, self.u = j, u

    def weight(self, z):
        j, u = self.j, self.u
        spine, chest, neck = j["Spine"].z, j["Chest"].z, j["Neck"].z
        if z <= spine - 0.03 * u:
            return "Hips"
        if z < spine + 0.05 * u:
            return blend("Hips", "Spine", (z - spine + 0.03 * u) / (0.08 * u))
        if z < chest - 0.05 * u:
            return "Spine"
        if z < chest + 0.05 * u:
            return blend("Spine", "Chest", (z - chest + 0.05 * u) / (0.10 * u))
        return "Chest" if z < neck - 0.025 * u else {"Chest": 0.65, "Neck": 0.35}

    def point(self, z, angle, lift=0.0):
        """angle 0 = +X, -90 degrees = front, +90 = back."""
        rx, front, back, cy = lerp_table(self.table, z)
        c, s = math.cos(angle), math.sin(angle)
        d = back if s > 0 else front
        return Vector(((rx + lift) * math.copysign(abs(c) ** self.e, c), cy + (d + lift) * math.copysign(abs(s) ** self.e, s), z))

    def on(self, x, z, lift=0.0, side=-1):
        """The surface at (x, z); side -1 = front, +1 = back."""
        rx, front, back, cy = lerp_table(self.table, z)
        k = max(0.0, 1.0 - min(1.0, abs(x) / (rx + 1e-9)) ** (2 / self.e)) ** (self.e / 2)
        d = back if side > 0 else front
        return Vector((max(-rx, min(rx, x)), cy + side * (d * k + lift), z))

    def outward(self, p):
        cy = lerp_table(self.table, p.z)[3]
        return Vector((p.x, p.y - cy, 0.04))


def sheet(kit, T, group, rows, colour):
    """rows: lists of points (all the same length) lying on the torso."""
    n = len(rows[0])
    verts = [p for r in rows for p in r]
    faces = [(r * n + i, r * n + i + 1, (r + 1) * n + i + 1, (r + 1) * n + i) for r in range(len(rows) - 1) for i in range(n - 1)]
    kit.add(group, verts, faces, colour, [T.weight(v.z) for v in verts], outward=T.outward)


def ribbon(kit, T, path, width, colour, lift=0.009, side=-1, group="body", step=0.05):
    """A flat band on the front or back through (x, z) points; width may be a list, one per point."""
    widths = width if isinstance(width, (list, tuple)) else [width] * len(path)
    points = []
    for i in range(len(path) - 1):
        (x0, z0), (x1, z1) = path[i], path[i + 1]
        count = max(1, int(math.ceil(math.hypot(x1 - x0, z1 - z0) / step)))
        for k in range(count):
            t = k / count
            points.append((x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, widths[i] + (widths[i + 1] - widths[i]) * t))
    points.append((path[-1][0], path[-1][1], widths[-1]))
    rows = []
    for i, (x, z, w) in enumerate(points):
        a, b = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        length = math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
        nx, nz = -(b[1] - a[1]) / length * w / 2, (b[0] - a[0]) / length * w / 2
        rows.append([T.on(x + nx * k, z + nz * k, lift, side) for k in (-1, 0, 1)])
    sheet(kit, T, group, rows, colour)


def band(kit, T, z0, z1, colour, lift, segs, group="body", arc=(0.0, TAU)):
    """A ring of cloth round the torso (belts, hems)."""
    angles = [arc[0] + (arc[1] - arc[0]) * i / segs for i in range(segs + 1)]
    sheet(kit, T, group, [[T.point(z, a - math.pi / 2, lift) for a in angles] for z in (z0, z1)], colour)


def disc(kit, T, x, z, radius, colour, lift, segs, side=-1, group="body", dome=0.008):
    centre = T.on(x, z, lift + dome, side)
    rim = [T.on(x + radius * math.cos(TAU * i / segs), z + radius * math.sin(TAU * i / segs), lift, side) for i in range(segs)]
    verts = [centre] + rim
    kit.add(group, verts, [(0, 1 + i, 1 + (i + 1) % segs) for i in range(segs)], colour, T.weight(z), outward=T.outward)


def patch(kit, T, x0, x1, z0, z1, colour, lift=0.009, side=-1, group="body"):
    sheet(kit, T, group, [[T.on(x0 + (x1 - x0) * i / 2, z, lift, side) for i in range(3)] for z in (z0, z1)], colour)


def torso_loft(kit, T, spec, c, lod):
    n = SEG[lod]["torso"]
    rings = [[T.point(z, TAU * i / n - math.pi / 2) for i in range(n)] for z in T.z]
    h = spec["h"]
    hem = spec.get("hem", 0.47) * h
    top_cy = lerp_table(T.table, T.z[-1])[3]

    def colour(band_index):
        middle = (T.z[band_index] + T.z[band_index + 1]) / 2
        return c["legs"] if middle < hem else c["top"]

    kit.loft("body", rings, colour, [T.weight(z) for z in T.z], start=Vector((0, 0, T.z[0] - 0.012)),
             end=Vector((0, top_cy, T.z[-1] + 0.008)))


# ------------------------------------------------------------------ neck clothes
def collar(kit, T, spec, c, lod, colour, kind="points", gap=10.0, depth=0.055):
    """A collar lying on the shoulders; kind points | round | band."""
    u, h = T.u, spec["h"]
    top_z = 0.771 * h
    cy = lerp_table(T.table, T.z[-1])[3]
    if kind == "band" or lod == 2:
        neck = max(0.082 * u, spec.get("neck", 0.060) * u + 0.014 * u)     # outside the neck, however thick it is
        ring = [Vector((neck * math.cos(TAU * i / 8), cy + neck * 0.95 * math.sin(TAU * i / 8), top_z - 0.008)) for i in range(8)]
        kit.tube("body", ring + [ring[0]], 0.016 * u, 3 if lod else 5, colour, {"Chest": 0.6, "Neck": 0.4}, caps=False)
        return
    n = 16 if lod == 0 else 8
    half = math.radians(gap)
    inner, middle, outer = [], [], []
    for i in range(n + 1):
        a = -math.pi / 2 + half + (TAU - 2 * half) * i / n
        front = max(0.0, -math.sin(a))
        point = 0.0
        if kind == "points":
            point = 0.030 * u * math.exp(-((abs(math.cos(a)) - 0.45) / 0.22) ** 2) if front > 0.3 else 0.0
        low = 0.752 * h - depth * u * front ** 2 - point
        inner.append(Vector((0.072 * u * math.cos(a), cy + 0.070 * u * math.sin(a), top_z - 0.006 * front)))
        outer.append(T.point(low, a, 0.012))
        middle.append(T.point(low + (0.757 * h - low) * 0.55, a, 0.026))
    verts = inner + middle + outer
    m = n + 1
    faces = [(r * m + i, r * m + i + 1, (r + 1) * m + i + 1, (r + 1) * m + i) for r in range(2) for i in range(n)]
    kit.add("body", verts, faces, colour, "Chest", outward=lambda p: Vector((p.x, p.y - cy, 0.12)))


def vee(kit, T, spec, colour, z_low, width, lift=0.007):
    """A shirt showing in the opening of a jacket."""
    h, u = spec["h"], spec["h"] / 1.75
    rows = [(z_low, 0.003), ((z_low + 0.73 * h) / 2, width * u * 0.55), (0.73 * h, width * u), (0.755 * h, width * u * 0.6)]
    sheet(kit, T, "body", [[T.on(-w, z, lift), T.on(0.0, z, lift), T.on(w, z, lift)] for z, w in rows], colour)


def buttons(kit, T, x, zs, radius, colour, lod, lift=0.014, side=-1):
    if lod < 2:
        for z in zs:
            disc(kit, T, x, z, radius, colour, lift, SEG[lod]["disc"] if lod == 0 else 4, side=side)


# ------------------------------------------------------------------ limbs
def arms_and_hands(kit, spec, c, j, lod):
    L, u = SEG[lod], spec["h"] / 1.75
    out_by = spec.get("out", g.ARM_OUT)
    r0 = spec["arm"] * u * ARM_FAT
    short = spec.get("sleeves", "long")
    kit.arm = True
    for s, k in (("L", 1), ("R", -1)):
        y, z = j[f"UpperArm{s}"].y, j[f"UpperArm{s}"].z
        sx, ex, wx = (abs(j[f"{n}{s}"].x) for n in ("UpperArm", "LowerArm", "Hand"))
        sh, up, low, hand = f"Shoulder{s}", f"UpperArm{s}", f"LowerArm{s}", f"Hand{s}"
        rc = spec.get("cuff", 1.0)
        path = [(sx - 0.085 * u, r0 * 0.40, {sh: 0.9, up: 0.1}), (sx - 0.045 * u, r0 * 0.76, {sh: 0.7, up: 0.3}), (sx + 0.004, r0 * 0.93, {sh: 0.3, up: 0.7}),
                (sx + 0.066 * u, r0 * 0.98, up), (ex - 0.048 * u, r0 * 0.89, {up: 0.85, low: 0.15}), (ex, r0 * 0.86, {up: 0.5, low: 0.5}),
                (ex + 0.048 * u, r0 * 0.92, {up: 0.15, low: 0.85}), (wx - 0.058 * u, r0 * 0.74, low), (wx - 0.055 * u, r0 * 0.90 * rc, low),
                (wx - 0.006, r0 * 0.84 * rc, {low: 0.6, hand: 0.4}), (wx + 0.004, r0 * 0.48, {low: 0.5, hand: 0.5})]
        colours = ["top"] * 7 + ["cuff"] * 3
        if short == "short":
            path[4] = (ex - 0.070 * u, r0 * 0.98, {up: 0.85, low: 0.15})
            path[5] = (ex - 0.066 * u, r0 * 0.76, {up: 0.7, low: 0.3})
            colours = ["top"] * 4 + ["cuff"] + ["skin"] * 5
            path[6:] = [(ex + 0.03 * u, r0 * 0.81, {up: 0.3, low: 0.7}), (wx - 0.10 * u, r0 * 0.66, low), (wx - 0.050 * u, r0 * 0.51, low),
                        (wx - 0.006, r0 * 0.54, {low: 0.6, hand: 0.4}), (wx + 0.004, r0 * 0.36, {low: 0.5, hand: 0.5})]
        keep = (tuple(range(11)), (0, 2, 4, 6, 7, 8, 10), (0, 2, 5, 9))[lod]
        path = [path[i] for i in keep]
        cols = [colours[min(i, 9)] for i in keep[:-1]]
        n = L["arm"]
        outs = [0.0 if x < sx + 0.05 else out_by for x, _, _ in path]
        # "up" in the T-pose is "outwards" when the arm hangs: the first rings sit low, inside the shoulder
        sunk = [r0 * (0.66 if x < sx - 0.06 * u else 0.60 if x < sx - 0.02 * u else 0.48 if x < sx + 0.02 else 0.22 if x < sx + 0.09 * u else 0.0)
                for x, _, _ in path]
        rings = [[Vector((k * x, y + r * math.cos(TAU * i / n), z + o - d + r * math.sin(TAU * i / n))) for i in range(n)]
                 for (x, r, _), o, d in zip(path, outs, sunk)]
        kit.loft("body", rings, lambda b, cols=cols: c[cols[b]], [w for _, _, w in path],
                 start=Vector((k * (sx - 0.090 * u), y, z - r0 * 0.66)), end=Vector((k * (wx + 0.012), y, z + out_by)))
        # mitten hand with a thumb that points forward
        hs = spec.get("hand", 1.0) * u
        centre = Vector((k * (wx + 0.048 * u), y, z + out_by - 0.002))
        colour = c.get("glove", c["skin"])
        g.mitten(kit, centre, k, hs, lod, colour, hand)
        if lod == 0:
            kit.tube("body", [centre + Vector((-k * 0.030, -0.024, -0.004)) * hs, centre + Vector((-k * 0.004, -0.062, -0.012)) * hs,
                              centre + Vector((k * 0.022, -0.072, -0.014)) * hs], [0.022 * hs, 0.021 * hs, 0.017 * hs], 5, colour, hand)
    kit.arm = False


# s along the leg (0 hip joint, 1 knee, 2 ankle), radius as a fraction of the thigh, weight key
LEG_TUCK = {"h7": 1.15, "h2": 0.95, "u": 0.30}     # how much of the hip overhang each upper ring gives up
LEG = [(-0.12, 0.74, "h7"), (0.14, 1.04, "h2"), (0.55, 0.93, "u"), (0.84, 0.82, "u8"), (1.00, 0.81, "k"), (1.16, 0.80, "l8"),
       (1.42, 0.83, "l"), (1.80, 0.66, "l"), (1.83, 0.71, "l"), (1.96, 0.67, "a")]


def legs(kit, spec, c, j, lod):
    L, u = SEG[lod], spec["h"] / 1.75
    r = spec["leg"] * u * LEG_FAT
    keep = (range(10), (0, 1, 3, 4, 5, 7, 9), (0, 1, 4, 9))[lod]
    stations = [LEG[i] for i in keep]
    for s, k in (("L", 1), ("R", -1)):
        hip, knee, ankle = (j[f"{n}{s}"] for n in ("UpperLeg", "LowerLeg", "Foot"))
        up, low, foot = f"UpperLeg{s}", f"LowerLeg{s}", f"Foot{s}"
        weights = {"h7": {"Hips": 0.7, up: 0.3}, "h2": {"Hips": 0.2, up: 0.8}, "u": up, "u8": {up: 0.8, low: 0.2}, "k": {up: 0.5, low: 0.5},
                   "l8": {up: 0.2, low: 0.8}, "l": low, "a": {low: 0.6, foot: 0.4}}
        n = L["leg"]

        def along(t):
            return hip.lerp(knee, t) if t <= 1.0 else knee.lerp(ankle, t - 1.0)

        cuffs = spec.get("turnup", True)
        over = max(0.0, abs(hip.x) + r * 1.0 - spec["torso"][0] * u)
        inward = [Vector((-k * over * LEG_TUCK.get(w, 0.0), 0.0, 0.0)) for _, _, w in stations]
        rings = [[along(t) + move + Vector((r * f * math.cos(TAU * i / n), r * f * math.sin(TAU * i / n), 0.0)) for i in range(n)]
                 for (t, f, _), move in zip(stations, inward)]
        hem_from = len(stations) - (3 if lod == 0 else 2)
        colour = (lambda b, h0=hem_from: c["legtrim"] if cuffs and b >= h0 + 1 else c["legs"]) if lod < 2 else (lambda b: c["legs"])
        alt = {name: (seat,) + seated_leg(seat, j, s, spec, stations, r, n, inward) for name, (seat, _) in kit.seats.items()}
        kit.loft("body", rings, colour, [weights[w] for _, _, w in stations], start=along(-0.20) + inward[0], end=along(2.0), alt=alt)


def seated_leg(seat, j, s, spec, stations, r, n, inward=None):
    """The same rings bent smoothly round the knee, the shin reaching down to the floor."""
    hip, knee = seat.m[f"UpperLeg{s}"] @ j[f"UpperLeg{s}"], seat.m[f"LowerLeg{s}"] @ j[f"LowerLeg{s}"]
    ankle = Vector((knee.x, knee.y - 0.035, SEAT_FLOOR + 0.055 * spec["h"]))
    d = 0.30
    p0, p2 = hip.lerp(knee, 1.0 - d), knee.lerp(ankle, d)

    def path(t):
        if t <= 1.0 - d:
            return hip.lerp(knee, t)
        if t >= 1.0 + d:
            return knee.lerp(ankle, t - 1.0)
        a = (t - (1.0 - d)) / (2 * d)
        return p0.lerp(knee, a).lerp(knee.lerp(p2, a), a)

    rings = []
    for index, (t, f, _) in enumerate(stations):
        move = inward[index] if inward else Vector()
        tangent = (path(t + 0.02) - path(t - 0.02)).normalized()
        normal = X.cross(tangent).normalized()
        rings.append([path(t) + move + (X * math.cos(TAU * i / n) + normal * math.sin(TAU * i / n)) * r * f for i in range(n)])
    return rings, path(-0.20) + (inward[0] if inward else Vector()), path(2.0)


# y, half width, height (of a shoe on a 1.75 m body): heel counter, ankle opening, instep, ball of the foot, rounded toe
SHOE = [(0.082, 0.044, 0.096), (0.054, 0.069, 0.126), (0.000, 0.071, 0.128), (-0.064, 0.083, 0.094), (-0.128, 0.079, 0.079), (-0.176, 0.048, 0.054)]


def shoes(kit, spec, c, j, lod):
    u = spec["h"] / 1.75
    size = spec.get("shoe_size", 1.0) * u
    style = spec.get("shoes", "shoe")
    for s, k in (("L", 1), ("R", -1)):
        x = j[f"UpperLeg{s}"].x
        foot = f"Foot{s}"
        sole = 0.30 if style == "sneaker" else 0.23
        # a sole that stands out from the upper all round
        half = [(0.0, 0.0), (0.93, 0.0), (1.07, 0.05), (1.06, sole), (0.90, sole + 0.02), (0.85, 0.66), (0.52, 0.95), (0.0, 1.0)]
        flat = 4           # faces of the profile that belong to the sole and its ledge
        if lod == 1:
            half, flat = [(0.0, 0.0), (1.0, 0.0), (1.04, sole), (0.78, 0.80), (0.0, 1.0)], 2
        if lod == 2:
            half, flat = [(0.0, 0.0), (0.98, 0.0), (0.78, 0.80), (0.0, 1.0)], 1
        shape = half + [(-a, b) for a, b in half[-2:0:-1]]
        stations = SHOE if lod == 0 else [SHOE[i] for i in ((0, 2, 4, 5) if lod == 1 else (0, 2, 5))]
        rings = [[Vector((x + a * w * size, y * size, b * h * size)) for a, b in shape] for y, w, h in stations]
        verts = [p for r in rings for p in r]
        n = len(shape)
        faces = [[r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i] for r in range(len(rings) - 1) for i in range(n)]
        colours = []
        for r in range(len(rings) - 1):
            for i in range(n):
                is_sole = i < flat or i >= n - flat
                toe = style == "sneaker" and r == len(rings) - 2
                colours.append(c["sole"] if is_sole or toe else c["shoe"])
        faces += [list(range(n))[::-1], [(len(rings) - 1) * n + i for i in range(n)]]
        colours += [c["shoe"], c["sole"] if style == "sneaker" else c["shoe"]]

        def place(extra_verts, extra_faces, extra_colours):
            alt = {}
            for name, (seat, _) in kit.seats.items():
                knee = seat.m[f"LowerLeg{s}"] @ j[f"LowerLeg{s}"]
                move = Vector((knee.x, knee.y - 0.035, SEAT_FLOOR + 0.055 * spec["h"])) - seat.m[foot] @ j[foot]
                alt[name] = (seat, [seat.posed(v, foot) + move for v in extra_verts])
            kit.add("body", extra_verts, extra_faces, extra_colours, foot, alt=alt)

        place(verts, faces, colours)
        if style == "boot" and lod < 2:          # a shaft above the ankle
            n2 = SEG[lod]["leg"]
            r0 = spec["leg"] * u * LEG_FAT * 0.84
            ring = [[Vector((x + r0 * f * math.cos(TAU * i / n2), 0.008 + r0 * f * math.sin(TAU * i / n2), z * spec["h"])) for i in range(n2)]
                    for z, f in ((0.040, 0.96), (0.105, 1.0), (0.112, 1.10), (0.118, 0.86))]
            bv = [p for r in ring for p in r]
            bf = [[r * n2 + i, r * n2 + (i + 1) % n2, (r + 1) * n2 + (i + 1) % n2, (r + 1) * n2 + i] for r in range(3) for i in range(n2)]
            # open ended: turn the faces outwards by hand
            bf = [f[::-1] if (bv[f[1]] - bv[f[0]]).cross(bv[f[2]] - bv[f[0]]).dot(Vector((bv[f[0]].x - x, bv[f[0]].y - 0.008, 0))) < 0 else f for f in bf]
            place(bv, bf, [c["shoe"]] * n2 + [c["legtrim"]] * (2 * n2))
        if style == "sneaker" and lod == 0:      # laces
            lv, lf = [], []
            for i, y in enumerate((-0.036, -0.064, -0.092)):
                zz = lerp_table([(-v, h) for v, _, h in SHOE], -y) + 0.003
                base = len(lv)
                lv += [Vector((x + dx * size, (y + dy) * size, (zz + dz) * size)) for dx, dy, dz in
                       ((-0.036, -0.008, -0.009), (0.036, -0.008, -0.009), (0.036, 0.008, -0.003), (-0.036, 0.008, -0.003))]
                lf.append([base, base + 1, base + 2, base + 3])
            place(lv, lf, [c["sole"]] * len(lf))


# ------------------------------------------------------------------ head
class Head(g.Head):
    """Face parts are placed in Gertrude's measures and scaled to this head."""

    def __init__(self, spec, j):
        g.Head.__init__(self, j, spec.get("face"))
        wide, deep = spec.get("head", (0.95, 0.90))
        self.rx, self.ry = self.rz * wide * 0.94, self.rz * deep      # narrower than high: a face, not a ball
        self.f = self.rz / 0.155 * 1.10
        self.drop = 0.012

    def on(self, u, v, lift=0.0):
        return g.Head.on(self, u * self.f, v * self.f - self.drop, lift)


def head_shape(kit, spec, c, head, j, lod):
    u = spec["h"] / 1.75
    g.skull(kit, c, head, SEG[lod]["head"][0], lod)
    n = (9, 6, 4)[lod]
    cy = j["Neck"].y
    thick = spec.get("neck", 0.060) * u
    zs = (j["Neck"].z - 0.01, (j["Neck"].z + j["Head"].z) / 2 + 0.005, j["Head"].z + 0.03)
    ys = (cy, (cy + j["Head"].y) / 2, j["Head"].y)
    neck = [[Vector((thick * k * math.cos(TAU * i / n), y + thick * k * math.sin(TAU * i / n), z)) for i in range(n)] for z, y, k in zip(zs, ys, (1.14, 0.95, 0.99))]
    kit.loft("body", neck, c["skin"], [{"Chest": 0.3, "Neck": 0.7}, "Neck", {"Neck": 0.4, "Head": 0.6}],
             start=Vector((0, cy, zs[0] - 0.01)), end=Vector((0, j["Head"].y, zs[-1] + 0.01)))
    for k in (-1, 1):
        g.ear(kit, c, head, k, lod)
    wide, project, tall = spec.get("nose", (0.024, 0.028, 0.026))
    g.nose(kit, c, head, wide, project, tall, lod, c["nose"])


def moustache(kit, c, head, lod, size=1.0, droop=0.016):
    if lod == 2:
        return
    for k in (-1, 1):
        points = [head.on(k * a, v, lift) for a, v, lift in ((0.002, -0.052, 0.022), (0.030 * size, -0.055, 0.020), (0.062 * size, -0.056 - droop, 0.010))]
        kit.tube("body", points, [0.017 * size * head.f, 0.016 * size * head.f, 0.004], 5 if lod == 0 else 3, c["facehair"], "Head")


def beard(kit, c, head, lod, long=1.0):
    """A thick fringe of hair along the jaw, leaving the mouth free."""
    n = (14, 8, 6)[lod]
    rings = []
    for theta_off, scale in ((0.0, 0.99), (0.20, 1.10), (0.52, 1.13 * long), (0.70, 0.90)):
        ring = []
        for i in range(n + 1):
            phi = math.radians(-102 + 204 * i / n)
            side = abs(math.degrees(phi)) / 102
            top = math.radians(130 - 34 * side ** 1.6)
            ragged = 1.0 + (0.035 if i % 2 else -0.012) * (1 if theta_off > 0.3 else 0)
            ring.append(head.at(min(math.pi - 0.05, top + theta_off * (1 - 0.35 * side)), phi, scale * ragged))
        rings.append(ring)
    verts = [p for r in rings for p in r]
    m = n + 1
    faces = [(r * m + i, r * m + i + 1, (r + 1) * m + i + 1, (r + 1) * m + i) for r in range(len(rings) - 1) for i in range(n)]
    kit.add("body", verts, faces, c["facehair"], "Head", outward=lambda p: p - head.c - Vector((0, 0, -0.04)))
    moustache(kit, c, head, lod, 1.1, 0.022)


def freckles(kit, c, head, lod):
    if lod == 0:
        for k in (-1, 1):
            for u, v in ((0.078, -0.028), (0.098, -0.036), (0.088, -0.050)):
                fan(kit, "body", head, oval(k * u, v, 0.0055, 0.0055, 5), c["freckle"], 0.003, 0.005)


def glasses(kit, c, head, lod, shape="round"):
    """An object of its own, so that the game can stop it casting streaks across the cheeks."""
    f = head.f
    eye_u, eye_v = head.face["eye_u"], head.face["eye_v"]
    if lod == 2:
        verts = [head.on(u, eye_v + 0.026 + h, 0.018) for h in (-0.007, 0.007) for u in (-0.092, 0.0, 0.092)]
        kit.add("body", verts, [(0, 1, 4, 3), (1, 2, 5, 4)], c["frame"], "Head", outward=lambda p: p - head.c)
        return
    segs, sides = (((10, 4), (8, 3)) if shape == "round" else ((4, 4), (4, 3)))[lod]
    radius, thick = 0.0375 * f, 0.0056
    rims = {}
    for k in (-1, 1):
        base = head.on(k * eye_u, eye_v)
        normal = (head.on(k * eye_u, eye_v, 0.01) - base).normalized()
        facing = (normal * 0.4 - Y * 0.6).normalized()
        centre = base + facing * 0.031
        side = facing.cross(Z).normalized()
        if side.x < 0:
            side = -side
        upward = side.cross(facing).normalized()
        if upward.z < 0:
            upward = -upward
        if shape == "square":          # four-sided ring turned by 45 degrees: a square frame
            a, b = (side + upward).normalized(), (upward - side).normalized()
            kit.torus("glasses", centre, a, b, radius * 1.18, radius * 1.18, thick, segs, sides, c["frame"], "Head")
        else:
            kit.torus("glasses", centre, side, upward, radius, radius, thick, segs, sides, c["frame"], "Head")
        rims[k] = (centre, side)
    inner = [rims[k][0] - rims[k][1] * k * radius * 0.95 + Vector((0, 0, 0.008)) for k in (-1, 1)]
    kit.tube("glasses", [inner[0], (inner[0] + inner[1]) / 2 + Vector((0, -0.008, 0.008)), inner[1]], thick, sides, c["frame"], "Head")
    for k in (-1, 1):
        outer = rims[k][0] + rims[k][1] * k * radius + Vector((0, 0, 0.006))
        temple = head.c + Vector((k * head.rx * 1.08, -head.ry * 0.3, 0.022 * f))
        kit.tube("glasses", [outer, temple, head.c + Vector((k * head.rx * 1.12, 0.03, 0.012 * f))], thick, sides, c["frame"], "Head")


# ------------------------------------------------------------------ hair
def point_on_hair(head, theta, phi, scale):
    """Like head.at, but below the ears long hair hangs down instead of following the chin."""
    if theta <= 90:
        return head.at(math.radians(theta), math.radians(phi), scale)
    s = 1.0 - (theta - 90) * 0.0016
    x, y = head.round_of(math.radians(phi))
    d = Vector((x * s * head.rx * head.full(0.0), y * s * head.ry, math.cos(math.radians(theta)) * head.rz))
    return head.c + d * scale


def shell(kit, c, group, head, lod, line, scale=1.09, top=0.0, lift=0.0, colour="hair", hang=False, wave=0.015):
    """Hair lying on the head down to a hairline, with a ragged edge tucked back onto the scalp."""
    segs, rows = ((18, 4), (10, 3), (8, 2))[lod]
    table = BASE_HAIRLINES[line] if isinstance(line, str) else line
    rings = []
    for r in range(1, rows + 2):
        ring = []
        for i in range(segs):
            phi = -180 + 360 * i / segs
            low = math.degrees(math.acos(max(-1.0, min(1.0, lerp_table(table, abs(phi))))))
            jag = (3.4 if i % 2 else -1.6) if lod == 0 and abs(phi) > 25 and line != "buzz" else 0.0
            if r <= rows:
                theta = top + (low - top) * r / rows
                k = scale * (1.0 + wave * math.cos(math.radians(phi) * 6 + r * 2.1)) + lift * (1 - r / (rows + 1))
                if r == rows:
                    theta += jag
                    k -= 0.02
            else:
                theta, k = low + jag * 0.5 + 2.0, 0.985
            ring.append(point_on_hair(head, theta, phi, k) if hang else head.at(math.radians(theta), math.radians(phi), k))
        rings.append(ring)
    verts = [p for r in rings for p in r]
    faces = [(r * segs + i, r * segs + (i + 1) % segs, (r + 1) * segs + (i + 1) % segs, (r + 1) * segs + i) for r in range(len(rings) - 1) for i in range(segs)]
    if top == 0.0:
        verts.append(head.at(0, 0, scale + lift))
        crown = len(verts) - 1
        faces += [(crown, i, (i + 1) % segs) for i in range(segs)]
    kit.add(group, verts, faces, c[colour], "Head", outward=lambda p: p - head.c)


def locks(kit, c, group, head, lod, specs, width, thick, hang=False, streak=3):
    """specs: ((theta, phi, scale), ...) paths.  Every `streak`th lock is a shade darker, so that the hair reads as strands."""
    for n, path in enumerate(specs):
        if lod == 2 or (lod == 1 and n % 2):
            continue
        points = [point_on_hair(head, t, p, s) if hang else head.at(math.radians(t), math.radians(p), s) for t, p, s in path]
        if lod == 1 and len(points) > 3:
            points = [points[0], points[len(points) // 2], points[-1]]
        colour = c["hairshade"] if streak and n % streak == 1 else c["hair"]
        w = width * (1.45 if lod == 1 else 1.0)
        lock(kit, group, head, points, w * head.f, thick * head.f, colour, 4 if lod == 0 else 3)


def sweep(theta0, phi0, theta1, phi1, scale=1.11, end=1.08, bulge=0.04, steps=4):
    """A lock's path from (theta0, phi0) to (theta1, phi1), lifting off the head on the way."""
    return [(theta0 + (theta1 - theta0) * i / (steps - 1), phi0 + (phi1 - phi0) * i / (steps - 1),
             scale + (end - scale) * i / (steps - 1) + bulge * math.sin(math.pi * i / (steps - 1))) for i in range(steps)]


def ball_hair(kit, c, group, head, lod, spots, size):
    """Curls: (theta, phi, scale) spots."""
    for n, (theta, phi, scale) in enumerate(spots):
        if lod == 2 and n % 3:
            continue
        if lod == 1 and n % 2:
            continue
        r = size * head.f * (1.25 if lod == 1 else 1.6 if lod == 2 else 1.0)
        kit.ellipsoid(group, head.at(math.radians(theta), math.radians(phi), scale), (r, r, r * 0.92), (6, 5, 4)[lod], (4, 3, 3)[lod],
                      c["hairshade"] if n % 4 == 1 else c["hair"], "Head",
                      rot=Quaternion(Z, math.radians(phi)) @ Quaternion(X, math.radians(theta * 0.7)))


def curl_spots(rows):
    return [(theta, -180 + 360 * (i + 0.5 * (r % 2)) / count, scale) for r, (theta, count, scale) in enumerate(rows) for i in range(count)
            if not (theta > 58 and abs(-180 + 360 * (i + 0.5 * (r % 2)) / count) < 62)]


def fringe(starts, ends, theta0=18, theta1=50, scale=1.12, end=1.10):
    return [sweep(theta0, a, theta1, b, scale, end) for a, b in zip(starts, ends)]


def around(kit, c, group, head, lod, theta0, theta1, phis, twist=0.0, width=0.030, thick=0.013, scale=1.10, end=1.07, hang=False, bulge=0.03):
    locks(kit, c, group, head, lod, [sweep(theta0, p, theta1, p + twist, scale, end, bulge) for p in phis], width, thick, hang=hang)


BACK_PHIS = (-165, -135, -108, -82, 82, 108, 135, 165)


def hair_side_part(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.085)
    locks(kit, c, group, head, lod, [sweep(14 + 3 * i, -48 - 6 * i, 34 + 8 * i, 28 + 17 * i, 1.11, 1.09) for i in range(4)], 0.033, 0.015)
    locks(kit, c, group, head, lod, [sweep(20 + 8 * i, -56 - 5 * i, 46 + 14 * i, -88 - 8 * i, 1.11, 1.07) for i in range(3)], 0.028, 0.012)
    around(kit, c, group, head, lod, 30, 122, (-150, -120, 120, 150, 180), 6, 0.034, 0.012, 1.10, 1.06)
    around(kit, c, group, head, lod, 52, 90, (-84, 84), 0, 0.022, 0.010, 1.08, 1.05, bulge=0.01)


def hair_tousled(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.075)
    tufts = [sweep(t, p, t + 24, p + 22, 1.09, 1.16, 0.05, 3) for t, p in ((6, 0), (18, 70), (18, -70), (22, 150), (22, -150),
                                                                        (40, 30), (40, -30), (44, 112), (44, -112), (50, 180), (74, 140), (74, -140))]
    locks(kit, c, group, head, lod, tufts, 0.036, 0.022)
    locks(kit, c, group, head, lod, fringe((-10, 14, 36), (10, 34, 56), 20, 44, 1.11, 1.13), 0.028, 0.015)


def hair_quiff(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "swept", 1.08)
    wave = [[(52, p * 0.8, 1.05), (38, p, 1.22), (18, p * 1.1, 1.30), (16, p + 150 if p < 0 else p - 150, 1.14)] for p in (-22, 0, 22)]
    locks(kit, c, group, head, lod, wave, 0.048, 0.030, streak=2)
    locks(kit, c, group, head, lod, [sweep(42, s * 44, 44, s * 136, 1.11, 1.10) for s in (-1, 1)] +
          [sweep(58, s * 56, 70, s * 150, 1.09, 1.07) for s in (-1, 1)], 0.030, 0.013)
    around(kit, c, group, head, lod, 40, 118, (-160, 180, 160), 0, 0.034, 0.012)


def hair_slick(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "swept", 1.075)
    locks(kit, c, group, head, lod, [sweep(40, p, 30, (180 - abs(p) * 0.4) * (1 if p >= 0 else -1), 1.09, 1.08, 0.07) for p in (-36, -18, 0, 18, 36)], 0.030, 0.014)
    around(kit, c, group, head, lod, 46, 116, (-135, -105, 105, 135, 165, -165), 14, 0.028, 0.011)


def hair_fringe_long(kit, c, group, head, lod):
    """Messy, with a heavy fringe swept over to one side."""
    shell(kit, c, group, head, lod, "short", 1.085)
    locks(kit, c, group, head, lod, [[(10, -60 + 10 * i, 1.10), (30, -20 + 14 * i, 1.22), (45 + 2 * i, 4 + 17 * i, 1.19), (55 + 4 * i, 16 + 19 * i, 1.12)] for i in range(4)],
          0.040, 0.020, streak=2)
    around(kit, c, group, head, lod, 25, 118, (-160, -130, -100, -72, 72, 110, 145, 180), 16, 0.032, 0.015, 1.10, 1.13)
    locks(kit, c, group, head, lod, [sweep(8, p, 40, p + 40, 1.10, 1.18, 0.05, 3) for p in (100, 180, -100)], 0.030, 0.020)


def hair_buzz(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "buzz", 1.045, wave=0.0)
    locks(kit, c, group, head, lod, [sweep(12 + 6 * i, -40 + 20 * i, 34 + 6 * i, -36 + 20 * i, 1.05, 1.05, 0.02, 3) for i in range(5)], 0.028, 0.012, streak=0)


def hair_ponytail(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.09)
    locks(kit, c, group, head, lod, [sweep(14, -10 - 8 * i, 44 + 7 * i, 30 + 16 * i, 1.12, 1.11) for i in range(3)], 0.034, 0.015)
    locks(kit, c, group, head, lod, [[(48, s * 56, 1.10), (68, s * 66, 1.12), (88, s * 64, 1.09)] for s in (-1, 1)], 0.018, 0.010)
    around(kit, c, group, head, lod, 55, 92, (-150, -115, 115, 150, 180), 0, 0.028, 0.010)
    root = head.at(math.radians(66), math.pi, 1.14)
    for n, (dx, width) in enumerate(((0.0, 0.052), (-0.040, 0.034), (0.040, 0.034))):
        if lod == 2 and n:
            continue
        path = [root, root + Vector((dx * 0.8, 0.080, 0.000)), root + Vector((dx * 1.5, 0.098, -0.110)), root + Vector((dx * 1.2, 0.070, -0.215 - 0.02 * n))]
        lock(kit, group, head, path, width * head.f, width * 0.8 * head.f, c["hairshade"] if n else c["hair"], (6, 4, 3)[lod])
    if lod < 2:
        kit.torus(group, root + Vector((0, 0.022, 0.0)), (1, 0, 0), (0, 0.25, 1), 0.030, 0.030, 0.012, 8 if lod == 0 else 5, 4 if lod == 0 else 3, c["hairtie"], "Head")


def hair_topknot(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.085)
    knot = head.at(math.radians(20), math.pi, 1.30)
    kit.ellipsoid(group, knot, (0.078 * head.f, 0.078 * head.f, 0.066 * head.f), (9, 7, 5)[lod], (6, 4, 3)[lod], c["hair"], "Head",
                  lumps=None if lod == 2 else lambda t, p: 1.0 + 0.10 * math.cos(3 * p + 5 * t) * math.sin(t))
    if lod < 2:
        kit.torus(group, knot + Vector((0, -0.006, -0.050)), (1, 0, 0), (0, 1, 0.2), 0.042 * head.f, 0.042 * head.f, 0.011, 8 if lod == 0 else 5, 3, c["hairtie"], "Head")
        locks(kit, c, group, head, lod, [sweep(22, a, 56, a * 0.4 + 150 * (1 if a > 0 else -1), 1.09, 1.09) for a in (-40, 0, 40)], 0.030, 0.012)
        locks(kit, c, group, head, lod, [[(40, s * 40, 1.11), (62, s * 58, 1.15), (96, s * 68, 1.14), (118, s * 58, 1.10)] for s in (-1, 1)], 0.018, 0.010)


def hair_bob(kit, c, group, head, lod):
    """Heavy asymmetric bob: one side down to the chin."""
    line = [(0, 0.76), (28, 0.66), (48, 0.36), (66, -0.30), (90, -0.66), (130, -0.74), (180, -0.70)]
    shell(kit, c, group, head, lod, line, 1.13, hang=True, wave=0.025)
    locks(kit, c, group, head, lod, [[(16, -44, 1.14), (30, -2 + 6 * i, 1.24), (50 + 6 * i, 40 + 9 * i, 1.22), (92 + 12 * i, 60 + 9 * i, 1.19)] for i in range(3)],
          0.042, 0.022, hang=True, streak=2)
    locks(kit, c, group, head, lod, [[(24, p, 1.13), (65, p * 1.02, 1.19), (104, p, 1.19), (132, p * 0.93, 1.10)] for p in (-60, -88, -118, -148, 178, 148, 116, 90)],
          0.040, 0.018, hang=True)


def hair_spiky(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "swept", 1.085)
    spikes = [sweep(t, p, max(2, t - 20), p + 26, 1.10, 1.30, 0.03, 3) for t, p in ((28, 0), (26, 50), (26, -50), (34, 100), (34, -100), (36, 150), (36, -150),
                                                                              (58, 30), (58, -30), (60, 130), (60, -130), (62, 180))]
    locks(kit, c, group, head, lod, spikes, 0.040, 0.026)
    around(kit, c, group, head, lod, 62, 112, (-150, -100, 100, 150), 10, 0.028, 0.012)


def hair_bald_sides(kit, c, group, head, lod, combover=True):
    line = [(0, 0.90), (45, 0.62), (70, 0.20), (90, 0.18), (108, -0.14), (140, -0.46), (180, -0.54)]
    segs = (14, 9, 6)[lod]
    rows = []
    for theta_k, k in ((0.0, 0.99), (0.10, 1.085), (0.62, 1.10), (1.0, 1.05), (1.08, 0.99)):
        ring = []
        for i in range(segs + 1):
            phi = 58 + 244 * i / segs
            a = phi if phi <= 180 else 360 - phi
            low = math.degrees(math.acos(max(-1.0, min(1.0, lerp_table(line, a)))))
            high = 66 - 10 * max(0.0, (a - 110) / 70)
            jag = (4 if i % 2 else -2) if theta_k >= 1.0 else 0
            ring.append(head.at(math.radians(high + (low - high) * theta_k + jag), math.radians(phi), k))
        rows.append(ring)
    verts = [p for r in rows for p in r]
    m = segs + 1
    faces = [(r * m + i, r * m + i + 1, (r + 1) * m + i + 1, (r + 1) * m + i) for r in range(len(rows) - 1) for i in range(segs)]
    kit.add(group, verts, faces, c["hair"], "Head", outward=lambda p: p - head.c)
    locks(kit, c, group, head, lod, [sweep(68, s * p, 96, s * (p + 26), 1.11, 1.10) for s in (-1, 1) for p in (80, 116, 150)], 0.028, 0.012)
    if combover:
        locks(kit, c, group, head, lod, [sweep(58 - 8 * i, -92, 56 - 8 * i, 92, 1.04, 1.04, 0.05, 5) for i in range(3)], 0.014, 0.007, streak=0)
    else:
        locks(kit, c, group, head, lod, [sweep(4, 0, 26, p, 1.02, 1.12, 0.10, 4) for p in (-24, 12)], 0.020, 0.012, streak=0)


def hair_afro(kit, c, group, head, lod):
    line = [(0, 0.74), (40, 0.55), (65, 0.20), (90, -0.05), (120, -0.35), (180, -0.50)]
    shell(kit, c, group, head, lod, line, 1.12)
    ball_hair(kit, c, group, head, lod, [(0, 0, 1.20)] + curl_spots(((28, 6, 1.20), (54, 10, 1.20), (82, 9, 1.18), (108, 7, 1.14))), 0.052)


def hair_puffs(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.07)
    for s in (-1, 1):
        centre = (34, s * 112, 1.36)
        ball_hair(kit, c, group, head, lod, [centre] + [(34 + dt, s * 112 + dp, 1.38) for dt, dp in ((-18, 0), (18, 0), (0, -26), (0, 26))], 0.052)
        if lod < 2:
            kit.ellipsoid(group, head.at(math.radians(36), math.radians(s * 112), 1.17), (0.030, 0.030, 0.030), 6, 4, c["hairtie"], "Head")


def braids(kit, c, group, head, lod, beads=5):
    for s in (-1, 1):
        root = head.at(math.radians(96), math.radians(s * 118), 1.06)
        for i in range(beads if lod < 2 else 2):
            step = i if lod < 2 else i * 3
            p = root + Vector((s * (0.014 + 0.004 * step), 0.012, -0.052 * step * head.f))
            r = (0.038 - 0.002 * step) * head.f * (1.2 if lod == 2 else 1.0)
            kit.ellipsoid(group, p, (r, r, r * 1.05), (7, 5, 4)[lod], (4, 3, 3)[lod], c["hairshade"] if i % 2 else c["hair"], "Head",
                          rot=Quaternion(Y, math.radians(s * 25 * (1 if i % 2 else -1))))
        if lod < 2:
            end = root + Vector((s * (0.016 + 0.004 * beads), 0.012, -0.052 * beads * head.f))
            kit.ellipsoid(group, end, (0.020, 0.020, 0.018), 6, 3, c["hairtie"], "Head")
            lock(kit, group, head, [end, end + Vector((s * 0.012, 0, -0.035)), end + Vector((s * 0.022, -0.004, -0.070))], 0.024, 0.018, c["hair"], 4)


def hair_braids(kit, c, group, head, lod):
    shell(kit, c, group, head, lod, "short", 1.08)
    locks(kit, c, group, head, lod, fringe((0, -8, 8), (46, -52, 26), 16, 48), 0.030, 0.014)
    braids(kit, c, group, head, lod)


def cap_hair(kit, c, group, head, lod, line="short", scale=1.08):
    """The hair that shows under a cap: nothing on top."""
    shell(kit, c, group, head, lod, line, scale, top=42)
    around(kit, c, group, head, lod, 52, 116, (-168, -140, -112, -84, 84, 112, 140, 168), 10, 0.028, 0.012)
    locks(kit, c, group, head, lod, [sweep(44, s * 30, 52, s * 62, 1.10, 1.09) for s in (-1, 1)], 0.024, 0.012)


def cap(kit, c, group, head, lod, crown="role", tilt=-9.0, turn=0.0, peak=True, soft=False, backwards=False, height=1.0):
    """A uniform or sports cap: dark band, coloured crown, peak and a badge."""
    segs = (14, 9, 7)[lod]
    pivot = head.c + Vector((0, 0, head.rz * 0.55))
    rot = Quaternion(Z, math.radians(turn + (180 if backwards else 0))) @ Quaternion(X, math.radians(-tilt if backwards else tilt))

    def place(k, v, a, y=0.0):
        p = head.c + Vector((head.rx * k * math.sin(a), -head.ry * k * math.cos(a) + y, head.rz * v))
        return pivot + rot @ (p - pivot)

    if soft:          # a flat tweed cap
        profile = [(1.04, 0.56, 0.0), (1.14, 0.68, -0.012), (1.20, 0.82, -0.008), (0.98, 0.96, 0.0), (0.55, 1.06, 0.006)]
        kinds = ["crown"] * 4
    elif crown == "plain":      # a baseball cap
        profile = [(1.08, 0.58, 0.0), (1.12, 0.74, 0.0), (1.06, 0.96, 0.006), (0.86, 1.11, 0.010), (0.48, 1.19, 0.010)]
        kinds = ["crown"] * 4
    else:
        profile = [(1.08, 0.58, 0.0), (1.10, 0.76, 0.0), (1.30, 0.86 * height, 0.0), (1.24, 1.05 * height, 0.012), (0.82, 1.17 * height, 0.016)]
        kinds = ["capband", "crown", "crown", "crown"]
    if lod == 2:
        keep = (0, 1, 2, 4)
        profile = [profile[i] for i in keep]
        kinds = [kinds[i] for i in (0, 1, 3)]
    rings = [[place(k, v, TAU * i / segs, y) for i in range(segs)] for k, v, y in profile]
    top_k, top_v, top_y = profile[-1]
    kit.loft(group, rings, lambda b: c["cap" if kinds[b] == "crown" else "capband"], "Head",
             start=place(0.0, 0.62, 0.0), end=place(0.0, top_v + 0.035, 0.0, top_y))
    if backwards and lod < 2:      # the gap over the size strap, on the forehead: what says "cap worn backwards"
        k = 9 if lod == 0 else 5
        arch = [(-0.42 + 0.84 * i / (k - 1)) for i in range(k)]
        gapv = [place(1.15, 0.60, math.pi + a) for a in arch] + [place(1.155, 0.60 + 0.25 * math.cos(a / 0.42 * math.pi / 2), math.pi + a) for a in arch]
        kit.add(group, gapv, [(i, i + 1, k + i + 1, k + i) for i in range(k - 1)], c["capband"], "Head", outward=lambda q: q - head.c)
        strap_line = [place(1.17, 0.63, math.pi + a) for a in arch[::2]]
        kit.tube(group, strap_line, 0.008, 3, c["cap"], "Head")
    if not peak:
        return
    n = (7, 5, 3)[lod]
    reach, droop = (0.36, 0.05) if soft else (0.56, 0.10)
    inner, outer, under = [], [], []
    for i in range(n):
        a = math.radians(-52 + 104 * i / (n - 1))
        bulge = math.cos(a * 1.55)
        inner.append(place(1.06, 0.66, a))
        outer.append(place(1.06 + reach * max(0.12, bulge), 0.66 - droop * bulge * (2.6 if backwards else 1.0), a * 0.93))
        under.append(place(1.04, 0.57, a))
    verts = inner + outer + under
    faces = [(r * n + i, r * n + i + 1, ((r + 1) % 3) * n + i + 1, ((r + 1) % 3) * n + i) for r in range(3) for i in range(n - 1)]
    faces += [(0, n, 2 * n), (n - 1, 3 * n - 1, 2 * n - 1)]
    kit.add(group, verts, faces, c["cap" if soft or crown == "plain" else "visor"], "Head")
    if lod < 2 and not soft and crown != "plain":
        kit.ellipsoid(group, place(1.14, 0.73, 0.0), (0.026 * head.f, 0.012, 0.028 * head.f), 8 if lod == 0 else 5, 4 if lod == 0 else 3, c["brass"], "Head")


def goggles(kit, c, group, head, lod):
    """Pushed up on the cap."""
    if lod == 2:
        return
    for k in (-1, 1):
        p = head.c + Vector((k * 0.066 * head.f, -head.ry * 1.20, head.rz * 0.90))
        kit.torus(group, p, (1, 0, 0), (0, 0.55, 0.83), 0.042 * head.f, 0.036 * head.f, 0.013, 8 if lod == 0 else 5, 4 if lod == 0 else 3, c["brass"], "Head")
        kit.ellipsoid(group, p, (0.036 * head.f, 0.016, 0.030 * head.f), 8 if lod == 0 else 5, 4 if lod == 0 else 3, c["lens"], "Head", rot=Quaternion(X, math.radians(-33)))
    for k in (-1, 1):   # short strap ends only: a strap all round the cap cuts into its crown
        strap = [head.c + Vector((k * head.rx * 1.36 * math.sin(a), -head.ry * 1.36 * math.cos(a), head.rz * 0.89))
                 for a in (math.radians(34), math.radians(58), math.radians(82))]
        kit.tube(group, strap, 0.012, 3, c["capband"], "Head")


# ------------------------------------------------------------------ bags and hand props
def rounded_box(kit, group, centre, size, colour, weights, yaw=0.0, lod=0, pitch=0.0, alt_centres=None, lid_colour=None, soft=0.55):
    """A soft cushion of a box: size = (width x, depth y, height z).  alt_centres: {shape: (pose, centre, yaw, pitch)}."""
    n = (10, 6, 4)[lod]
    w, d, h = (s / 2 for s in size)
    levels = [(-1.0, 0.80), (-0.72, 1.0), (0.55, 1.0), (0.80, 0.94), (1.0, 0.72)]
    if lod:
        levels = [levels[i] for i in (0, 2, 4)]

    def rings(c0, yaw0, pitch0):
        q = Quaternion(Z, math.radians(yaw0)) @ Quaternion(X, math.radians(pitch0))
        out = []
        for z, k in levels:
            ring = []
            for i in range(n):
                a = TAU * i / n + TAU / (2 * n)
                ca, sa = math.cos(a), math.sin(a)
                ring.append(c0 + q @ Vector((w * k * math.copysign(abs(ca) ** soft, ca), d * k * math.copysign(abs(sa) ** soft, sa), h * z)))
            out.append(ring)
        return out, c0 + q @ Vector((0, 0, -h * 1.08)), c0 + q @ Vector((0, 0, h * 1.08))

    base, first, last = rings(Vector(centre), yaw, pitch)
    alt = None
    if alt_centres:
        alt = {name: (pose,) + rings(at, yaw1, pitch1) for name, (pose, at, yaw1, pitch1) in alt_centres.items()}
    top = len(levels) - 2
    kit.loft(group, base, lambda b: lid_colour if lid_colour is not None and b >= top - (0 if lod else 1) else colour, weights,
             start=first, end=last, alt=alt)


def strap(kit, T, group, path, colour, radius, lod, bag_at=None, bag_alt=None):
    """A strap through 3-D points; when seated its ends follow the bag onto the lap."""
    weights = [T.weight(p.z) for p in path]
    if lod:
        keep = sorted({0, len(path) - 1, *range(0, len(path), 2)})
        path, weights = [path[i] for i in keep], [weights[i] for i in keep]
    alt = {}
    for name, (seat, _) in kit.seats.items():
        posed = [seat.posed(p, w) for p, w in zip(path, weights)]
        if bag_alt:
            lap = bag_alt[name][1]
            posed[0] = lap + Vector((0.06, 0.0, 0.07))
            posed[-1] = lap + Vector((-0.06, 0.0, 0.07))
            posed[1] = posed[1].lerp(posed[0], 0.35)
            posed[-2] = posed[-2].lerp(posed[-1], 0.35)
        alt[name] = (seat, [seat.within_seat(p) for p in posed])
    kit.tube(group, path, radius, (4, 3, 3)[lod], colour, weights, alt=alt)


def hip_bag(kit, T, spec, c, lod, side, size, colour, flap, strap_colour, forward=0.02, z=0.48, lap=(0.0, -0.215, 0.245)):
    """A bag on a long strap over the opposite shoulder, resting on the hip (seated: on the lap)."""
    h, u = spec["h"], spec["h"] / 1.75
    hip = spec["torso"][0] * u
    centre = Vector((side * (hip + size[1] * 0.5 + 0.008), -forward * u, z * h))
    alt = {name: (seat, seat.joint + Vector((lap[0], lap[1] * u, lap[2] * u)), 0.0, 0.0) for name, (seat, _) in kit.seats.items()}
    rounded_box(kit, "prop", centre, (size[0], size[1], size[2]), colour, "Hips", yaw=side * 90, lod=lod, alt_centres=alt, lid_colour=flap)
    if lod == 0:
        clasp = centre + Vector((side * size[1] * 0.54, 0, 0.0))
        cl = {name: (seat, v[1] + Vector((0, -size[1] * 0.54, 0.0)), 0.0, 0.0) for name, (seat, v) in
              ((n, (p[0], p)) for n, p in alt.items())}
        rounded_box(kit, "prop", clasp, (0.050, 0.014, 0.040), c["brass"], "Hips", yaw=side * 90, lod=1, alt_centres=cl)
    top = centre.z + size[2] * 0.5
    x_bag = side * (hip + size[1] * 0.5)
    over = -side * spec["torso"][3] * u * 0.62
    path = [Vector((x_bag, -forward - 0.07, top)),
            T.on(side * hip * 0.55, 0.545 * h, 0.016, -1), T.on(0.0, 0.625 * h, 0.016, -1), T.on(over * 0.75, 0.705 * h, 0.016, -1),
            T.point(0.744 * h, math.radians(180 if over < 0 else 0), 0.014),
            T.on(over * 0.75, 0.705 * h, 0.016, 1), T.on(0.0, 0.625 * h, 0.016, 1), T.on(side * hip * 0.55, 0.545 * h, 0.016, 1),
            Vector((x_bag, -forward + 0.07, top))]
    if lod == 0:     # midpoints on the cloth, so that the chest does not swallow the straight runs
        for i, x, z, face in ((7, side * hip * 0.28, 0.585, 1), (6, over * 0.38, 0.668, 1), (3, over * 0.38, 0.668, -1), (2, side * hip * 0.28, 0.585, -1)):
            path.insert(i, T.on(x, z * h, 0.022, face))
    strap(kit, T, "prop", path, strap_colour, 0.013, lod, bag_alt=alt)


def grip(j, s):
    """Where the hand holds things, in the T-pose."""
    return j[f"Hand{s}"].lerp(j[f"HandEnd{s}"], 0.60) + Vector((0, 0, g.ARM_OUT))


def cup(kit, spec, c, j, lod, s, body, lid, sleeve, height=0.15, radius=0.040):
    """Held upright when the arm hangs: the cup's axis runs along the T-pose arm (+x = down when it hangs)."""
    k = 1 if s == "L" else -1
    centre = grip(j, s) + Vector((0, -0.055, 0))
    n = (9, 6, 5)[lod]
    kit.arm = True
    rows = [(height * 0.50, radius * 0.72), (height * 0.10, radius * 0.86), (-height * 0.20, radius * 0.93), (-height * 0.46, radius), (-height * 0.52, radius * 1.12),
            (-height * 0.66, radius * 0.66)]
    if lod:
        rows = [rows[i] for i in (0, 3, 5)]
    rings = [[centre + Vector((k * x, r * math.cos(TAU * i / n), r * math.sin(TAU * i / n))) for i in range(n)] for x, r in rows]
    colours = [body, sleeve, body, lid, lid] if lod == 0 else [body, lid]
    kit.loft("prop", rings, lambda b: colours[b], f"Hand{s}", start=centre + Vector((k * height * 0.52, 0, 0)), end=centre + Vector((-k * height * 0.68, 0, 0)))
    kit.arm = False


def phone(kit, c, j, lod, s, body, screen):
    k = 1 if s == "L" else -1
    centre = grip(j, s) + Vector((k * 0.02, -0.062, 0))
    kit.arm = True
    for offset, size, colour in ((0.0, (0.155, 0.022, 0.082), body), (-0.0125, (0.128, 0.006, 0.066), screen)):
        rounded_box(kit, "prop", centre + Vector((0, offset, 0)), size, colour, f"Hand{s}", lod=max(lod, 1), soft=0.35)
    kit.arm = False


def number_badge(kit, T, c, role, z, radius, side, lod, x=0.0, lift=0.018):
    """The role's shape with its number on it: a plate on the chest or back (never colour alone)."""
    n = {1: 16, 2: 3, 3: 4, 4: 4, 5: 6, 6: 5, 7: 10, 8: 16}[role]
    if lod and role in (1,):
        n = 10
    turn = {2: 90, 3: 45, 4: 90, 5: 0, 6: 90, 7: 90}.get(role, 90)
    shape = []
    for i in range(n):
        a = math.radians(turn) + TAU * i / n
        k = 1.0
        if role == 2:
            k = 1.28
        if role == 3:
            k = 1.12
        if role == 4:
            k = 1.18
        if role == 7:
            k = 1.28 if i % 2 == 0 else 0.80
        shape.append((k * math.cos(a), k * math.sin(a)))
    if lod < 2 and role in (2, 3, 4):   # edge midpoints, so that long edges follow the chest instead of sinking into it
        shape = [q for i, a in enumerate(shape) for q in (a, ((a[0] + shape[(i + 1) % n][0]) / 2, (a[1] + shape[(i + 1) % n][1]) / 2))]
        n = len(shape)
    if role == 8:          # a heart
        shape = []
        for i in range(n):
            t = TAU * i / n
            shape.append((1.20 * math.sin(t) ** 3, 1.20 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 16 + 0.12))

    def at(px, pz, l):
        return T.on(x + (-px if side > 0 else px), z + pz, l, side)

    def plate(scale, colour, l, rings):
        fractions = [1.0 * (i + 1) / rings for i in range(rings)]
        verts = [at(0, 0, l)]
        for f in fractions:
            verts += [at(px * radius * scale * f, pz * radius * scale * f, l) for px, pz in shape]
        faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
        for r in range(rings - 1):
            a, b = 1 + r * n, 1 + (r + 1) * n
            faces += [(a + i, b + i, b + (i + 1) % n, a + (i + 1) % n) for i in range(n)]
        kit.add("body", verts, faces, colour, T.weight(z), outward=T.outward)

    if lod < 2:
        plate(1.20, c["rim"], lift, 3 if lod == 0 else 2)
    plate(1.0, c["plate"], lift + 0.006, 3 if lod == 0 else 2)
    digits = {1: ["0.55,3.1 1.2,4 1.2,0", "0.35,0 2,0"], 2: ["0,3 0.4,4 1.6,4 2,3 1.8,2.2 0,0 2,0"],
              3: ["0,4 1.6,4 2,3.1 1.4,2.1 2,1 1.6,0 0,0", "0.6,2.1 1.4,2.1"], 4: ["1.5,0 1.5,4 0,1.3 2,1.3"],
              5: ["2,4 0.1,4 0,2.3 1.5,2.4 2,1.3 1.6,0.1 0,0"], 6: ["1.7,4 0.6,3.2 0,1.6 0.2,0.2 1,0 1.8,0.3 2,1.3 1.5,2.1 0.1,1.8"],
              7: ["0,4 2,4 0.7,0"], 8: ["1,2.15 0.2,2.7 0.3,3.7 1,4 1.7,3.7 1.8,2.7 1,2.15 0,1.3 0.2,0.2 1,0 1.8,0.2 2,1.3 1,2.15"]}
    size = radius * (1.02 if role not in (2,) else 0.80)
    unit = size / 4.0
    drop = -0.16 * radius if role == 2 else 0.06 * radius if role == 8 else 0.0
    width = radius * 0.20
    for text in digits[role]:
        pts = [tuple(float(v) for v in p.split(",")) for p in text.split()]
        pts = [((px - 1.0) * unit * 1.15, (pz - 2.0) * unit + drop) for px, pz in pts]
        for (ax, az), (bx, bz) in zip(pts, pts[1:]):
            length = math.hypot(bx - ax, bz - az) or 1.0
            tx, tz = (bx - ax) / length, (bz - az) / length
            nx, nz = -tz * width / 2, tx * width / 2
            ax2, az2, bx2, bz2 = ax - tx * width * 0.4, az - tz * width * 0.4, bx + tx * width * 0.4, bz + tz * width * 0.4
            quad = [at(ax2 - nx, az2 - nz, lift + 0.011), at(bx2 - nx, bz2 - nz, lift + 0.011), at(bx2 + nx, bz2 + nz, lift + 0.011), at(ax2 + nx, az2 + nz, lift + 0.011)]
            kit.add("body", quad, [(0, 1, 2, 3)], c["digit"], T.weight(z), outward=T.outward)


# ------------------------------------------------------------------ trousers
def trouser_details(kit, T, spec, c, lod):
    """Pocket openings in front and patch pockets behind, on the part of the torso loft that is trousers."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    for k in (-1, 1):
        ribbon(kit, T, [(k * hip * 0.30, 0.454 * h), (k * hip * 0.52, 0.440 * h), (k * hip * 0.78, 0.428 * h)], 0.010 * u, c["legtrim"], lift=0.006, step=0.2)
        patch(kit, T, k * hip * 0.18, k * hip * 0.68, 0.421 * h, 0.449 * h, c["legtrim"], lift=0.006, side=1)
    if "belted" in spec:
        band(kit, T, 0.458 * h, 0.474 * h, c[spec["belted"]], 0.009, SEG[lod]["torso"])
        patch(kit, T, -0.022 * u, 0.022 * u, 0.456 * h, 0.476 * h, c["brass"], lift=0.022)


# ------------------------------------------------------------------ entry
def build(body, joints, spec, c, lod, bones, pose, clips):
    shapes = g.poses(joints, bones, pose, clips)
    seats = {}
    u = spec["h"] / 1.75
    for name in ("pose_sit", "pose_sleep"):
        seat = shapes[name]
        seat.__class__ = SeatPose
        x = spec["torso"][0] * u * 0.62
        hands = spec.get("hands", {})
        right = hands.get("R", (-x, -0.245 * u, 0.135 * u))
        left = hands.get("L", (x, -0.245 * u, 0.135 * u))
        seats[name] = (seat, seat.reaching(joints, "L", seat.joint + Vector(left)).reaching(joints, "R", seat.joint + Vector(right)))
    kit = g.Kit(body, seats)
    head = Head(spec, joints)
    T = Torso(spec, joints, lod)
    kit.torso = True
    torso_loft(kit, T, spec, c, lod)
    spec["clothes"](kit, T, spec, c, joints, lod)
    if lod == 0 and spec.get("pockets", True):
        trouser_details(kit, T, spec, c, lod)
    kit.torso = False
    head_shape(kit, spec, c, head, joints, lod)
    arms_and_hands(kit, spec, c, joints, lod)
    legs(kit, spec, c, joints, lod)
    shoes(kit, spec, c, joints, lod)
    if "head_extra" in spec:
        spec["head_extra"](kit, c, head, lod)
    if "glasses" in spec:
        glasses(kit, c, head, lod, spec["glasses"])
    if lod == 0:
        g.faces(kit, c, head, lashes=spec.get("lashes", False), brow=spec.get("brow", 1.0), eye=spec.get("eye", 1.0))
    if lod == 2:      # the far level has no face groups: two dots keep the figure from going blank
        for k in (-1, 1):
            fan(kit, "body", head, oval(k * head.face["eye_u"], head.face["eye_v"], 0.016, 0.017, 5), c["pupil"], 0.008, 0.012)
    spec["hair_a"](kit, c, "hair_a", head, lod)
    spec["hair_b"](kit, c, "hair_b", head, lod)
    if "prop" in spec:
        spec["prop"](kit, T, spec, c, joints, head, lod)
    body.shapes = kit.shapes
