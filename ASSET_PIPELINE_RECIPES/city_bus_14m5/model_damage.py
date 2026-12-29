"""Damage states of a bus: scuffs and a first crack (light), dents, buckled panels and cracked glass (heavy), scorch, a smashed
windscreen and a hanging bumper (wrecked).

Every state is one extra part per bus (damage_light, damage_heavy, damage_wrecked) plus replacement bumpers (damage_heavy_bumper_rear,
damage_wrecked_bumper_front: the bumper's own part is hidden while the replacement shows).  The parts are exported with the model and
hidden by default; BusDamageView.cs shows them cumulatively.  They sit on the outside of the lower body and the glass, so they stay with
the body when the roof is taken off.  Own geometry and palette cells only: no new colours, so the palette atlas is unchanged.

model() calls build() last, before the livery and the coach lift; make.py keeps these parts out of the occlusion and culling trees, so
the undamaged parts come out exactly as they did without them.
"""
import math
import random
import zlib

from mathutils import Vector

import kit
from kit import State
from layout import AXLES, D, FINISH, HALF_L, HALF_W, R2, V, WINDOW_Y, WINDOWS, WINDSCREEN
from model_shell import OUTER

STATES = ("light", "heavy", "wrecked")
BODY = ("damage_light", "damage_heavy", "damage_wrecked")
BUMPERS = {"damage_heavy_bumper_rear": "bumper_rear", "damage_wrecked_bumper_front": "bumper_front"}   # replacement -> the part it hides
NAMES = BODY + tuple(BUMPERS)
F = HALF_L
LOW, HIGH = 0.46, 1.08                       # the height band of the lower body panels (below the window sill, above the skirt)


def state_of(name):
    """0-based index of the state a damage part belongs to."""
    return next(i for i, s in enumerate(STATES) if name.startswith("damage_" + s))


# ------------------------------------------------------------------ surface helpers
def _frame(wall, c, y, out):
    (x, z), n = OUTER.point(OUTER.s(wall, c), out)
    return Vector((x, y, z)), Vector((n[0], 0.0, n[1]))


def clear(wall, c, half):
    """False where a patch on a side wall would hang over a wheel arch or a door opening."""
    if wall not in ("right", "left"):
        return True
    for z in AXLES.values():
        if abs(c - z) < 0.72 + half:
            return False
    if wall == "right":
        for door in D["doors"]:
            if abs(c - door["z"]) < door["width"] / 2 + 0.16 + half:
                return False
    return True


def solid(ring, normal, thickness):
    """A closed slab: the outline `ring` (3D points on a surface, star-shaped about its mean) pushed out along `normal`.  (verts, faces)"""
    n = len(ring)
    verts = list(ring) + [p + normal * thickness for p in ring]
    faces = [[n + (i + 1) % n, n + i, i, (i + 1) % n] for i in range(n)]
    if n > 4:
        mid = sum(ring, Vector()) / n
        verts += [mid, mid + normal * thickness]
        a, b = 2 * n, 2 * n + 1
        faces += [[b, n + i, n + (i + 1) % n] for i in range(n)] + [[a, (i + 1) % n, i] for i in range(n)]
    else:
        faces += [list(range(n, 2 * n)), list(range(n))[::-1]]
    return verts, faces


