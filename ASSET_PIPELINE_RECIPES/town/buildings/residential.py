"""16 Residential Toybox buildings: detached, semi-detached, terraced, apartments, corners & timber heritage."""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arch as a  # noqa: E402
import kit as k  # noqa: E402
from make import FL, INSET, YW, Shell, rear, side_windows  # noqa: E402


def _eaves_gable(m, half, depth, eave, ridge, wall_c, roof_c, ridge_c="slate_dark", dormer_x=None):
    a.pitched_roof(m, -half, half, depth + 0.24, eave, ridge, roof_c, axis="x", courses=3, ridge=ridge_c)
    if m.lod < 2:
        for s in (-1, 1):
            a.extrude_x(m, a.ccw([(-depth, eave), (depth, eave), (0, ridge)]), s * (half - 0.14), s * half, wall_c)
    if dormer_x is not None and m.lod < 2:
        a.dormer(m, dormer_x, -depth + 0.45, -0.3, eave + 0.35, 1.35, 1.15, wall_c, roof_c, rise=0.35)


def _detached_house(m, w, depth, eave, ridge, wall_c, roof_c, trim, door_c, shutter_c, roof_style="hipped",
                    porch=True, bay=False, half_timber=False, balcony_z=None, number="10"):
    s = Shell(w, eave, wall_c)
    hx = w / 2 - INSET
    # Override front/back depth for detached footprint
    front, back, right, left = a.faces_of(hx, depth)
    fw = a.Wall(front, -hx, hx, 0.0, eave, wall_c)
    bw = a.Wall(back, -hx, hx, 0.0, eave, wall_c)
    rw = a.Wall(right, -depth, depth, 0.0, eave, wall_c)
    lw = a.Wall(left, -depth, depth, 0.0, eave, wall_c)

    if porch:
        a.portico(m, front, -hx * 0.42 if w >= 6 else 0.0, 1.65, 2.35, depth=0.75, colour=trim, door_colour=door_c,
                  pediment=(roof_style == "hipped"))
    du = -hx * 0.42 if w >= 6 else 0.0
    a.door(m, fw, du, 1.04, 2.24, door_c, trim=trim, glazed=True, depth=0.22)
    a.slab(m, front, du + 0.68, du + 1.06, 1.72, 2.02, 0.0, 0.06, "cream", c=0)
    a.letters(m, front, number, 0.18, 0.032, du + 0.87, 1.87, "ink", 0.06, 0.08)

    if w >= 6.0:
        wu = hx * 0.46
        if bay:
            a.bay_window(m, front, wu, 0.88, 1.85, 1.55, trim, trim=trim, depth=0.45)
        else:
            a.window(m, fw, wu, 0.92, 1.45, 1.42, trim=trim, shutters=shutter_c, depth=0.16)
    if eave >= 6.0:
        for cu in (-hx * 0.5, hx * 0.5) if w >= 6 else (0.0,):
            a.window(m, fw, cu, 3.85, 1.24, 1.5, trim=trim, shutters=shutter_c, depth=0.16)
            if m.lod == 0:
                a.window_box(m, front, cu, 3.74, 1.38, ("paper", "rose"))
        if balcony_z:
            a.balcony(m, front, 0.0, balcony_z, min(3.2, w * 0.55), depth=0.65, colour=trim)
    if half_timber:
        a.timber_framing(m, front, -hx + 0.15, hx - 0.15, 3.35, eave - 0.12, colour="wood_dark", bays=3)

    # Sides & rear windows
    for wall in (rw, lw):
        a.window(m, wall, 0.0, 1.05, 1.1, 1.3, trim=trim, casing=False, glint=False, depth=0.12)
        if eave >= 6.0:
            a.window(m, wall, 0.0, 3.9, 1.1, 1.35, trim=trim, casing=False, glint=False, depth=0.12)
    a.window(m, bw, -hx * 0.45 if w >= 6 else -0.6, 1.05, 1.2, 1.3, trim=trim, casing=False, glint=False, depth=0.12)
    a.door(m, bw, hx * 0.45 if w >= 6 else 0.7, 0.96, 2.15, door_c, trim=trim, glazed=False, depth=0.14, simple=True)
    if eave >= 6.0:
        a.window(m, bw, 0.0, 3.9, 1.2, 1.4, trim=trim, casing=False, glint=False, depth=0.12)

    for wall in (fw, bw, rw, lw):
        wall.emit(m)

    # Corner strips & plinth
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * (hx - 0.14), sx * (w / 2)))
            y0, y1 = sorted((sy * (depth - 0.10), sy * (depth + 0.06)))
            a.box(m, x0, x1, y0, y1, 0.0, eave, trim, hide="b")
    for f, hf in ((front, hx), (back, hx), (right, depth), (left, depth)):
        a.moulding(m, f, -hf, hf, [(0, 0.0), (0.06, 0.0), (0.06, 0.34), (0, 0.4)], "stone_dark", caps=False)

    if roof_style == "hipped":
        a.hipped_roof(m, -w / 2, w / 2, -depth, depth, eave, ridge, roof_c, ridge=trim)
    elif roof_style == "mansard":
        a.mansard_roof(m, -w / 2, w / 2, -depth, depth, eave, ridge, roof_c)
    else:
        _eaves_gable(m, w / 2, depth, eave, ridge, wall_c, roof_c, dormer_x=0.0 if w >= 6 else None)
    a.chimney(m, hx * 0.55, 0.2, eave, ridge + 0.7, pots=2 if w >= 6 else 1)


