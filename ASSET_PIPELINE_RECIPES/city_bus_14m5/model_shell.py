"""Body shell, interior lining, glazing, window frames and doors."""
import math

from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

import kit
from kit import State, T, rounded_rect
from layout import (ARCH_R, AXLES, BELLY, CEIL, D, FINISH, FLOOR, HALF_L, HALF_W, HATCH, IN_L, IN_W, LIFT, REAR_WINDOW, ROOF,
                    V, WHEEL_R, WINDOW_Y, WINDOWS, WINDSCREEN)

DOOR_TOP = FLOOR + D["doorHeight"]
RIM = 0.20                       # radius of the rounded roof edge
COVE_Y, COVE_IN = 2.55, 0.14     # soft corner between wall and ceiling inside


class Outline:
    """A rounded rectangle in plan view, measured by arc length from the front centre, kerb side first."""

    def __init__(self, w, l, r):
        self.w, self.l, self.r = w, l, r
        self.a, self.b, self.q = w - r, l - r, r * math.pi / 2
        self.right0 = self.a + self.q
        self.rear0 = self.right0 + 2 * self.b + self.q
        self.rear_mid = self.rear0 + self.a
        self.left0 = self.rear0 + 2 * self.a + self.q
        self.total = self.left0 + 2 * self.b + self.q + self.a

    def breaks(self, corner_steps):
        out = [0.0, self.a, self.right0, self.right0 + 2 * self.b, self.rear0, self.rear0 + 2 * self.a, self.left0,
               self.left0 + 2 * self.b, self.total - self.a, self.total]
        for start in (self.a, self.right0 + 2 * self.b, self.rear0 + 2 * self.a, self.left0 + 2 * self.b):
            out += [start + self.q * k / corner_steps for k in range(1, corner_steps)]
        return out

    def point(self, s, out=0.0):
        """(x, z) at arc length s, pushed `out` metres along the outward normal; also the normal."""
        s %= self.total
        a, b, q, r = self.a, self.b, self.q, self.r

        def arc(cx, cz, angle):
            n = (math.cos(angle), math.sin(angle))
            return (cx + n[0] * (r + out), cz + n[1] * (r + out)), n

        if s <= a:
            p, n = (s, self.l + out), (0.0, 1.0)
        elif s <= self.right0:
            p, n = arc(a, b, math.pi / 2 - (s - a) / r)
        elif s <= self.right0 + 2 * b:
            p, n = (self.w + out, b - (s - self.right0)), (1.0, 0.0)
        elif s <= self.rear0:
            p, n = arc(a, -b, -(s - self.right0 - 2 * b) / r)
        elif s <= self.rear0 + 2 * a:
            p, n = (a - (s - self.rear0), -self.l - out), (0.0, -1.0)
        elif s <= self.left0:
            p, n = arc(-a, -b, -math.pi / 2 - (s - self.rear0 - 2 * a) / r)
        elif s <= self.left0 + 2 * b:
            p, n = (-self.w - out, -b + (s - self.left0)), (-1.0, 0.0)
        elif s <= self.total - a:
            p, n = arc(-a, b, math.pi - (s - self.left0 - 2 * b) / r)
        else:
            p, n = (-(self.total - s), self.l + out), (0.0, 1.0)
        return p, n

    def s(self, wall, c):
        """Arc length of a wall coordinate: c is x on the front and rear walls, z on the side walls."""
        a, b, r = self.a, self.b, self.r
        if wall in ("front", "rear"):
            k = abs(c)
            d = k if k <= a else a + r * math.asin(min(1.0, (k - a) / r))
            if wall == "front":
                return d if c >= 0 else self.total - d
            return self.rear_mid - d if c >= 0 else self.rear_mid + d
        over = abs(c) - b
        bend = r * math.asin(min(1.0, over / r)) if over > 0 else 0.0
        if wall == "right":
            if over <= 0:
                return self.right0 + (b - c)
            return self.right0 - bend if c > 0 else self.right0 + 2 * b + bend
        if over <= 0:
            return self.left0 + (c + b)
        return self.left0 - bend if c < 0 else self.left0 + 2 * b + bend

    def at(self, wall, c, y, out=0.0):
        (x, z), _ = self.point(self.s(wall, c), out)
        return Vector((x, y, z))


OUTER = Outline(HALF_W, HALF_L, 0.36)
INNER = Outline(IN_W, IN_L, 0.18)


