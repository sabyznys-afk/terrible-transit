"""9 Civic & Public Toybox buildings: Town Hall, Police, Fire Station, School, Library, Clinic, Community Centre, Sports Hall, Post Office."""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arch as a  # noqa: E402
import kit as k  # noqa: E402
from make import INSET, YW, Shell  # noqa: E402


def _civic_box(m, w, depth, eave, wall_c, roof_c, trim, door_c, title, cols, rows_z, portico_w=2.4,
               roof_style="hipped", ridge_h=2.2, sign_col="paper", ink_c="ink", tower=False):
    hx = w / 2 - INSET
    front, back, right, left = a.faces_of(hx, depth)
    fw = a.Wall(front, -hx, hx, 0.0, eave, wall_c)
    bw = a.Wall(back, -hx, hx, 0.0, eave, wall_c)
    rw = a.Wall(right, -depth, depth, 0.0, eave, wall_c)
    lw = a.Wall(left, -depth, depth, 0.0, eave, wall_c)

    if portico_w > 0:
        a.portico(m, front, 0.0, portico_w, 2.65, depth=0.95, colour=trim, door_colour=door_c, pediment=True)
    a.door(m, fw, 0.0, 1.45, 2.5, door_c, trim=trim, glazed=True, depth=0.25)
    for z0 in rows_z:
        for cu in cols:
            if z0 < 2.5 and abs(cu) < 1.4:
                continue
            a.window(m, fw, cu, z0, 1.3, 1.65, trim=trim, depth=0.18, arch=0.45 if z0 > 3 else None)
    a.fascia(m, front, -min(3.8, hx - 0.4), min(3.8, hx - 0.4), eave - 0.85, eave - 0.25, sign_col, title, ink_c, trim,
             d=0.1, stroke=0.06, fit=min(6.4, w - 1.6))

    for wall in (rw, lw):
        for z0 in rows_z:
            a.window(m, wall, -depth * 0.45, z0, 1.2, 1.5, trim=trim, casing=False, glint=False, depth=0.12)
            a.window(m, wall, depth * 0.45, z0, 1.2, 1.5, trim=trim, casing=False, glint=False, depth=0.12)
    for z0 in rows_z:
        for cu in (-hx * 0.55, 0.0, hx * 0.55):
            if z0 < 2.5 and abs(cu) < 0.8:
                continue
            a.window(m, bw, cu, z0, 1.2, 1.5, trim=trim, casing=False, glint=False, depth=0.12)
    a.door(m, bw, 0.0, 1.1, 2.25, door_c, trim=trim, glazed=False, depth=0.15, simple=True)

    for wall in (fw, bw, rw, lw):
        wall.emit(m)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * (hx - 0.16), sx * (w / 2)))
            y0, y1 = sorted((sy * (depth - 0.10), sy * (depth + 0.06)))
            a.box(m, x0, x1, y0, y1, 0.0, eave, trim, hide="b")
    for f, hf in ((front, hx), (back, hx), (right, depth), (left, depth)):
        a.moulding(m, f, -hf, hf, [(0, 0.0), (0.07, 0.0), (0.07, 0.42), (0, 0.48)], "stone_dark", caps=False)
        a.moulding(m, f, -hf, hf, [(0, eave - 0.18), (0.14, eave - 0.1), (0.14, eave + 0.06), (0, eave + 0.1)], trim, caps=False)

    if roof_style == "hipped":
        a.hipped_roof(m, -w / 2, w / 2, -depth, depth, eave, eave + ridge_h, roof_c, ridge=trim)
    elif roof_style == "mansard":
        a.mansard_roof(m, -w / 2, w / 2, -depth, depth, eave, eave + ridge_h, roof_c)
    elif roof_style == "barrel":
        a.barrel_roof(m, -w / 2, w / 2, -depth, depth, eave, ridge_h, roof_c, trim=trim)
    elif roof_style == "parapet":
        a.box(m, -w / 2, w / 2, -depth, depth, eave, eave + 0.7, wall_c, hide="b")
        a.box(m, -w / 2 - 0.06, w / 2 + 0.06, -depth - 0.06, depth + 0.06, eave + 0.7, eave + 0.84, trim, hide="")
    else:
        a.pitched_roof(m, -w / 2, w / 2, depth + 0.24, eave, eave + ridge_h, roof_c, axis="x", courses=3, ridge=trim)
        a.gable_ends(m, w / 2, depth, eave, eave + ridge_h, wall_c)

    if tower:
        a.spire_tower(m, 0.0, 0.0, 1.35, eave, eave + 3.2, eave + 5.6, wall_c, roof_c, trim=trim, clock=True)


