"""What only the party bus has: a lit dance floor, a mirror ball, neon and speakers inside; bulbs, an equaliser along the
sides and a second mirror ball on the roof outside.  Added to existing parts, so the node names are the other buses'."""
import math

from kit import State
from layout import CEIL, D, FLOOR, HALF_L, HALF_W, HATCH, IN_L, IN_W, ROOF, SOLIDS, V

GLOWS = ("party_pink", "party_cyan", "yellow", "party_lime")


def dance_floor(part):
    """Lit tiles just above the deck, in a metal frame: what the passengers dance on."""
    z0, z1 = V["party"]["dance"]
    half, across = 0.76, 4
    rows = round((z1 - z0) / (2 * half / across))
    w, l = 2 * half / across, (z1 - z0) / rows
    up = lambda c: (0, 1, 0)
    for i in range(across):
        for k in range(rows):
            x, z = -half + i * w, z0 + k * l
            lit = (i + k) % 2 == 0
            colour = GLOWS[(k + i // 2) % len(GLOWS)] if lit else "party_night"
            y = FLOOR + 0.004
            part.add([(x + 0.012, y, z + 0.012), (x + w - 0.012, y, z + 0.012), (x + w - 0.012, y, z + l - 0.012), (x + 0.012, y, z + l - 0.012)],
                     [[0, 1, 2, 3]], colour, kind="glow" if lit else "toy", solid=False, hint=up)
    if State.lod == 2:
        return
    for x in (-half - 0.015, half + 0.015):
        part.box((0.03, 0.01, z1 - z0 + 0.06), (x, FLOOR + 0.004, (z0 + z1) / 2), "metal", r=0.003)
    for z in (z0 - 0.015, z1 + 0.015):
        part.box((2 * half, 0.01, 0.03), (0, FLOOR + 0.004, z), "metal", r=0.003)


def mirror_ball(part, centre, radius, sides=14, rings=9):
    """Faceted: every facet its own quad in one of three silvers, a few of them flashing."""
    cx, cy, cz = centre
    if State.lod:
        sides, rings = 8, 5

    def at(i, k):
        a, b = 2 * math.pi * i / sides, math.pi * k / rings
        return (cx + radius * math.sin(b) * math.cos(a), cy - radius * math.cos(b), cz + radius * math.sin(b) * math.sin(a))

    for k in range(rings):
        for i in range(sides):
            quad = [at(i, k), at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)]
            if k == 0:
                quad = [quad[0], quad[2], quad[3]]
            elif k == rings - 1:
                quad = quad[:3]
            flash = (i * 3 + k * 5) % 11
            colour = GLOWS[flash % 2] if flash < 2 else ("metal", "paper", "metal_dark")[(i + k) % 3]
            part.add(quad, [list(range(len(quad)))], colour, kind="glow" if flash < 2 else "toy", solid=False,
                     hint=lambda c: (c.x - cx, c.y - cy, c.z - cz))


def neon(part):
    """A tube of light along the top of each wall, broken at the roof ladder."""
    ladder = SOLIDS["roof_ladder"]
    z0, z1 = -IN_L + 0.06, IN_L - 0.55
    for sx in (-1, 1):
        cuts = [(z0, z1)]
        if sx > 0:
            cuts = [(z0, ladder["z"] - 0.34), (ladder["z"] + 0.34, z1)]
        for a, b in cuts:
            n = max(1, round((b - a) / 0.8))
            step = (b - a) / n
            for i in range(n):
                part.box((0.022, 0.035, step - 0.04), (sx * (IN_W - 0.02), CEIL - 0.11, a + step * (i + 0.5)),
                         GLOWS[(i + (sx > 0)) % 2], r=0, kind="glow")


def speakers(part):
    """Cabinets in the four top corners of the dance floor's end of the cabin."""
    for z, face in ((-IN_L + 0.20, 1), (IN_L - 1.90, -1)):
        for sx in (-1, 1):
            x = sx * (IN_W - 0.17)
            part.box((0.30, 0.30, 0.20), (x, CEIL - 0.19, z), "party_night", r=0.035)
            at = (x, CEIL - 0.19, z + face * 0.101)
            part.cyl(0.105, 0.012, at, "metal", axis="z", sides=14, bevel=0.003)
            part.cyl(0.078, 0.016, at, "rubber", axis="z", sides=12, bevel=0.003)
            part.cyl(0.028, 0.026, at, "party_pink", axis="z", sides=8, bevel=0.003)


def bulbs(part):
    """A string of coloured lamps under the roof edge, all the way down both sides."""
    step = 0.34 if State.lod == 0 else 0.68
    n = int((2 * HALF_L - 1.0) / step)
    for sx in (-1, 1):
        for i in range(n + 1):
            z = -HALF_L + 0.5 + (2 * HALF_L - 1.0) * i / n
            part.ball(0.038, (sx * (HALF_W + 0.018), 2.755, z), GLOWS[i % len(GLOWS)], sides=7, rings=4, kind="glow")


def equaliser(part):
    """Bars of a music equaliser up both sides, clear of the doors and the wheel arches, and dots of confetti above them."""
    if State.lod == 2:
        return
    doors = [(d["z"] - d["width"] / 2 - 0.08, d["z"] + d["width"] / 2 + 0.08) for d in D["doors"]]
    arches = [(z - 0.62, z + 0.62) for z in V["axles"].values()]
    heights = (0.22, 0.38, 0.55, 0.30, 0.46, 0.62, 0.40, 0.26, 0.50, 0.34, 0.58, 0.20)
    pitch, wide, base = 0.19, 0.13, 0.44
    count = int((2 * HALF_L - 1.1) / pitch)
    for sx in (-1, 1):
        x = sx * (HALF_W + 0.006)
        out = lambda c, s=sx: (s, 0, 0)

        def plate(z0, z1, y0, y1, colour):
            part.add([(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], [[0, 1, 2, 3]], colour, kind="glow", solid=False, hint=out)

        blocked = arches + (doors if sx > 0 else [])
        for i in range(count):
            z = -HALF_L + 0.55 + i * pitch
            if any(a < z + wide and z < b for a, b in blocked):
                continue
            h = heights[(i + (0 if sx > 0 else 5)) % len(heights)]
            y, k = base, 0
            while y < base + h - 0.04:                        # blocks, green to pink as the music gets louder
                plate(z, z + wide, y, y + 0.075, ("party_cyan", "party_cyan", "party_lime", "yellow", "yellow", "party_pink")[min(k, 5)])
                y, k = y + 0.10, k + 1
        for i in range(34):                                   # confetti between the bars and the windows
            z = -HALF_L + 0.6 + (2 * HALF_L - 1.3) * ((i * 0.618034) % 1.0)
            y = 1.10 + 0.085 * ((i * 0.381966 * 3) % 1.0)
            if sx > 0 and any(a < z + 0.05 and z < b for a, b in doors):
                continue
            plate(z, z + 0.05, y, y + 0.04, GLOWS[i % len(GLOWS)])


def roof_ball(part):
    pod = next(s for s in D["roofSolids"] if s["id"] == "pod_front")
    top = pod["y"] + pod["h"] / 2
    part.cyl(0.11, 0.05, (0, top + 0.015, pod["z"]), "metal_dark", sides=12, bevel=0.01)
    part.cyl(0.028, 0.14, (0, top + 0.09, pod["z"]), "metal", sides=8, bevel=0)
    mirror_ball(part, (0, top + 0.40, pod["z"]), 0.27, 18, 11)


def build(parts):
    dance_floor(parts["floor"])
    y, z = V["party"]["ball"]
    ceiling = parts["ceiling_lights"]
    ceiling.cyl(0.012, CEIL - y - 0.14, (0, (CEIL + y + 0.14) / 2, z), "metal_dark", sides=6, bevel=0)
    mirror_ball(ceiling, (0, y, z), 0.16)
    if State.lod < 2:
        neon(ceiling)
        speakers(ceiling)
    bulbs(parts["body_upper"])
    equaliser(parts["body_lower"])
    roof_ball(parts["roof_pod_front"])
