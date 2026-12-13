"""The seven parametric passengers: bodies, clothes, hair and accessories (gertrude.py models the eighth).

Each entry of CAST is a spec for people.build().  Widths are half widths in metres on a 1.75 m body:
torso = (hips, waist, chest, shoulders), depth = (hip front, belly front, chest front, back).
"""
import math

from mathutils import Quaternion, Vector

import gertrude as g
import people as p
from gertrude import TAU, X, Y, Z, fan, lock, oval, stroke


def vest(kit, T, z0, z1, colour, lift, gap, lod, group="body"):
    """An open waistcoat: cloth all round the torso but for an opening of `gap` radians each side of the front."""
    n = (16, 10, 8)[lod]
    heights = [z0] + [z for z in T.z if z0 + 0.02 < z < z1 - 0.02] + [z1]
    angles = [gap + (TAU - 2 * gap) * i / n for i in range(n + 1)]
    p.sheet(kit, T, group, [[T.point(z, a - math.pi / 2, lift) for a in angles] for z in heights], colour)


def flare(kit, T, z_top, z_low, out, colour, lod):
    """A hem that stands away from the hips (jacket skirts, peplums)."""
    n = (16, 10, 8)[lod]
    top = [T.point(z_top, TAU * i / n - math.pi / 2, 0.004) for i in range(n + 1)]
    low = [T.point(z_low, TAU * i / n - math.pi / 2, out) for i in range(n + 1)]
    p.sheet(kit, T, "body", [low, top], colour)


def lapels(kit, T, spec, colour, lod, z_low=0.575):
    if lod == 2:
        return
    h, u = spec["h"], T.u
    for k in (-1, 1):
        p.ribbon(kit, T, [(k * 0.014 * u, z_low * h), (k * 0.052 * u, 0.660 * h), (k * 0.092 * u, 0.712 * h), (k * 0.066 * u, 0.750 * h)],
                 [0.012 * u, 0.052 * u, 0.070 * u, 0.036 * u], colour, lift=0.013)


def bow_tie(kit, T, spec, colour, knot, lod, size=1.0):
    u, z = T.u, 0.742 * spec["h"]
    y = T.on(0, z, 0.0).y - 0.022
    n = (6, 4, 4)[lod]
    for k in (-1, 1):
        rings = [[Vector((k * d, y, z)) + Vector((0, t * math.cos(TAU * i / n), w * math.sin(TAU * i / n))) * size * u for i in range(n)]
                 for d, t, w in ((0.012 * u * size, 0.010, 0.012), (0.052 * u * size, 0.018, 0.032), (0.070 * u * size, 0.012, 0.022))]
        kit.loft("body", rings, colour, "Chest", start=Vector((0, y, z)), end=Vector((k * 0.078 * u * size, y, z)))
    kit.ellipsoid("body", (0, y - 0.006, z), (0.016 * u * size, 0.018, 0.018 * u * size), 6, 4, knot, "Chest")


def earrings(kit, c, head, colour, size=0.016, drop=-0.066):
    for k in (-1, 1):
        x = head.rx * head.full(-0.3) * 1.03
        kit.ellipsoid("body", head.c + Vector((k * x, 0.004, drop * head.f)), (size, size, size), 6, 4, colour, "Head")


def hoops(kit, c, head, lod):
    if lod < 2:
        for k in (-1, 1):
            x = head.rx * head.full(-0.35) * 1.06
            kit.torus("body", head.c + Vector((k * x, -0.002, -0.084 * head.f)), (1, 0, 0), (0, 0, 1), 0.026, 0.030, 0.0065, 8 if lod == 0 else 5,
                      4 if lod == 0 else 3, c["brass"], "Head")


