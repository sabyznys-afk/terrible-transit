"""5 Architectural Landmarks: Clock Tower, Bandstand Pavilion, Market Hall, Grand Hotel Corner, Fountain Square."""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arch as a  # noqa: E402
import kit as k  # noqa: E402
from make import INSET, YW, Shell  # noqa: E402


def land_clock_tower(m):
    """14.8 m central town clock tower on a 4 m stone plinth."""
    if m.lod == 2:
        a.box(m, -2.0, 2.0, -2.0, 2.0, 0.0, 11.2, "stone", hide="b")
        a.hipped_roof(m, -2.0, 2.0, -2.0, 2.0, 11.2, 14.8, "petrol")
        return
    a.box(m, -2.0, 2.0, -2.0, 2.0, 0.0, 2.6, "stone_dark", hide="b")
    a.box(m, -1.75, 1.75, -1.75, 1.75, 2.6, 11.2, "stone", hide="b")
    for z in (2.6, 7.6, 11.0):
        a.box(m, -1.9, 1.9, -1.9, 1.9, z, z + 0.24, "cream")
    for idx, (orig, u, n) in enumerate((((0, -1.75, 0), (1, 0, 0), (0, -1, 0)),
                                        ((0, 1.75, 0), (-1, 0, 0), (0, 1, 0)),
                                        ((1.75, 0, 0), (0, 1, 0), (1, 0, 0)),
                                        ((-1.75, 0, 0), (0, -1, 0), (-1, 0, 0)))):
        f = a.Face(orig, u, n)
        a.clock_face(m, f, 0.0, 9.4, radius=0.82, rim="navy", face="paper")
        if m.lod == 0:
            a.quad(m, f, -0.45, 0.45, 4.4, 6.2, 0.02, "window_dark")
    a.door(m, a.Wall(a.Face((0, -2.0, 0), (1, 0, 0), (0, -1, 0)), -2.0, 2.0, 0.0, 2.6, "stone_dark"),
           0.0, 1.0, 2.15, "navy", trim="cream", glazed=False, depth=0.16, simple=True)
    a.hipped_roof(m, -1.85, 1.85, -1.85, 1.85, 11.2, 14.4, "petrol", over=0.18)
    if m.lod == 0:
        a.lathe(m, (0, 0, 14.35), [(0.08, 0), (0.14, 0.25), (0.02, 0.8)], "mustard", segments=6, surface="metal")


def land_bandstand_pavilion(m):
    """Octagonal town-square gazebo pavilion with columns, balustrade and dome roof."""
    r = 2.6
    if m.lod == 2:
        a.lathe(m, (0, 0, 0), [(r, 0), (r, 0.45)], "stone_dark", segments=8)
        a.lathe(m, (0, 0, 3.2), [(r + 0.2, 0), (0.1, 1.8)], "forest", segments=8)
        return
    a.lathe(m, (0, 0, 0), [(r + 0.25, 0), (r + 0.25, 0.22), (r, 0.45)], "stone", segments=8)
    a.lathe(m, (0, 0, 0.45), [(r - 0.1, 0), (r - 0.1, 0.75)], "cream", segments=8)
    for i in range(8):
        ang = math.tau * i / 8
        px, py = (r - 0.22) * math.cos(ang), (r - 0.22) * math.sin(ang)
        a.lathe(m, (px, py, 0.45), [(0.1, 0), (0.08, 2.7)], "wood_dark", segments=6)
    a.lathe(m, (0, 0, 3.15), [(r + 0.28, 0), (r + 0.28, 0.16), (r * 0.55, 1.15), (0.05, 1.95)], "forest", segments=8)
    if m.lod == 0:
        a.lathe(m, (0, 0, 5.08), [(0.08, 0), (0.12, 0.18), (0.02, 0.45)], "mustard", segments=6, surface="metal")


def land_market_hall(m):
    """12x9 m covered market hall with arched bays, barrel vault roof and produce awnings."""
    w, depth, eave = 12.0, 4.4, 5.4
    if m.lod == 2:
        k.shell_lod2(m, 6.0, depth, eave, "brick")
        a.barrel_roof(m, -6.0, 6.0, -depth, depth, eave, 2.2, "slate")
        return
    hx = w / 2 - INSET
    front, back, right, left = a.faces_of(hx, depth)
    fw = a.Wall(front, -hx, hx, 0.0, eave, "brick")
    bw = a.Wall(back, -hx, hx, 0.0, eave, "brick")
    rw = a.Wall(right, -depth, depth, 0.0, eave, "brick")
    lw = a.Wall(left, -depth, depth, 0.0, eave, "brick")
    a.door(m, fw, 0.0, 2.1, 3.1, "wood_dark", trim="stone", arch=0.9, depth=0.28)
    for cu in (-3.6, 3.6):
        a.display(m, fw, cu - 1.3, cu + 1.3, 0.72, 2.6, depth=0.5, back="butter", lining="wood", floor="wood", transom=2.2)
        a.stall_riser(m, front, cu - 1.35, cu + 1.35, 0.66, "forest", "sage", panels=1)
        a.shop_goods_3d(m, front, "grocery", cu - 1.3, cu + 1.3)
        a.awning(m, front, cu - 1.4, cu + 1.4, 2.85, 0.42, 0.95, ("forest", "cream"), n=5)
    a.fascia(m, front, -2.5, 2.5, 4.15, 4.85, "cream", "MARKET HALL", "brick_dark", "stone", d=0.12, stroke=0.06, fit=4.4)
    for wall in (rw, lw):
        for cu in (-2.0, 2.0):
            a.window(m, wall, cu, 1.4, 1.3, 2.2, trim="stone", arch=0.55, casing=False, glint=False, depth=0.14)
    a.door(m, bw, 0.0, 2.0, 3.0, "wood_dark", trim="stone", arch=0.8, depth=0.2, simple=True)
    for wall in (fw, bw, rw, lw):
        wall.emit(m)
    a.barrel_roof(m, -w / 2, w / 2, -depth, depth, eave, 2.3, "slate", trim="stone")


