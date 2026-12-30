"""The eight crew members, one per station: company uniform, role-colour sash and cap, number on an icon plate.

Role colours and numbers are those of Documentation/ART_STYLE_BIBLE.md 4.2.  Built by passengers_g01/people.py, so the
skeleton, object names, blend shapes and clips are the passengers' ones.
"""
import math

from mathutils import Quaternion, Vector

import cast
import gertrude as g
import people as p
from gertrude import TAU, X, Y, Z

# role number: (name, sRGB, digit colour) ; plate shapes: 1 circle, 2 triangle, 3 square, 4 diamond, 5 hexagon, 6 pentagon, 7 star, 8 heart
ROLES = {1: ("Driver", "#F5F1E6"), 2: ("Navigator", "#F2872B"), 3: ("Conductor", "#F5C518"), 4: ("Door operator", "#46B35A"),
         5: ("Mechanic", "#1FA7A0"), 6: ("Roof operator", "#4C7CF0"), 7: ("Entertainer", "#A45BD6"), 8: ("Supervisor", "#EC6FB0")}
INK, WHITE = (0.10, 0.13, 0.17), (0.98, 0.97, 0.93)
UNIFORM, TROUSERS = (0.11, 0.25, 0.32), (0.17, 0.18, 0.23)


def rgb(text):
    return tuple(int(text[i:i + 2], 16) / 255 for i in (1, 3, 5))


def P(colour, family="fabric"):
    return (colour, family)


# ------------------------------------------------------------------ uniform
def sash(kit, T, spec, c, lod):
    """From the right shoulder to the left hip, round the front and the back."""
    h, u = spec["h"], T.u
    sh, hip = spec["torso"][3] * u, spec["torso"][0] * u
    path = [(-0.74 * sh, 0.738 * h), (-0.44 * sh, 0.686 * h), (0.02, 0.598 * h), (0.55 * hip, 0.530 * h), (0.84 * hip, 0.496 * h)]
    for side in (-1, 1):
        if lod < 2:
            p.ribbon(kit, T, path, 0.092 * u, c["rim"], lift=0.010, side=side, step=0.05 if lod == 0 else 0.11)
        p.ribbon(kit, T, path, 0.068 * u, c["role"], lift=0.014 if lod < 2 else 0.022, side=side, step=0.05 if lod == 0 else 0.11 if lod == 1 else 0.3)
    if lod < 2:
        # over the shoulder and round the hip, so that the band closes
        over = [T.point(0.743 * h, math.radians(a), 0.014) for a in (-128, -160, 180, 160, 128)]
        kit.tube("body", over, 0.020 * u, 4 if lod == 0 else 3, c["role"], {"Chest": 0.8, "Neck": 0.2})
        # a knot on the left hip, where the front and back bands meet
        knot = T.point(0.493 * h, 0.0, 0.010)
        p.rounded_box(kit, "body", knot, (0.042 * u, 0.135 * u, 0.074 * u), c["role"], "Hips" if knot.z < T.j["Spine"].z else T.weight(knot.z), lod=lod)


def uniform(kit, T, spec, c, j, lod):
    h, u = spec["h"], T.u
    role = spec["role"]
    sash(kit, T, spec, c, lod)
    chest = spec["torso"][2] * u
    p.number_badge(kit, T, c, role, 0.648 * h, min(0.112 * u, chest * 0.66), 1, lod, lift=0.019)
    front_radius = 0.060 * u
    p.number_badge(kit, T, c, role, 0.656 * h, front_radius, -1, lod, x=min(0.100 * u, chest * 0.56) - (0.022 * u if role == 2 else 0.0), lift=0.019)
    p.band(kit, T, 0.458 * h, 0.480 * h, c["belt"], 0.010, (16, 10, 8)[lod])
    if lod < 2:
        p.collar(kit, T, spec, c, lod, c["shirt"], "points", gap=12, depth=0.040)
        p.vee(kit, T, spec, c["shirt"], 0.668 * h, 0.044, lift=0.008)
        p.buttons(kit, T, -0.006, [0.650 * h, 0.562 * h, 0.512 * h], 0.018 * u, c["brass"], lod, lift=0.022)
        p.patch(kit, T, -0.028 * u, 0.028 * u, 0.456 * h, 0.482 * h, c["brass"], lift=0.022)
    # epaulettes
    kit.arm = True
    for s, k in (("L", 1), ("R", -1)):
        joint = j[f"UpperArm{s}"]
        p.rounded_box(kit, "body", (joint.x - k * 0.006, joint.y, joint.z + spec["arm"] * u * 0.64), (0.090 * u, 0.084 * u, 0.028 * u), c["role"],
                      {f"Shoulder{s}": 0.35, f"UpperArm{s}": 0.65}, lod=max(lod, 1), soft=0.6)
    kit.arm = False