# ------------------------------------------------------------------ carl, the commuter
def carl_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    if lod < 2:
        p.vee(kit, T, spec, c["shirt"], 0.575 * h, 0.062)
        p.ribbon(kit, T, [(0, 0.580 * h), (0, 0.620 * h), (0, 0.730 * h), (0, 0.748 * h)], [0.010, 0.050 * u, 0.026 * u, 0.034 * u], c["tie"], lift=0.011)
        p.collar(kit, T, spec, c, lod, c["shirt"], "points", gap=14, depth=0.040)
        lapels(kit, T, spec, c["trim"], lod)
        for k in (-1, 1):
            p.patch(kit, T, k * 0.072 * u, k * 0.162 * u, 0.492 * h, 0.506 * h, c["trim"], lift=0.011)
        p.patch(kit, T, 0.072 * u, 0.135 * u, 0.652 * h, 0.662 * h, c["trim"], lift=0.012)
        p.patch(kit, T, 0.084 * u, 0.116 * u, 0.662 * h, 0.678 * h, c["shirt"], lift=0.012)
        p.buttons(kit, T, 0.0, [0.548 * h, 0.502 * h], 0.019 * u, c["button"], lod)
        p.band(kit, T, 0.438 * h, 0.452 * h, c["trim"], 0.008, (16, 10, 8)[lod])
    else:
        p.vee(kit, T, spec, c["shirt"], 0.60 * h, 0.06, lift=0.014)


def carl_prop(kit, T, spec, c, j, head, lod):
    kit.torso = True
    p.hip_bag(kit, T, spec, c, lod, 1, (0.27, 0.105, 0.21), c["bag"], c["bagdark"], c["bagdark"], forward=-0.030, z=0.470)
    kit.torso = False


# ------------------------------------------------------------------ zed, the loner
def zed_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    cy = -spec["stoop"]
    z = j["Neck"].z
    kit.ellipsoid("body", (0, cy + 0.105 * u, z - 0.050 * u), (0.150 * u, 0.085 * u, 0.098 * u), (12, 8, 6)[lod], (7, 5, 3)[lod], c["top"], "Chest")
    if lod < 2:
        kit.ellipsoid("body", (0, cy + 0.098 * u, z - 0.012 * u), (0.108 * u, 0.062 * u, 0.040 * u), (10, 6)[lod], (5, 4)[lod], c["trim"], "Chest")
    p.collar(kit, T, spec, c, lod, c["trim"], "band")
    p.band(kit, T, 0.460 * h, 0.486 * h, c["trim"], 0.010, (16, 10, 8)[lod])
    if lod < 2:
        # kangaroo pocket
        rows = [(0.495, 0.112), (0.535, 0.108), (0.572, 0.070)]
        p.sheet(kit, T, "body", [[T.on(x * u * w / 0.10, z0 * h, 0.014) for x in (-0.10, -0.05, 0.0, 0.05, 0.10)] for z0, w in rows], c["trim"])
        for k in (-1, 1):
            path = [T.on(k * 0.030 * u, 0.748 * h, 0.022), T.on(k * 0.040 * u, 0.695 * h, 0.022), T.on(k * 0.046 * u, 0.645 * h, 0.022)]
            kit.tube("body", path, 0.0085, 4 if lod == 0 else 3, c["accent"], [T.weight(q.z) for q in path])
            kit.ellipsoid("body", path[-1] + Vector((0, -0.004, -0.014)), (0.013, 0.013, 0.020), 6, 3, c["accent"], T.weight(path[-1].z))


def headphones(kit, c, head, lod):
    kit_group = "prop"
    reach = 1.27
    band = [head.c + Vector((math.sin(math.radians(a)) * head.rx * reach, 0.022, math.cos(math.radians(a)) * head.rz * (reach - 0.02)))
            for a in (-88, -60, -30, 0, 30, 60, 88)]
    if lod == 2:
        band = [band[i] for i in (0, 2, 4, 6)]
    kit.tube(kit_group, band, 0.020, (6, 4, 3)[lod], c["frame"], "Head")
    for k in (-1, 1):
        centre = head.c + Vector((k * head.rx * 1.27, 0.022, -0.012))
        kit.ellipsoid(kit_group, centre, (0.046, 0.076, 0.084), (10, 6, 5)[lod], (6, 4, 3)[lod], c["accent"], "Head")
        if lod == 0:
            kit.ellipsoid(kit_group, centre + Vector((k * 0.040, 0, 0)), (0.014, 0.040, 0.046), 8, 4, c["frame"], "Head")


def zed_prop(kit, T, spec, c, j, head, lod):
    headphones(kit, c, head, lod)