def civic_town_hall(m):
    if m.lod == 2:
        k.shell_lod2(m, 6.0, 3.6, 9.6, "stone", windows=[(-4.0, 4.2, 1.4), (0.0, 4.2, 1.4), (4.0, 4.2, 1.4)])
        a.hipped_roof(m, -6.0, 6.0, -3.6, 3.6, 9.6, 12.0, "slate_dark")
        a.box(m, -1.35, 1.35, -1.35, 1.35, 9.6, 14.5, "stone", hide="b")
        return
    _civic_box(m, 12.0, 3.6, 9.6, "stone", "slate_dark", "cream", "navy", "TOWN HALL",
               (-4.2, -2.1, 0.0, 2.1, 4.2), (1.0, 4.5), portico_w=3.2, roof_style="hipped", ridge_h=2.4,
               sign_col="navy", ink_c="paper", tower=True)


def civic_police_station(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.2, 7.2, "brick", windows=[(-2.6, 4.0, 1.2), (2.6, 4.0, 1.2)])
        return
    _civic_box(m, 9.0, 3.2, 7.2, "brick", "slate", "stone", "navy", "POLICE",
               (-2.8, 0.0, 2.8), (1.0, 4.0), portico_w=2.3, roof_style="parapet",
               sign_col="navy", ink_c="paper")
    if m.lod < 2:
        a.lathe(m, (0.0, -3.55, 2.85), [(0.16, 0), (0.16, 0.36), (0.02, 0.42)], "dusty_blue", segments=8, kind="glow")


def civic_fire_station(m):
    if m.lod == 2:
        k.shell_lod2(m, 6.0, 3.8, 7.4, "brick", windows=[(-3.5, 4.4, 1.2), (3.5, 4.4, 1.2)])
        a.box(m, -1.2, 1.2, 1.4, 3.6, 7.4, 12.0, "brick", hide="b")
        return
    w, depth, eave = 12.0, 3.8, 7.4
    hx = w / 2 - INSET
    front, back, right, left = a.faces_of(hx, depth)
    fw = a.Wall(front, -hx, hx, 0.0, eave, "brick")
    bw = a.Wall(back, -hx, hx, 0.0, eave, "brick")
    rw = a.Wall(right, -depth, depth, 0.0, eave, "brick")
    lw = a.Wall(left, -depth, depth, 0.0, eave, "brick")
    # Two wide appliance roller bays (using brick/terracotta/cream, never reserved red_trouble)
    for cu in (-2.5, 2.5):
        a.roller_door(m, fw, cu, 3.6, 3.4, colour="terracotta", frame="stone")
    a.door(m, fw, -5.0, 0.95, 2.2, "wood_dark", trim="cream", depth=0.2)
    for cu in (-3.8, -1.2, 1.2, 3.8):
        a.window(m, fw, cu, 4.2, 1.25, 1.45, trim="stone", depth=0.16)
    a.fascia(m, front, -4.0, 4.0, 6.3, 7.0, "cream", "FIRE STATION", "brick_dark", "stone", d=0.12, stroke=0.06, fit=7.2)
    for wall in (rw, lw):
        a.window(m, wall, 0.0, 4.2, 1.3, 1.45, trim="stone", casing=False, glint=False, depth=0.12)
    a.door(m, bw, 0.0, 1.2, 2.25, "wood_dark", trim="stone", glazed=False, depth=0.14, simple=True)
    for wall in (fw, bw, rw, lw):
        wall.emit(m)
    a.box(m, -w / 2, w / 2, -depth, depth, eave, eave + 0.55, "brick", hide="b")
    a.box(m, -w / 2 - 0.05, w / 2 + 0.05, -depth - 0.05, depth + 0.05, eave + 0.55, eave + 0.68, "stone", hide="")
    # Hose drying tower at rear right
    a.spire_tower(m, 4.2, 2.1, 1.2, eave, eave + 4.4, eave + 5.8, "brick", "slate_dark", trim="stone", clock=False)


def civic_school(m):
    if m.lod == 2:
        k.shell_lod2(m, 6.0, 3.4, 7.6, "ochre", windows=[(-4.0, 4.2, 1.4), (0.0, 4.2, 1.4), (4.0, 4.2, 1.4)])
        a.pitched_roof(m, -6.0, 6.0, 3.6, 7.6, 9.8, "terracotta")
        a.gable_ends(m, 6.0, 3.4, 7.6, 9.8, "ochre")
        return
    _civic_box(m, 12.0, 3.4, 7.6, "ochre", "terracotta", "cream", "forest", "SCHOOL",
               (-4.2, -2.1, 0.0, 2.1, 4.2), (1.0, 4.1), portico_w=2.8, roof_style="eaves", ridge_h=2.2,
               sign_col="cream", ink_c="forest", tower=True)


