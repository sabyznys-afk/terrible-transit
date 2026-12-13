"""The one source of every position that matters to play: Game/Assets/Layout/city_bus_layout.json."""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
D = json.loads((REPO / "Game/Assets/Layout/city_bus_layout.json").read_text(encoding="utf-8"))

HALF_L, HALF_W, BELLY, ROOF = D["bodyLength"] / 2, D["bodyWidth"] / 2, 0.28, D["roofY"]
IN_W, IN_L, FLOOR, CEIL = D["halfWidth"], D["halfLength"], D["floorY"], D["ceilingY"]
WHEEL_R, AXLES = 0.40, {"f": 4.40, "m": -3.95, "r": -5.20}   # radius chosen so the rear wheel boxes stay under the seat cushions
SOLIDS = {s["id"]: s for s in D["solids"]}
STATIONS = {s["id"]: s for s in D["stations"]}
DOORS = {d["id"]: d for d in D["doors"]}
HATCH = D["hatch"]

# window openings along z (unity), per side; y 1.25 .. 2.35
WINDOWS = {
    "right": [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 0.55), (2.05, 3.7), (3.8, 5.4)],
    "left": [(-6.9, -5.4), (-5.3, -3.7), (-3.6, -2.0), (-1.9, -0.35), (-0.25, 1.4), (1.5, 3.1), (3.2, 4.8), (4.9, 6.5)],
}
WINDOW_Y = (1.25, 2.35)
WINDSCREEN = (1.09, 1.10, 2.45)      # half width, bottom, top
REAR_WINDOW = (0.90, 1.99, 2.45)
ARCH_R = WHEEL_R + 0.07