def hip_box(kit, T, spec, c, lod, side, z, size, colour, lid, y=-0.03, lap=None):
    """A case on the belt; seated it stays at the hip unless `lap` moves it."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    centre = Vector((side * (hip + size[1] * 0.40), y * u, z * h))
    alt = None
    if lap:
        alt = {name: (seat, seat.joint + Vector(lap) * u, 0.0, 0.0) for name, (seat, _) in kit.seats.items()}
    p.rounded_box(kit, "prop", centre, size, colour, "Hips", yaw=side * 90, lod=lod, lid_colour=lid, alt_centres=alt)
    return centre


# ------------------------------------------------------------------ role kit
def driver_prop(kit, T, spec, c, j, head, lod):
    kit.torso = True
    centre = hip_box(kit, T, spec, c, lod, 1, 0.450, (0.095, 0.095, 0.20), c["steel"], c["role"], y=0.02)
    if lod < 2:
        kit.tube("prop", [centre + Vector((0, 0, 0.100)), centre + Vector((0, 0, 0.140))], 0.034, 6 if lod == 0 else 4, c["capband"], "Hips")
    kit.torso = False


def navigator_prop(kit, T, spec, c, j, head, lod):
    """A rolled map in a tube, slung across the left hip."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    a, b = Vector((hip + 0.055 * u, 0.135 * u, 0.405 * h)), Vector((hip + 0.050 * u, -0.090 * u, 0.560 * h))
    lap = {name: (seat, [seat.joint + Vector((0.17 * u, -0.22 * u, 0.135)), seat.joint + Vector((-0.17 * u, -0.22 * u, 0.135))]) for name, (seat, _) in kit.seats.items()}
    n = (9, 6, 4)[lod]
    kit.torso = True
    for t0, t1, radius, colour in ((0.0, 1.0, 0.038, c["paper"]), (-0.02, 0.14, 0.047, c["role"]), (0.86, 1.02, 0.047, c["role"])):
        kit.tube("prop", [a.lerp(b, t0), a.lerp(b, t1)], radius * u, n, colour, "Hips",
                 alt={name: (seat, [q0.lerp(q1, t0), q0.lerp(q1, t1)]) for name, (seat, (q0, q1)) in lap.items()})
    kit.torso = False


def conductor_prop(kit, T, spec, c, j, head, lod):
    """The ticket machine on the right hip, on a strap."""
    h = spec["h"]
    kit.torso = True
    centre = hip_box(kit, T, spec, c, lod, -1, 0.470, (0.19, 0.12, 0.15), c["steel"], c["role"], y=-0.07, lap=(-0.04, -0.20, 0.215))
    if lod < 2:
        lap = {name: (seat, seat.joint + Vector((-0.04, -0.27, 0.235)) * T.u, 0.0, 0.0) for name, (seat, _) in kit.seats.items()}
        face = centre + Vector((-0.064, 0, 0.012))
        p.rounded_box(kit, "prop", face, (0.092, 0.016, 0.052), c["screen"], "Hips", yaw=-90, lod=1, alt_centres=lap, soft=0.35)
    hip = spec["torso"][0] * T.u
    path = [Vector((-hip - 0.05, -0.14, 0.53 * h)), T.on(-hip * 0.55, 0.590 * h, 0.019), T.on(0.0, 0.650 * h, 0.019), T.on(hip * 0.55, 0.720 * h, 0.019),
            T.point(0.744 * h, 0.0, 0.016), T.on(hip * 0.55, 0.720 * h, 0.013, 1), T.on(0.0, 0.650 * h, 0.013, 1), T.on(-hip * 0.55, 0.590 * h, 0.013, 1),
            Vector((-hip - 0.05, 0.03, 0.53 * h))]
    p.strap(kit, T, "prop", path, c["belt"], 0.012, lod)
    kit.torso = False


def door_prop(kit, T, spec, c, j, head, lod):
    """A big door key on the belt and a whistle on a cord."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    kit.torso = True
    top = Vector((-hip - 0.030, -0.030, 0.462 * h))
    n, m = (8, 4) if lod == 0 else (5, 3)
    kit.torus("prop", top + Vector((-0.012, 0, -0.035 * u)), (0, 1, 0), (0, 0, 1), 0.040 * u, 0.040 * u, 0.012, n, m, c["brass"], "Hips")
    kit.tube("prop", [top + Vector((-0.012, 0, -0.072 * u)), top + Vector((-0.012, 0, -0.200 * u))], 0.014, m, c["brass"], "Hips")
    for dz in (0.160, 0.192):
        kit.tube("prop", [top + Vector((-0.012, 0, -dz * u)), top + Vector((-0.012, -0.045, -dz * u))], 0.012, m, c["brass"], "Hips")
    if lod < 2:
        bottom = T.on(-0.052 * u, 0.584 * h, 0.034)
        kit.ellipsoid("prop", bottom, (0.028 * u, 0.020, 0.018 * u), 8 if lod == 0 else 5, 4 if lod == 0 else 3, c["steel"], T.weight(bottom.z))
        for k in (-1, 1):
            path = [bottom, T.on(-0.052 * u + k * 0.030 * u, 0.660 * h, 0.028), T.on(k * 0.070 * u, 0.744 * h, 0.022)]
            kit.tube("prop", path, 0.006, 3, c["capband"], [T.weight(q.z) for q in path])
    kit.torso = False


def mechanic_prop(kit, T, spec, c, j, head, lod):
    """A tool belt: two pouches, a big spanner and two screwdrivers."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    kit.torso = True
    p.band(kit, T, 0.430 * h, 0.462 * h, c["leather"], 0.022, (16, 10, 8)[lod], group="prop")
    for side in (-1, 1):
        hip_box(kit, T, spec, c, lod, side, 0.425, (0.13, 0.075, 0.13), c["leather"], c["leatherdark"], y=-0.045)
    sides = (6, 4, 3)[lod]
    a = Vector((hip + 0.085, -0.045, 0.400 * h))
    b = a + Vector((0.030, -0.010, 0.300 * u))
    kit.tube("prop", [a, b], 0.019 * u, sides, c["steel"], "Hips")
    jaw = b + Vector((0.004, 0, 0.030 * u))
    if lod < 2:
        kit.torus("prop", jaw, (0, 1, 0), (0, 0, 1), 0.038 * u, 0.042 * u, 0.017, 8 if lod == 0 else 6, 4 if lod == 0 else 3, c["steel"], "Hips")
        for k, colour in ((-1, c["role"]), (1, c["brass"])):
            base = Vector((-hip - 0.070, -0.045 + k * 0.030, 0.445 * h))
            kit.tube("prop", [base, base + Vector((-0.006, 0, 0.080 * u))], 0.018, sides, colour, "Hips")
            kit.tube("prop", [base + Vector((-0.006, 0, 0.080 * u)), base + Vector((-0.008, 0, 0.130 * u))], 0.008, 3, c["steel"], "Hips")
    else:
        kit.ellipsoid("prop", jaw, (0.02, 0.045, 0.045), 4, 3, c["steel"], "Hips")
    kit.torso = False