def res_cottage_detached(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, 2.7, 3.6, "flour", windows=[(0.8, 1.1, 1.1)])
        a.hipped_roof(m, -3.0, 3.0, -2.7, 2.7, 3.6, 5.6, "terracotta")
        return
    _detached_house(m, 6.0, 2.6, 3.6, 5.6, "flour", "terracotta", "cream", "forest", "forest",
                    roof_style="eaves", porch=True, number="4")


def res_villa_detached(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, 2.9, 6.4, "cream", windows=[(-2.0, 3.9, 1.2), (2.0, 3.9, 1.2)])
        a.hipped_roof(m, -4.5, 4.5, -2.9, 2.9, 6.4, 8.6, "slate")
        return
    _detached_house(m, 9.0, 2.9, 6.4, 8.6, "cream", "slate", "stone", "navy", "navy",
                    roof_style="hipped", porch=True, bay=True, balcony_z=3.6, number="18")


def res_bungalow_garden(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, 2.6, 3.4, "sage", windows=[(0.9, 1.0, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -2.6, 2.6, 3.4, 5.1, "slate_dark")
        return
    _detached_house(m, 6.0, 2.6, 3.4, 5.1, "sage", "slate_dark", "cream", "wood", "wood_dark",
                    roof_style="hipped", porch=True, bay=True, number="2")


def _semi_detached(m, wall_c, roof_c, trim, door_a, door_b, gable_twins=False):
    s = Shell(9.0, 6.4, wall_c)
    # Mirrored pair across u = 0
    for side in (-1, 1):
        du = side * 0.95
        wu = side * 2.85
        a.door(m, s.fw, du, 1.0, 2.22, door_a if side < 0 else door_b, trim=trim, glazed=True, depth=0.22)
        a.window(m, s.fw, wu, 0.92, 1.45, 1.4, trim=trim, shutters=door_a if side < 0 else door_b, depth=0.16)
        a.window(m, s.fw, du, 3.85, 1.15, 1.45, trim=trim, depth=0.16)
        a.window(m, s.fw, wu, 3.85, 1.25, 1.45, trim=trim, depth=0.16)
        if m.lod == 0:
            a.slab(m, s.front, du - 0.72, du + 0.72, 2.38, 2.58, 0.0, 0.45, roof_c, c=0.02)
    rear(m, s, ((3.9, 1.4),), ((-2.8, 1.2), (2.8, 1.2)), door_u=-1.0, trim=trim)
    a.door(m, s.bw, 1.0, 0.96, 2.15, door_b, trim=trim, glazed=False, depth=0.14, simple=True)
    side_windows(m, s, ((1.1, 1.3), (3.9, 1.4)), trim=trim)
    s.corners(m, 6.4, trim)
    s.plinth(m, front=True)
    s.band(m, 3.45, trim)
    s.emit(m)
    if gable_twins:
        for side in (-1, 1):
            cx = side * 2.25
            prof = a.ccw([(cx - 2.25, 6.4), (cx + 2.25, 6.4), (cx, 8.6)])
            a.extrude_y(m, prof, -YW - 0.12, YW + 0.12, wall_c, front=True, back=True)
            a.extrude_y(m, a.ccw([(cx - 2.32, 6.32), (cx, 8.66), (cx + 2.32, 6.32), (cx + 2.18, 6.2), (cx, 8.5), (cx - 2.18, 6.2)]),
                        -YW - 0.18, YW + 0.18, roof_c)
        a.chimney(m, 0.0, 0.0, 6.4, 9.2, pots=2)
    else:
        a.hipped_roof(m, -4.5, 4.5, -YW, YW, 6.4, 8.4, roof_c, ridge=trim)
        a.chimney(m, -2.5, 0.2, 6.4, 8.9, pots=2)
        a.chimney(m, 2.5, 0.2, 6.4, 8.9, pots=2)


def res_semi_detached_pair(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 6.4, "ochre", windows=[(-2.8, 3.9, 1.2), (2.8, 3.9, 1.2)])
        a.hipped_roof(m, -4.5, 4.5, -YW, YW, 6.4, 8.4, "brick_dark")
        return
    _semi_detached(m, "ochre", "brick_dark", "cream", "forest", "petrol", gable_twins=False)


def res_semi_detached_gable(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 6.4, "dusty_blue", windows=[(-2.8, 3.9, 1.2), (2.8, 3.9, 1.2)])
        a.pitched_roof(m, -4.5, 4.5, 3.1, 6.4, 8.5, "slate")
        a.gable_ends(m, 4.5, YW, 6.4, 8.5, "dusty_blue")
        return
    _semi_detached(m, "dusty_blue", "slate", "paper", "navy", "brick", gable_twins=True)


def _terrace(m, w, floors, wall_c, roof_c, trim, door_c, shutter_c, mansard=False, modern=False, bay=False, number="22"):
    eave = 3.2 * floors + 0.4
    s = Shell(w, eave, wall_c)
    cols = (-1.5, 1.5) if w >= 6.0 else (0.0,)
    du = -w * 0.28 if w >= 6.0 else -0.82 if w >= 3.0 else 0.0
    if w == 3.0:
        du = -0.72
        wu = 0.62
        a.door(m, s.fw, du, 0.96, 2.2, door_c, trim=trim, glazed=True, depth=0.22)
        a.window(m, s.fw, wu, 0.95, 0.92, 1.4, trim=trim, depth=0.16)
    else:
        a.door(m, s.fw, du, 1.0, 2.25, door_c, trim=trim, glazed=True, depth=0.24)
        wu = w * 0.22
        if bay:
            a.bay_window(m, s.fw.f, wu, 0.88, 1.85, 1.55, trim, trim=trim, depth=0.45)
        else:
            a.window(m, s.fw, wu, 0.92, 1.4, 1.45, trim=trim, shutters=shutter_c, depth=0.16)
    for fl in range(1, floors):
        z0 = 0.75 + fl * 3.1
        if w == 3.0:
            a.window(m, s.fw, 0.0, z0, 1.25, 1.55, trim=trim, shutters=shutter_c if not modern else None, depth=0.16)
        else:
            for cu in cols:
                a.window(m, s.fw, cu, z0, 1.25, 1.55, trim=trim, shutters=shutter_c if not modern else None, depth=0.16)
            if fl == 1 and not modern:
                a.balcony(m, s.fw.f, 0.0, z0 - 0.1, 2.4, depth=0.55, colour=trim)
    a.slab(m, s.front, du + 0.56, du + 0.92, 1.72, 2.02, 0.0, 0.06, "cream", c=0)
    a.letters(m, s.front, number, 0.17, 0.03, du + 0.74, 1.87, "ink", 0.06, 0.08)
    rear(m, s, [(0.8 + fl * 3.1, 1.4) for fl in range(1, floors)], [(0.0, 1.1)] if w == 3 else [(-1.5, 1.1), (1.5, 1.1)],
         door_u=0.0 if w == 3 else 1.2, trim=trim)
    s.corners(m, eave, trim)
    s.plinth(m, front=True)
    for fl in range(1, floors):
        s.band(m, fl * 3.15, trim, sides=False)
    s.emit(m)
    if modern:
        a.box(m, -w / 2, w / 2, -YW - 0.08, YW + 0.08, eave, eave + 0.55, wall_c, hide="b")
        a.box(m, -w / 2 - 0.04, w / 2 + 0.04, -YW - 0.12, YW + 0.12, eave + 0.55, eave + 0.68, trim, hide="")
        a.box(m, -w * 0.2, w * 0.2, -0.5, 0.8, eave + 0.55, eave + 1.15, "slate", hide="b")
    elif mansard:
        a.mansard_roof(m, -w / 2, w / 2, -YW, YW, eave, eave + 1.85, roof_c)
        if m.lod < 2:
            a.dormer(m, 0.0, -YW + 0.35, -0.4, eave + 0.2, 1.25, 1.1, wall_c, roof_c, trim=trim)
    else:
        _eaves_gable(m, w / 2, YW, eave, eave + 1.9, wall_c, roof_c, dormer_x=0.0 if w >= 6 else None)
    a.chimney(m, -w * 0.3, 0.3, eave, eave + 2.3, pots=1 if w == 3 else 2)


def res_terrace_narrow_a(m):
    if m.lod == 2:
        k.shell_lod2(m, 1.5, YW, 6.8, "brick", windows=[(0.0, 3.8, 1.2)])
        a.pitched_roof(m, -1.5, 1.5, 3.1, 6.8, 8.7, "slate")
        a.gable_ends(m, 1.5, YW, 6.8, 8.7, "brick")
        return
    _terrace(m, 3.0, 2, "brick", "slate", "cream", "navy", "forest", number="6")


def res_terrace_narrow_b(m):
    if m.lod == 2:
        k.shell_lod2(m, 1.5, YW, 10.0, "salmon", windows=[(0.0, 3.8, 1.2), (0.0, 6.9, 1.2)])
        a.mansard_roof(m, -1.5, 1.5, -YW, YW, 10.0, 11.8, "slate_dark")
        return
    _terrace(m, 3.0, 3, "salmon", "slate_dark", "paper", "plum", None, mansard=True, number="8")


def res_terrace_mid(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 10.0, "butter", windows=[(-1.5, 3.8, 1.2), (1.5, 3.8, 1.2), (-1.5, 6.9, 1.2), (1.5, 6.9, 1.2)])
        a.pitched_roof(m, -3.0, 3.0, 3.1, 10.0, 11.9, "terracotta")
        a.gable_ends(m, 3.0, YW, 10.0, 11.9, "butter")
        return
    _terrace(m, 6.0, 3, "butter", "terracotta", "cream", "brick_dark", "forest", bay=True, number="14")


def res_terrace_modern(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 10.6, "paper", windows=[(-1.5, 3.8, 1.3), (1.5, 3.8, 1.3), (-1.5, 7.0, 1.3), (1.5, 7.0, 1.3)])
        return
    _terrace(m, 6.0, 3, "paper", "slate", "slate_dark", "petrol", None, modern=True, number="16")


def _apartment(m, w, floors, wall_c, roof_c, trim, door_c, modern=False, courtyard=False):
    eave = 3.2 * floors + 0.5
    s = Shell(w, eave, wall_c)
    cols = [-3.0, -1.0, 1.0, 3.0] if w >= 9.0 else [-1.6, 1.6]
    a.portico(m, s.front, 0.0, 1.95, 2.55, depth=0.75, colour=trim, door_colour=door_c, pediment=not modern)
    a.door(m, s.fw, 0.0, 1.3, 2.4, door_c, trim=trim, glazed=True, depth=0.26)
    for cu in cols:
        if abs(cu) > 1.2:
            a.window(m, s.fw, cu, 0.9, 1.25, 1.5, trim=trim, depth=0.18)
    for fl in range(1, floors):
        z0 = 0.8 + fl * 3.1
        for cu in cols:
            a.window(m, s.fw, cu, z0, 1.2, 1.55, trim=trim, depth=0.18)
        if fl in (1, 3):
            a.balcony(m, s.fw.f, 0.0, z0 - 0.08, 2.6, depth=0.65, colour=trim, rail="slate_dark")
        if courtyard and fl == 1:
            for side in (-1, 1):
                a.balcony(m, s.fw.f, side * (w * 0.32), z0 - 0.08, 1.8, depth=0.55, colour=trim)
    rear(m, s, [(0.8 + fl * 3.1, 1.4) for fl in range(1, floors)], [(-2.6, 1.1), (0.0, 1.1), (2.6, 1.1)], door_u=0.0, trim=trim)
    side_windows(m, s, [(0.9 + fl * 3.1, 1.4) for fl in range(1, floors)], trim=trim)
    s.corners(m, eave, trim)
    s.plinth(m, front=True)
    s.band(m, 3.35, trim, sides=True)
    s.emit(m)
    if modern:
        a.box(m, -w / 2, w / 2, -YW - 0.06, YW + 0.06, eave, eave + 0.65, wall_c, hide="b")
        a.box(m, -w / 2 - 0.05, w / 2 + 0.05, -YW - 0.10, YW + 0.10, eave + 0.65, eave + 0.78, trim, hide="")
        a.box(m, -1.6, 1.6, -0.9, 0.9, eave + 0.65, eave + 1.45, "slate", hide="b")
    else:
        a.mansard_roof(m, -w / 2, w / 2, -YW, YW, eave, eave + 2.0, roof_c)
        if m.lod < 2:
            for dx in (-w * 0.28, w * 0.28):
                a.dormer(m, dx, -YW + 0.35, -0.4, eave + 0.25, 1.25, 1.05, wall_c, roof_c, trim=trim)
        a.chimney(m, -w * 0.34, 0.3, eave, eave + 2.5, pots=2)
        a.chimney(m, w * 0.34, 0.3, eave, eave + 2.5, pots=2)


def res_apt_small_walkup(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 10.1, "terracotta", windows=[(-1.6, 3.9, 1.2), (1.6, 3.9, 1.2), (-1.6, 7.0, 1.2), (1.6, 7.0, 1.2)])
        a.mansard_roof(m, -3.0, 3.0, -YW, YW, 10.1, 12.1, "slate_dark")
        return
    _apartment(m, 6.0, 3, "terracotta", "slate_dark", "stone", "wood_dark", modern=False)


def res_apt_small_courtyard(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 10.1, "sage", windows=[(-1.6, 3.9, 1.2), (1.6, 3.9, 1.2)])
        a.mansard_roof(m, -3.0, 3.0, -YW, YW, 10.1, 12.1, "brick_dark")
        return
    _apartment(m, 6.0, 3, "sage", "brick_dark", "cream", "forest", modern=False, courtyard=True)


def res_apt_block_mid(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 13.3, "brick", windows=[(-3.0, 4.0, 1.2), (0.0, 4.0, 1.2), (3.0, 4.0, 1.2), (-3.0, 10.0, 1.2), (3.0, 10.0, 1.2)])
        a.mansard_roof(m, -4.5, 4.5, -YW, YW, 13.3, 15.3, "slate")
        return
    _apartment(m, 9.0, 4, "brick", "slate", "stone", "navy", modern=False, courtyard=True)


def res_apt_block_modern(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 13.3, "stone", windows=[(-3.0, 4.0, 1.2), (0.0, 4.0, 1.2), (3.0, 4.0, 1.2), (-3.0, 10.0, 1.2), (3.0, 10.0, 1.2)])
        return
    _apartment(m, 9.0, 4, "stone", "slate_dark", "charcoal", "petrol", modern=True, courtyard=True)


def _res_corner(m, wall_c, roof_c, trim, door_c, modern=False):
    eave = 9.8
    s = Shell(6.0, eave, wall_c)
    a.door(m, s.fw, -1.5, 1.04, 2.3, door_c, trim=trim, glazed=True, depth=0.22)
    a.window(m, s.fw, 1.3, 0.92, 1.35, 1.45, trim=trim, depth=0.16)
    # Second street face on right (+X)
    a.window(m, s.rw, -1.2, 0.92, 1.25, 1.45, trim=trim, depth=0.16)
    a.window(m, s.rw, 1.3, 0.92, 1.25, 1.45, trim=trim, depth=0.16)
    for fl in (1, 2):
        z0 = 0.8 + fl * 3.0
        for cu in (-1.5, 1.3):
            a.window(m, s.fw, cu, z0, 1.2, 1.5, trim=trim, depth=0.16)
            a.window(m, s.rw, cu, z0, 1.15, 1.5, trim=trim, depth=0.16)
        if fl == 1:
            a.balcony(m, s.rw.f, 0.0, z0 - 0.08, 2.6, depth=0.55, colour=trim)
    rear(m, s, ((3.8, 1.4), (6.8, 1.4)), ((-1.5, 1.1), (1.5, 1.1)), door_u=0.0, trim=trim)
    side_windows(m, s, ((3.8, 1.4), (6.8, 1.4)), trim=trim, walls=(s.lw,))
    s.corners(m, eave, trim)
    s.plinth(m, front=True)
    s.band(m, 3.35, trim, sides=True)
    s.emit(m)
    if modern:
        a.box(m, -3.0, 3.0, -YW - 0.06, YW + 0.06, eave, eave + 0.55, wall_c, hide="b")
        a.box(m, -3.06, 3.06, -YW - 0.1, YW + 0.1, eave + 0.55, eave + 0.68, trim, hide="")
        a.box(m, 1.2, 3.05, -YW - 0.06, -0.8, eave + 0.55, eave + 1.55, trim, hide="b")
    else:
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, eave, eave + 2.0, roof_c, ridge=trim)
        # Corner turret at (+X, -Y)
        a.lathe(m, (2.7, -2.55, eave - 0.2), [(0.82, 0), (0.82, 0.6)], wall_c, segments=8)
        a.lathe(m, (2.7, -2.55, eave + 0.4), [(0.92, 0), (0.55, 0.9), (0.04, 2.0)], roof_c, segments=8)
        a.chimney(m, -1.6, 0.3, eave, eave + 2.4, pots=2)


def res_corner_heritage(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.8, "plum", windows=[(-1.5, 3.8, 1.2), (1.3, 3.8, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, 9.8, 11.8, "slate_dark")
        return
    _res_corner(m, "plum", "slate_dark", "cream", "wood_dark", modern=False)


def res_corner_modern(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 10.4, "paper", windows=[(-1.5, 3.8, 1.2), (1.3, 3.8, 1.2)])
        return
    _res_corner(m, "paper", "slate", "charcoal", "petrol", modern=True)


def res_old_timber_house(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.8, "flour", windows=[(-1.5, 3.8, 1.1), (1.5, 3.8, 1.1)])
        a.pitched_roof(m, -3.0, 3.0, 3.1, 6.8, 9.2, "brick_dark")
        a.gable_ends(m, 3.0, YW, 6.8, 9.2, "flour")
        return
    s = Shell(6.0, 6.8, "flour")
    a.door(m, s.fw, -1.6, 1.0, 2.2, "wood_dark", trim="wood", glazed=False, depth=0.22)
    a.window(m, s.fw, 1.1, 0.95, 1.5, 1.35, trim="wood_dark", shutters="forest", depth=0.16)
    for cu in (-1.5, 1.5):
        a.window(m, s.fw, cu, 3.85, 1.2, 1.45, trim="wood_dark", shutters="forest", depth=0.16)
    a.timber_framing(m, s.front, -2.85, 2.85, 3.4, 6.7, colour="wood_dark", bays=3)
    a.timber_framing(m, s.back, -2.85, 2.85, 3.4, 6.7, colour="wood_dark", bays=3)
    rear(m, s, ((3.85, 1.4),), ((-1.5, 1.1), (1.5, 1.1)), door_u=0.0, trim="wood_dark")
    side_windows(m, s, ((3.85, 1.4),), trim="wood_dark")
    s.corners(m, 6.8, "wood_dark")
    s.plinth(m, "stone", front=True)
    s.emit(m)
    _eaves_gable(m, 3.0, YW, 6.8, 9.2, "flour", "brick_dark", ridge_c="brick_dark", dormer_x=0.0)
    a.chimney(m, 1.8, 0.2, 6.8, 9.5, pots=2)


RESIDENTIAL_BUILDINGS = {
    "Res_CottageDetached": (res_cottage_detached, 6.0, [((6.0, 5.2, 5.6), (0, 0, 2.8))]),
    "Res_VillaDetached": (res_villa_detached, 9.0, [((9.0, 5.8, 8.6), (0, 0, 4.3))]),
    "Res_BungalowGarden": (res_bungalow_garden, 6.0, [((6.0, 5.2, 5.1), (0, 0, 2.55))]),
    "Res_SemiDetachedPair": (res_semi_detached_pair, 9.0, [((9.0, 6.0, 8.4), (0, 0, 4.2))]),
    "Res_SemiDetachedGable": (res_semi_detached_gable, 9.0, [((9.0, 6.0, 8.6), (0, 0, 4.3))]),
    "Res_TerraceNarrowA": (res_terrace_narrow_a, 3.0, [((3.0, 6.0, 8.7), (0, 0, 4.35))]),
    "Res_TerraceNarrowB": (res_terrace_narrow_b, 3.0, [((3.0, 6.0, 11.8), (0, 0, 5.9))]),
    "Res_TerraceMid": (res_terrace_mid, 6.0, [((6.0, 6.0, 11.9), (0, 0, 5.95))]),
    "Res_TerraceModern": (res_terrace_modern, 6.0, [((6.0, 6.0, 11.2), (0, 0, 5.6))]),
    "Res_AptSmallWalkup": (res_apt_small_walkup, 6.0, [((6.0, 6.0, 12.1), (0, 0, 6.05))]),
    "Res_AptSmallCourtyard": (res_apt_small_courtyard, 6.0, [((6.0, 6.0, 12.1), (0, 0, 6.05))]),
    "Res_AptBlockMid": (res_apt_block_mid, 9.0, [((9.0, 6.0, 15.3), (0, 0, 7.65))]),
    "Res_AptBlockModern": (res_apt_block_modern, 9.0, [((9.0, 6.0, 14.1), (0, 0, 7.05))]),
    "Res_CornerHeritage": (res_corner_heritage, 6.0, [((6.0, 6.0, 11.8), (0, 0, 5.9))]),
    "Res_CornerModern": (res_corner_modern, 6.0, [((6.0, 6.0, 11.2), (0, 0, 5.6))]),
    "Res_OldTimberHouse": (res_old_timber_house, 6.0, [((6.0, 6.0, 9.2), (0, 0, 4.6))]),
}