def land_grand_hotel_corner(m):
    """9x6 m 4-storey corner landmark hotel with canopy entrance, balconies and dome turret."""
    eave = 12.6
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, eave, "cream", shop="navy", windows=[(-3.0, 4.2, 1.2), (0.0, 4.2, 1.2), (3.0, 4.2, 1.2)])
        a.mansard_roof(m, -4.5, 4.5, -YW, YW, eave, eave + 2.0, "slate_dark")
        return
    s = Shell(9.0, eave, "cream")
    a.portico(m, s.front, 0.0, 2.8, 2.7, depth=1.15, colour="stone", door_colour="navy", pediment=True)
    a.door(m, s.fw, 0.0, 1.5, 2.55, "navy", trim="stone", glazed=True, depth=0.28)
    a.fascia(m, s.front, -2.2, 2.2, 3.45, 4.05, "navy", "GRAND HOTEL", "butter", "stone", d=0.12, stroke=0.055, fit=3.8)
    for cu in (-3.1, 3.1):
        a.window(m, s.fw, cu, 0.9, 1.4, 1.8, trim="stone", depth=0.18)
    for fl in (1, 2, 3):
        z0 = 1.2 + fl * 3.0
        for cu in (-3.1, -1.1, 1.1, 3.1):
            a.window(m, s.fw, cu, z0, 1.2, 1.55, trim="stone", depth=0.16)
        if fl == 2:
            a.balcony(m, s.front, 0.0, z0 - 0.1, 3.6, depth=0.68, colour="stone")
    for fl in (1, 2, 3):
        for cu in (-1.3, 1.3):
            a.window(m, s.rw, cu, 1.2 + fl * 3.0, 1.15, 1.5, trim="stone", depth=0.16)
    a.door(m, s.bw, 0.0, 1.1, 2.25, "navy", trim="stone", glazed=False, depth=0.14, simple=True)
    for fl in (1, 2, 3):
        for cu in (-2.5, 2.5):
            a.window(m, s.bw, cu, 1.2 + fl * 3.0, 1.2, 1.5, trim="stone", casing=False, glint=False, depth=0.12)
    s.corners(m, eave, "stone")
    s.plinth(m, front=True)
    s.band(m, 3.35, "stone", sides=True)
    s.emit(m)
    a.mansard_roof(m, -4.5, 4.5, -YW, YW, eave, eave + 2.0, "slate_dark")
    if m.lod < 2:
        a.lathe(m, (4.1, -YW + 0.4, eave - 0.1), [(0.9, 0), (0.9, 0.6)], "cream", segments=8)
        a.lathe(m, (4.1, -YW + 0.4, eave + 0.5), [(1.0, 0), (0.7, 0.9), (0.05, 2.1)], "petrol", segments=8)


def land_fountain_square(m):
    """5 m stone plaza fountain centerpiece with two water basins and spout."""
    if m.lod == 2:
        a.lathe(m, (0, 0, 0), [(2.4, 0), (2.4, 0.5), (0.6, 1.6)], "stone", segments=8)
        return
    a.lathe(m, (0, 0, 0), [(2.6, 0), (2.6, 0.14), (2.35, 0.52), (2.05, 0.52), (2.05, 0.25)], "stone", segments=12)
    a.lathe(m, (0, 0, 0.36), [(2.0, 0), (2.0, 0.04)], "window", segments=12)
    a.lathe(m, (0, 0, 0.25), [(0.55, 0), (0.35, 0.85), (1.1, 1.0), (1.1, 1.2), (0.95, 1.2), (0.28, 1.15), (0.22, 1.95)],
            "cream", segments=10)
    a.lathe(m, (0, 0, 2.2), [(0.3, 0), (0.05, 0.45)], "window", segments=8)


LANDMARK_BUILDINGS = {
    "Land_ClockTower": (land_clock_tower, 4.0, [((4.0, 4.0, 14.8), (0, 0, 7.4))]),
    "Land_BandstandPavilion": (land_bandstand_pavilion, 5.5, [((5.5, 5.5, 5.2), (0, 0, 2.6))]),
    "Land_MarketHall": (land_market_hall, 12.0, [((12.0, 8.8, 7.7), (0, 0, 3.85))]),
    "Land_GrandHotelCorner": (land_grand_hotel_corner, 9.0, [((9.0, 6.0, 14.6), (0, 0, 7.3))]),
    "Land_FountainSquare": (land_fountain_square, 5.2, [((5.2, 5.2, 2.65), (0, 0, 1.325))]),
}