def roof_prop(kit, T, spec, c, j, head, lod):
    """A coil of rope on the right hip."""
    h, u = spec["h"], T.u
    hip = spec["torso"][0] * u
    kit.torso = True
    segs, sides = ((14, 5), (9, 4), (6, 3))[lod]
    for i, r in enumerate((0.105, 0.092, 0.110)[: 3 if lod == 0 else 1]):
        centre = Vector((-(hip + 0.040 + 0.020 * i), 0.010 - 0.012 * i, 0.440 * h - 0.008 * i))
        kit.torus("prop", centre, (0, 1, 0), (0, 0, 1), r * u, r * u * 1.08, 0.019 if lod < 2 else 0.03, segs, sides, c["rope"], "Hips")
    if lod < 2:
        kit.tube("prop", [Vector((-(hip + 0.062), 0.0, 0.440 * h + 0.085 * u)), Vector((-(hip + 0.062), 0.0, 0.440 * h + 0.135 * u))], 0.030 * u, sides, c["role"], "Hips")
    kit.torso = False


def entertainer_prop(kit, T, spec, c, j, head, lod):
    """A microphone in the right hand."""
    hand = p.grip(j, "R") + Vector((0, -0.058, 0))
    kit.arm = True
    n = (7, 5, 3)[lod]
    kit.tube("prop", [hand + Vector((-0.065, 0, 0)), hand + Vector((0.085, 0, 0))], [0.016, 0.022], n, c["capband"], "HandR")
    ball = hand + Vector((0.135, 0, 0))
    kit.ellipsoid("prop", ball, (0.052, 0.046, 0.046), (9, 6, 5)[lod], (6, 4, 3)[lod], c["steel"], "HandR")
    if lod < 2:
        kit.torus("prop", ball + Vector((-0.040, 0, 0)), (0, 1, 0), (0, 0, 1), 0.026, 0.026, 0.008, 8 if lod == 0 else 5, 3, c["role"], "HandR")
    kit.arm = False


def supervisor_prop(kit, T, spec, c, j, head, lod):
    """A clipboard in the left hand."""
    hand = p.grip(j, "L") + Vector((0, -0.062, 0.028))
    kit.arm = True
    centre = hand + Vector((0.085, 0, 0))
    p.rounded_box(kit, "prop", centre, (0.270, 0.200, 0.020), c["wood"], "HandL", lod=max(lod, 1), soft=0.35)
    p.rounded_box(kit, "prop", centre + Vector((0.008, 0, 0.013)), (0.222, 0.168, 0.010), c["paper"], "HandL", lod=max(lod, 1), soft=0.3)
    if lod < 2:
        p.rounded_box(kit, "prop", centre + Vector((-0.112, 0, 0.019)), (0.030, 0.090, 0.018), c["brass"], "HandL", lod=1, soft=0.4)
        if lod == 0:
            for i, width in enumerate((0.120, 0.135, 0.095)):
                y = 0.0
                q = [centre + Vector((-0.055 + 0.050 * i + dx, y + dy, 0.0195)) for dx, dy in ((0, -width / 2), (0.014, -width / 2), (0.014, width / 2), (0, width / 2))]
                kit.add("prop", q, [(0, 1, 2, 3)], c["inkline"], "HandL", outward=lambda v: Z)
    kit.arm = False


# ------------------------------------------------------------------ heads and hats
def moustache(size, droop):
    return lambda kit, c, head, lod: p.moustache(kit, c, head, lod, size, droop)


