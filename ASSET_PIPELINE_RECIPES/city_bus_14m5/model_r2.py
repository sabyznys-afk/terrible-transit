"""The second detail pass of the 14.5 m city bus (variant "city_r2", layout.R2): larger front lamp clusters, a rear wall with an
engine access hatch, reflectors and a high brake light, and flanks with turn repeaters, side reflectors, service flaps and vents.

No new node names, colliders or colours: every piece goes into a part the game already knows, so the damage, roof-off and LOD rules
apply to it.  What stays when the roof is taken off goes into the lower body and the lamps; what goes with it into body_upper.
Nothing reaches past the bumpers or the mirrors, so the outer dimensions are the city bus's.
"""
import math

from kit import State, rounded_rect
from layout import HALF_L, HALF_W, IN_L, IN_W, V
from model_city import xface, zface

F, R = HALF_L, -HALF_L
SIDES = (("left", -1), ("right", 1))


# ------------------------------------------------------------------ front
def headlights(parts):
    """A cluster that reads from across the street: a bright rim, two large lenses, a tall indicator and a running strip."""
    for side, sx in SIDES:
        head, x = parts[f"headlight_{side}"], sx * V["lamp_x"]
        x0, x1, y0, y1 = x - 0.285, x + 0.285, 0.700, 0.958
        # the housing reaches back into the body, whose corner curves away under its outer end
        head.prism(rounded_rect(x0, x1, y0, y1, 0.085, 3 if State.lod == 0 else 1), F - 0.060, F + 0.018, "rubber", plane="xy",
                   chamfer=0.012, low_edge=False, caps=(False, True))
        if State.lod < 2:
            head.ring(rounded_rect(x0, x1, y0, y1, 0.085, 2), rounded_rect(x0 + 0.020, x1 - 0.020, y0 + 0.020, y1 - 0.020, 0.066, 2),
                      F + 0.006, F + 0.029, "metal", chamfer=0.008)
        for dx, radius in ((-0.160, 0.086), (0.030, 0.078)):
            at = (x + sx * dx, 0.808, F + 0.018)
            head.lathe([(radius + 0.010, -0.004), (radius + 0.007, 0.008), (radius, 0.010), (radius, 0.0)], at, "metal", axis="z", sides=14)
            head.lathe([(radius, 0.002), (radius * 0.90, 0.011), (radius * 0.74, 0.012)], at, "slate_dark", axis="z", sides=14)
            head.lathe([(radius * 0.74, 0.011), (radius * 0.46, 0.020), (0, 0.023)], at, "lamp", axis="z", sides=14, kind="glow")
        head.box((0.102, 0.176, 0.018), (x + sx * 0.196, 0.826, F + 0.026), "lamp_amber", r=0, kind="glow")
        a, b = sorted((x - sx * 0.215, x + sx * 0.115))
        zface(head, F + 0.0295, a, b, 0.913, 0.934, "lamp", 1, kind="glow")


# ------------------------------------------------------------------ rear
def _back_frame(part, x0, x1, y0, y1, corner, width, depth, colour):
    """A raised frame on the rear wall: the shut line of a hatch."""
    n = 2 if State.lod == 0 else 1
    part.ring(rounded_rect(x0, x1, y0, y1, corner, n),
              rounded_rect(x0 + width, x1 - width, y0 + width, y1 - width, max(0.01, corner - width), n),
              0.0, depth, colour, chamfer=0, mapping=lambda p, d: (p[0], p[1], R - d))


