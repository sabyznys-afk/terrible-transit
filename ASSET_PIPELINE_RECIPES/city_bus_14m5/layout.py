"""The one source of every position that matters to play: Game/Assets/Layout/<bus>_layout.json.

The recipe builds five buses and one variant.  TT_BUS selects one ("city" by default, "city_r2", "minibus", "regional", "highway",
"party"); positions that the layout file does not
carry (axles, windows, trim) are in BUSES below.  The city values are the literal numbers the model was first built with,
so its output does not change.
"""
import json
import os
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]

CITY = dict(
    asset="TT_CityBus14", folder="CityBus14", layout="city_bus_layout.json", reports="city_bus_14m5", sculta="collision.sculta",
    axles={"f": 4.40, "m": -3.95, "r": -5.20},          # radius chosen so the rear wheel boxes stay under the seat cushions
    windows={
        "right": [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 0.55), (2.05, 3.7), (3.8, 5.4)],
        "left": [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 1.4), (1.5, 3.1), (3.2, 4.8), (4.9, 6.5)],
    },
    windscreen=(1.09, 1.10, 2.45), rear_window=(0.90, 1.99, 2.45),       # half width, bottom, top
    wheel_x=1.09, well_x=0.90,
    # shell
    mask_front=1.2, mask_rear=1.02, band_z=(-7.1, 6.4), pan=(1.8, 14.0), pan_x=1.06, pan_z=7.0, rear_glass=1.82,
    # outside
    bumper_corner=1.165, lamp_x=0.78, sign_front=(1.90, 1.82, 0.74), side_sign_z=4.55,
    mirror_x=(1.19, 1.40, 1.43, 1.205),
    skirt_z=6.85, drip=13.7, rib_x=1.0, ribs=((-1.7, 2.8), (4.65, 6.75)), vents=(1.55, 5.75), aerial=(-0.72, 6.35),
    hatches=((-1, -2.9, -1.75), (-1, -1.6, -0.45), (-1, 0.0, 1.0), (-1, 2.1, 3.5), (1, -2.9, -1.75), (1, -0.95, 0.35),
             (1, 2.45, 3.55), (-1, 5.3, 6.4)),
    marker_z=(-6.55, -3.0, -0.9, 3.0, 5.35), filler_z=-2.35,
    bag_step=0.58, bag_length=1.0,
    # cabin
    floor_edge=1.07, joints=tuple(-5.4 + 1.8 * k for k in range(7)), manholes=(-2.45, 3.25, -6.0), sill_x=(1.215, 1.13),
    split_front_box=4.50, rail_x=0.46, rail_z=(-6.1, 5.3), rail_posts=(-3.3, -1.0, 1.9, 3.5), pole_x=1.12,
    lamp_rows=(8, -6.5, 6.1), lamp_strip_x=0.70, duct=(2.10, 1.30, -0.39),
    ramp=(0.92, 1.14, 0.90, 0.7175, 1.10, 9),
    # stations
    plate_driver=(-1.030, 6.64), plate_navigator_x=-0.95, plate_wall=1.150, plate_bracket=(1.156, 1.167),
    plate="TT-14",                                      # the number plate, in our own stroke lettering (kit.GLYPHS)
)