class Skin:
    """Draws onto one damage part, in wall coordinates: wall (front, rear, right, left), c along the wall, y up."""

    def __init__(self, part):
        self.part = part

    def _add(self, ring, normal, thickness, colour):
        verts, faces = solid(ring, normal, thickness)
        self.part.add(verts, faces, colour, solid=True)

    def blob(self, wall, c, y, rx, ry, out, thickness, colour, rnd, sides=7, tilt=0.0):
        """An irregular patch (scorch, a dent, a scuff)."""
        sides = sides if State.lod == 0 else max(5, sides - 2)
        ring, normal = [], None
        cos, sin = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
        jitter = [0.78 + 0.34 * rnd.random() for _ in range(sides)]
        for i in range(sides):
            a = 2 * math.pi * i / sides
            u, v = rx * jitter[i] * math.cos(a), ry * jitter[i] * math.sin(a)
            p, normal = _frame(wall, c + u * cos - v * sin, y + u * sin + v * cos, out)
            ring.append(p)
        self._add(ring, normal, thickness, colour)

    def line(self, wall, c0, y0, c1, y1, width, out, thickness, colour):
        """A straight stroke between two wall points (a crack, a scratch)."""
        a, n = _frame(wall, c0, y0, out)
        b, _ = _frame(wall, c1, y1, out)
        along = b - a
        if along.length < 1e-4:
            return
        side = n.cross(along).normalized() * (width / 2)
        ring = [a - side, b - side, b + side, a + side]
        if not FINISH:
            return self._add(ring, n, thickness, colour)
        # only the faces that are seen: the outer one, and on glass also the one seen from inside the cabin
        for lift, facing in ((thickness, 1.0),) + (((0.0, -1.0),) if out < 0 else ()):
            self.part.add([p + n * lift for p in ring], [[0, 1, 2, 3]], colour, solid=False, hint=lambda c, m=n * facing: tuple(m))

    def ridge(self, wall, c0, y0, c1, y1, width, height, out, colour):
        """A buckled seam: a low ridge along a line."""
        a, n = _frame(wall, c0, y0, out)
        b, _ = _frame(wall, c1, y1, out)
        along = b - a
        side = n.cross(along).normalized() * (width / 2)
        crest = n * height
        verts = [a - side, b - side, b + side, a + side, a - side * 0.25 + crest, b - side * 0.25 + crest, b + side * 0.25 + crest, a + side * 0.25 + crest]
        faces = [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]
        self.part.add(verts, faces, colour, solid=True)

    def star(self, wall, c, y, radius, rnd, branches, out, width=0.011, colour="ink", extent=(1.0, 1.0)):
        """A crack that starts at (c, y): rays of uneven length with a broken ring across them."""
        count = branches if State.lod == 0 else max(4, branches // 2)
        base = [2 * math.pi * (i + rnd.random() * 0.5) / branches for i in range(branches)]
        reach = [radius * (0.55 + 0.7 * rnd.random()) for _ in range(branches)]
        keep = set(range(0, branches, max(1, branches // count)))
        for i, (a, r) in enumerate(zip(base, reach)):
            if i not in keep:
                continue
            e = (math.cos(a) * extent[0], math.sin(a) * extent[1])
            self.line(wall, c, y, c + e[0] * r, y + e[1] * r, width, out, 0.006, colour)
            if State.lod == 0 and i % 2 == 0:                    # a fork near the tip
                f = a + 0.5
                self.line(wall, c + e[0] * r * 0.7, y + e[1] * r * 0.7, c + math.cos(f) * extent[0] * r * 1.05, y + math.sin(f) * extent[1] * r * 1.05,
                          width * 0.8, out, 0.006, colour)
        if State.lod == 0:
            for i in range(0, branches - 1, 2):                  # the ring joins every second pair
                ra, rb = reach[i] * 0.45, reach[i + 1] * 0.45
                self.line(wall, c + math.cos(base[i]) * extent[0] * ra, y + math.sin(base[i]) * extent[1] * ra,
                          c + math.cos(base[i + 1]) * extent[0] * rb, y + math.sin(base[i + 1]) * extent[1] * rb, width * 0.8, out, 0.006, colour)


# ------------------------------------------------------------------ where things go
def side_spots(wall, rnd, count, half, low=LOW, high=HIGH):
    """z positions on a side wall that are clear of arches and doors, spread along the body."""
    lo, hi = -HALF_L + 0.9, HALF_L - 0.9
    spots, tries = [], 0
    while len(spots) < count and tries < 400:
        tries += 1
        c = lo + (hi - lo) * rnd.random()
        if clear(wall, c, min(half, 0.3)) and all(abs(c - o) > half * 1.2 for o, _ in spots):
            spots.append((c, low + (high - low) * rnd.random()))
    return sorted(spots)


def glass_spans(side):
    """The side windows as (centre z, half length), skipping the narrow ones."""
    return [((z0 + z1) / 2, (z1 - z0) / 2) for z0, z1 in WINDOWS[side] if z1 - z0 > 0.7]


# ------------------------------------------------------------------ the three states
def light(part, rnd):
    skin = Skin(part)
    for c, y in side_spots("right", rnd, 3, 0.6):                       # long scrapes: bare metal with a dark rim
        length = 0.6 + 0.6 * rnd.random()
        slope = (rnd.random() - 0.5) * 0.12
        skin.line("right", c - length / 2, y, c + length / 2, y + slope, 0.06, 0.004, 0.006, "ink")
        skin.line("right", c - length / 2 + 0.05, y + 0.015, c + length / 2 - 0.08, y + slope + 0.015, 0.028, 0.004, 0.009, "metal")
    for c, y in side_spots("right", rnd, 3, 0.3):                       # shallow dents
        skin.blob("right", c, y, 0.24, 0.15, 0.002, 0.010, "slate", rnd, tilt=rnd.random() * 30)
    for c, y in side_spots("left", rnd, 2, 0.6):
        skin.line("left", c - 0.4, y, c + 0.4, y + 0.03, 0.06, 0.004, 0.006, "ink")
        skin.line("left", c - 0.35, y + 0.015, c + 0.3, y + 0.04, 0.028, 0.004, 0.009, "metal")
    for c, y in side_spots("left", rnd, 2, 0.3):
        skin.blob("left", c, y, 0.22, 0.14, 0.002, 0.010, "slate", rnd, tilt=rnd.random() * 30)
    skin.blob("front", 0.62, 0.99, 0.22, 0.045, 0.004, 0.008, "ink", rnd)          # a scuff under the windscreen
    skin.star("front", 0.86, 1.30 + 0.0, 0.10, rnd, 5, -0.0445, extent=(1.0, 1.0))   # a first chip in the windscreen
    spans = glass_spans("right")
    if spans:
        c, half = spans[len(spans) // 2]
        skin.star("right", c + 0.1 * half, 1.70, 0.16, rnd, 6, -0.040)


def heavy(part, rnd):
    skin = Skin(part)
    for c, y in side_spots("right", rnd, 4, 0.40, 0.55, 1.0):           # dents with a buckled seam through them
        skin.blob("right", c, y, 0.38, 0.25, 0.003, 0.016, "slate_dark", rnd, tilt=rnd.random() * 40 - 20)
        skin.ridge("right", c - 0.20, y - 0.04, c + 0.22, y + 0.08, 0.09, 0.035, 0.012, "metal_dark")
    for c, y in side_spots("left", rnd, 4, 0.40, 0.55, 1.0):
        skin.blob("left", c, y, 0.36, 0.24, 0.003, 0.016, "slate_dark", rnd, tilt=rnd.random() * 40 - 20)
        skin.ridge("left", c - 0.20, y - 0.04, c + 0.22, y + 0.08, 0.09, 0.035, 0.012, "metal_dark")
    for c, y in side_spots("left", rnd, 3, 0.6):
        length = 0.7 + 0.7 * rnd.random()
        skin.line("left", c - length / 2, y, c + length / 2, y + 0.05, 0.07, 0.004, 0.006, "ink")
        skin.line("left", c - length / 2, y + 0.02, c + length / 2 - 0.1, y + 0.07, 0.03, 0.004, 0.009, "metal")
    skin.blob("front", -0.60, 1.00, 0.30, 0.05, 0.004, 0.01, "ink", rnd)
    skin.star("front", 0.55, 1.62, 0.52, rnd, 9, -0.0445, extent=(1.25, 1.0))      # the windscreen's big crack, on the passenger side
    skin.star("front", -0.95, 2.28, 0.20, rnd, 6, -0.0445)
    for side in ("right", "left"):                                       # cracked side windows
        for k, (c, half) in enumerate(glass_spans(side)[::2]):
            skin.star(side, c + 0.2 * half * (1 if k % 2 else -1), 1.65 + 0.25 * rnd.random(), 0.30, rnd, 7, -0.040, extent=(1.0, 0.8))
    skin.blob("rear", 0.45, 0.55, 0.28, 0.14, 0.004, 0.014, "slate_dark", rnd)


def wrecked(part, rnd):
    skin = Skin(part)
    for c, y in side_spots("right", rnd, 4, 0.5, 0.50, 0.90):            # scorch along the flank
        skin.blob("right", c, y, 0.75, 0.30, 0.022, 0.004, "ink", rnd, sides=8, tilt=rnd.random() * 20 - 10)
    for c, y in side_spots("left", rnd, 3, 0.5, 0.50, 0.90):
        skin.blob("left", c, y, 0.70, 0.28, 0.022, 0.004, "ink", rnd, sides=8)
    for c, y in side_spots("right", rnd, 2, 0.5, 0.6, 1.0):             # crumpled panels over the dents
        skin.ridge("right", c - 0.3, y + 0.10, c + 0.3, y - 0.12, 0.10, 0.05, 0.016, "metal_dark")
        skin.ridge("right", c - 0.25, y - 0.12, c + 0.25, y + 0.14, 0.09, 0.04, 0.016, "metal")
    for c, y in side_spots("left", rnd, 2, 0.5, 0.6, 1.0):
        skin.ridge("left", c - 0.3, y + 0.08, c + 0.3, y - 0.14, 0.10, 0.05, 0.016, "metal_dark")
    # the front end: scorched, crumpled, the left headlamp smashed
    skin.blob("front", 0.0, 0.93, 0.50, 0.20, 0.005, 0.012, "ink", rnd, sides=8)
    skin.ridge("front", -0.45, 0.78, 0.40, 0.88, 0.07, 0.05, 0.02, "metal_dark")
    skin.ridge("front", -0.35, 0.99, 0.45, 0.96, 0.06, 0.04, 0.02, "metal_dark")
    skin.blob("front", -1.00, 0.70, 0.17, 0.12, 0.004, 0.010, "ink", rnd)
    skin.blob("front", 0.78, 0.84, 0.23, 0.13, 0.046, 0.012, "ink", rnd, sides=6)   # the right lens, black with a crack through it
    skin.line("front", 0.62, 0.74, 0.92, 0.95, 0.012, 0.050, 0.007, "metal")
    # the windscreen: a hole at the passenger corner and cracks all over
    skin.blob("front", 0.70, 1.28, 0.34, 0.20, -0.0445, 0.007, "ink", rnd, sides=8)
    skin.star("front", 0.10, 1.80, 0.58, rnd, 11, -0.0445, extent=(1.3, 0.9))
    skin.star("front", -0.78, 1.55, 0.28, rnd, 7, -0.0445)
    for side in ("right", "left"):                                       # every side window cracked, one holed
        spans = glass_spans(side)
        for k, (c, half) in enumerate(spans):
            skin.star(side, c, 1.62 + 0.2 * rnd.random(), 0.34, rnd, 8, -0.040, extent=(1.0, 0.8))
            if k == 1:
                skin.blob(side, c + 0.2 * half, 1.9, 0.22, 0.17, -0.040, 0.006, "ink", rnd, sides=7)
    skin.blob("rear", 0.0, 1.05, 0.62, 0.30, 0.030 if R2 else 0.004, 0.012, "ink", rnd, sides=8)    # smoke from the engine
    skin.blob("rear", -0.95, 0.52, 0.22, 0.12, 0.004, 0.010, "slate_dark", rnd)


def bumper(part, rear, droop, sag_from=0.25):
    """The bumper as bumpers() builds it, with the kerb-side end let down.  Nothing leaves the original's volume sideways."""
    from model_outside import sweep
    if FINISH:
        import model_city
        model_city.bumper(part, rear)
        return sag(part, rear, droop, sag_from)
    mid = OUTER.rear_mid if rear else 0.0
    n = 5 if State.lod == 0 else 3
    corner = OUTER.r * math.asin(min(1.0, (V["bumper_corner"] - OUTER.a) / OUTER.r))
    offsets = [-(OUTER.a + corner * k / n) for k in range(n, 0, -1)] + [-OUTER.a, 0.0, OUTER.a] + [OUTER.a + corner * k / n for k in range(1, n + 1)]
    values = [mid + o for o in offsets]
    section = [(-0.03, 0.31), (0.035, 0.30), (0.066, 0.35), (0.066, 0.60), (0.035, 0.655), (-0.03, 0.645)]
    sweep(part, values, section, "rubber")
    if State.lod == 0:
        sweep(part, values, [(0.060, 0.455), (0.074, 0.465), (0.074, 0.505), (0.060, 0.515)], "metal")
    sag(part, rear, droop, sag_from)


def sag(part, rear, droop, sag_from):
    reach = V["bumper_corner"]
    for v in part.verts:
        k = (abs(v.x) - sag_from) / max(0.01, reach - sag_from) if v.x * (1 if not rear else -1) > 0 else 0.0     # the kerb side (+x on the front, mirrored behind)
        k = max(0.0, min(1.0, k))
        k = k * k * (3 - 2 * k)
        v.y -= droop * k
        v.z += (-1 if not rear else 1) * 0.35 * droop * k                                   # it swings in a little as it drops


def build(parts):
    rnd = random.Random(zlib.crc32(V.get("damage_seed", V["asset"]).encode()))
    # the same numbers are drawn at every level of detail, so the three levels show the same damage
    light(parts["damage_light"], rnd)
    heavy(parts["damage_heavy"], rnd)
    wrecked(parts["damage_wrecked"], rnd)
    bumper(parts["damage_heavy_bumper_rear"], True, 0.11)
    bumper(parts["damage_wrecked_bumper_front"], False, 0.24)