def rear_wall(upper):
    """Above the engine lid: the second access hatch with its intake, hinges and latches, panel joints, reflectors and a wiper."""
    for x in (-0.866, 0.866):
        zface(upper, R - 0.002, x - 0.005, x + 0.005, 1.10, 2.50, "panel_dark", -1)
    zface(upper, R - 0.0022, -0.866, 0.866, 1.868, 1.882, "panel_dark", -1)
    for x in (-0.928, 0.928):                            # corner reflectors over the lamp columns
        upper.box((0.076, 0.230, 0.030), (x, 1.575, R + 0.006), "rubber", r=0)
        zface(upper, R - 0.0095, x - 0.026, x + 0.026, 1.485, 1.665, "red", -1)
    if State.lod == 2:
        zface(upper, R - 0.004, -0.52, 0.52, 1.560, 1.740, "slate_dark", -1)
        return
    _back_frame(upper, -0.745, 0.745, 1.285, 1.815, 0.060, 0.018, 0.010, "slate")
    zface(upper, R - 0.004, -0.50, 0.50, 1.575, 1.725, "slate_dark", -1)          # the intake for the engine's air
    _back_frame(upper, -0.525, 0.525, 1.555, 1.745, 0.030, 0.022, 0.016, "metal_dark")
    for i in range(3):
        upper.box((0.98, 0.014, 0.012), (0, 1.613 + i * 0.037, R - 0.008), "metal", r=0)
    for x in (-0.46, 0.46):
        upper.box((0.17, 0.034, 0.026), (x, 1.818, R - 0.010), "metal_dark", r=0)          # hinges
        upper.box((0.105, 0.064, 0.022), (x, 1.352, R - 0.009), "metal", r=0)              # quarter-turn latches
        zface(upper, R - 0.0205, x - 0.030, x + 0.030, 1.345, 1.359, "ink", -1)
    upper.box((0.20, 0.036, 0.024), (0, 1.352, R - 0.010), "slate_dark", r=0)              # the hand grip
    # the rear window's wiper, parked along the foot of the glass
    upper.cyl(0.030, 0.030, (0.02, 1.935, R - 0.014), "rubber", axis="z", sides=8, bevel=0)
    upper.tube([(0.02, 1.935, R - 0.024), (0.34, 2.050, R - 0.030)], 0.011, "rubber", sides=4)
    upper.tube([(0.09, 2.040, R - 0.026), (0.60, 2.062, R - 0.026)], 0.012, "rubber", sides=4)


def rear_lamps(parts):
    """The high brake light over the window: each half of the lenses belongs to a tail light and lights with it.  The black housing
    is in body_upper, so that only the thin lenses are left, as on the city bus, when the roof is taken off."""
    parts["body_upper"].box((0.690, 0.062, 0.024), (0, 2.526, R - 0.006), "rubber", r=0)
    for side, sx in SIDES:
        tail = parts[f"tail_light_{side}"]
        if State.lod < 2:
            for k in range(3):
                tail.box((0.088, 0.034, 0.012), (sx * (0.060 + k * 0.100), 2.526, R - 0.022), "red", r=0, kind="glow")
        else:
            zface(tail, R - 0.019, min(0, sx * 0.30), max(0, sx * 0.30), 2.510, 2.542, "red", -1, kind="glow")


def engine_lid(grille):
    """On the lower engine lid: its hinges and catches, and the tail pipe under the bumper."""
    if State.lod == 2:
        return
    for x in (-0.48, 0.48):
        grille.box((0.15, 0.030, 0.024), (x, 1.236, R - 0.010), "metal_dark", r=0)
    for x in (-0.615, 0.615):
        grille.cyl(0.028, 0.014, (x, 0.792, R - 0.016), "metal", axis="z", sides=8, bevel=0)
        zface(grille, R - 0.0235, x - 0.016, x + 0.016, 0.787, 0.797, "ink", -1)
    at = (0.74, 0.280, R + 0.012)                       # an open tube: the wall, the lip and the dark bore
    grille.lathe([(0.062, 0.055), (0.062, -0.052), (0.054, -0.058), (0.046, -0.052)], at, "metal", axis="z", sides=12)
    grille.lathe([(0.046, -0.052), (0, -0.040)], at, "ink", axis="z", sides=12)


