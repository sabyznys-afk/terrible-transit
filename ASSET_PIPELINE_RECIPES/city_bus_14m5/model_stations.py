"""The eight crew stations.  control_<Station> is the part the player operates; it keeps the pivot the game knows."""
import math

from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

import kit
from kit import RX, RY, RZ, State, T, circle, lettering, rounded_rect
from layout import CEIL, D, FINISH, FLOOR, IN_W, SOLIDS, STATIONS, V
import model_city

ROLE = {name: "role_" + name for name in kit.ROLE_COLOURS}


def c(name):
    s = STATIONS[name]
    return s["cx"], s["cy"], s["cz"]


def pivots():
    """Node origins of the moving parts (the same points the previous model used)."""
    out = {}
    x, y, z = c("Driver")
    out["control_Driver"] = (x, y, z)
    out["driver_seat"] = (STATIONS["Driver"]["x"], FLOOR, STATIONS["Driver"]["z"] - 0.06)
    x, y, z = c("Navigator")
    out["control_Navigator"] = (x, top("navigator_desk"), z + 0.02)
    x, y, z = c("Conductor")
    out["control_Conductor"] = (x + 0.05, top("conductor_counter"), z)
    x, y, z = c("Entertainer")
    out["control_Entertainer"] = (x - 0.04, top("entertainer_console"), z)
    x, y, z = c("DoorOperator")
    out["control_DoorOperator"] = (x + 0.08, top("door_pedestal"), z)
    out["control_RoofOperator"] = c("RoofOperator")
    x, y, z = c("Supervisor")
    out["control_Supervisor"] = (x - 0.04, top("supervisor_desk"), z)
    x, y, z = c("Mechanic")
    out["control_Mechanic"] = (x, y, mech_face())
    return out


def top(name):
    v = SOLIDS[name]
    return v["y"] + v["h"] / 2


def mech_face():
    v = SOLIDS["mechanic_panel"]
    return v["z"] + v["l"] / 2