MINIBUS = dict(
    CITY,
    asset="TT_Minibus", folder="Minibus", plate="TT-07", layout="minibus_layout.json", reports="minibus", sculta="collision_minibus.sculta",
    axles={"f": 1.05, "r": -2.55},                      # wheelbase 3.6 m, the minibus handling profile's
    windows={
        "right": [(-3.70, -2.6), (-2.5, -1.35), (-1.25, -0.75), (0.45, 1.35), (1.45, 2.35)],
        "left": [(-3.70, -2.6), (-2.5, -1.35), (-1.25, -0.1), (0.0, 1.15), (1.25, 2.3), (2.4, 3.45)],
    },
    windscreen=(1.04, 1.10, 2.45), rear_window=(0.80, 1.99, 2.45),
    wheel_x=1.04, well_x=0.85,
    mask_front=1.15, mask_rear=0.97, band_z=(-3.95, 3.25), pan=(1.70, 7.7), pan_x=1.01, pan_z=3.85, rear_glass=1.62,
    bumper_corner=1.115, lamp_x=0.73, sign_front=(1.72, 1.64, 0.66), side_sign_z=1.4,
    mirror_x=(1.14, 1.35, 1.38, 1.155),
    skirt_z=3.7, drip=7.4, rib_x=0.95, ribs=((-1.2, 1.7), (3.1, 3.6)), vents=(1.28,), aerial=(-0.65, 3.35),
    hatches=((-1, -1.75, -0.6), (-1, -0.45, 0.4), (-1, 1.75, 3.0), (1, -1.9, -0.8), (1, 1.7, 2.35)),
    marker_z=(-3.45, -1.4, 1.9), filler_z=-1.95,
    bag_step=0.43, bag_length=0.65,
    floor_edge=1.02, joints=(-2.7, -0.9, 0.9, 2.7), manholes=(-2.0, 1.25, -3.2), sill_x=(1.165, 1.08),
    split_front_box=9.0, rail_x=0.45, rail_z=(-2.95, 2.15), rail_posts=(-2.15, 1.25), pole_x=1.07,
    lamp_rows=(4, -3.5, 3.3), lamp_strip_x=0.68, duct=(2.0, 1.10, -0.50),
    ramp=(0.87, 1.09, 0.85, 0.6675, 0.80, 7),
    plate_driver=(-0.98, 3.49), plate_navigator_x=-0.90, plate_wall=1.10, plate_bracket=(1.106, 1.117),
)

# The coaches.  Their floor is higher than the city bus's ("lift", read from the layout): everything from the floor up is
# modelled at city heights and raised at the end (make.py), and a skirt with the luggage hold fills the gap underneath.
def coach_windows(right, left):
    return {"right": right, "left": left}


REGIONAL = dict(
    CITY,
    asset="TT_RegionalCoach", folder="RegionalCoach", plate="TT-24", layout="regional_coach_layout.json", reports="regional_coach",
    sculta="collision_regional.sculta",
    axles={"f": 3.10, "r": -2.90},                      # wheelbase 6.0 m, the regional handling profile's
    windows=coach_windows(
        [(-5.0, -3.25), (-3.17, -1.45), (-1.37, -0.95), (0.35, 2.15), (2.23, 3.75)],
        [(-5.0, -3.35), (-3.27, -1.62), (-1.54, 0.11), (0.19, 1.84), (1.92, 3.55), (3.63, 4.9)]),
    window_y=(1.27, 2.40), hopper=False,
    windscreen=(1.08, 1.10, 2.45), rear_window=(0.82, 1.99, 2.45),
    mask_front=1.2, mask_rear=1.0, band_z=(-5.2, 5.1), pan=(1.80, 10.4), pan_x=1.05, pan_z=5.2, rear_glass=1.66,
    side_sign_z=2.9,
    skirt_z=5.1, drip=10.2, ribs=((-1.0, 2.2), (4.3, 4.95)), vents=(), aerial=(-0.72, 4.7),
    hatches=(), marker_z=(-4.9, -1.4, 1.6), filler_z=-4.3,
    joints=(-3.6, -1.8, 0.0, 1.8, 3.6), manholes=(-3.2, 1.6, -4.4),
    split_front_box=9.0, rail_z=(-4.2, 3.3), rail_posts=(-3.0, -0.95, 1.9),
    lamp_rows=(6, -4.9, 4.6), duct=(2.10, 1.20, -0.45),
    plate_driver=(-1.02, 4.89), plate_navigator_x=-0.94,
    sign=("24", "REGION"),
    bays=((-1.95, 2.15),),                              # luggage hold doors between the axles, z from .. to
    stripes="pinstripe",
    paint={"teal": "plum", "teal_dark": "plum_dark", "off_white": "cream", "amber": "tan"},
    seats={"seat_fabric": "plum", "seat_fabric_light": "tan", "teal": "plum_dark"},
    seat_back=0.10,
    rubbing_strip=False,                                # the livery runs where the city bus has its strip
)