def beanie(kit, c, group, head, lod):
    p.shell(kit, c, group, head, lod, "short", 1.075, top=50)
    p.around(kit, c, group, head, lod, 62, 112, (-160, -128, -96, 96, 128, 160), 12, 0.030, 0.013)
    p.locks(kit, c, group, head, lod, p.fringe((-12, 6, 24), (-4, 24, 46), 38, 56, 1.12, 1.13), 0.030, 0.016)
    segs = (16, 10, 7)[lod]
    profile = [(1.13, 0.46), (1.20, 0.52), (1.20, 0.66), (1.11, 0.72), (1.10, 0.92), (0.93, 1.14), (0.55, 1.28)]
    if lod:
        profile = [profile[i] for i in (0, 2, 4, 6)]
    rings = []
    for k, v in profile:
        ring = []
        for i in range(segs):
            a = TAU * i / segs
            back = max(0.0, -math.cos(a))
            ring.append(head.c + Vector((head.rx * k * math.sin(a), -head.ry * k * math.cos(a) + 0.02 * max(0.0, v - 0.8) * 4, head.rz * (v + 0.05 * math.cos(a)) - 0.02 * back * (1.2 - v))))
        rings.append(ring)
    kit.loft(group, rings, lambda b: c["hat"] if b >= (3 if lod == 0 else 1) else c["hatband"], "Head",
             start=head.c + Vector((0, 0, head.rz * 0.5)), end=head.c + Vector((0, 0.03, head.rz * 1.36)))


# ------------------------------------------------------------------ brad, the rowdy one
def brad_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    segs = (16, 10, 8)[lod]
    p.band(kit, T, 0.622 * h, 0.662 * h, c["accent"], 0.008, segs)
    if lod < 2:
        p.band(kit, T, 0.597 * h, 0.608 * h, c["accent"], 0.008, segs)
    p.collar(kit, T, spec, c, lod, c["accent"], "band")
    p.band(kit, T, 0.462 * h, 0.486 * h, c["capband"], 0.010, segs)
    if lod < 2:
        for k in (-1, 1):          # waistband cords
            p.ribbon(kit, T, [(k * 0.012 * u, 0.472 * h), (k * 0.030 * u, 0.420 * h)], 0.011, c["accent"], lift=0.022)
        for s, k in (("L", 1), ("R", -1)):          # sweat bands
            kit.arm = True
            y, z = j[f"Hand{s}"].y, j[f"Hand{s}"].z
            wx = abs(j[f"Hand{s}"].x)
            n = (10, 6)[lod]
            r = spec["arm"] * u * 0.66
            rings = [[Vector((k * x, y + r * f * math.cos(TAU * i / n), z + spec.get("out", g.ARM_OUT) + r * f * math.sin(TAU * i / n))) for i in range(n)]
                     for x, f in ((wx - 0.055 * u, 0.92), (wx - 0.045 * u, 1.14), (wx - 0.012 * u, 1.14), (wx - 0.002, 0.90))]
            kit.loft("body", rings, c["accent"], f"LowerArm{s}", start=Vector((k * (wx - 0.06 * u), y, z + g.ARM_OUT)), end=Vector((k * wx, y, z + g.ARM_OUT)))
            kit.arm = False


def brad_prop(kit, T, spec, c, j, head, lod):
    kit.torso = True
    p.hip_bag(kit, T, spec, c, lod, -1, (0.34, 0.190, 0.22), c["bag"], c["bagdark"], c["bagdark"], forward=-0.004, z=0.445, lap=(0.0, -0.235, 0.24))
    kit.torso = False


def headband_hair(kit, c, group, head, lod):
    p.hair_spiky(kit, c, group, head, lod)
    n = (16, 10, 8)[lod]
    path = [head.at(math.radians(52 if math.cos(TAU * i / n) > 0 else 52 - 14 * math.cos(TAU * i / n)), TAU * i / n, 1.17) for i in range(n)]
    kit.tube(group, path + [path[0]], 0.022 * head.f, (5, 4, 3)[lod], c["accent"], "Head", caps=False)