# ------------------------------------------------------------------ 1 driver
def driver(parts):
    if FINISH:
        model_city.cab(parts)
        return partition(parts)
    dash = parts["dashboard"]
    dd, dk = SOLIDS["dashboard_driver"], SOLIDS["dashboard_kerb"]
    x0, x1 = dd["x"] - dd["w"] / 2, dd["x"] + dd["w"] / 2
    zf, zb = dd["z"] - dd["l"] / 2, dd["z"] + dd["l"] / 2
    y1 = top("dashboard_driver")
    cx = c("Driver")[0]
    # console top with a sloped face toward the driver, carried on two cheeks so there is knee room
    side = [(zf + 0.02, 0.90), (zb, 0.90), (zb, y1), (zf + 0.20, y1), (zf + 0.04, y1 - 0.075), (zf, y1 - 0.14)]
    dash.prism(side, x0, x1, "slate_dark", plane="zy", chamfer=0.035)
    for x in (x0 + 0.07, x1 - 0.07):
        dash.box((0.14, 0.54, 0.34), (x, FLOOR + 0.27, zb - 0.17), "slate_dark", r=0.04, seg=2)
    dash.box((x1 - x0 - 0.20, 0.50, 0.05), ((x0 + x1) / 2, FLOOR + 0.27, zb - 0.03), "rubber", r=0.012)
    dash.box((x1 - x0 - 0.04, 0.030, 0.018), ((x0 + x1) / 2, 0.955, zf + 0.012), "amber", r=0.006)
    # the instrument binnacle: three big dials on a raised, sloped panel, under a shallow teal visor
    face = T(cx, y1 + 0.052, zf + 0.165) @ RX(-60)          # the panel's local +y points up toward the driver
    dash.box((0.54, 0.030, 0.215), (0, -0.012, 0), "rubber", r=0.012, rot=face)
    hood = [(-0.29, y1 - 0.01), (0.29, y1 - 0.01), (0.288, y1 + 0.10), (0.21, y1 + 0.175), (-0.21, y1 + 0.175), (-0.288, y1 + 0.10)]
    dash.prism([(cx + px, py) for px, py in hood], zf + 0.225, zf + 0.295, "teal", plane="xy", chamfer=0.026)
    for dx, radius, needle, lift in ((0.0, 0.089, 50, 0.004), (-0.180, 0.066, -40, -0.016), (0.180, 0.066, 15, -0.016)):
        at = face @ T(dx, 0.004, lift)
        dash.cyl(radius + 0.011, 0.020, (0, 0.004, 0), "metal", sides=14, bevel=0, rot=at)
        dash.cyl(radius, 0.006, (0, 0.015, 0), "paper", sides=14, bevel=0, rot=at)
        if State.lod == 0:
            for k in range(5):                                # scale marks, the last one amber
                a = math.radians(210 - k * 60)
                dash.box((0.012, 0.002, 0.020), (0, 0, 0), "amber" if k == 4 else "ink", r=0,
                         rot=at @ T(radius * 0.76 * math.cos(a), 0.019, radius * 0.76 * math.sin(a)) @ RY(90 - math.degrees(a)))
            dash.box((0.015, 0.005, radius * 0.86), (0, 0, radius * 0.34), "amber", r=0, rot=at @ T(0, 0.022, 0) @ RY(needle))
            dash.cyl(0.018, 0.010, (0, 0.024, 0), "ink", sides=8, bevel=0, rot=at)
    for dx, colour in ((-0.078, "screen"), (0.0, "lamp_amber"), (0.078, "screen")):     # tell-tales under the speedometer
        dash.box((0.046, 0.012, 0.022), (dx, 0.008, -0.090), colour, r=0, rot=face, kind="glow")

    # switch banks on the flat top: large caps, each its own colour
    ytop = y1
    if State.lod < 2:
        colours = (("lamp_amber", "screen"), ("paper", "role_DoorOperator"), ("screen", "lamp_amber"))
        for row, line in enumerate(colours):
            for i, colour in enumerate(line):
                bx, bz = cx + 0.335 + i * 0.100, zf + 0.085 + row * 0.095
                dash.box((0.086, 0.020, 0.082), (bx, ytop + 0.008, bz), "rubber", r=0)
                dash.box((0.064, 0.034, 0.060), (bx, ytop + 0.030, bz), colour, r=0.012,
                         kind="glow" if colour in ("lamp_amber", "screen") else None)
        for i in range(3):                                  # rocker switches on the window side
            bx = x0 + 0.075 + i * 0.070
            dash.box((0.060, 0.016, 0.115), (bx, ytop + 0.006, zf + 0.23), "metal_dark", r=0)
            dash.box((0.044, 0.038, 0.078), (bx, ytop + 0.026, zf + 0.232), "amber" if i != 1 else "paper", r=0.012,
                     rot=RX(16 if i % 2 else -16))
        # the big hazard button and a round air vent
        dash.cyl(0.066, 0.026, (x0 + 0.13, ytop + 0.012, zf + 0.385), "metal", sides=14)
        dash.lathe([(0, 0.0), (0.050, 0.0), (0.047, 0.026), (0.030, 0.040), (0, 0.044)], (x0 + 0.13, ytop + 0.022, zf + 0.385),
                   "lamp_amber", sides=14, kind="glow")
    if State.lod == 0:
        dash.cyl(0.058, 0.016, (x1 - 0.085, ytop + 0.006, zf + 0.39), "rubber", sides=14)
        for k in (-1, 0, 1):
            dash.box((0.09, 0.008, 0.014), (x1 - 0.085, ytop + 0.017, zf + 0.39 + k * 0.026), "metal", r=0)
    # route screen on a stalk over the kerb shelf, turned to the driver
    screen = T(x1 + 0.17, ytop + 0.10, zf + 0.37) @ RY(-20) @ RX(-12)
    dash.tube([(x1 + 0.17, ytop - 0.12, zf + 0.40), (x1 + 0.17, ytop + 0.04, zf + 0.39)], 0.022, "metal_dark", sides=6)
    dash.box((0.36, 0.17, 0.045), (0, 0, 0), "rubber", r=0.018, rot=screen)
    dash.box((0.31, 0.125, 0.006), (0, 0.002, -0.025), "screen_dark", r=0, rot=screen, kind="glow")
    if State.lod == 0:
        dash.box((0.24, 0.018, 0.003), (-0.015, -0.008, -0.029), "screen", r=0, rot=screen, kind="glow")
        dash.box((0.018, 0.055, 0.003), (0.10, 0.018, -0.029), "screen", r=0, rot=screen, kind="glow")
        for k in (-0.115, -0.02, 0.10):
            dash.box((0.030, 0.030, 0.004), (k, -0.008, -0.031), "sign", r=0, rot=screen, kind="glow")
    # gear selector beside the driver, in a slotted gate, and the parking brake behind it
    gx, gz = x1 - 0.17, zf - 0.035
    dash.box((0.14, 0.10, 0.16), (gx, 0.93, zf + 0.04), "slate", r=0.024)
    dash.box((0.03, 0.012, 0.11), (gx, 0.985, zf + 0.02), "ink", r=0)
    dash.tube([(gx, 0.97, zf + 0.03), (gx - 0.018, 1.165, gz)], 0.026, "metal", sides=8)
    dash.ball(0.062, (gx - 0.018, 1.195, gz), "role_Driver", sides=10, rings=6)
    dash.cyl(0.031, 0.020, (gx - 0.016, 1.135, gz + 0.01), "rubber", sides=8)
    dash.tube([(gx + 0.105, 0.92, zf + 0.02), (gx + 0.125, 1.08, zf - 0.035)], 0.022, "metal_dark", sides=8)
    dash.tube([(gx + 0.122, 1.055, zf - 0.027), (gx + 0.133, 1.14, zf - 0.056)], 0.036, "amber", sides=8)
    # the low shelf on the kerb side
    k0, k1 = dk["x"] - dk["w"] / 2, dk["x"] + dk["w"] / 2
    zk, zk1, yk = dk["z"] - dk["l"] / 2, dk["z"] + dk["l"] / 2, top("dashboard_kerb")
    dash.box((k1 - k0, yk - FLOOR - 0.03, zk1 - zk - 0.02), ((k0 + k1) / 2, (FLOOR + yk - 0.03) / 2, (zk + zk1) / 2 + 0.01), "slate_dark",
             r=0.035, seg=2)
    dash.box((k1 - k0 + 0.01, 0.035, zk1 - zk), ((k0 + k1) / 2, yk - 0.018, (zk + zk1) / 2), "wood", r=0.012)
    if State.lod == 0:
        dash.box((0.46, 0.36, 0.014), (k0 + 0.30, 0.72, zk + 0.012), "teal", r=0.006)
        for i in range(5):
            dash.box((0.30, 0.020, 0.012), (k1 - 0.27, 0.60 + i * 0.052, zk + 0.013), "rubber", r=0.004)
        dash.cyl(0.036, 0.09, (k1 - 0.12, yk + 0.045, zk + 0.09), "amber", sides=12)
        dash.cyl(0.028, 0.004, (k1 - 0.12, yk + 0.092, zk + 0.09), "wood_dark", sides=12, bevel=0)
        dash.box((0.22, 0.006, 0.13), (k0 + 0.20, yk + 0.003, zk + 0.09), "paper", r=0, rot=RY(12))
        dash.box((0.14, 0.004, 0.014), (k0 + 0.20, yk + 0.008, zk + 0.10), "teal", r=0, rot=RY(12))
        for i, colour in enumerate(("lamp_amber", "screen")):
            dash.cyl(0.030, 0.012, (k0 + 0.19 + i * 0.09, 0.79, zk - 0.001), "metal", axis="z", sides=10, bevel=0)
            dash.cyl(0.021, 0.016, (k0 + 0.19 + i * 0.09, 0.79, zk - 0.004), colour, axis="z", sides=10, bevel=0, kind="glow")
        dash.box((0.20, 0.07, 0.012), (k0 + 0.235, 0.66, zk - 0.001), "paper", r=0)
        for dx in (-0.045, 0.045):
            dash.box((0.055, 0.045, 0.006), (k0 + 0.235 + dx, 0.66, zk - 0.008), "teal_dark", r=0)

    pedals = parts.get("driver_pedals")
    if pedals is not None:
        zped = zf + 0.04
        pedals.box((0.62, 0.02, 0.30), (cx + 0.02, FLOOR + 0.010, zped + 0.02), "metal_dark", r=0.006)
        for dx, w, colour in ((-0.14, 0.17, "metal"), (0.16, 0.12, "metal")):
            rot = RX(-38)
            pedals.box((w, 0.040, 0.21), (cx + dx, FLOOR + 0.085, zped), "rubber", r=0.010, rot=rot)
            if State.lod == 0:
                for k in (-1, 0, 1):
                    pedals.box((w * 0.8, 0.010, 0.026), (0, 0.024, k * 0.06), colour, r=0.002, rot=T(cx + dx, FLOOR + 0.085, zped) @ rot)
            pedals.tube([(cx + dx, FLOOR + 0.015, zped + 0.06), (cx + dx, FLOOR + 0.075, zped + 0.02)], 0.014, "metal_dark", sides=6)

    # column, boot and indicator stalks
    x, y, z = c("Driver")
    column = parts["steering_column"]
    base, hub = Vector((x, 0.86, z + 0.30)), Vector((x, y - 0.02, z + 0.012))
    column.tube([base, hub], 0.045, "slate_dark", sides=10)
    column.tube([base.lerp(hub, 0.0), base.lerp(hub, 0.16)], 0.066, "rubber", sides=10)
    at = base.lerp(hub, 0.62)
    column.tube([at, at + Vector((0.20, 0.035, -0.025))], 0.022, "rubber", sides=6)
    column.tube([at, at + Vector((-0.20, 0.025, -0.025))], 0.022, "rubber", sides=6)
    column.ball(0.038, at + Vector((0.20, 0.035, -0.025)), "amber", sides=8, rings=4)
    column.ball(0.038, at + Vector((-0.20, 0.025, -0.025)), "metal", sides=8, rings=4)

    # the wheel, tilted toward the driver
    wheel = parts["control_Driver"]
    tilt = T(x, y, z) @ RX(-38)
    wheel.torus(0.288, 0.033, (0, 0, 0), "rubber", sides=26, section=7, rot=tilt)
    for start in (24, 110):                                  # two grip sleeves at ten and two
        arc = [(0.288 * math.cos(math.radians(a)), 0.0, 0.288 * math.sin(math.radians(a))) for a in range(start, start + 47, 9)]
        wheel.tube(arc, 0.044, "teal_light", sides=8, matrix=tilt)
    for angle in (-8, 188):
        a = math.radians(angle)
        wheel.tube([(0.07 * math.cos(a), -0.020, 0.07 * math.sin(a)), (0.17 * math.cos(a), -0.014, 0.17 * math.sin(a)),
                    (0.268 * math.cos(a), 0, 0.268 * math.sin(a))], 0.028, "metal", sides=8, matrix=tilt)
    wheel.tube([(0, -0.020, -0.07), (0, -0.014, -0.18), (0, 0, -0.268)], 0.028, "metal", sides=8, matrix=tilt)
    wheel.lathe([(0, -0.050), (0.085, -0.050), (0.112, -0.012), (0.104, 0.016), (0.062, 0.034), (0, 0.038)], (0, 0, 0), "slate_dark", sides=18, rot=tilt)
    wheel.lathe([(0, 0.026), (0.062, 0.028), (0.054, 0.052), (0, 0.060)], (0, 0, 0), "amber", sides=14, rot=tilt)

    driver_seat(parts["driver_seat"])
    partition(parts)