HIGHWAY = dict(
    REGIONAL,
    asset="TT_HighwayCoach", folder="HighwayCoach", plate="TT-90", layout="highway_coach_layout.json", reports="highway_coach",
    sculta="collision_highway.sculta",
    axles={"f": 3.90, "m": -3.10, "r": -4.35},          # wheelbase 7.0 m to the drive axle, then a tag axle
    windows=coach_windows(
        [(-6.0, -4.05), (-3.97, -2.02), (-1.94, -1.45), (-0.15, 1.75), (1.83, 3.73), (3.81, 4.75)],
        [(-6.0, -4.1), (-4.02, -2.12), (-2.04, -0.14), (-0.06, 1.84), (1.92, 3.82), (3.9, 5.9)]),
    window_y=(1.33, 2.43),
    rear_window=(0.70, 2.14, 2.45), rear_glass=1.42,
    mask_front=1.2, mask_rear=0.9, band_z=(-6.2, 6.1), pan=(1.80, 12.4), pan_z=6.2,
    side_sign_z=3.9,
    skirt_z=6.1, drip=12.2, ribs=((-0.8, 2.6), (5.0, 5.9)), aerial=(-0.72, 5.6),
    marker_z=(-5.9, -1.4, 2.0), filler_z=-5.2,
    joints=(-4.5, -2.7, -0.9, 0.9, 2.7, 4.5), manholes=(-3.9, 1.6, -5.3),
    rail_z=(-5.2, 4.3), rail_posts=(-3.9, -1.55, 1.9),
    lamp_rows=(7, -5.9, 5.6),
    plate_driver=(-1.02, 5.89),
    sign=("90", "AIRPORT"),
    bays=((-2.55, -0.35), (-0.25, 1.95), (2.05, 3.35)),
    stripes="swoosh",
    paint={"teal": "navy", "teal_dark": "ink", "off_white": "metal", "amber": "red"},
    seats={"seat_fabric": "navy", "seat_fabric_light": "red", "teal": "slate_dark"},
    seat_back=0.14,
)

# The party bus: an 11.5 m low-floor body, few seats and a dance floor (model_party.py), violet and pink, with its own palette cells.
PARTY = dict(
    CITY,
    asset="TT_PartyBus", folder="PartyBus", plate="TT-77", layout="party_bus_layout.json", reports="party_bus", sculta="collision_party.sculta",
    axles={"f": 3.25, "r": -2.75},                      # wheelbase 6.0 m, the party handling profile's
    windows=coach_windows(
        [(-5.4, -3.9), (-3.8, -2.3), (-2.2, -0.7), (-0.6, 0.15), (1.65, 2.75), (2.85, 3.95)],
        [(-5.4, -3.9), (-3.8, -2.3), (-2.2, -0.7), (-0.6, 0.9), (1.0, 2.5), (2.6, 4.4)]),
    hopper=False,
    windscreen=(1.08, 1.10, 2.45), rear_window=(0.82, 1.99, 2.45),
    wheel_x=1.065, well_x=0.875,
    mask_front=1.2, mask_rear=1.0, band_z=(-5.45, 5.35), pan=(1.80, 10.9), pan_x=1.05, pan_z=5.45, rear_glass=1.66,
    side_sign_z=3.3,
    skirt_z=5.35, drip=10.7, ribs=((-1.0, 2.2), (4.5, 5.2)), vents=(), aerial=(-0.72, 5.0),
    hatches=(), marker_z=(-5.2, -1.2, 1.9), filler_z=-4.3,
    bag_step=0.45, bag_length=0.65,
    joints=(-4.0, -2.4, 3.0), manholes=(-3.6, 3.6),
    split_front_box=9.0, rail_z=(-4.5, 3.2), rail_posts=(-3.4, 2.0),
    lamp_rows=(6, -5.2, 4.6), duct=(2.10, 1.20, -0.45), lamp_colours=("party_pink", "party_cyan"),
    plate_driver=(-1.02, 5.14), plate_navigator_x=-0.94,
    sign=("77", "PARTY"),
    rubbing_strip=False,
    party=dict(dance=(-2.1, 2.25), ball=(2.40, 0.5)),    # dance floor z from .. to; the mirror ball's height and z
    palette={"party_violet": "#5B2D91", "party_night": "#261C48", "party_pink": "#F0358F", "party_cyan": "#22C7DD",
             "party_lime": "#9BD633", "party_lilac": "#9A86C4"},
    paint={"teal": "party_night", "teal_dark": "ink", "teal_light": "party_lilac", "off_white": "party_violet", "amber": "party_pink"},
    paint_also=("roof_hvac_rear", "roof_pod_front"),
    inside={"off_white": "party_lilac", "cream": "party_lilac", "panel": "party_violet", "panel_dark": "party_night", "amber": "party_pink", "floor": "party_night", "runner": "party_violet",
            "runner_dark": "party_night", "yellow": "party_pink", "teal": "party_violet", "teal_dark": "party_night"},
    seats={"seat_fabric": "party_pink", "seat_fabric_light": "party_cyan", "teal": "party_violet", "slate": "party_night"},
    seat_back=0.08,
)