def brad_cap(kit, c, group, head, lod):
    p.shell(kit, c, group, head, lod, "buzz", 1.045, wave=0.0)
    p.locks(kit, c, group, head, lod, p.fringe((-30, 30), (-44, 44), 40, 66, 1.06, 1.05), 0.018, 0.009, streak=0)
    p.cap(kit, c, group, head, lod, crown="plain", tilt=-4, backwards=True)


# ------------------------------------------------------------------ stan, the stickler
def stan_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    if lod < 2:
        p.vee(kit, T, spec, c["waistcoat"], 0.500 * h, 0.082, lift=0.009)
        p.vee(kit, T, spec, c["shirt"], 0.655 * h, 0.050, lift=0.012)
        p.collar(kit, T, spec, c, lod, c["shirt"], "points", gap=20, depth=0.030)
        bow_tie(kit, T, spec, c["accent"], c["accent"], lod, 0.85)
        lapels(kit, T, spec, c["trim"], lod, z_low=0.545)
        p.buttons(kit, T, 0.0, [0.630 * h, 0.583 * h, 0.536 * h], 0.016 * u, c["brass"], lod, lift=0.016)
        p.buttons(kit, T, 0.0, [0.482 * h], 0.022 * u, c["button"], lod)
        for k in (-1, 1):
            p.patch(kit, T, k * 0.075 * u, k * 0.175 * u, 0.505 * h, 0.522 * h, c["trim"], lift=0.012)
        p.band(kit, T, 0.438 * h, 0.454 * h, c["trim"], 0.008, (16, 10)[lod])
    else:
        p.vee(kit, T, spec, c["waistcoat"], 0.52 * h, 0.09, lift=0.012)


def stan_flatcap(kit, c, group, head, lod):
    p.hair_bald_sides(kit, c, group, head, lod, combover=False)
    p.cap(kit, c, group, head, lod, soft=True, tilt=-6)


def umbrella(kit, spec, c, j, lod):
    """Rolled, hanging from the left hand; seated it stands upright between the knees."""
    hand = p.grip(j, "L")
    length = 0.56 * spec["h"] / 1.68
    profile = [(-0.012, 0.011), (0.060, 0.012), (0.085, 0.040), (0.200, 0.044), (0.360, 0.030), (0.470, 0.012), (length, 0.006)]
    if lod:
        profile = [profile[i] for i in ((0, 2, 3, 5, 6) if lod == 1 else (0, 3, 6))]
    hook = [(0.000, 0.000), (-0.040, -0.006), (-0.062, -0.040), (-0.040, -0.072), (-0.004, -0.074)]
    if lod:
        hook = [hook[i] for i in ((0, 2, 4) if lod == 1 else (0, 2))]

    def pieces(move):
        shaft = [move(d, 0.0) for d, _ in profile]
        curl = [move(d, dy) for d, dy in hook]
        return shaft, curl

    rest_shaft, rest_hook = pieces(lambda d, dy: hand + Vector((d, dy, 0)))
    moved = {}
    for name, (seat, arms) in kit.seats.items():
        held = arms.posed(hand, "HandL")
        foot = Vector((held.x - 0.01, held.y - 0.035, 0.030))
        axis = (foot - held).normalized()
        stretch = (foot - held).length / length

        def carry(d, dy, held=held, axis=axis, stretch=stretch):
            return held + axis * (d * stretch if d > 0 else d) + Vector((0, dy, 0))

        moved[name] = (seat,) + pieces(carry)
    kit.tube("prop", rest_shaft, [r for _, r in profile], (7, 5, 3)[lod], c["brolly"], "HandL",
             alt={name: (seat, shaft) for name, (seat, shaft, _) in moved.items()})
    kit.tube("prop", rest_hook, 0.015, (5, 4, 3)[lod], c["wood"], "HandL", alt={name: (seat, curl) for name, (seat, _, curl) in moved.items()})