def openings():
    """(wall, c0, c1, y0, y1, kind) for every hole in the walls."""
    out = [(side, z0, z1, WINDOW_Y[0], WINDOW_Y[1], "window") for side in WINDOWS for z0, z1 in WINDOWS[side]]
    out += [("right", d["z"] - d["width"] / 2, d["z"] + d["width"] / 2, FLOOR, DOOR_TOP, "door") for d in D["doors"]]
    out.append(("front", -WINDSCREEN[0], WINDSCREEN[0], WINDSCREEN[1], WINDSCREEN[2], "screen"))
    out.append(("rear", -REAR_WINDOW[0], REAR_WINDOW[0], REAR_WINDOW[1], REAR_WINDOW[2], "screen"))
    return out


def s_spans(outline, wall, c0, c1):
    """The arc-length intervals of a wall opening (two for the windscreen, which crosses s = 0)."""
    a, b = outline.s(wall, c0), outline.s(wall, c1)
    if wall == "front":
        return [(a, outline.total), (0.0, b)]
    return [(min(a, b), max(a, b))]


def breakpoints(outline, extra, corner_steps):
    values = outline.breaks(corner_steps) + extra
    for wall, c0, c1, _, _, _ in openings():
        for lo, hi in s_spans(outline, wall, c0, c1):
            values += [lo, hi]
    values.sort()
    out = [values[0]]
    for v in values[1:]:
        if v - out[-1] > 0.004:
            out.append(v)
    out[0], out[-1] = 0.0, outline.total
    return out


def arch_floor(outline, s):
    """Height the lower wall starts at: the wheel arches bite into it."""
    (x, z), n = outline.point(s)
    y = BELLY
    if abs(n[0]) > 0.99:
        for axle in AXLES.values():
            d = abs(z - axle)
            if d < ARCH_R:
                y = max(y, WHEEL_R + math.sqrt(ARCH_R * ARCH_R - d * d) - LIFT)     # the body rises by LIFT later
    return y


def wall_grid(outline, s_values, y_values, holes, paint, inward=False, floor=None, splits=()):
    """Quads of a wall following an outline, skipping the holes.  paint(s, y) -> (part, colour, ao function).

    Rows of one column are merged while they share colour; `splits` are the heights that must stay.
    """
    middles = [(a + b) / 2 for a, b in zip(s_values, s_values[1:])]
    edges = [set(), ]
    edges = [{v for h0, h1, v0, v1 in holes if h0 <= m <= h1 for v in (v0, v1)} for m in middles]
    for i in range(len(s_values) - 1):
        s0, s1 = s_values[i], s_values[i + 1]
        sm = middles[i]
        (p0, n0), (p1, n1), (_, nm) = outline.point(s0), outline.point(s1), outline.point(sm)
        keep = set(splits) | edges[i] | edges[i - 1] | edges[(i + 1) % len(middles)] | {y_values[0], y_values[-1]}
        rows = sorted(v for v in keep if y_values[0] - 1e-6 <= v <= y_values[-1] + 1e-6)
        low0 = floor(outline, s0) if floor else None
        low1 = floor(outline, s1) if floor else None
        for y0, y1 in zip(rows, rows[1:]):
            ym = (y0 + y1) / 2
            if any(h0 <= sm <= h1 and v0 <= ym <= v1 for h0, h1, v0, v1 in holes):
                continue
            b0, b1 = (y0, y0) if floor is None else (min(y1, max(y0, low0)), min(y1, max(y0, low1)))
            if b0 >= y1 - 1e-6 and b1 >= y1 - 1e-6:
                continue
            verts = [(p0[0], b0, p0[1]), (p1[0], b1, p1[1])]
            if b1 < y1 - 1e-6:
                verts.append((p1[0], y1, p1[1]))
            if b0 < y1 - 1e-6:
                verts.append((p0[0], y1, p0[1]))
            part, colour, ao = paint(sm, ym)
            sign = -1.0 if inward else 1.0
            part.add(verts, [list(range(len(verts)))], colour, solid=False,
                     hint=lambda c, n=nm, s=sign: (n[0] * s, 0, n[1] * s), ao=ao)


def cap(part, points, hole, y, colour, up, ao=None):
    """A flat lid inside a closed outline, with one rectangular hole."""
    verts = [Vector(p) for p in points]
    n = len(verts)
    edges = [(i, (i + 1) % n) for i in range(n)]
    x0, x1, z0, z1 = hole
    base = len(verts)
    verts += [Vector((x0, z0)), Vector((x1, z0)), Vector((x1, z1)), Vector((x0, z1))]
    edges += [(base + i, base + (i + 1) % 4) for i in range(4)]
    out_v, _, out_f, *_ = delaunay_2d_cdt(verts, edges, [], 0, 1e-6)

    def inside(q):
        hit = False
        for i in range(n):
            a, b = verts[i], verts[(i + 1) % n]
            if (a.y > q.y) != (b.y > q.y) and q.x < a.x + (q.y - a.y) / (b.y - a.y) * (b.x - a.x):
                hit = not hit
        return hit

    faces = []
    for f in out_f:
        c = sum((out_v[i] for i in f), Vector((0, 0))) / len(f)
        if inside(c) and not (x0 < c.x < x1 and z0 < c.y < z1):
            faces.append(f)
    part.add([(v.x, y, v.y) for v in out_v], faces, colour, solid=False, hint=lambda c: (0, 1 if up else -1, 0), ao=ao)


