"""The one source of every position that matters to play: Game/Assets/Layout/<bus>_layout.json.

The recipe builds two buses.  TT_BUS selects one ("city" by default, "minibus"); positions that the layout file does not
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
)

MINIBUS = dict(
    CITY,
    asset="TT_Minibus", folder="Minibus", layout="minibus_layout.json", reports="minibus", sculta="collision_minibus.sculta",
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

BUSES = {"city": CITY, "minibus": MINIBUS}
V = BUSES[os.environ.get("TT_BUS") or "city"]
LAYOUT_FILE = REPO / "Game/Assets/Layout" / V["layout"]
D = json.loads(LAYOUT_FILE.read_text(encoding="utf-8"))

HALF_L, HALF_W, BELLY, ROOF = D["bodyLength"] / 2, D["bodyWidth"] / 2, 0.28, D["roofY"]
IN_W, IN_L, FLOOR, CEIL = D["halfWidth"], D["halfLength"], D["floorY"], D["ceilingY"]
WHEEL_R, AXLES = 0.40, V["axles"]
SOLIDS = {s["id"]: s for s in D["solids"]}
STATIONS = {s["id"]: s for s in D["stations"]}
DOORS = {d["id"]: d for d in D["doors"]}
HATCH = D["hatch"]

# window openings along z (unity), per side; y 1.25 .. 2.35
WINDOWS = V["windows"]
WINDOW_Y = (1.25, 2.35)
WINDSCREEN = V["windscreen"]
REAR_WINDOW = V["rear_window"]
ARCH_R = WHEEL_R + 0.07