def newspaper(kit, spec, c, j, lod):
    hand = p.grip(j, "R") + Vector((0, -0.052, 0))
    kit.arm = True
    n = (9, 6, 4)[lod]
    rows = [(0.10, 0.030), (0.095, 0.038), (-0.02, 0.036), (-0.03, 0.040), (-0.07, 0.040), (-0.08, 0.036), (-0.20, 0.038), (-0.205, 0.030)]
    if lod:
        rows = [rows[i] for i in (0, 3, 4, 7)]
    rings = [[hand + Vector((x, r * math.cos(TAU * i / n), r * math.sin(TAU * i / n))) for i in range(n)] for x, r in rows]
    kit.loft("prop", rings, lambda b: c["ink"] if (lod == 0 and b == 3) or (lod and b == 1) else c["paper"], "HandR",
             start=hand + Vector((0.104, 0, 0)), end=hand + Vector((-0.212, 0, 0)))
    kit.arm = False


def stan_prop(kit, T, spec, c, j, head, lod):
    umbrella(kit, spec, c, j, lod)
    newspaper(kit, spec, c, j, lod)


def stan_head(kit, c, head, lod):
    p.moustache(kit, c, head, lod, 1.15, 0.018)


# ------------------------------------------------------------------ sally, the night shift
def sally_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    if lod < 2:
        p.vee(kit, T, spec, c["skin"], 0.668 * h, 0.060, lift=0.009)
        for k in (-1, 1):
            p.ribbon(kit, T, [(0.0, 0.665 * h), (k * 0.052 * u, 0.712 * h), (k * 0.066 * u, 0.752 * h)], 0.022 * u, c["trim"], lift=0.014)
        p.patch(kit, T, 0.040 * u, 0.128 * u, 0.628 * h, 0.668 * h, c["trim"], lift=0.010)
        p.patch(kit, T, -0.112 * u, -0.046 * u, 0.624 * h, 0.668 * h, c["rim"], lift=0.012)
        p.patch(kit, T, -0.102 * u, -0.056 * u, 0.650 * h, 0.662 * h, c["badge"], lift=0.015)
        for k in (-1, 1):
            p.patch(kit, T, k * 0.050 * u, k * 0.150 * u, 0.486 * h, 0.536 * h, c["trim"], lift=0.010)
            p.ribbon(kit, T, [(k * 0.008, 0.462 * h), (k * 0.022 * u, 0.405 * h)], 0.012, c["rim"], lift=0.030)
    p.band(kit, T, 0.455 * h, 0.470 * h, c["trim"], 0.008, (16, 10, 8)[lod])


def neck_pillow(kit, T, spec, c, j, lod):
    u = T.u
    cy, z = -spec["stoop"], j["Neck"].z + 0.004
    kit.torso = True
    path = [Vector((0.118 * u * math.cos(math.radians(a)), cy + 0.100 * u * math.sin(math.radians(a)) + 0.006, z + 0.014 * math.sin(math.radians(a))))
            for a in (-52, -18, 20, 55, 90, 125, 160, 198, 232)]
    radii = [0.036, 0.047, 0.050, 0.050, 0.050, 0.050, 0.050, 0.047, 0.036]
    keep = range(9) if lod == 0 else (0, 2, 4, 6, 8)
    kit.tube("prop", [path[i] for i in keep], [radii[i] * u for i in keep], (8, 5, 4)[lod], c["pillow"], "Chest")
    kit.torso = False


def lunch_box(kit, spec, c, j, lod):
    hand = p.grip(j, "R")
    kit.arm = True
    centre = hand + Vector((-0.135, -0.01, 0.0))
    p.rounded_box(kit, "prop", centre, (0.135, 0.195, 0.105), c["lunch"], "HandR", lod=lod, soft=0.45)
    if lod < 2:
        p.rounded_box(kit, "prop", centre + Vector((0.020, 0, 0)), (0.030, 0.202, 0.112), c["rim"], "HandR", lod=1, soft=0.45)
        kit.tube("prop", [centre + Vector((0.062, -0.050, 0)), hand + Vector((-0.012, -0.038, 0)), hand + Vector((-0.012, 0.038, 0)), centre + Vector((0.062, 0.050, 0))],
                 0.011, 4 if lod == 0 else 3, c["rim"], "HandR")
    kit.arm = False


def sally_prop(kit, T, spec, c, j, head, lod):
    neck_pillow(kit, T, spec, c, j, lod)
    lunch_box(kit, spec, c, j, lod)