def hatch_rect():
    h = HATCH
    return (h["x"] - h["size"] / 2, h["x"] + h["size"] / 2, h["z"] - h["size"] / 2, h["z"] + h["size"] / 2)


def shell(parts):
    lower, stripe, upper, band = (parts[n] for n in ("body_lower", "body_stripe", "body_upper", "body_window_band"))
    corner = 5 if State.lod == 0 else 3 if State.lod == 1 else 2
    extra = [OUTER.s("front", c) for c in (-V["mask_front"], V["mask_front"])] + [OUTER.s("rear", c) for c in (-V["mask_rear"], V["mask_rear"])]
    for side in ("right", "left"):
        extra += [OUTER.s(side, c) for c in V["band_z"]]
    s_values = breakpoints(OUTER, extra, corner)
    arches = []
    for z in AXLES.values():
        n = 10 if State.lod == 0 else 6 if State.lod == 1 else 4
        for k in range(n + 1):
            c = z - ARCH_R * math.cos(math.pi * k / n)
            arches += [OUTER.s("right", c), OUTER.s("left", c)]
    skirt = breakpoints(OUTER, extra + arches, corner)
    y_values = [BELLY, FLOOR, 0.98, 1.10, 1.16, WINDOW_Y[0], 1.90, REAR_WINDOW[1], WINDOW_Y[1], 2.44, 2.45, DOOR_TOP, 2.52, ROOF - RIM]
    holes = [(lo, hi, y0, y1) for wall, c0, c1, y0, y1, _ in openings() for lo, hi in s_spans(OUTER, wall, c0, c1)]

    front_mask = OUTER.s("front", V["mask_front"])
    rear_off = OUTER.s("rear", -V["mask_rear"]) - OUTER.rear_mid

    def paint(s, y):
        (x, z), n = OUTER.point(s)
        black = False
        if s <= front_mask or s >= OUTER.total - front_mask:
            black = 1.10 < y < ROOF - RIM
        elif abs(s - OUTER.rear_mid) <= rear_off:
            black = 1.90 < y < 2.52
        elif abs(n[0]) > 0.3 and V["band_z"][0] <= z <= V["band_z"][1]:
            black = 1.16 < y < 2.44
        shade = None
        if y < 0.98:
            shade = lambda p: 0.80 + 0.20 * min(1.0, max(0.0, (p.y - 0.28) / 0.45))
        if black:
            return band, "ink", None
        if y < 0.98:
            return lower, "teal", shade
        if y < 1.10:
            return stripe, "amber", None
        return upper, "off_white", None

    wall_grid(OUTER, skirt, [v for v in y_values if v <= 0.98], holes, paint, floor=arch_floor, splits=(0.98,))
    wall_grid(OUTER, s_values, [v for v in y_values if v >= 0.98], holes, paint, splits=(0.98, 1.10, 1.16, 2.44, ROOF - RIM))

    # the wall seen from inside: hidden behind the lining, it closes the wall in the open-topped views
    sill = WINDOW_Y[0] - 0.004
    inner_s = breakpoints(INNER, [], 2)
    inner_holes = [(a, b, y0, y1) for wall, c0, c1, y0, y1, _ in openings() for a, b in s_spans(INNER, wall, c0, c1)]
    wall_grid(INNER, inner_s, [FLOOR - 0.02, sill], inner_holes, lambda s, y: (lower, "panel", None), inward=True)
    for s0, s1 in zip(inner_s, inner_s[1:]):
        middle = (s0 + s1) / 2
        (_, mz), n = INNER.point(middle)
        if n[0] > 0.9 and any(d["z"] - d["width"] / 2 <= mz <= d["z"] + d["width"] / 2 for d in D["doors"]):
            continue
        top = WINDSCREEN[1] - 0.004 if n[1] > 0.7 else sill                   # the windscreen starts lower than the windows
        ends = []
        for s in (s0, s1):
            (ix, iz), _ = INNER.point(s)
            (ox, oz), _ = OUTER.point(_matching(s))
            ends.append(((ix, top, iz), (ox, top, oz)))
        lower.add([ends[0][0], ends[1][0], ends[1][1], ends[0][1]], [[0, 1, 2, 3]], "amber", solid=False, hint=lambda c: (0, 1, 0))

    # rounded roof edge
    steps = 4 if State.lod == 0 else 2
    rings = [(ROOF - RIM + RIM * math.sin(a), -RIM * (1 - math.cos(a))) for a in (math.pi / 2 * k / steps for k in range(steps + 1))]
    for (y0, o0), (y1, o1) in zip(rings, rings[1:]):
        for s0, s1 in zip(s_values, s_values[1:]):
            (a, _), (b, _) = OUTER.point(s0, o0), OUTER.point(s1, o0)
            (c, _), (d, _) = OUTER.point(s1, o1), OUTER.point(s0, o1)
            _, n = OUTER.point((s0 + s1) / 2)
            upper.add([(a[0], y0, a[1]), (b[0], y0, b[1]), (c[0], y1, c[1]), (d[0], y1, d[1])], [[0, 1, 2, 3]], "off_white",
                      solid=False, hint=lambda q, n=n: (n[0], 1.0, n[1]))
    points = [OUTER.point(s, -RIM)[0] for s in s_values[:-1]]
    cap(upper, _dedupe(points), hatch_rect(), ROOF, "off_white", True, ao=lambda p: 0.86)

    # reveals: the thickness of the wall seen through every opening
    for wall, c0, c1, y0, y1, kind in openings():
        if kind != "door":
            reveal(band, wall, c0, c1, y0, y1, "rubber")
            continue
        for part, lo, hi in ((lower, y0, 0.98), (stripe, 0.98, 1.10), (upper, 1.10, y1)):
            reveal(part, wall, c0, c1, lo, hi, "teal_dark", bottom=False, top=hi == y1)

    # floor pan under the bus, open over the wheels
    lower.box((V["pan"][0], 0.06, V["pan"][1]), (0, 0.31, 0), "rubber", r=0)
    ends = [-V["pan_z"]] + [v for z in sorted(AXLES.values()) for v in (z - ARCH_R, z + ARCH_R)] + [V["pan_z"]]
    spans = [(a, b) for a, b in zip(ends[::2], ends[1::2]) if b - a > 0.4]      # no stub of pan between twin rear axles
    for z0, z1 in spans:
        for sx in (-1, 1):
            lower.box((0.34, 0.06, z1 - z0), (sx * V["pan_x"], 0.31, (z0 + z1) / 2), "rubber", r=0)