def civic_library(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.2, 7.0, "cream", windows=[(-2.4, 3.8, 1.3), (2.4, 3.8, 1.3)])
        a.mansard_roof(m, -4.5, 4.5, -3.2, 3.2, 7.0, 8.9, "slate")
        return
    _civic_box(m, 9.0, 3.2, 7.0, "cream", "slate", "stone", "plum", "LIBRARY",
               (-2.6, 0.0, 2.6), (1.0, 3.9), portico_w=2.6, roof_style="mansard", ridge_h=1.9,
               sign_col="plum", ink_c="paper")


def civic_clinic(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.2, 7.0, "paper", windows=[(-2.5, 3.9, 1.3), (2.5, 3.9, 1.3)])
        return
    _civic_box(m, 9.0, 3.2, 7.0, "paper", "slate", "mint", "forest", "CLINIC",
               (-2.7, 0.0, 2.7), (1.0, 3.9), portico_w=2.3, roof_style="parapet",
               sign_col="paper", ink_c="forest")
    if m.lod < 2:
        cf = a.Face((0, -3.2, 0), (1, 0, 0), (0, -1, 0))
        a.slab(m, cf, -0.18, 0.18, 4.2, 5.2, 0.0, 0.14, "leaf", c=0, kind="glow")
        a.slab(m, cf, -0.5, 0.5, 4.52, 4.88, 0.0, 0.14, "leaf", c=0, kind="glow")


def civic_community_centre(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 3.4, 6.4, "salmon", windows=[(-2.6, 3.5, 1.4), (2.6, 3.5, 1.4)])
        a.barrel_roof(m, -4.5, 4.5, -3.4, 3.4, 6.4, 1.8, "petrol")
        return
    _civic_box(m, 9.0, 3.4, 6.4, "salmon", "petrol", "cream", "petrol", "COMMUNITY",
               (-2.7, 0.0, 2.7), (1.0, 3.7), portico_w=2.4, roof_style="barrel", ridge_h=1.8,
               sign_col="cream", ink_c="petrol")


def civic_sports_hall(m):
    if m.lod == 2:
        k.shell_lod2(m, 6.0, 4.2, 7.4, "sage", windows=[(-3.5, 4.8, 1.6), (0.0, 4.8, 1.6), (3.5, 4.8, 1.6)])
        a.barrel_roof(m, -6.0, 6.0, -4.2, 4.2, 7.4, 2.4, "slate")
        return
    _civic_box(m, 12.0, 4.2, 7.4, "sage", "slate", "stone", "forest", "SPORTS HALL",
               (-4.0, -2.0, 2.0, 4.0), (4.6,), portico_w=2.8, roof_style="barrel", ridge_h=2.4,
               sign_col="forest", ink_c="paper")


def civic_post_office(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.6, "butter", windows=[(-1.4, 3.9, 1.2), (1.4, 3.9, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, 6.6, 8.5, "brick_dark")
        return
    _civic_box(m, 6.0, YW, 6.6, "butter", "brick_dark", "cream", "navy", "POST OFFICE",
               (-1.5, 1.5), (3.8,), portico_w=1.8, roof_style="hipped", ridge_h=1.9,
               sign_col="navy", ink_c="butter")


CIVIC_BUILDINGS = {
    "Civic_TownHall": (civic_town_hall, 12.0, [((12.0, 7.2, 12.0), (0, 0, 6.0))]),
    "Civic_PoliceStation": (civic_police_station, 9.0, [((9.0, 6.4, 8.1), (0, 0, 4.05))]),
    "Civic_FireStation": (civic_fire_station, 12.0, [((12.0, 7.6, 8.1), (0, 0, 4.05))]),
    "Civic_School": (civic_school, 12.0, [((12.0, 6.8, 9.8), (0, 0, 4.9))]),
    "Civic_Library": (civic_library, 9.0, [((9.0, 6.4, 8.9), (0, 0, 4.45))]),
    "Civic_Clinic": (civic_clinic, 9.0, [((9.0, 6.4, 7.9), (0, 0, 3.95))]),
    "Civic_CommunityCentre": (civic_community_centre, 9.0, [((9.0, 6.8, 8.2), (0, 0, 4.1))]),
    "Civic_SportsHall": (civic_sports_hall, 12.0, [((12.0, 8.4, 9.8), (0, 0, 4.9))]),
    "Civic_PostOffice": (civic_post_office, 6.0, [((6.0, 6.0, 8.5), (0, 0, 4.25))]),
}