def sally_head(kit, c, head, lod):
    if lod == 0:          # night-shift eyes
        for k in (-1, 1):
            stroke(kit, "body", head, g.curve(k * g.EYE_U - 0.028, k * g.EYE_U + 0.028, lambda s: -0.042 + 0.008 * s * s, 4), 0.007, c["eyebag"], 0.003, 0.002)


# ------------------------------------------------------------------ chad, the entitled one
def chad_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    vest(kit, T, 0.474 * h, 0.740 * h, c["gilet"], 0.016, 0.42, lod)
    if lod < 2:
        p.collar(kit, T, spec, c, lod, c["shirt"], "points", gap=24, depth=0.040)
        p.vee(kit, T, spec, c["skin"], 0.708 * h, 0.034, lift=0.012)
        p.buttons(kit, T, 0.0, [0.690 * h, 0.648 * h], 0.012 * u, c["rim"], lod)
        for k in (-1, 1):          # zip edges and pockets of the gilet
            p.ribbon(kit, T, [(k * 0.090 * u, 0.474 * h), (k * 0.096 * u, 0.600 * h), (k * 0.108 * u, 0.712 * h)], 0.014 * u, c["brass"], lift=0.020)
            p.ribbon(kit, T, [(k * 0.125 * u, 0.540 * h), (k * 0.160 * u, 0.560 * h)], 0.018 * u, c["brass"], lift=0.027)
        p.patch(kit, T, 0.130 * u, 0.175 * u, 0.650 * h, 0.668 * h, c["rim"], lift=0.022)
    p.band(kit, T, 0.452 * h, 0.470 * h, c["belt"], 0.009, (16, 10, 8)[lod])
    if lod < 2:
        p.patch(kit, T, -0.026 * u, 0.026 * u, 0.449 * h, 0.473 * h, c["brass"], lift=0.020)


def sunglasses(kit, c, group, head, lod):
    """Pushed up into the hair."""
    if lod == 2:
        return
    for k in (-1, 1):
        centre = head.c + Vector((k * 0.060 * head.f, -head.ry * 1.15, head.rz * 0.80))
        kit.ellipsoid(group, centre, (0.047 * head.f, 0.018, 0.028 * head.f), (8, 5)[lod], (4, 3)[lod], c["lens"], "Head", rot=Quaternion(X, math.radians(-42)))
    arm = [head.c + Vector((math.sin(a) * head.rx * 1.24, -math.cos(a) * head.ry * 1.24, head.rz * (0.78 - 0.45 * (abs(a) / math.pi)))) for a in
           [math.radians(d) for d in (-95, -55, -25, 0, 25, 55, 95)]]
    kit.tube(group, arm, 0.0075, 3, c["frame"], "Head")


def chad_quiff(kit, c, group, head, lod):
    p.hair_quiff(kit, c, group, head, lod)
    sunglasses(kit, c, group, head, lod)


def chad_slick(kit, c, group, head, lod):
    p.hair_slick(kit, c, group, head, lod)
    sunglasses(kit, c, group, head, lod)


def chad_prop(kit, T, spec, c, j, head, lod):
    p.cup(kit, spec, c, j, lod, "R", c["cupwhite"], c["frame"], c["sleeve"], height=0.165, radius=0.043)
    p.phone(kit, c, j, lod, "L", c["frame"], c["screen"])