def _matching(s):
    """The outer arc length opposite an inner one: same straight or bend, same fraction along it."""
    inner, outer = INNER.breaks(1), OUTER.breaks(1)
    inner, outer = sorted(set(round(v, 6) for v in inner)), sorted(set(round(v, 6) for v in outer))
    for i in range(len(inner) - 1):
        if inner[i] - 1e-6 <= s <= inner[i + 1] + 1e-6:
            f = (s - inner[i]) / (inner[i + 1] - inner[i])
            return outer[i] + f * (outer[i + 1] - outer[i])
    return 0.0


def _dedupe(points):
    out = []
    for p in points:
        if not out or math.hypot(p[0] - out[-1][0], p[1] - out[-1][1]) > 0.003:
            out.append(p)
    if math.hypot(out[0][0] - out[-1][0], out[0][1] - out[-1][1]) <= 0.003:
        out.pop()
    return out


def reveal(part, wall, c0, c1, y0, y1, colour, bottom=True, top=True):
    n = 1 if wall in ("left", "right") else 8
    cs = [c0 + (c1 - c0) * k / n for k in range(n + 1)]
    if wall in ("front", "rear"):
        a = OUTER.a
        cs = sorted(set(cs + [v for v in (-a, a) if c0 < v < c1]))
    centre = OUTER.at(wall, (c0 + c1) / 2, (y0 + y1) / 2) if wall != "front" else Vector((0, (y0 + y1) / 2, HALF_L))

    def quad(p, q, r, s, toward):
        part.add([p, q, r, s], [[0, 1, 2, 3]], colour, solid=False, hint=toward)

    for u, v in zip(cs, cs[1:]):
        if bottom:
            quad(OUTER.at(wall, u, y0), OUTER.at(wall, v, y0), INNER.at(wall, v, y0), INNER.at(wall, u, y0), lambda c: (0, 1, 0))
        if top:
            quad(OUTER.at(wall, u, y1), OUTER.at(wall, v, y1), INNER.at(wall, v, y1), INNER.at(wall, u, y1), lambda c: (0, -1, 0))
    for c in (c0, c1):
        quad(OUTER.at(wall, c, y0), OUTER.at(wall, c, y1), INNER.at(wall, c, y1), INNER.at(wall, c, y0),
             lambda at, t=centre: (t.x - at.x if wall in ("front", "rear") else 0, 0, t.z - at.z if wall in ("left", "right") else 0))