# ------------------------------------------------------------------ cab
def pillar_trim(part):
    """What the seated driver has ahead on the left: the front corner pillar, which was one flat slate slab.  Everything stays
    below the driver's station plate (y 2.03) and flat against the wall."""
    w = -IN_W                                            # the pillar's inner face; it looks along +x
    z0, z1 = IN_L - 0.585, IN_L - 0.215                  # the flat of the pillar, between the side window and the corner
    part.prism(rounded_rect(z0, z1, 1.17, 1.96, 0.055, 2 if State.lod == 0 else 1), w - 0.004, w + 0.012, "slate_dark", plane="zy",
               chamfer=0.005, caps=(False, True))
    xface(part, w + 0.0128, z0 + 0.022, z1 - 0.022, 1.192, 1.938, "slate", 1)
    for i in range(5):                                   # the cab heater's grille
        y = 1.235 + i * 0.043
        xface(part, w + 0.0136, z0 + 0.120, z1 - 0.045, y, y + 0.018, "ink", 1)
    # the grab handle beside the side window
    z = z0 + 0.052
    part.tube([(w + 0.010, 1.400, z), (w + 0.072, 1.435, z), (w + 0.072, 1.845, z), (w + 0.010, 1.880, z)], 0.017, "yellow",
              sides=6, fillet=0.030)
    for y in (1.400, 1.880):
        part.cyl(0.030, 0.012, (w + 0.017, y, z), "metal", axis="x", sides=8, bevel=0)
    # the route card under its clip
    a, b = z0 + 0.130, z1 - 0.040
    xface(part, w + 0.0145, a - 0.012, b + 0.012, 1.655, 1.915, "wood_dark", 1)
    xface(part, w + 0.0158, a, b, 1.670, 1.895, "paper", 1)
    xface(part, w + 0.0166, a + 0.012, b - 0.012, 1.852, 1.880, "teal", 1)
    for i in range(6):
        y = 1.822 - i * 0.026
        xface(part, w + 0.0166, a + 0.016, a + 0.044, y, y + 0.008, "red" if i == 2 else "ink", 1)
        xface(part, w + 0.0166, a + 0.054, b - 0.016 - (i % 3) * 0.018, y, y + 0.008, "slate_dark", 1)
    part.box((0.018, 0.026, 0.052), (w + 0.022, 1.908, (a + b) / 2), "metal", r=0)
    # the radio handset in its cradle, with the coiled cord down to the socket
    hz = z0 + 0.215
    part.box((0.030, 0.060, 0.075), (w + 0.027, 1.560, hz), "slate_dark", r=0)
    part.box((0.042, 0.135, 0.058), (w + 0.062, 1.560, hz), "rubber", r=0.016)
    for i in range(3):
        xface(part, w + 0.0837, hz - 0.018, hz + 0.018, 1.578 + i * 0.013, 1.584 + i * 0.013, "metal", 1)
    part.box((0.012, 0.040, 0.014), (w + 0.062, 1.552, hz - 0.034), "amber", r=0)
    if State.lod == 0:
        turns, steps = 7, 8
        cord = [(w + 0.050 + 0.011 * math.cos(2 * math.pi * i / steps), 1.492 - 0.190 * i / (turns * steps),
                 hz + 0.011 * math.sin(2 * math.pi * i / steps)) for i in range(turns * steps + 1)]
        part.tube([(w + 0.062, 1.494, hz)] + cord + [(w + 0.016, 1.285, hz)], 0.0045, "rubber", sides=4)


def cab_side(part):
    """The wall at the driver's left hand: a switch console with a cup under the side window, the sliding pane's frame in the
    window and the lowered sun blind over the driver's side of the windscreen."""
    w = -IN_W
    z0, z1 = IN_L - 1.50, IN_L - 0.66
    part.box((0.090, 0.150, z1 - z0), (w + 0.044, 0.935, (z0 + z1) / 2), "slate_dark", r=0.024)
    part.box((0.076, 0.014, z1 - z0 - 0.050), (w + 0.047, 1.015, (z0 + z1) / 2), "slate", r=0)
    for i, colour in enumerate(("screen", "lamp_amber", "screen", "lamp", "lamp_amber")):
        z = z1 - 0.10 - i * 0.072
        part.box((0.040, 0.016, 0.046), (w + 0.048, 1.028, z), "rubber", r=0)
        part.box((0.012, 0.004, 0.022), (w + 0.048, 1.038, z), colour, r=0, kind="glow")
    cz = z0 + 0.135                                      # the cup in its ring
    part.torus(0.042, 0.008, (w + 0.050, 1.040, cz), "metal", sides=12, section=4)
    part.cyl(0.033, 0.090, (w + 0.050, 1.055, cz), "off_white", sides=10, bevel=0)
    part.cyl(0.035, 0.018, (w + 0.050, 1.105, cz), "red", sides=10, bevel=0)
    # the side window's sliding pane: a rail across and one upright with its catch
    za, zb = IN_L - 2.21, IN_L - 0.61
    x = w - 0.030
    part.box((0.022, 0.030, zb - za), (x, 1.965, (za + zb) / 2), "rubber", r=0)
    part.box((0.022, 0.715, 0.034), (x, 1.607, za + 0.80), "rubber", r=0)
    part.box((0.026, 0.095, 0.022), (x + 0.014, 1.600, za + 0.845), "metal", r=0)
    # the sun blind, pulled a short way down
    x0, x1, zs = -1.015, -0.300, IN_L - 0.085
    part.box((x1 - x0, 0.165, 0.008), ((x0 + x1) / 2, 2.385, zs), "slate_dark", r=0)
    part.box((x1 - x0 + 0.02, 0.020, 0.022), ((x0 + x1) / 2, 2.296, zs), "metal_dark", r=0)
    part.tube([(x1 - 0.05, 2.290, zs - 0.012), (x1 - 0.05, 2.235, zs - 0.012)], 0.004, "metal", sides=4)
    part.cyl(0.012, 0.022, (x1 - 0.05, 2.224, zs - 0.012), "amber", sides=6, bevel=0)