def partition(parts):
    """The screen behind the driver."""
    part = parts["driver_partition"]
    pv = SOLIDS["driver_partition"]
    px0, px1, pz, ph = pv["x"] - pv["w"] / 2, pv["x"] + pv["w"] / 2, pv["z"], top("driver_partition")
    part.box((pv["w"], ph - FLOOR, 0.030), (pv["x"], (FLOOR + ph) / 2, pz), "teal", r=0.012, seg=2)
    part.box((pv["w"] + 0.006, 0.05, 0.044), (pv["x"], ph - 0.02, pz), "metal", r=0.016)
    part.box((pv["w"], 0.09, 0.040), (pv["x"], FLOOR + 0.045, pz), "slate_dark", r=0.012)
    part.ring(rounded_rect(px0 + 0.035, px1 - 0.035, FLOOR + 0.14, ph - 0.085, 0.06, 2),
              rounded_rect(px0 + 0.06, px1 - 0.06, FLOOR + 0.165, ph - 0.11, 0.045, 2), 0.014, 0.022, "teal_dark",
              chamfer=0.003, mapping=lambda p, d: (p[0], p[1], pz - d))
    part.box((pv["w"] - 0.08, 0.55, 0.012), (pv["x"], 1.84, pz), "glass", r=0, kind="glass")
    part.ring(rounded_rect(px0 + 0.015, px1 - 0.015, 1.545, 2.135, 0.07, 3),
              rounded_rect(px0 + 0.055, px1 - 0.055, 1.585, 2.095, 0.05, 3), -0.018, 0.018, "metal", chamfer=0.008,
              mapping=lambda p, d: (p[0], p[1], pz + d))
    for sx in (-0.22, 0.22):
        part.cyl(0.018, 0.05, (pv["x"] + sx, 1.54, pz), "metal", sides=8)
    part.cyl(0.021, 1.78, (px1, 1.27, pz), "yellow", sides=10)
    part.cyl(0.045, 0.016, (px1, FLOOR + 0.008, pz), "metal", sides=10)
    if FINISH and State.lod == 0:
        model_city.partition_kit(part, pz)


def driver_seat(part):
    st = STATIONS["Driver"]
    base = T(st["x"], FLOOR, st["z"] - 0.06)
    n = 2 if State.lod == 0 else 1

    def box(size, at, colour, r=0.02, rot=None, seg=1):
        m = base @ T(*at) @ (rot or Matrix())
        part.box(size, (0, 0, 0), colour, r=r, rot=m, seg=seg)

    box((0.34, 0.04, 0.36), (0, 0.02, 0.0), "metal_dark", r=0.012)
    for i in range(4):                                       # suspension bellows
        part.lathe([(0, 0.0), (0.085, 0.0), (0.105, 0.030), (0.085, 0.062), (0, 0.062)], (st["x"], FLOOR + 0.05 + i * 0.066, st["z"] - 0.06),
                   "rubber", sides=10)
    part.cyl(0.05, 0.14, (st["x"], FLOOR + 0.35, st["z"] - 0.06), "metal", sides=10)
    part.prism(rounded_rect(-0.25, 0.25, -0.22, 0.245, 0.10, n), 0.40, 0.49, "slate_dark", plane="xz", chamfer=0.028, matrix=base)
    part.prism(rounded_rect(-0.17, 0.17, -0.19, 0.235, 0.07, n), 0.48, 0.55, "seat_fabric", plane="xz", chamfer=0.024, matrix=base)
    for sx in (-1, 1):
        box((0.075, 0.085, 0.38), (sx * 0.20, 0.515, 0.01), "slate", r=0.032, seg=2)
    lean = base @ T(0, 0.50, -0.21) @ RX(-10)
    shell = [(-0.21, 0.0), (0.21, 0.0), (0.25, 0.20), (0.24, 0.52), (0.17, 0.66), (0.105, 0.668), (0.100, 0.735), (0.065, 0.770),
             (-0.065, 0.770), (-0.100, 0.735), (-0.105, 0.668), (-0.17, 0.66), (-0.24, 0.52), (-0.25, 0.20)]     # headrest in one piece
    part.prism(shell, -0.06, 0.03, "slate_dark", plane="xy", chamfer=0.028, matrix=lean)
    part.prism(rounded_rect(-0.155, 0.155, 0.04, 0.60, 0.08, n), 0.025, 0.066, "seat_fabric", plane="xy", chamfer=0.02, matrix=lean)
    part.box((0.30, 0.035, 0.012), (0, 0.50, 0.069), "amber", r=0.004, rot=lean)
    for sx in (-1, 1):
        part.box((0.075, 0.46, 0.09), (sx * 0.195, 0.28, 0.046), "slate", r=0.032, seg=2, rot=lean)
    part.box((0.14, 0.075, 0.016), (0, 0.710, 0.031), "seat_fabric", r=0.007, rot=lean)
    # armrest on the window side and the height lever
    box((0.068, 0.055, 0.34), (-0.285, 0.715, 0.07), "rubber", r=0.022, seg=2)
    box((0.045, 0.24, 0.05), (-0.27, 0.59, -0.09), "slate_dark", r=0.012)
    part.tube([(st["x"] + 0.20, FLOOR + 0.42, st["z"] - 0.02), (st["x"] + 0.245, FLOOR + 0.40, st["z"] + 0.12)], 0.016, "yellow", sides=6)
    part.ball(0.028, (st["x"] + 0.245, FLOOR + 0.40, st["z"] + 0.12), "rubber", sides=8, rings=4)


