"""The town kit on the 3 m grid: six buildings in the language of BM_ShopHouse, each with its own roofline and palette.

Run (headless):
    blender --background --factory-startup --python-exit-code 1 --python make.py -- [Town_Cafe ...] [--no-renders]

Blender space: metres, Z up, front (street) faces -Y, pivot on the ground at the centre of the wall footprint.
Front and back walls stand at y = -2.9 / +2.9 (footprint depth 6 m); side walls at |x| = width/2 - 0.1, corner strips
close the face to the party line at |x| = width/2, so neighbours butt together.  Town_Corner has a second street face
on +X (Unity -X).  Outputs: Game/Assets/Art/WN/Town/<Name>/ and Reports/asset_pipeline/town/<Name>/.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import kit as k  # noqa: E402
import arch as a  # noqa: E402
from mathutils import Vector  # noqa: E402

YW = 2.9                                            # front and back wall planes
INSET = 0.1                                         # side walls sit this far inside the party line
FL = 3.4                                            # ground floor height


# ---------------------------------------------------------------- shared structure
class Shell:
    """The four walls of a plain bay: front, back, left, right, with openings registered before emit()."""

    def __init__(self, width, eave, wall, ground=None, side_eave=None):
        self.half, self.x, self.eave = width / 2, width / 2 - INSET, eave
        self.front, self.back, self.right, self.left = a.faces_of(self.x, YW)
        self.fw = a.Wall(self.front, -self.x, self.x, 0.0, eave, wall)
        self.bw = a.Wall(self.back, -self.x, self.x, 0.0, eave, wall)
        self.rw = a.Wall(self.right, -YW, YW, 0.0, side_eave or eave, wall)
        self.lw = a.Wall(self.left, -YW, YW, 0.0, side_eave or eave, wall)

    def emit(self, m, sides=True):
        for w in (self.fw, self.bw) + ((self.rw, self.lw) if sides else ()):
            w.emit(m)

    def corners(self, m, z1, colour="stone", z0=0.0):
        """Corner strips to the party line, on the street and yard faces."""
        for sx in (-1, 1):
            for sy in (-1, 1):
                x0, x1 = sorted((sx * (self.half - 0.26), sx * self.half))
                y0, y1 = sorted((sy * (YW - 0.12), sy * (YW + 0.07)))
                a.box(m, x0 + 0.001, x1 - 0.001, y0, y1, z0, z1, colour, hide="b")

    def plinth(self, m, colour="stone_dark", h=0.42, front=False):
        faces = [(self.right, YW), (self.left, YW), (self.back, self.x)] + ([(self.front, self.x)] if front else [])
        for f, half in faces:
            a.moulding(m, f, -half, half, [(0, 0.0), (0.06, 0.0), (0.06, h - 0.06), (0, h)], colour, caps=False)

    def band(self, m, z, colour="stone", d=0.1, h=0.18, sides=True):
        """A string course or cornice round the building."""
        prof = [(0, z), (d * 0.5, z), (d, z + h * 0.35), (d, z + h), (0, z + h + 0.02)]
        ext = self.half - self.x
        a.moulding(m, self.front, -self.half, self.half, prof, colour)
        a.moulding(m, self.back, -self.half, self.half, prof, colour)
        if sides and m.lod == 0:
            a.moulding(m, self.right, -YW, YW, [(min(dd, ext), zz) for dd, zz in prof], colour, caps=False)
            a.moulding(m, self.left, -YW, YW, [(min(dd, ext), zz) for dd, zz in prof], colour, caps=False)


def rear(m, shell, rows, cols, door_u=None, trim="cream", door_colour="wood_dark", ground_window=None):
    """The yard face: plain recessed windows, a back door and a downpipe."""
    for z0, h in rows:
        for u, w in cols:
            a.window(m, shell.bw, u, z0, w, h, trim=trim, casing=False, glint=False, style="cross", depth=0.12)
    if ground_window:
        u, w = ground_window
        a.window(m, shell.bw, u, 1.05, w, 1.25, trim=trim, casing=False, glint=False, style="tee", depth=0.12)
    if door_u is not None:
        a.door(m, shell.bw, door_u, 1.0, 2.2, door_colour, trim=trim, glazed=False, depth=0.14, simple=True)


def side_windows(m, shell, rows, trim="cream", u=0.0, w=1.0, walls=None):
    for wall in walls or (shell.rw, shell.lw):
        for z0, h in rows:
            a.window(m, wall, u, z0, w, h, trim=trim, casing=False, glint=False, style="cross", depth=0.11)


def gable_walls(m, shell, ridge_z, half_y, colour, sides=(-1, 1)):
    """The triangles under a roof whose ridge runs along X."""
    eave = shell.eave
    top = eave + (ridge_z - eave) * (1 - YW / half_y)
    for side in sides:
        f = shell.right if side > 0 else shell.left
        a.poly(m, f, [(-YW, eave), (YW, eave), (YW, top), (0, ridge_z + 0.01), (-YW, top)], 0.0, colour)


def round_window(m, f, z, r, u=0.0, d=0.0, trim="cream"):
    ring = [(u + r * math.cos(math.tau * i / 10), z + r * math.sin(math.tau * i / 10)) for i in range(10)]
    if m.lod:
        a.poly(m, f, ring, d + 0.03, trim)
        a.poly(m, f, a.offset(ring, r * 0.3), d + 0.05, "window")
        return
    inner = a.offset(ring, r * 0.3)
    a.band(m, f, ring, inner, d + 0.09, d + 0.09, trim)
    a.band(m, f, ring, ring, d, d + 0.09, trim)
    a.band(m, f, inner, inner, d + 0.09, d + 0.02, trim)
    a.poly(m, f, inner, d + 0.025, "window")
    a.paint(m, f, (u - r * 0.66, z), (u + r * 0.66, z), 0.05, d + 0.035, trim)
    a.paint(m, f, (u, z - r * 0.66), (u, z + r * 0.66), 0.05, d + 0.036, trim)


def jar(m, at, r, h, colour, lid="mustard"):
    a.lathe(m, at, [(r, 0), (r, h * 0.72), (r * 0.66, h * 0.84)], colour, segments=6, top=False)
    a.lathe(m, at, [(r * 0.72, h * 0.84), (r * 0.72, h)], lid, segments=6)


# ---------------------------------------------------------------- 1. grocery: a butter house with a bell gable
def grocery(m):
    W, eave, ridge = 6.0, 6.7, 9.0
    s = Shell(W, eave, "butter")
    front = s.front
    if m.lod == 2:
        k.shell_lod2(m, W / 2, YW, eave, "butter", shop="forest", windows=((-1.3, 4.3, 1.3), (1.3, 4.3, 1.3)))
        a.extrude_y(m, [(-3.0, eave), (3.0, eave), (0, ridge + 0.15)], -3.0, 3.0, "terracotta", back=True, skip=(0,))
        return
    # upper floor: two shuttered windows with flower boxes
    for u in (-1.32, 1.32):
        a.window(m, s.fw, u, 4.3, 1.12, 1.62, head="stone", shutters="forest")
        a.window_box(m, front, u, 4.19, 1.32, blooms=("paper", "rose"))
    # ground floor: a wide lit window and the door
    a.display(m, s.fw, -2.45, 0.55, 0.72, 2.42, depth=0.5, back="wood_dark", lining="wood", floor="wood",
              bars=(-0.95,), transom=2.05)
    a.door(m, s.fw, 1.72, 1.1, 2.55, "forest", panel="leaf_dark", trim="cream", depth=0.26)
    if m.lod == 0:
        start = len(m.parts)
        a.shelf(m, front, -2.45, 0.55, 1.42, -0.47, -0.2)
        for i, (u, c) in enumerate(((-2.05, "berry"), (-1.55, "forest"), (-0.45, "mustard"), (0.08, "terracotta"))):
            jar(m, front.p(u, 1.42, -0.33), 0.12, 0.34 + 0.05 * (i % 2), c)
        for u, c in ((-1.95, "terracotta"), (-1.4, "leaf"), (-0.2, "mustard")):
            a.box(m, u - 0.23, u + 0.23, front.p(0, 0, -0.14).y, front.p(0, 0, -0.42).y, 0.72, 0.9, "wood", hide="bk")
            for du, dz in ((-0.11, 0.0), (0.11, 0.0), (0.0, 0.09)):
                a.ico(m, front.p(u + du, 0.95 + dz, -0.27), (0.11, 0.11, 0.1), c)
        a.lit(m, start, dim=a.SPOTLIT)
    a.stall_riser(m, front, -2.55, 0.65, 0.66, "forest", "leaf_dark")
    for u in (-2.74, 0.9, 2.56):
        a.pilaster(m, front, u, 2.72, "forest", "stone", w=0.24)
    a.fascia(m, front, -2.86, 2.86, 2.72, 3.3, "cream", "GROCER", "forest", "forest", d=0.14)
    a.awning(m, front, -2.66, 0.82, 2.74, 0.42, 0.92, ("forest", "flour"), n=7)
    a.lantern(m, front, 2.56, 2.05, d=0.13)
    # the bell gable: a shaped wall standing in front of the roof
    bell = [(-2.9, eave), (2.9, eave), (2.9, 6.95), (2.2, 7.1), (1.62, 7.62), (1.38, 8.55), (0.95, 9.2),
            (0.0, 9.52), (-0.95, 9.2), (-1.38, 8.55), (-1.62, 7.62), (-2.2, 7.1), (-2.9, 6.95)]
    if m.lod:
        a.extrude_y(m, bell, -YW, -YW + 0.24, "butter", back=True, skip=(0,))
    else:
        a.extrude_y(m, bell, -YW, -YW + 0.24, "butter", front=True, back=True, skip=(0,))
        # stone coping following the curve
        line = bell[2:]
        outer = a.offset(bell, -0.11)[2:]
        for i in range(len(line) - 1):
            (x0, z0), (x1, z1), (X0, Z0), (X1, Z1) = line[i], line[i + 1], outer[i], outer[i + 1]
            a.extrude_y(m, a.ccw([(x0, z0), (X0, Z0), (X1, Z1), (x1, z1)]), -YW - 0.09, -YW + 0.3, "stone", back=False,
                        skip=())
    a.octa(m, (0, -YW + 0.1, 9.78), (0.13, 0.13, 0.2), "stone")
    round_window(m, front, 7.95, 0.5)
    # roof behind the gable, ridge front to back
    a.pitched_roof(m, -YW + 0.22, 3.05, 3.0, eave, ridge, "terracotta", axis="y", courses=4, ridge="brick_dark")
    a.poly(m, s.back, [(-s.x, eave), (s.x, eave), (0, ridge - 0.02)], 0.0, "butter")
    round_window(m, s.back, 7.55, 0.36)
    a.chimney(m, -1.75, 1.4, 7.2, 8.95, pots=2)
    # corners, courses, yard and sides
    s.corners(m, eave, "stone")
    s.plinth(m)
    s.band(m, 3.52, h=0.14, d=0.08)
    rear(m, s, ((4.35, 1.5),), ((-1.3, 1.1), (1.3, 1.1)), door_u=-1.6, door_colour="forest", ground_window=(1.2, 1.4))
    side_windows(m, s, ((4.35, 1.4),), u=0.6)
    a.drainpipe(m, 2.93, -YW - 0.12, 0.0, eave - 0.05)
    a.drainpipe(m, -2.55, YW + 0.1, 0.0, eave - 0.05, wall_dir=(0, -1, 0), simple=True)
    s.emit(m)


# ---------------------------------------------------------------- 2. café: dusty blue with a mansard and two dormers
def cafe(m):
    W, eave = 6.0, 6.6
    s = Shell(W, eave, "dusty_blue")
    front = s.front
    mansard = [(-3.06, eave + 0.12), (-2.5, 8.15), (-1.9, 8.4), (0.0, 8.95), (1.9, 8.4), (2.5, 8.15), (3.06, eave + 0.12)]
    if m.lod == 2:
        k.shell_lod2(m, W / 2, YW, eave, "dusty_blue", shop="petrol", windows=((-1.3, 4.3, 1.3), (1.3, 4.3, 1.3)))
        a.extrude_x(m, a.ccw([(-3.06, eave), (-2.5, 8.15), (0, 8.95), (2.5, 8.15), (3.06, eave)]), -3.0, 3.0, "slate_dark")
        return
    for u in (-1.35, 1.35):
        a.window(m, s.fw, u, 4.2, 1.16, 1.85, arch=0.42, trim="cream", style="sash")
        a.window_box(m, front, u, 4.09, 1.4, blooms=("icing_pink", "paper"), box_colour="petrol")
    a.window(m, s.fw, 0.0, 4.55, 0.62, 1.1, arch=0.31, style="plain", sill="stone")
    # a deep window for the cake display, and a glazed double-height door
    a.display(m, s.fw, -2.5, -0.05, 0.72, 2.45, depth=0.66, back="chocolate", lining="wood", floor="cream",
              bars=(), transom=2.1, frame="cream")
    a.door(m, s.fw, 0.66, 1.06, 2.55, "petrol", panel="navy", trim="cream", depth=0.26)
    a.display(m, s.fw, 1.5, 2.55, 0.72, 2.45, depth=0.4, back="chocolate", transom=2.1, lamp=False)
    if m.lod == 0:
        start = len(m.parts)
        a.shelf(m, front, 1.5, 2.55, 1.45, -0.38, -0.14)
        for u, z, c in ((1.8, 1.45, "petrol"), (2.2, 1.45, "rose"), (1.82, 0.72, "butter"), (2.24, 0.72, "petrol")):
            a.lathe(m, front.p(u, z, -0.24), [(0.07, 0), (0.12, 0.2)], c, segments=7)
            a.lathe(m, front.p(u, z + 0.2, -0.24), [(0.1, 0), (0.09, 0.02)], "chocolate", segments=7)
        for u in (-1.85, -0.7):                                            # hanging lamps
            a.tube(m, [front.p(u, 2.45, -0.35), front.p(u, 2.22, -0.35)], 0.016, "ink", segments=4)
            a.lathe(m, front.p(u, 2.08, -0.35), [(0.15, 0), (0.04, 0.16)], "petrol", segments=8)
        a.lit(m, start, keep=("wood", "ink"), dim=a.SPOTLIT)
    a.stall_riser(m, front, -2.6, 0.04, 0.66, "petrol", "navy")
    a.stall_riser(m, front, 1.4, 2.65, 0.66, "petrol", "navy")
    for u in (-2.76, 2.76):
        a.pilaster(m, front, u, 2.76, "petrol", "cream", w=0.24)
    a.fascia(m, front, -2.88, 2.88, 2.76, 3.34, "navy", "CAFE", "butter", "petrol", d=0.14, stroke=0.07)
    if m.lod == 0:
        for u in (-1.75, 1.75):                                            # a raised cup at each end of the sign
            a.extrude(m, front, [(u - 0.15, 2.93), (u + 0.15, 2.93), (u + 0.2, 3.13), (u - 0.2, 3.13)], 0.14, 0.2,
                      "flour", c=0.015)
            a.tube(m, [front.p(u + 0.17, 3.1, 0.17), front.p(u + 0.3, 3.07, 0.17), front.p(u + 0.16, 2.97, 0.17)], 0.022,
                   "flour", segments=4)
            a.paint(m, front, (u - 0.05, 3.18), (u + 0.02, 3.27), 0.035, 0.15, "flour")
    a.awning(m, front, -2.66, 2.66, 2.78, 0.4, 0.95, ("salmon", "flour"), n=9)
    # cornice and mansard roof
    s.band(m, eave - 0.18, "cream", d=0.14, h=0.3)
    s.band(m, 3.52, "cream", d=0.08, h=0.14)
    s.corners(m, eave - 0.1, "cream")
    s.plinth(m)
    if m.lod == 0:
        a.extrude_x(m, a.ccw(mansard), -3.0, 3.0, "slate_dark")
        for y, z in ((-2.5, 8.15), (2.5, 8.15)):                            # the break of the mansard
            a.extrude_x(m, a.ccw([(y - 0.08, z - 0.08), (y + 0.08, z - 0.02), (y + 0.08, z + 0.1), (y - 0.08, z + 0.06)]),
                        -3.0, 3.0, "slate")
        for x in (-2.93, 2.93):                                             # stone gable ends over the party walls
            line = [(-3.02, eave), (3.02, eave), (2.5, 8.28), (0.0, 9.05), (-2.5, 8.28)]
            a.extrude_x(m, line, x - 0.07, x + 0.07, "dusty_blue")
            for i in (1, 2, 3, 4):
                (y0, z0), (y1, z1) = line[i], line[(i + 1) % 5]
                a.extrude_x(m, a.ccw([(y0, z0), (y1, z1), (y1, z1 + 0.09), (y0, z0 + 0.09)]), x - 0.07, x + 0.07,
                            "cream")
    else:
        a.extrude_x(m, a.ccw(mansard), -3.0, 3.0, "slate_dark")
    for u in (-1.35, 1.35):
        a.dormer(m, u, -2.98, -2.0, eave + 0.3, 1.2, 1.05, "cream", "slate", trim="petrol", rise=0.34)
    a.chimney(m, -2.3, 0.5, 8.2, 9.6, pots=2, colour="brick_dark")
    a.chimney(m, 2.3, -0.2, 8.5, 9.7, pots=1, colour="brick_dark")
    for u in (-2.76, 2.76):
        a.lantern(m, front, u, 1.95, d=0.13)
    rear(m, s, ((4.3, 1.55),), ((-1.35, 1.1), (1.35, 1.1)), door_u=1.5, door_colour="petrol", ground_window=(-1.3, 1.4))
    side_windows(m, s, ((4.3, 1.4),), u=0.4)
    a.drainpipe(m, -2.6, YW + 0.1, 0.0, eave, wall_dir=(0, -1, 0), simple=True)
    s.emit(m)


# ---------------------------------------------------------------- 3. tall house: 3 m wide, terracotta, stepped gable
def house_tall(m):
    W, eave, ridge = 3.0, 9.3, 10.9
    s = Shell(W, eave, "terracotta")
    front, x = s.front, s.x
    if m.lod == 2:
        k.shell_lod2(m, W / 2, YW, eave, "terracotta", windows=((0, 3.9, 1.2), (0, 6.6, 1.2)))
        a.extrude_y(m, [(-1.5, eave), (1.5, eave), (0.4, ridge + 0.4), (-0.4, ridge + 0.4)], -3.0, -2.6, "terracotta",
                    back=True, skip=(0,))
        a.extrude_y(m, [(-1.5, eave), (1.5, eave), (0, ridge)], -2.6, 3.0, "slate_dark", back=True, skip=(0,), front=False)
        return
    a.door(m, s.fw, -0.6, 0.98, 2.55, "navy", panel="petrol", trim="cream", depth=0.24, hood="slate")
    a.window(m, s.fw, 0.66, 0.95, 0.82, 1.45, style="tee", head="stone", depth=0.18)
    for z0, h, arch in ((3.95, 1.75, None), (6.55, 1.65, None)):
        for u in (-0.6, 0.6):
            a.window(m, s.fw, u, z0, 0.74, h, style="sash", head="stone", depth=0.16)
    a.window_box(m, front, -0.6, 3.84, 0.96, blooms=("paper", "butter"))
    a.window_box(m, front, 0.6, 3.84, 0.96, blooms=("butter", "paper"))
    # house number on an enamel plate
    a.slab(m, front, 0.2, 0.74, 2.62, 3.05, 0.0, 0.05, "navy", c=0.02)
    a.letters(m, front, "7", 0.3, 0.055, 0.47, 2.835, "paper", 0.05, 0.07)
    a.lantern(m, front, 0.05, 2.05)
    # stepped gable
    steps = [(-1.5, eave), (1.5, eave), (1.5, 9.85), (1.05, 9.85), (1.05, 10.4), (0.62, 10.4), (0.62, 11.1),
             (-0.62, 11.1), (-0.62, 10.4), (-1.05, 10.4), (-1.05, 9.85), (-1.5, 9.85)]
    a.extrude_y(m, steps, -YW - 0.04, -YW + 0.24, "terracotta", back=True, skip=(0,))
    for x0, x1, z in ((-1.5, -1.0, 9.85), (1.0, 1.5, 9.85), (-1.1, -0.57, 10.4), (0.57, 1.1, 10.4), (-0.69, 0.69, 11.1)):
        a.box(m, x0, x1, -YW - 0.12, -YW + 0.32, z, z + 0.13, "stone")
    round_window(m, front, 9.95, 0.36, d=0.04)
    # hoist beam and hook, the narrow houses' signature
    a.box(m, -0.07, 0.07, -YW - 0.55, -YW, 10.62, 10.78, "wood_dark", hide="k")
    a.tube(m, [(0, -YW - 0.46, 10.62), (0, -YW - 0.46, 10.4), (0.07, -YW - 0.46, 10.33), (0.0, -YW - 0.46, 10.28)], 0.022,
           "slate_dark", segments=4)
    a.pitched_roof(m, -YW + 0.22, 3.05, 1.5, eave, ridge, "slate_dark", axis="y", courses=4, ridge="slate")
    a.poly(m, s.back, [(-x, eave), (x, eave), (0, ridge - 0.02)], 0.0, "terracotta")
    a.chimney(m, -0.75, 1.3, 9.6, 11.0, pots=1, w=0.6)
    s.corners(m, eave, "cream")
    s.plinth(m, front=False)
    a.moulding(m, front, -x, -1.12, [(0, 0), (0.07, 0), (0.07, 0.4), (0, 0.46)], "stone_dark")
    a.moulding(m, front, -0.09, x, [(0, 0), (0.07, 0), (0.07, 0.4), (0, 0.46)], "stone_dark")
    s.band(m, 3.34, "cream", d=0.09, h=0.16)
    s.band(m, 6.1, "cream", d=0.07, h=0.11, sides=False)
    s.band(m, eave - 0.14, "cream", d=0.1, h=0.18)
    rear(m, s, ((3.95, 1.5), (6.55, 1.4)), ((0.0, 1.1),), door_u=-0.5, door_colour="navy")
    side_windows(m, s, ((1.1, 1.2), (3.95, 1.4), (6.55, 1.4)), u=0.8, w=0.9)
    a.drainpipe(m, 1.2, YW + 0.1, 0.0, eave, wall_dir=(0, -1, 0), simple=True)
    a.drainpipe(m, 1.24, -YW - 0.1, 0.0, eave)
    s.emit(m)


# ---------------------------------------------------------------- 4. wide house: sage, side gables, two dormers
def house_wide(m):
    W, eave, ridge = 9.0, 6.5, 8.75
    s = Shell(W, eave, "sage")
    front, x = s.front, s.x
    if m.lod == 2:
        k.shell_lod2(m, W / 2, YW, eave, "sage", windows=((-2.7, 1.0, 1.3), (2.7, 1.0, 1.3), (-2.7, 4.0, 1.3),
                                                          (0, 4.0, 1.3), (2.7, 4.0, 1.3)))
        a.extrude_x(m, [(-3.1, eave), (3.1, eave), (0, ridge + 0.13)], -4.5, 4.5, "terracotta", skip=(0,))
        return
    for u in (-3.05, -1.55, 1.55, 3.05):
        a.window(m, s.fw, u, 1.0, 0.86, 1.6, style="sash", head="stone")
    for u in (-2.9, 0.0, 2.9):
        a.window(m, s.fw, u, 4.0, 0.98, 1.6, style="cross", shutters="brick_dark")
        a.window_box(m, front, u, 3.89, 1.18, blooms=("paper", "butter") if u else ("rose", "paper"))
    a.door(m, s.fw, 0.0, 1.14, 2.75, "brick_dark", panel="brick", arch=0.55, trim="stone", depth=0.28, step="stone")
    # porch hood on two brackets, number and lanterns
    a.moulding(m, front, -0.98, 0.98, [(0, 2.92), (0.42, 3.0), (0.48, 3.1), (0, 3.34)], "slate_dark")
    for u in (-0.9, 0.82):
        a.poly_bracket(m, front, u, u + 0.08, 2.48, 2.95, 0.36, "cream")
    a.lantern(m, front, -0.92, 1.9)
    a.slab(m, front, 0.76, 1.14, 1.75, 2.12, 0.0, 0.045, "cream", c=0.02)
    a.letters(m, front, "24", 0.22, 0.038, 0.95, 1.935, "ink", 0.045, 0.062)
    s.corners(m, eave, "stone")
    s.plinth(m, h=0.5)
    a.moulding(m, front, -x, -0.73, [(0, 0), (0.09, 0), (0.09, 0.44), (0, 0.52)], "stone_dark")
    a.moulding(m, front, 0.73, x, [(0, 0), (0.09, 0), (0.09, 0.44), (0, 0.52)], "stone_dark")
    s.band(m, 3.42, "stone", d=0.09, h=0.16)
    s.band(m, eave - 0.2, "cream", d=0.13, h=0.26, sides=False)
    a.pitched_roof(m, -W / 2, W / 2, 3.18, eave, ridge, "terracotta", axis="x", courses=5, ridge="brick_dark")
    gable_walls(m, s, ridge, 3.18, "sage")
    for side in (-1, 1):
        f = s.right if side > 0 else s.left
        round_window(m, f, 7.25, 0.34)
    for u in (-2.2, 2.2):
        a.dormer(m, u, -2.45, -0.8, 7.05, 1.14, 1.0, "cream", "brick_dark", trim="brick_dark", rise=0.34)
    a.chimney(m, -3.6, 0.55, 7.8, 9.5, pots=2)
    a.chimney(m, 3.6, 0.55, 7.8, 9.5, pots=2)
    rear(m, s, ((1.05, 1.4), (4.05, 1.45)), ((-2.7, 1.0), (2.7, 1.0)), door_u=0.0, door_colour="brick_dark")
    a.window(m, s.bw, 0.0, 4.05, 1.0, 1.45, casing=False, glint=False, depth=0.12)
    side_windows(m, s, ((1.05, 1.35), (4.05, 1.4)), u=0.0, w=0.95)
    a.drainpipe(m, x - 0.16, -YW - 0.11, 0.0, eave - 0.05)
    a.drainpipe(m, -x + 0.16, YW + 0.11, 0.0, eave - 0.05, wall_dir=(0, -1, 0), simple=True)
    s.emit(m)


# ---------------------------------------------------------------- 5. corner house: two street faces and a turret
CUT = 1.3                                            # the corner is cut this far along each wall


def toy_bus(m, f, u, z, colour):
    """A wooden toy bus, side on: body, pale roof, a window strip and two wheels."""
    a.slab(m, f, u - 0.34, u + 0.34, z + 0.08, z + 0.36, -0.4, -0.24, colour, c=0, hide="")
    a.slab(m, f, u - 0.29, u + 0.29, z + 0.36, z + 0.42, -0.38, -0.26, "flour", c=0, hide="B")
    a.quad(m, f, u - 0.27, u + 0.27, z + 0.22, z + 0.32, -0.236, "paper")
    for du in (-0.2, 0.2):
        a.octa(m, f.p(u + du, z + 0.09, -0.23), (0.09, 0.04, 0.09), "slate_dark")


def toy_blocks(m, f, u, z):
    """Three building blocks, the top one askew."""
    for du, dz, colour in ((-0.14, 0.0, "terracotta"), (0.14, 0.0, "dusty_blue"), (0.02, 0.26, "butter")):
        a.slab(m, f, u + du - 0.13, u + du + 0.13, z + dz, z + dz + 0.26, -0.42, -0.18, colour, c=0, hide="B")


def teddy(m, f, u, z):
    a.ico(m, f.p(u, z + 0.17, -0.31), (0.17, 0.14, 0.19), "crust", sat=True)
    a.ico(m, f.p(u, z + 0.47, -0.3), (0.14, 0.12, 0.13), "crust")
    for du in (-0.11, 0.11):
        a.octa(m, f.p(u + du, z + 0.6, -0.3), (0.06, 0.04, 0.06), "crust")
    a.octa(m, f.p(u, z + 0.44, -0.18), (0.065, 0.04, 0.05), "flour")


def corner(m):
    half, eave = 3.0, 6.6
    x = y = 2.9
    wall, shop = "rose", "navy"
    front = a.Face((0, -y, 0), (1, 0, 0), (0, -1, 0))
    east = a.Face((x, 0, 0), (0, 1, 0), (1, 0, 0))
    back = a.Face((0, y, 0), (-1, 0, 0), (0, 1, 0))
    west = a.Face((-half + INSET, 0, 0), (0, -1, 0), (-1, 0, 0))
    mid = Vector((x - CUT / 2, -y + CUT / 2, 0))
    chamfer = a.Face(mid, (1, 1, 0), (1, -1, 0))
    cw = CUT * math.sqrt(2) / 2                      # half width of the cut face
    x0 = -half + INSET
    fw = a.Wall(front, x0, x - CUT, 0.0, eave, wall, surface="paint_arch")
    ew = a.Wall(east, -y + CUT, y, 0.0, eave, wall, surface="paint_arch")
    bw = a.Wall(back, -x, -x0, 0.0, eave, wall, surface="paint_arch")
    ww = a.Wall(west, -y, y, 0.0, eave, wall, surface="paint_arch")
    cwall = a.Wall(chamfer, -cw, cw, 0.0, eave, wall, surface="paint_arch")
    turret = Vector((x - CUT / 2 - 0.12, -y + CUT / 2 + 0.12, 0))
    hip = [(x0 - 0.1, -y - 0.14), (x - 0.9, -y - 0.14), (x + 0.14, -y + 0.9), (x + 0.14, y + 0.14), (x0 - 0.1, y + 0.14)]
    apex0, apex1 = (-0.45, 0.0, 8.7), (0.45, 0.0, 8.7)

    def hip_roof():
        z = eave + 0.1
        v = [(px, py, z) for px, py in hip] + [apex0, apex1]
        a.add(m, v, [(0, 1, 6, 5), (1, 2, 6), (2, 3, 6), (3, 4, 5, 6), (4, 0, 5)], "slate_dark")
        if m.lod == 0:
            a.add(m, [(px, py, z - 0.1) for px, py in hip] + v[:5],
                  [(i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i) for i in range(5)], "cream")
            a.add(m, [(px, py, z - 0.1) for px, py in hip], [(4, 3, 2, 1, 0)], "cream")
            a.tube(m, [apex0, apex1], 0.11, "slate", segments=6, caps=True)
            for p0, p1 in (((x0 - 0.1, -y - 0.14, z), apex0), ((x + 0.14, y + 0.14, z), apex1)):
                a.tube(m, [p0, p1], 0.07, "slate", segments=4)

    def turret_roof(scale=1.0):
        seg = 8
        at = (turret.x, turret.y, 0)
        a.lathe(m, at, [(1.08, eave - 0.1), (1.08, 7.75)], wall, segments=seg, top=False, surface="paint_arch",
                turn=math.pi / 8)
        if m.lod == 0:                                                     # the corbel it rests on
            a.lathe(m, at, [(0.55, eave - 0.62), (1.14, eave - 0.1)], "cream", segments=seg, top=False,
                    turn=math.pi / 8)
        a.lathe(m, at, [(1.1, 7.75), (1.2, 7.85), (1.2, 7.98)], "cream", segments=seg, top=False, turn=math.pi / 8)
        a.lathe(m, at, [(1.3, 7.98), (0.95, 8.45), (0.45, 9.55), (0.06, 10.5)], "petrol", segments=seg, bottom=True,
                turn=math.pi / 8)

    if m.lod == 2:
        for f, u0, u1 in ((front, x0, x - CUT), (east, -y + CUT, y), (chamfer, -cw, cw), (back, -x, -x0), (west, -y, y)):
            a.quad(m, f, u0, u1, 0.0, eave, 0.0, wall)
        for f, u0, u1 in ((front, x0, x - CUT), (east, -y + CUT, y)):
            a.quad(m, f, u0 + 0.2, u1 - 0.2, 0.0, 3.3, 0.1, shop)
        a.add(m, [(px, py, eave) for px, py in hip] + [apex0],
              [(0, 1, 5), (1, 2, 5), (2, 3, 5), (3, 4, 5), (4, 0, 5)], "slate_dark")
        a.lathe(m, (turret.x, turret.y, 0), [(1.1, eave), (1.1, 8.0), (0.06, 10.5)], "petrol", segments=4, top=False)
        return
    # street faces: a shop window and two upper windows each
    a.display(m, fw, -2.45, 1.05, 0.72, 2.45, depth=0.5, back="wood_dark", bars=(-0.7,), transom=2.1)
    a.display(m, ew, -1.15, 2.45, 0.72, 2.45, depth=0.5, back="wood_dark", bars=(0.65,), transom=2.1)
    a.door(m, cwall, 0.0, 1.1, 2.55, shop, panel="petrol", trim="cream", depth=0.24)
    for wl, us in ((fw, (-1.75, 0.35)), (ew, (-0.45, 1.75))):
        for u in us:
            a.window(m, wl, u, 4.2, 1.0, 1.75, arch=0.3, style="sash", sill="stone", fine=False, glint=False)
        a.window_box(m, wl.f, us[0], 4.09, 1.22, blooms=("paper", "butter"), box_colour="navy")
    a.window(m, cwall, 0.0, 4.2, 0.82, 1.75, arch=0.41, style="cross", sill="stone")
    if m.lod == 0:
        start = len(m.parts)
        for f, u0, u1, star in ((front, -2.45, 1.05, "bus"), (east, -1.15, 2.45, "bear")):     # the toy windows
            a.shelf(m, f, u0, u1, 1.45, -0.47, -0.2)
            if star == "bus":
                toy_bus(m, f, u0 + 0.85, 1.45, "leaf")
                a.ico(m, f.p(u1 - 0.85, 1.65, -0.3), (0.2, 0.2, 0.2), "rose", sat=True)
                toy_blocks(m, f, u1 - 0.95, 0.72)
                toy_bus(m, f, u0 + 1.05, 0.72, "mustard")
            else:
                teddy(m, f, u0 + 0.85, 1.45)
                toy_bus(m, f, u1 - 0.9, 1.45, "dusty_blue")
                toy_blocks(m, f, u0 + 0.9, 0.72)
                a.ico(m, f.p(u1 - 0.95, 0.94, -0.3), (0.22, 0.22, 0.22), "butter", sat=True)
        a.lit(m, start, dim=a.SPOTLIT)
    # shopfront joinery
    for f, u0, u1, text in ((front, x0, x - CUT, "TOYS"), (east, -y + CUT, y, "TOYS")):
        lo, hi = (-2.55, 1.15) if f is front else (-1.25, 2.55)
        a.stall_riser(m, f, lo, hi, 0.66, shop, "petrol")
        a.pilaster(m, f, u0 + 0.14 if f is front else u1 - 0.14, 2.76, shop, "cream")
        a.pilaster(m, f, u1 - 0.12 if f is front else u0 + 0.12, 2.76, shop, "cream", w=0.22)
        a.fascia(m, f, u0 + 0.06, u1 - 0.06, 2.76, 3.34, "cream", text, "navy", shop, d=0.14, stroke=0.07)
    a.awning(m, front, -2.55, 1.15, 2.78, 0.42, 0.9, ("berry", "flour"), n=5)
    a.awning(m, east, -1.25, 2.55, 2.78, 0.42, 0.9, ("berry", "flour"), n=5)
    a.slab(m, chamfer, -cw + 0.04, cw - 0.04, 2.76, 3.34, 0.0, 0.12, shop, c=0.03)
    a.letters(m, chamfer, "12", 0.34, 0.06, 0.0, 3.05, "butter", 0.12, 0.16)
    # cornices: one run per face
    for f, u0, u1 in ((front, x0 - 0.1, x - CUT), (chamfer, -cw, cw), (east, -y + CUT, y + 0.02), (back, -x - 0.02, -x0),
                      (west, -y, y)):
        d = 0.09 if f is not west else 0.08
        a.moulding(m, f, u0, u1, [(0, 3.52), (d * 0.5, 3.52), (d, 3.58), (d, 3.66), (0, 3.68)], "cream")
        a.moulding(m, f, u0, u1, [(0, eave - 0.22), (d, eave - 0.14), (d + 0.05, eave + 0.02), (0, eave + 0.05)], "cream")
    for f, u in ((front, x0 + 0.12), (east, y - 0.12), (back, -x + 0.12)):
        a.slab(m, f, u - 0.12, u + 0.12, 3.68, eave - 0.2, 0.0, 0.06, "cream", c=0.02, hide="BT")
    for f, u0, u1 in ((west, -y, y), (back, -x, -x0)):
        a.moulding(m, f, u0, u1, [(0, 0), (0.06, 0), (0.06, 0.36), (0, 0.42)], "stone_dark", caps=False)
    hip_roof()
    turret_roof()
    if m.lod == 0:
        a.lathe(m, (turret.x, turret.y, 0), [(0.09, 10.45), (0.13, 10.6), (0.02, 10.75), (0.02, 11.0)], "mustard",
                segments=6, surface="metal")
        for ang in (-math.pi / 4,):                                        # one small window in the turret
            f = a.Face(turret + Vector((math.cos(ang), math.sin(ang), 0)) * 1.0, (-math.sin(ang), math.cos(ang), 0),
                       (math.cos(ang), math.sin(ang), 0))
            round_window(m, f, 7.3, 0.27)
    else:
        f = a.Face(turret + Vector((0.71, -0.71, 0)) * 1.04, (0.71, 0.71, 0), (0.71, -0.71, 0))
        round_window(m, f, 7.3, 0.27)
    a.chimney(m, -1.9, 1.2, 7.2, 9.3, pots=1)
    # yard faces
    for u in (-1.4, 1.4):
        a.window(m, bw, u, 4.25, 1.0, 1.55, casing=False, glint=False, style="plain", depth=0.12)
    a.door(m, bw, 1.3, 1.0, 2.2, "wood_dark", glazed=False, depth=0.14, simple=True)
    a.window(m, ww, 0.0, 4.25, 1.0, 1.45, casing=False, glint=False, depth=0.11)
    a.drainpipe(m, -2.6, -y - 0.1, 0.0, eave)
    a.drainpipe(m, 2.6, y + 0.1, 0.0, eave, wall_dir=(0, -1, 0), simple=True)
    for wl in (fw, ew, bw, ww, cwall):
        wl.emit(m)


# ---------------------------------------------------------------- 6. commercial: a stone hotel with a balcony and clock
def commercial(m):
    W, eave = 9.0, 9.6
    s = Shell(W, eave, "ochre")
    front, x = s.front, s.x
    if m.lod == 2:
        k.shell_lod2(m, W / 2, YW, eave, "ochre", shop="navy",
                     windows=[(u, z, 1.2) for z in (4.2, 7.1) for u in (-2.8, 0, 2.8)])
        a.extrude_y(m, [(-2.0, eave), (2.0, eave), (0, 11.2)], -3.0, -2.6, "stone", back=True, skip=(0,))
        a.quad(m, a.Face((0, 0, 0), (1, 0, 0), (0, -1, 0)), -4.4, 4.4, eave, eave + 0.55, 2.9, "stone")
        return
    # guest rooms: two floors of five
    us = (-3.3, -1.65, 0.0, 1.65, 3.3)
    for u in us:
        a.window(m, s.fw, u, 4.05, 0.92, 1.85, style="sash", sill="stone", casing=abs(u) > 0.1,
                 head="cream" if abs(u) > 0.1 else None, trim="paper", fine=False)
        a.window(m, s.fw, u, 7.05, 0.92, 1.6, arch=0.3, style="tee", sill="stone", casing=False, trim="paper")
    # ground floor: two dining-room windows and the entrance
    a.display(m, s.fw, -3.85, -1.25, 0.82, 2.65, depth=0.45, back="wood", bars=(-2.55,), transom=2.2, lamp=False)
    a.display(m, s.fw, 1.25, 3.85, 0.82, 2.65, depth=0.45, back="wood", bars=(2.55,), transom=2.2, lamp=False)
    a.door(m, s.fw, 0.0, 1.5, 2.7, "wood_dark", panel="wood", trim="cream", depth=0.3, step="stone_dark")
    if m.lod == 0:
        for u0, u1 in ((-3.85, -1.25), (1.25, 3.85)):                      # drawn curtains
            a.poly(m, front, [(u0, 1.25), (u0 + 0.36, 2.65), (u0, 2.65)], -0.2, "berry", surface="fabric")
            a.poly(m, front, [(u1, 1.25), (u1, 2.65), (u1 - 0.36, 2.65)], -0.2, "berry", surface="fabric")
        for u in (-3.2, -1.9, 1.9, 3.2):                                   # table lamps
            a.lathe(m, front.p(u, 1.22, -0.25), [(0.2, 0), (0.11, 0.2)], "lamp", segments=6, kind="glow")
            a.tube(m, [front.p(u, 0.82, -0.25), front.p(u, 1.22, -0.25)], 0.025, "mustard", segments=4)
    for lo, hi in ((-3.95, -1.15), (1.15, 3.95)):
        a.stall_riser(m, front, lo, hi, 0.76, "navy", "petrol")
    for u in (-4.2, -1.05, 1.05, 4.2):
        a.pilaster(m, front, u, 2.86, "navy", "stone", w=0.3, d=0.16)
    a.fascia(m, front, -4.38, 4.38, 2.86, 3.46, "navy", "HOTEL", "butter", "cream", d=0.16, stroke=0.075, fit=2.6)
    if m.lod == 0:
        for u in (-2.2, 2.2):                                              # raised stars either side of the name
            pts = [(u + (0.19 if i % 2 == 0 else 0.085) * math.cos(math.pi / 2 + math.tau * i / 10),
                    3.16 + (0.19 if i % 2 == 0 else 0.085) * math.sin(math.pi / 2 + math.tau * i / 10)) for i in range(10)]
            a.extrude(m, front, pts, 0.16, 0.2, "mustard")
    a.awning(m, front, -0.98, 0.98, 2.9, 0.3, 0.95, ("navy", "flour"), n=5)
    for u in (-1.05, 1.05):
        a.lantern(m, front, u, 2.15, d=0.16)
    # balcony on the middle room
    a.slab(m, front, -1.1, 1.1, 3.78, 3.95, 0.0, 0.62, "stone", c=0.035)
    for u in (-0.9, 0.82):
        a.poly_bracket(m, front, u, u + 0.08, 3.56, 3.78, 0.5, "cream")
    if m.lod == 0:
        for u in (-1.03, -0.52, 0.0, 0.52, 1.03):
            a.tube(m, [front.p(u, 3.95, 0.56), front.p(u, 4.6, 0.56)], 0.022, "slate_dark", segments=4)
        a.tube(m, [front.p(-1.05, 4.62, 0.02), front.p(-1.05, 4.62, 0.57), front.p(1.05, 4.62, 0.57),
                   front.p(1.05, 4.62, 0.02)], 0.035, "slate_dark", segments=5)
    else:
        a.quad(m, front, -1.05, 1.05, 3.95, 4.62, 0.57, "slate_dark")
    # cornice with blocks, parapet and clock pediment
    s.band(m, 3.66, "cream", d=0.08, h=0.12)
    s.band(m, 6.55, "cream", d=0.1, h=0.18)
    s.band(m, eave - 0.14, "cream", d=0.24, h=0.34)
    if m.lod == 0:
        for i in range(10):
            u = -x + 0.3 + i * (2 * x - 0.6) / 9
            a.slab(m, front, u - 0.07, u + 0.07, eave - 0.32, eave - 0.12, 0.0, 0.17, "cream", c=0, hide="T")
    s.corners(m, eave - 0.1, "cream", z0=3.5)
    z = eave + 0.02
    a.add(m, [(-x, -YW, z), (x, -YW, z), (x, YW, z), (-x, YW, z)], [(0, 1, 2, 3)], "slate_dark")
    for y0, y1 in ((-YW, -YW + 0.22), (YW - 0.22, YW)):
        a.box(m, -x, x, y0, y1, z, 10.25, "ochre")
        a.box(m, -x - 0.06, x + 0.06, y0 - 0.06, y1 + 0.06, 10.25, 10.37, "cream", hide="")
    for x0, x1 in ((-x, -x + 0.22), (x - 0.22, x)):
        a.box(m, x0, x1, -YW + 0.22, YW - 0.22, z, 10.25, "ochre", hide="bfk")
        a.box(m, x0 - 0.04, x1 + 0.04, -YW + 0.27, YW - 0.27, 10.25, 10.37, "cream", hide="bfk")
    pediment = [(-1.75, 10.3), (1.75, 10.3), (1.75, 10.62), (0.0, 11.6), (-1.75, 10.62)]
    a.extrude_y(m, pediment, -YW - 0.03, -YW + 0.26, "ochre", back=True)
    for p0, p1 in (((-1.86, 10.6), (0.0, 11.64)), ((0.0, 11.64), (1.86, 10.6))):
        a.extrude_y(m, a.ccw([p0, p1, (p1[0], p1[1] + 0.14), (p0[0], p0[1] + 0.14)]), -YW - 0.11, -YW + 0.32, "cream",
                    back=True)
    clock = a.Face((0, -YW - 0.03, 0), (1, 0, 0), (0, -1, 0))
    ring = [(0.5 * math.cos(math.tau * i / 12), 10.78 + 0.5 * math.sin(math.tau * i / 12)) for i in range(12)]
    a.extrude(m, clock, ring, 0.0, 0.1, "navy", c=0.03)
    a.poly(m, clock, a.offset(ring, 0.09), 0.104, "paper")
    a.paint(m, clock, (0.0, 10.78), (0.0, 11.08), 0.05, 0.11, "ink")
    a.paint(m, clock, (0.0, 10.78), (0.2, 10.68), 0.055, 0.112, "ink")
    # roof furniture
    a.chimney(m, -3.4, 0.8, 9.6, 11.2, pots=1, w=0.9)
    a.chimney(m, 3.4, 0.8, 9.6, 11.2, pots=1, w=0.9)
    rear(m, s, ((4.1, 1.6), (7.1, 1.45)), ((-2.3, 1.2), (2.3, 1.2)), door_u=0.0, door_colour="navy")
    a.window(m, s.bw, -2.6, 1.05, 1.5, 1.35, casing=False, glint=False, style="tee", depth=0.12)
    side_windows(m, s, ((4.1, 1.6),), u=0.6, w=1.0)
    s.plinth(m)
    a.drainpipe(m, x - 0.62, -YW - 0.11, 3.5, eave - 0.14)
    a.drainpipe(m, -x + 0.18, YW + 0.11, 0.0, eave - 0.14, wall_dir=(0, -1, 0), simple=True)
    s.emit(m)


# ---------------------------------------------------------------- what each one is
BUILDINGS = {
    # name: (build, width, colliders [(size, centre)])
    "Town_Grocery": (grocery, 6.0, [((6.0, 6.0, 9.0), (0, 0, 4.5)), ((3.54, 0.95, 0.66), (-0.92, -3.39, 2.43))]),
    "Town_Cafe": (cafe, 6.0, [((6.0, 6.0, 8.9), (0, 0, 4.45)), ((5.38, 0.98, 0.64), (0.0, -3.4, 2.48))]),
    "Town_HouseTall": (house_tall, 3.0, [((3.0, 6.0, 10.9), (0, 0, 5.45))]),
    "Town_HouseWide": (house_wide, 9.0, [((9.0, 6.0, 8.8), (0, 0, 4.4))]),
    "Town_Corner": (corner, 6.0, [((6.0, 6.0, 8.6), (0, 0, 4.3)),
                                  # both awnings: an L would need two boxes, so this one spans them above head height
                                  ((6.35, 6.6, 0.62), (0.63, -0.6, 2.48))]),
    "Town_Commercial": (commercial, 9.0, [((9.0, 6.0, 10.4), (0, 0, 5.2)), ((2.1, 0.98, 1.0), (0.0, -3.4, 3.1))]),
}


def views(name, width):
    top = {"Town_HouseTall": 11.3, "Town_Commercial": 11.8}.get(name, 9.8)
    reach = max(top, width) * 1.0
    c = (0, 0, top * 0.46)
    out = [("hero", (-reach * 0.85, -reach * 1.75, top * 0.7), c, 45),
           ("back", (reach * 0.95, reach * 1.6, top * 0.75), c, 45),
           ("street", (1.2, -9.6, 1.75), (0, -2.9, 2.55), 26),
           ("close", (-1.6, -6.4, 1.9), (-0.7, -2.9, 1.8), 34)]
    if name == "Town_Corner":
        out = [("hero", (reach * 1.35, -reach * 1.35, top * 0.75), c, 45), ("back", (-reach * 1.3, reach * 1.35, top * 0.8), c, 45),
               ("street", (8.6, -8.6, 1.75), (1.6, -1.6, 2.8), 28), ("close", (5.5, -5.8, 2.0), (1.4, -2.2, 1.9), 34)]
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = [n for n in args if n in BUILDINGS] or list(BUILDINGS)
    failures = []
    for name in names:
        build, width, colliders = BUILDINGS[name]
        _, over = k.produce(name, build, colliders, "building", [] if "--no-renders" in args else views(name, width),
                            budgets={"LOD0": 3000, "LOD1": 800, "LOD2": 40},
                            extra={"footprint_m": [width, 6.0], "tiles_on": f"{width:g} m in X, 3 m grid"})
        failures += [f"{name}: {o}" for o in over]
    print("BUDGET ALL", failures or "all within budget")


if __name__ == "__main__":
    main()