# The city bus with a second detail pass (model_r2.py): the same layout, colliders, node names and pivots, so the game plays it as "city".
CITY_R2 = dict(
    CITY,
    asset="TT_CityBus14R2", folder="CityBus14R2", reports="city_bus_14r2",
    r2=True,
    damage_seed="TT_CityBus14",                         # the same scratches and cracks as the city bus
    baseline="CityBus14/TT_CityBus14.fbx",              # verify.py compares nodes, pivots and colliders with the city bus's FBX
)

BUSES = {"city": CITY, "city_r2": CITY_R2, "minibus": MINIBUS, "regional": REGIONAL, "highway": HIGHWAY, "party": PARTY}
V = BUSES[os.environ.get("TT_BUS") or "city"]
LAYOUT_FILE = REPO / "Game/Assets/Layout" / V["layout"]
REAL = json.loads(LAYOUT_FILE.read_text(encoding="utf-8"))        # the layout as the game plays it


def lowered(layout, lift):
    """The layout with the floor at the city bus's height: the frame the upper body is modelled in."""
    if not lift:
        return layout
    out = json.loads(json.dumps(layout))
    for key in ("floorY", "ceilingY", "roofY"):
        out[key] = round(out[key] - lift, 4)
    for part in out["solids"] + out["roofSolids"]:
        part["y"] = round(part["y"] - lift, 4)
    for station in out["stations"]:
        station["y"] = round(station["y"] - lift, 4)
        station["cy"] = round(station["cy"] - lift, 4)
    out["roofWork"]["cy"] = round(out["roofWork"]["cy"] - lift, 4)
    return out


LIFT = round(REAL["floorY"] - 0.38, 4)
D = lowered(REAL, LIFT)

HALF_L, HALF_W, BELLY, ROOF = D["bodyLength"] / 2, D["bodyWidth"] / 2, 0.28, D["roofY"]
IN_W, IN_L, FLOOR, CEIL = D["halfWidth"], D["halfLength"], D["floorY"], D["ceilingY"]
WHEEL_R, AXLES = 0.40, V["axles"]
SOLIDS = {s["id"]: s for s in D["solids"]}
STATIONS = {s["id"]: s for s in D["stations"]}
DOORS = {d["id"]: d for d in D["doors"]}
HATCH = D["hatch"]

# window openings along z (unity), per side; y 1.25 .. 2.35
WINDOWS = V["windows"]
WINDOW_Y = V.get("window_y", (1.25, 2.35))
WINDSCREEN = V["windscreen"]
REAR_WINDOW = V["rear_window"]
ARCH_R = WHEEL_R + 0.07
R2 = V.get("r2", False)                           # the second detail pass (model_r2.py): "city_r2" only
FINISH = V["asset"] == "TT_CityBus14" or R2       # the finished-bus pass (model_city.py): the two city buses only