# ------------------------------------------------------------------ 2 navigator
def navigator(parts):
    desk, v = parts["navigator_desk"], SOLIDS["navigator_desk"]
    x0, x1, z0, z1 = v["x"] - v["w"] / 2, v["x"] + v["w"] / 2, v["z"] - v["l"] / 2, v["z"] + v["l"] / 2
    yt = top("navigator_desk")
    desk.box((v["w"], 0.055, v["l"]), (v["x"], yt - 0.035, v["z"]), "wood", r=0.014)
    desk.box((v["w"], 0.035, 0.05), (v["x"], yt - 0.078, z1 - 0.025), "slate_dark", r=0.008)
    for x in (x0 + 0.08, x1 - 0.08):
        desk.prism([(z0 + 0.01, yt - 0.075), (z1, yt - 0.075), (z1, yt - 0.20), (z1 - 0.025, yt - 0.20)], x - 0.014, x + 0.014, "metal",
                   plane="zy", chamfer=0.006)
    # the map: our own town, a teal route with amber stops
    mx = v["x"] - 0.085
    desk.box((0.44, 0.008, v["l"] - 0.006), (mx, yt - 0.004, v["z"]), "paper", r=0.002)
    if State.lod == 0:
        route = [(mx - 0.19, v["z"] - 0.035), (mx - 0.10, v["z"] - 0.035), (mx - 0.05, v["z"] + 0.025), (mx + 0.08, v["z"] + 0.025),
                 (mx + 0.12, v["z"] - 0.020), (mx + 0.19, v["z"] - 0.020)]
        for (a, b), (cc, d) in zip(route, route[1:]):
            ln = math.hypot(cc - a, d - b)
            desk.box((ln + 0.008, 0.003, 0.016), ((a + cc) / 2, yt + 0.001, (b + d) / 2), "teal", r=0,
                     rot=RY(-math.degrees(math.atan2(d - b, cc - a))))
        for a, b in (route[0], route[2], route[3], route[5]):
            desk.cyl(0.015, 0.004, (a, yt + 0.002, b), "amber", sides=8, bevel=0)
        for k, (a, b) in enumerate(((-0.14, 0.035), (0.01, -0.04), (0.15, 0.04))):
            desk.box((0.055, 0.003, 0.028), (mx + a, yt + 0.0005, v["z"] + b), "panel" if k != 1 else "tan", r=0)
    for x in (mx - 0.235, mx + 0.235):                       # scroll rollers
        desk.cyl(0.020, v["l"] - 0.002, (x, yt - 0.002, v["z"]), "metal", axis="z", sides=10)
        desk.cyl(0.028, 0.022, (x, yt - 0.002, z0 + 0.012), "amber", axis="z", sides=10)

    x, y, z = c("Navigator")
    mic = parts["control_Navigator"]
    zc = z + 0.02
    mic.lathe([(0, 0.0), (0.052, 0.0), (0.048, 0.022), (0.022, 0.034), (0, 0.034)], (x, yt, zc), "slate_dark", sides=16)
    mic.cyl(0.015, 0.012, (x + 0.030, yt + 0.028, zc - 0.012), "lamp_amber", sides=8, bevel=0.003, kind="glow")
    mic.tube([(x, yt + 0.02, zc), (x, yt + 0.10, zc + 0.012), (x, yt + 0.155, zc - 0.012), (x, yt + 0.165, zc - 0.04)], 0.019,
             "metal", sides=8, fillet=0.04)
    mic.ball(0.066, (x, yt + 0.178, zc - 0.066), ROLE["Navigator"], sides=11, rings=6)
    mic.torus(0.064, 0.011, (x, yt + 0.178, zc - 0.066), "metal", axis="z", sides=14, section=4)


# ------------------------------------------------------------------ 3 conductor
def conductor(parts):
    x, y, z = c("Conductor")
    yt = top("conductor_counter")
    box = parts["fare_box"]
    bx, bz = x + 0.16, z + 0.20
    box.box((0.30, 0.20, 0.30), (bx, yt + 0.10, bz), "teal", r=0.035, seg=2)
    box.box((0.31, 0.055, 0.31), (bx, yt + 0.222, bz), "amber", r=0.022, seg=2)
    box.box((0.16, 0.008, 0.038), (bx, yt + 0.252, bz), "ink", r=0.002)
    box.box((0.19, 0.012, 0.065), (bx, yt + 0.250, bz), "metal", r=0.004)
    box.box((0.010, 0.11, 0.19), (bx - 0.153, yt + 0.11, bz), "paper", r=0.004)
    if State.lod == 0:
        for k, (dz, h) in enumerate(((-0.06, 0.055), (0.0, 0.075), (0.06, 0.04))):
            box.box((0.022, h, 0.046), (bx - 0.166, yt + 0.055 + h / 2, bz + dz), "amber", r=0)           # coin column
        box.cyl(0.024, 0.02, (bx - 0.16, yt + 0.045, bz + 0.115), "metal", axis="x", sides=8)
    # coin tray with stacks, and a ticket roll
    tx, tz = x + 0.10, z - 0.22
    box.box((0.28, 0.026, 0.24), (tx, yt + 0.013, tz), "slate_dark", r=0.009)
    box.box((0.24, 0.010, 0.20), (tx, yt + 0.028, tz), "metal", r=0.003)
    if State.lod == 0:
        for dx, dz, n, colour in ((-0.075, -0.05, 4, "amber"), (-0.075, 0.04, 2, "metal_dark"), (-0.01, -0.05, 6, "amber")):
            box.cyl(0.030, n * 0.012, (tx + dx, yt + 0.033 + n * 0.006, tz + dz), colour, sides=10)      # one stack of coins
    box.cyl(0.045, 0.08, (tx + 0.07, yt + 0.072, tz + 0.02), "paper", axis="z", sides=14)
    for dz in (-0.048, 0.048):
        box.cyl(0.055, 0.008, (tx + 0.07, yt + 0.072, tz + 0.02 + dz), "amber", axis="z", sides=14, bevel=0.002)
    box.box((0.11, 0.004, 0.07), (tx - 0.01, yt + 0.035, tz + 0.02), "paper", r=0)

    lever = parts["control_Conductor"]
    px = x + 0.05
    lever.lathe([(0, 0.0), (0.062, 0.0), (0.058, 0.024), (0.030, 0.038), (0, 0.040)], (px, yt, z), "metal", sides=18)
    lever.tube([(px, yt + 0.02, z), (px - 0.066, yt + 0.170, z)], 0.028, "metal_dark", sides=8)
    lever.cyl(0.030, 0.05, (px, yt + 0.045, z), "slate_dark", axis="z", sides=10)
    lever.ball(0.078, (px - 0.076, yt + 0.194, z), ROLE["Conductor"], sides=11, rings=6)
    lever.torus(0.040, 0.011, (px + 0.0, yt + 0.045, z - 0.045), "amber", axis="z", sides=14, section=5)


