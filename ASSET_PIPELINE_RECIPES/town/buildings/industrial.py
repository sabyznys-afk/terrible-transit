"""7 Industrial & Service Toybox buildings: Brick Warehouse, Modern Warehouse, Workshop, Bus Garage, Delivery Depot, Bakery Factory, Utility Substation."""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arch as a  # noqa: E402
import kit as k  # noqa: E402
from make import INSET, YW, Shell  # noqa: E402


def _industrial(m, w, depth, eave, wall_c, roof_c, trim, door_c, title, bays=2, sawtooth=False, barrel=False,
                stacks=0, clerestory=False):
    hx = w / 2 - INSET
    front, back, right, left = a.faces_of(hx, depth)
    fw = a.Wall(front, -hx, hx, 0.0, eave, wall_c)
    bw = a.Wall(back, -hx, hx, 0.0, eave, wall_c)
    rw = a.Wall(right, -depth, depth, 0.0, eave, wall_c)
    lw = a.Wall(left, -depth, depth, 0.0, eave, wall_c)

    if bays == 2:
        for cu in (-w * 0.22, w * 0.22):
            a.roller_door(m, fw, cu, min(3.4, w * 0.3), 3.35, colour=door_c, frame=trim)
    elif bays == 1:
        a.roller_door(m, fw, -w * 0.16, min(3.4, w * 0.42), 3.35, colour=door_c, frame=trim)
        a.door(m, fw, w * 0.28, 1.0, 2.2, "wood_dark", trim=trim, glazed=True, depth=0.2)
    else:
        a.door(m, fw, 0.0, 1.2, 2.3, door_c, trim=trim, glazed=False, depth=0.2)

    if clerestory:
        for cu in (-w * 0.28, 0.0, w * 0.28) if w >= 9 else (-1.4, 1.4):
            a.window(m, fw, cu, eave - 1.75, 1.8, 0.95, trim=trim, depth=0.14)
    a.fascia(m, front, -min(3.5, hx - 0.3), min(3.5, hx - 0.3), eave - 0.8, eave - 0.25, "cream", title, "ink", trim,
             d=0.08, stroke=0.055, fit=min(6.0, w - 1.4))

    for wall in (rw, lw):
        a.window(m, wall, -depth * 0.42, eave - 1.8, 1.5, 0.95, trim=trim, casing=False, glint=False, depth=0.12)
        a.window(m, wall, depth * 0.42, eave - 1.8, 1.5, 0.95, trim=trim, casing=False, glint=False, depth=0.12)
    a.door(m, bw, 0.0, 1.1, 2.2, door_c, trim=trim, glazed=False, depth=0.14, simple=True)

    for wall in (fw, bw, rw, lw):
        wall.emit(m)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * (hx - 0.15), sx * (w / 2)))
            y0, y1 = sorted((sy * (depth - 0.10), sy * (depth + 0.06)))
            a.box(m, x0, x1, y0, y1, 0.0, eave, trim, hide="b")
    for f, hf in ((front, hx), (back, hx), (right, depth), (left, depth)):
        a.moulding(m, f, -hf, hf, [(0, 0.0), (0.06, 0.0), (0.06, 0.38), (0, 0.44)], "stone_dark", caps=False)

    if sawtooth:
        a.sawtooth_roof(m, -w / 2, w / 2, -depth, depth, eave, eave + 1.9, 3 if w >= 9 else 2, roof_c)
    elif barrel:
        a.barrel_roof(m, -w / 2, w / 2, -depth, depth, eave, 1.85, roof_c, trim=trim)
    else:
        a.box(m, -w / 2, w / 2, -depth, depth, eave, eave + 0.5, wall_c, hide="b")
        a.box(m, -w / 2 - 0.04, w / 2 + 0.04, -depth - 0.04, depth + 0.04, eave + 0.5, eave + 0.62, trim, hide="")
        a.box(m, -w * 0.25, w * 0.25, -0.7, 0.7, eave + 0.5, eave + 1.05, "metal", hide="b", surface="metal")

    for i in range(stacks):
        px = -w * 0.3 + i * 1.4
        a.lathe(m, (px, depth * 0.45, eave), [(0.26, 0), (0.22, 2.2), (0.28, 2.35)], "brick_dark", segments=8)


