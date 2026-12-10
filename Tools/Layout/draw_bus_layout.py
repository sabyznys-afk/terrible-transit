"""Draws the floor plan, side elevation and roof plan (SVG + PNG) and the station table from the layout JSON.

python Tools/Layout/draw_bus_layout.py Game/Assets/Layout/city_bus_layout.json Documentation/BusLayout
"""
import json
import sys
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Rectangle

matplotlib.rcParams["svg.hashsalt"] = "bus-layout"   # reproducible SVG ids
COL = {"dash": "#555555", "partition": "#777777", "console": "#c9772e", "wheelbox": "#9a9a9a", "ladder": "#8a2be2",
       "rack": "#b5651d", "rail": "#d4a017", "hvac": "#bbbbbb"}


def save(fig, out, name):
    out.mkdir(parents=True, exist_ok=True)
    fig.savefig(out / f"{name}.svg", bbox_inches="tight", metadata={"Date": None})
    fig.savefig(out / f"{name}.png", bbox_inches="tight", dpi=130)
    plt.close(fig)


def box(ax, z, v, length, size, **kw):
    ax.add_patch(Rectangle((z - length / 2, v - size / 2), length, size, **kw))


def plan(d, out):
    hl, hw = d["halfLength"], d["halfWidth"]
    fig, ax = plt.subplots(figsize=(18, 4.6))
    ax.add_patch(Rectangle((-hl, -hw), 2 * hl, 2 * hw, fill=False, lw=2))
    for door in d["doors"]:
        ax.add_patch(Rectangle((door["z"] - door["width"] / 2, -hw - 0.09), door["width"], 0.14, color="#2e8b57"))
        ax.text(door["z"], -hw - 0.27, f"{door['id']} door {door['width']:.2f}", ha="center", fontsize=8, color="#2e8b57")
    # x is drawn downwards so the plan is seen from above with the front to the right
    for s in d["solids"]:
        box(ax, s["z"], -s["x"], s["l"], s["w"], fc=COL[s["kind"]], ec="black", lw=0.6, alpha=0.8)
    for i, s in enumerate(d["seats"], 1):
        box(ax, s["z"], -s["x"], d["seatLength"], d["seatWidth"], fc="#5b8bd0", ec="black", lw=0.6)
        ax.text(s["z"], -s["x"], str(i), ha="center", va="center", fontsize=6, color="white")
    for p in d["standing"]:
        ax.add_patch(Circle((p["z"], -p["x"]), d["passengerRadius"], fc="#9fd09f", ec="black", lw=0.6))
    for n, s in enumerate(d["stations"], 1):
        ax.add_patch(Circle((s["z"], -s["x"]), d["zoneRadius"], fill=False, ls=":", lw=0.8, color="#c0392b"))
        ax.add_patch(Circle((s["z"], -s["x"]), d["crewRadius"], fc="#e74c3c", ec="black", alpha=0.85))
        ax.plot([s["z"], s["cz"]], [-s["x"], -s["cx"]], color="black", lw=1)
        ax.plot(s["cz"], -s["cx"], "kx", ms=6)
        ax.text(s["z"], -s["x"], str(n), ha="center", va="center", fontsize=9, color="white", weight="bold")
        ax.text(s["z"], hw + 0.12 + (0.2 if n % 2 else 0.0), f"{n} {s['id']}", ha="center", fontsize=8)
    hatch = d["hatch"]
    box(ax, hatch["z"], -hatch["x"], hatch["size"], hatch["size"], fill=False, ls="--", ec="#8a2be2", lw=1.2)
    ax.set_xlim(-hl - 0.3, hl + 0.3)
    ax.set_ylim(-hw - 0.45, hw + 0.55)
    ax.set_aspect("equal")
    ax.set_xticks(range(-7, 8))
    ax.set_xlabel("z (m, front to the right)")
    ax.set_ylabel("-x (m, driver side up)")
    ax.set_title("Floor plan: crew circles 0.60 m, dotted interaction zones, cross = control, dashed = roof hatch, 24 seats")
    save(fig, out, "floor_plan")


def side(d, out):
    hl = d["halfLength"]
    floor, ceil, roof = d["floorY"], d["ceilingY"], d["roofY"]
    fig, ax = plt.subplots(figsize=(18, 6.2))
    for y, name in ((0, "road"), (floor, "floor"), (ceil, "ceiling"), (roof, "roof deck")):
        ax.axhline(y, color="#888888", lw=0.8, ls="-" if y == 0 else "--")
        ax.text(hl + 0.35, y, f"{name} {y:.2f}", va="center", fontsize=8)
    ax.add_patch(Rectangle((-hl, floor), 2 * hl, ceil - floor, fill=False, lw=2))
    for door in d["doors"]:
        box(ax, door["z"], floor + d["doorHeight"] / 2, door["width"], d["doorHeight"], fill=False, ec="#2e8b57", lw=1.2)
    for s in d["seats"]:
        box(ax, s["z"], floor + d["seatHeight"] / 2, d["seatLength"], d["seatHeight"], fc="#5b8bd0", ec="none", alpha=0.25)
    for s in d["solids"] + d["roofSolids"]:
        box(ax, s["z"], s["y"], s["l"], s["h"], fc=COL[s["kind"]], ec="black", lw=0.5, alpha=0.45)
    h = d["crewHeight"]
    for n, s in enumerate(d["stations"], 1):
        box(ax, s["z"], floor + s["height"] / 2, 2 * d["crewRadius"], s["height"], fill=False, ec="#c0392b", lw=1)
        ax.text(s["z"], floor + s["height"] + 0.05, str(n), ha="center", fontsize=9, color="#c0392b")
    w = d["roofWalk"]
    ax.plot([w["z0"], w["z1"]], [roof + w["rail"]] * 2, color="#d4a017", lw=2)
    for z in (w["z0"], w["z1"]):
        ax.plot([z, z], [roof, roof + w["rail"]], color="#d4a017", lw=2)
    work = d["roofWork"]
    box(ax, work["z"], roof + h / 2, 2 * d["crewRadius"], h, fill=False, ec="#8a2be2", lw=1.2)
    ax.text(work["z"], roof + h + 0.05, "6 on the roof", ha="center", fontsize=8, color="#8a2be2")
    ax.set_xlim(-hl - 0.3, hl + 1.4)
    ax.set_ylim(-0.15, roof + h + 0.35)
    ax.set_aspect("equal")
    ax.set_xlabel("z (m, front to the right)")
    ax.set_ylabel("y (m)")
    ax.set_title(f"Side elevation: crew {h:.2f} m, headroom {ceil - floor:.2f} m, standing height on the roof {roof + h:.2f} m above the road")
    save(fig, out, "side_elevation")


def table(d, out):
    rows = ["| # | Station | Stand (x, y, z) | Control (x, y, z) | Reach (m) | Controls | Approach | Blocking |",
            "|---|---|---|---|---|---|---|---|"]
    for n, s in enumerate(d["stations"], 1):
        reach = ((s["x"] - s["cx"]) ** 2 + (s["z"] - s["cz"]) ** 2) ** 0.5
        rows.append(f"| {n} | {s['id']} | {s['x']:.2f}, {s['y']:.2f}, {s['z']:.2f} | {s['cx']:.2f}, {s['cy']:.2f}, {s['cz']:.2f} | {reach:.2f} | {s['controls']} | {s['approach']} | {s['obstruct']} |")
    (out / "stations.md").write_text("\n".join(rows) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    data = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    target = Path(sys.argv[2])
    plan(data, target)
    side(data, target)
    table(data, target)
    print("written to", target)