def densify(points, k):
    out = []
    for i, p in enumerate(points):
        q = points[(i + 1) % len(points)]
        out += [(p[0] + (q[0] - p[0]) * j / k, p[1] + (q[1] - p[1]) * j / k) for j in range(k)]
    return out


def follow_bend(points, n, bend):
    """Break the top and bottom edges of a wide front frame where the wall turns the corner, so it never cuts inside."""
    out = []
    for i, p in enumerate(points):
        out.append(p)
        if i not in (2 * n + 1, 4 * n + 3):
            continue
        q = points[(i + 1) % len(points)]
        end = min(abs(p[0]), abs(q[0]))
        xs = [min(bend + 0.10, end - 0.012), min(bend, end - 0.024)]
        xs = xs + [0.0] + [-x for x in xs[::-1]]
        out += [(x, p[1]) for x in (xs if p[0] > 0 else xs[::-1])]
    return out


def frame(part, outline, wall, c0, c1, y0, y1, colour, out, lip, grow=0.035, shrink=0.03, radius=0.12, base=0.0, inward=False):
    """A raised frame with rounded inner corners around a rectangular opening."""
    n = 1 if inward else 2 if State.lod == 0 else 1
    k = 1 if wall in ("left", "right") else 3 if State.lod == 0 else 2
    outer = densify(rounded_rect(c0 - grow, c1 + grow, y0 - grow, y1 + grow, 0.05, n), k)
    inner = densify(rounded_rect(c0 + shrink, c1 - shrink, y0 + shrink, y1 - shrink, radius, n), k)
    if wall == "front":
        outer = follow_bend(rounded_rect(c0 - grow, c1 + grow, y0 - grow, y1 + grow, 0.05, n), n, outline.a)
        inner = follow_bend(rounded_rect(c0 + shrink, c1 - shrink, y0 + shrink, y1 - shrink, radius, n), n, outline.a)
    sign = -1.0 if inward else 1.0

    def place(p, d):
        v = outline.at(wall, p[0], p[1], sign * d)
        return (v.x, v.y, v.z)

    part.ring(outer, inner, base, base + out, colour, chamfer=lip, mapping=place)


def surround(part, wall, c0, c1, y0, y1, section, corner, steps=None):
    """One continuous mitred loop around a window: a cross-section swept along a single rounded rectangle.

    section: (offset outward from the opening edge, depth out of the wall, colour of the strip to the next point).
    A colour of None leaves that strip open.  Because every point of the loop is offset along the path's own normal,
    inner and outer edges can never cross, at the corners or where the front wall bends.
    """
    steps = steps or (6 if State.lod == 0 else 2)
    path = []                                               # (c, y, normal c, normal y), counter-clockwise
    for cx, cy, a0 in ((c1 - corner, y0 + corner, -90), (c1 - corner, y1 - corner, 0),
                       (c0 + corner, y1 - corner, 90), (c0 + corner, y0 + corner, 180)):
        for k in range(steps + 1):
            a = math.radians(a0 + 90 * k / steps)
            path.append((cx + corner * math.cos(a), cy + corner * math.sin(a), math.cos(a), math.sin(a)))
    if wall in ("front", "rear"):                           # the straight runs have to follow the bend of the wall
        a, r = OUTER.a, OUTER.r
        bends = [a + r * math.sin(math.radians(d)) for d in ((0, 8, 16, 24) if State.lod == 0 else (0, 20))]
        stops = sorted([-v for v in bends] + [0.0] + bends)
        out = []
        for i, p in enumerate(path):
            out.append(p)
            q = path[(i + 1) % len(path)]
            if abs(p[1] - q[1]) < 1e-6 and abs(p[0] - q[0]) > 0.01:
                between = [v for v in stops if min(p[0], q[0]) + 0.004 < v < max(p[0], q[0]) - 0.004]
                out += [(v, p[1], p[2], p[3]) for v in (between if q[0] > p[0] else between[::-1])]
        path = out
    n, m = len(path), len(section)
    verts = []
    for c, y, nc, ny in path:
        for off, depth, _ in section:
            v = OUTER.at(wall, c + nc * off, y + ny * off, depth)
            verts.append((v.x, v.y, v.z))
    faces, colours = [], []
    for i in range(n):
        j = (i + 1) % n
        for k in range(m):
            if section[k][2] is None:
                continue
            l = (k + 1) % m
            faces.append([i * m + k, j * m + k, j * m + l, i * m + l])
            colours.append(section[k][2])
    # orient every strip away from the middle of the section at its own station of the loop
    mid = [sum((Vector(verts[i * m + k]) for k in range(m)), Vector()) / m for i in range(n)]

    def hint(at):
        best = min(range(n), key=lambda i: ((mid[i] + mid[(i + 1) % n]) / 2 - at).length_squared)
        return at - (mid[best] + mid[(best + 1) % n]) / 2

    first = len(part.faces)
    part.add(verts, faces, colours[0], solid=False, hint=hint)
    for k, colour in enumerate(colours):
        part.colour[first + k] = colour