def driver_hair(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod, "buzz", 1.07)
    for k in (-1, 1):          # sideburns
        if lod < 2:
            p.lock(kit, group, head, [head.at(math.radians(t), math.radians(k * a), s) for t, a, s in ((62, 74, 1.07), (90, 70, 1.09), (112, 64, 1.05))],
                   0.026 * head.f, 0.014 * head.f, c["hair"], 4)
    p.cap(kit, c, group, head, lod, tilt=-10)


def driver_hair_b(kit, c, group, head, lod):
    p.hair_bald_sides(kit, c, group, head, lod, combover=False)
    p.cap(kit, c, group, head, lod, tilt=-18, turn=8)


def capped(base, **options):
    """A hairstyle worn under the uniform cap."""
    def make(kit, c, group, head, lod):
        base(kit, c, group, head, lod)
        p.cap(kit, c, group, head, lod, **options)
    return make


def under(line="short", scale=1.085):
    return lambda kit, c, group, head, lod: p.cap_hair(kit, c, group, head, lod, line, scale)


def ponytail_capped(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    root = head.at(math.radians(80), math.pi, 1.12)
    for n, (dx, width) in enumerate(((0.0, 0.050), (-0.038, 0.032), (0.038, 0.032))):
        if lod == 2 and n:
            continue
        path = [root, root + Vector((dx * 0.8, 0.085, 0.000)), root + Vector((dx * 1.5, 0.105, -0.120)), root + Vector((dx * 1.2, 0.075, -0.230 - 0.02 * n))]
        p.lock(kit, group, head, path, width * head.f, width * 0.8 * head.f, c["hairshade"] if n else c["hair"], (6, 4, 3)[lod])
    if lod < 2:
        kit.torus(group, root + Vector((0, 0.022, 0)), (1, 0, 0), (0, 0.25, 1), 0.030, 0.030, 0.012, 8 if lod == 0 else 5, 3, c["role"], "Head")
    p.cap(kit, c, group, head, lod, tilt=-10)


def bob_capped(kit, c, group, head, lod):
    p.hair_bob(kit, c, group, head, lod)
    p.cap(kit, c, group, head, lod, tilt=-13, height=1.12)


def puffs_capped(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod, "buzz", 1.09)
    for s in (-1, 1):
        spots = [(58, s * 118, 1.34)] + [(58 + dt, s * 118 + dp, 1.34) for dt, dp in ((-17, 0), (18, 0), (0, -22), (0, 24))]
        p.ball_hair(kit, c, group, head, lod, spots, 0.050)
    p.cap(kit, c, group, head, lod, tilt=-10)


def braids_capped(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    p.braids(kit, c, group, head, lod)
    p.cap(kit, c, group, head, lod, tilt=-8)
    p.goggles(kit, c, group, head, lod)


def spikes_backwards(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    p.locks(kit, c, group, head, lod, p.fringe((-24, -4, 18), (-42, -8, 30), 34, 62, 1.12, 1.16), 0.032, 0.018)
    p.braids(kit, c, group, head, lod, beads=3)
    p.cap(kit, c, group, head, lod, backwards=True, tilt=-10)
    p.goggles(kit, c, group, head, lod)


def afro_capped(kit, c, group, head, lod):
    line = [(0, 0.74), (40, 0.55), (65, 0.20), (90, -0.05), (120, -0.35), (180, -0.50)]
    p.shell(kit, c, group, head, lod, line, 1.12)
    p.ball_hair(kit, c, group, head, lod, p.curl_spots(((42, 10, 1.30), (66, 11, 1.32), (90, 9, 1.28), (112, 7, 1.18))), 0.060)
    p.cap(kit, c, group, head, lod, tilt=-14, turn=-12, height=1.30)


def mohawk_capped(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod, "buzz", 1.05)
    p.locks(kit, c, group, head, lod, p.fringe((-20, 0, 20), (-50, -30, -6), 40, 66, 1.13, 1.20), 0.038, 0.022)
    p.ball_hair(kit, c, group, head, lod, [(96, a, 1.14) for a in (-150, -120, 120, 150, 180)], 0.046)
    p.cap(kit, c, group, head, lod, tilt=-22, height=1.10)


def topknot_capped(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    knot = head.at(math.radians(96), math.pi, 1.30)
    kit.ellipsoid(group, knot, (0.076 * head.f, 0.070 * head.f, 0.072 * head.f), (9, 7, 5)[lod], (6, 4, 3)[lod], c["hair"], "Head",
                  lumps=None if lod == 2 else lambda t, q: 1.0 + 0.10 * math.cos(3 * q + 5 * t) * math.sin(t))
    p.cap(kit, c, group, head, lod, tilt=-6)


def braids_only(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    p.braids(kit, c, group, head, lod)


def spikes_only(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    p.locks(kit, c, group, head, lod, p.fringe((-24, -4, 18), (-42, -8, 30), 34, 62, 1.12, 1.16), 0.032, 0.018)
    p.braids(kit, c, group, head, lod, beads=3)


def afro_only(kit, c, group, head, lod):
    line = [(0, 0.74), (40, 0.55), (65, 0.20), (90, -0.05), (120, -0.35), (180, -0.50)]
    p.shell(kit, c, group, head, lod, line, 1.12)
    p.ball_hair(kit, c, group, head, lod, p.curl_spots(((42, 10, 1.30), (66, 11, 1.32), (90, 9, 1.28), (112, 7, 1.18))), 0.060)


def conductor_hair(kit, c, group, head, lod):
    p.cap_hair(kit, c, group, head, lod)
    spots = [(t, a, 1.14) for t, a in ((58, -96), (58, 96), (80, -112), (80, 112), (96, -138), (96, 138), (100, 180), (78, -160), (78, 160), (54, -62), (54, 62))]
    p.ball_hair(kit, c, group, head, lod, spots, 0.040)
    p.cap(kit, c, group, head, lod, tilt=-13)


def conductor_hair_b(kit, c, group, head, lod):
    p.hair_bald_sides(kit, c, group, head, lod, combover=False)
    p.ball_hair(kit, c, group, head, lod, [(t, a, 1.13) for t, a in ((74, -92), (74, 92), (92, -126), (92, 126))], 0.044)
    p.cap(kit, c, group, head, lod, tilt=-20, turn=-10)


def mechanic_head(kit, c, head, lod):
    p.beard(kit, c, head, lod, 1.02)


def conductor_head(kit, c, head, lod):
    p.freckles(kit, c, head, lod)
    p.moustache(kit, c, head, lod, 0.9, -0.006)


def roof_head(kit, c, head, lod):
    p.freckles(kit, c, head, lod)
    cast.earrings(kit, c, head, c["role"], 0.014)


def door_head(kit, c, head, lod):
    cast.hoops(kit, c, head, lod)


def supervisor_head(kit, c, head, lod):
    cast.earrings(kit, c, head, c["white"], 0.019)


def entertainer_head(kit, c, head, lod):
    p.moustache(kit, c, head, lod, 0.85, -0.020)


# ------------------------------------------------------------------ outlines: one shape per role, told apart before any colour
def panel(kit, T, spec, lod, z_low, flare_x, flare_y, a0, a1, colour, lift=0.012, z_top=0.490):
    """Cloth hanging from the belt between two angles (-90 degrees is the front), carried by the thighs like a coat skirt."""
    h, u = spec["h"], T.u
    n = (14, 8, 5)[lod]
    angles = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    top = [T.point(z_top * h, a, lift) for a in angles]
    low = [Vector((flare_x * u * math.cos(a), flare_y * u * math.sin(a), z_low * h)) for a in angles]
    steps = (0.0, 0.3, 0.65, 1.0) if lod < 2 else (0.0, 1.0)
    rings = [[a.lerp(b, t) for a, b in zip(top, low)] for t in steps]
    verts = [v for r in rings for v in r]
    m = n + 1
    faces = [(r * m + i, r * m + i + 1, (r + 1) * m + i + 1, (r + 1) * m + i) for r in range(len(rings) - 1) for i in range(n)]
    weights = []
    for t, ring in zip(steps, rings):
        for v in ring:
            share = 0.85 * min(1.0, t * 1.3)
            left = max(0.0, min(1.0, 0.5 + v.x / (0.20 * u)))
            weights.append({"Hips": 1.0 - share, "UpperLegL": share * left, "UpperLegR": share * (1.0 - left)} if share else "Hips")
    kit.add("body", verts, faces, colour, weights, outward=T.outward)


def driver_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    cast.coat_skirt(kit, T, spec, c, lod, 0.372, 0.262, 0.188)          # a thigh-length reefer jacket
    if lod < 2:
        cast.lapels(kit, T, spec, c["capband"], lod, z_low=0.600)


def navigator_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    cast.coat_skirt(kit, T, spec, c, lod, 0.418, 0.222, 0.162)          # an anorak with its hood down
    h, u = spec["h"], T.u
    back = T.point(0.730 * h, math.pi / 2, 0.045)
    kit.ellipsoid("body", back, (0.135 * u, 0.078 * u, 0.098 * u), (12, 8, 6)[lod], (7, 5, 3)[lod], c["top"], "Chest")
    if lod < 2:
        kit.ellipsoid("body", back + Vector((0, -0.006 * u, 0.062 * u)), (0.108 * u, 0.060 * u, 0.034 * u), (12, 8, 6)[lod], 4, c["role"], "Chest")


def conductor_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    panel(kit, T, spec, lod, 0.318, 0.250, 0.235, -158, -22, c["apron"], lift=0.026)          # a money apron
    if lod < 2:
        panel(kit, T, spec, lod, 0.425, 0.262, 0.250, -130, -50, c["leather"], lift=0.033)


def door_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    h = spec["h"]
    cast.vest(kit, T, 0.452 * h, 0.722 * h, c["hivis"], 0.008, 0.20, lod)          # high visibility, under the sash
    if lod < 2:
        for z in (0.500, 0.540):
            p.band(kit, T, z * h, (z + 0.016) * h, c["reflect"], 0.0095, (16, 10, 8)[lod], arc=(-math.pi / 2 + 0.22, math.tau - 0.44))


def mechanic_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    h, u = spec["h"], T.u
    p.patch(kit, T, -0.108 * u, 0.108 * u, 0.455 * h, 0.628 * h, c["legs"], lift=0.0245)          # a bib over the shirt
    for k in (-1, 1):
        p.ribbon(kit, T, [(k * 0.092 * u, 0.620 * h), (k * 0.124 * u, 0.734 * h)], 0.040 * u, c["legs"], lift=0.027)
        if lod < 2:
            p.disc(kit, T, k * 0.092 * u, 0.616 * h, 0.017 * u, c["brass"], 0.030, 8 if lod == 0 else 5)


def roof_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    h, u = spec["h"], T.u
    if lod < 2:          # climbing harness
        for k in (-1, 1):
            p.ribbon(kit, T, [(k * 0.100 * u, 0.474 * h), (k * 0.108 * u, 0.700 * h)], 0.034 * u, c["leather"], lift=0.022)
        p.band(kit, T, 0.452 * h, 0.488 * h, c["leatherdark"], 0.024, (16, 10, 8)[lod])
    centre = T.point(0.600 * h, math.pi / 2, 0.032)          # a coil of rope on the back
    for n, r in enumerate((0.118, 0.098) if lod == 0 else (0.110,)):
        kit.torus("body", centre + Vector((0, 0.014 * n, 0)), (1, 0, 0), (0, 0, 1), r * u, r * 1.15 * u, 0.020 * u,
                  (14, 9, 7)[lod], (5, 4, 3)[lod], c["rope"], "Chest")


def entertainer_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    cast.bow_tie(kit, T, spec, c["role"], c["brass"], lod, 1.35)
    for a0, a1 in ((38, 86), (94, 142)):          # two tails behind
        panel(kit, T, spec, lod, 0.262, 0.205, 0.215, a0, a1, c["role"])


def supervisor_clothes(kit, T, spec, c, j, lod):
    uniform(kit, T, spec, c, j, lod)
    cast.coat_skirt(kit, T, spec, c, lod, 0.262, 0.262, 0.192)          # the only long coat in the crew
    if lod < 2:
        cast.lapels(kit, T, spec, c["role"], lod, z_low=0.600)


def hard_hat(kit, c, group, head, lod):
    segs = (16, 10, 7)[lod]
    profile = [(1.50, 0.56), (1.48, 0.62), (1.20, 0.66), (1.17, 0.94), (0.96, 1.22), (0.52, 1.38)]
    if lod:
        profile = [profile[i] for i in (0, 2, 3, 5)]
    rings = [[head.c + Vector((head.rx * k * math.sin(math.tau * i / segs), -head.ry * k * math.cos(math.tau * i / segs), head.rz * v)) for i in range(segs)]
             for k, v in profile]
    kit.loft(group, rings, lambda b: c["cap"], "Head", start=head.c + Vector((0, 0, head.rz * 0.6)), end=head.c + Vector((0, 0, head.rz * 1.42)))
    if lod < 2:
        ridge = [head.c + Vector((0, -head.ry * math.sin(a) * 1.18, head.rz * (0.66 + 0.80 * math.cos(a)))) for a in (-1.2, -0.6, 0.0, 0.6, 1.2)]
        kit.tube(group, ridge, 0.014, 4 if lod == 0 else 3, c["rim"], "Head")


def top_hat(kit, c, group, head, lod, base=1.05, lean=0.035):
    segs = (16, 10, 7)[lod]
    profile = [(1.25, base, 0.0), (1.22, base + 0.07, 0.0), (0.82, base + 0.08, 0.0), (0.80, base + 0.16, 0.15), (0.80, base + 0.30, 0.3), (0.90, base + 1.02, 1.0)]
    if lod == 2:
        profile = [profile[i] for i in (0, 2, 4, 5)]
    rings = [[head.c + Vector((head.rx * k * math.sin(math.tau * i / segs) + lean * s, -head.ry * k * math.cos(math.tau * i / segs), head.rz * v))
              for i in range(segs)] for k, v, s in profile]
    colours = [c["capband"]] * (len(rings) - 1)
    colours[-1] = c["cap"] if lod == 2 else c["capband"]
    if lod < 2:
        colours[3] = c["cap"]          # the band in the role's colour
    kit.loft(group, rings, lambda b: colours[b], "Head", start=head.c + Vector((0, 0, head.rz * base)),
             end=head.c + Vector((lean, 0, head.rz * (base + 1.05))))


# ------------------------------------------------------------------ headgear over the hair
def headset_hair(base):
    def make(kit, c, group, head, lod):
        base(kit, c, group, head, lod)
        band = [head.c + Vector((math.sin(math.radians(a)) * head.rx * 1.24, 0.02, math.cos(math.radians(a)) * head.rz * 1.24)) for a in (-88, -55, -25, 0, 25, 55, 88)]
        kit.tube(group, band if lod < 2 else band[::2], 0.015, (5, 4, 3)[lod], c["capband"], "Head")
        for k in (-1, 1):
            kit.ellipsoid(group, head.c + Vector((k * head.rx * 1.24, 0.02, -0.01)), (0.032, 0.052, 0.058), (8, 6, 5)[lod], (5, 4, 3)[lod], c["role"], "Head")
        if lod < 2:
            kit.tube(group, [head.c + Vector((head.rx * 1.24, 0.0, -0.03)), head.c + Vector((head.rx * 1.10, -head.ry * 0.80, -head.rz * 0.42)),
                             head.c + Vector((head.rx * 0.52, -head.ry * 1.10, -head.rz * 0.52))], 0.008, 3, c["capband"], "Head")
    return make


def nav_ponytail(kit, c, group, head, lod):
    p.hair_ponytail(kit, c, group, head, lod)


def hatted(hair, hat, **options):
    def make(kit, c, group, head, lod):
        hair(kit, c, group, head, lod)
        hat(kit, c, group, head, lod, **options)
    return make


# ------------------------------------------------------------------ the eight
def crew(role, *, h, w, hips, stoop, skin, hair, **spec):
    colour = rgb(ROLES[role][1])
    dark = role in (6, 7)
    base = {"top": P(UNIFORM), "legs": P(TROUSERS), "role": P(colour), "rim": P(WHITE, "plastic"), "plate": P(colour, "plastic"),
            "digit": P(WHITE if dark else INK, "plastic"), "shirt": P((0.94, 0.93, 0.88)), "belt": P((0.11, 0.09, 0.08), "plastic"),
            "cap": P(colour), "capband": P((0.08, 0.09, 0.12), "plastic"), "visor": P((0.05, 0.05, 0.07), "plastic"),
            "shoe": P((0.13, 0.10, 0.09), "plastic"), "sole": P((0.30, 0.22, 0.15), "rubber"), "cuff": P(colour), "legtrim": P(TROUSERS),
            "steel": P((0.66, 0.70, 0.74), "metal"), "paper": P((0.95, 0.93, 0.86), "matte"), "leather": P((0.45, 0.27, 0.13), "plastic"),
            "leatherdark": P((0.30, 0.17, 0.08), "plastic"), "rope": P((0.86, 0.70, 0.42)), "screen": P((0.45, 0.82, 0.96), "plastic"),
            "wood": P((0.60, 0.38, 0.18), "wood"), "inkline": P((0.35, 0.40, 0.48), "matte"),
            "apron": P((0.86, 0.82, 0.70)), "hivis": P((0.86, 0.95, 0.12)), "reflect": P((0.80, 0.83, 0.86), "metal"),
            "hat": P(colour), "hatband": P(tuple(v * 0.6 for v in colour))}
    base.update(spec.pop("colours", {}))
    spec.update(colours=base, role=role)
    spec.setdefault("clothes", uniform)
    spec.setdefault("hem", 0.458)
    return dict(h=h, w=w, belly=1.0, hips=hips, stoop=stoop, skin=skin, top=UNIFORM, alt=UNIFORM, legs=TROUSERS, hair=hair, accent=colour,
                crew=True, role=role, spec=spec)


CREW = {
    "crew_driver": crew(1, h=1.74, w=1.08, hips=1.08, stoop=0.01, skin=1, hair=(0.62, 0.60, 0.58),
                        torso=(0.202, 0.214, 0.214, 0.224), depth=(0.148, 0.186, 0.152, 0.132), square=0.88, arm=0.068, leg=0.083, neck=0.078,
                        head=(1.01, 0.93), nose=(0.033, 0.036, 0.031), hand=1.10, face=dict(jaw=1.14, chin=0.95, chin_w=1.22, cheek=0.045, square=0.85, lid=0.78, brow_arch=0.006, mouth_w=0.038, ball=True), clothes=driver_clothes, hair_a=driver_hair, hair_b=driver_hair_b, prop=driver_prop,
                        head_extra=moustache(1.35, 0.024), brow=1.5, eye=0.90, shoe_size=1.06, out=0.030,
                        colours={"glove": P((0.42, 0.24, 0.12), "plastic")}),
    "crew_navigator": crew(2, h=1.85, w=0.93, hips=0.98, stoop=-0.01, skin=2, hair=(0.13, 0.08, 0.07),
                           torso=(0.166, 0.134, 0.166, 0.194), depth=(0.112, 0.100, 0.132, 0.104), square=0.86, arm=0.054, leg=0.071, neck=0.048,
                           head=(0.89, 0.88), nose=(0.018, 0.028, 0.029), hand=0.90, face=dict(jaw=0.82, chin=1.18, chin_w=0.80, cheek=0.008, square=0.85, lips=True, tilt=0.12, brow_arch=0.010, mouth_w=0.032), glasses="round", lashes=True, clothes=navigator_clothes, hair_a=headset_hair(p.hair_ponytail), hair_b=headset_hair(p.hair_bob),
                           prop=navigator_prop, brow=0.85, shoes="boot"),
    "crew_conductor": crew(3, h=1.62, w=1.06, hips=1.14, stoop=0.00, skin=0, hair=(0.78, 0.36, 0.12),
                           torso=(0.214, 0.228, 0.208, 0.208), depth=(0.162, 0.196, 0.152, 0.134), square=0.95, arm=0.064, leg=0.084, neck=0.072,
                           head=(1.08, 0.94), nose=(0.031, 0.034, 0.030), face=dict(jaw=1.14, chin=0.70, chin_w=1.20, cheek=0.085, square=0.94, eye_u=0.051, blush=True, mouth_w=0.040, smile=0.019, ball=True), clothes=conductor_clothes, hair_a=conductor_hair, hair_b=conductor_hair_b, prop=conductor_prop,
                           head_extra=conductor_head, brow=1.1, out=0.042),
    "crew_door": crew(4, h=1.73, w=1.10, hips=1.02, stoop=-0.02, skin=3, hair=(0.09, 0.06, 0.05),
                      torso=(0.166, 0.140, 0.180, 0.222), depth=(0.116, 0.106, 0.142, 0.118), square=0.80, arm=0.062, leg=0.079, neck=0.058,
                      head=(0.95, 0.90), nose=(0.028, 0.026, 0.025), hand=0.95, face=dict(jaw=0.94, chin=1.10, chin_w=0.95, cheek=0.020, square=0.81, lips=True, tilt=0.10, brow_arch=0.012, brow_slope=0.006, mouth_w=0.037, smile=0.017), sleeves="short", lashes=True, clothes=door_clothes, hair_a=puffs_capped, hair_b=topknot_capped,
                      prop=door_prop, head_extra=door_head, shoes="boot", out=0.020),
    "crew_mechanic": crew(5, h=1.70, w=1.24, hips=1.06, stoop=0.02, skin=1, hair=(0.24, 0.12, 0.06),
                          torso=(0.188, 0.194, 0.232, 0.262), depth=(0.138, 0.152, 0.164, 0.140), square=0.80, arm=0.082, leg=0.090, neck=0.092,
                          head=(1.05, 0.92), nose=(0.033, 0.032, 0.031), face=dict(jaw=1.28, mouth_lift=0.019, chin=1.10, chin_w=1.42, cheek=0.008, square=0.74, eye_rv=0.0170, brow_gap=0.016, mouth_w=0.040), sleeves="short", hand=1.25, clothes=mechanic_clothes, hair_a=cast.beanie,
                          hair_b=hatted(under("buzz", 1.05), cast.beanie), prop=mechanic_prop, head_extra=mechanic_head, brow=1.45, eye=0.90, shoes="boot", shoe_size=1.14, out=0.022,
                          colours={"legs": P((0.34, 0.45, 0.47)), "legtrim": P((0.24, 0.32, 0.34))}),
    "crew_roof": crew(6, h=1.57, w=1.00, hips=0.96, stoop=0.00, skin=4, hair=(0.52, 0.17, 0.09),
                      torso=(0.146, 0.132, 0.162, 0.188), depth=(0.106, 0.098, 0.118, 0.104), square=0.84, arm=0.055, leg=0.072, neck=0.052,
                      head=(0.97, 0.91), nose=(0.018, 0.024, 0.021), hand=0.90, face=dict(jaw=0.96, chin=0.88, cheek=0.045, square=0.90, lips=True, blush=True, iris="lens", brow_arch=0.012, mouth_w=0.033, smile=0.018, up=0.8), lashes=True, clothes=roof_clothes, hair_a=hatted(braids_only, hard_hat), hair_b=hatted(spikes_only, hard_hat),
                      prop=roof_prop, head_extra=roof_head, eye=1.08, shoes="boot", shoe_size=1.08, hands={"R": (-0.12, -0.26, 0.15)}),
    "crew_entertainer": crew(7, h=1.92, w=0.91, hips=0.90, stoop=-0.02, skin=2, hair=(0.16, 0.07, 0.20),
                             torso=(0.134, 0.124, 0.156, 0.190), depth=(0.102, 0.096, 0.116, 0.102), square=0.82, arm=0.052, leg=0.066, neck=0.048,
                             head=(0.89, 0.89), nose=(0.021, 0.042, 0.035), face=dict(jaw=0.89, chin=1.36, chin_w=0.84, cheek=0.0, square=0.79, brow_gap=0.026, brow_arch=0.018, mouth_w=0.046, smile=0.021), clothes=entertainer_clothes, hair_a=hatted(afro_only, top_hat, base=1.34),
                             hair_b=hatted(p.hair_quiff, top_hat, base=1.10), prop=entertainer_prop, head_extra=entertainer_head,
                             eye=1.08, shoe_size=1.12, hands={"R": (-0.12, -0.27, 0.19)},
                             colours={"shoe": P((0.55, 0.30, 0.66), "plastic"), "sole": P((0.95, 0.94, 0.90), "rubber")}),
    "crew_supervisor": crew(8, h=1.75, w=1.02, hips=1.08, stoop=-0.03, skin=0, hair=(0.72, 0.74, 0.80),
                            torso=(0.178, 0.156, 0.182, 0.208), depth=(0.126, 0.118, 0.146, 0.114), square=0.72, arm=0.058, leg=0.074, neck=0.056,
                            head=(0.93, 0.90), nose=(0.017, 0.036, 0.035), hand=0.94, face=dict(jaw=0.93, chin=1.25, chin_w=0.86, cheek=0.0, square=0.80, lips=True, lid=0.74, iris="lens", brow_arch=0.006, brow_slope=0.009, mouth_w=0.030, smile=0.004), glasses="square", lashes=True, clothes=supervisor_clothes, hair_a=p.hair_bob,
                            hair_b=p.hair_topknot, prop=supervisor_prop, head_extra=supervisor_head, brow=1.05, eye=0.94, out=0.028,
                            hands={"L": (0.10, -0.26, 0.19)}),
}