def ind_warehouse_brick(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.6, 6.2, "brick")
        return
    _industrial(m, 9.0, 3.6, 6.2, "brick", "slate_dark", "stone", "slate", "WAREHOUSE", bays=2, sawtooth=True, clerestory=True)


def ind_warehouse_modern(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.6, 6.2, "slate")
        return
    _industrial(m, 9.0, 3.6, 6.2, "slate", "charcoal", "metal", "dusty_blue", "LOGISTICS", bays=2, sawtooth=False, clerestory=True)


def ind_workshop(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, 3.0, 5.2, "ochre")
        return
    _industrial(m, 6.0, 3.0, 5.2, "ochre", "slate_dark", "charcoal", "petrol", "WORKSHOP", bays=1, sawtooth=True, clerestory=True)


def ind_bus_garage(m):
    if m.lod == 2:
        k.shell_lod2(m, 6.0, 4.2, 6.4, "stone")
        a.barrel_roof(m, -6.0, 6.0, -4.2, 4.2, 6.4, 2.0, "petrol")
        return
    _industrial(m, 12.0, 4.2, 6.4, "stone", "petrol", "slate_dark", "mustard", "BUS DEPOT", bays=2, barrel=True, clerestory=True)


def ind_delivery_depot(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.5, 5.6, "cream")
        return
    _industrial(m, 9.0, 3.5, 5.6, "cream", "forest", "slate_dark", "forest", "PARCELS", bays=2, sawtooth=False, clerestory=True)
    if m.lod < 2:
        a.slab(m, a.Face((0, -3.5, 0), (1, 0, 0), (0, -1, 0)), -4.2, 4.2, 3.5, 3.72, 0.0, 1.35, "metal", c=0.02, surface="metal")


def ind_bakery_factory(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.6, 6.4, "terracotta")
        return
    _industrial(m, 9.0, 3.6, 6.4, "terracotta", "slate", "cream", "wood", "MILLWORKS", bays=1, sawtooth=True, stacks=2, clerestory=True)


def ind_utility_substation(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, 2.8, 4.4, "brick_dark")
        return
    _industrial(m, 6.0, 2.8, 4.4, "brick_dark", "slate_dark", "stone", "charcoal", "POWER", bays=0, clerestory=False)
    if m.lod < 2:
        for sx in (-1.6, 1.6):
            a.lathe(m, (sx, -2.5, 4.4), [(0.24, 0), (0.24, 0.7), (0.14, 0.9)], "metal", segments=6, surface="metal")


INDUSTRIAL_BUILDINGS = {
    "Ind_WarehouseBrick": (ind_warehouse_brick, 9.0, [((9.0, 7.2, 8.1), (0, 0, 4.05))]),
    "Ind_WarehouseModern": (ind_warehouse_modern, 9.0, [((9.0, 7.2, 7.2), (0, 0, 3.6))]),
    "Ind_Workshop": (ind_workshop, 6.0, [((6.0, 6.0, 7.1), (0, 0, 3.55))]),
    "Ind_BusGarage": (ind_bus_garage, 12.0, [((12.0, 8.4, 8.4), (0, 0, 4.2))]),
    "Ind_DeliveryDepot": (ind_delivery_depot, 9.0, [((9.0, 7.0, 6.6), (0, 0, 3.3))]),
    "Ind_BakeryFactory": (ind_bakery_factory, 9.0, [((9.0, 7.2, 8.8), (0, 0, 4.4))]),
    "Ind_UtilitySubstation": (ind_utility_substation, 6.0, [((6.0, 5.6, 5.3), (0, 0, 2.65))]),
}