def glazing(parts):
    for side, sign in (("right", 1), ("left", -1)):
        glass = parts[f"glass_side_{side}"]
        for z0, z1 in WINDOWS[side]:
            glass.box((0.012, WINDOW_Y[1] - WINDOW_Y[0] + 0.04, z1 - z0 + 0.04), (sign * (HALF_W - 0.045), 1.80, (z0 + z1) / 2),
                      "glass", r=0, kind="glass")
    parts["glass_rear"].box((V["rear_glass"], 0.48, 0.012), (0, 2.22, -HALF_L + 0.05), "glass", r=0, kind="glass")
    wind = parts["glass_windscreen"]
    half, y0, y1 = WINDSCREEN
    n = 14 if State.lod == 0 else 6
    cs = [-half - 0.01 + (2 * half + 0.02) * i / n for i in range(n + 1)]
    for u, v in zip(cs, cs[1:]):
        for depth, facing in ((-0.044, 1.0), (-0.056, -1.0)):
            quad = [OUTER.at("front", u, y0 - 0.01, depth), OUTER.at("front", v, y0 - 0.01, depth),
                    OUTER.at("front", v, y1 + 0.01, depth), OUTER.at("front", u, y1 + 0.01, depth)]
            wind.add(quad, [[0, 1, 2, 3]], "glass", kind="glass", solid=False, hint=lambda c, f=facing: (0, 0, f))


def window_frames(parts):
    import model_city                                        # late: model_city draws on this module
    band, lining = parts["body_window_band"], parts["interior_lining"]
    side_seal = model_city.SIDE_SEAL if FINISH else [(0.045, -0.004, "metal"), (0.036, 0.030, "metal"), (0.008, 0.030, "rubber"), (0.002, -0.004, None)]
    bar_colour = "rubber" if FINISH else "metal"
    for side in ("right", "left"):
        for z0, z1 in WINDOWS[side]:
            surround(band, side, z0, z1, *WINDOW_Y, side_seal, 0.07 if FINISH else 0.09,
                     steps=2)        # at every level: a one-step corner would cut inside the square corner of the hole
            if State.lod < 2:
                if V.get("hopper", True):      # the bar of the hopper window: depth on a long row of panes
                    sx = 1 if side == "right" else -1
                    band.box((0.034, 0.034, z1 - z0 - 0.01), (sx * (HALF_W - 0.026), 2.07, (z0 + z1) / 2), bar_colour, r=0)
                    band.box((0.022, 0.034, 0.16), (sx * (HALF_W - 0.008), 2.035, (z0 + z1) / 2), "rubber", r=0)
                frame(lining, INNER, side, z0, z1, *WINDOW_Y, "slate", 0.014, 0.0, grow=0.035, shrink=0.032, radius=0.14, inward=True)
    half, y0, y1 = WINDSCREEN
    # corner radius 0.12: the rounded loop still covers the square corners of the hole (0.12 * sqrt 2 < 0.12 + 0.058)
    surround(band, "front", -half, half, y0, y1, model_city.SCREEN_SEAL if FINISH else
             [(0.058, -0.006, "metal"), (0.052, 0.024, "metal"), (0.038, 0.036, "metal"), (0.014, 0.036, "rubber"),
              (-0.004, 0.028, "rubber"), (-0.012, 0.010, "rubber"), (-0.012, -0.006, "rubber")], 0.12)
    half, y0, y1 = REAR_WINDOW
    surround(band, "rear", -half, half, y0, y1, model_city.REAR_SEAL if FINISH else
             [(0.048, -0.004, "metal"), (0.040, 0.018, "metal"), (0.006, 0.018, "metal"), (0.002, 0.006, "rubber"), (0.002, -0.004, None)], 0.11)
    if State.lod < 2:
        frame(lining, INNER, "rear", -half, half, REAR_WINDOW[1], y1, "slate", 0.012, 0.006, grow=0.035, shrink=0.03, radius=0.15, inward=True)