# ------------------------------------------------------------------ 4 entertainer
def entertainer(parts):
    body, v = parts["entertainer_console"], SOLIDS["entertainer_console"]
    x, y, z = c("Entertainer")
    yt = top("entertainer_console")
    face = v["x"] + v["w"] / 2
    zc, l = v["z"], v["l"]
    body.box((v["w"], v["h"] - 0.11, l), (v["x"], FLOOR + (v["h"] - 0.11) / 2 + 0.07, zc), "plum", r=0.06, seg=2)
    body.box((v["w"] - 0.03, 0.09, l - 0.04), (v["x"] - 0.015, FLOOR + 0.045, zc), "plum_dark", r=0.014)
    body.box((v["w"] - 0.005, 0.045, l - 0.02), (v["x"], yt - 0.022, zc), "wood", r=0.012)
    body.box((0.008, 0.026, l - 0.08), (face + 0.002, 1.035, zc), "amber", r=0.003)
    for dz in (-0.35, 0.35):
        at = (face + 0.002, 0.76, zc + dz)
        body.torus(0.175, 0.022, at, "metal", axis="x", sides=16, section=4)
        body.lathe([(0, 0.004), (0.05, 0.002), (0.165, 0.020), (0.170, 0.0), (0, -0.004)], at, "rubber", axis="x", sides=14)
        body.ball(0.048, (face + 0.006, 0.76, zc + dz), "slate", sides=8, rings=4, squash=1.0)
    # tape deck between the speakers
    body.box((0.012, 0.24, 0.24), (face + 0.002, 0.80, zc), "slate_dark", r=0.005)
    body.box((0.010, 0.11, 0.18), (face + 0.009, 0.835, zc), "screen_dark", r=0.004)
    if State.lod == 0:
        for dz in (-0.045, 0.045):
            body.cyl(0.030, 0.006, (face + 0.015, 0.84, zc + dz), "paper", axis="x", sides=10, bevel=0.001)
            body.cyl(0.009, 0.006, (face + 0.018, 0.84, zc + dz), "ink", axis="x", sides=6, bevel=0)
        for k in range(4):
            body.box((0.022, 0.030, 0.036), (face + 0.006, 0.71, zc - 0.075 + k * 0.05), "amber" if k == 1 else "metal", r=0.006)
    # equaliser screen with a frame
    body.box((0.018, 0.19, 0.46), (face + 0.001, 1.19, zc), "rubber", r=0.008)
    body.box((0.006, 0.15, 0.42), (face + 0.011, 1.19, zc), "screen_dark", r=0.002, kind="glow")
    heights = (0.04, 0.08, 0.12, 0.07, 0.10, 0.05, 0.09, 0.11, 0.06)
    for i, h in enumerate(heights):
        if State.lod == 2:
            break
        body.box((0.004, h, 0.030), (face + 0.015, 1.125 + h / 2, zc - 0.17 + i * 0.043), "screen" if h < 0.10 else "sign", r=0, kind="glow")
    if State.lod == 0:
        for dz in (-0.45, -0.34, 0.34, 0.45):
            body.cyl(0.030, 0.030, (face + 0.012, 1.19, zc + dz), "amber" if dz < 0 else "metal", axis="x", sides=12, bevel=0.008)
            body.box((0.004, 0.022, 0.008), (face + 0.029, 1.20, zc + dz), "ink", r=0)
        for i in range(5):                                  # sliders on the sloped strip
            sz = zc + 0.16 + i * 0.07
            body.box((0.11, 0.004, 0.012), (v["x"] + 0.02, yt + 0.002, sz), "ink", r=0)
            body.box((0.030, 0.022, 0.026), (v["x"] - 0.01 + (i % 3) * 0.03, yt + 0.012, sz), "paper" if i % 2 else "amber", r=0.006)
    for dz in (-0.29, -0.46):                                # two karaoke discs
        body.cyl(0.082, 0.020, (v["x"] + 0.0, yt + 0.010, zc + dz), "rubber", sides=14, bevel=0.005)
        body.cyl(0.028, 0.012, (v["x"] + 0.0, yt + 0.024, zc + dz), "amber", sides=12, bevel=0.004)

    mic = parts["control_Entertainer"]
    px = x - 0.04
    mic.lathe([(0, 0.0), (0.060, 0.0), (0.055, 0.020), (0.022, 0.032), (0, 0.032)], (px, yt, z), "slate_dark", sides=16)
    mic.tube([(px, yt + 0.02, z), (px + 0.008, yt + 0.085, z)], 0.012, "metal", sides=8)
    a, b = Vector((px + 0.004, yt + 0.075, z)), Vector((px + 0.055, yt + 0.165, z))
    mic.tube([a, b], 0.027, "ink", sides=10)
    mic.tube([a.lerp(b, 0.80), a.lerp(b, 1.02)], 0.035, "amber", sides=10)
    mic.ball(0.068, b + (b - a).normalized() * 0.050, ROLE["Entertainer"], sides=11, rings=6)


# ------------------------------------------------------------------ 5 door operator
def door_operator(parts):
    ped, v = parts["door_pedestal"], SOLIDS["door_pedestal"]
    x, y, z = c("DoorOperator")
    yt = top("door_pedestal")
    face = v["x"] - v["w"] / 2
    ped.box((v["w"], v["h"] - 0.09, v["l"]), (v["x"], FLOOR + (v["h"] - 0.09) / 2 + 0.05, v["z"]), "slate_dark", r=0.06, seg=2)
    ped.box((v["w"] - 0.02, 0.07, v["l"] - 0.02), (v["x"], FLOOR + 0.035, v["z"]), "rubber", r=0.012)
    ped.box((v["w"], 0.05, v["l"]), (v["x"], yt - 0.028, v["z"]), "teal", r=0.018)
    for dz in (-0.11, 0.11):                                 # lever gates
        ped.box((0.16, 0.006, 0.052), (x + 0.08, yt - 0.001, z + dz), "metal", r=0.002)
        ped.box((0.13, 0.004, 0.018), (x + 0.08, yt + 0.0025, z + dz), "ink", r=0)
    ped.box((0.010, 0.30, v["l"] - 0.14), (face - 0.001, 1.05, v["z"]), "teal", r=0.004)
    ped.cyl(0.040, 0.022, (face - 0.012, 1.12, z - 0.10), "screen", axis="x", sides=14, bevel=0.008, kind="glow")
    ped.cyl(0.040, 0.022, (face - 0.012, 1.12, z + 0.10), "lamp_amber", axis="x", sides=14, bevel=0.008, kind="glow")
    if State.lod == 0:
        for dz in (-0.10, 0.10):
            ped.torus(0.048, 0.008, (face - 0.008, 1.12, z + dz), "metal", axis="x", sides=10, section=3)
        for dz in (-0.052, 0.052):                           # a picture of the two door leaves
            ped.box((0.006, 0.13, 0.085), (face - 0.008, 0.975, z + dz), "paper", r=0.002)
            ped.box((0.004, 0.070, 0.050), (face - 0.012, 0.995, z + dz), "teal_dark", r=0)
        for i in range(3):
            ped.box((0.010, 0.022, v["l"] - 0.20), (face - 0.001, 0.62 + i * 0.055, v["z"]), "rubber", r=0.004)

    levers = parts["control_DoorOperator"]
    px = x + 0.08
    for dz in (-0.11, 0.11):
        levers.lathe([(0, 0.0), (0.042, 0.0), (0.036, 0.020), (0.022, 0.046), (0, 0.046)], (px, yt, z + dz), "rubber", sides=14)
        levers.tube([(px, yt + 0.02, z + dz), (px - 0.058, yt + 0.250, z + dz)], 0.026, "metal", sides=8)
        levers.ball(0.072, (px - 0.069, yt + 0.290, z + dz), ROLE["DoorOperator"], sides=11, rings=6)
        levers.cyl(0.036, 0.035, (px - 0.040, yt + 0.180, z + dz), "slate_dark", sides=10)


