"""15 Commercial Toybox buildings with 3D window displays, signage, awnings, and varied rooflines."""
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arch as a  # noqa: E402
import kit as k  # noqa: E402
from make import INSET, YW, Shell, rear, side_windows  # noqa: E402


def _shop_bay(m, w, floors, sign, wall_c, shop_c, shop_lt, board_c, ink_c, awning_cols, roof_c, door_c="wood_dark",
              preset="grocery", trim="cream", corner=False, roof_style="eaves", mansard_cols=None, bay_idx=None,
              balcony_fl=None):
    eave = 3.4 + (floors - 1) * 3.0
    s = Shell(w, eave, wall_c)
    hx = s.x

    # Ground floor shopfront
    if w >= 9.0:
        windows = [(-hx + 0.4, -1.2, (-hx + 1.85,)), (0.5, 2.4, ())]
        du, d2u = -0.35, 3.4
        a.door(m, s.fw, du, 1.08, 2.45, door_c, trim=trim, depth=0.28)
        a.door(m, s.fw, d2u, 0.96, 2.25, shop_c, trim=trim, glazed=False, depth=0.24, simple=True)
        for u0, u1, bars in windows:
            a.display(m, s.fw, u0, u1, 0.72, 2.45, depth=0.55, back="butter", lining="wood", floor="wood", bars=bars, transom=2.14)
            a.stall_riser(m, s.front, u0 - 0.08, u1 + 0.08, 0.66, shop_c, shop_lt, panels=1)
            a.shop_goods_3d(m, s.front, preset, u0, u1)
        fascia_u0, fascia_u1 = -hx + 0.25, 2.7
        awn_u0, awn_u1 = -hx + 0.15, 2.65
    else:
        win_u0, win_u1 = -hx + 0.35, 1.05
        du = 1.92
        a.door(m, s.fw, du, 1.02, 2.42, door_c, trim=trim, depth=0.28)
        a.display(m, s.fw, win_u0, win_u1, 0.72, 2.45, depth=0.55, back="butter", lining="wood", floor="wood",
                  bars=((win_u0 + win_u1) / 2,) if (win_u1 - win_u0) > 2.4 else (), transom=2.14)
        a.stall_riser(m, s.front, win_u0 - 0.08, win_u1 + 0.08, 0.66, shop_c, shop_lt, panels=1)
        a.shop_goods_3d(m, s.front, preset, win_u0, win_u1)
        fascia_u0, fascia_u1 = -hx + 0.22, hx - 0.22
        awn_u0, awn_u1 = -hx + 0.2, hx - 0.2

    for pu in (-hx + 0.15, hx - 0.15):
        a.pilaster(m, s.front, pu, 2.74, shop_c, "stone", w=0.22)
    a.fascia(m, s.front, fascia_u0, fascia_u1, 2.76, 3.34, board_c, sign, ink_c, shop_c, d=0.12,
             stroke=0.062, fit=(fascia_u1 - fascia_u0) - 0.45)
    a.awning(m, s.front, awn_u0, awn_u1, 2.78, 0.40, 0.92, awning_cols, n=6 if w < 8 else 8)

    if corner:
        a.display(m, s.rw, -1.65, 1.45, 0.72, 2.42, depth=0.45, back="butter", lining="wood", floor="wood", transom=2.12)
        a.stall_riser(m, s.rw.f, -1.72, 1.52, 0.66, shop_c, shop_lt, panels=1)
        a.shop_goods_3d(m, s.rw.f, preset, -1.65, 1.45)
        a.fascia(m, s.rw.f, -2.2, 2.2, 2.76, 3.34, board_c, sign, ink_c, shop_c, d=0.12, stroke=0.06, fit=3.6)
        a.awning(m, s.rw.f, -2.0, 2.0, 2.78, 0.40, 0.90, awning_cols, n=5)

    # Upper floors
    cols = [-3.0, -1.0, 1.0, 3.0] if w >= 9.0 else [-1.65, 0.0, 1.65] if w >= 6.0 else [-1.5, 1.5]
    if w <= 6.0:
        cols = [-1.55, 0.0, 1.55] if floors >= 3 else [-1.45, 1.45]
    for fl in range(1, floors):
        z0 = 4.0 + (fl - 1) * 2.95
        for idx, cu in enumerate(cols):
            if bay_idx == idx and fl == 1:
                a.bay_window(m, s.front, cu, z0 - 0.1, 1.45, 1.65, trim, trim=trim, depth=0.42)
            else:
                a.window(m, s.fw, cu, z0, 1.15, 1.55, trim=trim, depth=0.16)
        if balcony_fl == fl:
            a.balcony(m, s.front, 0.0, z0 - 0.1, min(3.2, w * 0.48), depth=0.58, colour=trim)
        if corner:
            for cu in (-1.35, 1.35):
                a.window(m, s.rw, cu, z0, 1.15, 1.55, trim=trim, depth=0.16)

    rear(m, s, [(4.0 + fl * 2.95, 1.4) for fl in range(floors - 1)], [(-1.5, 1.1), (1.5, 1.1)], door_u=0.0, trim=trim)
    if not corner:
        side_windows(m, s, [(4.0 + fl * 2.95, 1.4) for fl in range(floors - 1)], trim=trim)
    else:
        side_windows(m, s, [(4.0 + fl * 2.95, 1.4) for fl in range(floors - 1)], trim=trim, walls=(s.lw,))

    s.corners(m, eave, trim)
    s.plinth(m, front=True)
    s.band(m, 3.45, trim, sides=True)
    s.emit(m)

    if roof_style == "mansard":
        a.mansard_roof(m, -w / 2, w / 2, -YW, YW, eave, eave + 1.85, roof_c)
        if m.lod < 2:
            a.dormer(m, 0.0, -YW + 0.35, -0.4, eave + 0.2, 1.25, 1.05, wall_c, roof_c, trim=trim)
    elif roof_style == "hipped":
        a.hipped_roof(m, -w / 2, w / 2, -YW, YW, eave, eave + 1.9, roof_c, ridge=trim)
    elif roof_style == "parapet":
        a.box(m, -w / 2, w / 2, -YW, YW, eave, eave + 0.72, wall_c, hide="b")
        a.box(m, -w / 2 - 0.05, w / 2 + 0.05, -YW - 0.05, YW + 0.05, eave + 0.72, eave + 0.86, trim, hide="")
    else:
        a.pitched_roof(m, -w / 2, w / 2, YW + 0.24, eave, eave + 1.85, roof_c, axis="x", courses=3, ridge=trim)
        if m.lod < 2:
            for side in (-1, 1):
                a.extrude_x(m, a.ccw([(-YW, eave), (YW, eave), (0, eave + 1.85)]), side * (w / 2 - 0.14), side * w / 2, wall_c)
    if corner and m.lod < 2:
        a.lathe(m, (w / 2 - 0.4, -YW + 0.4, eave - 0.1), [(0.75, 0), (0.75, 0.5)], wall_c, segments=8)
        a.lathe(m, (w / 2 - 0.4, -YW + 0.4, eave + 0.4), [(0.86, 0), (0.04, 1.9)], roof_c, segments=8)
    a.chimney(m, -w * 0.32, 0.3, eave, eave + 2.3, pots=2)