def lining(parts):
    part = parts["interior_lining"]
    corner = 2
    s_values = breakpoints(INNER, [], corner)
    y_values = [FLOOR, 0.50, 1.09, 1.15, WINDOW_Y[0], 1.90, REAR_WINDOW[1], WINDOW_Y[1], 2.45, DOOR_TOP, COVE_Y]
    y_values = sorted(set(y_values + [WINDSCREEN[1]]))
    holes = [(lo, hi, y0, y1) for wall, c0, c1, y0, y1, _ in openings() for lo, hi in s_spans(INNER, wall, c0, c1)]

    def shade(p):
        return 0.74 + 0.26 * min(1.0, max(0.0, (p.y - FLOOR) / 0.30))

    def paint(s, y):
        if FINISH and 1.15 <= y:
            (x, z), _ = INNER.point(s)
            if z > IN_L - (0.62 if x < 0 else 0.34) and abs(x) > WINDSCREEN[0] - 0.06:     # the whole pillar beside the driver
                return part, "slate", None
        if y < 0.50:
            return part, "slate_dark", shade
        if y < 1.09:
            return part, "panel", shade
        if y < 1.15:
            return part, "amber", None
        return part, "cream", None

    wall_grid(INNER, s_values, y_values, holes, paint, inward=True, splits=(0.50, 1.09, 1.15, COVE_Y))
    for s0, s1 in zip(s_values, s_values[1:]):                       # cove
        sm = (s0 + s1) / 2
        if any(lo <= sm <= hi and y1 > COVE_Y for lo, hi, y0, y1 in holes):
            continue
        (a, _), (b, _) = INNER.point(s0), INNER.point(s1)
        (c, _), (d, _) = INNER.point(s1, -COVE_IN), INNER.point(s0, -COVE_IN)
        _, n = INNER.point(sm)
        part.add([(a[0], COVE_Y, a[1]), (b[0], COVE_Y, b[1]), (c[0], CEIL, c[1]), (d[0], CEIL, d[1])], [[0, 1, 2, 3]], "off_white",
                 solid=False, hint=lambda q, n=n: (-n[0], -1.0, -n[1]), ao=lambda p: 0.86 if p.y < CEIL - 0.01 else 0.94)
    points = _dedupe([INNER.point(s, -COVE_IN)[0] for s in s_values[:-1]])
    cap(part, points, hatch_rect(), CEIL, "cream", False)

    # hatch shaft up to the roof
    x0, x1, z0, z1 = hatch_rect()
    for a, b, toward in (((x0, z0), (x1, z0), (0, 0, 1)), ((x1, z0), (x1, z1), (-1, 0, 0)),
                         ((x1, z1), (x0, z1), (0, 0, -1)), ((x0, z1), (x0, z0), (1, 0, 0))):
        part.add([(a[0], CEIL, a[1]), (b[0], CEIL, b[1]), (b[0], ROOF, b[1]), (a[0], ROOF, a[1])], [[0, 1, 2, 3]], "slate",
                 solid=False, hint=lambda c, t=toward: t)
    if State.lod < 2:
        cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
        part.ring(rounded_rect(x0 - 0.07, x1 + 0.07, z0 - 0.07, z1 + 0.07, 0.07, 2), rounded_rect(x0, x1, z0, z1, 0.02, 2),
                  0.0, 0.025, "metal", mapping=lambda p, d: (p[0], CEIL - d, p[1]))
        del cx, cz

    if State.lod == 0:
        # panel joints on the pillars, window sills and a kick rail along the floor
        for side, sx in (("right", 1), ("left", -1)):
            spans = sorted(WINDOWS[side] + ([(d["z"] - d["width"] / 2, d["z"] + d["width"] / 2) for d in D["doors"]] if side == "right" else []))
            for (a0, a1), (b0, b1) in zip(spans, spans[1:]):
                if b0 - a1 < 0.3:
                    z = (a1 + b0) / 2
                    part.box((0.008, COVE_Y - 0.50, 0.016), (sx * (IN_W - 0.004), (0.50 + COVE_Y) / 2, z), "panel_dark", r=0)
                    part.box((0.012, 0.06, 0.06), (sx * (IN_W - 0.006), 2.45, z), "metal", r=0.004)
            for z0, z1 in WINDOWS[side]:
                part.box((0.035, 0.035, z1 - z0 + 0.02), (sx * (IN_W - 0.014), WINDOW_Y[0] - 0.03, (z0 + z1) / 2), "metal", r=0.012)