# ------------------------------------------------------------------ 6 roof operator
def roof_operator(parts):
    ladder, v = parts["roof_access_ladder"], SOLIDS["roof_ladder"]
    x, y, z = c("RoofOperator")
    lx, z0, z1 = v["x"], v["z"] - v["l"] / 2, v["z"] + v["l"] / 2
    for q in (z0, z1):
        ladder.cyl(0.025, CEIL - FLOOR, (lx, (FLOOR + CEIL) / 2, q), "yellow", sides=10)
        ladder.cyl(0.046, 0.018, (lx, FLOOR + 0.009, q), "metal", sides=10)
        for yy in (0.75, 1.95):
            ladder.box((0.06, 0.06, 0.035), (lx + 0.03, yy, q), "metal", r=0.008)
    for i in range(8):
        yy = FLOOR + 0.28 + i * 0.29
        ladder.box((0.046, 0.028, v["l"] - 0.02), (lx, yy, v["z"]), "yellow", r=0.010)
        if State.lod == 0:
            ladder.box((0.034, 0.008, v["l"] - 0.14), (lx - 0.002, yy + 0.015, v["z"]), "rubber", r=0.002)

    winch = parts["control_RoofOperator"]
    blue = ROLE["RoofOperator"]
    winch.box((0.075, 0.22, v["l"] - 0.04), (lx - 0.005, y, z), "slate", r=0.022, seg=2)          # gear case between the posts
    for q in (z0, z1):                                                                            # brackets round the posts
        for yy in (y - 0.075, y + 0.075):
            winch.box((0.085, 0.045, 0.085), (lx, yy, q), "metal", r=0.012)
    winch.cyl(0.095, 0.030, (lx - 0.055, y, z), blue, axis="x", sides=16, bevel=0.008)            # drum flange on the shaft
    winch.cyl(0.034, 0.060, (lx - 0.085, y, z), "metal", axis="x", sides=10, bevel=0.008)
    crank = lx - 0.115
    end = (crank, y - 0.155, z + 0.135)
    winch.tube([(crank, y, z), end], 0.030, blue, sides=8)                                         # crank arm
    winch.cyl(0.046, 0.045, (crank, y, z), blue, axis="x", sides=12, bevel=0.01)
    winch.cyl(0.046, 0.045, end, blue, axis="x", sides=12, bevel=0.01)
    winch.cyl(0.040, 0.110, (crank - 0.075, end[1], end[2]), "amber", axis="x", sides=12, bevel=0.012)   # hand grip
    winch.cyl(0.048, 0.016, (crank - 0.136, end[1], end[2]), "metal", axis="x", sides=12, bevel=0)


# ------------------------------------------------------------------ 7 supervisor
def supervisor(parts):
    desk, v = parts["supervisor_desk"], SOLIDS["supervisor_desk"]
    x, y, z = c("Supervisor")
    yt = top("supervisor_desk")
    face = v["x"] + v["w"] / 2
    zc, l = v["z"], v["l"]
    desk.box((v["w"] - 0.02, v["h"] - 0.10, l - 0.03), (v["x"] - 0.01, FLOOR + (v["h"] - 0.10) / 2 + 0.05, zc), "slate_dark", r=0.035, seg=2)
    desk.box((v["w"] - 0.06, 0.07, l - 0.08), (v["x"] - 0.03, FLOOR + 0.035, zc), "rubber", r=0.01)
    desk.box((v["w"] + 0.004, 0.052, l), (v["x"], yt - 0.026, zc), "wood", r=0.016, seg=2)
    for i, dz in enumerate((-0.33, 0.0, 0.33)):              # drawers
        desk.box((0.012, 0.46, 0.29), (face - 0.017, 0.75, zc + dz), "teal_dark", r=0.006)
        desk.box((0.016, 0.016, 0.11), (face - 0.006, 0.91, zc + dz), "metal", r=0.006)
        if State.lod == 0:
            desk.box((0.004, 0.045, 0.09), (face - 0.010, 0.80, zc + dz), "paper", r=0)
    # rule cards, fanned
    for i, header in enumerate(("teal", "amber", "role_Supervisor")):
        rot = T(x - 0.06 + i * 0.012, yt + 0.006 + i * 0.008, z - 0.40 + i * 0.075) @ RY(-14 + i * 12)
        desk.box((0.17, 0.008, 0.22), (0, 0, 0), "paper", r=0.002, rot=rot)
        if State.lod == 0:
            desk.box((0.15, 0.003, 0.045), (0, 0.0055, 0.072), header, r=0, rot=rot)
            for k in range(3):
                desk.box((0.12 - k * 0.018, 0.003, 0.010), (-0.008 * k, 0.0055, 0.015 - k * 0.032), "slate", r=0, rot=rot)
    # screen on a stand
    sx, sz = x - 0.12, z + 0.34
    desk.box((0.11, 0.018, 0.16), (sx, yt + 0.009, sz), "rubber", r=0.006)
    desk.box((0.025, 0.09, 0.05), (sx - 0.02, yt + 0.055, sz), "metal_dark", r=0.008)
    desk.box((0.045, 0.21, 0.32), (sx - 0.005, yt + 0.185, sz), "rubber", r=0.018, seg=2)
    desk.box((0.006, 0.17, 0.27), (sx + 0.019, yt + 0.185, sz), "screen_dark", r=0.002, kind="glow")
    if State.lod == 0:
        for k, (w, colour) in enumerate(((0.21, "screen"), (0.16, "screen"), (0.19, "sign"), (0.12, "screen"))):
            desk.box((0.003, 0.018, w), (sx + 0.0235, yt + 0.245 - k * 0.036, sz - (0.23 - w) / 2), colour, r=0, kind="glow")
        # ink pad, pencil pot, the big rest-call button
        desk.box((0.12, 0.022, 0.15), (x - 0.02, yt + 0.011, z + 0.17), "metal", r=0.007)
        desk.box((0.09, 0.008, 0.12), (x - 0.02, yt + 0.025, z + 0.17), "role_Supervisor", r=0.003)
        desk.cyl(0.038, 0.10, (x - 0.11, yt + 0.05, z - 0.10), "teal", sides=12)
        for k, colour in enumerate(("yellow", "amber", "paper")):
            desk.tube([(x - 0.11, yt + 0.09, z - 0.10), (x - 0.11 + (k - 1) * 0.022, yt + 0.19, z - 0.10 + (k - 1) * 0.012)], 0.008, colour, sides=5)
    desk.cyl(0.065, 0.030, (x - 0.10, yt + 0.015, z + 0.02), "slate_dark", sides=16)
    desk.lathe([(0, 0.0), (0.045, 0.0), (0.043, 0.022), (0.028, 0.040), (0, 0.047)], (x - 0.10, yt + 0.028, z + 0.02), "lamp_amber", sides=16, kind="glow")

    stamp = parts["control_Supervisor"]
    px = x - 0.04
    stamp.box((0.13, 0.042, 0.15), (px, yt + 0.033, z - 0.14 + 0.14), "rubber", r=0.012)
    stamp.box((0.11, 0.030, 0.13), (px, yt + 0.068, z), "metal", r=0.008)
    stamp.lathe([(0, 0.0), (0.040, 0.0), (0.022, 0.035), (0.020, 0.075), (0.030, 0.095), (0, 0.095)], (px, yt + 0.08, z), "wood", sides=14)
    stamp.ball(0.070, (px, yt + 0.210, z), ROLE["Supervisor"], sides=11, rings=6, squash=0.9)