def shop_bakery_corner(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "butter", shop="leaf_dark", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, 9.4, 11.3, "slate")
        return
    _shop_bay(m, 6.0, 3, "BAKERY", "butter", "leaf_dark", "leaf", "flour", "chocolate", ("leaf", "flour"),
              "slate", preset="pizzeria", corner=True, roof_style="hipped")


def shop_bistro_terrace(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "salmon", shop="navy", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.mansard_roof(m, -3.0, 3.0, -YW, YW, 9.4, 11.2, "slate_dark")
        return
    _shop_bay(m, 6.0, 3, "BISTRO", "salmon", "navy", "dusty_blue", "paper", "navy", ("navy", "paper"),
              "slate_dark", preset="bistro", roof_style="mansard", balcony_fl=1)


def shop_pizzeria(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.4, "cream", shop="terracotta", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.pitched_roof(m, -3.0, 3.0, YW + 0.24, 6.4, 8.2, "brick_dark")
        a.gable_ends(m, 3.0, YW, 6.4, 8.2, "cream")
        return
    _shop_bay(m, 6.0, 2, "PIZZERIA", "cream", "terracotta", "salmon", "flour", "brick_dark", ("terracotta", "flour"),
              "brick_dark", preset="pizzeria", roof_style="eaves")


def shop_pharmacy(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "paper", shop="forest", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        return
    _shop_bay(m, 6.0, 3, "PHARMACY", "paper", "forest", "mint", "paper", "forest", ("forest", "paper"),
              "slate", preset="pharmacy", roof_style="parapet")


def shop_bookshop_tall(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 12.4, "ochre", shop="brick_dark", windows=[(-1.4, 4.0, 1.2), (1.4, 7.0, 1.2)])
        a.pitched_roof(m, -3.0, 3.0, YW + 0.24, 12.4, 14.2, "slate_dark")
        a.gable_ends(m, 3.0, YW, 12.4, 14.2, "ochre")
        return
    _shop_bay(m, 6.0, 4, "BOOKS", "ochre", "brick_dark", "brick", "cream", "wood_dark", ("brick_dark", "cream"),
              "slate_dark", preset="books", roof_style="eaves", bay_idx=1)


def shop_clothing_boutique(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "flour", shop="plum", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.mansard_roof(m, -3.0, 3.0, -YW, YW, 9.4, 11.2, "slate")
        return
    _shop_bay(m, 6.0, 3, "BOUTIQUE", "flour", "plum", "rose", "paper", "plum", ("plum", "paper"),
              "slate", preset="boutique", roof_style="mansard", balcony_fl=2)


def shop_electronics(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.4, "dusty_blue", shop="slate_dark", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        return
    _shop_bay(m, 6.0, 2, "ELECTRONICS", "dusty_blue", "slate_dark", "petrol", "paper", "navy", ("petrol", "paper"),
              "slate_dark", preset="electronics", roof_style="parapet")


def shop_corner_minimart(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.4, "sage", shop="petrol", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, 6.4, 8.2, "slate")
        return
    _shop_bay(m, 6.0, 2, "MINIMART", "sage", "petrol", "mint", "cream", "navy", ("petrol", "cream"),
              "slate", preset="grocery", corner=True, roof_style="hipped")


def shop_hardware_store(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.4, "brick", shop="wood_dark", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.pitched_roof(m, -3.0, 3.0, YW + 0.24, 6.4, 8.2, "slate_dark")
        a.gable_ends(m, 3.0, YW, 6.4, 8.2, "brick")
        return
    _shop_bay(m, 6.0, 2, "HARDWARE", "brick", "wood_dark", "ochre", "mustard", "ink", ("brick_dark", "mustard"),
              "slate_dark", preset="hardware", roof_style="eaves")


def shop_toy_shop(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "rose", shop="navy", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.hipped_roof(m, -3.0, 3.0, -YW, YW, 9.4, 11.2, "petrol")
        return
    _shop_bay(m, 6.0, 3, "TOYS", "rose", "navy", "dusty_blue", "butter", "navy", ("berry", "butter"),
              "petrol", preset="toys", roof_style="hipped")


def shop_ice_cream_parlour(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 6.4, "mint", shop="berry", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        a.pitched_roof(m, -3.0, 3.0, YW + 0.24, 6.4, 8.2, "terracotta")
        a.gable_ends(m, 3.0, YW, 6.4, 8.2, "mint")
        return
    _shop_bay(m, 6.0, 2, "ICE CREAM", "mint", "berry", "icing_pink", "paper", "berry", ("icing_pink", "paper"),
              "terracotta", preset="ice_cream", roof_style="eaves")


def shop_barber_shop(m):
    if m.lod == 2:
        k.shell_lod2(m, 1.5, YW, 6.4, "stone", shop="navy", windows=[(0.0, 4.0, 1.2)])
        a.mansard_roof(m, -1.5, 1.5, -YW, YW, 6.4, 8.2, "slate_dark")
        return
    _shop_bay(m, 3.0, 2, "BARBER", "stone", "navy", "dusty_blue", "paper", "navy", ("brick", "paper"),
              "slate_dark", preset="hardware", roof_style="mansard")


def shop_record_music_shop(m):
    if m.lod == 2:
        k.shell_lod2(m, 3.0, YW, 9.4, "terracotta", shop="charcoal", windows=[(-1.4, 4.0, 1.2), (1.4, 4.0, 1.2)])
        return
    _shop_bay(m, 6.0, 3, "RECORDS", "terracotta", "charcoal", "mustard", "mustard", "ink", ("charcoal", "mustard"),
              "slate_dark", preset="records", roof_style="parapet")


def shop_mixed_arcade(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 9.4, "stone", shop="petrol", windows=[(-3.0, 4.0, 1.2), (0.0, 4.0, 1.2), (3.0, 4.0, 1.2)])
        a.mansard_roof(m, -4.5, 4.5, -YW, YW, 9.4, 11.4, "slate")
        return
    _shop_bay(m, 9.0, 3, "ARCADE", "stone", "petrol", "dusty_blue", "paper", "navy", ("petrol", "paper"),
              "slate", preset="electronics", roof_style="mansard", balcony_fl=1)


def shop_department_small(m):
    if m.lod == 2:
        k.shell_lod2(m, 4.5, YW, 12.4, "cream", shop="navy", windows=[(-3.0, 4.0, 1.2), (0.0, 4.0, 1.2), (3.0, 4.0, 1.2)])
        return
    _shop_bay(m, 9.0, 4, "MERCER", "cream", "navy", "dusty_blue", "flour", "navy", ("navy", "flour"),
              "slate_dark", preset="boutique", roof_style="parapet", balcony_fl=2)


COMMERCIAL_BUILDINGS = {
    "Shop_BakeryCorner": (shop_bakery_corner, 6.0, [((6.0, 6.0, 9.4), (0, 0, 4.7)), ((4.8, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_BistroTerrace": (shop_bistro_terrace, 6.0, [((6.0, 6.0, 11.2), (0, 0, 5.6)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_Pizzeria": (shop_pizzeria, 6.0, [((6.0, 6.0, 8.2), (0, 0, 4.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_Pharmacy": (shop_pharmacy, 6.0, [((6.0, 6.0, 10.2), (0, 0, 5.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_BookshopTall": (shop_bookshop_tall, 6.0, [((6.0, 6.0, 14.2), (0, 0, 7.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_ClothingBoutique": (shop_clothing_boutique, 6.0, [((6.0, 6.0, 11.2), (0, 0, 5.6)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_Electronics": (shop_electronics, 6.0, [((6.0, 6.0, 7.3), (0, 0, 3.65)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_CornerMiniMart": (shop_corner_minimart, 6.0, [((6.0, 6.0, 8.2), (0, 0, 4.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_HardwareStore": (shop_hardware_store, 6.0, [((6.0, 6.0, 8.2), (0, 0, 4.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_ToyShop": (shop_toy_shop, 6.0, [((6.0, 6.0, 11.2), (0, 0, 5.6)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_IceCreamParlour": (shop_ice_cream_parlour, 6.0, [((6.0, 6.0, 8.2), (0, 0, 4.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_BarberShop": (shop_barber_shop, 3.0, [((3.0, 6.0, 8.2), (0, 0, 4.1)), ((2.4, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_RecordMusicShop": (shop_record_music_shop, 6.0, [((6.0, 6.0, 10.2), (0, 0, 5.1)), ((5.3, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_MixedArcade": (shop_mixed_arcade, 9.0, [((9.0, 6.0, 11.4), (0, 0, 5.7)), ((8.0, 1.0, 0.65), (0, -3.4, 2.45))]),
    "Shop_DepartmentSmall": (shop_department_small, 9.0, [((9.0, 6.0, 13.3), (0, 0, 6.65)), ((8.0, 1.0, 0.65), (0, -3.4, 2.45))]),
}