def doors(parts):
    import model_city
    x = HALF_W - 0.040
    top = DOOR_TOP
    for door in D["doors"]:
        half = door["width"] / 2
        for leaf, direction in (("a", 1), ("b", -1)):
            if FINISH:
                model_city.door_leaf(parts[f"door_{door['id']}_leaf_{leaf}"], door, leaf, direction)
                continue
            name = f"door_{door['id']}_leaf_{leaf}"
            part = parts[name]
            zc = door["z"] + direction * half / 2
            z0, z1 = zc - (half - 0.006) / 2, zc + (half - 0.006) / 2
            y0, y1 = FLOOR + 0.02, top - 0.02
            n = 2 if State.lod == 0 else 1
            outer = rounded_rect(z0, z1, y0, y1, 0.025, n)
            inner = rounded_rect(z0 + 0.075, z1 - 0.075, 1.17, y1 - 0.13, 0.11, n)
            # both faces of the leaf, each a chamfered ring open toward the other
            part.ring(outer, inner, 0.0, 0.017, "teal", chamfer=0.008, mapping=lambda p, d: (x + d, p[1], p[0]))
            part.ring(outer, inner, 0.0, 0.0225, "panel", chamfer=0.008, mapping=lambda p, d: (x - d, p[1], p[0]))
            part.box((0.012, y1 - 0.13 - 1.17 + 0.02, half - 0.14), (x, (1.17 + y1 - 0.13) / 2, zc), "glass", r=0, kind="glass")
            # kick panel below the window
            part.box((0.012, 0.50, half - 0.17), (x + 0.015, 0.69, zc), "teal", r=0.006)
            part.box((0.012, 0.12, half - 0.008), (x + 0.0164, 1.04, zc), "amber", r=0.004)
            # rubber seals: around the window and down the meeting edge
            if State.lod < 2:
                part.ring(rounded_rect(z0 + 0.055, z1 - 0.055, 1.15, y1 - 0.11, 0.12, n), inner, 0.012, 0.0205, "rubber",
                          chamfer=0, mapping=lambda p, d: (x + d, p[1], p[0]))
                meet = door["z"] + direction * 0.012
                part.box((0.03, y1 - y0, 0.022), (x + 0.0075, (y0 + y1) / 2, meet), "rubber", r=0.008)
                hinge = door["z"] + direction * (half - 0.012)
                part.box((0.03, y1 - y0, 0.02), (x + 0.0075, (y0 + y1) / 2, hinge), "metal", r=0.006)
            hz = door["z"] + direction * 0.09
            part.cyl(0.022, 0.70, (x - 0.055, 1.30, hz), "yellow", sides=8, bevel=0.012)
            for y in (0.99, 1.61):
                part.cyl(0.018, 0.045, (x - 0.036, y, hz), "metal", axis="x", sides=8)
            # push button outside, and the pivot shoes the leaf turns on
            bz = door["z"] + direction * 0.13
            part.cyl(0.050, 0.018, (x + 0.024, 0.83, bz), "metal", axis="x", sides=10)
            part.cyl(0.033, 0.026, (x + 0.030, 0.83, bz), "screen", axis="x", sides=10, kind="glow")
            if State.lod < 2:
                hinge = door["z"] + direction * (half - 0.05)
                for y in (y0 + 0.09, y1 - 0.09):
                    part.cyl(0.036, 0.07, (x - 0.045, y, hinge), "metal", sides=8)
                    part.box((0.02, 0.045, 0.16), (x - 0.028, y, hinge - direction * 0.08), "metal_dark", r=0)
    # the drive above each door: housing, air cylinder, link rods and a status lamp
    band = parts["body_window_band"]
    if State.lod < 2 and FINISH:
        model_city.door_gear(band)
    elif State.lod < 2:
        for door in D["doors"]:
            z, w = door["z"], door["width"]
            band.box((0.09, 0.11, w + 0.06), (IN_W - 0.047, DOOR_TOP + 0.085, z), "slate", r=0.028)
            band.cyl(0.028, w * 0.55, (IN_W - 0.115, DOOR_TOP + 0.075, z - 0.08), "metal", axis="z", sides=8)
            band.cyl(0.014, w * 0.30, (IN_W - 0.115, DOOR_TOP + 0.075, z + 0.33), "metal_dark", axis="z", sides=6)
            band.cyl(0.026, 0.018, (IN_W - 0.098, DOOR_TOP + 0.11, z + 0.50), "lamp_amber", axis="x", sides=8, kind="glow")
            for dz in (-w / 2 + 0.07, w / 2 - 0.07):
                band.box((0.05, 0.08, 0.07), (IN_W - 0.11, DOOR_TOP + 0.04, z + dz), "metal_dark", r=0.014)
    mid = D["doors"][1]
    ramp = parts["ramp_middle"]
    centre, lip, ribs, heel, wide, count = V["ramp"]
    ramp.box((0.44, 0.03, wide), (centre, FLOOR - 0.02, mid["z"]), "slate", r=0.008)
    ramp.box((0.04, 0.014, wide), (lip, FLOOR - 0.005, mid["z"]), "yellow", r=0.004)
    if State.lod == 0:
        for i in range(count):
            ramp.box((0.34, 0.008, 0.035), (ribs, FLOOR - 0.002, mid["z"] - (count - 1) * 0.0575 + i * 0.115), "metal", r=0.003)
        ramp.box((0.035, 0.014, wide), (heel, FLOOR - 0.006, mid["z"]), "yellow", r=0.004)