# ------------------------------------------------------------------ flanks
def _side_frame(part, sx, z0, z1, y0, y1, width, depth, colour):
    part.ring(rounded_rect(z0, z1, y0, y1, 0.035, 1), rounded_rect(z0 + width, z1 - width, y0 + width, y1 - width, 0.025, 1),
              0.0, depth, colour, chamfer=0, mapping=lambda p, d: (sx * (HALF_W + 0.001 + d), p[1], p[0]))


def repeater(part, sx, z, y):
    """A side turn signal: an amber lens standing proud of a black seat."""
    part.prism(rounded_rect(z - 0.105, z + 0.105, y - 0.048, y + 0.048, 0.042, 2), sx * (HALF_W - 0.004), sx * (HALF_W + 0.018),
               "rubber", plane="zy", chamfer=0, caps=(sx < 0, sx > 0))
    part.box((0.018, 0.052, 0.148), (sx * (HALF_W + 0.022), y, z), "lamp_amber", r=0, kind="glow")


def reflector(part, sx, z, colour):
    """A side marker reflector in a metal surround, low on the skirt, clear of the service flaps.  It does not glow."""
    part.box((0.012, 0.064, 0.165), (sx * (HALF_W + 0.003), 0.388, z), "metal", r=0)
    xface(part, sx * (HALF_W + 0.0095), z - 0.068, z + 0.068, 0.368, 0.408, colour, sx)


def flanks(lower):
    for sx, z0, z1 in V["hatches"]:                      # service flaps: a dark shut line and two catches
        _side_frame(lower, sx, z0, z1, 0.622, 0.908, 0.015, 0.006, "ink")
        for z in (z0 + 0.17, z1 - 0.17):
            lower.box((0.012, 0.028, 0.075), (sx * (HALF_W + 0.004), 0.857, z), "metal", r=0)
    for sx in (-1, 1):
        for i, z in enumerate(V["marker_z"]):
            reflector(lower, sx, z, "red" if i == 0 else "lamp_amber")        # the rearmost one is red
        for z in (5.17, 2.20 if sx > 0 else 1.55, -6.62):
            repeater(lower, sx, z, 0.842)
        # the engine bay's side vent, behind the last axle
        xface(lower, sx * (HALF_W + 0.002), -6.34, -5.84, 0.640, 0.905, "slate_dark", sx)
        _side_frame(lower, sx, -6.37, -5.81, 0.612, 0.933, 0.034, 0.009, "teal_dark")
        for k in range(4):
            lower.box((0.012, 0.022, 0.46), (sx * (HALF_W + 0.006), 0.680 + k * 0.062, -6.09), "metal_dark", r=0)


def build(parts):
    headlights(parts)
    rear_wall(parts["body_upper"])
    rear_lamps(parts)
    engine_lid(parts["rear_engine_grille"])
    if State.lod < 2:
        flanks(parts["body_lower"])
        pillar_trim(parts["interior_lining"])
        cab_side(parts["interior_lining"])