# ------------------------------------------------------------------ 8 mechanic
def mechanic(parts):
    panel, v = parts["mechanic_panel"], SOLIDS["mechanic_panel"]
    x, y, z = c("Mechanic")
    face = mech_face()
    yt = top("mechanic_panel")
    panel.box((v["w"], v["h"], v["l"] - 0.02), (0, FLOOR + v["h"] / 2, v["z"] - 0.01), "slate_dark", r=0.045, seg=2)
    panel.ring(rounded_rect(-0.975, 0.975, FLOOR + 0.03, yt - 0.025, 0.08, 3), rounded_rect(-0.915, 0.915, FLOOR + 0.09, yt - 0.085, 0.05, 3),
               0.0, 0.022, "teal", chamfer=0.008, mapping=lambda p, d: (p[0], p[1], face - 0.018 + d))
    panel.box((1.95, 0.07, 0.05), (0, yt - 0.03, face - 0.03), "metal", r=0.02)
    # engine hatch
    panel.box((1.20, 0.54, 0.026), (0, 0.73, face - 0.006), "metal", r=0.011, seg=2)
    panel.cyl(0.022, 0.44, (0, 0.945, face + 0.010), "yellow", axis="x", sides=10, bevel=0.009)
    for hx in (-0.19, 0.19):
        panel.box((0.045, 0.05, 0.03), (hx, 0.945, face + 0.006), "metal_dark", r=0.01)
    for i in range(4):
        panel.box((0.62, 0.028, 0.014), (0, 0.55 + i * 0.065, face + 0.009), "slate", r=0.006)
    if State.lod == 0:
        for hx in (-0.55, 0.55):
            for hy in (0.51, 0.95):
                panel.cyl(0.020, 0.012, (hx, hy, face + 0.011), "metal_dark", axis="z", sides=8)
        for hy in (0.60, 0.86):
            panel.cyl(0.018, 0.10, (-0.605, hy, face + 0.008), "metal_dark", sides=8)
    # fuse box with eight toggles
    panel.box((0.50, 0.38, 0.030), (-0.57, 1.43, face - 0.002), "rubber", r=0.012, seg=2)
    for i in range(8):
        sx_, sy = -0.73 + (i % 4) * 0.107, 1.50 - (i // 4) * 0.155
        if State.lod < 2:
            panel.box((0.056, 0.085, 0.016), (sx_, sy, face + 0.018), "metal", r=0.004)
        on = i % 3 != 0
        panel.box((0.032, 0.062, 0.034), (sx_, sy + (0.008 if on else -0.008), face + 0.040), "amber" if on else "paper", r=0.01,
                  rot=RX(-22 if on else 22))
        if State.lod == 0:
            panel.cyl(0.010, 0.006, (sx_, sy + 0.058, face + 0.018), "screen" if on else "slate", axis="z", sides=6, bevel=0, kind="glow" if on else None)
    # temperature gauges
    for gx, gy, r, needle in ((0.54, 1.52, 0.115, 38), (0.79, 1.36, 0.075, -50)):
        panel.cyl(r + 0.014, 0.034, (gx, gy, face + 0.004), "metal", axis="z", sides=14)
        panel.cyl(r, 0.006, (gx, gy, face + 0.022), "paper", axis="z", sides=14, bevel=0)
        if State.lod == 0:
            for k in range(5):
                a = math.radians(150 - k * 30)
                panel.box((0.009, 0.026, 0.003), (0, 0, 0), "amber" if k >= 4 else "teal", r=0,
                          rot=T(gx + r * 0.76 * math.cos(a), gy + r * 0.76 * math.sin(a), face + 0.027) @ RZ(math.degrees(a) - 90))
            panel.box((0.010, r * 0.75, 0.004), (0, r * 0.30, 0), "ink", r=0, rot=T(gx, gy, face + 0.029) @ RZ(needle))
            panel.cyl(0.016, 0.008, (gx, gy, face + 0.031), "ink", axis="z", sides=8, bevel=0.002)
    # coolant pipe from the valve to the hatch, with flanges
    path = [(x + 0.02, y, face + 0.002), (x + 0.36, y, face + 0.002), (x + 0.36, 1.05, face + 0.002), (0.80, 1.05, face + 0.002),
            (0.80, 0.55, face + 0.002)]
    panel.tube(path, 0.030, "teal_light", sides=7, fillet=0.07, fillet_steps=2)
    for at, axis in (((x + 0.30, y, face + 0.002), "x"), ((0.80, 0.80, face + 0.002), "y"), ((0.80, 0.56, face + 0.002), "y")):
        panel.cyl(0.043, 0.035, at, "metal", axis=axis, sides=10)

    wheel = parts["control_Mechanic"]
    wz = face + 0.05
    wheel.torus(0.180, 0.035, (x, y, wz), ROLE["Mechanic"], axis="z", sides=18, section=6)
    for angle in (45, 135, 225, 315):
        a = math.radians(angle)
        wheel.tube([(x, y, wz), (x + 0.17 * math.cos(a), y + 0.17 * math.sin(a), wz)], 0.022, "metal", sides=6)
    wheel.cyl(0.060, 0.064, (x, y, wz + 0.006), "amber", axis="z", sides=14, bevel=0.012)
    wheel.cyl(0.022, 0.06, (x, y, face + 0.020), "metal_dark", axis="z", sides=8)


# ------------------------------------------------------------------ numbered plates
PLATE_Y, PLATE_W, PLATE_H = 2.14, 0.36, 0.22


def icon(name):
    """(ink polygons, holes drawn over them in the plate colour), in metres; no stroke is thinner than 3 cm."""
    def quad(x0, y0, x1, y1):
        return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]

    def ringseg(r0, r1, n=14):
        out = []
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            out.append([(r0 * math.cos(a), r0 * math.sin(a)), (r1 * math.cos(a), r1 * math.sin(a)),
                        (r1 * math.cos(b), r1 * math.sin(b)), (r0 * math.cos(b), r0 * math.sin(b))])
        return out

    holes = []
    if name == "Driver":                                     # steering wheel
        ink = ringseg(0.046, 0.076) + [quad(-0.05, -0.015, 0.05, 0.015), quad(-0.015, -0.05, 0.015, 0.0)]
    elif name == "Navigator":                                # heading arrow
        ink = [[(0, 0.078), (-0.070, -0.072), (0, -0.030)], [(0, 0.078), (0, -0.030), (0.070, -0.072)]]
    elif name == "Conductor":                                # one ticket, a bite out of each short side, one punched hole
        w, h, r = 0.080, 0.050, 0.021
        right = [(w + r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in (270, 225, 180, 135, 90)]
        left = [(-w + r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in (90, 45, 0, -45, -90)]
        ca, sa = math.cos(math.radians(24)), math.sin(math.radians(24))
        ink = [[(u * ca - v * sa, u * sa + v * ca) for u, v in [(-w, -h), (w, -h)] + right + [(w, h), (-w, h)] + left]]
        holes = [circle(0.026 * ca, 0.026 * sa, 0.017, 12)]
    elif name == "DoorOperator":                             # "open the doors": two bars next to a 4 read as "411"
        ink = [[(-0.078, 0.0), (-0.016, -0.066), (-0.016, 0.066)], [(0.078, 0.0), (0.016, 0.066), (0.016, -0.066)]]
    elif name == "Entertainer":                              # one note
        ink = [circle(-0.022, -0.042, 0.036, 14), quad(-0.016, -0.042, 0.014, 0.078),
               [(0.014, 0.078), (0.070, 0.044), (0.070, 0.004), (0.014, 0.040)]]
    elif name == "RoofOperator":                             # up, off the floor
        ink = [[(0, 0.080), (-0.070, 0.008), (0.070, 0.008)], quad(-0.020, -0.034, 0.020, 0.010), quad(-0.070, -0.078, 0.070, -0.046)]
    elif name == "Supervisor":                               # star
        ink = [[((0.084 if i % 2 == 0 else 0.042) * math.cos(math.pi / 2 + i * math.pi / 5),
                 (0.084 if i % 2 == 0 else 0.042) * math.sin(math.pi / 2 + i * math.pi / 5)) for i in range(10)]]
    else:                                                    # Mechanic: a gear
        ink = ringseg(0.022, 0.054)
        for i in range(6):
            a = math.pi / 6 + i * math.pi / 3
            ca, sa = math.cos(a), math.sin(a)
            ink.append([(r * ca - s_ * sa, r * sa + s_ * ca) for r, s_ in ((0.046, -0.016), (0.078, -0.016), (0.078, 0.016), (0.046, 0.016))])
    return ink, holes


# Documentation/ART_STYLE_BIBLE.md 4.2
NUMBER = {"Driver": 1, "Navigator": 2, "Conductor": 3, "DoorOperator": 4, "Mechanic": 5, "RoofOperator": 6, "Entertainer": 7,
          "Supervisor": 8}


def plate_pose(name):
    """(centre, facing normal) of a station's plate: all eight at one height, each in front of nothing else."""
    st, pv = STATIONS[name], SOLIDS["driver_partition"]
    if name == "Mechanic":
        return Vector((0.0, PLATE_Y, -D["halfLength"] + 0.04)), Vector((0, 0, 1))
    if name == "Driver":                                     # on the front corner pillar, turned to the driver
        return Vector((V["plate_driver"][0], PLATE_Y, V["plate_driver"][1])), Vector((0.74, 0, -0.67)).normalized()
    if name == "Navigator":                                  # on the partition screen, above the map desk
        return Vector((V["plate_navigator_x"], PLATE_Y, pv["z"] - 0.036)), Vector((0, 0, -1))
    wall = V["plate_wall"] if st["x"] > 0 else -V["plate_wall"]
    z = st["z"] - (0.50 if name == "RoofOperator" else 0.0)  # beside the ladder, not behind it
    return Vector((wall, PLATE_Y, z)), Vector((-1 if wall > 0 else 1, 0, 0))


def plates(parts):
    for st in D["stations"]:
        name = st["id"]
        number = NUMBER[name]
        part = parts[f"station_plate_{name}"]
        centre, normal = plate_pose(name)
        right = Vector((0, 1, 0)).cross(-normal).normalized()   # the reader's right
        up = Vector((0, 1, 0))

        def place(u, v, d, centre=centre, right=right, up=up, normal=normal):
            p = centre + right * u + up * v + normal * (0.01 + d)
            return (p.x, p.y, p.z)

        def slab(w, h, d0, d1, colour, radius):
            outline = rounded_rect(-w / 2, w / 2, -h / 2, h / 2, radius, 3 if State.lod == 0 else 1)
            verts = [place(u, v, d0) for u, v in outline] + [place(u, v, d1) for u, v in outline]
            m = len(outline)
            faces = [list(range(m))[::-1], [m + i for i in range(m)]]
            faces += [[i, (i + 1) % m, m + (i + 1) % m, m + i] for i in range(m)]
            part.add(verts, faces, colour)

        slab(PLATE_W, PLATE_H, -0.020, 0.0, ROLE[name], 0.035)
        slab(PLATE_W + 0.030, PLATE_H + 0.030, -0.014, -0.006, "ink", 0.048)     # border: stands out on cream and on teal
        if State.lod == 2:
            continue
        ink = "paper" if name in ("RoofOperator", "Entertainer") else "ink"
        lettering(part, str(number), 0.150, 0.030, lambda u, v, d, p=place: p(u - 0.090, v, d), 0.006, ink, kind="toy")
        marks, holes = icon(name)
        for polys, depth, colour in ((marks, 0.004, ink), (holes, 0.0055, ROLE[name])):
            for poly in polys:
                pts = [place(0.072 + u, v, depth) for u, v in poly]
                flat = [Vector((u, v, 0)) for u, v in poly]
                for tri in tessellate_polygon([flat]):
                    part.add([pts[i] for i in tri], [[0, 1, 2]], colour, solid=False, hint=lambda c_, nn=normal: nn)
        if State.lod:
            continue
        if name in ("Navigator",):
            continue                                         # screwed to the partition frame
        if name == "Mechanic":                               # two stays up to the rear window frame
            for sx in (-0.11, 0.11):
                part.box((0.026, 0.16, 0.012), (sx, PLATE_Y + 0.19, centre.z - 0.012), "metal", r=0)
        elif name == "Driver":                               # an arm back to the pillar
            part.tube([tuple(centre - normal * 0.006), (-IN_W, PLATE_Y, centre.z - 0.02)], 0.017, "metal", sides=6)
        else:                                                # hung from a bracket in front of the window
            sx = 1 if centre.x > 0 else -1
            part.box((0.014, 0.19, 0.028), (sx * V["plate_bracket"][0], PLATE_Y + 0.205, centre.z), "metal", r=0)
            part.box((0.034, 0.028, 0.05), (sx * V["plate_bracket"][1], PLATE_Y + 0.29, centre.z), "metal", r=0.006)


def build(parts):
    driver(parts)
    navigator(parts)
    conductor(parts)
    entertainer(parts)
    door_operator(parts)
    roof_operator(parts)
    supervisor(parts)
    mechanic(parts)
    plates(parts)