# ------------------------------------------------------------------ karen, the demanding one
def karen_clothes(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    flare(kit, T, 0.505 * h, 0.436 * h, 0.040 * u, c["top"], lod)
    p.band(kit, T, 0.502 * h, 0.522 * h, c["trim"], 0.010, (16, 10, 8)[lod])
    if lod < 2:
        p.vee(kit, T, spec, c["shirt"], 0.615 * h, 0.072)
        lapels(kit, T, spec, c["trim"], lod, z_low=0.615)
        p.buttons(kit, T, 0.0, [0.512 * h, 0.578 * h], 0.022 * u, c["brass"], lod, lift=0.016)
        beads = 9 if lod == 0 else 5
        for i in range(beads):
            t = i / (beads - 1) * 2 - 1
            q = T.on(t * 0.070 * u, (0.686 + 0.056 * t * t) * h, 0.028)
            r = (0.020 - 0.006 * abs(t)) * u * (1.0 if lod == 0 else 1.5)
            kit.ellipsoid("body", q, (r, r, r), (7, 5)[lod], (4, 3)[lod], c["brass"], T.weight(q.z))
    else:
        p.vee(kit, T, spec, c["shirt"], 0.63 * h, 0.07, lift=0.014)


def karen_prop(kit, T, spec, c, j, head, lod):
    kit.torso = True
    p.hip_bag(kit, T, spec, c, lod, 1, (0.29, 0.135, 0.265), c["bag"], c["bagdark"], c["bagdark"], forward=-0.022, z=0.490, lap=(0.0, -0.22, 0.27))
    kit.torso = False


def karen_head(kit, c, head, lod):
    hoops(kit, c, head, lod)


# ------------------------------------------------------------------ the specs
def P(rgb, family="fabric"):
    return (rgb, family)


CAST = {
    "carl": dict(torso=(0.166, 0.168, 0.196, 0.222), depth=(0.126, 0.124, 0.138, 0.122), square=0.74, arm=0.062, leg=0.083, hem=0.438, neck=0.064,
                 head=(0.95, 0.90), nose=(0.027, 0.028, 0.026), glasses="square", out=0.020,
                 clothes=carl_clothes, hair_a=p.hair_side_part, hair_b=p.hair_tousled, prop=carl_prop,
                 colours={"shirt": P((0.95, 0.94, 0.90)), "tie": P((0.90, 0.68, 0.14)), "shoe": P((0.36, 0.20, 0.11), "plastic"),
                          "bag": P((0.55, 0.33, 0.16), "plastic"), "bagdark": P((0.38, 0.21, 0.10), "plastic"), "button": P((0.20, 0.14, 0.10), "plastic"),
                          "frame": P((0.14, 0.11, 0.10), "plastic")}),
    "zed": dict(torso=(0.134, 0.132, 0.155, 0.188), depth=(0.102, 0.098, 0.112, 0.104), square=0.88, arm=0.057, leg=0.068, hem=0.468, neck=0.052,
                head=(0.89, 0.87), nose=(0.022, 0.028, 0.030), shoes="sneaker", shoe_size=1.10, turnup=True,
                clothes=zed_clothes, hair_a=p.hair_fringe_long, hair_b=beanie, prop=zed_prop, brow=0.9,
                hands={"L": (0.07, -0.27, 0.15), "R": (-0.07, -0.27, 0.15)},
                colours={"shoe": P((0.62, 0.90, 0.16), "plastic"), "sole": P((0.95, 0.95, 0.92), "rubber"), "frame": P((0.10, 0.10, 0.12), "plastic"),
                         "hat": P((0.33, 0.22, 0.52)), "hatband": P((0.62, 0.90, 0.16)), "legtrim": P((0.24, 0.25, 0.30))}),
    "brad": dict(torso=(0.150, 0.162, 0.252, 0.292), depth=(0.108, 0.108, 0.168, 0.138), square=0.80, arm=0.084, leg=0.079, hem=0.470, neck=0.090,
                 head=(0.97, 0.91), nose=(0.034, 0.028, 0.024), hand=1.20, sleeves="short", shoes="sneaker", shoe_size=1.08,
                 clothes=brad_clothes, hair_a=brad_cap, hair_b=headband_hair, prop=brad_prop, brow=1.35, eye=0.92,
                 colours={"shoe": P((0.95, 0.95, 0.93), "plastic"), "sole": P((0.20, 0.22, 0.28), "rubber"), "cap": P((0.94, 0.94, 0.92)),
                          "capband": P((0.16, 0.18, 0.24)), "bag": P((0.10, 0.50, 0.56)), "bagdark": P((0.06, 0.30, 0.36)), "brass": P((0.96, 0.72, 0.22), "metal")}),
    "stan": dict(torso=(0.228, 0.222, 0.168, 0.164), depth=(0.150, 0.178, 0.128, 0.138), square=0.95, arm=0.055, leg=0.078, hem=0.440, neck=0.055,
                 head=(0.96, 0.91), nose=(0.040, 0.038, 0.034), out=0.045, clothes=stan_clothes, hair_a=stan_flatcap, hair_b=p.hair_bald_sides,
                 prop=stan_prop, head_extra=stan_head, brow=1.4, eye=0.86,
                 hands={"L": (0.11, -0.33, 0.20), "R": (-0.12, -0.24, 0.145)},
                 colours={"waistcoat": P((0.78, 0.55, 0.20)), "shirt": P((0.94, 0.92, 0.84)), "shoe": P((0.24, 0.13, 0.08), "plastic"),
                          "cap": P((0.34, 0.27, 0.20)), "capband": P((0.24, 0.18, 0.13)), "button": P((0.24, 0.16, 0.10), "plastic"),
                          "brolly": P((0.13, 0.15, 0.22)), "wood": P((0.55, 0.31, 0.13), "wood"), "paper": P((0.95, 0.93, 0.86), "matte"),
                          "ink": P((0.22, 0.24, 0.28), "matte"), "facehair": P((0.55, 0.52, 0.50), "hair")}),
    "sally": dict(torso=(0.162, 0.138, 0.162, 0.186), depth=(0.120, 0.108, 0.130, 0.108), square=0.92, arm=0.055, leg=0.073, hem=0.462, neck=0.050,
                  head=(0.93, 0.89), nose=(0.022, 0.024, 0.022), sleeves="short", shoes="sneaker", lashes=True, out=0.022,
                  clothes=sally_clothes, hair_a=p.hair_ponytail, hair_b=p.hair_topknot, prop=sally_prop, head_extra=sally_head, brow=0.8,
                  hands={"R": (-0.10, -0.24, 0.20)},
                  colours={"shoe": P((0.95, 0.95, 0.93), "plastic"), "sole": P((0.45, 0.52, 0.62), "rubber"), "pillow": P((0.96, 0.80, 0.40)),
                           "lunch": P((0.96, 0.54, 0.34), "plastic"), "rim": P((0.95, 0.94, 0.90), "plastic"), "badge": P((0.25, 0.45, 0.85), "plastic"),
                           "hairtie": P((0.96, 0.80, 0.40)), "eyebag": P((0.66, 0.46, 0.44), "skin")}),
    "chad": dict(torso=(0.152, 0.160, 0.228, 0.268), depth=(0.118, 0.116, 0.150, 0.128), square=0.78, arm=0.071, leg=0.080, hem=0.462, neck=0.078,
                 head=(0.98, 0.91), nose=(0.026, 0.028, 0.030), hand=1.1, sleeves="short", shoe_size=1.06,
                 clothes=chad_clothes, hair_a=chad_quiff, hair_b=chad_slick, prop=chad_prop, brow=1.1, eye=0.94,
                 hands={"L": (0.15, -0.28, 0.21), "R": (-0.15, -0.26, 0.19)},
                 colours={"gilet": P((0.14, 0.20, 0.38)), "shirt": P((0.96, 0.96, 0.94)), "shoe": P((0.45, 0.24, 0.12), "plastic"),
                          "belt": P((0.35, 0.22, 0.12), "plastic"), "rim": P((0.95, 0.94, 0.90), "plastic"), "cupwhite": P((0.96, 0.95, 0.90), "plastic"),
                          "sleeve": P((0.64, 0.45, 0.28), "matte"), "frame": P((0.10, 0.09, 0.09), "plastic"), "screen": P((0.45, 0.82, 0.96), "plastic"),
                          "lens": P((0.10, 0.12, 0.20), "plastic")}),
    "karen": dict(torso=(0.180, 0.130, 0.164, 0.190), depth=(0.128, 0.104, 0.146, 0.106), square=0.85, arm=0.055, leg=0.075, hem=0.452, neck=0.048,
                  head=(0.94, 0.89), nose=(0.020, 0.026, 0.022), lashes=True, out=0.040, turnup=False,
                  clothes=karen_clothes, hair_a=p.hair_bob, hair_b=p.hair_spiky, prop=karen_prop, head_extra=karen_head, brow=0.85, eye=1.04,
                  colours={"shirt": P((0.97, 0.96, 0.94)), "shoe": P((0.45, 0.20, 0.40), "plastic"), "bag": P((0.45, 0.20, 0.42), "plastic"),
                           "bagdark": P((0.30, 0.12, 0.30), "plastic")}),
}
